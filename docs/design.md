# Design

Why the mod is the way it is. The rules in `CLAUDE.md` come from here. Most of this was decided by the owner. Change it only with them.

## The central rule: press the game's buttons

A screen reads and presses the game's live controls. It does not rebuild what they do.

- Press: send the live control a real pointer click. The game's sounds, refusals and tutorial locks come along.
- Set: change toggles, sliders, dropdowns and text fields through the Unity control, which fires the game's own listeners.
- Read: take state from the panel and the models it holds, at the moment of speaking.

For example, a trade is made by setting the trader panel's own amounts and pressing its Confirm button. The mod builds no offer of its own.

A service is called directly only where the player has no button to press: building placement, moving, roads, tree marking, the map cursor, and map shortcuts that work with no panel open. Each such call names the game's own handler it follows.

The other exceptions, each commented where it is made:

- The map's worker keys do the same job inside a building's panel. One key has one path: a right click on a worker's slot removes every worker unless Shift is masked, and no single click adds a worker of a chosen species.
- A window that shows whatever the focus is on calls the view's own handler as the focus moves: the picked recipe in the recipes window, the good in the trends window, the entry in the encyclopedia. A click there would sound on every arrow key.
- The recipes window empties the game's search through the search bar's own method, which is all its clear button does. It also keeps the game on its first category, All, through the category's handler: the mod groups the goods by category itself and shows no category buttons.
- The ring of alternative goods has nothing to click, so its own click handler is run (see `docs/screens.md`).
- A trade offer's amount is set on the trader panel itself, in the mod's own steps. The trade is still the panel's Confirm button.

## Coverage

- Every popup a player meets has a screen. Popups that share a shape share one generic screen. The rest are a few lines each.
- There is no catch-all reader. A popup nothing covers is not read, and the game keeps its own keys there.
- After a game update, look for new subclasses of `Popup`, `PreviewPanel` and `Tooltip`, and new HUD views.
- `ResolvePopup` needs no screen: the game never opens it.

## Keys

- The same keys in every menu. `src/Input/CoreInput.cs` has them.
- No Plus and Minus keys. Left and Right change a value. A value Left and Right change never sits in a table, where they move between columns. A switch, which takes Enter, may: the favouring switches in the HUD's species table.
- Space reads details, Enter acts. A window has no keys of its own. The one exception is a building's panel (`InputCategory.BuildingPanel`), which takes keys the map already has: Comma and Period for the previous and next building, and the brackets for workers.
- The map has the keyboard by default. Tab enters the HUD.
- World map: six keys for six directions, since its hexes are flat-topped. No arrow keys.
- Brackets are for workers. Minus and Equals are for priority. Digits are for bookmarks and speed.
- The building shortcuts in the game's options stay blocked while the mod has the keyboard.

## Speech

- Terse. Role words and positions are on by default, and each can be turned off.
- Only the answer to a key press interrupts. Everything the game starts queues.
- One voice for everything. Events have no voice of their own.
- A line that opens another thing's details has no cue.

## Events

- Every event has a switch.
- "Construction complete" is only for what builders finish. The game also reports a glade's contents as finished buildings.
- Opening a glade says what it holds. Roads, fences and decorations are left out.
- No "new good discovered".
- What a popup says is not also announced.

## Sounds

Screens play no game sounds, because the pressed controls do. The mod plays one itself in three cases: map tools with no control to press, the mod's own windows, which open and close with the game's popup sounds, and a move of the focus, which plays the game's hover sound, or its marking sound when the move wraps round a list. The scanner's beep is the mod's own.

## Other models

The framework comes from the Wrath of the Righteous mod (`wotr-access`). The scanner and the hex directions come from the Civ V mod.

## Decided against

- A key that jumps to the nearest spot where a building fits.
- D while placing on a blocked tile.
- Directions to tell buildings of the same name apart.
- Another order in the trader's amount box.
- Starting the species ring on a species with free workers.
- Moving focus to the map after a pick from "Waiting for you".

## Known gaps

Left out until someone misses them:

- Workers listed by profession and species.
- Needs that several species share.
- Tracked deeds inside a settlement.
- A key for removing one woodcutter.
- Deactivating a building from any part of its panel.
- The Twitch chat game's factions.
