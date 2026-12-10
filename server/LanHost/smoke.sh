#!/usr/bin/env bash
# Smoke: two seats join, Host places spring flower on own-side Domain point.
set -euo pipefail
BASE="${1:-http://127.0.0.1:5080}"

echo "== health =="
curl -sf "$BASE/health" | tee /tmp/hj-health.json
echo

echo "== match =="
MATCH=$(curl -sf "$BASE/v1/match")
echo "$MATCH" | head -c 300
echo
MID=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["matchId"])' <<<"$MATCH")

echo "== join host =="
HOST=$(curl -sf -X POST "$BASE/v1/matches/$MID/join" -H 'Content-Type: application/json' -d '{}')
HID=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["playerId"])' <<<"$HOST")
echo "host=$HID"

echo "== join opponent =="
OPP=$(curl -sf -X POST "$BASE/v1/matches/$MID/join" -H 'Content-Type: application/json' -d '{}')
OID=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["playerId"])' <<<"$OPP")
echo "opponent=$OID"

SNAP=$(python3 -c 'import json,sys; print(json.dumps(json.load(sys.stdin)["snapshot"]))' <<<"$OPP")
VER=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["version"])' <<<"$SNAP")
DRAW=$(python3 -c 'import json,sys; s=json.load(sys.stdin); print(s["springDraw"]["host"])' <<<"$SNAP")
LEGAL=$(python3 -c 'import json,sys; s=json.load(sys.stdin); print(s["legalCoords"][0])' <<<"$SNAP")
echo "version=$VER draw=$DRAW legal0=$LEGAL"

echo "== host place =="
MOVE=$(curl -sf -X POST "$BASE/v1/matches/$MID/moves" \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer $HID" \
  -d "{\"version\":$VER,\"playerId\":\"$HID\",\"action\":{\"type\":\"place\",\"pieceType\":\"$DRAW\",\"toCoord\":$LEGAL}}")
python3 -c 'import json,sys; s=json.load(sys.stdin)["snapshot"]; print(s["status"], s["phase"], s["currentSeat"], s["springPlacements"], len(s["board"]["pieces"]))' <<<"$MOVE"

echo "== opponent cannot move on host leftover version =="
code=$(curl -s -o /tmp/hj-rej.json -w "%{http_code}" -X POST "$BASE/v1/matches/$MID/moves" \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer $OID" \
  -d "{\"version\":$VER,\"playerId\":\"$OID\",\"action\":{\"type\":\"place\",\"pieceType\":\"Rose\",\"toCoord\":$LEGAL}}")
echo "reject_status=$code $(cat /tmp/hj-rej.json)"

echo "SMOKE_OK"