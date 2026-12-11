# Jasmine candidate before / after

Production `Assets/Resources/PieceVisuals/Tile_Jasmine.glb` was **not** modified.

| | Original sandbox copy | Hero candidate (`Tile_Jasmine.candidate.glb`) |
|---|---|---|
| Bytes | 1374768 | 354580 |
| SHA-256 | `7f52b64fe291592f4fe1f6837856b57f3db28b7304a0c771f07e56ab0b4cd3b8` | `f79bcedf848c52d2e2850914f8edc326f809c16e4ee7bb73051e34c82741a110` |

## What changed (candidate only)

- renamed node "Jasmine Face" → "Face"
- translated Tile mesh Y by 0.0434 (bottom→0)
- lifted Face Y by 0.0931 to sit on disc top
- body material → WhiteGardenCeramic base #F4F0EA, metal=0
- inlay material → JasmineInlayCeramic, metal=0
- tinted terracotta basecolor → warm white ceramic #F4F0EA
- resized tex GWC_Terracotta_Coarse_Red_Normal 62644→41710 bytes (max 512)
- resized tex WhiteGardenCeramic_BaseColor 2961→2881 bytes (max 512)
- resized tex GWC_Terracotta_Coarse_Red_Metallic-GWC_Terracotta_Coarse_Red_Roughness 182725→41435 bytes (max 512)
- resized tex ceramic_specular 3337→1801 bytes (max 512)
- resized tex ceramic_normal_opengl 16399→11056 bytes (max 512)
- resized tex ceramic_glossiness 219242→56739 bytes (max 512)
- indexed unindexed tris on Cylinder.003
- indexed unindexed tris on Curve
- simplify Tile Cylinder.003 tris 11012→2200
- Face mesh Curve: index+weld only (preserve inlay silhouette)
- recompute normals after disc simplify

## Geometry snapshot

### Before (Tile / Face)
```json
[
  {
    "name": "Tile",
    "mesh": "Cylinder.003",
    "bounds": {
      "min": [
        -0.9999635219573975,
        -0.04344929754734039,
        -0.9999635219573975
      ],
      "max": [
        1,
        0.3565593361854553,
        0.9999635219573975
      ],
      "size": [
        1.9999635219573975,
        0.4000086337327957,
        1.999927043914795
      ],
      "verts": 33036,
      "tris": 11012
    }
  },
  {
    "name": "Jasmine Face",
    "mesh": "Curve",
    "bounds": {
      "min": [
        -0.7473267912864685,
        0.30452024936676025,
        -0.7523336410522461
      ],
      "max": [
        0.7460723519325256,
        0.3068847954273224,
        0.7773836851119995
      ],
      "size": [
        1.4933991432189941,
        0.002364546060562134,
        1.5297173261642456
      ],
      "verts": 1218,
      "tris": 406
    }
  }
]
```

### After (white-disc candidate)
```json
[
  {
    "name": "Tile",
    "mesh": "Cylinder.003",
    "bounds": {
      "min": [
        -0.9999635219573975,
        0,
        -0.9999635219573975
      ],
      "max": [
        1,
        0.4000086188316345,
        0.9999635219573975
      ],
      "size": [
        1.9999635219573975,
        0.4000086188316345,
        1.999927043914795
      ],
      "verts": 5476,
      "tris": 2200
    }
  },
  {
    "name": "Face",
    "mesh": "Curve",
    "bounds": {
      "min": [
        -0.7473267912864685,
        0.3976440727710724,
        -0.7523336410522461
      ],
      "max": [
        0.7460723519325256,
        0.4000086188316345,
        0.7773836851119995
      ],
      "size": [
        1.4933991432189941,
        0.002364546060562134,
        1.5297173261642456
      ],
      "verts": 187,
      "tris": 406
    }
  }
]
```

## Meshy

MESHY_API_KEY is bound for published art-pipeline app but unset on this VM; no key invented. Cleanup used gltf-transform + sharp (Blender not installed).

Locked prompt fields live in `docs/jasmine-tile-pass.md` / this sandbox `meshy-locked-brief.txt`.
