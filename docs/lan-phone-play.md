# LAN phone play (Harmonic Journey)

Two phones on the same Wi-Fi play against each other — or one phone plays Host vs the computer. The Mac runs an authoritative host; phones are browser clients.

## Start the host (Mac)

```bash
export PATH="$HOME/.dotnet:$PATH"
cd server/LanHost
dotnet run
```

Binds `0.0.0.0:5080`. On start it prints LAN URLs (including `en0`).

Optional smoke (after start):

```bash
./smoke.sh http://127.0.0.1:5080
```

## Phone URL pattern

```text
http://<lan-ip>:5080/
```

Example on this network: `http://10.0.0.69:5080/`

Open that in Safari/Chrome on each phone (same Wi-Fi as the Mac). Tap **Join match**.

## Seat assignment

| Join order | Seat | Role |
|---|---|---|
| 1st | `host` | Player (moves when it is Host’s turn) |
| 2nd | `opponent` | Player (human hotseat) |
| 3rd+ | `spectator` | Read-only live board (WebSocket); cannot submit moves |

Reconnect with the same `playerId` (stored in the phone’s `localStorage`) keeps the seat.

## Solo vs computer

When only the Host phone has joined (`status: waiting`, Opponent seat open):

1. Host sees **Start vs Computer** on the table.
2. Tap it → server fills Opponent with the LAN computer (`playerId` `ai_computer`, seat role `ai`) and starts Spring.
3. Host plays as usual; after each Host action the server plays the Opponent turn(s) with a simple Domain legal-move picker and returns the post-AI snapshot.

If a second phone joins **before** Host starts vs computer, it claims Opponent as a human seat, Spring starts for hotseat, and solo start is disabled for that match (`canStartVsComputer: false`). A join after the computer is seated is a spectator.

LAN-only route (does not change `docs/match-lifecycle-api.md` create/join/moves):

```http
POST /v1/matches/{matchId}/start-vs-computer
Authorization: Bearer <hostPlayerId>
```

## What the server owns

- Match state and move validation via Domain (`PlacementRules`, `MovementRules`, `CaptureRules`, `VictoryRules`) — not JS rules, not Unity Netcode.
- HTTP routes from `docs/match-lifecycle-api.md` under `/v1/matches…` (LAN auth = `Bearer <playerId>`), plus the solo start route above.
- Real-time push on `ws://<lan-ip>:5080/v1/matches/<matchId>/ws`.
- Computer Opponent turns (when seated) — Unity `AiController` is not used; LanHost picks a random legal Domain place/move.

One match at a time. **New match (host)** on the client (or `POST /v1/matches`) resets the slot.

## Limits

- LAN only — do not deploy this to the public site / R2.
- Computer opponent is a random legal-move picker (no Unity AI scorer / study library).
- Browser board client (not the Unity WebGL build as authority).
- Spring opening + Play turns; portfolio core rules (`HouseExtras` off). Full accent/port UX is thinner than the Unity scene.
