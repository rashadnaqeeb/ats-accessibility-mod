# Stormwatcher

Screen-reader mod for Against the Storm, for blind players. A BepInEx plugin in C#.

Stormwatcher is the name players see: in speech, the docs, the Loadstone list and the release zip. Everything else keeps the old name and is not renamed: the `ATSAccessibility` assemblies, namespaces, plugin and config folders, the plugin GUID `com.accessibility.ats` and the Loadstone id `ats-accessibility`.

`docs/design.md` says why the mod is the way it is, and settles design questions. `docs/screens.md` is the guide for writing a screen.

## Game facts

- Against the Storm, Steam app 1336490. Unity 2021.3.45, Mono, namespace `Eremite`.
- BepInEx 5.4.23, target `net472`, Harmony from BepInEx.
- Services are reached through the static `MB` and `GameMB` classes, such as `MB.PopupsService` and `GameMB.NewcomersService`.
- The game uses Unity's new Input System (`InputService`). The legacy `UnityEngine.Input` class throws. All key reading goes through `Keyboard.current`, inside `src/Input`: code elsewhere that needs a raw key or a held modifier asks `KeyState`. The dev tools in `src/Dev` are the exception.
- The developers' debug commands ship in `Eremite.Tools.Runtime` as public static methods. They are for testing only, never for mod features.
- The owner plays the Windows build on a Mac in CrossOver, with Sommelier for speech.

## Hard rules

- Press the game's buttons. A screen sends the live control a real click, or sets the live toggle, slider, dropdown or text field. It does not call the service the button would have called. `docs/design.md` lists the few exceptions.
- Read live. Take state from the game's panel and models at the moment of speaking. Cache nothing that the game can change.
- Typed access. `Assembly-CSharp` is referenced publicized, so private members are ordinary code. Reflection is a last resort and each use carries a comment saying why.
- Read the game's own view class before writing its screen.
- Localize every string the mod speaks. No English in code. Each area has its own table under `assets/locale/en/`. Text that comes from the game is already localized: pass it through.
- Say only words the game shows players, never the code's names. Invented wording is almost always bad: use the game's text unless there is a very good reason. In the code a geyser is a `Spring`, the Fluffbeak a `Poro`, a pond a `Lake`, a resource node a `Deposit`, a glade event a `Relic`, a species a `Race`, a deed a `Goal`. Check a term against the game's own text, and read the game's text key where one exists. Glossary in `docs/strings.md`.
- Role words ("button") and positions ("3 of 10") are on by default, each a setting. The control type and the announcer add them: never write them into a label.
- Only speech that answers a key the player just pressed may interrupt: moving focus, moving a cursor, the result of a command. Everything the game starts queues: events, alerts, values that change under the focus, a screen the game opens by itself. `Tts.Speak` queues by default; pass `interrupt: true` only in the first case.
- Everything the module hooks must be undone in Dispose, or a hot reload doubles it.
- A build never copies into a game folder. Deploying is a separate script.

## Where code goes

- A screen: `src/Screens/<Area>/`, registered from that area's `<Area>Registration.cs`. Its keys go in the same file's `RegisterInput`, its strings in `assets/locale/en/<area>.json` (keys start with the area name).
- Pressing a game control: `src/UI/Controls` (`Press` and the node factories).
- Details of a thing: a renderer in `src/UI/Tooltips`. A screen writes no details text.
- Map tools, cursors and the scanner: `src/Map`. Announcements: `src/Events`.
- Guides: `docs/screens.md`, `buildings.md`, `map.md`, `scanner.md`, `events.md`, `settings.md`, `strings.md`. Keep them true when the code changes.

## Build

Three projects, one solution (`ATSAccessibility.slnx`):

- `host/` builds `ATSAccessibility.dll`, the BepInEx plugin, from `src/Host` only: entry, tick, module loader, dev server core. Changing it needs a game restart.
- `module/` builds `ATSAccessibility.Module.dll` from everything else under `src/`. The host loads it from bytes; it hot-reloads.
- `tests/` compiles the parts that need no game by link and tests them.

Commands, run natively on the Mac from the repo root:

- `dotnet build` builds all three. `dotnet build module/ATSAccessibility.Module.csproj` builds the module alone.
- `dotnet test` runs the unit tests.
- `python3 tools/strings/loc.py check` checks the string tables. After changing, renaming or removing an English string, run `python3 tools/strings/loc.py record` and commit what it writes.
- `python3 -m unittest discover tools/strings/tests` tests the string tools.

Facts that are easy to get wrong:

- A build only compiles, then stages its output in `build/<Configuration>/`.
- The projects compile against the test rig's game copy, `~/ats-rig/game` (`Paths.props`), or the `GameDir` in a gitignored `Directory.Build.props`.
- Mono allows private member access at run time because the module is built with unsafe code enabled. Do not remove `AllowUnsafeBlocks`.
- The module's assembly name carries a timestamp in Debug builds. Do not remove it: Mono would hand back the old image and the reload would silently do nothing.
- Dev code is inside `#if DEBUG`. A Release build has no dev server.

## The test rig

`~/ats-rig` is a private copy of the game for testing on the owner's Mac. Read `~/ats-rig/NOTES.md` before using it: the scripts, the dev server's routes, saves, and how to recover from a hang.

- Deploy with `tools/rig/deploy.sh ~/ats-rig`. It refuses any path under Steam's folder. Never touch the owner's real copy of the game unless they ask.
- The dev server (debug builds, loopback, port 8773) drives the game and shows what the mod says. The rig is muted: it must never talk over the owner's screen reader.
- The rig runs under the owner's Steam account: play time counts, and achievements can unlock.
- The decompiled game is `~/ats-rig/game-source`. The game's texts in every language are `~/ats-rig/game-texts/<code>.json`.

## Releases and documents

- Players read `README.md`, `tutorial.md` and the release notes in `changes.md`. When a key or a behaviour changes, change them too. Neither ships with the mod: players read them on GitHub, which the mod menu's Help opens, so they read what is on master.
- A change players notice gets a line in the top section of `changes.md`.
- Releasing is `RELEASE-INSTRUCTIONS.md`, or the `release` skill. Never push, tag or publish without the owner's word.
- Checking the rules across the codebase: the `audit` skill.
- Everything written here is read with a screen reader: headings, plain lists, short sentences. No tables and no diagrams.
