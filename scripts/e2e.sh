#!/usr/bin/env bash
# End-to-end check against a running stack, through the gateway: one order that succeeds in
# every service and comes back Confirmed, and one the saga rejects because there is no stock.
set -euo pipefail
BASE="${1:-http://localhost:5000}"

# place SKU QUANTITY: prints the order's path
place() {
  curl -fsS -D - -o /dev/null -X POST "$BASE/api/orders" -H 'Content-Type: application/json' \
    -d "{\"customerName\":\"E2E\",\"email\":\"e2e@example.com\",\"totalPrice\":10,\"sku\":\"$1\",\"quantity\":$2}" \
    | tr -d '\r' | awk 'tolower($1)=="location:"{print $2}'
}

# expect PATH STATUS: waits until the order reaches that status
expect() {
  local status
  for _ in $(seq 1 30); do
    status=$(curl -fsS "$BASE$1" | sed -E 's/.*"status":"([^"]+)".*/\1/')
    [ "$status" = "$2" ] && { echo "$1 is $2"; return 0; }
    sleep 1
  done
  echo "$1 is $status after 30s, expected $2" >&2
  return 1
}

order=$(place MOUSE 1)
expect "$order" Confirmed
curl -fsS "$BASE/api/notifications/${order##*/}" | grep -q '"status":"Sent"'

# More than is in stock: the saga must reject it.
expect "$(place CONSOLE 100)" Cancelled
