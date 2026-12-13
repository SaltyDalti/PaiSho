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

- [ ] Editor smoke below for **Hotseat** and **vs Computer** (mandatory for gameplay/visual PRs)
- [ ] Confirm self-play digests show Host/Opponent winners (not Incomplete) after rings
- [ ] Audio mute / Sound slider from title Settings (SFX via AudioListener; no music bed yet)
- [ ] Mobile touch: drag place, drag move, End Turn (Echo chooser only when house extras on). Off-center drag gently pans the camera (edge inset + lerp) so the far board stays reachable in one drag; intentional orbit/pan/zoom still wins.
- [ ] Build Readiness validator (`Pai Sho → Build Readiness` if present)
- [ ] `.gitignore` excludes `Logs/`, Library, local digests
- [ ] Optional: sync Desktop working tree → T5 backup when structure is stable

---

## Editor smoke (mandatory live-match gate)

Desktop Unity only — Play Mode on `Assets/Scenes/GamePlay.unity`. Portfolio core (house extras off). Green Domain CI is **not** this checklist; see [CI honesty](#ci-honesty-domain--live-match).

Run **both** modes. Same loop each time:

| Step | Expect |
|------|--------|
| Title | Harmonic Journey overlay; **New Game Hotseat** or **New Game vs Computer** starts a match |
| Deal / spring | Opening deal seats tiles; spring opening completes into Play. Both seats share an identical full reserve (6 of each basic flower; 3 of each accent/special). Host discs white ceramic; Opponent terracotta (seat jersey — not flower family) |
| Place | Drag from tray → legal board point; illegal place rejected with feedback |
| Move | Select / drag a tile to a legal empty slide; illegal move rejected |
| Capture | Landing clash removes the captured tile to pot when rules allow |
| Pass | Hotseat: soft curtain (“{seat}'s turn”) — tap/click anywhere dismisses and advances seat. vs Computer: Host ends turn → AI replies |
| Harmony | Harmonies form / clear as tiles settle (wheel / LOS as live play does) |
| Ring or forfeit | Close via harmony ring **or** Menu → Forfeit (double-tap) → results (Host/Opponent, not Incomplete) |
| Play again | Results → Play again (or Title) returns to a clean next match |

Do not claim playmode verification unless this Editor run was performed. No cloud Unity CI yet.

---

## Mobile packaging (Phase C prep)

Portrait lock + Android/iOS IL2CPP are set; Android safe-area respectful (`androidRenderOutsideSafeArea: 0`) and non-resizable activity (`androidResizeableActivity: 0`) for phone-first framing.

**Store identity (Apple Individual):** `companyName` **Dalton Stout**; `productName` **Harmonic Journey**; iOS/Android/Standalone `applicationIdentifier` `com.daltonstout.HarmonicJourney`; `appleDeveloperTeamID` `8G35D8Z9KP` (Individual — no LLC). Confirmed from Sarasol Xcode (HJ-120).

**Export compliance (App Store Connect):** Unity 6 has **no** `ITSAppUsesNonExemptEncryption` (or equivalent) key in `ProjectSettings/ProjectSettings.asset`. Harmonic Journey uses only standard HTTPS / OS crypto (`UnityWebRequest` / NSURLSession — exempt); Runtime grep found no custom crypto libraries. `Assets/PaiSho/Editor/IosExportComplianceBuildStep.cs` writes `ITSAppUsesNonExemptEncryption` = **false** into the generated iOS `Info.plist` after each iOS player build so TestFlight uploads are not blocked by the compliance prompt every binary. **Revisit and flip/remove that pin if custom encryption is added.**

**iOS Privacy Manifest (scaffolding):** `Assets/Plugins/iOS/PrivacyInfo.xcprivacy` is the app-owned Apple privacy manifest (iOS plugin only). It declares **no tracking**, empty collected-data types, and only Required Reason APIs used by player-build game code:

| Category | Reason | Game usage |
|---|---|---|
| UserDefaults | `CA92.1` | `PlayerPrefs` in `GameSession`, `GameCoach`, `MatchSaveService` (settings / tips / save flag) |
| File timestamp | `C617.1` | `File.GetLastWriteTimeUtc` in `AiStudyLibrary` sorting match logs inside the app container |

Unity Engine 6 ships its own engine privacy reasons separately. Camera / mic / location usage strings stay empty until a feature needs them. Re-audit this file when adding analytics, IDFA, or new file-timestamp / disk-space / boot-time calls.

**App icons (placeholders):** `Assets/PaiSho/Art/Icons/` — cream/coral ceramic 1024 master + Android adaptive BG/FG, wired into iOS/Android `PlayerSettings` (and default icon). See that folder’s `README.md` for Dalton’s one-time Editor confirm after import. tvOS slots left empty on purpose.

**Store version triad (first candidate):** `bundleVersion` **0.1.34** is shared with the live WebGL portfolio marketing line — do not bump it casually for store-only churn. Store upload integers: Android `versionCode` (`AndroidBundleVersionCode`) **1**; iOS `CFBundleVersion` (`buildNumber.iPhone`) **1**. Increment those integers on each store binary; keep the marketing string aligned with WebGL until a deliberate store-vs-portfolio split is needed.

**Android Target SDK:** `AndroidTargetSdkVersion` is pinned to **35** (Android 15) so Play Console AAB uploads meet the current target-API requirement. Min SDK stays **23** (`AndroidMinSdkVersion`) — do not raise it casually. `0` was the Editor “automatic” default and is not a Play plan.

### Play App Signing / upload keystore (Dalton checklist)

Google Play App Signing holds the **app signing key**; you keep a local **upload keystore** and sign AABs with that. Do this once on your machine — agents must **not** invent or commit a keystore, alias password, or keystore password into the repo.

1. **Create the upload keystore** (outside the repo, e.g. `~/Keys/` or a password manager vault folder):

   ```bash
   keytool -genkeypair -v \
     -keystore HarmonicJourney-upload.keystore \
     -alias harmonicjourney \
     -keyalg RSA -keysize 2048 -validity 10000 \
     -dname "CN=Dalton Stout, O=Dalton Stout, C=US"
   ```

   Pick strong keystore + key passwords when prompted. Store both passwords in your password manager (not in git, chat, or Project Settings YAML).

2. **Back up** the `.keystore` file + both passwords offline (encrypted drive / password manager attachment). Losing the upload key blocks Play updates until you complete Google’s upload-key reset process.

3. **Wire Unity Player Settings** (Edit → Project Settings → Player → Android tab → **Publishing Settings**):
   - Enable **Custom Keystore** → sets `androidUseCustomKeystore: 1` in `ProjectSettings/ProjectSettings.asset`.
   - **Keystore** path → absolute path to your local file (maps to `AndroidKeystoreName`). Prefer a path **outside** the clone.
   - **Key** alias → e.g. `harmonicjourney` (maps to `AndroidKeyaliasName`).
   - Enter keystore + key passwords in the Editor fields only. Unity keeps them in local `UserSettings/` (already gitignored) — never paste them into committed files.

4. **Play Console:** create the app for package `com.daltonstout.HarmonicJourney` if needed, enroll **Play App Signing**, then upload an AAB signed with this upload key.

5. **Secrets stay out of git:**
   - Repo `.gitignore` excludes `*.keystore` and `*.jks`.
   - Do **not** commit the keystore, passwords, fake placeholders, or CI secret stubs.
   - After local wiring, review `git status` / `git diff` before any commit — path strings in `ProjectSettings.asset` are OK if they point at a machine-local file; binary keystores and password values are not.

**Still waits on Dalton (local only):** create + back up the upload keystore, then flip Custom Keystore in the Editor. No agent should manufacture secrets for this step.

### Store listing placeholders (draft only)

Foundation-pass-3 P1 draft for Connect / Play fields. **Not** a live submission. Publisher remains **Dalton Stout** (Apple Individual / Personal Team — no LLC invented). Tone: tea-house garden strategy; calm; ceremonial capture only (never gambling language around pots); no Avatar / Nickelodeon / Paramount IP claims — “Pai Sho” appears only as a careful mechanic line for a garden board game.

| Field | Draft | Limit note |
|---|---|---|
| **App name** | Harmonic Journey | Matches `productName` / title brand |
| **Subtitle** (optional) | A Pai Sho garden strategy | ≤30 chars (25 used) — App Store subtitle style |
| **Play short description** | Calm garden strategy. Place tiles, seek harmony, close the ring. | ≤80 chars (64 used) |
| **App Store promotional text** | Sit at a quiet tea-house garden. Place tiles with care, form harmonies, and close the ring — a thoughtful two-player strategy on one device. | ≤170 chars (140 used); editable without a new binary |
| **Keywords seed** (App Store) | `strategy,board,garden,tiles,harmony,tea-house,calm,puzzle,hotseat,pai sho` | ≤100 chars total (73 used); comma-separated; refine at first Connect draft |

**Full description seed (one paragraph):**

> Harmonic Journey is a calm tea-house garden strategy for one device. Place flower tiles, seek harmony across the board, and close the ring — or forfeit with grace. Play hotseat with a friend or against the computer. Capture is ceremonial, not a wager. This is an original garden board experience; it does not claim affiliation with any television or film property.

**Explicit non-goals (still out of ship-critical path):**

- No screenshot / preview marketing blitz for this draft
- No inventing an LLC or publisher entity beyond **Dalton Stout** (Individual)
- LAN host and public WebGL portfolio are **not** the App Store / Play binary — store listing copy targets the native Unity player only
- Full marketing rewrite stays deferred until Phase C packaging actually opens Connect / Play internal tracks

---

## CI honesty (Domain ≠ live match)

`.github/workflows/rules-tests.yml` only runs `dotnet test tests/PaiSho.Rules.Tests`. That is Domain coverage, not a live Harmonic Journey match. Domain and play still disagree on several predicates (Trade-offs in `docs/DESIGN.md`); the live↔domain integer bridge is `BoardCoords.DomainToLiveIndex` / `LiveIndexToDomain` (PR #60). **Green Domain tests ≠ the Editor smoke checklist above.** Gameplay/visual PRs still need Hotseat + vs-Computer on a desktop Unity machine. Do not invent cloud Unity CI overnight — see `AGENTS.md` Verification.

---

## Source of truth

- **Active work tree:** Desktop `PaiSho` (or your clone).
- **Rules:** `Docs/RULES.md`
- **Layout:** `Docs/STRUCTURE.md`
- T5 copies are backups unless you deliberately switch roots.
