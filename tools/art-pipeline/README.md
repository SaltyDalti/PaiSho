# Harmonic Journey · Art Pipeline

Private Cursor-publishable web app for Gemini-assisted set design against the real Unity asset surface.

## Run locally

```bash
cd tools/art-pipeline
npm install
npm run dev
```

Open `http://127.0.0.1:4317`.

Without `GEMINI_API_KEY`, smoke/briefs/images use mock/sample fallbacks (this VM has no secret value).

## API

| Route | Purpose |
|---|---|
| `GET /api/smoke` | Calls Google Generative Language API (or mock). Never returns the key. |
| `GET /api/slots` | Unity slot inventory (GLB/PNG/JPG/sprite targets). |
| `POST /api/brief` | Art brief for a slot (+ optional reference image). |
| `POST /api/generate` | Image gen/edit when key present; sample SVG otherwise. |

## Secrets

- Server-only: `process.env.GEMINI_API_KEY`
- Never `NEXT_PUBLIC_` / `VITE_`
- Bind as personal app secret before publish

## Unity

Do not rename Resources keys. Product SoT stays under `Assets/PaiSho/`.
