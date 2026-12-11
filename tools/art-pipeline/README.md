# Harmonic Journey · Art Pipeline

Private Cursor-publishable web app for Gemini 2D + Meshy 3D against the real Unity asset surface.

Credit gates for Meshy follow the Project store rulebook (`meshy-visual-rulebook.md`): pristine prompts only, image→3D preferred, log every call, no ideation burns.

## Run locally

```bash
cd tools/art-pipeline
npm install
npm run build   # cleans .next + exclusive lock (avoids Collecting page data JSON races)
npm run dev
```

Open `http://127.0.0.1:4317`.

Without `GEMINI_API_KEY` / `MESHY_API_KEY`, smoke/briefs/images/Meshy jobs use mock/sample fallbacks (this VM has no secret values).

Do not run two `npm run build` processes against the same checkout at once — Next page-data workers then hit empty manifests (`SyntaxError: Unexpected end of JSON input`). The build script refuses a second concurrent build via `.next-build.lockdir`.

## API

| Route | Purpose |
|---|---|
| `GET /api/smoke` | Gemini Generative Language smoke (or mock). Never returns the key. |
| `GET /api/slots` | Full Unity slot inventory. |
| `POST /api/brief` | Art brief for a slot (+ optional reference image). |
| `POST /api/generate` | Image gen/edit when key present; sample SVG otherwise. |
| `GET /api/meshy/smoke` | Free Meshy balance smoke (or mock). |
| `GET /api/meshy/slots` | Tile_*/Board/PlayerStand slots + gate labels + brief defaults. |
| `POST /api/meshy/jobs` | Create image→3D (preferred) or text→3D from locked brief; refuses incomplete gates. |
| `GET /api/meshy/jobs/:id` | Poll Meshy task status. |
| `GET /api/meshy/jobs/:id/download` | GLB signed URL + metadata when SUCCEEDED. |
| `GET /api/meshy/log` | In-process credit call log. |

## Secrets

- Server-only: `process.env.GEMINI_API_KEY`, `process.env.MESHY_API_KEY`
- Never `NEXT_PUBLIC_` / `VITE_`
- Bind as personal app secrets before publish

## Smoke

```bash
curl -s http://127.0.0.1:4317/api/smoke | jq .
curl -s http://127.0.0.1:4317/api/meshy/smoke | jq .
```

## Unity

Do not rename Resources keys. Product SoT stays under `Assets/PaiSho/`. Meshy drafts are for Blender cleanup — not Unity-wired by this app.
