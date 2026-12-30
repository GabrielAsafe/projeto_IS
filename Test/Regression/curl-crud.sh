#!/usr/bin/env bash
# Exemplo reproduzível para o Apêndice A; apenas BD de teste. Bash + curl.
set -euo pipefail
BASE="${SOLID_URL:-http://localhost:8765}/api/solid"
APP="reg-curl-$(date +%s)-$$"
CH="channel"
DR="dr"
SUB="sub"
A="$BASE/$APP"; C="$A/$CH"; D="$C/$DR"; S="$C/subs/$SUB"
# -f faz falhar status >=400; -i deixa visíveis códigos e Location.
cleanup() { curl -sS -X DELETE "$A" >/dev/null || true; }
trap cleanup EXIT

# APPLICATION: Create, Retrieve, Update, Discovery
curl -fsSi -X POST "$BASE" -H 'Content-Type: application/json' -d "{\"res-type\":\"application\",\"resource-name\":\"$APP\",\"resource-desc\":\"Apêndice A\"}"
curl -fsSi -X GET "$A" -H 'Accept: application/json'
curl -fsSi -X PUT "$A" -H 'Content-Type: application/json' -d '{"res-type":"application","resource-desc":"Atualizada"}'
curl -fsSi -X GET "$BASE" -H 'solid-discovery: application'

# CHANNEL: Create, Retrieve, Update, Discovery
curl -fsSi -X POST "$A" -H 'Content-Type: application/json' -d "{\"res-type\":\"channel\",\"resource-name\":\"$CH\",\"resource-desc\":\"Humidade\"}"
curl -fsSi -X GET "$C" -H 'Accept: application/json'
curl -fsSi -X PUT "$C" -H 'Content-Type: application/json' -d '{"res-type":"channel","resource-desc":"Canal atualizado"}'
curl -fsSi -X GET "$A" -H 'solid-discovery: channel'

# DATA-RECORD: Create, Retrieve, Discovery; immutable => no PUT
curl -fsSi -X POST "$C" -H 'Content-Type: application/json' -d "{\"res-type\":\"data-record\",\"resource-name\":\"$DR\",\"content-type\":\"text/plain\",\"content\":\"35\",\"dt-expiration\":\"\"}"
curl -fsSi -X GET "$D" -H 'Accept: application/json'
curl -fsSi -X GET "$C" -H 'solid-discovery: data-record'

# SUBSCRIPTION: Create at channel; Retrieve/Discovery using virtual subs path
# Run a suitable local POST receiver at 9090 if testing notification delivery.
curl -fsSi -X POST "$C" -H 'Content-Type: application/json' -d "{\"res-type\":\"subscription\",\"resource-name\":\"$SUB\",\"evt\":2,\"endpoint\":\"http://localhost:9090/notifications\",\"dt-expiration\":\"\"}"
curl -fsSi -X GET "$S" -H 'Accept: application/json'
curl -fsSi -X GET "$C" -H 'solid-discovery: subscription'

# Discover all resource types at root, and recursive scope at application
for type in application channel data-record subscription; do
  curl -fsSi -X GET "$BASE" -H "solid-discovery: $type"
  curl -fsSi -X GET "$A" -H "solid-discovery: $type"
done
# Leaf discovery must return 200 []
curl -fsSi -X GET "$D" -H 'solid-discovery: data-record'
curl -fsSi -X GET "$S" -H 'solid-discovery: subscription'

# Subscription and data-record DELETE (delete sub first for standalone cURL demo)
curl -fsSi -X DELETE "$S"
curl -fsSi -X DELETE "$D"
# Channel and application DELETE
curl -fsSi -X DELETE "$C"
curl -fsSi -X DELETE "$A"
trap - EXIT
