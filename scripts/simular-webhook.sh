#!/usr/bin/env bash
# Envia um webhook assinado (HMAC-SHA256) para a API local, como o gateway faria.
# Uso: ./scripts/simular-webhook.sh pix_0123456789abcdef approved [http://localhost:5080]
set -euo pipefail

GATEWAY_ID="${1:?Informe o id da cobrança (pix_...)}"
STATUS="${2:-approved}"
API_URL="${3:-http://localhost:5080}"

SECRET="${Gateway__WebhookSecret:-}"
if [[ -z "$SECRET" && -f "$(dirname "$0")/../.env" ]]; then
  SECRET="$(grep -E '^\s*Gateway__WebhookSecret=' "$(dirname "$0")/../.env" | head -n1 | cut -d= -f2- | tr -d '"' | xargs)"
fi
[[ -n "$SECRET" ]] || { echo "Defina Gateway__WebhookSecret (variável de ambiente ou .env)." >&2; exit 1; }

BODY="{\"id\":\"$GATEWAY_ID\",\"type\":\"pix\",\"status\":\"$STATUS\"}"
SIGNATURE="sha256=$(printf '%s' "$BODY" | openssl dgst -sha256 -hmac "$SECRET" -hex | sed 's/^.* //')"

echo "POST $API_URL/api/webhooks/juntosefaz"
echo "Corpo: $BODY"
curl -sS -X POST "$API_URL/api/webhooks/juntosefaz" \
  -H "Content-Type: application/json" \
  -H "X-Webhook-Signature: $SIGNATURE" \
  --data "$BODY"
echo
