#!/usr/bin/env node
/**
 * Fire a live Meshy job for Tile_Jasmine (no local mesh simplify).
 *
 * Requires MESHY_API_KEY in the process env (Cloud Agent secret injection —
 * app-bound secrets do NOT appear on the VM).
 *
 * From repo root:
 *   node tools/art-pipeline/sandbox/meshy-jasmine-job.mjs
 *   node tools/art-pipeline/sandbox/meshy-jasmine-job.mjs --mode text
 *   node tools/art-pipeline/sandbox/meshy-jasmine-job.mjs --mode image --image path.png
 *
 * Downloads GLB into:
 *   tools/art-pipeline/sandbox/jasmine-candidates/meshy/
 * and mirrors under store media/meshy/Tile_Jasmine/drafts/ when writable.
 */
import { createHash } from "crypto";
import {
  mkdirSync,
  writeFileSync,
  readFileSync,
  existsSync,
  copyFileSync,
} from "fs";
import { dirname, join, resolve } from "path";
import { fileURLToPath } from "url";

const __dirname = dirname(fileURLToPath(import.meta.url));
const repoRoot = resolve(__dirname, "../../..");
const MESHY_BASE = "https://api.meshy.ai/openapi/v2";
const outDir = join(__dirname, "jasmine-candidates/meshy");
mkdirSync(outDir, { recursive: true });

const args = process.argv.slice(2);
function flag(name, fallback) {
  const i = args.indexOf(name);
  if (i >= 0 && args[i + 1]) return args[i + 1];
  return fallback;
}
const mode = flag("--mode", "text"); // text | image
const imagePath = flag("--image", "");

const key = process.env.MESHY_API_KEY?.trim();
if (!key) {
  console.error(
    JSON.stringify(
      {
        ok: false,
        error:
          "MESHY_API_KEY unset on this runtime. App-bound secrets only reach published hosting. Add MESHY_API_KEY as a Cloud Agent secret (same dashboard family as UNITY_EMAIL), then re-run.",
        cloudAgentsSecretsHint:
          "https://cursor.com/dashboard/cloud-agents (Secrets) — not Apps > App Secrets",
      },
      null,
      2,
    ),
  );
  process.exit(2);
}

const brief = {
  assetSlot: "Tile_Jasmine",
  pieceType: "Jasmine",
  gardenClass: "White",
  discBodyHex: "#F4F0EA",
  iconInlay:
    "Low-relief jasmine blossom mark only; disc carries white garden class color",
  silhouette:
    "top-down ceramic disc with low-relief inlay; keep circular tile footprint; readable at tray scale",
  style:
    "hinoki tea-house ceramic; warm museum glaze; not neon; not purple chrome; not Skud sticker art; not dark-cyber",
  meshGoal:
    "clean game-ready tile; single readable object; no scene furniture; no extra boards",
  topologyHint:
    "prefer moderate poly for mobile/WebGL; avoid hair/particles/ultra-thin stems that break at tray scale",
  inputMode: mode === "image" ? "image-to-3D" : "text-to-3D",
  referencePlates:
    mode === "image" && imagePath
      ? resolve(imagePath)
      : "none — exploratory text-to-3D per Dalton/coordinator direction (see what Meshy returns)",
  negative:
    "Host/Opponent team jerseys; seat-colored discs; square chess pieces; Skud arrange/plant props; watermarks; multiple tiles in one mesh; redesigning the point lattice; red terracotta body for white flower",
  output:
    "GLB draft for Blender cleanup → Unity Resources/PieceVisuals/Tile_Jasmine.glb (coordinated drop-in only)",
  licenseNote: "owned for this Project / generated for Harmonic Journey",
  doNot: "change garden rules; invent new piece types; rename the slot",
};

const pristine = [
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

const compact = [
  `${brief.pieceType} Pai Sho tile`,
  `white ceramic disc body ${brief.discBodyHex}`,
  brief.iconInlay,
  brief.silhouette,
  brief.style,
  brief.meshGoal,
  `avoid: ${brief.negative}`,
].join(". ");

const promptHash = createHash("sha256").update(pristine).digest("hex").slice(0, 16);
writeFileSync(join(outDir, "pristine-prompt.txt"), pristine);
writeFileSync(join(outDir, "compact-prompt.txt"), compact);

function authHeaders(json = true) {
  const h = { Authorization: `Bearer ${key}` };
  if (json) h["Content-Type"] = "application/json";
  return h;
}

async function sleep(ms) {
  await new Promise((r) => setTimeout(r, ms));
}

async function createJob() {
  if (mode === "image") {
    if (!imagePath || !existsSync(imagePath)) {
      throw new Error("--mode image requires --image <path> that exists");
    }
    const buf = readFileSync(imagePath);
    const ext = imagePath.toLowerCase().endsWith(".png")
      ? "image/png"
      : imagePath.toLowerCase().endsWith(".webp")
        ? "image/webp"
        : "image/jpeg";
    const body = {
      image_url: `data:${ext};base64,${buf.toString("base64")}`,
      ai_model: process.env.MESHY_AI_MODEL || "latest",
      texture_model: process.env.MESHY_TEXTURE_MODEL || "meshy-7",
      texture_prompt: compact,
      target_formats: ["glb"],
      should_remesh: true,
      topology: "triangle",
      target_polycount: 12000,
    };
    const res = await fetch(`${MESHY_BASE}/image-to-3d`, {
      method: "POST",
      headers: authHeaders(),
      body: JSON.stringify(body),
    });
    const text = await res.text();
    if (!res.ok) throw new Error(`create image-to-3d HTTP ${res.status}: ${text.slice(0, 400)}`);
    return JSON.parse(text);
  }

  const body = {
    prompt: compact,
    ai_model: process.env.MESHY_AI_MODEL || "latest",
    should_texture: true,
    texture_model: process.env.MESHY_TEXTURE_MODEL || "meshy-7",
    target_formats: ["glb"],
    topology: "triangle",
    target_polycount: 12000,
  };
  const res = await fetch(`${MESHY_BASE}/text-to-3d`, {
    method: "POST",
    headers: authHeaders(),
    body: JSON.stringify(body),
  });
  const text = await res.text();
  if (!res.ok) throw new Error(`create text-to-3d HTTP ${res.status}: ${text.slice(0, 400)}`);
  return JSON.parse(text);
}

async function poll(taskId) {
  for (let i = 0; i < 120; i++) {
    const res = await fetch(`${MESHY_BASE}/tasks/${encodeURIComponent(taskId)}`, {
      headers: authHeaders(false),
      cache: "no-store",
    });
    if (!res.ok) {
      const t = await res.text();
      throw new Error(`poll HTTP ${res.status}: ${t.slice(0, 300)}`);
    }
    const data = await res.json();
    const status = data.status;
    console.error(
      JSON.stringify({
        poll: i,
        id: taskId,
        status,
        progress: data.progress,
        credits: data.consumed_credits ?? null,
      }),
    );
    if (status === "SUCCEEDED") return data;
    if (status === "FAILED" || status === "CANCELED") {
      throw new Error(`task ${status}: ${data.task_error?.message || "unknown"}`);
    }
    await sleep(5000);
  }
  throw new Error("poll timeout");
}

const created = await createJob();
const taskId = created.id || created.result;
if (!taskId) {
  console.error("unexpected create payload", created);
  process.exit(1);
}
writeFileSync(join(outDir, "task-create.json"), JSON.stringify(created, null, 2));
const done = await poll(taskId);
writeFileSync(join(outDir, "task-result.json"), JSON.stringify(done, null, 2));

const glbUrl = done.output?.model_urls?.glb;
if (!glbUrl) throw new Error("SUCCEEDED but no GLB URL");
const glbRes = await fetch(glbUrl);
if (!glbRes.ok) throw new Error(`download GLB HTTP ${glbRes.status}`);
const glbBuf = Buffer.from(await glbRes.arrayBuffer());
const outGlb = join(outDir, `Tile_Jasmine.meshy.${promptHash}.glb`);
writeFileSync(outGlb, glbBuf);

const storeDraft = "/cursor/stores/bc-076ca061-9bd3-41cd-819e-6f7004622d46/media/meshy/Tile_Jasmine/drafts";
try {
  mkdirSync(storeDraft, { recursive: true });
  copyFileSync(outGlb, join(storeDraft, `Tile_Jasmine.meshy.${promptHash}.glb`));
} catch (err) {
  console.error("store mirror skipped", err instanceof Error ? err.message : err);
}

const summary = {
  ok: true,
  taskId,
  promptHash,
  mode: brief.inputMode,
  bytes: glbBuf.length,
  outGlb: outGlb.replace(repoRoot + "/", ""),
  credits: done.consumed_credits ?? null,
  thumbnail: done.output?.thumbnail_url || null,
};
writeFileSync(join(outDir, "summary.json"), JSON.stringify(summary, null, 2));
console.log(JSON.stringify(summary, null, 2));
