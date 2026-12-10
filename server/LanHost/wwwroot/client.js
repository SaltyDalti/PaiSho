(() => {
  const STRIDE = 20;
  const STORAGE_KEY = "hj_lan_player";

  const els = {
    meta: document.getElementById("meta"),
    lobby: document.getElementById("lobby"),
    lobbyNote: document.getElementById("lobbyNote"),
    joinBtn: document.getElementById("joinBtn"),
    table: document.getElementById("table"),
    seatBadge: document.getElementById("seatBadge"),
    turnLine: document.getElementById("turnLine"),
    drawLine: document.getElementById("drawLine"),
    soloStart: document.getElementById("soloStart"),
    startAiBtn: document.getElementById("startAiBtn"),
    board: document.getElementById("board"),
    hand: document.getElementById("hand"),
    message: document.getElementById("message"),
    resignBtn: document.getElementById("resignBtn"),
    newMatchBtn: document.getElementById("newMatchBtn"),
  };

  /** @type {{ matchId: string, seat: string, playerId: string, role: string } | null} */
  let identity = loadIdentity();
  /** @type {any} */
  let match = null;
  /** @type {string | null} */
  let selectedPieceType = null;
  /** @type {string | null} */
  let selectedPieceId = null;
  /** @type {WebSocket | null} */
  let socket = null;

  const abbrev = {
    Jasmine: "Ja", Rose: "Ro", Lily: "Li", Jade: "Jd",
    Chrysanthemum: "Ch", Rhododendron: "Rh", Boat: "Bo", Rock: "Rk",
    Knotweed: "Kw", Wheel: "Wh", Lotus: "Lo", Orchid: "Or",
  };

  els.joinBtn.addEventListener("click", () => joinMatch());
  els.startAiBtn.addEventListener("click", () => startVsComputer());
  els.resignBtn.addEventListener("click", () => submitAction({ type: "resign" }));
  els.newMatchBtn.addEventListener("click", () => createMatch());

  boot();

  async function boot() {
    try {
      match = await api("GET", "/v1/match");
      render();
      if (identity && identity.matchId === match.matchId) {
        showTable();
        connectWs(match.matchId);
        els.lobbyNote.textContent = `Rejoined as ${identity.seat}.`;
      } else {
        els.meta.textContent = `Match ${match.matchId} · ${match.status}`;
      }
    } catch (err) {
      els.meta.textContent = "Host unreachable";
      els.lobbyNote.textContent = String(err.message || err);
    }
  }

  async function createMatch() {
    match = (await api("POST", "/v1/matches", {
      mode: "realtime",
      ruleset: "garden-v1",
      seatAssignment: "open",
    })).snapshot;
    identity = null;
    saveIdentity(null);
    selectedPieceId = null;
    selectedPieceType = null;
    showLobby();
    render();
    setMessage("New match created. Phones should Join again.");
  }

  async function joinMatch() {
    if (!match) match = await api("GET", "/v1/match");
    const body = identity && identity.matchId === match.matchId
      ? { playerId: identity.playerId }
      : {};
    const joined = await api("POST", `/v1/matches/${match.matchId}/join`, body);
    identity = {
      matchId: joined.matchId,
      seat: joined.seat,
      playerId: joined.playerId,
      role: joined.role,
    };
    saveIdentity(identity);
    match = joined.snapshot;
    showTable();
    connectWs(match.matchId);
    render();
    if (identity.seat === "host" && match.status === "waiting" && match.canStartVsComputer) {
      setMessage("Waiting for a second phone — or Start vs Computer.");
    }
  }

  async function startVsComputer() {
    if (!identity || !match || identity.seat !== "host") return;
    setMessage("");
    try {
      match = await api("POST", `/v1/matches/${match.matchId}/start-vs-computer`, {
        playerId: identity.playerId,
      }, {
        Authorization: `Bearer ${identity.playerId}`,
      });
      render();
      setMessage("Computer seated as Opponent. Place your spring flower.");
    } catch (err) {
      setMessage(err.message || String(err));
      try {
        match = await api("GET", `/v1/matches/${match.matchId}`);
        render();
      } catch (_) { /* ignore */ }
    }
  }

  function connectWs(matchId) {
    if (socket) {
      try { socket.close(); } catch (_) { /* ignore */ }
    }
    const proto = location.protocol === "https:" ? "wss" : "ws";
    socket = new WebSocket(`${proto}://${location.host}/v1/matches/${matchId}/ws`);
    socket.addEventListener("message", (ev) => {
      let msg;
      try { msg = JSON.parse(ev.data); } catch { return; }
      if (msg.match) {
        match = msg.match;
        render();
      }
      if (msg.type === "rejected") {
        setMessage(msg.reason || msg.code || "rejected");
      }
    });
    socket.addEventListener("close", () => {
      els.meta.textContent = `${els.meta.textContent} · socket closed — refresh if needed`;
    });
  }

  function showTable() {
    els.lobby.classList.add("hidden");
    els.table.classList.remove("hidden");
  }

  function showLobby() {
    els.lobby.classList.remove("hidden");
    els.table.classList.add("hidden");
  }

  function render() {
    if (!match) return;
    els.meta.textContent = `${match.matchId} · v${match.version} · ${match.status}`;

    if (!identity) return;

    els.seatBadge.textContent = identity.role === "spectator"
      ? "Spectator"
      : `You are ${capitalize(identity.seat)}`;
    els.seatBadge.className = `seat-badge ${identity.seat}`;

    const yourTurn = match.currentSeat === identity.seat && identity.role === "player";
    const phase = match.phase || "?";
    const waitingOnAi = match.opponentIsAi && match.currentSeat === "opponent";
    els.turnLine.textContent = match.status === "finished"
      ? `Finished — winner: ${match.winnerSeat || "?"}`
      : match.status === "waiting"
        ? (identity.seat === "host"
          ? "Waiting for Opponent — or start vs Computer"
          : "Waiting for both seats…")
        : `${phase} · turn ${match.turnNumber} · ${
            yourTurn ? "Your turn"
              : waitingOnAi ? "Computer playing…"
              : `Waiting on ${match.currentSeat}`
          }`;

    const showSolo = identity.seat === "host"
      && identity.role === "player"
      && match.status === "waiting"
      && !!match.canStartVsComputer;
    els.soloStart.classList.toggle("hidden", !showSolo);

    if (match.phase === "Spring") {
      const draw = match.springDraw?.[identity.seat];
      const currentDraw = match.springDraw?.[match.currentSeat];
      els.drawLine.textContent = yourTurn && draw
        ? `Spring draw: place ${draw} (${match.springPlacements}/${match.springPlacementsTarget})`
        : `Spring ${match.springPlacements}/${match.springPlacementsTarget}` +
          (currentDraw ? ` · ${match.currentSeat} drew ${currentDraw}` : "");
      selectedPieceType = yourTurn ? (draw || null) : null;
    } else if (match.phase === "Play") {
      els.drawLine.textContent = yourTurn
        ? "Play: pick a hand tile to place, or a board tile to move."
        : "Play in progress.";
    } else {
      els.drawLine.textContent = match.lastEvent || "";
    }

    renderBoard(yourTurn);
    renderHand(yourTurn);
  }

  function renderBoard(yourTurn) {
    const svg = els.board;
    svg.innerHTML = "";
    const NS = "http://www.w3.org/2000/svg";
    const size = 760;
    const cx = size / 2;
    const cy = size / 2;
    const scale = 34;

    const legal = new Set(
      yourTurn && Array.isArray(match.legalCoords) ? match.legalCoords : []
    );
    const moveTargets = new Set();
    if (yourTurn && selectedPieceId && match.legalMoves?.[selectedPieceId]) {
      for (const c of match.legalMoves[selectedPieceId]) moveTargets.add(c);
    }

    const points = [];
    for (let z = -9; z <= 9; z++) {
      for (let x = -9; x <= 9; x++) {
        if (Math.abs(x) + Math.abs(z) > 12) continue;
        const coord = (z + 9) * STRIDE + (x + 9);
        points.push({ x, z, coord });
      }
    }

    for (const p of points) {
      const circle = document.createElementNS(NS, "circle");
      const px = cx + p.x * scale;
      const py = cy - p.z * scale;
      circle.setAttribute("cx", String(px));
      circle.setAttribute("cy", String(py));
      circle.setAttribute("r", "9");
      const isLegalPlace = yourTurn && match.phase === "Spring" && legal.has(p.coord);
      const isLegalPlayPlace = yourTurn && match.phase === "Play" && selectedPieceType && legal.has(p.coord) && !selectedPieceId;
      const isLegalMoveTo = yourTurn && moveTargets.has(p.coord);
      const active = isLegalPlace || isLegalPlayPlace || isLegalMoveTo;
      circle.setAttribute("class", active ? "point legal" : "point");
      circle.dataset.coord = String(p.coord);
      if (active) {
        circle.addEventListener("click", () => onPointClick(p.coord));
      }
      svg.appendChild(circle);
    }

    for (const piece of match.board?.pieces || []) {
      const { x, z } = fromCoord(piece.coord);
      const px = cx + x * scale;
      const py = cy - z * scale;
      const g = document.createElementNS(NS, "g");
      const disc = document.createElementNS(NS, "circle");
      disc.setAttribute("cx", String(px));
      disc.setAttribute("cy", String(py));
      disc.setAttribute("r", "14");
      const selected = selectedPieceId === piece.id;
      disc.setAttribute("class", `tile ${piece.seat}${selected ? " selected" : ""}`);
      g.appendChild(disc);

      const label = document.createElementNS(NS, "text");
      label.setAttribute("x", String(px));
      label.setAttribute("y", String(py));
      label.setAttribute("class", `tile-label ${piece.seat}`);
      label.textContent = abbrev[piece.type] || piece.type.slice(0, 2);
      g.appendChild(label);

      if (yourTurn && match.phase === "Play" && piece.seat === identity.seat && match.legalMoves?.[piece.id]) {
        disc.style.pointerEvents = "auto";
        disc.style.cursor = "pointer";
        disc.addEventListener("click", (ev) => {
          ev.stopPropagation();
          selectedPieceId = piece.id;
          selectedPieceType = null;
          setMessage("");
          render();
        });
      }

      svg.appendChild(g);
    }
  }

  function renderHand(yourTurn) {
    els.hand.innerHTML = "";
    if (!identity || identity.role !== "player" || match.phase !== "Play") return;
    const tiles = match.hands?.[identity.seat] || [];
    for (const type of tiles) {
      const btn = document.createElement("button");
      btn.type = "button";
      btn.className = `chip${selectedPieceType === type && !selectedPieceId ? " active" : ""}`;
      btn.textContent = type;
      btn.disabled = !yourTurn;
      btn.addEventListener("click", () => {
        if (!yourTurn) return;
        selectedPieceType = type;
        selectedPieceId = null;
        setMessage(`Placing ${type} — tap an empty point.`);
        render();
      });
      els.hand.appendChild(btn);
    }
  }

  async function onPointClick(coord) {
    if (!identity || identity.role !== "player") return;
    if (match.currentSeat !== identity.seat) {
      setMessage("Not your turn.");
      return;
    }

    if (match.phase === "Spring") {
      const draw = match.springDraw?.[identity.seat];
      if (!draw) {
        setMessage("No spring flower drawn.");
        return;
      }
      await submitAction({ type: "place", pieceType: draw, toCoord: coord });
      return;
    }

    if (match.phase === "Play") {
      if (selectedPieceId) {
        await submitAction({
          type: "move",
          pieceId: selectedPieceId,
          toCoord: coord,
        });
        selectedPieceId = null;
        return;
      }
      if (selectedPieceType) {
        await submitAction({
          type: "place",
          pieceType: selectedPieceType,
          toCoord: coord,
        });
        selectedPieceType = null;
        return;
      }
      setMessage("Select a hand tile or one of your board tiles first.");
    }
  }

  async function submitAction(action) {
    if (!identity || !match) return;
    setMessage("");
    try {
      const result = await api("POST", `/v1/matches/${match.matchId}/moves`, {
        version: match.version,
        playerId: identity.playerId,
        action,
      }, {
        Authorization: `Bearer ${identity.playerId}`,
      });
      match = result.snapshot;
      render();
    } catch (err) {
      setMessage(err.message || String(err));
      try {
        match = await api("GET", `/v1/matches/${match.matchId}`);
        render();
      } catch (_) { /* ignore */ }
    }
  }

  async function api(method, path, body, headers = {}) {
    const res = await fetch(path, {
      method,
      headers: {
        "Content-Type": "application/json",
        ...headers,
      },
      body: body === undefined ? undefined : JSON.stringify(body),
    });
    const text = await res.text();
    let data = null;
    try { data = text ? JSON.parse(text) : null; } catch { data = { raw: text }; }
    if (!res.ok) {
      const reason = data?.reason || data?.code || res.statusText;
      throw new Error(reason);
    }
    return data;
  }

  function fromCoord(coord) {
    return {
      x: (coord % STRIDE) - 9,
      z: Math.floor(coord / STRIDE) - 9,
    };
  }

  function capitalize(s) {
    return s ? s.charAt(0).toUpperCase() + s.slice(1) : s;
  }

  function setMessage(msg) {
    els.message.textContent = msg || "";
  }

  function loadIdentity() {
    try {
      const raw = localStorage.getItem(STORAGE_KEY);
      return raw ? JSON.parse(raw) : null;
    } catch {
      return null;
    }
  }

  function saveIdentity(value) {
    if (!value) localStorage.removeItem(STORAGE_KEY);
    else localStorage.setItem(STORAGE_KEY, JSON.stringify(value));
  }
})();
