/**
 * Server-only Gemini Generative Language API helper.
 * Reads process.env.GEMINI_API_KEY — never NEXT_PUBLIC_ / VITE_.
 * Mock/fallback when unset (local VM has no secret value).
 */

import { AUDIO_NOTE, FORMAT_GUIDE, PALETTE, PIECE_KEYS, UNITY_SLOTS } from "./unity-slots";

const GEMINI_MODEL = process.env.GEMINI_MODEL || "gemini-2.0-flash";
const GEMINI_BASE = "https://generativelanguage.googleapis.com/v1beta";

export type GeminiMode = "live" | "mock";

export function getApiKey(): string | undefined {
  const key = process.env.GEMINI_API_KEY?.trim();
  return key || undefined;
}

export function getMode(): GeminiMode {
  return getApiKey() ? "live" : "mock";
}

/** Never log or return the key. */
export function keyPresence(): { configured: boolean; mode: GeminiMode; keyHint: string } {
  const key = getApiKey();
  if (!key) {
    return { configured: false, mode: "mock", keyHint: "unset" };
  }
  return {
    configured: true,
    mode: "live",
    keyHint: `set (${key.length} chars)`,
  };
}

export type SmokeResult = {
  ok: boolean;
  mode: GeminiMode;
  model: string;
  message: string;
  latencyMs: number;
  keyConfigured: boolean;
};

export async function smokeTestGemini(): Promise<SmokeResult> {
  const started = Date.now();
  const presence = keyPresence();
  if (!presence.configured) {
    return {
      ok: true,
      mode: "mock",
      model: GEMINI_MODEL,
      message:
        "GEMINI_API_KEY unset on this runtime — mock smoke passed. Publish with personal secret bound for live calls.",
      latencyMs: Date.now() - started,
      keyConfigured: false,
    };
  }

  const key = getApiKey()!;
  const url = `${GEMINI_BASE}/models/${GEMINI_MODEL}:generateContent`;
  try {
    const res = await fetch(url, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        "x-goog-api-key": key,
      },
      body: JSON.stringify({
        contents: [{ role: "user", parts: [{ text: "Reply with exactly: ok" }] }],
        generationConfig: { maxOutputTokens: 16, temperature: 0 },
      }),
    });

    if (!res.ok) {
      const errText = await res.text();
      const safe = errText.replace(/[A-Za-z0-9_-]{20,}/g, "[redacted]").slice(0, 280);
      return {
        ok: false,
        mode: "live",
        model: GEMINI_MODEL,
        message: `Gemini HTTP ${res.status}: ${safe}`,
        latencyMs: Date.now() - started,
        keyConfigured: true,
      };
    }

    const data = (await res.json()) as {
      candidates?: { content?: { parts?: { text?: string }[] } }[];
    };
    const text = data.candidates?.[0]?.content?.parts?.[0]?.text?.trim() ?? "";
    const ok = /ok/i.test(text);
    return {
      ok,
      mode: "live",
      model: GEMINI_MODEL,
      message: ok ? "Gemini responded." : `Unexpected reply shape (len=${text.length}).`,
      latencyMs: Date.now() - started,
      keyConfigured: true,
    };
  } catch (err) {
    const msg = err instanceof Error ? err.message : "unknown error";
    return {
      ok: false,
      mode: "live",
      model: GEMINI_MODEL,
      message: `Network/error calling Gemini: ${msg.replace(/key[=:]\S+/gi, "key=[redacted]")}`,
      latencyMs: Date.now() - started,
      keyConfigured: true,
    };
  }
}

export type BriefRequest = {
  slotId?: string;
  pieceType?: string;
  goal?: string;
  referenceNotes?: string;
  /** Optional reference image (base64, no data: prefix). */
  referenceImageBase64?: string;
  referenceMime?: string;
};

export type BriefResponse = {
  mode: GeminiMode;
  briefMarkdown: string;
  slotHints: string[];
  exportChecklist: string[];
};

function mockBrief(req: BriefRequest): BriefResponse {
  const slot = UNITY_SLOTS.find((s) => s.id === req.slotId);
  const piece = PIECE_KEYS.find(
    (p) =>
      p.type.toLowerCase() === (req.pieceType || "").toLowerCase() ||
      p.key.toLowerCase() === (req.pieceType || "").toLowerCase(),
  );
  const title = slot?.label || piece?.type || "Tea-house set piece";
  const garden =
    piece?.garden === "white"
      ? `white ceramic disc ${PALETTE.whiteCeramic}`
      : piece?.garden === "red"
        ? `terracotta disc ${PALETTE.redTerracotta}`
        : "accent/special glaze (readable neutrals)";

  const briefMarkdown = `# Art brief — ${title} (sample data)

> Mock brief: GEMINI_API_KEY is unset on this runtime. Live Gemini fills this when published with the personal secret.

## Mood
Harmonic Journey tea-house garden. Soft daylight on hinoki wood (${PALETTE.hinoki}), ceramic tiles, not cyber/purple chrome.

## Slot
- Unity path: \`${slot?.unityPath ?? "Assets/Resources/PieceVisuals/<Tile_*.glb>"}\`
- Formats: ${(slot?.formats ?? ["glb", "png", "sprite"]).join(", ")}
- Disc / material: ${garden}
- Goal: ${req.goal || "Readable at tray scale and on-board; board stays the hero."}

## References (notes only)
${req.referenceNotes || "Link public museum / license-clear refs; do not dump others' artwork into the store."}
${req.referenceImageBase64 ? "- Reference image attached by user (not persisted server-side)." : ""}

## Constraints
- Disc color = garden class (white/red), never Host/Opponent seat color.
- Keep Resources keys stable (\`Tile_*\`, Board.glb).
- No Domain / stride changes; no Unity YAML drive-by.
- ${AUDIO_NOTE}

## Return shape for Harmonic Journey coordinator
1. Mood (words + public refs)
2. Named asset slots
3. Resolution / aspect
4. Ownership / license
5. Wire-into-Unity checklist
`;

  return {
    mode: "mock",
    briefMarkdown,
    slotHints: slot ? [slot.unityPath] : UNITY_SLOTS.slice(0, 4).map((s) => s.unityPath),
    exportChecklist: [
      "PNG/JPG albedo or RGBA sprite matching slot size",
      "Optional GLB concept note (mesh authored outside this web tool)",
      "Material hex + smoothness for WoodTheme",
      "Drop into Project store media/ then ask code agent to wire Resources/",
    ],
  };
}

export async function generateBrief(req: BriefRequest): Promise<BriefResponse> {
  if (!getApiKey()) return mockBrief(req);

  const slot = UNITY_SLOTS.find((s) => s.id === req.slotId);
  const system = `You are the art director for Harmonic Journey (Unity Pai Sho).
Write a concise production brief. Disc color follows garden class (white ${PALETTE.whiteCeramic} / red ${PALETTE.redTerracotta}), not seat.
Prefer formats Unity already consumes: GLB for tiles/board, PNG/JPG for textures, RGBA sprites for UI/icons.
Never ask for API keys. Never invent Addressables migrations or stride fixes.
End with a wire-into-Unity checklist naming stable Resources paths.`;

  const userText = [
    `Slot: ${slot ? `${slot.label} @ ${slot.unityPath}` : req.slotId || "general"}`,
    `PieceType: ${req.pieceType || "n/a"}`,
    `Goal: ${req.goal || "set design polish"}`,
    `Reference notes: ${req.referenceNotes || "none"}`,
    `Known slots: ${UNITY_SLOTS.map((s) => s.id).join(", ")}`,
    `Formats: ${FORMAT_GUIDE.map((f) => f.kind).join(", ")}`,
  ].join("\n");

  const parts: Array<{ text?: string; inlineData?: { mimeType: string; data: string } }> = [
    { text: `${system}\n\n${userText}` },
  ];
  if (req.referenceImageBase64 && req.referenceMime) {
    parts.push({
      inlineData: { mimeType: req.referenceMime, data: req.referenceImageBase64 },
    });
  }

  const key = getApiKey()!;
  const url = `${GEMINI_BASE}/models/${GEMINI_MODEL}:generateContent`;
  const res = await fetch(url, {
    method: "POST",
    headers: {
      "Content-Type": "application/json",
      "x-goog-api-key": key,
    },
    body: JSON.stringify({
      contents: [{ role: "user", parts }],
      generationConfig: { maxOutputTokens: 1200, temperature: 0.6 },
    }),
  });

  if (!res.ok) {
    const fallback = mockBrief(req);
    fallback.briefMarkdown =
      `> Live Gemini call failed (HTTP ${res.status}); showing structured mock brief instead.\n\n` +
      fallback.briefMarkdown;
    return fallback;
  }

  const data = (await res.json()) as {
    candidates?: { content?: { parts?: { text?: string }[] } }[];
  };
  const text = data.candidates?.[0]?.content?.parts?.[0]?.text?.trim() || mockBrief(req).briefMarkdown;

  return {
    mode: "live",
    briefMarkdown: text,
    slotHints: slot ? [slot.unityPath] : [],
    exportChecklist: [
      "Export PNG/JPG/RGBA to match slot",
      "Name files after Resources keys (e.g. Tile_Rose.png)",
      "File under Project store media/ for coordinator ingest",
    ],
  };
}

export type GenerateImageRequest = {
  prompt: string;
  slotId?: string;
  /** "sprite" requests transparent tile-style framing in the prompt. */
  style?: "albedo" | "sprite" | "board" | "ui";
  referenceImageBase64?: string;
  referenceMime?: string;
};

export type GenerateImageResponse = {
  mode: GeminiMode;
  /** data URL or empty when mock SVG used */
  imageDataUrl: string;
  mimeType: string;
  filename: string;
  note: string;
};

function mockPngDataUrl(label: string, style: string): { dataUrl: string; mime: string } {
  // Tiny valid 1x1 PNG — clients get a labeled SVG instead for preview readability.
  const svg = encodeURIComponent(
    `<svg xmlns="http://www.w3.org/2000/svg" width="512" height="512">
      <defs>
        <linearGradient id="g" x1="0" y1="0" x2="1" y2="1">
          <stop offset="0%" stop-color="${PALETTE.hinoki}"/>
          <stop offset="100%" stop-color="${PALETTE.lightGardenWood}"/>
        </linearGradient>
      </defs>
      <rect width="512" height="512" fill="url(#g)"/>
      <circle cx="256" cy="256" r="180" fill="${style === "sprite" ? "none" : PALETTE.whiteCeramic}" stroke="${PALETTE.darkGardenWood}" stroke-width="8"/>
      <text x="256" y="250" text-anchor="middle" font-family="Georgia, serif" font-size="28" fill="${PALETTE.darkGardenWood}">${label}</text>
      <text x="256" y="290" text-anchor="middle" font-family="Georgia, serif" font-size="16" fill="${PALETTE.vermillion}">sample · mock</text>
    </svg>`,
  );
  return { dataUrl: `data:image/svg+xml;charset=utf-8,${svg}`, mime: "image/svg+xml" };
}

export async function generateOrMockImage(req: GenerateImageRequest): Promise<GenerateImageResponse> {
  const slot = UNITY_SLOTS.find((s) => s.id === req.slotId);
  const baseName = slot?.unityPath.split("/").pop()?.replace(/\.[^.]+$/, "") || "art_export";
  const style = req.style || "albedo";

  if (!getApiKey()) {
    const mock = mockPngDataUrl(baseName, style);
    return {
      mode: "mock",
      imageDataUrl: mock.dataUrl,
      mimeType: mock.mime,
      filename: `${baseName}.${style === "sprite" ? "svg" : "svg"}`,
      note: "Sample placeholder — GEMINI_API_KEY unset. Live image models run after publish with personal secret.",
    };
  }

  // Prefer imagen-style generateContent with responseModalities when available;
  // fall back to mock asset if the model returns text only.
  const key = getApiKey()!;
  const imageModel = process.env.GEMINI_IMAGE_MODEL || "gemini-2.0-flash-preview-image-generation";
  const prompt = [
    `Create a ${style} texture for Unity Pai Sho / Harmonic Journey.`,
    slot ? `Slot: ${slot.label} → ${slot.unityPath}` : "",
    style === "sprite" ? "Transparent background, centered tile icon, square." : "",
    style === "board" ? "Top-down circular board wood albedo, light vs dark garden patches." : "",
    `Palette anchors: light ${PALETTE.lightGardenWood}, dark ${PALETTE.darkGardenWood}, ceramic ${PALETTE.whiteCeramic}, terracotta ${PALETTE.redTerracotta}.`,
    req.prompt,
  ]
    .filter(Boolean)
    .join("\n");

  const parts: Array<{ text?: string; inlineData?: { mimeType: string; data: string } }> = [
    { text: prompt },
  ];
  if (req.referenceImageBase64 && req.referenceMime) {
    parts.push({ inlineData: { mimeType: req.referenceMime, data: req.referenceImageBase64 } });
  }

  try {
    const res = await fetch(`${GEMINI_BASE}/models/${imageModel}:generateContent`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        "x-goog-api-key": key,
      },
      body: JSON.stringify({
        contents: [{ role: "user", parts }],
        generationConfig: {
          responseModalities: ["TEXT", "IMAGE"],
          temperature: 0.7,
        },
      }),
    });

    if (!res.ok) {
      const mock = mockPngDataUrl(baseName, style);
      return {
        mode: "live",
        imageDataUrl: mock.dataUrl,
        mimeType: mock.mime,
        filename: `${baseName}.svg`,
        note: `Image model HTTP ${res.status}; returned sample placeholder. Briefs still work via text model.`,
      };
    }

    const data = (await res.json()) as {
      candidates?: {
        content?: {
          parts?: Array<{ text?: string; inlineData?: { mimeType?: string; data?: string } }>;
        };
      }[];
    };
    const outParts = data.candidates?.[0]?.content?.parts ?? [];
    const imagePart = outParts.find((p) => p.inlineData?.data);
    if (imagePart?.inlineData?.data) {
      const mime = imagePart.inlineData.mimeType || "image/png";
      const ext = mime.includes("jpeg") || mime.includes("jpg") ? "jpg" : "png";
      return {
        mode: "live",
        imageDataUrl: `data:${mime};base64,${imagePart.inlineData.data}`,
        mimeType: mime,
        filename: `${baseName}.${ext}`,
        note: "Generated via Gemini image modality.",
      };
    }

    const mock = mockPngDataUrl(baseName, style);
    return {
      mode: "live",
      imageDataUrl: mock.dataUrl,
      mimeType: mock.mime,
      filename: `${baseName}.svg`,
      note: "Model returned no image bytes; sample placeholder provided.",
    };
  } catch (err) {
    const mock = mockPngDataUrl(baseName, style);
    const msg = err instanceof Error ? err.message : "error";
    return {
      mode: "live",
      imageDataUrl: mock.dataUrl,
      mimeType: mock.mime,
      filename: `${baseName}.svg`,
      note: `Image call failed (${msg.replace(/key[=:]\S+/gi, "[redacted]")}); sample placeholder.`,
    };
  }
}
