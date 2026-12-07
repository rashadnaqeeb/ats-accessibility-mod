# Releasing

A release is a GitHub release tagged `vX.Y.Z` with two files:

- `ATSAccessibility-vX.Y.Z-with-BepInEx.zip`, the mod.
- `loadstone-release.json`, which the Loadstone mod manager reads. Without it, Loadstone cannot install the release.

Everything runs on the Mac. In Claude Code, `/release X.Y.Z` does all of it (`.claude/skills/release/SKILL.md`). Keep that file and this one in agreement.

## The version

`Main.Version` in `src/Host/Plugin.cs` is the only place it is written. Always three numbers: `2.0.0`, not `2.0`.

The tag must be `v` plus that version. The mod compares its own version with the latest release's tag. If the tag is higher than the version inside the zip, every player hears about an update forever. Copies of version 1 announce any tag that differs from their own.

## What you need

- The .NET SDK, Python 3, `pandoc`, and `gh`, logged in.
- The game's assemblies, where `Paths.props` looks for them.
- Loadstone's source beside this repo (`../loadstone`, from github.com/bradjrenshaw/loadstone), or where `LOADSTONE_DIR` points, and `cargo` to build it.

## Steps

1. Be on `master`, with nothing uncommitted and nothing left to pull. The new version must be higher than the newest tag.
2. Set `Main.Version` in `src/Host/Plugin.cs`.
3. In `changes.md`, rename the top section from `## Changes since vPREVIOUS` to `## vX.Y.Z`. Remove its empty subsections. Add a new, empty `## Changes since vX.Y.Z` above it. Players read the `## vX.Y.Z` section as the release notes.
4. If `tutorial.md` changed, run `tools/release/tutorial.sh`. It writes `tutorial.html`.
5. Run `./package-release.sh`. It checks the strings, runs the tests, builds, and makes the zip.
6. Run `./package-loadstone.sh`. It writes `loadstone-release.json` for that zip. One warning, that the release notes are not translated, is expected.
7. Install the zip in a copy of the game and hear it speak.
8. Commit `src/Host/Plugin.cs`, `changes.md` and, if it changed, `tutorial.html` as "Release vX.Y.Z". Then `git tag vX.Y.Z` and `git push origin master vX.Y.Z`.
9. Write the GitHub notes in a file outside the repo: the version's section of `changes.md`, then how to install, from the README. Not the whole `changes.md`.
10. Publish: `gh release create vX.Y.Z ATSAccessibility-vX.Y.Z-with-BepInEx.zip loadstone-release.json --title "vX.Y.Z" --notes-file NOTES`
11. Check: `gh release view vX.Y.Z --json tagName,assets` lists both files, and `curl -sL https://github.com/rashadnaqeeb/ats-accessibility-mod/releases/latest/download/loadstone-release.json` has the new version and the zip's sha256.
12. Delete the zip, `loadstone-release.json` and the notes file.

If you rebuild the zip, run `package-loadstone.sh` again. The manifest holds the zip's hash, and Loadstone refuses any other file. For the same reason, never replace a published zip. Release a new version instead.

## What is in the zip

At the top, for the game folder:

- `BepInEx/core`, `winhttp.dll`, `doorstop_config.ini` and `.doorstop_version`: BepInEx, unchanged. `package-release.sh` downloads the version it names and checks its hash.
- `README.md` and `tutorial.html`. They replace the old copies that version 1 left there.

In `BepInEx/plugins/ATSAccessibility`:

- `ATSAccessibility.dll`: the host.
- `module`: the module, and its symbols, which give line numbers in players' logs.
- `assets/locale`: the strings of all 18 languages, without the `.map` files.
- `prism.dll` and `loadstar.dll`: speech.
- `licenses`: every license that must come along. `THIRD-PARTY.txt` says which belongs to what.

No dev files: no `Mono.CSharp.dll`, no `dev-` files. The script stops if the build contains the dev server or a path from this computer.

## Loadstone

`loadstone-packages/ats-accessibility.json` says where each file goes. If you move a file in the zip, change it there too.

- Loadstone puts the README and the tutorial in the plugin folder, not at the top of the game folder.
- `cleanupLegacy` lists what older versions left behind. Loadstone deletes those files on every install.
- `userData` is the settings folder, which Loadstone offers to delete on uninstall.

## Updating a library

- BepInEx: change the version and hash at the top of `package-release.sh`.
- Prism: replace `prism/native/win-x64/prism.dll`, `prism/NOTICE` and `prism/LICENSES` from the same Prism release, and the version in `licenses/THIRD-PARTY.txt`.
- Loadstar: replace `vendor/loadstar.dll`. The speech line in the log shows the Prism version Loadstar was made for, not the version of `prism.dll`.
