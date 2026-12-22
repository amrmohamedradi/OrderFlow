'use strict';

const $ = id => document.getElementById(id);
const POLL_MS = 700;
const HEALTH_MS = 4000;

let current = null;      // { order, notification, traceId }
let products = [];
let attempt = null;      // { body, key }: resending the same form reuses the key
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
    return ['Order saved', 'Stock reserved', 'Email sent', 'Order confirmed']
      .map((title, i) => ({ title, state: '', detail: i ? '' : 'Place an order to start.' }));
  }
  const { order, notification } = current;
  const cancelled = order.status === 'Cancelled';
  const sent = notification?.status === 'Sent';
  const emailFailed = notification?.status === 'Failed';
  // The saga's step says how far the order got; a cancelled order keeps no history of it.
  const reserved = ['NotifyingCustomer', 'Completed'].includes(order.step) || sent || emailFailed;
  const took = sent ? new Date(notification.sentAt) - new Date(order.createdAt) : 0;

  return [
    { title: 'Order saved', state: 'done', detail: 'Order and event committed in one database transaction.' },
    {
      title: 'Stock reserved',
      state: reserved ? 'done' : cancelled ? 'failed' : 'active',
      detail: reserved ? (cancelled ? 'Reserved, then given back.' : 'The inventory service set the items aside.')
        : cancelled ? 'Nothing was reserved.'
        : brokerDown ? 'RabbitMQ is down. The event is safe in the outbox.'
        : 'Waiting for the inventory service.'
    },
    {
      title: 'Email sent',
      state: sent ? 'done' : emailFailed ? 'failed' : reserved && !cancelled ? 'active' : '',
      detail: sent ? `Sent ${took < 1000 ? took + ' ms' : (took / 1000).toFixed(1) + ' s'} after the order was placed.`
        : emailFailed ? 'Gave up after 4 attempts.'
        : reserved && !cancelled ? 'Sending. A failed email is tried 4 times.' : ''
    },
    {
      title: cancelled ? 'Order cancelled' : 'Order confirmed',
      state: order.status === 'Confirmed' ? 'done' : cancelled ? 'failed' : sent ? 'active' : '',
      detail: order.status === 'Confirmed' ? 'Every step succeeded.' : cancelled ? order.cancellationReason ?? '' : ''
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
    ['Placed at', new Date(current.order.createdAt).toLocaleString()]
  ] : [];
  $('trace').replaceChildren(...rows.flatMap(([k, v]) => [el('dt', k), el('dd', v)]));
  if (current?.traceId) {
    const value = el('dd');
    if (location.hostname === 'localhost') {   // Jaeger is only published on this machine
      const link = el('a', current.traceId);
      link.href = `http://localhost:16686/trace/${current.traceId}`;
      link.target = '_blank';
      value.append(link);
    } else value.textContent = current.traceId;
    $('trace').append(el('dt', 'Trace'), value);
  }
  $('trace').hidden = !current;
  $('cancel').hidden = current?.order.status !== 'Pending';
}

const isFinished = () => !current || current.order.status !== 'Pending';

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
        if (isFinished()) await Promise.all([loadOrders(), loadProducts()]);
      }
    } catch { /* gateway unreachable: the health bar reports it, keep polling */ }
  }
  setTimeout(poll, POLL_MS);
}

async function select(order, traceId) {
  const selection = current = { order, notification: null, traceId };
  renderFlow();
  markSelected();
  try {
    const [detail, notification] = await Promise.all([
      api(`/api/orders/${order.id}`), api(`/api/notifications/${order.id}`)
    ]);
    if (selection !== current) return;
    if (detail.ok) current.order = detail.body;
    if (notification.ok) current.notification = notification.body;
    renderFlow();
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
    row.append(idCell, el('td', order.customerName), el('td', `${order.quantity} × ${productName(order.sku)}`),
      el('td', order.totalPrice.toFixed(2), 'num'),
      el('td', new Date(order.createdAt).toLocaleTimeString()), status);
    return row;
  }));
  $('empty').hidden = result.body.items.length > 0;
  markSelected();
}

/* ---------- products ---------- */

const productName = sku => products.find(p => p.sku === sku)?.name ?? sku;

const totalCents = () => {
  const product = products.find(p => p.sku === $('sku').value);
  return product ? Math.round(product.unitPrice * 100) * (Number($('quantity').value) || 0) : 0;
};

const renderTotal = () => { $('total').textContent = (totalCents() / 100).toFixed(2); };

async function loadProducts() {
  let result;
  try { result = await api('/api/products'); } catch { return; }
  if (!result.ok) return;
  products = result.body;
  const chosen = $('sku').value;
  $('sku').replaceChildren(...products.map(p => {
    const option = el('option', `${p.name}: ${p.available} left`);
    option.value = p.sku;
    return option;
  }));
  if (chosen) $('sku').value = chosen;
  renderTotal();
}

$('sku').addEventListener('change', renderTotal);
$('quantity').addEventListener('input', renderTotal);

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
  showErrors([]);
  const quantity = Number(data.get('quantity'));
  if (!Number.isInteger(quantity) || quantity < 1) {
    showErrors(['Enter a quantity of 1 or more.']);
    return;
  }
  const body = JSON.stringify({
    customerName: data.get('customerName'), email: data.get('email'),
    sku: data.get('sku'), quantity, totalPrice: totalCents() / 100
  });
  // randomUUID needs HTTPS or localhost; without it the order is simply sent with no key.
  if (attempt?.body !== body) attempt = { body, key: crypto.randomUUID?.() };

  button.disabled = true;
  try {
    const result = await api('/api/orders', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', ...(attempt.key && { 'Idempotency-Key': attempt.key }) },
      body
    });
    if (result.ok) {
      attempt = null;
      await select(result.body, result.headers.get('X-Trace-Id'));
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
  const [orders, inventory, notifications] = await Promise.all([
    readStatus('/status/orders'), readStatus('/status/inventory'), readStatus('/status/notifications')
  ]);
  const check = name => (orders ?? notifications)?.checks?.[name]?.status === 'Healthy';
  const wasUp = ordersUp;
  ordersUp = !!orders?.checks;
  brokerDown = !!(orders ?? notifications)?.checks && !check('rabbitmq');

  const parts = [
    ['Order service', ordersUp],
    ['Inventory service', !!inventory?.checks],
    ['Notification service', !!notifications?.checks],
    ['RabbitMQ', check('rabbitmq')],
    ['SQL Server', check('database')]
  ];
  $('health').replaceChildren(...parts.map(([name, up]) =>
    el('li', up ? name : `${name} down`, up ? 'up' : 'down')));

  $('banner').hidden = !brokerDown;
  $('banner').textContent = brokerDown
    ? 'RabbitMQ is down. You can still place orders: events wait in the outbox and are delivered when it returns.'
    : '';
  if (!wasUp && ordersUp) loadOrders();
  if (!products.length) loadProducts().then(loadOrders);
  if (!isFinished()) renderFlow();
  setTimeout(pollHealth, HEALTH_MS);
}

renderFlow();
loadProducts().then(loadOrders);
pollHealth();
poll();
