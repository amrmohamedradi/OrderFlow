#!/usr/bin/env bash
# End-to-end check against a running stack: places an order through the gateway and
# waits until it has travelled through RabbitMQ, been emailed, and come back Confirmed.
set -euo pipefail
BASE="${1:-http://localhost:5000}"

location=$(curl -fsS -D - -o /dev/null -X POST "$BASE/api/orders" -H 'Content-Type: application/json' \
  -d '{"customerName":"E2E","email":"e2e@example.com","totalPrice":42.5}' \
  | tr -d '\r' | awk 'tolower($1)=="location:"{print $2}')
echo "Created $location"

for _ in $(seq 1 30); do
  status=$(curl -fsS "$BASE$location" | sed -E 's/.*"status":"([^"]+)".*/\1/')
  if [ "$status" = "Confirmed" ]; then
    curl -fsS "$BASE/api/notifications/${location##*/}" | grep -q '"status":"Sent"'
    echo "Order Confirmed, notification Sent"
    exit 0
  fi
  sleep 1
done
echo "Order is still $status after 30s" >&2
exit 1
