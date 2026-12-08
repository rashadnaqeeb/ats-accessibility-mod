# Rewrite: orchestration plan

For the orchestrator thread. The target is `rewrite-end-state.md`. Started 2026-12-07.

## Facts

- Orchestrator thread id: 8021474c-a583-421b-b1b7-4d5cdf13b531. It lives in a scratch folder, not in the repo.
- Environment: Claude only (Codex and others unavailable). Workers run with full access, high effort.
- Models, the owner's rule since 2026-12-07 evening: everything on Opus 5.5 (`claude-opus-5-5`), to save Fable usage. Pin it with `modelSelection` at launch (instanceId `claudeAgent`), for wave 5 and 6 threads too. Subagents as well. The Fable notes further down are history.
- Beluga project "ATS Accessibility", id `mcp:872a4d89-785b-4c38-9db3-e877539e60bf`, workspaceRoot `/Users/rashadnaqeeb/Documents/access-mods/ats-accessibility-mod`.
- The orchestrator's worktree for `rewrite`: `/Users/rashadnaqeeb/Documents/access-mods/ats-rewrite`.
- Workers are top-level threads from `t3_thread_launch` (the owner asked for threads), with `projectId`, and `workspaceStrategy` type `worktree`, `baseRef: rewrite`, `startFromOrigin: false`, `branch: rewrite-<id>`. Not `delegate_task`: its worktree starts from the parent's commit, and this thread has no repo.
- Wake-up: every brief ends with "send your report to the orchestrator thread with `t3_thread_send`, mode auto". The orchestrator ends its turn and is woken by that message. No polling. Test this with the first worker. Fallback: `t3_thread_wait`.
- Follow-ups to the same worker, with its context: `t3_thread_send`.
- Settle threads, always (the owner's rule): as soon as a thread's work is merged and it has no open task, settle it. The watchdog also settles any finished thread it finds. A settled thread can still be sent a message if its area needs a fix later.
- Worktrees do not contain ignored or uncommitted files. Briefs give absolute paths for:
  - decompiled game: `/Users/rashadnaqeeb/Documents/access-mods/ats-accessibility-mod/game-source`
  - old mod, as the feature reference: the main checkout, which stays on master, untouched
  - WOTR: `/Users/rashadnaqeeb/Documents/access-mods/wotr-access`
  - lessons from sibling mods: `/Users/rashadnaqeeb/Documents/access-mods/endless-space-2-access/docs/generic`
- The game is at `~/Library/Application Support/Steam/steamapps/common/Against the Storm` (6.5 GB), its Wine prefix at `steamapps/compatdata/1336490/pfx` (492 MB), and the saves inside the prefix under `drive_c/users/steamuser/AppData/LocalLow/Eremite Games/Against the Storm`. Steam Cloud syncs those saves.
- Unity 2021.3.45, BepInEx 5.4.23, net472. `dotnet` 10 on the Mac.

## Watchdog

A worker that crashes, hits a usage limit or stops on a question never reports, and the orchestrator would wait forever. At begin, create a `schedule_task` bound to this thread, interval 30 minutes: list the rewrite threads, check for failed, interrupted or long-idle ones and for pending questions, and act. Delete it when the rewrite ends or the owner pauses.

## Builds never deploy

WOTR's build copies into the game folder by default. Here `dotnet build` only compiles, in every configuration. Deploying is a separate script that takes the rig path and refuses any path under Steam's folder. Only F1 and T1 run it. References compile against the rig's Managed folder once the rig exists, so a Steam update cannot change the build under us.

## Mac, not the VM

Decided: development and testing stay on the Mac in CrossOver. It is where the owner plays, everything is local (build, deploy, dev server), and with Steam isolation dropped nothing about it is awkward. The VM gets one pass in wave 5: real Windows with NVDA is what most players run. Move T1 to the VM only if game windows appearing on the owner's desktop become a nuisance; ask first.

## Git

- Integration branch `rewrite`, local, from master, in its own worktree that only the orchestrator uses. Workers branch from it; the orchestrator merges back.
- Commits on these branches are part of the job. No push, no merge to master, no release without the owner.

## Game testing: one tester thread

The owner's decision: only the tester thread T1 touches a running game. The one exception is F1, which has to build and prove the rig before T1 exists; it then hands over and stops using it.

The rig:

- The rig is an APFS clone (`cp -c`) of the game folder and the prefix in `~/ats-rig`, launched outside Steam, with the dev server.
- It keeps snapshots of useful saves (fresh settlement, mid-game, storm, world map, cycle end) to restore in seconds. Missing game states are forced through eval.
- Steam: the game's PlatformService waits for Steam to initialise, so the rig runs with Steam attached. The owner does not care about achievements, stats or saves, so no isolation work. If the clone gives any trouble, use the real install directly.
- Before the first test, copy the owner's save folder once to `~/ats-rig/owner-saves-backup` and never write to that copy.
- Everything unlocked: T1 makes a separate save profile (the game has profiles; `IProfilesService.CreateNewProfile`) with all meta progress unlocked, next to a copy of the owner's real progress. Screens gated behind unlocks are tested there.
- The game ships its developers' debug commands as public static methods in `Eremite.Tools.Runtime` (about 30 files: meta, goals, trader, newcomers, orders, relics, reputation, time, world map, blight, hostility, effects, altar, ironman, and `DebugModes` switches such as free instant construction). Call them from eval to unlock things and to force game states. T1 lists the useful ones in its notes.
- F1 re-decompiles the rig's Assembly-CSharp.dll (ilspycmd is installed) to `~/ats-rig/game-source`: the existing decompile is from Nov 14, the installed game from Nov 30. Briefs point to the new one.
- Speech and game sound are always muted. Launching must not take keyboard focus from the owner if that can be avoided.

T1:

- Started once F1 is merged. It writes no mod code. It tests what it is asked, when asked.
- Workers and the orchestrator send requests straight to it with `t3_thread_send`, mode `queue`, so requests run one at a time, each in its own turn, and never interrupt a test. It answers the sender the same way.
- A request gives: worktree path and commit, the game state needed, the steps, what should be heard. Batch them: several screens per request.
- Two kinds: a test, or a probe (a question about the live game a worker cannot answer from the source, such as which panel is active or what a slot holds).
- It builds that worktree's module, reloads it, runs the steps through the dev server's input route, and replies with the exact lines spoken, pass or fail, the screen dump from the gui route on any failure, and any log errors. It also reports anything odd it notices. It reports failures and does not fix them.
- It keeps `~/ats-rig/NOTES.md`: how to launch, reach states and recover. That lets it restart with `freshContext` when its context fills, or be replaced.

## Avoiding merge conflicts

F1 sets these up:

- One folder per area under `src/Screens`, each with its own registration file, created empty in advance.
- One English string table per area: `assets/locale/en/<area>.json`.
- One input registration file per area.
- Shared code (`UI`, `UI/Graph`, node factories, tooltips) changes only in its owner thread after wave 2. Others ask the orchestrator, or add a helper in their own area.
- Only the orchestrator edits `changes.md` and `CLAUDE.md`.

## Waves

No fixed cap on workers. Wave 3 opens with the two pilots; once the first couple merge cleanly, start more as long as T1's queue stays short. Watch the owner's usage limits.

Threads do their own research, so wave 3 threads may start during wave 2: they study the game's views and the old feature, and draft their screens. They write code against the shared pieces only once those are merged and the orchestrator tells them to rebase.

Wave 0, orchestrator:
- Register the project. Create `rewrite` and its worktree. Move these two documents there.
- Replace `CLAUDE.md`: the old one teaches MenuBase and reflection, and every worker loads it.
- Take the old source out of the branch.

Wave 1:
- F1 Foundation: host, module, loader, dev server, speech, input, focus mode, graph and its tests, settings, localization, screen manager, main menu, the rig and its notes. Must settle every item in the end state's "To prove" list. Nothing else that needs the module starts before this is merged.
- F2 Translation tools, alongside F1: the converter from .properties to JSON with named variables for all languages, and the validators. Files only, no game.

Wave 2, after F1:
- T1 Tester: starts here and stays until the end.
- K1 Controls: the click helper, node factories for every control type, the popup screen base, confirmation popup, options, game and world menus, text entry.
- K2 Details: text cleanup and icon names, tooltip reader, a renderer for each kind of thing.
- K3 Map core: settlement tile cursor, hex cursor, camera follow, tile readouts.

The shared interfaces are frozen after this wave, but expect the first real screens to find gaps. So wave 3 opens with two pilots, S1 and S4 (one building panel, one popup family), taken to a T1 pass before the rest write code.

Wave 3, after K1 and K2; the map threads also need K3. Started in this order as slots free up:
- S1 Building panel framework: shared sections, workers, recipes table, storage, upgrades, production buildings.
- S2 Settlement map: placement, moving, roads, tree marking, bookmarks, range guide, quick readouts, worker keys.
- S3 Settlement HUD: the six stops, including the build menu, which hands over to S2's placement through an interface K3 defines.
- S4 Choices: blueprints, cornerstones and limit, newcomers, orders and order pick, wildcard, reward packs, game result.
- S5 Economy: trader and assault, trade routes, recipes, consumption, payments, trends, resolve, black market, altar, cornerstone forge.
- W1 World map: HUD, field panel, embark, modifier pick, world events, cycle end, resupply.
- W2 Capital and meta: capital, upgrades, deeds, history, profiles, daily, training expeditions and their sub-popups, ironman, level up and meta rewards.
- E1 Events: dispatcher, every announcement with its setting, history buffer with locations.
- E2 Guidance: encyclopedia, dialogue, tutorial tooltips on both maps.

Wave 4, after S1:
- S6 Special buildings one: hearth, glade events, port, seal.
- S7 Special buildings two: storage, shrine, institution, house, poro, fishing hut, water, hydrant, farm field, automatons.
- M1 Mod menu, settings screens, key rebinding, F12 help, update check.

Wave 5, fresh threads that did not write the code:
- R1 Parity: every feature in the old README and every old class, checked in the code, with T1 confirming anything doubtful.
- R2 Rules: reflection, recreated button logic, hardcoded English, per-frame cost, reload leaks.
- R3 Play, done by T1 with fresh context: the tutorial, then a full settlement and the world map around it, by keyboard actions and speech only.
- Fix threads for what they find. Repeat until clean.

Wave 6, after strings stop changing:
- L1 Translations: convert the kept strings, translate the new ones, validate, all 10 languages.
- D1 Docs and packaging: README, tutorial, contributor docs, build and release scripts, Loadstone manifest, release skill, Prism files and licences.
- Then the owner plays it. Release only on the owner's word.

## Every brief contains

- Goal, the end-state sections to read, files owned, files not to touch.
- Absolute paths to references, and the old classes that hold the feature list.
- Read the game's own view class first. Press its controls. Read live.
- Done means: builds, unit tests pass, each screen passed by T1 with the spoken lines as evidence, strings in the area table, committed on its branch.
- Report back in under 300 words: what works, what was not tested and why, shared-code requests, open questions. No diffs.
- The thread owns its area from research to tested code. The brief gives the goal and boundaries, not a recipe.
- It may spawn its own subagents (research, separate screens, a fresh review before reporting). Say so explicitly in the brief, since workers otherwise assume they may not. Subagents share its worktree, so it coordinates them and answers for the result.
- Never launch, drive or deploy to the game. Ask T1.
- No new top-level threads. No pushing.

## Merging

For each report: read it, check the diff stays within the owned files, merge, build, run tests, have T1 smoke test the merged build when shared code changed, settle the thread, update Status below, start the next thread. Small fixes are made here; larger ones go back to the same worker.

## When to involve the owner

The owner's rules, 2026-12-07: write in this thread only for a question or something broken ("questions only"); no summaries of reports or merges unless asked. Every open question goes through the question tool (AskUserQuestion, no previews), batched, never buried in a message. The watchdog runs hourly and answers "OK" when all is well. The real copy is refreshed at milestones (after wave 2, after wave 3, then as agreed), not after every merge.

- Right after F1: a five-minute check by the owner with real keys and the real screen reader. T1 injects input and reads a speech tap, so nothing an agent does proves the physical keyboard path (including Ctrl+arrows through Karabiner) or audible speech through Sommelier. Ask the owner whether to install that build into the real copy or have them launch the rig.
- After wave 2, and again after wave 3: say it can be tried, and how. Keep working meanwhile.
- Design questions with no answer in the end state, and anything touching the VM, pushes or releases. The real install and saves need no permission, but say so when they are used.

## Status

- Wave 0 done: project registered, `rewrite` branch and worktree, old source removed, new CLAUDE.md. Old strings kept in `legacy/Strings`, old string checks in `legacy/Tools`.
- Watchdog: scheduled task `scheduled-task:bb7e2c3c-c034-410d-a8ad-b28bec49ce62`, every 30 minutes.
- Wave 1 running since 2026-12-07:
  - F1 Foundation, Fable, branch `rewrite-f1`, thread `mcp:launch:84363f2f998011baf671b32a5d8b348506335660a0d829a8a041280d709a467d`.
  - F2 Translation tools: merged. `python3 tools/strings/loc.py check` is run at every merge. Was Opus, branch `rewrite-f2`, thread `mcp:launch:597ec8d4275589977980826a2b2859daf40f672fe323bcdfc854f2bc24aee913`. Owns `tools/strings/` and `docs/strings.md`.
- Area folders F1 was told to create under `src/Screens`: Common, Settlement, Buildings, BuildingsCivic, BuildingsService, Choices, Economy, WorldMap, Meta, Guidance, Mod. Also `src/Map`, `src/Events`, `src/UI/Tooltips`.
- Strings: keys are unique across tables and start with the area name; `Loc.T(key)` searches all tables. Told to F1.
- Wake-up by `t3_thread_send` from a worker works.
- F1 merged 2026-12-07. All six proofs settled: private access works (needs `AllowUnsafeBlocks`), synthetic clicks work on all three button kinds, `UnityEngine.Input` throws so keys come from the new Input System, Loadstar speaks through Sommelier, dev server on 127.0.0.1:8773, the game runs unfocused. F1's thread is settled; send it a message if host, input, speech, dev, localization or settings need a fix: `mcp:launch:84363f2f998011baf671b32a5d8b348506335660a0d829a8a041280d709a467d`.
- Not done by F1, moved to M1: voice picker, SAPI and clipboard as separate fallbacks.
- Wave 2 running since 2026-12-07:
  - T1 Tester, Opus, branch `rewrite-t1`: `mcp:launch:866d93fe57b2ec8461c80af4435734dff98ecd888324f2b58f00ffde5eff81b3`. Builds a requested commit in its own worktree with `git checkout --detach`.
  - K1 Controls and common screens, keeper of the UI core, writes `docs/screens.md`: `mcp:launch:ff158ea5ca73c03a35287117bb81adaa6e9fc70ffd124e7f067edc03395788d5`.
  - K2 Details and tooltips, owns `src/UI/Tooltips`, `src/TextUtil.cs`, `tooltips.json`: `mcp:launch:1b1f3a8d7a80dd11eb8b207eaf51a59d0a4d9920e64702da261acd220b15544c`.
  - K3 Map core, owns `src/Map`, the settlement and world map base screens, `map.json`, writes `docs/map.md`; also pause and speed keys: `mcp:launch:fec63695f8617ddd3cd633856c78a9049b71c1370b71e1acdcebea6a5d5df6f2`.
- Owner check with real keys and screen reader: the Release build of `rewrite` at e82f07f was installed into the owner's real Steam copy on 2026-12-07, at the owner's word. The old mod's plugin folder is backed up in `~/ats-rig/old-mod-backup/ATSAccessibility`. Result: real keys and speech work (Up, Down, Enter; lines interrupt; Options opens and returns). The owner did not press the other keys: the point was proven. Owner check done. Wart sent to K1: Quit says "disabled" as the game closes. The rig is attached to Steam as the same game, so Steam may refuse to start the real copy while the rig runs: stop the rig when the owner tests.
- Decided: type-ahead keeps WOTR's behaviour (repeats the match on every letter).
- 2026-12-07, owner: no catch-all reader, but popups need no dedicated screen each: generic handling for families as WOTR does, or screens of a few lines. K1 and K2 told. K1's report will list every popup class and its screen; hand each uncovered one to a wave 3 or 4 thread, and have R1 check the list is fully covered.
- The scripts in `tools/rig/` are not executable in git; run them with `sh`, or fix the mode at the next merge.
- T1 ready 2026-12-07: unlocked profile (level 20, all deeds, tutorials done) beside the owner's progress; snapshots for fresh settlement, mid-game with trader, picks waiting, storm, dangerous glade, orders waiting, world map, cycle end; reload in about 8 seconds. Not tried yet: losing a settlement, ironman, daily and custom games, debug modes; the resolve popup did not open on request.
- K3 merged 2026-12-07 (both maps passed by T1 twice). Its thread stays open for one task: switch the details key to K2's `Details.Open` once K2 is in `rewrite`; tell it then, settle it after.
  - Left for S2: tree marking and lake fish on Enter, highlighted relics in glade readouts. Left for W1: H, M, L, R, S, T, Ctrl+E, F1 on the world map.
  - Until S1 and W1 screens exist, map keys stay live under building panels, the embark screen and the capital.
  - Shortcuts into a named HUD stop need K1's `FocusStop` fix.
  - Not tested: ore, glade contents with glade info, physical keys.
  - For L1: plurals pick one of two strings by count, wrong for Russian and Polish. Needs plural forms in the localization layer before translating.
  - Hex handling, owner's decision 2026-12-07: bring it in from the Civ V mod (`/Users/rashadnaqeeb/Documents/access-mods/civ-v/Civ-V-Access`: `src/dlc/UI/InGame/CivVAccess_HexGeom.lua`, `CivVAccess_CursorCore.lua`, its README's cursor section). Pointy-top hexes keep its keys Q A Z E D C; if this game's hexes are flat-top, use Q W E Z X C. The game's `WorldMapUtils.AxialToWorld` reads as flat-top; the owner remembers pointy-top; T1 is probing the live screen. Then K3 does it, and W1's scanner uses the same geometry.
- Owner 2026-12-07: the Civ V mod's scanner replaces ours completely, on both maps; the world map loses arrow key movement. Scanner taken out of S2 and W1 and given to its own thread:
  - X1 Scanner, Fable, branch `rewrite-x1`, owns `src/Map/Scanner`, `scanner.json`, `docs/scanner.md`: `mcp:launch:e63e81e79cd0edc6ce851f6a267eaadd830a2240e413d1033d3b2d2d60e68153`. Will report key collisions between Civ V's scanner keys and the kept map keys; that needs the owner.
  - X1 early notes: it adds its registration calls to `src/ModuleMain.cs` (allowed); beeps are generated in code on its own AudioSource; search is a map mode. For M1: the scanner's custom categories are a settings subtree that changes while open (add, rename, keywords, toggles, delete), so the settings screen must render a dynamic subtree. Interim keys: Ctrl+Shift+arrows for direction scope, J, U, Y for custom categories.
- Hex probe 2026-12-07: flat-topped on screen, confirmed by T1 (neighbours straight up and down, four diagonals, camera tilted 35 degrees, no turn). K3 is porting the Civ V hex handling with Q, W, E, Z, X, C and writing the shared hex geometry X1 will use. K3 reports again when done.
- K2 merged 2026-12-07 (renderers, details reader, tooltip reader, text cleanup; 126 tests). Thread open for two follow-ups (one list-of-links helper instead of nine copies; icon-labelled numbers without labels), then settle. Screen threads use `Details.Of(model)`, `Details.OfControl(control)`, `Details.OfText(...)`; maps use `Details.Open(thing)`. Not tested: ore, a sealed hex, a named city, other game languages.
  - Owner: no cue on a line that links to another thing. Stays as built.
- K1 merged 2026-12-07 (controls, `PopupScreen<T>`, `ViewScreen<T>`, common screens, `docs/screens.md`; 136 tests). It changed `src/FocusMode.cs` (key block holds for the whole frame): accepted. Thread open as keeper of the UI core, with one task: the shared pointer widgets (GoodSlider, GoodsMenu, IngredientsMenu, RadialMenu, storage slot and building list tooltips).
- `docs/coverage.md` lists every game view with its owner thread and state. Keep it current at each merge.
- For the owner, at the wave 2 milestone (question tool): real typing into a text field, holding Enter on a hold button and Shift with steppers cannot be tested in the rig; type-ahead can land on Quit when a typed word is not in the current stop ("credits" matches "it" in Quit), and Enter then quits with no confirmation.
- Wave 3 pilots started 2026-12-07: S1 and S4 (ids below when launched).
  - S1 Building panels, Fable, branch `rewrite-s1`: `mcp:launch:9ab04ca691acb3689427d94b95003517fa3b6c22e0d84a16aca041164039649f`. Sends the split of panel subclasses between S1, S6, S7 and S2 early.
  - S4 Choice popups, Fable, branch `rewrite-s4`: `mcp:launch:e7ca51160d16015802e12c69a54f7a199be8ebd8e9d0f959036369229dbb72a2`.
- K3 second merge 2026-12-07: world map on Q, W, E, Z, X, C and numpad, no arrows; shared `HexGeometry` with tests; details through `Details.Open` on both maps. No key collisions (W and X were unbound; S, A, D free). Added by K3: K speaks the way to the capital as Civ's Shift+S, a "Long compass directions" setting. K3 settled; message it for map core fixes.
- T1 smoke test of merged `rewrite` requested (K1, K2, K3 together).
- Owner 2026-12-07: Plus and Minus removed; Left and Right adjust as in WOTR, Shift for the large step, Ctrl passes through for the game's step of five; recipes are an expanding list, no adjustable value in a table. K1 changes the UI core (may edit `src/Input/CoreInput.cs` for it) and tells me in one line; merge at once and tell S1. S1 told.
- T1 smoke pass on merged `rewrite` at 9ab5ee5 (K1, K2, K3 together). Wave 2 milestone install into the real copy waits for K1's adjust-key change, then the owner's batch of questions.
- K1 adjust-key change merged at 2332ed2 (also pointer widget screens, untested until T1's run; `Press.Left(control, ClickModifier.More)`; `ViewScreen.Subject`). K1 reports again after T1.
- S1's sections seam is on `rewrite-s1` at 14d3b4d, not yet tested in the game. For the S6 and S7 briefs: one `BuildingScreen` covers every `BuildingPanel` subclass; a special building registers a layout from its own Registration file with `BuildingSections.For<TPanel>((sections, panel) => ...)` (`Add`, `Replace`, `Remove`, order constants in `BuildingSections.Order`); reusable pieces in `src/Screens/Buildings/`: `RecipeSections`, `ProductionSections`, `CommonSections`, `BuildingNodes`. Start S6 and S7 when S1 has passed T1 and `docs/buildings.md` exists.
- K2 follow-ups merged at 2910c6a. Also a newcomers group renderer and order line helpers for S4 (T1 check queued). K2 stays open while the pilots send it requests; settle when S4 reports.
- Real copy refreshed 2026-12-07 with the Release build of `rewrite` at c572770 (wave 2 milestone: options, menus, both maps, details, hex keys, Left and Right adjust).
- K2 fully tested and settled 2026-12-07; message it for a missing renderer or fact.
- K1 merged again (widgets passed by T1; shared reference ids and `b.Choice` for S1). Three small checks still queued with T1. K1 stays open as keeper of the UI core while screen threads run.
- X1 scanner merged 2026-12-07 (cfd2e20; 314 tests; both maps passed by T1 twice). Owner's key decisions, sent to X1 as a follow-up: no direction limit at all; two custom categories on 0 and Minus (Shift backwards); Equals is the second key beside Home for jumping to the entry; J, U, Y, N freed. Settle X1 after that merge.
  - For S2: numbered bookmarks are slots 1 to 9 (Shift+0 belongs to the scanner); bookmarks jump through `Scanners.Settlement.JumpCursor` so Backspace returns from them; Backspace is the scanner's return, so tree marking needs another key.
  - For M1: render the two `ActionSetting`s that open the scanner's category editor, skip `Hidden` settings, and a settings reset clears custom categories.
  - For K1 (sent when it next has a task): Backspace does not repeat in the scanner's search prompt; Enter on a collapsed group does nothing in mod screens.
  - Not tested: highlighted relics, reward chases, seal candidates, the beep by ear.
- K2 small fix merged (an icon is dropped when the text beside it names it in another form).
- K1 merged again at be8ab7a: Enter expands or collapses a group; held Backspace repeats only where a node sets `SecondaryRepeats` (touched `src/Input`). T1 check queued.
- X1 follow-up merged and X1 settled 2026-12-07: no direction limit, custom categories capped at two (0 and Minus), Equals jumps to the entry. Message X1 for scanner fixes.
  - From T1: on the map the mod's Minus and Equals now hide the game's own slower and faster keys (the mod has 1 to 4 and Space). Game hotkeys on keys the mod does not bind still reach the game on the bare map.
- Wave 3 widened 2026-12-07 (pilots S1 and S4 are in testing; the shared pieces held up):
  - S3 Settlement HUD (six stops, plus the quick readouts S, V, T, O moved here from S2), branch `rewrite-s3`: `mcp:launch:00243853efa51032b273ecc34e23bd7a0ab32e997f07655b24cacafa10ee7486`.
  - S2 Settlement map tools (placement, moving, roads, tree marking, bookmarks 1 to 9, range guide, worker keys, map object panels), owns `src/Map/Tools`, `maptools.json`, branch `rewrite-s2`: `mcp:launch:c43fd30d00c6fed72e84a252e1705e203e29cb9cacd51df5e369a6b31c58186d`.
  - S5 Economy windows (twelve views), branch `rewrite-s5`: `mcp:launch:39f98aeba2eb64589c4709f48e066ffdf5496cb1efb73b87e6c34fffb061d6eb`.
  - Still to start, as T1's queue allows: W1, W2, E1, E2; then S6, S7 (after S1), M1.
- S4 merged 2026-12-07: all nine choice popups passed by T1 (40 to 70 lines each). Not tested: a lost game, the result's world-event tab, a rewards pack effect with a preview button, the Twitch poll. A small regression check is queued with T1; settle S4 after it and the double "Choose an order" fix.
  - S4's feedback on the shared pieces sent to K1: result speech after a press, a line node with an object's identity, names for close buttons, `ViewReader` knowing `GoodSlot` and `EffectSlot`, three additions to `docs/screens.md`.
  - For S5: the orders popup has the game's window buttons that open S5's popups. For S3: the orders popup's reputation bar is not read there.
- S1 merged 2026-12-07: one `BuildingScreen` for every building panel, sections seam, `docs/buildings.md`; passed by T1 on workshop, camp, farm, huts, blight post, mine, rain collector, geyser pump, greenhouse, a construction site, a decoration. Not tested: a mine with recipes, a cost with alternative goods, rainpunk with engines running, CollectorPanel. Decided here: tabs stay a stop and only the picked tab's sections show, as the game does; "Paused, on or off" stands. S1 settled.
  - For S2: Move and a farm's "Farm Field" button leave the game in MovingMode or ConstructionMode with the panel open; S2's modes must adopt the game's mode from there. The panel has no destroy button: removal is a map tool.
  - For K1, with S4's list: press-then-say-result factory (S1's `node.Saying`), a live node name, `WithModifiedClick` on Backspace speaks no state line, typing a number says it twice, two additions to `docs/screens.md`.
- S4 final commit merged and S4 settled 2026-12-07 (its last label change is queued with T1 unheard). K1's lift touches `OrdersScreen.cs`: K1 resolves when it merges `rewrite`.
- Wave 4 started 2026-12-07:
  - S6 Hearth, glade events, port, seal, Fable, branch `rewrite-s6`: `mcp:launch:c56f23c7d0cad21979bb09ef7682561597022c03a07af19874869180e4a92a7f`.
  - S7 Service buildings (seven panels through the seam), Opus, branch `rewrite-s7`: `mcp:launch:8af9f46b589cb2de057a61b4671f00823384ab7aa671f6f96492a8ac74cca5bd`.
  - M1 Mod menu, settings, key rebinding, F12 help, speech fallbacks and voice picker, update check, Opus, branch `rewrite-m1`; may change `src/Settings` and `src/Speech`; writes `docs/settings.md`: `mcp:launch:66f3124b850a21897fa3341350fecec549d0e143ab231570897d7ff7bcf232e3`.
- Running now: T1, K1 (keeper; lifting helpers from S1 and S4), S2, S3, S5, S6, S7, M1. Still to start as T1's queue allows: W1, W2, E1, E2.
- K1's lift of the pilots' helpers merged early at 73a442b (K1's game run over it pending); S2, S3, S5, S6, S7 told to adopt it. ResolvePopup is dead code in the game: no screen.
- 2026-12-07 evening: 35 views done, 56 open. T1 is the bottleneck (eight requests queued); the owner chose to keep one tester. Do not start W1, W2, E1, E2 until the queue is short.
- Rig froze once: after thousands of evals BepInEx's console writer loops on itself. T1 switched that writer off in the rig; F1's thread (unsettled again) is fixing the evaluator on `rewrite-f1` and reports in one line. T1's thread is at over 1,600 items: restart it with `freshContext` when it says its notes are complete or its answers degrade.
- Owner: when F1's evaluator fix is ready, the tester gets it at high priority, before its queue. F1 reports to me (commit and test); I merge, then send T1 the deploy and test with mode `steer` so it runs at the end of T1's current request, ahead of the queued ones.
- F1's evaluator fix merged at 5b3b4d9 (host change: evals never touch the console, compile once, abortable). Sent to T1 by steer, ahead of its queue; waiting for its pass, then settle F1.
- Evaluator fix passed in the rig (all seven steps, 6,000 evals); F1 settled. T1 restart with a fresh context is queued behind its current requests (its run 69), with the standing instructions repeated in the message.
- M1 merged 2026-12-07 (8d2de7e; 326 tests): Ctrl+M menu, settings screens for the whole tree, key rebinding, F12 help, voice picker, SAPI and clipboard fallbacks, update check; `docs/settings.md`. Changed `src/Settings` (added `VisibleWhen`, `ActionSetting.Value`, `BindingSetting.Defaults`) and `src/Speech`. The owner approved one live update request from the rig; M1 sends it to T1, then reports and is settled.
  - For the owner's next test, by ear: each voice kind speaks and rate, pitch and volume change it; after picking a voice the old one stops; F9 returns to the screen reader; the clipboard fallback; a physical keyboard in key capture.
  - For E1: additional speech configurations exist but are hidden since nothing uses them yet.
- T1 restarted with a fresh context 2026-12-07 evening; ready. Its queue stays about seven deep: that is the steady state with one tester.
- K2 and K1 merged again (renderers for forge conditions, trade towns, routes, trends, live recipe details; no repeated screen name when a popup over it closes; focus stays in its stop when a line vanishes).
- The rest of wave 3 started 2026-12-07 evening (T1 is saturated either way, so their code can be ready when it frees up):
  - W1 World map screens (HUD stops, old keys, embark, six popups), Fable, branch `rewrite-w1`: `mcp:launch:d88a63667bfcb28ffee158e759e9da37587816411af2c2810d7931ae7937b136`.
  - W2 Capital and meta (about fifteen popups by the pattern), Opus, branch `rewrite-w2`: `mcp:launch:1edf76185bdd239bac48fb6581d3cf507afe83c52e17e9c306718e1ba2035a3a`.
  - E1 Events and history, owns `src/Events`, `src/Buffers`, `events.json`, `docs/events.md`, Fable, branch `rewrite-e1`: `mcp:launch:7f79ed02af5b887a606c1b2185a44c4d18b3cabced9ba8a73ff8727aed856c0f`.
  - E2 Encyclopedia, tutorial, dialogue, intro, Fable, branch `rewrite-e2`: `mcp:launch:7347666fc362adfdd95c90b99b380b2442c5aca9eeed2e804f2101127523e796`.
- Every planned build thread is now started. Running: T1, K1 and K2 (keepers), S2, S3, S5, S6, S7, M1 (one request left), W1, W2, E1, E2. After they merge: wave 5 (R1 parity, R2 rules audit, R3 play-through, VM pass), then wave 6 (L1 translations, D1 docs and packaging).
- K1's ca4d4e4 (silenced the line focus returns to) was fixed in cb23134 and passed by T1 at b7229fa; merged with the rest at 928bd3d.
- M1 finished and settled: the live update request ran once ("Mod is up to date", latest release 1.8.0), reset line and F9 volume passed.
- S7 merged and settled 2026-12-07: all seven service building panels passed by T1 with game state confirming. Not tested: three small changes after its last run, changing a service's good (none in the game has more than one), these panels under construction, a second warehouse. Its choices kept: warehouse amounts are not spoken as they change; goods in list view say "collapsed".
- 2026-12-07: the rig unlocked 50 Steam achievements on the owner's account (the Unlocked profile sends one per completed deed on every load; all 80 are now unlocked). The owner chose, through the question tool, to leave them. No block, nothing cleared, all tests may run. T1 and W2 told. T1 is to report, read only, what Steam records about play time or in-game status while the rig runs.
- T1 on Steam: play time is counted for rig runs (5 hours 33 minutes on 2026-12-07 across 95 runs) and the last played date moves; friends most likely see "in game" during a run (not confirmed). Owner told.
- S3 merged and settled 2026-12-07: the six HUD stops and the quick readouts (S, V, T, O on the map; Alt+S, Alt+V, Alt+T, Alt+O inside a settlement), passed by T1 in three rounds. Not tested: the hand-over to S2's real placement (placeholder only), tutorial hiding, a real sealed forest and world event.
  - Small items for the fix round: Demolish and the two tree-marking buttons beside the build categories are in no stop (given to S2); Orders opened from "Orders ready to deliver" focuses the first order, not the ready one (S4's screen); the woodcutters' middle click (remove one) has no key; the "new" mark on buildings is not read; V starts again from the first species after five seconds idle.
- The owner updated NotProton through Homebrew on 2026-12-07 evening; the rig was checked right after and was running and answering.
- W1 merged 2026-12-07: world map HUD stops, kept keys (H, T, S, R, L, Ctrl+E, F1; M dropped since I on a hex gives biome and effects), a full embark, Royal Resupply, world event, modifier pick, event rewards, mysteries pick, cycle summary and end; passed by T1 on 24d434e. Its fixes in 3a38c50 are queued with T1 (request 3); settle W1 after that.
  - Not tested: tracked deeds stop, a locked difficulty, a sealed-forest field, the Twitch poll, the demo picker, the HUD under tutorial hiding, Enter on the capital starting the ironman ending.
  - Small items for the fix round: Alt+S and Alt+T are Global keys of both S3 and W1 (both fire, each checks its own map, the key list shows both); the new-cycle line should move to E1's dispatcher; re-test Enter on Smoldering City and the mysteries pick after W2 merges.
- K2 merged again (details pages for W2's meta views and E2's encyclopedia gaps; not yet run in the game, T1's request 12 covers them).
- S5 merged and settled 2026-12-07: eleven economy windows passed by T1, with a real trade through the panel's Trade button and a real route accepted. Not tested: moving a building without enough to pay, a second altar charge waiting. One place sets the pointer position before clicking the real button: the trends graph (it reads the mouse). 93 of 132 economy strings are new and untranslated.
- K2 final commits merged and K2 settled.
- E1 merged 2026-12-07: 33 game events, one setting each, all queued; history on Alt+Up and Alt+Down, review buffers on Alt+Left and Alt+Right, Alt+Home or Alt+Equals jumps to an event's place; `docs/events.md`. Three small fixes are queued with T1 unretested; settle E1 after that and the two items sent to it (the doubled autopause line; the new-cycle line shared with W1).
  - Could not be forced: order failed, a building destroyed by an effect, sacrifice stopped, hearth level, hearth corrupted, plague, locate markers.
  - Dropped from the old mod: the victory or defeat line (the result screen says it) and "Reputation lost" (the game never raises it).
  - For the owner's next batch of questions: a separate speech queue with its own voice for events, as WOTR has. Not announced: deeds completed during play (the game raises no event).
- S2 merged and settled 2026-12-07: placement from the build stop and from any game button, moving, roads and fields, tree marking, bookmarks 1 to 9, range guide, worker and priority keys, removal, map object panels; passed by T1 with real keys and game state. Not tested: ore panel, automaton panel, the highlighted relic line.
  - Keys changed from the old README (tell the owner at the milestone): tree mark toggle X (was Backspace); worker species and priority on the bracket keys, Shift adds or removes (were Plus and Minus); F mirrors (new); numbered bookmarks lose slot 0.
  - How placement works: the game's own construction and moving modes are driven by standing the cursor in for the mouse (Harmony patches on `UpdateGamePointer`, `IsWorldClicked`, `IsTriggering`).
  - Small items for the fix round: "glade-small" read raw in a readout (K3); "Map" after "Moving ..." from a panel (K3); no Automaton details renderer (K2); the game's popup still says "Hold Shift to skip".
  - Three leftover subagent worktrees under the main checkout's `.claude/worktrees` were merged and clean; removed.
- Still running: S6 (hearth, glade events, port, seal), W2 (capital and meta), E2 (encyclopedia, tutorial), E1 and W1 (one retest each), K1 (keeper), T1.
- S6 merged and settled 2026-12-07: glade events (eight read; one decided, staffed, cancelled, completed, collected), hearth, port, seal; passed by T1. Not tested: its last one-line fix, an event with a single reward set, the seal in a real sealed forest.
  - Sent to K1: `LiveWatch` takes a silent new baseline when a node keeps its id but its number of parts changes; the goods ring says "selected" for every locked good.
- The settlement side is complete. Wave 3 milestone: T1 smoke test of merged `rewrite` at priority, then refresh the owner's real copy and tell them what changed in the keys.
- K1 d0a53ca is ready (LiveWatch re-reads a node whose number of parts changed; goods ring "selected" only for the slot's own good; focus returning to a control reads that control alone). Held: merge it after the smoke test of ede41fe has passed and the owner's copy is refreshed from ede41fe.
- W1 273e56f is ready (cycle ending screen, summary levels, type-ahead off during the cycle's end; re-check passed). Held with K1 until the milestone build is out. "New cycle" is spoken by nobody until E1's `new_cycle` event merges. W1 reports once more after its request 4.
- Smoke test of ede41fe: all eight steps work; one failure. The first Tab into the settlement HUD after each load takes a 0.8 second frame, and the key repeated during it, so focus landed on the second stop. Fixed here in `src/Input/InputManager.cs` (8785db8: the repeat pause is counted in held time, at most 0.1 second per frame); T1 is retesting at priority. The freeze itself is with S3 (unsettled again for it). Small, for the fix round: after assigning a worker, "Workers, Empty" is heard before the new worker's name.
- Wave 3 milestone, 2026-12-07: T1 passed the repeat fix at 8785db8 (3 of 3 loads). The owner's real copy refreshed with the Release build of `rewrite` at d2deeac (same code as 8785db8). Then K1 (d0a53ca) and W1 (273e56f) were merged; T1 has K1's run queued.
- HUD freeze cause, from T1: `HudViews` searches the whole scene once per view class, about 20 searches of 38 ms in one frame. With S3.
- Orchestrator model switched by the owner to Opus 5.5 on 2026-12-07 evening; commits here now carry its attribution line.
- W1 c38b766 merged. Open for W1: re-check of the tracked deeds stop (T1 request 5), then settle. The ironman ending's click area is inside the city view: W2's, in the Citadel screen (W2 told).
- E1 merged at 0a8a376: one line per moment, new-cycle event, Queen's Hand trial banner. T1's retest queued; the banner is in W2's won-trial test. Settle E1 after the retest.
- K1 merged at a943f65 (two regressions from d0a53ca fixed; T1 recheck queued).
- K3 c0d3ba2 merged (an emptied HUD gives the keyboard back to the map, passed by T1) and K3 settled. "glade-small" is not a raw key: it is the old mod's own wording, kept.
- E1 013fdd5 merged; its earlier fixes and the new-cycle event passed T1. One short retest queued (368992a), then settle.
- S3's HUD freeze fix merged (first Tab from 0.78 seconds to one frame, passed by T1); S3 settled. For R2: look for other scene searches (`FindObjectOfType`) on a key press or per frame.
- W1 finished and settled: the deeds stop passed. Not tested: a locked difficulty, a sealed-forest field, the Twitch poll, the demo picker, type-ahead off during the cycle's end.
- Owner requirement, 2026-12-07: the old mod's race of popups when a settlement ends with a level up (it got stuck waiting to read the rewards, on the way to and on the world map) must be gone in the final mod. The new `LevelUpScreen` and `RewardsScreen` (W2) read live and wait for nothing. W2 must prove it in the real flow: two levels at once over the result screen, impatient keys, rewards arriving during the world map's loading with another popup due, more experience while the popup is open, and the first world tour. R3 repeats it in its play-through. Do not call the rewrite done without T1's pass on this.
- Owner's key change, 2026-12-07: the scanner loses 0, Minus and Equals. Custom categories stay, with no keys and no cap; Home alone jumps; Ctrl+J goes (the editor is in the mod menu). Settlement map priority moves to Minus and Equals: Shift for all of that kind, Ctrl straight to lowest or highest (my reading of the owner's "with shift/ctrl"). The brackets are worker keys only. Bookmark slot 0 returns. E1 drops Alt+Equals. X1, S2 and E1 are on it; S2 tests X1's and its own branch together. This replaces the earlier scanner key decisions.
- K1 ccbbb73 merged (a control the game has just hidden does not read "disabled"; T1 check queued).
- Owner, 2026-12-07: the "New good discovered" announcement goes; opening a glade announces what was revealed, modelled on Civ V's RevealAnnounce. With E1; it reports with real spoken lines for the owner to judge.
- X1's key change is committed at e00e382 on `rewrite-x1`; it comes in with S2's branch after their joint test. Then settle both.
- Owner clarified: the buggy announcement was "construction complete" for glade contents (the game reports them as finished buildings). The new mod says it only for what builders finish: kept. "New good discovered" still goes. E1 tests that a glade opening says no construction line.
- Sounds checked 2026-12-07: no screen plays a game sound; the old SoundManager (337 lines, used in 55 files) has no successor. Nine calls remain, all in `src/Map/Tools` where no game control is pressed, none doubling one the game plays. The scanner beep is the mod's own. R2: keep it so; a sound call in a screen is a fault.
- Owner: glade contents by their proper localised names, with plural rules. E1 builds a plural helper in `src/Localization`, a `plurals.json` table keyed by the game's model name (unknown names say "Name x3"), the checker support, and uses the same list in the fogged tile readout, the scanner and the details page. L1 then fills the other languages and converts the remaining count strings to the helper.
- Owner, 2026-12-07: opening and closing the mod's own windows plays the game's popup open and close sounds. With M1: menu, settings, key rebinding, help, scanner category editor; not the details reader or small choice lists. This is the one allowed sound call in screens.
- Owner: key help moves from F12 to the question mark (Shift+Slash); F12 unbound. With M1. D1: name it so in the README and tutorial.
- W2 merged 2026-12-07: all 14 popups, the city and the ironman ending, run by T1. The level-up race is proven gone in the real flow (three levels over the result screen, key mashing, rewards plus Royal Resupply on arriving at the world map, more experience while the popup is open): nothing stuck, silent or closed by itself. Case 5, the first world tour, is in E2's test.
  - Not tested: embarkation perks and hand-picked mysteries in training expeditions.
  - The game's own: leaving the result screen early skips the last level-up popup (the level counts); rewards granted while the popup fills leave a wrong level on it; under CrossOver a deleted profile stays in the list (IOException).
  - Open with K1: refilling the open rewards popup says "Map" first. Settle W2 when K1 has it.
- K1 b8ae11e merged (rewards refills no longer say "Map"); T1 check queued.
- K1 cd11ea2 merged (`Press.Usable`). The settled owners' screens (trader, payments, trade routes, recipes, service buildings, build stop, glade events) were moved onto it here; not heard in the game yet, K1's queued run and the next smoke test cover it.
- S2 and X1 key change merged (passed by T1); both settled.
- E2 merged and settled 2026-12-07: encyclopedia, tutorial texts with keyboard hints, intro; the scripted parts of tutorials 1 to 4 and the world tour to the embark screen passed, including the rewards popup in the world tour. Shift+F1 repeats the instruction. No tutorial has been played to its end by keys alone: R3 does that. Every view in `docs/coverage.md` is now covered.
  - Passed to K3: "Map" before "You Lost" on Skip Tutorial; after "Choose any map tile" the map is not named.
- Before wave 5 starts: E1 (glade reveal, plurals), M1 (window sounds, question mark), K1 and K3 (small rechecks).
- K1 cd11ea2 passed by T1; K1 settled (still keeper of the UI core: message it).
- Wave 5 started 2026-12-07, all on Opus:
  - R1 Parity review, branch `rewrite-r1`, fixes small gaps itself, full list in `~/ats-rig/parity.md`: `mcp:launch:f436cef25047bda5cce343e73612f4698072c698b35ad4f4c033d8e0c17966f7`.
  - R2 Rules audit, branch `rewrite-r2`, fixes clear faults itself: `mcp:launch:a755236ca19646f5d3476eae4f23174d00b8b6ab351f96f3c4818e132b9829ab`.
  - R3 Play-through by T1 with a fresh context: after the smoke test, E1 and M1. Tutorial 1 to its end, a full settlement, the world map and the level-up flow, by keys and speech only.
  - T1 smoke test of 34c9b2e sent at priority; on a pass, refresh the owner's real copy.
- R1 parity review done 2026-12-07 (list in `~/ats-rig/parity.md`): about 30 missing facts fixed on `rewrite-r1` 3eaed16, waiting for T1. The owner said yes to all eight proposals; R1 builds them: Alt+D, P, Shift+P (blight, rain engines); Shift+S, V, W, M, O, T jumps; "cannot produce" and "new" on blueprints; trade balance after an amount; building shortcuts from Options on the map; C copies and Ctrl+P pauses the building under the cursor (keys chosen here).
  - With K1: during type-ahead Backspace must edit the search, never right-click; a letter that matches nothing keeps the word (replaces the earlier decision to keep WOTR's behaviour).
  - With E1: announce a Forsaken Altar pick; respect blocked glade info; the event jump skips events without a place.
  - For D1: about 25 tutorial instructions that changed, in the list.
- Smoke pass 34c9b2e; the owner's real copy refreshed from it (every view covered). T1's notes are complete for a restart. Small, for K1 or the fix round: assigning a worker from the ring says "Empty" before the worker's name. Building shortcuts: R1 has strict limits (no modifiers, only keys the mod does not bind, bare map only), or leaves them out.
- Owner: building shortcuts from the game's Options are dropped; they stay blocked. R1 told.
- K1 407ffbe merged (type-ahead: Backspace edits a live search, stale after two seconds, unmatched letters kept aside; R2's audit of the core; worker slot). T1 test queued.
- E1 merged at da7fd5f (glade reveal, plurals with 470 English names in `plurals.json`, altar pick, event jump). Owner: leave paths, fences and decoration out; several glades at once keep the full list. E1 does that, then is settled.
- E1 5f6118e merged, E1 settled.
- M1 86e9c6c merged (window sounds, key help on the typed question mark; passed by T1), M1 settled. D1: on a German keyboard Shift+Minus on the main keys opens help instead of lowering priorities; Shift+Numpad Minus still does.
- R1's parity fixes merged at e8ff499 (passed by T1). Its second step is in testing. Ctrl+E's summary will say how many years are left, and focus must not land on End The Cycle by itself.
- Owner, 2026-12-08: the translations are ours to do (L1), all 10 languages. Start L1 as soon as R1's second step and R2 are merged, alongside R3's play-through; strings the fix round changes are retranslated at the end. L1 needs a way to flag a translation whose English has changed since.
- Owner: every language the game supports. The game has 18 (probe by T1, 2026-12-08): en, de, fr, es, es-LATAM, pt, it, zh-CN, zh-CT, ko, ja, th, cs, pl, ua, ru, hu, tr. We have 10 translations; new: it, ko, ja, cs, ua, hu, tr. About 27,000 strings in all. The game's own texts per language are in `~/ats-rig/game-texts/<code>.json`, as the translators' glossary. L1 needs plural rules for the new ones (cs and ua have few and many forms) and font or speech checks are not needed: speech only.
- R2 rules audit merged 2026-12-08 (HOST changed: full deploy). R2 continues with: "Needs attention" gets glade events nobody started and the poro; "Picked Y" after the cornerstone limit popup; a spoken warning when the input patches fail; a check for a new default key equal to one the player assigned; key names in strings read from the bindings; leftovers after K3 merges; conflicts with R1's second step. Not checked in the game: an expired order offer, locked contracts, History plurals, pond nets, a workshop with upgrades, DLC-locked upgrades, map refusals during a tutorial.
- Owner: no separate voice for events; R2 deletes the extra speech configurations.
- Owner, 2026-12-08: only the game's player-facing words, never code names (springs are geysers, the poro is the Fluffbeak). Rule in `CLAUDE.md`. R2 does a terminology pass over all English strings before L1 starts; wrong old translations lose their mapping. L1 and D1 briefs carry the rule.
- K3 6f40d6c merged (passed by T1), K3 settled. R2 may remove the map mode leftovers.
- R2's item 6 and terminology pass merged at 0f60ae8 (about 165 strings read the game's own texts). L1 launched, Opus; its thread id is in the next line.
  - L1 Translations, branch `rewrite-l1`: `mcp:launch:c753206df365bb00ddf14d95df700bee158ca72fd5e51479e33b858fa2a0435e`.
- R1's second step merged 2026-12-08 and R1 settled. Keys for D1: Alt+D Blightrot Cysts, P and Shift+P Rain Engines, C copy, Ctrl+P activate or deactivate, Shift+S Status, Shift+M Forest Mysteries, Shift+V and Shift+W Species, Shift+O Orders, Shift+T Trends. Left until the owner misses one: workers by profession and species, needs shared across species, tracked deeds in a settlement, a key for removing one woodcutter, activating a building from any section of its panel.
- R3 play-through sent to T1 in three legs, the first with a fresh context: tutorial 1; a full settlement; the end, the world map and the next embark.
- R2 618dd43 merged (plural entries, default keys give way).
- L1's tools step merged. After changing an English string, run `python3 tools/strings/loc.py record` and commit what it writes.
- R2's second step merged (passed by T1), R2 settled. Prism: the vendored dll reports 0.18.3; D1 checks.
- D1 Docs and packaging launched 2026-12-08, Opus, branch `rewrite-d1`: `mcp:launch:6469f1c10f8f94fb563c2c8bb7f095b02d63d49ef32b502eff7171c0738e8076`. Its last commit (CLAUDE.md, removal of the rewrite documents and `legacy/`) is merged at the very end. The vendored prism.dll is 0.18.4 (Loadstar reports 0.18.3).
- Running: T1 (play-through), L1, D1. Left after them: fixes, the VM pass (ask the owner), the owner's play, the release on their word.
- D1 merged at f288f7e. Its last commit 4ff356a (CLAUDE.md, `docs/design.md`, removal of the rewrite documents and `legacy/`) waits for the very end, after L1. The owner must approve the 2.0.0 section of `changes.md`. Decided here: ship the module's symbols, so player logs have line numbers.
- Fix round list, with T1's play-through log (`~/ats-rig/playthrough.md`): after a search the question mark stays dead until another key (`GraphNavigator` `Searching`); Enter on a tutorial message is silent and Continue seems dead (`TutorialScreens.cs:53`); a tutorial hint names a map key while the message has the keyboard; "Comfortable"; `TreeMarking.cs:110`, a second corner on a selected tree drops the first; Shift+letter in a list is taken as a search letter instead of the jump.
- 2026-12-08: L1 and R2 merged at 4714686: all 17 translations complete, reviewed by a second agent, loaded in the game by T1 (ru, ja, tr, fr walked). No native speaker has checked any. L1 settled; it retranslates after the fix round (`loc.py todo`). The building panel's switch is the game's "Deactivate" and "Activate" button now (D1: name it so).
- R3 play-through done, all three legs, never fully stuck, no mod errors; diary in `~/ats-rig/playthrough.md`. The level-up popups read well at a player's pace. Fix round: K1 (type-ahead traps, details reader, Escape after "No details", amount box, help list) and P1 Play-through fixes, Opus, branch `rewrite-p1`: `mcp:launch:dd087b1915272e131aaa95cded5c4e63111c678129ad99bd1837912dc904753f`.
- Owner: durations in words only in languages whose voices misread "02:30". With R2.
- After the fix round: merge, smoke test, L1 for changed strings, D1 rechecks README and tutorial, refresh the owner's copy, VM pass (ask), release notes approval, D1's last commit.
- Owner, 2026-12-08, on the play-through: the tester's confusions (typing in the wrong window, Escape when nothing opened) are mistakes "only an LLM would make, never a human". No fixes for those. Dropped from K1: Enter refused after an unmatched letter, Escape spent after "No details", name-only while typing, unnamed stops. Dropped from P1: woodcutter keys, Enter on rewards and on the City list. Measure for any finding from an agent's play: is it a fault for a practised screen reader user? Only wrong, missing or stale information, silence, misplaced focus and needless presses count.
- Owner, 2026-12-08: the agent play-through was a poor test and should have been dropped when they doubted it. No more agent play-throughs; T1 only checks named things. A human tracks focus, and autopause is the player's own option. P1 and K1 are cut to plain bugs. Not to be built unless the owner asks: pause announcement, focus back to the map after a pick, Shift+G, jump to the nearest fitting spot, threat and trader warnings, saved bookmarks, glade wording, history jump, recipe row hints, amount box order. The owner's own play decides what changes next.
- R2's timers merged (Japanese and both Chinese), R2 settled.
- The owner went through 20 extras one by one, 2026-12-08. Added (P1): Shift+G to Goods; bookmarks saved for the settlement in progress only, cleared by a new one; warnings 30 seconds before a threat and before the trader leaves; history always starts at the newest line; glade tiles in the game's words; Comma and Period skip buildings without workers; recipe lines say what they lack, ingredients "3 to choose from"; why a hex cannot be settled; Orders window without "disabled", opening on the first active order; tutorial texts without the mouse at all; "not selected" on event decisions. Added (K1): Shift+letter jumps inside HUD lists; three bookmark lines in the help. Rejected: nearest fitting spot, D on blocked tiles, directions for same-named buildings, the trader's amount box, the species ring's start.
- P1 merged at 484ba05 (the owner's extras and the bugs, run by T1). Decided here: Alt+Home belongs to stepping, so the next Alt+Up goes on from there; four tutorial texts keep the game's goal sentence with our key sentence after it. The 30-second warnings count game time. After K1's last merge: L1 for 24 new and 3 changed strings, smoke test, the owner's copy, D1.
- K1's last merge at 65aaf0d (Shift+letter jumps inside the HUD). Sent: smoke test of 65aaf0d to T1, the last strings to L1, documents and release notes to D1. Then: the owner's copy, release notes for approval, VM pass (ask).
- D1 7337db7 merged. At the very end merge 375af7b (conflicts in the plan, `.map` and `tools/strings/state`: delete). The 2.0.0 notes go to the owner with the refreshed copy.
- L1 2e7d42a merged: every string translated except counted names left out on purpose. L1 settled.
- Smoke pass 65aaf0d, T1 settled. The owner's real copy refreshed from 9c46a30 (same code, final translations). With the owner: the 2.0.0 notes, their own play. Then the VM pass (ask).
- Owner, 2026-12-08: release notes "as short as humanly possible", no fluff, no per-screen detail. Then: too far; each line must clearly tell a player what is new, and nothing that did not visibly change for them is listed. Second version with the owner. The VM pass comes after the owner has played; ask again then.
- Owner: the README is not a history file. Its "What moved since version 1" section is gone; do not bring it back.
- The owner approved the 2.0.0 notes, 2026-12-08. Next: their own play, then the VM pass (ask).
- Owner play, 2026-12-08: Tab did nothing, because Macaw posts it as down and up at once and the Input System polling missed it. Fixed in b2bb302 (`src/Input/KeyTaps.cs`), checked on the rig with the new `~Tab` form of `/key`; the owner's copy has it. VM pass: check that keys work normally with NVDA.
- 2026-12-08: the owner plays with hot reload. Their copy holds the Debug build with the dev server on, unmuted. Fix, then `sh tools/play/deploy.sh` swaps the module into the running game; `src/Host` changes need `--full` with the game closed. The speech and log of their session: `curl 127.0.0.1:8773/speech?since=0`, `/log`, `/state`, `/graph` (read only; never send keys or evals that act while they play). Before the release: `--release`. The rig uses the same port and Steam app: never run both.
- Owner play, 2026-12-08, done and merged here: Tab wraps; DLC state; hover sound, highlight and scroll; headings; no English intro subtitles; pick windows start at their top line (flavour or tutorial text), never on the first option; the first tutorial speaks the owner's original texts from the old mod (`handler.tutorial.phase_*`), only the keys changed. Never rewrite the owner's own player texts for style. The string check has errors in the other 17 languages (`guidance.tutorial.*`) until one translation round after the owner's play.
- Owner: role words and positions on by default. The walkthrough (tutorial.md) is the owner's original again, with only keys and menu names changed.
- The watchdog task is deleted (owner, 2026-12-08): no workers are running.
- Tooltip audit, 2026-12-08: every game tooltip, card and encyclopedia preview compared with the details pages; 28 of 29 gaps closed. Left out: the general help texts on the Threats, Requirements and Rewards boxes of a glade event panel.
- Hint text (owner, 2026-12-08): the game's question-mark texts on a box are the section's hint (`SectionHints`), spoken last on entering, with a switch under Announcements. A one-paragraph tooltip of a control is its description (the Description setting), spoken everywhere; Space is for longer details.
