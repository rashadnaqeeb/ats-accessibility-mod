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
- Speech is terse: no role words and no positions by default.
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

To be written by the foundation thread.
