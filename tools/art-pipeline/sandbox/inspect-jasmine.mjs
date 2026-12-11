#!/usr/bin/env node
/**
 * Inspect Jasmine GLB structure (read-only).
 * Run from repo root:
 *   node tools/art-pipeline/sandbox/inspect-jasmine.mjs [path.glb]
 */
import { createRequire } from 'module';
import { dirname, join } from 'path';
import { fileURLToPath } from 'url';

const __dirname = dirname(fileURLToPath(import.meta.url));
const require = createRequire(join(__dirname, '../../glbopt-deps/package.json'));
const { NodeIO } = require('@gltf-transform/core');
const { ALL_EXTENSIONS } = require('@gltf-transform/extensions');

const input = process.argv[2] || 'Assets/Resources/PieceVisuals/Tile_Jasmine.glb';
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
const doc = await io.read(input);
const root = doc.getRoot();

console.log('FILE', input);
console.log('=== NODES ===');
function walk(n, depth = 0) {
  const m = n.getMesh();
  const t = n.getTranslation();
  const sc = n.getScale();
  console.log(
    '  '.repeat(depth) +
      `- ${n.getName() || '(unnamed)'} mesh=${m ? m.getName() : '-'} t=[${t.map((x) => +x.toFixed(4))}] s=[${sc.map((x) => +x.toFixed(4))}]`,
  );
  for (const c of n.listChildren()) walk(c, depth + 1);
}
for (const s of root.listScenes()) {
  console.log('scene', s.getName() || '(default)');
  for (const n of s.listChildren()) walk(n);
}

console.log('=== MESHES ===');
for (const mesh of root.listMeshes()) {
  console.log(' mesh', mesh.getName());
  for (const prim of mesh.listPrimitives()) {
    const pos = prim.getAttribute('POSITION');
    const idx = prim.getIndices();
    const mat = prim.getMaterial();
    const min = [Infinity, Infinity, Infinity];
    const max = [-Infinity, -Infinity, -Infinity];
    if (pos) {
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
    console.log(
      '  prim verts',
      pos?.getCount(),
      'tris',
      idx ? idx.getCount() / 3 : 'unindexed',
      'mat',
      mat?.getName(),
    );
    console.log('  bbox size', [
      +(max[0] - min[0]).toFixed(4),
      +(max[1] - min[1]).toFixed(4),
      +(max[2] - min[2]).toFixed(4),
    ]);
    console.log('  min', min.map((x) => +x.toFixed(4)), 'max', max.map((x) => +x.toFixed(4)));
  }
}

console.log('=== MATERIALS ===');
for (const mat of root.listMaterials()) {
  console.log(
    JSON.stringify({
      name: mat.getName(),
      base: mat.getBaseColorFactor(),
      metal: mat.getMetallicFactor(),
      rough: mat.getRoughnessFactor(),
      emis: mat.getEmissiveFactor(),
      alpha: mat.getAlphaMode(),
      tex: !!mat.getBaseColorTexture(),
      normal: !!mat.getNormalTexture(),
      mr: !!mat.getMetallicRoughnessTexture(),
    }),
  );
}

console.log('=== TEXTURES ===');
for (const img of root.listTextures()) {
  console.log(' tex', img.getName(), 'mime', img.getMimeType(), 'bytes', img.getImage()?.byteLength);
}

console.log('anims', root.listAnimations().length, 'cams', root.listCameras().length);
