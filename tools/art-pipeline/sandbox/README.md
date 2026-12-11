# Art pipeline sandbox

Safe parallel workspace for visual-package experiments. **Never** overwrite production Resources keys from here.

## Jasmine tile pass

| Folder | Role |
|---|---|
| `jasmine-originals/` | Exact copies of production Jasmine sources before any edit |
| `jasmine-candidates/` | Improved GLB/texture candidates + before/after notes |

Scripts (run from repo root):

```bash
node tools/art-pipeline/sandbox/inspect-jasmine.mjs [path.glb]
node tools/art-pipeline/sandbox/cleanup-jasmine-candidate.mjs
```

Production slot `Assets/Resources/PieceVisuals/Tile_Jasmine.glb` stays untouched until a coordinated drop-in PR.
