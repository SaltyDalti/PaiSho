#!/usr/bin/env node
/**
 * Jasmine tile cleanup — writes CANDIDATES only.
 * Never touches Assets/Resources/PieceVisuals/Tile_Jasmine.glb.
 *
 * From repo root:
 *   node tools/art-pipeline/sandbox/cleanup-jasmine-candidate.mjs
 *
 * Inputs:  tools/art-pipeline/sandbox/jasmine-originals/PieceVisuals/Tile_Jasmine.glb
 * Outputs: tools/art-pipeline/sandbox/jasmine-candidates/
 */
import { createRequire } from 'module';
import { mkdirSync, writeFileSync, copyFileSync, statSync, readFileSync } from 'fs';
import { join, dirname } from 'path';
import { fileURLToPath } from 'url';
import { createHash } from 'crypto';

const __dirname = dirname(fileURLToPath(import.meta.url));
const repoRoot = join(__dirname, '../../..');
const depsPkg = join(repoRoot, 'tools/glbopt-deps/package.json');
const require = createRequire(depsPkg);

const { NodeIO } = require('@gltf-transform/core');
const { ALL_EXTENSIONS } = require('@gltf-transform/extensions');
const fns = require('@gltf-transform/functions');
const { MeshoptSimplifier } = require('meshoptimizer');
const sharp = require('sharp');

const WHITE_DISC = { hex: '#F4F0EA', rgb: [244 / 255, 240 / 255, 234 / 255] };
const STANDARD_TILE_HEIGHT = 0.4;
const TEX_MAX = 512;

const origGlb = join(
  __dirname,
  'jasmine-originals/PieceVisuals/Tile_Jasmine.glb',
);
const outDir = join(__dirname, 'jasmine-candidates');
mkdirSync(outDir, { recursive: true });
mkdirSync(join(outDir, 'textures'), { recursive: true });

function sha256(buf) {
  return createHash('sha256').update(buf).digest('hex');
}

function ensureIndexedTriangles(doc, prim) {
  if (prim.getIndices()) return false;
  const pos = prim.getAttribute('POSITION');
  if (!pos || prim.getMode() !== 4) return false;
  const n = pos.getCount();
  if (n % 3 !== 0) return false;
  const arr = n < 65536 ? new Uint16Array(n) : new Uint32Array(n);
  for (let i = 0; i < n; i++) arr[i] = i;
  prim.setIndices(doc.createAccessor().setType('SCALAR').setArray(arr));
  return true;
}

function positionWeld(prim, decimals = 3) {
  const pos = prim.getAttribute('POSITION');
  const uv = prim.getAttribute('TEXCOORD_0');
  const idx = prim.getIndices();
  if (!pos || !idx) return;
  const posA = pos.getArray();
  const uvA = uv ? uv.getArray() : null;
  const idxA = idx.getArray();
  const map = new Map();
  const newPos = [];
  const newUv = uvA ? [] : null;
  const remap = new Int32Array(pos.getCount());
  const fmt = (n) => n.toFixed(decimals);
  for (let i = 0; i < pos.getCount(); i++) {
    const k = `${fmt(posA[i * 3])}|${fmt(posA[i * 3 + 1])}|${fmt(posA[i * 3 + 2])}`;
    if (!map.has(k)) {
      map.set(k, newPos.length / 3);
      newPos.push(posA[i * 3], posA[i * 3 + 1], posA[i * 3 + 2]);
      if (newUv) newUv.push(uvA[i * 2], uvA[i * 2 + 1]);
    }
    remap[i] = map.get(k);
  }
  const vcount = newPos.length / 3;
  const newIdx =
    vcount < 65536 ? new Uint16Array(idx.getCount()) : new Uint32Array(idx.getCount());
  for (let i = 0; i < idx.getCount(); i++) newIdx[i] = remap[idxA[i]];
  pos.setArray(new Float32Array(newPos));
  if (uv && newUv) uv.setArray(new Float32Array(newUv));
  prim.setAttribute('NORMAL', null);
  prim.setAttribute('TANGENT', null);
  idx.setArray(newIdx);
}

function computeVertexNormals(doc, prim) {
  const pos = prim.getAttribute('POSITION');
  const idx = prim.getIndices();
  if (!pos || !idx) return;
  const p = pos.getArray();
  const ix = idx.getArray();
  const nrm = new Float32Array(pos.getCount() * 3);
  for (let t = 0; t < ix.length; t += 3) {
    const i0 = ix[t];
    const i1 = ix[t + 1];
    const i2 = ix[t + 2];
    const ax = p[i0 * 3];
    const ay = p[i0 * 3 + 1];
    const az = p[i0 * 3 + 2];
    const bx = p[i1 * 3];
    const by = p[i1 * 3 + 1];
    const bz = p[i1 * 3 + 2];
    const cx = p[i2 * 3];
    const cy = p[i2 * 3 + 1];
    const cz = p[i2 * 3 + 2];
    const ux = bx - ax;
    const uy = by - ay;
    const uz = bz - az;
    const vx = cx - ax;
    const vy = cy - ay;
    const vz = cz - az;
    let nx = uy * vz - uz * vy;
    let ny = uz * vx - ux * vz;
    let nz = ux * vy - uy * vx;
    const len = Math.hypot(nx, ny, nz) || 1;
    nx /= len;
    ny /= len;
    nz /= len;
    for (const i of [i0, i1, i2]) {
      nrm[i * 3] += nx;
      nrm[i * 3 + 1] += ny;
      nrm[i * 3 + 2] += nz;
    }
  }
  for (let i = 0; i < pos.getCount(); i++) {
    const len = Math.hypot(nrm[i * 3], nrm[i * 3 + 1], nrm[i * 3 + 2]) || 1;
    nrm[i * 3] /= len;
    nrm[i * 3 + 1] /= len;
    nrm[i * 3 + 2] /= len;
  }
  prim.setAttribute('NORMAL', doc.createAccessor().setType('VEC3').setArray(nrm));
}

function meshBounds(mesh) {
  let min = [Infinity, Infinity, Infinity];
  let max = [-Infinity, -Infinity, -Infinity];
  let verts = 0;
  let tris = 0;
  for (const prim of mesh.listPrimitives()) {
    const pos = prim.getAttribute('POSITION');
    const idx = prim.getIndices();
    if (!pos) continue;
    verts += pos.getCount();
    tris += idx ? idx.getCount() / 3 : pos.getCount() / 3;
    const a = pos.getArray();
    for (let i = 0; i < a.length; i += 3) {
      min[0] = Math.min(min[0], a[i]);
      max[0] = Math.max(max[0], a[i]);
      min[1] = Math.min(min[1], a[i + 1]);
      max[1] = Math.max(max[1], a[i + 1]);
      min[2] = Math.min(min[2], a[i + 2]);
      max[2] = Math.max(max[2], a[i + 2]);
    }
  }
  return {
    min,
    max,
    size: [max[0] - min[0], max[1] - min[1], max[2] - min[2]],
    verts,
    tris,
  };
}

function translateMeshY(mesh, dy) {
  for (const prim of mesh.listPrimitives()) {
    const pos = prim.getAttribute('POSITION');
    if (!pos) continue;
    const a = pos.getArray();
    for (let i = 1; i < a.length; i += 3) a[i] += dy;
    pos.setArray(a);
  }
}

function scaleMeshYAround(mesh, factor, pivotY) {
  for (const prim of mesh.listPrimitives()) {
    const pos = prim.getAttribute('POSITION');
    if (!pos) continue;
    const a = pos.getArray();
    for (let i = 1; i < a.length; i += 3) {
      a[i] = pivotY + (a[i] - pivotY) * factor;
    }
    pos.setArray(a);
  }
}

function summarize(doc) {
  const nodes = [];
  for (const n of doc.getRoot().listNodes()) {
    const mesh = n.getMesh();
    nodes.push({
      name: n.getName(),
      mesh: mesh?.getName() || null,
      bounds: mesh ? meshBounds(mesh) : null,
    });
  }
  const mats = doc.getRoot().listMaterials().map((m) => ({
    name: m.getName(),
    base: m.getBaseColorFactor(),
    metal: m.getMetallicFactor(),
    rough: m.getRoughnessFactor(),
  }));
  const tex = doc.getRoot().listTextures().map((t) => ({
    name: t.getName(),
    mime: t.getMimeType(),
    bytes: t.getImage()?.byteLength || 0,
  }));
  return { nodes, mats, tex };
}

async function tintTextureTowardWhite(imageBytes, mime) {
  const img = sharp(Buffer.from(imageBytes));
  const { data, info } = await img
    .ensureAlpha()
    .raw()
    .toBuffer({ resolveWithObject: true });
  const out = Buffer.alloc(data.length);
  const tr = WHITE_DISC.rgb[0];
  const tg = WHITE_DISC.rgb[1];
  const tb = WHITE_DISC.rgb[2];
  for (let i = 0; i < data.length; i += 4) {
    const r = data[i] / 255;
    const g = data[i + 1] / 255;
    const b = data[i + 2] / 255;
    // Keep luminance variation; pull chroma toward warm white ceramic.
    const lum = 0.2126 * r + 0.7152 * g + 0.0722 * b;
    const mixed = lum * 0.55 + 0.45; // lift midtones toward ceramic
    out[i] = Math.min(255, Math.round((tr * 0.72 + mixed * 0.28) * 255));
    out[i + 1] = Math.min(255, Math.round((tg * 0.72 + mixed * 0.28) * 255));
    out[i + 2] = Math.min(255, Math.round((tb * 0.72 + mixed * 0.28) * 255));
    out[i + 3] = data[i + 3];
  }
  return sharp(out, {
    raw: { width: info.width, height: info.height, channels: 4 },
  })
    .jpeg({ quality: 85 })
    .toBuffer();
}

async function resizeTexture(imageBytes, mime, maxEdge) {
  const meta = await sharp(Buffer.from(imageBytes)).metadata();
  const pipeline = sharp(Buffer.from(imageBytes))
    .rotate()
    .resize({
      width: Math.min(maxEdge, meta.width || maxEdge),
      height: Math.min(maxEdge, meta.height || maxEdge),
      fit: 'inside',
      withoutEnlargement: true,
    });
  if (mime?.includes('png')) {
    // Crush bulky MR/gloss maps; palette when safe.
    return pipeline.png({ compressionLevel: 9, palette: true, quality: 80 }).toBuffer();
  }
  return pipeline.jpeg({ quality: 80 }).toBuffer();
}

async function buildCandidate({ whiteDiscTint }) {
  await MeshoptSimplifier.ready;
  const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
  const doc = await io.read(origGlb);
  const before = summarize(doc);
  const notes = [];

  // 1) Rename inlay node to stable Face convention (matches Lily/Rose).
  for (const n of doc.getRoot().listNodes()) {
    const name = n.getName() || '';
    if (/jasmine\s*face/i.test(name) || (name.toLowerCase().includes('face') && name !== 'Face')) {
      notes.push(`renamed node "${name}" → "Face"`);
      n.setName('Face');
    }
  }

  // 2) Seat tile: bottom at Y=0, height STANDARD_TILE_HEIGHT, face near top.
  let tileNode = null;
  let faceNode = null;
  for (const n of doc.getRoot().listNodes()) {
    if ((n.getName() || '').toLowerCase() === 'tile') tileNode = n;
    if ((n.getName() || '').toLowerCase() === 'face') faceNode = n;
  }
  if (tileNode?.getMesh()) {
    const b = meshBounds(tileNode.getMesh());
    const dy = -b.min[1];
    if (Math.abs(dy) > 1e-5) {
      translateMeshY(tileNode.getMesh(), dy);
      notes.push(`translated Tile mesh Y by ${dy.toFixed(4)} (bottom→0)`);
    }
    const b2 = meshBounds(tileNode.getMesh());
    const height = b2.size[1];
    if (height > 1e-5 && Math.abs(height - STANDARD_TILE_HEIGHT) > 0.01) {
      const factor = STANDARD_TILE_HEIGHT / height;
      scaleMeshYAround(tileNode.getMesh(), factor, 0);
      notes.push(`scaled Tile Y ×${factor.toFixed(4)} → height ${STANDARD_TILE_HEIGHT}`);
    }
  }
  if (faceNode?.getMesh() && tileNode?.getMesh()) {
    // Match Lily: place face flush with tile top (tiny lift so it reads as inlay).
    const tileB = meshBounds(tileNode.getMesh());
    const faceB = meshBounds(faceNode.getMesh());
    const targetFaceY = tileB.max[1] - faceB.size[1] * 0.5;
    const faceMid = (faceB.min[1] + faceB.max[1]) / 2;
    const lift = targetFaceY - faceMid;
    if (Math.abs(lift) > 1e-5) {
      translateMeshY(faceNode.getMesh(), lift);
      notes.push(`lifted Face Y by ${lift.toFixed(4)} to sit on disc top`);
    }
  }

  // 3) Material hygiene — white garden disc contract.
  for (const mat of doc.getRoot().listMaterials()) {
    const name = mat.getName() || '';
    if (/terracotta|earth|tile|body/i.test(name) && !/ceramic|face|inlay|old used/i.test(name)) {
      mat.setName('WhiteGardenCeramic');
      mat.setBaseColorFactor([WHITE_DISC.rgb[0], WHITE_DISC.rgb[1], WHITE_DISC.rgb[2], 1]);
      mat.setMetallicFactor(0);
      mat.setRoughnessFactor(0.55);
      notes.push(`body material → WhiteGardenCeramic base ${WHITE_DISC.hex}, metal=0`);
    } else if (/ceramic|old used/i.test(name)) {
      mat.setName('JasmineInlayCeramic');
      mat.setMetallicFactor(0);
      mat.setRoughnessFactor(0.72);
      notes.push('inlay material → JasmineInlayCeramic, metal=0');
    }
  }

  // 4) Optional albedo tint of red terracotta basecolor toward #F4F0EA.
  if (whiteDiscTint) {
    for (const tex of doc.getRoot().listTextures()) {
      const name = tex.getName() || '';
      if (!/BaseColor|basecolor|diffuse/i.test(name)) continue;
      if (!/Terracotta|terracotta|GWC/i.test(name)) continue;
      const img = tex.getImage();
      if (!img) continue;
      const tinted = await tintTextureTowardWhite(img, tex.getMimeType());
      tex.setImage(tinted);
      tex.setMimeType('image/jpeg');
      tex.setName('WhiteGardenCeramic_BaseColor');
      writeFileSync(join(outDir, 'textures/WhiteGardenCeramic_BaseColor.jpg'), tinted);
      notes.push(`tinted terracotta basecolor → warm white ceramic ${WHITE_DISC.hex}`);
    }
  }

  // 5) Resize oversized textures for WebGL/phone.
  for (const tex of doc.getRoot().listTextures()) {
    const img = tex.getImage();
    if (!img) continue;
    const resized = await resizeTexture(img, tex.getMimeType(), TEX_MAX);
    if (resized.byteLength < img.byteLength) {
      notes.push(
        `resized tex ${tex.getName()} ${img.byteLength}→${resized.byteLength} bytes (max ${TEX_MAX})`,
      );
      tex.setImage(resized);
    }
  }

  // 6) Index + weld; simplify disc body only — keep Face inlay readable at tray scale.
  const faceMeshes = new Set();
  for (const n of doc.getRoot().listNodes()) {
    if ((n.getName() || '').toLowerCase() === 'face' && n.getMesh()) faceMeshes.add(n.getMesh());
  }
  for (const mesh of doc.getRoot().listMeshes()) {
    for (const prim of mesh.listPrimitives()) {
      if (ensureIndexedTriangles(doc, prim)) notes.push(`indexed unindexed tris on ${mesh.getName()}`);
      positionWeld(prim, faceMeshes.has(mesh) ? 4 : 3);
    }
  }
  await doc.transform(fns.dedup(), fns.weld({ overwrite: true }));

  const lockBorder =
    typeof MeshoptSimplifier.LockBorder === 'number' ? MeshoptSimplifier.LockBorder : 1;
  for (const mesh of doc.getRoot().listMeshes()) {
    if (faceMeshes.has(mesh)) {
      notes.push(`Face mesh ${mesh.getName()}: index+weld only (preserve inlay silhouette)`);
      continue;
    }
    for (const prim of mesh.listPrimitives()) {
      const pos = prim.getAttribute('POSITION');
      const idx = prim.getIndices();
      if (!pos || !idx) continue;
      const posA = pos.getArray();
      const idxA = Uint32Array.from(idx.getArray());
      const beforeTris = idxA.length / 3;
      const ratio = 0.2;
      const targetCount = Math.max(3, Math.floor(beforeTris * ratio)) * 3;
      const [dst] = MeshoptSimplifier.simplify(idxA, posA, 3, targetCount, 0.02, lockBorder);
      if (dst && dst.length >= 3) {
        const out = pos.getCount() < 65536 ? new Uint16Array(dst) : new Uint32Array(dst);
        idx.setArray(out);
        notes.push(
          `simplify Tile ${mesh.getName()} tris ${Math.round(beforeTris)}→${Math.round(out.length / 3)}`,
        );
      }
    }
  }
  await doc.transform(fns.prune());
  for (const mesh of doc.getRoot().listMeshes()) {
    for (const prim of mesh.listPrimitives()) {
      computeVertexNormals(doc, prim);
    }
  }
  notes.push('recompute normals after disc simplify');

  const after = summarize(doc);
  const tag = whiteDiscTint ? 'white-disc' : 'geom';
  const outPath = join(outDir, `Tile_Jasmine.candidate.${tag}.glb`);
  await io.write(outPath, doc);
  const buf = readFileSync(outPath);
  return {
    outPath,
    tag,
    bytes: buf.length,
    sha256: sha256(buf),
    before,
    after,
    notes,
  };
}

const origBuf = readFileSync(origGlb);
const report = {
  generatedAt: new Date().toISOString(),
  zoneNote: 'timestamps UTC; report America/Denver in docs',
  original: {
    path: 'tools/art-pipeline/sandbox/jasmine-originals/PieceVisuals/Tile_Jasmine.glb',
    bytes: origBuf.length,
    sha256: sha256(origBuf),
  },
  productionUntouched: 'Assets/Resources/PieceVisuals/Tile_Jasmine.glb',
  meshy: {
    status: 'skipped',
    reason:
      'MESHY_API_KEY is bound for published art-pipeline app but unset on this VM; no key invented. Cleanup used gltf-transform + sharp (Blender not installed).',
    lockedBriefReady: true,
    preferredMode: 'image-to-3D after Gemini white-disc plate',
  },
  gardenDiscContract: {
    jasmineClass: 'White',
    discHex: WHITE_DISC.hex,
    redHex: '#9E4A38',
  },
  candidates: [],
};

const geom = await buildCandidate({ whiteDiscTint: false });
report.candidates.push(geom);
const white = await buildCandidate({ whiteDiscTint: true });
report.candidates.push(white);

// Prefer white-disc as the hero candidate alias for review.
copyFileSync(white.outPath, join(outDir, 'Tile_Jasmine.candidate.glb'));
report.heroCandidate = 'tools/art-pipeline/sandbox/jasmine-candidates/Tile_Jasmine.candidate.glb';

writeFileSync(join(outDir, 'before-after.json'), JSON.stringify(report, null, 2));

const md = `# Jasmine candidate before / after

Production \`Assets/Resources/PieceVisuals/Tile_Jasmine.glb\` was **not** modified.

| | Original sandbox copy | Hero candidate (\`Tile_Jasmine.candidate.glb\`) |
|---|---|---|
| Bytes | ${report.original.bytes} | ${white.bytes} |
| SHA-256 | \`${report.original.sha256}\` | \`${white.sha256}\` |

## What changed (candidate only)

${white.notes.map((n) => `- ${n}`).join('\n')}

## Geometry snapshot

### Before (Tile / Face)
\`\`\`json
${JSON.stringify(geom.before.nodes, null, 2)}
\`\`\`

### After (white-disc candidate)
\`\`\`json
${JSON.stringify(white.after.nodes, null, 2)}
\`\`\`

## Meshy

${report.meshy.reason}

Locked prompt fields live in \`docs/jasmine-tile-pass.md\` / this sandbox \`meshy-locked-brief.txt\`.
`;
writeFileSync(join(outDir, 'BEFORE_AFTER.md'), md);

const brief = `PROJECT: Harmonic Journey / PaiSho (Unity URP garden board game)
ASSET_SLOT: Tile_Jasmine
PIECE_TYPE: Jasmine
GARDEN_CLASS: White
DISC_BODY_HEX: #F4F0EA
ICON_INLAY: Low-relief jasmine blossom mark only; disc carries white garden class color
SILHOUETTE: top-down ceramic disc with low-relief inlay; keep circular tile footprint; readable at tray scale
STYLE: hinoki tea-house ceramic; warm museum glaze; not neon; not purple chrome; not Skud sticker art; not dark-cyber
MESH_GOAL: clean game-ready tile; single readable object; no scene furniture; no extra boards
TOPOLOGY_HINT: prefer moderate poly for mobile/WebGL; avoid hair/particles/ultra-thin stems that break at tray scale
INPUT_MODE: image-to-3D (preferred) | text-to-3D only if no plate
REFERENCE_PLATES: tools/art-pipeline/sandbox/jasmine-candidates/textures/WhiteGardenCeramic_BaseColor.jpg (interim tint); prefer new Gemini orthographic plate before Meshy burn
NEGATIVE: Host/Opponent team jerseys; seat-colored discs; square chess pieces; Skud arrange/plant props; watermarks; multiple tiles in one mesh; redesigning the point lattice; red terracotta body for white flower
OUTPUT: GLB draft for Blender cleanup → Unity Resources/PieceVisuals/Tile_Jasmine.glb (coordinated drop-in only)
LICENSE_NOTE: generated for Harmonic Journey / owned for this Project
DO_NOT: change garden rules; invent new piece types; rename the slot; burn Meshy without §3 gate
`;
writeFileSync(join(outDir, 'meshy-locked-brief.txt'), brief);

console.log(JSON.stringify({
  hero: report.heroCandidate,
  originalBytes: report.original.bytes,
  candidateBytes: white.bytes,
  notes: white.notes.length,
}, null, 2));
