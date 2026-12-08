# Rewrite: the end state

What ATS Accessibility looks like when the rewrite is finished. Model: `../wotr-access`. Status: approved, being built.

## The central rule: press the game's buttons

Every screen reads and presses the game's live controls. It does not rebuild what those controls do.

- Press: send the live control a real pointer click (left or right) through Unity's event system. One helper covers the game's `Button`, `ButtonAdv` and `MultiButton`, so its sounds, failed-click sounds and tutorial locks come along. Check `interactable` / `CanInteract` first, so a refusal can be spoken.
- Set: toggles, sliders, dropdowns and text fields are set through the Unity control, which fires the game's own listeners.
- Read: take state from the panel's own slots and the typed models they hold, live, at the moment of speaking. Cache nothing.
- Typed access, checked by the compiler: `Assembly-CSharp` is referenced with `Publicize="true"` (BepInEx.AssemblyPublicizer), so `popup.slots` or `GameMB.NewcomersService` is ordinary code. A game update that renames something becomes a build error, not silence.
- Call a service directly only where the player has no button to press: building placement, moving, roads, tree marking, the map cursor, and map shortcuts that work with no panel open.
- Real reflection is a last resort. Each use gets a comment saying why.

Example, trading. Today the mod builds its own offer objects and completes the trade through the service. In the end state it sets the trader panel's own amounts and presses its Confirm button.

Example, newcomers. Today: find the service by reflection, call PickGroup, hide the popup. End state: list `popup.slots`, press `slot.button`.

## Structure

BepInEx 5 stays as the loader.

- Host (`ATSAccessibility.dll`): the plugin entry, the per-frame tick, the module loader, the dev server socket. Changing it needs a game restart, so it stays tiny.
- Module (`ATSAccessibility.Module.dll`): everything else. Loaded from bytes, hot-reloadable.

Module folders, as in WOTR:

- `UI/Graph`: KeyGraph, GraphBuilder, GraphAnnouncer, ControlId. Copied nearly unchanged, with their tests.
- `UI`: GraphNavigator, GraphSheet (tables), type-ahead, and the node factories for this game's controls.
- `Screens`: Screen, ScreenManager and one class per game screen. Each declares its contents fresh from the live game on every render.
- `UI/Tooltips`: one renderer per kind of thing (see Tooltips).
- `Input`: named, rebindable actions in categories (Global, UI, Settlement, WorldMap, Placement).
- `Speech`, `Localization`, `Settings`, `Events`, `Buffers`: WOTR's layers.
- `Map`: tile cursor, hex cursor, scanner, placement, marking, bookmarks, range guide.
- `Dev`: dev routes, debug builds only.

Deleted: `Reflection/` (about 45,000 of the mod's 88,600 lines), MenuBase, KeyboardManager, PopupRouter, every Overlay, Navigator and Panel class, UINavigator, HelpCollector, validate-reflection.ps1.

Not copied from WOTR: sonar, wall tones, room maps, positional audio, party and combat code, the Owlcat loader.

## The interface

### Same keys in every menu

- Up and Down: move through a list, or rows of a table.
- Left and Right: change the number or slider under focus, as in WOTR; this takes priority over moving. Otherwise: columns of a table; expand, collapse and move in and out of a tree. Shift+Left and Shift+Right are a large step. Ctrl+Left and Ctrl+Right are the game's step of five where it has one.
- Tab and Shift+Tab: next and previous part of the screen.
- Enter: press (the left click). Also flips toggles.
- Backspace: the right click, where the game has one.
- Space or F1: read the details (tooltip).
- Home and End: first and last. Letters: type-ahead. Escape: back.

Focus follows the thing, not its position. If the game changes a list under you, you stay on the same item, or land on its neighbour and hear it. A value that changes while you are on it is spoken.

### Tooltips replace the special keys

Space opens the details of whatever is focused, as lines to arrow through. A line naming another thing (a good in a recipe, a building in an effect) opens that thing's details with Space again; Escape goes back one.

Renderers: good, building, recipe, effect or perk, species, need, order, glade event, modifier, trader, plain text. They work everywhere the thing appears, including the map and scanner. This retires Alt+I, Alt+M, Shift+W in blueprint picks, and S in order picks.

### Settlement

The map has the keyboard by default. Tab enters the HUD; Tab past the end or Escape returns to the map. HUD stops, in order:

1. Build: categories and buildings. Type-ahead is on here, so Tab, type a name, Enter still works as today.
2. Waiting for you: blueprints, cornerstones, newcomers, orders to pick, other rewards. Absent when empty. Replaces F3.
3. Status: reputation, impatience, hostility, season and time, modifiers.
4. Species: a table of resolve, population, free workers and housing.
5. Goods: a tree by category, with amounts and trends.
6. Windows: orders, trader, trade routes, recipes, consumption, payments, trends, encyclopedia. Replaces F2.

Unfocused, the map keys stay as they are now: arrows, speed, pause, bookmarks, worker keys, D, E, and the S, V, T and O quick readouts. The exception is the scanner.

The scanner is the Civ V mod's scanner system, taken in completely (its model, keys, announcements, settings, search, favourites, snapping and beeps), on both maps. It replaces the old mod's scanner.

### Building panels

One screen over the game's BuildingPanel, with sections shared by every building type. Each section is a Tab stop, present only when the game shows it: status, workers, recipes, storage, rainpunk, upgrades, effects. Special buildings (hearth, port, glade event, storage, shrine, institution, poro, fishing hut) add their own sections.

Recipes are a list. Each recipe is one line: Enter turns it on or off, Right expands it into its own lines (priority, limit, ingredients). Left and Right change the number under focus. No value that can be changed sits in a table, because Left and Right would be trapped there; every such value gets a line of its own.

### World map

Same shape: the hex cursor has the keyboard, Tab enters the HUD (cycle, seals, currencies, tutorials, windows). Hex handling comes from the Civ V mod: six hex keys and its distance and direction phrasing. The arrow keys do not move the hex cursor. This game's hexes are flat-topped on screen (measured), so the keys are Q north-west, W north, E north-east, Z south-west, X south, C south-east. The field panel, embark screen, capital and upgrades are ordinary screens.

### Coverage

The game has 66 popup classes; the current mod has dedicated routes for about 30. End state:

- Every popup a player meets is covered, including the ones now read by the generic navigator (options, game menu, confirmation, resolve, trader assault, modifier pick, seasonal effects pick, custom game layouts, ironman contract and result, world event rewards) and the rare ones.
- Covered the way WOTR covers its windows. Popups that share a shape get one generic screen for the family, as WOTR's message modal covers every message box. The rest get a screen of a few lines built from the shared base class and node factories. A popup does not need a long hand-written screen.
- There is no catch-all reader that scrapes whatever UI is on screen, as the old mod's UINavigator did. A popup nothing covers is not read, and the game keeps its own keys there.

## Speech

- WOTR's speech layer: Loadstar over Prism, voice choice and settings, SAPI, F9 to reset to the screen reader.
- Prism 0.18.4 or later. The repo vendors 0.18.2, which lacks the backend Sommelier uses in CrossOver; the local install already runs 0.18.4.
- If Loadstar misbehaves under Wine, the same facade runs over plain Prism.
- WOTR's interrupt model: only speech that answers something the player just did (moving focus or a cursor, the result of a key) interrupts. Everything else queues: events, alerts, live value changes, screens the game opens by itself.
- Role words and "3 of 10" are on by default (owner, 2026-12-08). Both are settings, as in WOTR.

## Events and history

Game events go through one dispatcher with a setting per event, replacing the announcement config entries. Every spoken event also goes to a history buffer with its map location, so jumping to it still works.

Opening a glade says what it revealed, as the Civ V mod does for new tiles: the glade, its events and ruins, then deposits and the rest with counts, in one queued line. Each thing is called by the game's own localised name, with correct plurals per language. The old "new good discovered" announcement is gone (owner's decision).

## Settings and help

Ctrl+M opens the mod menu: settings, key rebinding, help. Settings start fresh; old config is not imported. The question mark (Shift+Slash) lists the keys live right now, generated from the registered actions, so it cannot drift.

## Languages

The mod speaks every language the game supports: English and 17 translations (owner's decision). The old mod's 10 survive; Italian, Korean, Japanese, Czech, Ukrainian (`ua`), Hungarian and Turkish are new. WOTR's JSON tables and named variables replace the .properties files. A script converts each string that is still used, in every language, as its screen is ported. English is the fallback. The string and translation checks are ported too.

## Dev tooling

- Build natively on the Mac with `dotnet build` against the Steam copy CrossOver runs. The VM is an occasional check on real Windows.
- Dev server, debug builds only, loopback: eval, speech, gui, input, reload, module, screenshot, health, and load a save.
- Added from the sibling mods: mute (so testing never talks over the screen reader), wait, log, and a reload that checks the new build before stopping the old one, so a bad build never leaves the game silent.
- Graph unit tests run on the Mac without the game.
- WOTR's `audit` command, with "press the game's buttons" as its first check.

## Proven and unproven

Proven: a probe using publicized types (PopupsService.activePopups, NewcomersPopup.slots, GameMB services, BuildingPanel.currentBuilding) compiles on the Mac against the installed game.

To prove in the first stage, in CrossOver:

- Mono allows the private member access at run time.
- Synthetic clicks work on all three button kinds.
- `UnityEngine.Input` key polling works. Neither the game nor the current mod polls keys that way. Fallback: the new Input System.
- Loadstar speaks through Sommelier.
- The dev server is reachable from the Mac.

## Decisions from the owner

- Terse speech by default: yes.
- Space reads details in menus, Enter toggles: yes.
- Clean break: the old code leaves the build on day one. The game may be unplayable with the mod until the rewrite is complete. No release before then.
- CrossOver is the main test target.
- Reflection is fine where the game forces it.
- No catch-all reader. Popups are covered by generic handling for families, or by very short screens.
- Hex handling and the whole scanner system come from the Civ V mod. No arrow keys on the world map.
- No Plus and Minus keys. Left and Right adjust, as in WOTR. Recipes are an expanding list, not a table.

The work is split up in `rewrite-plan.md`.
