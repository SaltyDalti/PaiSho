/**
 * Credit-gate checklist + locked Meshy prompt template (rulebook §3–§4).
 * Refuse jobs when any gate field is missing or false.
 */

import { PALETTE, PIECE_KEYS, UNITY_SLOTS } from "./unity-slots";

export const GATE_KEYS = [
  "lockedBrief",
  "refsAttached",
  "silhouetteLocked",
  "gardenDiscColorsLocked",
  "slotNameLocked",
  "resolutionNoted",
  "licenseOwnership",
  "pipelineStageCorrect",
  "creditLogReady",
] as const;

export type GateKey = (typeof GATE_KEYS)[number];

export type GateChecklist = Record<GateKey, boolean>;

export const GATE_LABELS: Record<GateKey, string> = {
  lockedBrief: "Locked brief — slot mood + species read approved",
  refsAttached: "Refs attached — Gemini plate(s) and/or license-clear URLs",
  silhouetteLocked: "Silhouette locked — tray + board readable",
  gardenDiscColorsLocked: "Garden disc colors locked (white #F4F0EA / red #9E4A38)",
  slotNameLocked: "Slot name locked — exact Resources key",
  resolutionNoted: "Resolution / poly target noted",
  licenseOwnership: "License / ownership written on the brief",
  pipelineStageCorrect: "Pipeline stage correct — Gemini 2D approved, not exploration",
  creditLogReady: "Credit log ready — next Meshy entry path known",
};

/** Locked brief payload matching meshy-visual-rulebook §4 template fields. */
export type LockedBrief = {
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

export type MeshyJobRequest = {
  slotId: string;
  gate: Partial<GateChecklist>;
  brief: Partial<LockedBrief>;
  /** Preferred: locked orthographic / three-quarter plate as base64 (no data: prefix). */
  imageBase64?: string;
  imageMime?: string;
  /** Free-retry of the same locked family (does not change brief). */
  isFreeRetry?: boolean;
};

const REQUIRED_BRIEF_FIELDS: (keyof LockedBrief)[] = [
  "assetSlot",
  "pieceType",
  "gardenClass",
  "discBodyHex",
  "iconInlay",
  "silhouette",
  "style",
  "meshGoal",
  "topologyHint",
  "inputMode",
  "referencePlates",
  "negative",
  "output",
  "licenseNote",
  "doNot",
];

/** GLB drop-in slots Meshy may target (tiles + board + stand). */
export function meshyEligibleSlots() {
  return UNITY_SLOTS.filter(
    (s) =>
      (s.category === "piece" || s.category === "board") &&
      s.formats.includes("glb") &&
      !s.unityPath.includes("BoardPhoto"),
  );
}

export function assetSlotFromUnityPath(unityPath: string): string {
  const base = unityPath.split("/").pop() || "";
  return base.replace(/\.glb$/i, "");
}

export function defaultsForSlot(slotId: string): Partial<LockedBrief> {
  const slot = UNITY_SLOTS.find((s) => s.id === slotId);
  if (!slot) return {};
  const assetSlot = assetSlotFromUnityPath(slot.unityPath);
  const piece = PIECE_KEYS.find((p) => p.key === assetSlot);
  const gardenClass =
    piece?.garden === "white"
      ? ("White" as const)
      : piece?.garden === "red"
        ? ("Red" as const)
        : piece?.garden === "special"
          ? ("Special" as const)
          : piece
            ? ("Accent" as const)
            : assetSlot === "Board" || assetSlot === "PlayerStand"
              ? ("n/a" as const)
              : ("Accent" as const);
  const discBodyHex =
    gardenClass === "White"
      ? PALETTE.whiteCeramic
      : gardenClass === "Red"
        ? PALETTE.redTerracotta
        : "neutral glaze";

  return {
    assetSlot,
    pieceType: piece?.type || (assetSlot === "Board" ? "Board" : assetSlot === "PlayerStand" ? "Stand" : "n/a"),
    gardenClass,
    discBodyHex,
    iconInlay: piece
      ? `Low-relief ${piece.type} species mark only; disc carries garden class color`
      : "Prop silhouette only; no garden disc recolor",
    silhouette:
      "top-down ceramic disc with low-relief inlay; keep circular tile footprint; readable at tray scale",
    style:
      "hinoki tea-house ceramic; warm museum glaze; not neon; not purple chrome; not Skud sticker art; not dark-cyber",
    meshGoal: "clean game-ready tile/board prop; single readable object; no scene furniture; no extra boards",
    topologyHint:
      "prefer moderate poly for mobile/WebGL; avoid hair/particles/ultra-thin stems that break at tray scale",
    inputMode: "image-to-3D",
    referencePlates: "",
    negative:
      "Host/Opponent team jerseys; seat-colored discs; square chess pieces; Skud arrange/plant props; watermarks; multiple tiles in one mesh; redesigning the point lattice",
    output: `GLB draft for Blender cleanup → Unity Resources/<folder>/${assetSlot}.glb`,
    licenseNote: "owned for this Project / generated for Harmonic Journey",
    doNot: "change garden rules; invent new piece types; rename the slot",
  };
}

export type GateValidation =
  | { ok: true; gate: GateChecklist; brief: LockedBrief; slotId: string; assetSlot: string }
  | { ok: false; missing: string[]; errors: string[] };

export function validateMeshyJob(req: MeshyJobRequest): GateValidation {
  const missing: string[] = [];
  const errors: string[] = [];

  if (!req.slotId?.trim()) {
    missing.push("slotId");
  }

  const gate = { ...(req.gate || {}) } as Partial<GateChecklist>;
  for (const key of GATE_KEYS) {
    if (gate[key] !== true) missing.push(`gate.${key}`);
  }

  const brief = { ...(req.brief || {}) } as Partial<LockedBrief>;
  for (const key of REQUIRED_BRIEF_FIELDS) {
    const val = brief[key];
    if (typeof val !== "string" || !val.trim()) missing.push(`brief.${key}`);
  }

  const slot = UNITY_SLOTS.find((s) => s.id === req.slotId);
  if (!slot) {
    errors.push("Unknown slotId");
  } else {
    const eligible = meshyEligibleSlots().some((s) => s.id === slot.id);
    if (!eligible) {
      errors.push("Slot is not a Meshy GLB target (Tile_* / Board / PlayerStand only)");
    }
    const expected = assetSlotFromUnityPath(slot.unityPath);
    if (brief.assetSlot && brief.assetSlot.trim() !== expected) {
      errors.push(`brief.assetSlot must match slot Resources key (${expected})`);
    }
  }

  if (brief.inputMode === "image-to-3D" && !req.imageBase64?.trim()) {
    errors.push("image-to-3D requires imageBase64 (locked Gemini plate)");
  }
  if (brief.inputMode === "text-to-3D" && req.imageBase64?.trim()) {
    // Allowed but discouraged — still ok; we prefer image mode.
  }
  if (brief.inputMode && brief.inputMode !== "image-to-3D" && brief.inputMode !== "text-to-3D") {
    errors.push("brief.inputMode must be image-to-3D or text-to-3D");
  }

  if (brief.gardenClass === "White" && brief.discBodyHex && brief.discBodyHex.toUpperCase() !== PALETTE.whiteCeramic.toUpperCase()) {
    errors.push(`White garden disc must be ${PALETTE.whiteCeramic}`);
  }
  if (brief.gardenClass === "Red" && brief.discBodyHex && brief.discBodyHex.toUpperCase() !== PALETTE.redTerracotta.toUpperCase()) {
    errors.push(`Red garden disc must be ${PALETTE.redTerracotta}`);
  }

  if (missing.length || errors.length) {
    return { ok: false, missing, errors };
  }

  return {
    ok: true,
    gate: gate as GateChecklist,
    brief: brief as LockedBrief,
    slotId: req.slotId,
    assetSlot: (brief.assetSlot as string).trim(),
  };
}

/** Full copy-paste lock — used for logging / operator paste; not truncated. */
export function formatPristinePrompt(brief: LockedBrief): string {
  return [
    "PROJECT: Harmonic Journey / PaiSho (Unity URP garden board game)",
    `ASSET_SLOT: ${brief.assetSlot}`,
    `PIECE_TYPE: ${brief.pieceType}`,
    `GARDEN_CLASS: ${brief.gardenClass}`,
    `DISC_BODY_HEX: ${brief.discBodyHex}`,
    `ICON_INLAY: ${brief.iconInlay}`,
    `SILHOUETTE: ${brief.silhouette}`,
    `STYLE: ${brief.style}`,
    `MESH_GOAL: ${brief.meshGoal}`,
    `TOPOLOGY_HINT: ${brief.topologyHint}`,
    `INPUT_MODE: ${brief.inputMode}`,
    `REFERENCE_PLATES: ${brief.referencePlates}`,
    `NEGATIVE: ${brief.negative}`,
    `OUTPUT: ${brief.output}`,
    `LICENSE_NOTE: ${brief.licenseNote}`,
    `DO_NOT: ${brief.doNot}`,
  ].join("\n");
}

/**
 * Meshy text-to-3D / texture_prompt max 800 chars.
 * Compress the locked template without ideation fluff.
 */
export function compactPromptForMeshyApi(brief: LockedBrief, max = 800): string {
  const full = formatPristinePrompt(brief);
  if (full.length <= max) return full;
  const compact = [
    `Harmonic Journey PaiSho ${brief.assetSlot}`,
    `${brief.pieceType} ${brief.gardenClass} disc ${brief.discBodyHex}`,
    brief.iconInlay,
    brief.silhouette,
    brief.style,
    brief.meshGoal,
    brief.topologyHint,
    `NEG: ${brief.negative}`,
    brief.licenseNote,
  ]
    .join(". ")
    .replace(/\s+/g, " ")
    .trim();
  return compact.length <= max ? compact : compact.slice(0, max - 1);
}

export function emptyGate(): GateChecklist {
  return {
    lockedBrief: false,
    refsAttached: false,
    silhouetteLocked: false,
    gardenDiscColorsLocked: false,
    slotNameLocked: false,
    resolutionNoted: false,
    licenseOwnership: false,
    pipelineStageCorrect: false,
    creditLogReady: false,
  };
}
