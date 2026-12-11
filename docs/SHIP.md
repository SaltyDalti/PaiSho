# Pai Sho — Light ship notes

Working root: this Unity project repo. Docs live in `docs/`.

This is a **plan and checklist**, not a migration in progress. Do not rip `Resources` until Waves 1–4 feel solid in playtests.

---

## Boot / title → match flow (current)

There is **no separate Boot scene**. Build Settings currently use a single scene:

- `Assets/Scenes/GamePlay.unity`

Runtime chain:

1. Scene loads → `GameBootstrap` auto-creates (`[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]`).
2. `Awake` ensures all managers, including `TitleMenu` and `GameUI`.
3. `Start` coroutine: board setup → `TitleMenu.WaitUntilMatchRequested()` → apply `GameSession.AiEnabled` → spring opening prep → first AI turn if needed.
   - **Portfolio default:** `MatchRules.HouseExtrasEnabled` is false (core place/move/harmony/capture/ring/forfeit). Seasons calendar, momentum, wilt, and echo stay in code but are parked. **Player builds** call `MatchRules.LockPlayerPortfolioCore()` so enables are no-ops and Settings has no toggle. Editor/dev may still call `MatchRules.EnableHouseExtras()` or set `GameSession.HouseExtrasEnabled = true` for experiments.
4. Title is a **HUD overlay** on GamePlay (`TitleMenu`), not a scene load.
5. New Game / AI / hotseat dismisses the overlay via `GameSession.MarkMatchStarted()`.
6. Headless / self-play skips the title block when `HeadlessActionExecutor.IsActive`.

Key scripts:

| Script | Role |
|--------|------|
| `Runtime/Game/GameBootstrap.cs` | Scene entry, manager wire-up |
| `Runtime/Game/TitleMenu.cs` | Title overlay UI |
| `Runtime/Game/GameSession.cs` | AI flag, match-started, audio prefs |

### Optional later (not this phase)

- Dedicated `Boot.unity` that only shows branding then loads GamePlay async.
- Keep title overlay if Boot is unnecessary for mobile.

---

## Addressables migration plan (do not execute yet)

Today loaders use **`Resources`** with stable keys under:

- `Resources/Board/`
- `Resources/PieceVisuals/`
- `Resources/Scene/`
- `Resources/Game/` (if present)

**Rules until migration:**

1. Do not rename `Resources` keys without updating every loader.
2. Prefer GUID-safe asset moves (keep `.meta`).
3. Ship Addressables as a **parallel** load path first; cut over when both work.

### Suggested phases

| Phase | Work |
|-------|------|
| A | Add `com.unity.addressables`; create groups for pieces, board, scene props, UI fonts |
| B | Wrap `PieceVisualLoader` / board prefab loads behind an interface: `Resources` impl + Addressables impl |
| C | Label remote vs local groups (tiles local; optional DLC remote) |
| D | Remove `Resources` copies once Addressables path is proven on device |
| E | CI: Addressables build step before player builds |

### Why wait

Addressables changes bake pipelines, first-load latency, and editor workflows. Gameplay polish (integrity, AI tempo, Momentum/Echo, accent AI) should stay unblocked.

---

## Pre-ship checklist (light)

- [ ] Play Title → New Game (AI) → spring opening → Play → ring or forfeit → Play Again (core rules; no seasons/momentum HUD)
- [ ] Same path Hotseat (mandatory Editor smoke for gameplay/visual PRs; see CI honesty below)
- [ ] Confirm self-play digests show Host/Opponent winners (not Incomplete) after rings
- [ ] Audio mute / volume from title Settings
- [ ] Mobile touch: drag place, drag move, End Turn (Echo chooser only when house extras on)
- [ ] Build Readiness validator (`Pai Sho → Build Readiness` if present)
- [ ] `.gitignore` excludes `Logs/`, Library, local digests
- [ ] Optional: sync Desktop working tree → T5 backup when structure is stable

---

## Mobile packaging (Phase C prep)

Portrait lock + Android/iOS IL2CPP are set; Android safe-area respectful (`androidRenderOutsideSafeArea: 0`) and non-resizable activity (`androidResizeableActivity: 0`) for phone-first framing.

**Store identity (Apple Individual):** `companyName` **Dalton Stout**; `productName` **Harmonic Journey**; iOS/Android/Standalone `applicationIdentifier` `com.daltonstout.HarmonicJourney`; `appleDeveloperTeamID` `8G35D8Z9KP` (Individual — no LLC). Confirmed from Sarasol Xcode (HJ-120).

**iOS Privacy Manifest (scaffolding):** `Assets/Plugins/iOS/PrivacyInfo.xcprivacy` is the app-owned Apple privacy manifest (iOS plugin only). It declares **no tracking**, empty collected-data types, and only Required Reason APIs used by player-build game code:

| Category | Reason | Game usage |
|---|---|---|
| UserDefaults | `CA92.1` | `PlayerPrefs` in `GameSession`, `GameCoach`, `MatchSaveService` (settings / tips / save flag) |
| File timestamp | `C617.1` | `File.GetLastWriteTimeUtc` in `AiStudyLibrary` sorting match logs inside the app container |

Unity Engine 6 ships its own engine privacy reasons separately. Camera / mic / location usage strings stay empty until a feature needs them. Re-audit this file when adding analytics, IDFA, or new file-timestamp / disk-space / boot-time calls.

**App icons (placeholders):** `Assets/PaiSho/Art/Icons/` — cream/coral ceramic 1024 master + Android adaptive BG/FG, wired into iOS/Android `PlayerSettings` (and default icon). See that folder’s `README.md` for Dalton’s one-time Editor confirm after import. tvOS slots left empty on purpose.

**Store version triad (first candidate):** `bundleVersion` **0.1.34** is shared with the live WebGL portfolio marketing line — do not bump it casually for store-only churn. Store upload integers: Android `versionCode` (`AndroidBundleVersionCode`) **1**; iOS `CFBundleVersion` (`buildNumber.iPhone`) **1**. Increment those integers on each store binary; keep the marketing string aligned with WebGL until a deliberate store-vs-portfolio split is needed.

**Still waits (do not invent):** Play keystore.

---

## CI honesty (Domain ≠ live match)

`.github/workflows/rules-tests.yml` only runs `dotnet test tests/PaiSho.Rules.Tests`. That is Domain coverage, not a live Harmonic Journey match. Domain and play still disagree on several predicates (Trade-offs in `docs/DESIGN.md`); the live↔domain integer bridge is `BoardCoords.DomainToLiveIndex` / `LiveIndexToDomain` (PR #60). Green CI does not replace Editor Hotseat + vs-Computer smoke for gameplay or visual PRs. Do not invent cloud Unity CI overnight — see `AGENTS.md` Verification.

---

## Source of truth

- **Active work tree:** Desktop `PaiSho` (or your clone).
- **Rules:** `Docs/RULES.md`
- **Layout:** `Docs/STRUCTURE.md`
- T5 copies are backups unless you deliberately switch roots.
