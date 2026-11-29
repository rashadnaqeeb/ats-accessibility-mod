---
name: release
description: Cut and publish an ATS Accessibility release end to end - bump ModVersion, roll the changes.md section, build the DLL on Windows, assemble the BepInEx zip, generate and validate loadstone-release.json for the Loadstone mod manager, commit, tag, push, publish the GitHub release with both files, and confirm both assets are live. The argument is the new version, e.g. /release 1.8.0.
argument-hint: <version>
disable-model-invocation: true
---

# Cut a release

This skill runs the process written up in `RELEASE-INSTRUCTIONS.md`; the two must stay in agreement, so change both together.

The argument is the new version as plain `X.Y.Z` (strip a leading `v` if one was typed), used everywhere below. The git tag, the GitHub release title and the zip name prefix it with `v`. Stop with a clear message if the argument is missing or is not exactly three dot-separated numbers. This is a hard contract, not style: Loadstone parses the version as semver, and the mod's update check (`ATSAccessibility/Utils/UpdateChecker.cs`) compares the latest release's tag, minus the `v`, for string equality with `ModVersion`, so a tag that differs from `ModVersion` makes every copy announce an update forever.

Where things run. The session normally runs on the Mac. The DLL build needs the game's assemblies and runs only on Windows: run `build.ps1` in the Windows VM through the `parallels` skill (the repo folder is shared, so its output appears in this checkout). Everything else, including staging and zipping, Loadstone packaging and publishing, runs on the Mac. Loadstone is the checkout beside this repo (`../loadstone`, from github.com/bradjrenshaw/loadstone), or wherever `LOADSTONE_DIR` points.

Work through the phases in order. Each is a gate for the next, and nothing leaves this machine before the push in Phase 3, so a failure earlier just stops: report it, fix nothing silently, publish nothing.

## Phase 0 - preconditions

Stop and report if any of these fail:

1. On `master`, working tree clean, and `master` not behind `origin/master` (run `git fetch origin` first).
2. `gh auth status` shows a logged-in account.
3. The version is strictly greater (semver order) than the newest `v*` tag, and tag `v<version>` does not exist locally or on origin (`git ls-remote --tags origin v<version>`).
4. The Loadstone checkout exists (`../loadstone/Cargo.toml`), and the package files are valid: `../loadstone/target/release/loadstone validate loadstone-packages` reports 0 errors. If the CLI is missing, build it with `cargo build --release -p loadstone-cli` in the checkout.
5. The game is not running in the VM if you want `build.ps1` to deploy there (it copies the DLL into the game folder and fails on a locked file).

## Phase 1 - version and changelog

6. Set `ModVersion` in `ATSAccessibility/Core/Plugin.cs` to the new version. It is the single version source: the `BepInPlugin` attribute and the update checker both read it. Edit nothing else for the version.
7. In `changes.md`, rename the top `## Changes since v<previous>` heading to `## v<version>` (lowercase `v`; `package-loadstone.sh` finds the notes by exactly that heading). Drop any of its `### New features`, `### Bug fixes` or `### Internal` subsection headings that have no entries, so the published notes carry no empty headings. Then insert above it a fresh `## Changes since v<version>` section with empty `### New features`, `### Bug fixes` and `### Internal` subsections.
8. If the section being released has no entries at all, stop and ask the user: a release with no changes is probably a mistake. Check `git log v<previous>..HEAD` for player-facing changes the section is missing, but never add, reword or delete entries without showing the user the exact proposed text and getting approval first, because this section becomes the release notes Loadstone shows players.

## Phase 2 - build and package

9. Build on Windows: in the VM, from the repo root, `powershell -ExecutionPolicy Bypass -File build.ps1`. It validates the localization strings and every translation, builds the Release configuration to `ATSAccessibility/bin/Release/net472/ATSAccessibility.dll`, and deploys it with `prism.dll` to the VM's game folder. Any failure stops the release.
10. Stage `release-package/` (gitignored, in the repo root) on the Mac. It must hold exactly:
    - `BepInEx/core/` (BepInEx 5.x), `winhttp.dll`, `doorstop_config.ini` and, when the BepInEx download has it, `.doorstop_version`.
    - `BepInEx/plugins/ATSAccessibility/ATSAccessibility.dll`, copied from `ATSAccessibility/bin/Release/net472/`.
    - `BepInEx/plugins/ATSAccessibility/prism.dll`, copied from `prism/native/win-x64/prism.dll`.
    - `README.md` and `tutorial.html`, copied from the repo root.
    - `LICENSE.txt` (the repo's `LICENSE`), `LICENSE-BepInEx.txt` (LGPL-2.1) and `LICENSE-Prism.txt` (a copy of `prism/LICENSES/prism/mpl-2.0.txt`, MPL-2.0).

    If `release-package/` is missing, seed the BepInEx files and `LICENSE-BepInEx.txt` from the previous release's zip (`gh release download v<previous> -p '*-with-BepInEx.zip'`, extracted into a new empty folder), unless the user wants a BepInEx upgrade, in which case they provide the download. Always refresh the mod DLL, `prism.dll`, README, tutorial and licenses from the repo. Before zipping, check that the staged folder has every file above and nothing else.
11. Zip it into the repo root (`*.zip` is gitignored):

    `rm -f ATSAccessibility-v<version>-with-BepInEx.zip && (cd release-package && zip -r -X -q ../ATSAccessibility-v<version>-with-BepInEx.zip . -x '.DS_Store' '*/.DS_Store')`

    Keep that exact asset name: the hand-install instructions point at it, and Loadstone downloads the asset named in `loadstone-release.json`.
12. `./package-loadstone.sh <version>`. It builds the Loadstone CLI in the checkout, takes the `## v<version>` section of `changes.md` as the release notes, runs `loadstone package` (freezing `loadstone-packages/ats-accessibility.json` and recording the zip's sha256) and then `loadstone validate --scope loadstone-packages loadstone-release.json`, writing `loadstone-release.json` in the repo root. It stops on any error, such as a missing or empty changelog section or a zip without `BepInEx/plugins/ATSAccessibility/ATSAccessibility.dll`. It only warns when the version differs from `ModVersion`, because repairing an old release (below) needs that; at release time that warning means step 6 did not take, so stop.
    - Expect one validation warning, `releaseNotes: not translated`, because the manifest's text is translated and the changelog is English only. It is harmless. If the user supplies translated notes, pass each with `--notes-file LANG=FILE` (for example `--notes-file fr=notes.fr.md`); the English text still comes from `changes.md`.
    - Any artifact rebuilt after this step needs the script re-run, or the hash no longer matches and Loadstone refuses the download.

## Phase 3 - commit, tag, push

13. One commit with `ATSAccessibility/Core/Plugin.cs` and `changes.md` (plus anything else this release session prepared), message `Release v<version>`, ending with the standard co-author line. The zip, `release-package/` and `loadstone-release.json` are gitignored and are not committed.
14. `git tag v<version>`, then `git push origin master v<version>`. Create the tag locally first so it exists in both places; never rely on `gh release create --target`, which only creates the tag on the remote.

## Phase 4 - publish

15. Write the GitHub release notes to a temporary file (not in the repo), following the previous release's structure (`gh release view v<previous>`), built from the live repo files, not from memory:
    - `# Against the Storm Accessibility Mod v<version>`, then the README's bold "fully playable" line.
    - `## What's Changed`, then the `## v<version>` section of `changes.md`, verbatim.
    - A `---` rule, then `## Installation`, condensed from the README's current `## Installation` section: Loadstone first, then installing by hand, with the by-hand download step pointing at `ATSAccessibility-v<version>-with-BepInEx.zip` in the assets below. Keep the README's Requirements and Uninstallation subsections.
    - A closing line that the included README.md documents the controls and that tutorial.html walks new players through the first mission.

    Never pass `changes.md` itself as the notes file; it holds the whole project history.
16. Publish with both files attached:

    `gh release create v<version> ATSAccessibility-v<version>-with-BepInEx.zip loadstone-release.json --title "v<version>" --notes-file <notes file>`

## Phase 5 - verify and clean up

17. `gh release view v<version> --json tagName,isLatest,assets` must show tag `v<version>`, marked latest, with exactly the two assets `ATSAccessibility-v<version>-with-BepInEx.zip` and `loadstone-release.json`. If either is missing, attach it with `gh release upload v<version> <file>`; do not recreate the release.
18. Confirm Loadstone sees it: `curl -sL https://github.com/rashadnaqeeb/ats-accessibility-mod/releases/latest/download/loadstone-release.json` must have `"version": "<version>"` and an artifact named `ATSAccessibility-v<version>-with-BepInEx.zip` whose `sha256` equals the uploaded asset's digest in the `gh release view` output.
19. Delete the local `ATSAccessibility-v<version>-with-BepInEx.zip`, `loadstone-release.json` and the notes file, so a later run that skips a build cannot publish them stale. Keep `release-package/`; its BepInEx files seed the next release.

## Report

20. Report the release URL, the two asset names and the zip's sha256, the notes as published, and the result of the Phase 5 checks.

## Repairing a release that lacks loadstone-release.json

A release published without `loadstone-release.json` (v1.7.1 was one) cannot be installed through Loadstone. Attach one only with the user's go-ahead:

1. Download the release's zip into a new empty folder with `gh release download v<X.Y.Z> -p 'ATSAccessibility-v<X.Y.Z>-with-BepInEx.zip'`.
2. Check that the current `loadstone-packages/ats-accessibility.json` fits that zip: every file its `extract-archive` routes and `expect` checks rely on must be in the zip at the routed path (`unzip -l`). Routes that match nothing are ignored, so an extra route such as `.doorstop_version` is fine; a renamed or moved mod file is not.
3. `./package-loadstone.sh <X.Y.Z> --zip <downloaded zip> --out <scratch>/loadstone-release.json`. The notes come from that version's `## v<X.Y.Z>` section, which already exists for a published version.
4. `gh release upload v<X.Y.Z> <scratch>/loadstone-release.json`, then run the Phase 5 checks against that tag.

## Failure and re-run notes

- Every phase is re-runnable. If publishing fails after the tag was pushed, fix the cause and re-run Phase 4; the tag and artifacts are still valid.
- If the release was created wrong, `gh release delete v<version>` removes the release and its assets but keeps the tag; re-run Phase 4. Delete and re-push the tag only if the tagged commit itself is wrong.
- Never replace a published zip under the same version: `loadstone-release.json` pins its hash, so a different zip under an announced version fails every Loadstone install. Bump the version instead.
