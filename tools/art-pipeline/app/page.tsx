"use client";

import { useCallback, useEffect, useMemo, useState } from "react";

type Slot = {
  id: string;
  label: string;
  category: string;
  formats: string[];
  unityPath: string;
  notes: string;
  recommendedSize?: string;
};

type Smoke = {
  ok: boolean;
  mode: string;
  model?: string;
  message: string;
  latencyMs: number;
  keyConfigured: boolean;
  keyHint: string;
  balance?: {
    balance: number;
    monthly_credits: number;
    permanent_credits: number;
    monthly_resets_at: number | null;
  } | null;
  creditNote?: string;
};

type BriefResult = {
  mode: string;
  briefMarkdown: string;
  slotHints: string[];
  exportChecklist: string[];
};

type GenResult = {
  mode: string;
  imageDataUrl: string;
  mimeType: string;
  filename: string;
  note: string;
};

type GateChecklist = Record<string, boolean>;

type LockedBrief = {
  assetSlot: string;
  pieceType: string;
  gardenClass: "White" | "Red" | "Accent" | "Special" | "n/a";
  discBodyHex: string;
  iconInlay: string;
  silhouette: string;
  style: string;
  meshGoal: string;
  topologyHint: string;
  inputMode: "image-to-3D" | "text-to-3D";
  referencePlates: string;
  negative: string;
  output: string;
  licenseNote: string;
  doNot: string;
};

type MeshyTask = {
  id: string;
  status: string;
  progress: number;
  consumed_credits?: number | null;
  output?: { model_urls?: { glb?: string }; thumbnail_url?: string | null } | null;
  meta?: {
    mode: string;
    assetSlot: string;
    inputMode: string;
    promptHash: string;
    pristinePrompt: string;
    retryAfterSec?: number;
  };
};

type MeshyDownload = {
  taskId: string;
  status: string;
  assetSlot: string;
  glbUrl: string | null;
  thumbnailUrl: string | null;
  expiresAt: number | null;
  consumedCredits: number | null;
  mode: string;
  promptHash: string;
  note: string;
};

async function fileToBase64(file: File): Promise<{ base64: string; mime: string }> {
  const buf = await file.arrayBuffer();
  const bytes = new Uint8Array(buf);
  let binary = "";
  for (let i = 0; i < bytes.length; i++) binary += String.fromCharCode(bytes[i]!);
  return { base64: btoa(binary), mime: file.type || "image/png" };
}

function downloadDataUrl(dataUrl: string, filename: string) {
  const a = document.createElement("a");
  a.href = dataUrl;
  a.download = filename;
  a.click();
}

function allGatesChecked(gate: GateChecklist, keys: string[]): boolean {
  return keys.length > 0 && keys.every((k) => gate[k] === true);
}

export default function HomePage() {
  const [slots, setSlots] = useState<Slot[]>([]);
  const [audioNote, setAudioNote] = useState("");
  const [selectedId, setSelectedId] = useState<string>("");
  const [smoke, setSmoke] = useState<Smoke | null>(null);
  const [smokeBusy, setSmokeBusy] = useState(false);
  const [goal, setGoal] = useState("Readable ceramic tile for tray + board scale");
  const [refNotes, setRefNotes] = useState("");
  const [prompt, setPrompt] = useState(
    "Top-down glazed ceramic tile with botanical inlay, soft tea-house daylight",
  );
  const [style, setStyle] = useState<"albedo" | "sprite" | "board" | "ui">("sprite");
  const [refFile, setRefFile] = useState<File | null>(null);
  const [brief, setBrief] = useState<BriefResult | null>(null);
  const [gen, setGen] = useState<GenResult | null>(null);
  const [busy, setBusy] = useState<"brief" | "gen" | null>(null);
  const [error, setError] = useState<string | null>(null);

  // Meshy
  const [meshySlots, setMeshySlots] = useState<Slot[]>([]);
  const [meshySlotId, setMeshySlotId] = useState("");
  const [gateKeys, setGateKeys] = useState<string[]>([]);
  const [gateLabels, setGateLabels] = useState<Record<string, string>>({});
  const [gate, setGate] = useState<GateChecklist>({});
  const [lockedBrief, setLockedBrief] = useState<Partial<LockedBrief>>({});
  const [meshyDefaults, setMeshyDefaults] = useState<Record<string, Partial<LockedBrief>>>({});
  const [creditQueueNote, setCreditQueueNote] = useState("");
  const [meshySmoke, setMeshySmoke] = useState<Smoke | null>(null);
  const [meshySmokeBusy, setMeshySmokeBusy] = useState(false);
  const [meshyPlate, setMeshyPlate] = useState<File | null>(null);
  const [isFreeRetry, setIsFreeRetry] = useState(false);
  const [meshyBusy, setMeshyBusy] = useState<"create" | "poll" | "download" | null>(null);
  const [meshyError, setMeshyError] = useState<string | null>(null);
  const [meshyTask, setMeshyTask] = useState<MeshyTask | null>(null);
  const [meshyDownload, setMeshyDownload] = useState<MeshyDownload | null>(null);
  const [meshyLog, setMeshyLog] = useState<unknown[]>([]);

  const selected = useMemo(
    () => slots.find((s) => s.id === selectedId) || null,
    [slots, selectedId],
  );

  const meshySelected = useMemo(
    () => meshySlots.find((s) => s.id === meshySlotId) || null,
    [meshySlots, meshySlotId],
  );

  const gatesReady = allGatesChecked(gate, gateKeys);

  const runSmoke = useCallback(async () => {
    setSmokeBusy(true);
    setError(null);
    try {
      const res = await fetch("/api/smoke", { cache: "no-store" });
      const data = (await res.json()) as Smoke;
      setSmoke(data);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Smoke failed");
    } finally {
      setSmokeBusy(false);
    }
  }, []);

  const runMeshySmoke = useCallback(async () => {
    setMeshySmokeBusy(true);
    setMeshyError(null);
    try {
      const res = await fetch("/api/meshy/smoke", { cache: "no-store" });
      const data = (await res.json()) as Smoke;
      setMeshySmoke(data);
    } catch (err) {
      setMeshyError(err instanceof Error ? err.message : "Meshy smoke failed");
    } finally {
      setMeshySmokeBusy(false);
    }
  }, []);

  const refreshMeshyLog = useCallback(async () => {
    try {
      const res = await fetch("/api/meshy/log?limit=20", { cache: "no-store" });
      const data = (await res.json()) as { entries?: unknown[] };
      setMeshyLog(data.entries || []);
    } catch {
      /* ignore */
    }
  }, []);

  useEffect(() => {
    void (async () => {
      try {
        const res = await fetch("/api/slots");
        const data = (await res.json()) as { slots: Slot[]; audio: string };
        setSlots(data.slots);
        setAudioNote(data.audio);
        setSelectedId(data.slots[0]?.id || "");
      } catch (err) {
        setError(err instanceof Error ? err.message : "Failed to load slots");
      }
    })();
    void (async () => {
      try {
        const res = await fetch("/api/meshy/slots");
        const data = (await res.json()) as {
          slots: Slot[];
          gateKeys: string[];
          gateLabels: Record<string, string>;
          emptyGate: GateChecklist;
          defaultBriefBySlotId: Record<string, Partial<LockedBrief>>;
          preferredHeroSlotId?: string;
          creditQueueNote: string;
        };
        setMeshySlots(data.slots);
        setGateKeys(data.gateKeys);
        setGateLabels(data.gateLabels);
        setGate(data.emptyGate);
        setMeshyDefaults(data.defaultBriefBySlotId);
        setCreditQueueNote(data.creditQueueNote);
        const hero = data.preferredHeroSlotId || data.slots[0]?.id || "";
        setMeshySlotId(hero);
        setLockedBrief(data.defaultBriefBySlotId[hero] || {});
      } catch (err) {
        setMeshyError(err instanceof Error ? err.message : "Failed to load Meshy slots");
      }
    })();
    void runSmoke();
    void runMeshySmoke();
    void refreshMeshyLog();
  }, [runSmoke, runMeshySmoke, refreshMeshyLog]);

  function onPickMeshySlot(id: string) {
    setMeshySlotId(id);
    setLockedBrief(meshyDefaults[id] || {});
    setMeshyTask(null);
    setMeshyDownload(null);
  }

  async function withRefPayload() {
    if (!refFile) return {};
    const { base64, mime } = await fileToBase64(refFile);
    return { referenceImageBase64: base64, referenceMime: mime };
  }

  async function onBrief() {
    setBusy("brief");
    setError(null);
    try {
      const ref = await withRefPayload();
      const res = await fetch("/api/brief", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          slotId: selectedId,
          pieceType: selected?.label,
          goal,
          referenceNotes: refNotes,
          ...ref,
        }),
      });
      const data = await res.json();
      if (!res.ok) throw new Error(data.error || "Brief failed");
      setBrief(data as BriefResult);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Brief failed");
    } finally {
      setBusy(null);
    }
  }

  async function onGenerate() {
    setBusy("gen");
    setError(null);
    try {
      const ref = await withRefPayload();
      const res = await fetch("/api/generate", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          prompt,
          slotId: selectedId,
          style,
          ...ref,
        }),
      });
      const data = await res.json();
      if (!res.ok) throw new Error(data.error || "Generate failed");
      setGen(data as GenResult);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Generate failed");
    } finally {
      setBusy(null);
    }
  }

  function exportBrief() {
    if (!brief) return;
    const blob = new Blob([brief.briefMarkdown], { type: "text/markdown;charset=utf-8" });
    const url = URL.createObjectURL(blob);
    const name = `${selected?.unityPath.split("/").pop()?.replace(/\.[^.]+$/, "") || "brief"}.md`;
    downloadDataUrl(url, name);
    URL.revokeObjectURL(url);
  }

  async function onMeshyCreate() {
    setMeshyBusy("create");
    setMeshyError(null);
    setMeshyDownload(null);
    try {
      if (!gatesReady) throw new Error("Complete every gate checkbox before burning Meshy credits");
      let imageBase64: string | undefined;
      let imageMime: string | undefined;
      if (meshyPlate) {
        const packed = await fileToBase64(meshyPlate);
        imageBase64 = packed.base64;
        imageMime = packed.mime;
      }
      const res = await fetch("/api/meshy/jobs", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          slotId: meshySlotId,
          gate,
          brief: lockedBrief,
          imageBase64,
          imageMime,
          isFreeRetry,
        }),
      });
      const data = await res.json();
      if (!res.ok) {
        const miss = Array.isArray(data.missing) ? ` Missing: ${data.missing.join(", ")}` : "";
        const errs = Array.isArray(data.errors) ? ` ${data.errors.join("; ")}` : "";
        throw new Error((data.error || "Create failed") + miss + errs);
      }
      setMeshyTask(data.task as MeshyTask);
      void refreshMeshyLog();
    } catch (err) {
      setMeshyError(err instanceof Error ? err.message : "Create failed");
    } finally {
      setMeshyBusy(null);
    }
  }

  async function onMeshyPoll() {
    if (!meshyTask?.id) return;
    setMeshyBusy("poll");
    setMeshyError(null);
    try {
      const res = await fetch(`/api/meshy/jobs/${encodeURIComponent(meshyTask.id)}`, {
        cache: "no-store",
      });
      const data = await res.json();
      if (!res.ok) throw new Error(data.error || "Poll failed");
      setMeshyTask(data.task as MeshyTask);
      void refreshMeshyLog();
    } catch (err) {
      setMeshyError(err instanceof Error ? err.message : "Poll failed");
    } finally {
      setMeshyBusy(null);
    }
  }

  async function onMeshyDownload() {
    if (!meshyTask?.id) return;
    setMeshyBusy("download");
    setMeshyError(null);
    try {
      const res = await fetch(`/api/meshy/jobs/${encodeURIComponent(meshyTask.id)}/download`, {
        cache: "no-store",
      });
      const data = await res.json();
      if (!res.ok) throw new Error(data.error || "Download meta failed");
      setMeshyDownload(data.download as MeshyDownload);
      void refreshMeshyLog();
    } catch (err) {
      setMeshyError(err instanceof Error ? err.message : "Download meta failed");
    } finally {
      setMeshyBusy(null);
    }
  }

  const smokeClass = !smoke ? "" : smoke.ok ? (smoke.mode === "mock" ? "mock" : "ok") : "fail";
  const meshySmokeClass = !meshySmoke
    ? ""
    : meshySmoke.ok
      ? meshySmoke.mode === "mock"
        ? "mock"
        : "ok"
      : "fail";

  return (
    <main>
      <header className="hero">
        <h1 className="brand">
          <span>Harmonic Journey</span>
          Art Pipeline
        </h1>
        <p className="lede">
          Private Gemini 2D + Meshy 3D loop for PaiSho Unity slots. Gemini locks plates and briefs;
          Meshy burns credits only on pristine image→3D after the gate. Keys stay server-side; this
          preview uses sample data when secrets are unset.
        </p>
        <div className="row">
          <button className="ghost" type="button" onClick={() => void runSmoke()} disabled={smokeBusy}>
            {smokeBusy ? "Checking…" : "Re-run Gemini smoke"}
          </button>
          {smoke && (
            <span className={`status ${smokeClass}`}>
              <span className="dot" />
              gemini · {smoke.ok ? "ok" : "fail"} · {smoke.mode} · {smoke.keyHint} · {smoke.latencyMs}ms
            </span>
          )}
          <button
            className="ghost"
            type="button"
            onClick={() => void runMeshySmoke()}
            disabled={meshySmokeBusy}
          >
            {meshySmokeBusy ? "Checking…" : "Re-run Meshy smoke"}
          </button>
          {meshySmoke && (
            <span className={`status ${meshySmokeClass}`}>
              <span className="dot" />
              meshy · {meshySmoke.ok ? "ok" : "fail"} · {meshySmoke.mode} · {meshySmoke.keyHint}
              {meshySmoke.balance ? ` · ${meshySmoke.balance.balance} cr` : ""} · {meshySmoke.latencyMs}ms
            </span>
          )}
        </div>
        {smoke && <p className="hint" style={{ margin: 0, color: "var(--ink-soft)" }}>{smoke.message}</p>}
        {meshySmoke && (
          <p className="hint" style={{ margin: 0, color: "var(--ink-soft)" }}>
            {meshySmoke.message}
            {meshySmoke.creditNote ? ` — ${meshySmoke.creditNote}` : ""}
          </p>
        )}
      </header>

      <div className="grid">
        <section className="panel">
          <h2>Unity asset slots</h2>
          <p className="hint">
            Stable Resources paths the code loaders already use. Prefer GLB for tiles/board; PNG/JPG for
            wood &amp; board albedo; RGBA sprites for icons/UI.
          </p>
          <div className="slots">
            {slots.map((slot) => (
              <button
                key={slot.id}
                type="button"
                className={`slot ${slot.id === selectedId ? "active" : ""}`}
                onClick={() => setSelectedId(slot.id)}
              >
                <strong>{slot.label}</strong>
                <code>{slot.unityPath}</code>
                <div className="tags">
                  <span className="tag">{slot.category}</span>
                  {slot.formats.map((f) => (
                    <span className="tag" key={f}>
                      {f}
                    </span>
                  ))}
                </div>
              </button>
            ))}
          </div>
          {selected && (
            <p className="hint" style={{ marginTop: "0.9rem" }}>
              {selected.notes}
              {selected.recommendedSize ? ` · ${selected.recommendedSize}` : ""}
            </p>
          )}
          {audioNote && <p className="hint">{audioNote}</p>}
        </section>

        <section className="panel">
          <h2>Gemini brief · generate · export</h2>
          <p className="hint">
            Upload a reference (PNG/JPG/WebP, max 4&nbsp;MB). Briefs follow the Project handoff return
            shape. Exports use Unity slot filenames. Lock 2D here before any Meshy burn.
          </p>

          <label>
            Goal
            <input type="text" value={goal} onChange={(e) => setGoal(e.target.value)} />
          </label>
          <label>
            Reference notes (links only — no third-party art dumps)
            <textarea value={refNotes} onChange={(e) => setRefNotes(e.target.value)} />
          </label>
          <label>
            Reference image
            <input
              type="file"
              accept="image/png,image/jpeg,image/webp"
              onChange={(e) => setRefFile(e.target.files?.[0] ?? null)}
            />
          </label>
          <label>
            Image prompt
            <textarea value={prompt} onChange={(e) => setPrompt(e.target.value)} />
          </label>
          <label>
            Export style
            <select value={style} onChange={(e) => setStyle(e.target.value as typeof style)}>
              <option value="sprite">Transparent tile sprite (RGBA intent)</option>
              <option value="albedo">Texture albedo (PNG/JPG)</option>
              <option value="board">Board / theme reference</option>
              <option value="ui">HUD chrome</option>
            </select>
          </label>

          <div className="row">
            <button className="primary" type="button" disabled={busy !== null} onClick={() => void onBrief()}>
              {busy === "brief" ? "Writing brief…" : "Generate brief"}
            </button>
            <button className="primary" type="button" disabled={busy !== null} onClick={() => void onGenerate()}>
              {busy === "gen" ? "Generating…" : "Generate / mock image"}
            </button>
          </div>

          {error && <p className="hint" style={{ color: "var(--fail)" }}>{error}</p>}

          {brief && (
            <div style={{ marginTop: "1rem" }}>
              <div className="row">
                <span className={`status ${brief.mode === "mock" ? "mock" : "ok"}`}>
                  <span className="dot" />
                  brief · {brief.mode}
                </span>
                <button className="ghost" type="button" onClick={exportBrief}>
                  Download .md
                </button>
              </div>
              <pre className="brief">{brief.briefMarkdown}</pre>
              {brief.exportChecklist.length > 0 && (
                <ul>
                  {brief.exportChecklist.map((item) => (
                    <li key={item}>{item}</li>
                  ))}
                </ul>
              )}
            </div>
          )}

          {gen && (
            <div className="preview" style={{ marginTop: "1rem" }}>
              <span className={`status ${gen.mode === "mock" ? "mock" : "ok"}`}>
                <span className="dot" />
                image · {gen.mode}
              </span>
              {/* eslint-disable-next-line @next/next/no-img-element */}
              <img src={gen.imageDataUrl} alt="Generated or sample art export" />
              <p className="hint" style={{ margin: 0 }}>{gen.note}</p>
              <button
                className="ghost"
                type="button"
                onClick={() => downloadDataUrl(gen.imageDataUrl, gen.filename)}
              >
                Download {gen.filename}
              </button>
            </div>
          )}
        </section>
      </div>

      <section className="panel meshy-panel">
        <h2>Meshy 3D · credit gate</h2>
        <p className="hint credit-banner">
          {creditQueueNote ||
            "Serial or tiny batches (1–2). One hero tile first. Image→3D preferred. Pristine locked prompts only."}
        </p>

        <div className="meshy-grid">
          <div>
            <h3 className="subhead">Unity Tile_* / Board slots</h3>
            <div className="slots meshy-slots">
              {meshySlots.map((slot) => (
                <button
                  key={slot.id}
                  type="button"
                  className={`slot ${slot.id === meshySlotId ? "active" : ""}`}
                  onClick={() => onPickMeshySlot(slot.id)}
                >
                  <strong>{slot.label}</strong>
                  <code>{slot.unityPath}</code>
                </button>
              ))}
            </div>
            {meshySelected && (
              <p className="hint" style={{ marginTop: "0.75rem" }}>
                {meshySelected.notes}
              </p>
            )}
          </div>

          <div>
            <h3 className="subhead">Gate checklist (all required)</h3>
            <ul className="gate-list">
              {gateKeys.map((key) => (
                <li key={key}>
                  <label className="gate-item">
                    <input
                      type="checkbox"
                      checked={gate[key] === true}
                      onChange={(e) => setGate((g) => ({ ...g, [key]: e.target.checked }))}
                    />
                    <span>{gateLabels[key] || key}</span>
                  </label>
                </li>
              ))}
            </ul>
            <p className={`hint ${gatesReady ? "gate-ok" : "gate-warn"}`}>
              {gatesReady
                ? "Gate complete — submit allowed."
                : "Incomplete gate — create will be refused (no credit burn)."}
            </p>
          </div>
        </div>

        <h3 className="subhead">Locked brief (rulebook template)</h3>
        <div className="brief-fields">
          {(
            [
              ["assetSlot", "ASSET_SLOT"],
              ["pieceType", "PIECE_TYPE"],
              ["gardenClass", "GARDEN_CLASS"],
              ["discBodyHex", "DISC_BODY_HEX"],
              ["iconInlay", "ICON_INLAY"],
              ["silhouette", "SILHOUETTE"],
              ["style", "STYLE"],
              ["meshGoal", "MESH_GOAL"],
              ["topologyHint", "TOPOLOGY_HINT"],
              ["referencePlates", "REFERENCE_PLATES"],
              ["negative", "NEGATIVE"],
              ["output", "OUTPUT"],
              ["licenseNote", "LICENSE_NOTE"],
              ["doNot", "DO_NOT"],
            ] as const
          ).map(([field, label]) => (
            <label key={field}>
              {label}
              {field === "gardenClass" ? (
                <select
                  value={lockedBrief.gardenClass || "Accent"}
                  onChange={(e) =>
                    setLockedBrief((b) => ({
                      ...b,
                      gardenClass: e.target.value as LockedBrief["gardenClass"],
                    }))
                  }
                >
                  <option value="White">White</option>
                  <option value="Red">Red</option>
                  <option value="Accent">Accent</option>
                  <option value="Special">Special</option>
                  <option value="n/a">n/a</option>
                </select>
              ) : (
                <input
                  type="text"
                  value={(lockedBrief[field] as string) || ""}
                  onChange={(e) => setLockedBrief((b) => ({ ...b, [field]: e.target.value }))}
                />
              )}
            </label>
          ))}
          <label>
            INPUT_MODE
            <select
              value={lockedBrief.inputMode || "image-to-3D"}
              onChange={(e) =>
                setLockedBrief((b) => ({
                  ...b,
                  inputMode: e.target.value as LockedBrief["inputMode"],
                }))
              }
            >
              <option value="image-to-3D">image-to-3D (preferred)</option>
              <option value="text-to-3D">text-to-3D (only if no plate)</option>
            </select>
          </label>
        </div>

        <label>
          Locked Gemini plate (required for image-to-3D)
          <input
            type="file"
            accept="image/png,image/jpeg,image/webp"
            onChange={(e) => setMeshyPlate(e.target.files?.[0] ?? null)}
          />
        </label>

        <label className="gate-item free-retry">
          <input
            type="checkbox"
            checked={isFreeRetry}
            onChange={(e) => setIsFreeRetry(e.target.checked)}
          />
          <span>This is a free retry of the same locked prompt (spend free retries before paid re-runs)</span>
        </label>

        <div className="row">
          <button
            className="primary"
            type="button"
            disabled={meshyBusy !== null || !gatesReady}
            onClick={() => void onMeshyCreate()}
          >
            {meshyBusy === "create" ? "Queuing Meshy…" : "Create Meshy job"}
          </button>
          <button
            className="ghost"
            type="button"
            disabled={meshyBusy !== null || !meshyTask}
            onClick={() => void onMeshyPoll()}
          >
            {meshyBusy === "poll" ? "Polling…" : "Poll status"}
          </button>
          <button
            className="ghost"
            type="button"
            disabled={meshyBusy !== null || !meshyTask || meshyTask.status !== "SUCCEEDED"}
            onClick={() => void onMeshyDownload()}
          >
            {meshyBusy === "download" ? "Fetching…" : "GLB URL / metadata"}
          </button>
        </div>

        {meshyError && <p className="hint" style={{ color: "var(--fail)" }}>{meshyError}</p>}

        {meshyTask && (
          <div className="meshy-task">
            <span className={`status ${meshyTask.meta?.mode === "mock" ? "mock" : "ok"}`}>
              <span className="dot" />
              {meshyTask.status} · {meshyTask.progress}% · {meshyTask.meta?.assetSlot} ·{" "}
              {meshyTask.meta?.inputMode}
              {typeof meshyTask.consumed_credits === "number"
                ? ` · ${meshyTask.consumed_credits} cr`
                : ""}
            </span>
            <p className="hint" style={{ margin: "0.5rem 0 0" }}>
              task <code>{meshyTask.id}</code>
              {meshyTask.meta?.promptHash ? (
                <>
                  {" "}
                  · prompt hash <code>{meshyTask.meta.promptHash}</code>
                </>
              ) : null}
            </p>
            {meshyTask.meta?.pristinePrompt && (
              <pre className="brief">{meshyTask.meta.pristinePrompt}</pre>
            )}
          </div>
        )}

        {meshyDownload && (
          <div className="meshy-download">
            <p className="hint" style={{ marginTop: 0 }}>{meshyDownload.note}</p>
            <ul>
              <li>
                Slot: <code>{meshyDownload.assetSlot}</code>
              </li>
              <li>
                Mode: {meshyDownload.mode}
                {meshyDownload.consumedCredits != null
                  ? ` · credits ${meshyDownload.consumedCredits}`
                  : ""}
              </li>
              <li>
                GLB:{" "}
                {meshyDownload.glbUrl ? (
                  <a href={meshyDownload.glbUrl} target="_blank" rel="noreferrer">
                    {meshyDownload.glbUrl}
                  </a>
                ) : (
                  "n/a"
                )}
              </li>
            </ul>
          </div>
        )}

        {meshyLog.length > 0 && (
          <div style={{ marginTop: "1rem" }}>
            <h3 className="subhead">Session credit log</h3>
            <pre className="brief">{JSON.stringify(meshyLog, null, 2)}</pre>
          </div>
        )}
      </section>

      <p className="footer-note">
        Product SoT remains Unity under <code>Assets/PaiSho/</code>. This tool never edits{" "}
        <code>.meta</code> / <code>.unity</code> / <code>.prefab</code>. Wire exports through a code
        agent into <code>Assets/Resources/</code>. <code>GEMINI_API_KEY</code> and{" "}
        <code>MESHY_API_KEY</code> are read only from <code>process.env</code> on the server.
      </p>
    </main>
  );
}
