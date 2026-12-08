---
name: audit
description: Audit the whole ATS Accessibility codebase (not a diff) against the rewrite's rules - press the game's buttons, read live, typed access, localized speech, reload safety - plus abstraction quality, duplication and complexity. Use when asked to audit, review the codebase's health, or check the rules across all screens.
---

# Audit the codebase

A full audit of the mod, not a review of a change. The subject is architectural health and whether the code keeps the project's rules.

## Before you start

1. Read `CLAUDE.md` and `docs/rewrite-end-state.md`. They are the rules; this skill only says how to check them.
2. Scan every `.cs` file under `src/` and the English string tables under `assets/locale/en/`.
3. The decompiled game is at `~/ats-rig/game-source`. Open the game's own view class whenever a finding depends on what a control really does.
4. Report findings only. Do not fix anything unless asked.

## Checks, in order of importance

### 1. Press the game's buttons

The central rule. A screen reads and presses the game's live controls; it does not rebuild what they do.

- Activation goes through `UI/Controls` (the click helper and the node factories built on it): a real pointer click on the live `Button`, `ButtonAdv` or `MultiButton`. Flag every place a screen calls a game service, a view's private handler, or a model method that a visible button would have called. Search for calls on `MB.` and `GameMB.` services inside `src/Screens` and judge each one: reading state is fine, changing state is a finding.
- Toggles, sliders, dropdowns and text fields are set through the Unity control (`isOn`, `value`, the field's text), so the game's own listeners fire. Flag direct writes to the model behind a control.
- The allowed exceptions are the ones the end state lists, where the player has no button to press: building placement, moving, roads, tree marking, the map cursor, and map shortcuts that work with no panel open. Anything else that calls a service needs a comment saying why no control exists, and the audit lists it.
- A refusal must be speakable: check that activation tests `interactable` or `CanInteract` first, and that the game's failed-click sound is not skipped.
- Flag any own-built state machine that mirrors a game panel (own offer objects, own selection lists, own confirm logic).
- Flag `Eremite.Tools.Runtime` debug commands used outside `src/Dev`.

### 2. Read live

- Text and state come from the game's panel and models at the moment of speaking. Flag fields that hold game state between frames: cached labels, cached lists of slots, cached amounts. Holding a reference to a live Unity object is fine when its liveness is checked.
- A screen's `Build` declares its content fresh on every render. Flag retained trees, rebuild bookkeeping and dirty flags.
- Values that change while focused should be `Live` announcement parts, not polling written by hand in a screen.
- Flag anything that caches a resolved string across a possible language change.

### 3. Typed access and reflection

- `Assembly-CSharp` is referenced publicized: private game members are ordinary code. List every use of `System.Reflection`, `AccessTools`, `Traverse` and `GetType("...")` against the game. Each needs a comment saying why typed access was impossible; one without is a finding. Reflection where a typed path exists is a finding.
- Flag string-based lookups of game objects (`GameObject.Find("...")`, `transform.Find` by name) where the view class has a typed field.
- Harmony patches: list them all with what they patch and why. Each must use the per-generation Harmony id and be undone in Dispose.

### 4. Localization and speech

- Every string the mod speaks comes from a table under `assets/locale/en/`, through `Loc.T` or `Message.Localized`. Scan for English literals reaching `Tts.Speak`, node labels, screen names and settings labels. Dev routes and log lines are exempt. Text from the game passes through untouched.
- Keys are unique across tables and start with their table's name. Run `python3 tools/strings/loc.py check` and report its result: keys used in code but missing, and keys no longer used.
- Flag a sentence glued from separate strings with `+` or interpolation: a translation cannot reorder it. A sentence is one string with {variables}. A plain list of facts is joined with commas (`Spoken.Join`).
- Role words and positions come from the control type and the announcer, so the settings govern them. Flag screens that add "button", "3 of 10" or similar by hand.
- Moving focus interrupts; events queue. Flag `interrupt: true` outside focus moves and rapid adjustments.
- All speech goes through `Tts`. Flag direct calls into the speech backends.

### 5. Reload safety

- Everything the module hooks is undone in `ModuleMain.Dispose`: Harmony patches, subscriptions to game observables and events, GameObjects and components, the game's input state, native handles, dev routes, static registries. For each `Subscribe`, `+=`, `AddListener`, `AddComponent`, `new GameObject` and `Patch` in `src/`, find its removal.
- Listeners added to game controls (`onClick.AddListener`, `OnClick.Subscribe`) are a finding in a screen at all: a screen presses and reads, it does not hook.
- Nothing module-shaped is kept by the host. The host stays tiny: entry, tick, loader, dev server core.

### 6. Input

- Every user-facing key is a registered, rebindable action in a category (Global, UI, Settlement, WorldMap, Placement). Flag direct `Keyboard.current` polling outside the binding layer, key capture and the typed-text source.
- `UnityEngine.Input` throws in this game. Any use is a bug.
- While a mod screen has the keyboard the game's own hotkeys must not fire: check that new game keys a screen lets through are named in its allow list and nowhere else.
- The same keys in every menu, as the end state lists them. Flag a screen that gives Enter, Space, Backspace, Plus, Minus, Tab or Escape a meaning of its own.

### 7. Structure

- Each area keeps to its own folder under `src/Screens`, its own string table and its own registration file. Flag screens registered from the wrong place and strings in the wrong table.
- Shared code (`src/UI`, `src/UI/Graph`, node factories, tooltips) is not copied into areas. Flag near-duplicates of shared helpers.
- `src/UI/Graph` uses only the base class library, so its unit tests build without the game. Flag any Unity or game reference there.
- Dev code is inside `#if DEBUG`. A Release build must contain no dev server.

### 8. Abstractions, reuse and complexity

- Patterns repeated in three or more files that should be one helper. Base classes or interfaces with a single implementation. Layers that add nothing.
- Similar screens solving the same problem in different ways; older files that never moved to a newer shared pattern.
- Files over about 300 lines and methods over about 50: should they be split?
- Methods nested three levels deep, or mixing game access, error handling and speech in one block.

### 9. Coverage and debt

- List the game's popups and panels (the `Popup` subclasses and HUD views in the decompile) and say which have their own screen, which fall to the fallback screen, and which are missing.
- Per-frame cost: scene scans (`FindObjectsOfType`) or allocations in `Tick`, `OnUpdate` or `Build` paths that run every frame.
- `dotnet build` must give no warnings from the mod's own code, with nothing suppressed by pragma. `dotnet test` must pass.
- TODO comments, commented-out code, leftover temporary logging.

## Output

Plain lists, no tables.

Start with a summary: the number of critical issues (a broken rule from checks 1 to 6, or a bug waiting to happen), improvements, and notes.

Then the findings, most severe first. For each:

- Area: which check it falls under.
- Files: path and line.
- What: the issue.
- Why it matters.
- Suggestion: a concrete change.
