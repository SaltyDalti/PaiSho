# LAN phone play (Harmonic Journey)

Two phones on the same Wi-Fi play against each other. The Mac runs an authoritative host; phones are browser clients.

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
| 2nd | `opponent` | Player |
| 3rd+ | `spectator` | Read-only live board (WebSocket); cannot submit moves |

Reconnect with the same `playerId` (stored in the phone’s `localStorage`) keeps the seat.

## What the server owns

- Match state and move validation via Domain (`PlacementRules`, `MovementRules`, `CaptureRules`, `VictoryRules`) — not JS rules, not Unity Netcode.
- HTTP routes from `docs/match-lifecycle-api.md` under `/v1/matches…` (LAN auth = `Bearer <playerId>`).
- Real-time push on `ws://<lan-ip>:5080/v1/matches/<matchId>/ws`.

One match at a time. **New match (host)** on the client (or `POST /v1/matches`) resets the slot.

## Limits

- LAN only — do not deploy this to the public site / R2.
- No AI opponent.
- Browser board client (not the Unity WebGL build as authority).
- Spring opening + Play turns; portfolio core rules (`HouseExtras` off). Full accent/port UX is thinner than the Unity scene.
