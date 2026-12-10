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
  model: string;
  message: string;
  latencyMs: number;
  keyConfigured: boolean;
  keyHint: string;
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

  const selected = useMemo(
    () => slots.find((s) => s.id === selectedId) || null,
    [slots, selectedId],
  );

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
    void runSmoke();
  }, [runSmoke]);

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

  const smokeClass = !smoke ? "" : smoke.ok ? (smoke.mode === "mock" ? "mock" : "ok") : "fail";

  return (
    <main>
      <header className="hero">
        <h1 className="brand">
          <span>Harmonic Journey</span>
          Art Pipeline
        </h1>
        <p className="lede">
          Private Gemini loop for PaiSho Unity slots — references in, briefs out, PNG/JPG/sprite
          exports that match Resources keys. Key stays server-side; this preview uses sample data when
          the secret is unset.
        </p>
        <div className="row">
          <button className="ghost" type="button" onClick={() => void runSmoke()} disabled={smokeBusy}>
            {smokeBusy ? "Checking…" : "Re-run Gemini smoke"}
          </button>
          {smoke && (
            <span className={`status ${smokeClass}`}>
              <span className="dot" />
              {smoke.ok ? "smoke ok" : "smoke fail"} · {smoke.mode} · {smoke.keyHint} · {smoke.latencyMs}ms
            </span>
          )}
        </div>
        {smoke && <p className="hint" style={{ margin: 0, color: "var(--ink-soft)" }}>{smoke.message}</p>}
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
          <h2>Brief · generate · export</h2>
          <p className="hint">
            Upload a reference (PNG/JPG/WebP, max 4&nbsp;MB). Briefs follow the Project handoff return
            shape. Exports use Unity slot filenames.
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

      <p className="footer-note">
        Product SoT remains Unity under <code>Assets/PaiSho/</code>. This tool never edits{" "}
        <code>.meta</code> / <code>.unity</code> / <code>.prefab</code>. Wire exports through a code
        agent into <code>Assets/Resources/</code>. GEMINI_API_KEY is read only from{" "}
        <code>process.env</code> on the server.
      </p>
    </main>
  );
}
