# App icons (Harmonic Journey)

Placeholder store icons — warm cream + coral ceramic language from `HudDesignSystem` / `JapaneseTheme` / `WoodTheme.HostCeramic`. Not purple AI defaults. No Meshy.

## Source files

| File | Role |
|---|---|
| `AppIcon_1024.png` | Opaque 1024 master (iOS App Store + legacy/round/default) |
| `AppIcon_Adaptive_Background.png` | Android adaptive background (shoji cream) |
| `AppIcon_Adaptive_Foreground.png` | Android adaptive foreground (transparent margins) |

`ProjectSettings/ProjectSettings.asset` wires these GUIDs into iPhone + Android `m_BuildTargetPlatformIcons` and the default `m_BuildTargetIcons` slot. Unity rescales the 1024 master into smaller slots.

## Dalton — Editor confirm (one click)

After pull, open Unity once so the textures import, then:

1. **Player Settings → iOS → Icon** — confirm App Store 1024 shows the cream/coral tile (slots should already reference these assets).
2. **Player Settings → Android → Icon** — Adaptive should show Background + Foreground; Round/Legacy use the master.
3. If any slot shows Missing: drag `AppIcon_1024.png` (or adaptive pair) into the empty slot and Apply.

Do not change `appleDeveloperTeamID` / bundle IDs here — those landed in #78.

## Guids (stable)

- Master `c4a91f2e8b7d4c6a9e3f5d1a7b8c9021`
- Adaptive BG `b3a80e1d7a6c4b5f8d2e4c0a6b7d8012`
- Adaptive FG `a29f7d0c6a5b4a4e7c1d3b9f5a6c7013`
