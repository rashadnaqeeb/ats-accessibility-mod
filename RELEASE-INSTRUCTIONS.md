# Release Packaging

A release is a GitHub release tagged `vX.Y.Z` with two assets: the mod zip `ATSAccessibility-vX.Y.Z-with-BepInEx.zip` and `loadstone-release.json`, the release manifest the Loadstone mod manager reads. Without `loadstone-release.json`, Loadstone cannot install the release.

In Claude Code, `/release X.Y.Z` runs this whole process (`.claude/skills/release/SKILL.md`). Keep the skill and this file in agreement when either changes.

The DLL build needs the game's assemblies and runs on Windows only. Staging, zipping, Loadstone packaging and publishing run on the Mac (the repo folder is shared with the Windows VM). Loadstone is a checkout beside this repo (`../loadstone`, from github.com/bradjrenshaw/loadstone), or wherever `LOADSTONE_DIR` points.

The version is always three-part semver (`1.8.0`, not `1.8`). The mod's update check compares the latest release's tag, minus the `v`, with `ModVersion` for string equality, so the tag must be exactly `v` plus `ModVersion`.

## Package Structure

The zip holds the contents of `release-package/` (gitignored, in the repo root), with no enclosing folder:

- `BepInEx/core/`: from the BepInEx 5.x distribution.
- `BepInEx/plugins/ATSAccessibility/ATSAccessibility.dll`: the mod.
- `BepInEx/plugins/ATSAccessibility/prism.dll`: the speech library.
- `doorstop_config.ini`, `winhttp.dll` and, when the BepInEx download has it, `.doorstop_version`: from the BepInEx distribution.
- `LICENSE.txt`: MIT, this project.
- `LICENSE-BepInEx.txt`: LGPL-2.1.
- `LICENSE-Prism.txt`: MPL-2.0.
- `README.md` and `tutorial.html`: copied from the repo root.

Prism bundles every supported screen-reader bridge into a single DLL, so no separate SAPI/NVDA client files need to be shipped.

Loadstone's install steps (`loadstone-packages/ats-accessibility.json`) route these paths into the game folder: `BepInEx/**`, `winhttp.dll`, `doorstop_config.ini` and `.doorstop_version` go to the game folder root, and the README, tutorial and licenses go under `BepInEx/plugins/ATSAccessibility/`. Moving or renaming a file in the zip means updating those routes too.

## Creating a Release

1. **Check the preconditions**: on `master`, clean, and not behind `origin/master`; `gh auth status` succeeds; the new version is greater than the newest tag and `vX.Y.Z` does not exist yet; `../loadstone/target/release/loadstone validate loadstone-packages` reports no errors (build the CLI with `cargo build --release -p loadstone-cli` in the Loadstone checkout if it is missing).

2. **Update the version number** in `ATSAccessibility/Core/Plugin.cs`:
   Change the `ModVersion` constant to the new version. The `BepInPlugin` attribute and the update checker both read from this single constant.
   ```csharp
   public const string ModVersion = "X.Y.Z";
   ```

3. **Roll changes.md**: rename the `## Changes since vPREVIOUS` section to `## vX.Y.Z` (lowercase `v`; the packaging script finds the release notes by exactly this heading), drop any of its subsection headings that have no entries, and add a new `## Changes since vX.Y.Z` section above it with empty `### New features`, `### Bug fixes`, and `### Internal` subsections. The `## vX.Y.Z` section becomes the release notes Loadstone shows players.

4. **Build the mod on Windows** (in the VM, from the repo root):
   ```powershell
   powershell -ExecutionPolicy Bypass -File build.ps1
   ```
   This validates the localization strings and translations, builds the Release configuration to `ATSAccessibility/bin/Release/net472/ATSAccessibility.dll`, and deploys it to the local game folder.

5. **Stage release-package** on the Mac. Copy in the build output, `prism.dll`, README, tutorial and licenses (see Source Locations below):
   ```bash
   mkdir -p release-package/BepInEx/plugins/ATSAccessibility
   cp ATSAccessibility/bin/Release/net472/ATSAccessibility.dll prism/native/win-x64/prism.dll release-package/BepInEx/plugins/ATSAccessibility/
   cp README.md tutorial.html release-package/
   cp LICENSE release-package/LICENSE.txt
   cp prism/LICENSES/prism/mpl-2.0.txt release-package/LICENSE-Prism.txt
   ```
   If `release-package/` does not exist yet, seed `BepInEx/core/`, `winhttp.dll`, `doorstop_config.ini` and `LICENSE-BepInEx.txt` from a fresh BepInEx 5.x download or from the previous release's zip.

6. **Create the zip** in the repo root:
   ```bash
   rm -f ATSAccessibility-vX.Y.Z-with-BepInEx.zip
   (cd release-package && zip -r -X -q ../ATSAccessibility-vX.Y.Z-with-BepInEx.zip . -x '.DS_Store' '*/.DS_Store')
   ```
   On Windows, `Compress-Archive -Path * -DestinationPath '..\ATSAccessibility-vX.Y.Z-with-BepInEx.zip' -Force` run inside `release-package` also works; check afterwards with `unzip -l` that every file listed under Package Structure is in it.

7. **Write the Loadstone release manifest** on the Mac:
   ```bash
   ./package-loadstone.sh X.Y.Z
   ```
   The script builds the Loadstone CLI in the checkout, then runs `loadstone package`, which freezes `loadstone-packages/ats-accessibility.json` (install, launch and uninstall steps) for this version, pins the zip's sha256, and takes the `## vX.Y.Z` section of `changes.md` as the release notes. It writes `loadstone-release.json` in the repo root and checks it with `loadstone validate --scope loadstone-packages loadstone-release.json`. One warning, that the release notes are not translated, is expected, because the manifest's own text is translated and the changelog is English only. Translated notes can be added with `--notes-file LANG=FILE` (for example `--notes-file fr=notes.fr.md`). Run `./package-loadstone.sh --help` for the other options (`--zip`, `--out`). Rebuilding the zip afterwards means re-running this step, or the hash no longer matches and Loadstone refuses the download.

8. **Commit, tag and push**:
   ```bash
   git commit -m "Release vX.Y.Z" ATSAccessibility/Core/Plugin.cs changes.md
   git tag vX.Y.Z
   git push origin master vX.Y.Z
   ```
   Creating the tag locally before pushing ensures it exists in both the local repo and on GitHub. Do not use `gh release create` with `--target` alone, as that only creates the tag on the remote.

9. **Publish the release** with both files:
   ```bash
   gh release create vX.Y.Z ATSAccessibility-vX.Y.Z-with-BepInEx.zip loadstone-release.json --title "vX.Y.Z" --notes-file <notes file>
   ```
   Write the GitHub release notes in a temporary file outside the repo, formatted to match the previous GitHub release: a `# Against the Storm Accessibility Mod vX.Y.Z` heading and the README's "fully playable" line, `## What's Changed` with the `## vX.Y.Z` section of `changes.md`, then `## Installation` condensed from the README's Installation section (Loadstone first, then installing by hand from this release's zip, plus Requirements and Uninstallation), and a closing line pointing at the included README.md and tutorial.html. Do not pass `changes.md` itself as the notes file, since it contains the full project history.

10. **Verify the release**: `gh release view vX.Y.Z --json tagName,isLatest,assets` must list exactly `ATSAccessibility-vX.Y.Z-with-BepInEx.zip` and `loadstone-release.json`, and `curl -sL https://github.com/rashadnaqeeb/ats-accessibility-mod/releases/latest/download/loadstone-release.json` must show `"version": "X.Y.Z"` with the zip's sha256. Attach a missing file with `gh release upload vX.Y.Z <file>`. Then delete the local zip, `loadstone-release.json` and notes file.

To give an already published release a missing `loadstone-release.json`, download its zip with `gh release download`, check that the current `loadstone-packages/ats-accessibility.json` routes fit that zip's layout, run `./package-loadstone.sh X.Y.Z --zip <downloaded zip> --out <file>`, and attach the result with `gh release upload vX.Y.Z <file>`.

## Source Locations

Sources:

- BepInEx core files: fresh BepInEx 5.x download (user provides), or the previous release's zip.
- `ATSAccessibility.dll`: build output at `ATSAccessibility/bin/Release/net472/`.
- `prism.dll`: vendored at `prism/native/win-x64/prism.dll` in this repo (sourced from the [Prism](https://github.com/ethindp/prism) project).
- `LICENSE.txt`: repo root (rename from `LICENSE`).
- `LICENSE-BepInEx.txt`: https://raw.githubusercontent.com/BepInEx/BepInEx/master/LICENSE
- `LICENSE-Prism.txt`: copy of `prism/LICENSES/prism/mpl-2.0.txt` (MPL-2.0).
- `README.md` and `tutorial.html`: repo root.

## License Requirements

- **ATSAccessibility**: MIT, must include `LICENSE.txt`.
- **BepInEx**: LGPL-2.1, must include `LICENSE-BepInEx.txt`.
- **Prism**: MPL-2.0, must include `LICENSE-Prism.txt`. See `prism/NOTICE` for additional third-party attributions bundled inside `prism.dll`.
