#!/usr/bin/env bash
# Smoke: two-seat hotseat + Host-alone start-vs-computer.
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
python3 -c 'import json,sys; s=json.load(sys.stdin)["snapshot"]; assert s["canStartVsComputer"] is True; print("canStartVsComputer", s["canStartVsComputer"])' <<<"$HOST"

echo "== join opponent =="
OPP=$(curl -sf -X POST "$BASE/v1/matches/$MID/join" -H 'Content-Type: application/json' -d '{}')
OID=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["playerId"])' <<<"$OPP")
echo "opponent=$OID"

SNAP=$(python3 -c 'import json,sys; print(json.dumps(json.load(sys.stdin)["snapshot"]))' <<<"$OPP")
VER=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["version"])' <<<"$SNAP")
DRAW=$(python3 -c 'import json,sys; s=json.load(sys.stdin); print(s["springDraw"]["host"])' <<<"$SNAP")
LEGAL=$(python3 -c 'import json,sys; s=json.load(sys.stdin); print(s["legalCoords"][0])' <<<"$SNAP")
python3 -c 'import json,sys; s=json.load(sys.stdin); assert s["canStartVsComputer"] is False; assert s["opponentIsAi"] is False' <<<"$SNAP"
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

echo "== new match for solo AI =="
NEW=$(curl -sf -X POST "$BASE/v1/matches" -H 'Content-Type: application/json' -d '{"mode":"realtime","ruleset":"garden-v1","seatAssignment":"open"}')
MID2=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["matchId"])' <<<"$NEW")
HOST2=$(curl -sf -X POST "$BASE/v1/matches/$MID2/join" -H 'Content-Type: application/json' -d '{}')
HID2=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["playerId"])' <<<"$HOST2")
echo "solo_host=$HID2 match=$MID2"

echo "== start vs computer =="
AI=$(curl -sf -X POST "$BASE/v1/matches/$MID2/start-vs-computer" \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer $HID2" \
  -d "{\"playerId\":\"$HID2\"}")
python3 -c 'import json,sys; s=json.load(sys.stdin); assert s["status"]=="spring"; assert s["opponentIsAi"] is True; assert s["canStartVsComputer"] is False; assert s["seats"][1]["role"]=="ai"; print(s["status"], s["currentSeat"], s["opponentIsAi"], s["springDraw"]["host"])' <<<"$AI"

VER2=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["version"])' <<<"$AI")
DRAW2=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["springDraw"]["host"])' <<<"$AI")
LEGAL2=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["legalCoords"][0])' <<<"$AI")

echo "== host place then AI auto-reply =="
MOVE2=$(curl -sf -X POST "$BASE/v1/matches/$MID2/moves" \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer $HID2" \
  -d "{\"version\":$VER2,\"playerId\":\"$HID2\",\"action\":{\"type\":\"place\",\"pieceType\":\"$DRAW2\",\"toCoord\":$LEGAL2}}")
python3 -c 'import json,sys; s=json.load(sys.stdin)["snapshot"]; assert s["springPlacements"]>=2; assert s["currentSeat"]=="host"; assert len(s["board"]["pieces"])>=2; print("after_ai", s["status"], s["currentSeat"], s["springPlacements"], len(s["board"]["pieces"]), s["lastEvent"])' <<<"$MOVE2"

echo "== second join after AI is spectator =="
SPEC=$(curl -sf -X POST "$BASE/v1/matches/$MID2/join" -H 'Content-Type: application/json' -d '{}')
python3 -c 'import json,sys; j=json.load(sys.stdin); assert j["role"]=="spectator"; print("spectator_ok", j["seat"])' <<<"$SPEC"

echo "SMOKE_OK"
