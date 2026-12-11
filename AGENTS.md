# Pai Sho — Agent Guide

Unity 6 (URP) local Pai Sho product. Goal: clean vertical slice first, then full-stack matches.

## Layout

| Path | Role |
|---|---|
| `Assets/PaiSho/Runtime/Domain/` | Pure C# rules (no `UnityEngine`). Prefer edits here for board/moves/placement/harmony/victory/capture/seasons/scoring. |
| `Assets/PaiSho/Runtime/Board/` | Unity board adapters (`BoardManager`, layout, lifecycle). |
| `Assets/PaiSho/Runtime/Game/` | Turn flow, AI, trays/pots, input, managers. |
| `Assets/PaiSho/Runtime/Pieces/` | Piece MonoBehaviour + `PieceType` enum. |
| `Assets/PaiSho/Runtime/Presentation/` | Themes, visuals, loaders. |
| `Assets/Scenes/GamePlay.unity` | Only playable scene. |
| `docs/` | RULES / SHIP / STRUCTURE + API sketches. |
| `tests/PaiSho.Rules.Tests/` | `dotnet test` coverage for Domain. |

## Hard rules

1. Keep gameplay rules deterministic and testable. New movement/placement/win logic belongs in `Domain/` with tests.
2. Minimize Unity YAML churn: avoid casual edits to `.meta`, `.unity`, `.prefab`, `.asset` unless the task requires it.
3. `Host` / `Opponent` are local roles until networking lands — do not invent Netcode without an agreed match contract (`docs/match-lifecycle-api.md`).
4. Board encoding uses stride **20** (`BoardCoords.CoordStride`), not 19. Do not “fix” that without updating all callers + tests.
5. After Domain changes: run `dotnet test tests/PaiSho.Rules.Tests`.
6. Product SoT is `Assets/PaiSho/`. Do not reintroduce `Assets/Scripts/` as the game client.
7. Ship gate: `docs/SHIP.md` vertical slice must still complete after gameplay PRs.

## Verification

CI (`.github/workflows/rules-tests.yml`) runs Domain-only:

```bash
dotnet test tests/PaiSho.Rules.Tests
```

That green check is **not** live-match proof for Harmonic Journey. Domain predicates still diverge from the managers that drive `GamePlay.unity` — see Trade-offs in `docs/DESIGN.md`, and the live↔domain stride bridge on `BoardCoords` (`DomainToLiveIndex` / `LiveIndexToDomain`, PR #60). Passing CI means the headless library and its tests passed; it does not mean the scene, trays, AI, or visuals match `docs/RULES.md`.

For gameplay or visual PRs, Editor smoke remains mandatory on a desktop Unity machine (no cloud Unity CI yet). Run **both** Hotseat and vs Computer through the live-match gate in `docs/SHIP.md` → **Editor smoke**:

title → deal/spring → place → move → capture → Pass → harmony → ring/forfeit → Play again.

`Assets/PaiSho/Tests/EditMode` is still asmdef + `.gitkeep` (no fixtures). Do not claim playmode verification unless an editor run was performed. Ship gate: `docs/SHIP.md`.

## Current maturity

Playable title → spring opening → play → AI/hotseat → ring/forfeit loop. Portfolio default parks seasons/momentum/wilt/echo behind `MatchRules.HouseExtrasEnabled`. Domain grafted for headless rules tests; several Unity managers still own match mutation.
