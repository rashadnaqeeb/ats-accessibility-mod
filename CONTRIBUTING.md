# Contributing

How to build the mod, try a change in the game, and find your way around the code.

## What you need

- The .NET SDK, 9.0.200 or later, and the .NET 8 runtime for the tests.
- Python 3.9 or later, for the string tools.
- Against the Storm, the Windows version. On a Mac it runs in CrossOver.
- The mod installed in that copy of the game, as the README describes. This also gives you BepInEx, which the build needs.

## Set up

1. Clone the repo.
2. In its main folder, make a file named `Directory.Build.props` that says where your game is. Git ignores this file.

```xml
<Project>
  <PropertyGroup>
    <GameDir>C:/Program Files (x86)/Steam/steamapps/common/Against the Storm</GameDir>
  </PropertyGroup>
</Project>
```

On a Mac, Steam keeps the game in `/Users/you/Library/Application Support/Steam/steamapps/common/Against the Storm`.

Without this file, the build looks for the maintainer's own test copy in `~/ats-rig`.

## Build and test

Run these from the repo's main folder. They are the same on Windows and Mac.

- `dotnet build` builds everything.
- `dotnet test` runs the unit tests. They need no running game.
- `python3 tools/strings/loc.py check` checks the string tables. On Windows, type `py` instead of `python3`.

A build never changes your game folder. Its output goes to `build/Debug`.

## Try your build in the game

Quit the game. In the game folder, open `BepInEx/plugins/ATSAccessibility` and copy these into it:

1. `build/Debug/ATSAccessibility.dll`.
2. The folder `build/Debug/module`.
3. The folder `assets`.
4. `vendor/Mono.CSharp.dll`, for the dev server.

Also make an empty file there named `dev-server`. It turns the dev server on.

To go back to the released mod, delete the folder `ATSAccessibility` and install the mod again.

### Hot reload

The mod is two files:

- The host, `ATSAccessibility.dll`, from `src/Host`. It is small and rarely changes. A change needs a game restart.
- The module, `ATSAccessibility.Module.dll`, from everything else in `src`. It can be swapped while the game runs.

To swap the module:

1. `dotnet build module/ATSAccessibility.Module.csproj`
2. Copy `build/Debug/module` into the plugin folder, and `assets` if you changed strings.
3. `curl -X POST --data "" http://127.0.0.1:8773/reload`

The reply says whether it worked. A module that does not load is refused, and the old one keeps running.

Everything the module hooks must be undone in its Dispose, or a reload doubles it.

### The dev server

Debug builds only, on this computer only, port 8773. Some of its routes:

- `GET /health`: whether the mod is running.
- `GET /speech`: what the mod has said.
- `GET /log`: the log.
- `POST /eval`: run C# code inside the game.
- `POST /reload`: swap the module.

The full list is in `src/Host/Dev` and `src/Dev`.

## The code

- `src/Screens`: one folder per area of the game. Each has a registration file that lists its screens, keys and settings.
- `src/UI`: focus, navigation and type-ahead. `src/UI/Controls` presses the game's controls. `src/UI/Tooltips` writes the details pages.
- `src/Map`: the two maps, their cursors, the scanner and the map tools.
- `src/Events`: what the mod announces by itself, and the history.
- `src/Input`, `src/Speech`, `src/Settings`, `src/Localization`: the layers under all that.
- `tests`: the unit tests.

`CLAUDE.md` has the rules every change follows. The main ones:

- Press the game's own buttons. Do not call the service behind them.
- Read the game at the moment of speaking. Keep no copy of anything it can change.
- No text in code. Every spoken string is in a string table.
- Use the words the game shows players.
- Speak briefly. Only the answer to a key press may interrupt speech.

Guides in `docs`:

- `design.md`: why the mod is the way it is. Start here.
- `screens.md`: writing a screen.
- `buildings.md`: building panels.
- `map.md`: the maps and their tools.
- `scanner.md`: the scanner.
- `events.md`: announcing an event.
- `settings.md`: settings and keys.
- `strings.md`: strings and translations.

To read the game's code, decompile `Against the Storm_Data/Managed/Assembly-CSharp.dll` with ILSpy. Do not commit the result.

### Adding a screen

1. Read the game's class for that window.
2. Add a class in the right folder of `src/Screens`.
3. Register it in that folder's registration file.
4. Put its strings in `assets/locale/en`, in the area's file.

A simple popup takes one line. `docs/screens.md` shows how.

## Translations

Strings are in `assets/locale`, one folder per language, one file per area. You can fix a translation without building anything: edit the JSON file and open a pull request.

- Keep the names in braces, such as `{count}`, exactly as they are.
- Use the game's own words in your language.
- Keep it short. It is heard, not read.

What F2 says, how things look, is in `assets/looks` and so far only in English. `docs/strings.md` says how to translate it, under "Translating the descriptions".

`docs/strings.md` has the rest: plural forms, what is untranslated, and the checks.

## Code style

Tabs, and opening braces on the same line. `.editorconfig` has the rules, and `dotnet format` applies them.

## Pull requests

1. Branch from `master`.
2. Run the tests and the string check.
3. Try the change in the game with a screen reader, and say in the pull request what you heard.
4. If players will notice the change, add a line to the top section of `changes.md`.

Questions are welcome as GitHub issues.
