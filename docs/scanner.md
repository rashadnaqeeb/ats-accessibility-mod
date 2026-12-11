# The scanner

Finds things on the settlement map and the world map. It is the scanner of the Civ V mod (`../civ-v/Civ-V-Access`), ported, with one core for both maps. Code: `src/Map/Scanner/`. Strings: `assets/locale/en/scanner.json`. Tests: `tests/Scanner*Tests.cs`.

## For the player

Everything findable is in four levels:

- Category: Buildings, Resources, Glades and so on.
- Subcategory: a part of a category. The first is always "All".
- Item: all things with one name, such as every Woodcutters' Camp.
- Instance: one of them. Instances are in order of distance, nearest first.

Each landing says the name, the distance and direction from the cursor, and which one of how many: "Woodcutters' Camp. 3 e, 5 n. 1 of 2". Changing category or subcategory says its name first. An empty list says "empty".

The scanner does not move the cursor unless asked. It looks at the game again on every key, and checks that a thing is still there each time it lands on one.

When the thing the scanner was on is gone (a tree was cut), Home and End say "no longer there", and the next step goes on from the place it had in the list. A thing that only left the list (a site that was finished, a building whose problem cleared) is still reached by Home and End, when its backend implements `IScanStillThere`; the next step goes on from its place all the same.

Two things to know about the order:

- Changing category or subcategory sorts the list from where the cursor is. Stepping through items and instances keeps that order, even if the cursor has moved since, so the scanner never jumps off the thing it is on. The direction spoken is always from the cursor as it is now. To sort again from the cursor, change category or subcategory.
- A search result is a fixed list until the next search or category change.

### Keys, on both maps

- Ctrl+Page Down and Ctrl+Page Up: next and previous category. Empty categories are skipped.
- Shift+Page Down and Shift+Page Up: next and previous subcategory.
- Page Down and Page Up: next and previous item.
- Alt+Page Down and Alt+Page Up: next and previous instance of the item.
- Home: move the cursor to the entry. Says what the cursor reads there, or "here".
- Backspace: put the cursor back where it was before the jump. With the cursor following the scanner (the auto-move setting), that is where the cursor was before the walk began.
- End: distance and direction from the cursor to the entry.
- Alt+I: quick info on the entry, without moving the cursor. Shift+Alt+I opens its details.
- Ctrl+F: search. Type a name, Enter. The matches become a category "Search results", whose subcategories are the categories the matches came from. Changing category leaves the search. Enter with nothing typed cancels.

### Distance and direction

- Settlement: steps east or west, then north or south: "3 e, 5 n". East is the way the Right arrow moves, north the way Up moves.
- World map: steps along the two hex directions that span the way, clockwise from north: "2 n, 3 ne". The geometry is the map core's `HexGeometry`; the scanner has none of its own for hexes.
- Distance is counted in cursor steps.

### Settlement categories

- Buildings: every finished building. Subcategories are the game's own build menu categories. A road or a field is one item with many instances.
- Construction Sites.
- Needs Attention: buildings that show a problem icon. Subcategories: no workers, idle, paused, no fuel, missing goods, no builders, no hearth in range, no farm fields, low rainwater, blight, event not started (only while a threat of it counts down), and the Giant Fluffbeak unhappy or full. An entry is the building and its problem, in the words of the icon's own tooltip where it has one ("Stonecutters' Camp, No gathering nodes"). In All a building with several problems is one entry naming them all; under each problem it has its own (`ScanEntry.SubcategoryOnly`).
- Resources: trees and plants, small deposits, large deposits, ore and springs, fertile soil. Fertile soil is listed as patches with their size, not tile by tile.
- Glades: the glades still under fog, by danger (small, dangerous, forbidden), and what effects reveal or point at inside them. A glade's name is followed by its contents (with glade information) and by how many trees deep it lies. Further subcategories: the markers effects reveal, relics the game highlights, reward chases, and on a sealed forest, until the seal is found, the glades the guideposts point at. No building or resource under fog is ever listed.
- Glade Events and Ruins: by the game's own kinds.

### World map categories

- Settlements: the capital and this cycle's towns.
- Biomes: every revealed hex a settlement could stand on, one item per biome. Subcategories: can embark now, cannot. A hex the player cannot embark on says why after the biome ("Royal Woodlands, out of reach"), as the cursor does.
- World Events.
- Modifiers: positive and negative.
- Seals. The game shows these through the fog, so the scanner does too.
- Points of Interest: the markers under the fog. The game does not say whether one is an event or a modifier, and neither does the scanner.

### Custom categories

A custom category collects parts of other categories under one name, and comes first in the category cycle. Each part is a subcategory of it.

- The editor is in the mod menu: Settings, Scanner, "Custom scanner categories, settlement" and "Custom scanner categories, world map". Each map has its own.
- "Add category" makes one and opens its editor.
- In the editor: the name; keywords; then one group per category, with a toggle for the whole category and one per subcategory; Delete.
- A keyword is a subcategory holding every entry whose name matches it, by the same matching as the search.
- There can be any number. They are reached by stepping categories (Ctrl+Page Down) like any other, and come first, in order of name.

### Settings

All off by default. Under "Scanner" in the mod settings:

- Move the cursor to each scanner entry.
- Scanner reads coordinates: adds the entry's coordinates before the count.
- Scanner uses one compass direction: "8 ne" in place of "3 e, 5 n". End always gives the steps.
- Scanner plays a direction beep: a short tone on each landing. Left or right is the pan, higher or lower the pitch, further is quieter.
- Distance at which the beep fades out.

"Long compass directions" ("3 east" in place of "3 e") is a map setting and applies here too.

## For the code

### The parts

- `Core/`: no Unity and no game types. `ScanNav` (the navigator, one method per key, each answers the line to speak), `ScanSnap` (builds the sorted list), `ScanSearch`, `ScanFavorites` (custom categories), `SquareGeometry`, and the interfaces in `ScanTypes.cs`. The test project compiles this folder. Anything added here must stay free of game types.
- `MapScanner`: one per map, `Scanners.Settlement` and `Scanners.World`. Holds the navigator, registers the keys, speaks.
- `Settlement/` and `World/`: the taxonomy and the backends of each map.
- `ScanPromptScreen`: a line of typed text for the mod itself (the search, a name, a text setting). It stands the mod's keys down and reads the keyboard itself, with a caret, speaking as `TextEntry` does. `ScanCustomScreens`: the editor.
- `ScannerSettings`, `ScanBeep`, `ScanPrefsStore`.

### Add a backend

A backend is a class that finds one kind of thing.

1. Implement `IScanBackend`:
   - `Scan()` returns a fresh `ScanEntry` for each thing, read from the live game. It runs on every scanner key, so keep it cheap and keep nothing between calls. A string put together with `Loc.T` and values is not cheap: when many things share one, make it once per scan.
   - `Validate(entry, cursor)` says whether the thing is still there. It may update `entry.Position`.
   - `FormatName(entry)` is the name as spoken now.
2. Fill each entry:
   - `Position`: `SettlementScan.Pos(field)` or `WorldScanner.Pos(cube)`.
   - `NearestTo`, for a thing that covers several tiles (a glade): `SettlementScan.NearestOf(tiles)`. The list is sorted by it, so the order holds while the cursor moves. `Validate` then puts the entry on the tile nearest the cursor.
   - `Category` and `Subcategory`: keys of the map's taxonomy. `ScanTaxonomy.All` for a thing in no named subcategory.
   - `ItemName`: the spoken name, in the player's language. Text from the game is passed through. Same name, same item.
   - `Key`: the same string for the same thing on every scan, different for different things. It is how the scanner stays on a thing while the list changes.
   - `Data`: your own handle, such as the game object.
3. Add it to `CreateBackends` of `SettlementScanner` or `WorldScanner`.
4. Skip what the player cannot see. On the settlement that is every tile in `SettlementScan.Fog`.
5. Details: Alt+I says the quick info of the entry's tile or hex, and Shift+Alt+I opens its details.

### Add a category

1. Add a `ScanCategoryDef` in `BuildTaxonomy` of `SettlementScanner` or `WorldScanner`, with a `.Sub(key, label)` for each subcategory. The order there is the spoken order.
2. A label is `ScanLabel.Key` (a key of the string table) or `ScanLabel.Live` (text the game supplies, read when spoken).
3. `BuildTaxonomy` also runs in the mod menu with no map loaded (the custom category editor), so read only what exists everywhere, such as `MB.Settings`.
4. Category and subcategory keys are saved in the players' custom categories: do not rename them.

### Jump the cursor from another tool

`Scanners.Settlement.JumpCursor(SettlementScan.Pos(tile))` moves the cursor, reads the tile, and remembers where the cursor was, so the scanner's Backspace brings it back. Bookmarks and the event jump use it.

### Rules

- Every scanner line answers a key, so it interrupts.
- The scanner speaks only the mod's words from `scanner.json` and the game's own names.
- Nothing is hooked or patched. The beep's audio source is destroyed in Dispose.
