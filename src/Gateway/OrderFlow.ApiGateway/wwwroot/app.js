'use strict';

const $ = id => document.getElementById(id);
const POLL_MS = 700;
const HEALTH_MS = 4000;

let current = null;      // { order, notification, correlationId }
let brokerDown = false;
let ordersUp = true;

function el(tag, text, className) {
  const node = document.createElement(tag);
  if (text !== undefined) node.textContent = text;   // textContent only: names come from other visitors
  if (className) node.className = className;
  return node;
}

async function api(path, options) {
  const response = await fetch(path, options);
  const body = response.status === 204 ? null : await response.json().catch(() => null);
  return { ok: response.ok, status: response.status, body, headers: response.headers };
}

/* ---------- flow ---------- */

function stages() {
  if (!current) {
    return ['Order saved', 'Event delivered', 'Email sent', 'Order confirmed']
      .map((title, i) => ({ title, state: '', detail: i ? '' : 'Place an order to start.' }));
  }
  const { order, notification } = current;
  const cancelled = order.status === 'Cancelled';
  const sent = notification?.status === 'Sent';
  const failed = notification?.status === 'Failed';
  const took = sent ? new Date(notification.sentAt) - new Date(order.createdAt) : 0;

  return [
    { title: 'Order saved', state: 'done', detail: 'Order and event committed in one database transaction.' },
    {
      title: 'Event delivered',
      state: notification ? 'done' : 'active',
      detail: notification ? 'Notification service received it from RabbitMQ.'
        : brokerDown ? 'RabbitMQ is down. The event is safe in the outbox.'
        : 'Waiting for the notification service to finish.'
    },
    {
      title: 'Email sent',
      state: sent ? 'done' : failed ? 'failed' : '',
      detail: sent ? `Sent ${took < 1000 ? took + ' ms' : (took / 1000).toFixed(1) + ' s'} after the order was placed.`
        : failed ? 'Gave up after 4 attempts.' : ''
    },
    {
      title: cancelled ? 'Order cancelled' : 'Order confirmed',
      state: order.status === 'Confirmed' ? 'done' : cancelled ? 'failed' : sent ? 'active' : '',
      detail: order.status === 'Confirmed' ? 'The order service heard back and closed the loop.'
        : cancelled ? 'Cancelled before it was confirmed.' : ''
    }
  ];
}

function renderFlow() {
  $('stations').replaceChildren(...stages().map((stage, i) => {
    const li = el('li', undefined, stage.state);
    const mark = { done: '✓', failed: '✕', active: '' }[stage.state] ?? String(i + 1);
    const dot = el('span', mark, 'dot');
    dot.setAttribute('aria-hidden', 'true');
    li.append(dot, el('b', stage.title), el('span', stage.detail, 'detail'));
    return li;
  }));

  const rows = current ? [
    ['Order ID', current.order.id],
    ...(current.correlationId ? [['Correlation ID', current.correlationId]] : []),
    ['Placed at', new Date(current.order.createdAt).toLocaleString()]
  ] : [];
  $('trace').replaceChildren(...rows.flatMap(([k, v]) => [el('dt', k), el('dd', v)]));
  $('trace').hidden = !current;
  $('cancel').hidden = current?.order.status !== 'Pending';
}

const isFinished = () =>
  !current || current.order.status !== 'Pending' || current.notification?.status === 'Failed';

async function poll() {
  const watched = current;
  if (!isFinished()) {
    try {
      const [order, notification] = await Promise.all([
        api(`/api/orders/${watched.order.id}`),
        api(`/api/notifications/${watched.order.id}`)
      ]);
      if (watched === current) {
        if (order.ok) current.order = order.body;
        if (notification.ok) current.notification = notification.body;
        renderFlow();
        if (isFinished()) await loadOrders();
      }
    } catch { /* gateway unreachable: the health bar reports it, keep polling */ }
  }
  setTimeout(poll, POLL_MS);
}

async function select(order, correlationId) {
  const selection = current = { order, notification: null, correlationId };
  renderFlow();
  markSelected();
  try {
    const { ok, body } = await api(`/api/notifications/${order.id}`);
    if (ok && selection === current) { current.notification = body; renderFlow(); }
  } catch { /* shown by the health bar */ }
}

/* ---------- recent orders ---------- */

function markSelected() {
  for (const row of $('orders').rows) row.classList.toggle('selected', row.dataset.id === current?.order.id);
}

async function loadOrders() {
  let result;
  try { result = await api('/api/orders?pageSize=10'); } catch { return; }
  if (!result.ok) return;

  $('orders').replaceChildren(...result.body.items.map(order => {
    const row = el('tr');
    row.dataset.id = order.id;
    const open = el('button', order.id.slice(0, 8));
    open.type = 'button';
    open.setAttribute('aria-label', `Follow order ${order.id.slice(0, 8)}`);
    open.onclick = () => select(order);
    const idCell = el('td');
    idCell.append(open);
    const status = el('td');
    status.append(el('span', order.status, `tag ${order.status}`));
    row.append(idCell, el('td', order.customerName), el('td', order.email),
      el('td', order.totalPrice.toFixed(2), 'num'),
      el('td', new Date(order.createdAt).toLocaleTimeString()), status);
    return row;
  }));
  $('empty').hidden = result.body.items.length > 0;
  markSelected();
}

/* ---------- actions ---------- */

function showErrors(messages) {
  $('errors').replaceChildren(...messages.map(message => el('p', message)));
}

function messagesFrom({ status, body }) {
  if (status === 429) return ['Too many orders from your address. Wait a minute and try again.'];
  if (Array.isArray(body?.errors)) return body.errors;
  if (body?.error) return [body.error];
  return ['The order service did not respond. Try again in a moment.'];
}

$('form').addEventListener('submit', async event => {
  event.preventDefault();
  const button = event.submitter ?? $('form').querySelector('button');
  const data = new FormData(event.target);
  const totalPrice = Number(data.get('totalPrice'));
  showErrors([]);
  if (!data.get('totalPrice').trim() || !Number.isFinite(totalPrice)) {
    showErrors(['Enter the total as a number, for example 149.99.']);
    return;
  }

  button.disabled = true;
  try {
    const result = await api('/api/orders', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ customerName: data.get('customerName'), email: data.get('email'), totalPrice })
    });
    if (result.ok) {
      await select(result.body, result.headers.get('X-Correlation-ID'));
      await loadOrders();
    } else {
      showErrors(messagesFrom(result));
    }
  } catch {
    showErrors(['Could not reach the gateway. Check your connection and try again.']);
  } finally {
    button.disabled = false;
  }
});

$('cancel').addEventListener('click', async () => {
  const watched = current;
  try {
    const result = await api(`/api/orders/${watched.order.id}/cancel`, { method: 'POST' });
    if (watched !== current) return;
    if (result.ok) watched.order = result.body;
    else showErrors(messagesFrom(result));
    renderFlow();
    await loadOrders();
  } catch {
    showErrors(['Could not reach the gateway. Check your connection and try again.']);
  }
});

/* ---------- health ---------- */

async function readStatus(path) {
  try { return (await api(path)).body; } catch { return null; }
}

async function pollHealth() {
  const [orders, notifications] = await Promise.all([
    readStatus('/status/orders'), readStatus('/status/notifications')
  ]);
  const check = name => (orders ?? notifications)?.checks?.[name]?.status === 'Healthy';
  const wasUp = ordersUp;
  ordersUp = !!orders?.checks;
  brokerDown = !!(orders ?? notifications)?.checks && !check('rabbitmq');

  const parts = [
    ['Order service', ordersUp],
    ['RabbitMQ', check('rabbitmq')],
    ['Notification service', !!notifications?.checks],
    ['SQL Server', check('database')]
  ];
  $('health').replaceChildren(...parts.map(([name, up]) =>
    el('li', up ? name : `${name} down`, up ? 'up' : 'down')));

  $('banner').hidden = !brokerDown;
  $('banner').textContent = brokerDown
    ? 'RabbitMQ is down. You can still place orders: events wait in the outbox and are delivered when it returns.'
    : '';
  if (!wasUp && ordersUp) loadOrders();
  if (!isFinished()) renderFlow();
  setTimeout(pollHealth, HEALTH_MS);
}

renderFlow();
loadOrders();
pollHealth();
poll();
