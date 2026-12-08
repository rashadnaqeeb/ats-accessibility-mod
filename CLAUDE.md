# ATS Accessibility

Screen-reader mod for Against the Storm, for blind players. It is being rewritten from scratch on the `rewrite` branch. Nothing here is released until the owner says so.

Read `docs/rewrite-end-state.md` before any work. It is the target and it settles design questions.

## Where things are

- This branch: the new mod. The old source is gone from it on purpose.
- The old mod, as the feature list only: `/Users/rashadnaqeeb/Documents/access-mods/ats-accessibility-mod` (branch master, do not edit). Its `README.md` lists every feature and key. Its code shows what each feature read from the game. Do not copy its structure: no reflection layer, no MenuBase, no key handler chain, no overlays.
- The model to copy: `/Users/rashadnaqeeb/Documents/access-mods/wotr-access`. Same architecture, different game.
- Lessons from sibling mods: `/Users/rashadnaqeeb/Documents/access-mods/endless-space-2-access/docs/generic`. A BepInEx 5 port of the same framework: `/Users/rashadnaqeeb/Documents/access-mods/brante-access`.
- Decompiled game: `/Users/rashadnaqeeb/ats-rig/game-source` once the test rig exists, otherwise `/Users/rashadnaqeeb/Documents/access-mods/ats-accessibility-mod/game-source` (older).
- `legacy/Strings`: the old `.properties` strings in 11 languages, kept as input for the converter. `legacy/Tools`: the old string checks, to be ported.
- `README.md`, `tutorial.*`, `CONTRIBUTING.md`, `RELEASE-INSTRUCTIONS.md`, `package-loadstone.sh`, `.claude/skills/release` still describe the old mod. They are rewritten last.

## Game facts

- Against the Storm, Steam app 1336490. Unity 2021.3.45, Mono, namespace `Eremite`.
- BepInEx 5.4.23, target `net472`, Harmony from BepInEx.
- Services are reached through the static `MB` and `GameMB` classes, such as `MB.PopupsService` and `GameMB.NewcomersService`.
- The game uses Unity's new Input System (`InputService`).
- The developers' debug commands ship in `Eremite.Tools.Runtime` as public static methods. They are for testing only, never for mod features.
- The owner plays the Windows build on a Mac in CrossOver. Builds run natively on the Mac with `dotnet build`.

## Hard rules

- Press the game's buttons. A screen sends the live control a real click, or sets the live toggle, slider, dropdown or text field. It does not call the service the button would have called. See the end state's central rule for the few exceptions.
- Read live. Take state from the game's panel and models at the moment of speaking. Cache nothing that the game can change.
- Typed access. `Assembly-CSharp` is referenced publicized, so private members are ordinary code. Reflection is a last resort and each use carries a comment saying why.
- Read the game's own view class before writing its screen.
- Localize every string the mod speaks. No English in code. Each area has its own table under `assets/locale/en/`. Text that comes from the game is already localized: pass it through.
- Say only words the game shows players, never the code's names. In the code a geyser is a `Spring`, the Fluffbeak a `Poro`, a pond a `Lake`, a resource node a `Deposit`, a glade event a `Relic`, a species a `Race`, a deed a `Goal`. Check a term against the game's own text, `~/ats-rig/game-texts/en.json`, and read the game's text key where one exists. Glossary in `docs/strings.md`.
- Role words ("button") and positions ("3 of 10") are on by default, each a setting. The control type and the announcer add them: never write them into a label.
- Only speech that answers a key the player just pressed may interrupt: moving focus, moving a cursor, the result of a command. Everything the game starts queues: events, alerts, values that change under the focus, a screen the game opens by itself. `Tts.Speak` queues by default; pass `interrupt: true` only in the first case. This is WOTR's model and the owner's rule.
- Everything the module hooks must be undone in Dispose, or a hot reload doubles it.
- A build never copies into a game folder. Deploying is a separate script.

## Working here during the rewrite

Work is split across threads by an orchestrator. `docs/rewrite-plan.md` has the split.

- Stay inside the files your brief gives you. Shared code (`src/UI`, `src/UI/Graph`, node factories, tooltips) belongs to its owner thread: ask the orchestrator instead of editing it.
- Only the orchestrator edits `CLAUDE.md`, `changes.md` and the two rewrite documents.
- Only the tester thread launches, drives or deploys to the game. Ask it.
- Commit on your branch. Never push. Never touch master.
- Documents in this repo are read with a screen reader: no tables, no diagrams, plain lists.

## Build and dev tooling

Three projects, one solution (`ATSAccessibility.slnx`):

- `host/` builds `ATSAccessibility.dll`, the BepInEx plugin, from `src/Host` only: entry, tick, module loader, dev server core. Changing it needs a game restart.
- `module/` builds `ATSAccessibility.Module.dll` from everything else under `src/`. The host loads it from bytes; it hot-reloads.
- `tests/` compiles `src/UI/Graph` by link and runs its unit tests with no game.

Commands, run natively on the Mac from the repo root:

- `dotnet build` builds all three. `dotnet build module/ATSAccessibility.Module.csproj` builds the module alone.
- `dotnet test` runs the graph tests.
- `python3 tools/strings/loc.py check` checks the string tables (see `docs/strings.md`).

Facts that are easy to get wrong:

- A build only compiles, then stages its output in `build/<Configuration>/`. It never copies into a game folder. Deploying is `tools/rig/deploy.sh <rig path>`, which refuses any path under Steam's folder.
- The projects compile against the rig's game copy, `~/ats-rig/game` (`Paths.props`). Override with `-p:ManagedDir=...` and `-p:BepInExCoreDir=...`, or a gitignored `Directory.Build.props`.
- `Assembly-CSharp` is referenced publicized, so private and protected game members compile as ordinary code. Mono allows it at run time because the module is built with unsafe code enabled. Do not remove `AllowUnsafeBlocks`.
- The module's assembly name carries a timestamp in Debug builds. Do not remove it: Mono would hand back the old image and the reload would silently do nothing.
- The legacy `UnityEngine.Input` class throws in this game. All key reading goes through the new Input System (`Keyboard.current`), inside `src/Input`.
- Dev code is inside `#if DEBUG`. A Release build has no dev server.
- The dev server (debug builds, loopback, port 8773) is how the tester drives and hears the mod. Its routes, the rig scripts and how to recover from a hang are in `~/ats-rig/NOTES.md`. Only the tester thread uses it.
- The decompiled game matching the rig is `~/ats-rig/game-source`.

Where new code goes:

- A screen: `src/Screens/<Area>/`, registered from that area's `<Area>Registration.cs`. Its keys go in the same file's `RegisterInput`, its strings in `assets/locale/en/<area>.json` (keys start with the area name).
- Pressing a game control: `src/UI/Controls` (`Press` and the node factories). A screen never calls the service a button would have called.
- Checking the rules across the codebase: the `audit` skill.
