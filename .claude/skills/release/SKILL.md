---
name: release
description: Cut and publish an ATS Accessibility release end to end - set the version, roll changes.md, build and package on the Mac, write loadstone-release.json for the Loadstone mod manager, commit, tag, push, publish the GitHub release with both files, and check that they are live. The argument is the new version, e.g. /release 2.0.0.
argument-hint: <version>
disable-model-invocation: true
---

# Cut a release

`RELEASE-INSTRUCTIONS.md` explains the process and why it is this way. Read it first. This file is the order of work, with the gates. Change both together.

The argument is the new version as plain `X.Y.Z`; strip a leading `v`. Stop if it is missing or is not three numbers with dots.

Everything runs on the Mac. Each phase is a gate for the next. Nothing leaves this machine before phase 3, so a failure before that just stops: report it, fix nothing silently, publish nothing.

## Phase 0: preconditions

Stop and report if any of these fails.

1. `git fetch origin`, then: on `master`, working tree clean, not behind `origin/master`.
2. `gh auth status` shows a logged-in account.
3. The version is higher than the newest `v*` tag, and `v<version>` exists neither locally nor on origin (`git ls-remote --tags origin v<version>`).
4. `../loadstone/Cargo.toml` exists, and `../loadstone/target/release/loadstone validate loadstone-packages` reports 0 errors. If the program is missing, run `cargo build --release -p loadstone-cli` there.

## Phase 1: version and changelog

5. Set `Main.Version` in `src/Host/Plugin.cs`, unless it already is the new version.
6. In `changes.md`, rename the top `## Changes since v<previous>` heading to `## v<version>`. Remove its empty subsections. Add a fresh `## Changes since v<version>` above it, with empty `### New features`, `### Bug fixes` and `### Internal`.
7. If the section has no entries, stop and ask. Compare it with `git log v<previous>..HEAD` for changes players would notice. Never add, reword or delete an entry without showing the user the exact text and getting a yes: players read this section as the release notes.

## Phase 2: build and package

8. `./package-release.sh`. Any failure stops the release.
9. `./package-loadstone.sh <version>`. Expect one warning, `releaseNotes: not translated`. A warning that the version differs from `Main.Version` means step 5 did not take: stop. If the zip is built again, run this again.
10. Ask the user whether this build has been heard in the game. Do not go on without a yes.

## Phase 3: commit, tag, push

11. Commit `src/Host/Plugin.cs` and `changes.md` as `Release v<version>`, with the usual co-author line.
12. `git tag v<version>`, then `git push origin master v<version>`. Never let `gh release create` make the tag.

## Phase 4: publish

13. Write the GitHub notes to a file outside the repo, from the live files:
    - `# ATS Accessibility v<version>`, then the README's bold "fully playable" line.
    - `## What's changed`, then the `## v<version>` section of `changes.md`, word for word.
    - `## Installing`, shortened from the README: Loadstone first, then by hand, naming this release's zip. Keep the step that deletes the old plugin folder.
    - A last line: the [README](https://github.com/rashadnaqeeb/ats-accessibility-mod#readme) lists the keys, and the [tutorial](https://github.com/rashadnaqeeb/ats-accessibility-mod/blob/master/tutorial.md) walks new players through the first mission. In the game, Ctrl+M then Help opens either.
14. `gh release create v<version> ATSAccessibility-v<version>-with-BepInEx.zip loadstone-release.json --title "v<version>" --notes-file <notes file>`

## Phase 5: check and clean up

15. `gh release view v<version> --json tagName,assets` lists exactly the two files. Attach a missing one with `gh release upload v<version> <file>`. `gh api repos/rashadnaqeeb/ats-accessibility-mod/releases/latest -q .tag_name` says `v<version>`.
16. `curl -sL https://github.com/rashadnaqeeb/ats-accessibility-mod/releases/latest/download/loadstone-release.json` has `"version": "<version>"`, and its `sha256` is that of the uploaded zip.
17. Delete the local zip, `loadstone-release.json` and the notes file.

Report the release's address, the zip's sha256, the notes as published, and the result of the checks.

## When something goes wrong

- Publishing failed after the push: fix the cause and repeat phase 4. The tag and the files are still good.
- The release itself is wrong: `gh release delete v<version>` removes it and keeps the tag. Repeat phase 4.
- Never replace a published zip. Its hash is in `loadstone-release.json`, and every Loadstone install would fail. Release a higher version.
