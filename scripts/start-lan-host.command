#!/bin/bash
# Harmonic Journey — one-click LAN host for phone play.
# Double-click from Desktop (or run from Terminal). Leaves the server running.

set -u

export PATH="$HOME/.dotnet:$PATH"

SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
# Prefer the real path when this file is reached via Desktop symlink.
if command -v realpath >/dev/null 2>&1; then
  SCRIPT_DIR="$(cd "$(dirname "$(realpath "$0")")" && pwd)"
elif [[ -L "$0" ]]; then
  SCRIPT_DIR="$(cd "$(dirname "$(readlink "$0")")" && pwd)"
fi

REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
LANHOST="$REPO_ROOT/server/LanHost"
PORT=5080
LOG_FILE="${TMPDIR:-/tmp}/harmonic-journey-lanhost.log"
PID_FILE="${TMPDIR:-/tmp}/harmonic-journey-lanhost.pid"

cd "$LANHOST" || {
  echo "LanHost project not found at: $LANHOST" >&2
  osascript -e 'display dialog "LanHost project not found.\nExpected under Desktop/PaiSho/PaiSho/server/LanHost" buttons {"OK"} default button 1 with title "Harmonic Journey LAN" with icon stop' >/dev/null 2>&1 || true
  exit 1
}

port_listening() {
  lsof -nP -iTCP:"$PORT" -sTCP:LISTEN >/dev/null 2>&1
}

detect_lan_ip() {
  local ip=""
  ip="$(ipconfig getifaddr en0 2>/dev/null || true)"
  if [[ -n "$ip" ]]; then
    printf '%s\n' "$ip"
    return 0
  fi
  # Fallback: first non-loopback IPv4 on a live interface.
  ifconfig 2>/dev/null | awk '
    /^[a-z]/ { iface=$1; sub(":$","",iface) }
    /inet / && $2 != "127.0.0.1" {
      print $2
      exit
    }'
}

LAN_IP="$(detect_lan_ip)"
if [[ -z "$LAN_IP" ]]; then
  LAN_IP="(no Wi-Fi IPv4 — check Wi-Fi)"
  PHONE_URL="http://<lan-ip>:${PORT}/"
else
  PHONE_URL="http://${LAN_IP}:${PORT}/"
fi
LOCAL_URL="http://127.0.0.1:${PORT}/"

STARTED_NOW=0
if port_listening; then
  echo "LanHost already listening on :${PORT} — reusing it."
else
  if ! command -v dotnet >/dev/null 2>&1; then
    echo "dotnet not found on PATH (expected ~/.dotnet)." >&2
    osascript -e 'display dialog "dotnet not found.\nInstall .NET SDK or ensure ~/.dotnet is on PATH." buttons {"OK"} default button 1 with title "Harmonic Journey LAN" with icon stop' >/dev/null 2>&1 || true
    exit 1
  fi

  echo "Starting LanHost (dotnet run) in $LANHOST …"
  # nohup so closing this Terminal window does not kill the host.
  nohup dotnet run >>"$LOG_FILE" 2>&1 &
  echo $! >"$PID_FILE"
  STARTED_NOW=1

  echo -n "Waiting for :${PORT}"
  for _ in $(seq 1 90); do
    if port_listening; then
      echo " — up."
      break
    fi
    echo -n "."
    sleep 0.5
  done
  echo

  if ! port_listening; then
    echo "LanHost did not open :${PORT}. See log: $LOG_FILE" >&2
    osascript -e "display dialog \"LanHost failed to start on :${PORT}.\nCheck log:\n${LOG_FILE}\" buttons {\"OK\"} default button 1 with title \"Harmonic Journey LAN\" with icon stop" >/dev/null 2>&1 || true
    exit 1
  fi
fi

open "$LOCAL_URL" >/dev/null 2>&1 || true

# Terminal banner (big / obvious)
clear 2>/dev/null || true
cat <<EOF

╔══════════════════════════════════════════════════════════╗
║           Harmonic Journey — LAN phone play              ║
╠══════════════════════════════════════════════════════════╣
║                                                          ║
║   PHONE URL (type this in Safari on your phone):         ║
║                                                          ║
║      ${PHONE_URL}
║                                                          ║
║   Same Wi-Fi as this Mac. Tap Join match.                ║
║   Mac browser opened: ${LOCAL_URL}
║                                                          ║
╚══════════════════════════════════════════════════════════╝

EOF

if [[ "$STARTED_NOW" -eq 1 ]]; then
  echo "Server started (PID $(cat "$PID_FILE" 2>/dev/null || echo '?')). Logs: $LOG_FILE"
else
  echo "Server was already running. Logs (if started via this shortcut): $LOG_FILE"
fi
echo "Closing this window will NOT stop the server."
echo "To stop later:  lsof -nP -iTCP:${PORT} -sTCP:LISTEN"
echo

# On-screen reminder (dialog auto-dismisses; shorter when not interactive)
DIALOG_SECS=180
if [[ ! -t 0 ]]; then
  DIALOG_SECS=5
fi
osascript >/dev/null 2>&1 <<EOF || true
display dialog "Phone URL — type this in Safari on your phone:

${PHONE_URL}

Same Wi-Fi as this Mac. Tap Join match.
Mac browser opened to ${LOCAL_URL}" buttons {"Got it"} default button 1 with title "Harmonic Journey LAN" giving up after ${DIALOG_SECS}
EOF

# Keep Terminal open with live logs when we started the process; otherwise pause briefly.
if [[ ! -t 0 ]]; then
  exit 0
fi
if [[ "$STARTED_NOW" -eq 1 && -f "$LOG_FILE" ]]; then
  echo "—— live log (Ctrl+C leaves the server running) ——"
  tail -n 40 -f "$LOG_FILE"
else
  echo "Press Return to close this window (server keeps running)…"
  read -r _ || true
fi
