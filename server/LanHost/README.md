# PaiSho.LanHost

LAN-only authoritative host for Harmonic Journey phone play.

- Binds `0.0.0.0:5080`
- Serves a browser client from `wwwroot/`
- Owns match state; validates with Domain (`Assets/PaiSho/Runtime/Domain`)
- WebSocket push at `/v1/matches/{id}/ws`
- HTTP contract follows `docs/match-lifecycle-api.md` (LAN uses `playerId` bearer instead of JWT)

## Run

```bash
export PATH="$HOME/.dotnet:$PATH"
cd server/LanHost
dotnet run
```

Phones on the same Wi-Fi open `http://<mac-lan-ip>:5080/`.

First join → Host, second → Opponent, further → spectators (read-only).

Host alone can `POST /v1/matches/{id}/start-vs-computer` to seat a Domain legal-move AI as Opponent.
