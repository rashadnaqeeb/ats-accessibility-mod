# ATS Accessibility

A screen reader mod for Against the Storm. It speaks the whole game and lets you play it with the keyboard.

**The game and its DLCs are fully playable with this mod.**

New to the game? Read `tutorial.html`, which comes with the mod. It walks you through the first tutorial mission and teaches each key when you need it.

Lost in the game? Press the question mark. It lists the keys that work at that moment.

## Installing

### With Loadstone

[Loadstone](https://github.com/bradjrenshaw/loadstone) is an accessible mod manager, and the easiest way to install.

1. Download `Loadstone.exe` from [its latest release](https://github.com/bradjrenshaw/loadstone/releases/latest) and run it.
2. Choose ATS Accessibility in the list of mods and press Install. Loadstone finds a Steam copy of the game by itself. For GOG, Epic or a demo, browse to the game folder.
3. Press Launch in Loadstone, or start the game the way you usually do.

To update, open Loadstone and press Update on the mod's page. This also works if you installed the mod by hand. The same page uninstalls the mod.

### By hand

1. Quit the game.
2. Find the game folder. In Steam, open the game's menu and choose Manage, then Browse local files. It is usually `C:\Program Files (x86)\Steam\steamapps\common\Against the Storm`.
3. If you have an older version of the mod, delete the folder `BepInEx\plugins\ATSAccessibility`. If the game folder holds `tutorial.md` or `nvdaControllerClient64.dll`, delete those too.
4. Extract the release zip straight into the game folder.
5. Start the game.

To uninstall, delete the `BepInEx` folder, `winhttp.dll`, `doorstop_config.ini` and `.doorstop_version` from the game folder. If you use other BepInEx mods, delete only `BepInEx\plugins\ATSAccessibility`.

### What you need

- Windows, or a Mac with CrossOver (next section).
- Against the Storm from Steam. GOG, Epic and demo copies should work but are not tested.
- A screen reader. Without one, the mod uses a Windows voice.

### On a Mac, with CrossOver

The Windows game runs on an Apple Silicon Mac and speaks through your Mac's screen reader. You need the paid version of CrossOver, [NotProton](https://github.com/NotProtonNot/NotProton), and [Sommelier](https://github.com/rashadnaqeeb/sommelier), whose page explains how to install them.

1. In Steam, set Against the Storm to run with NotProton, and start it once.
2. Install this mod by hand, as above. The game folder is the one Steam opens with Browse local files.
3. In Sommelier, select the game, choose Details, then Set Up.

Set the game up in Sommelier again after each update of the mod.

## Keys in every menu

These work the same in every menu, window and panel.

- Tab and Shift+Tab: next and previous part of the screen.
- Up and Down: move through a list. Past the end you go round to the other end, with a sound. A setting turns that off.
- Right and Left: open and close a group, or move along the columns of a table.
- Left and Right on a number or slider: change it. Shift makes a large step. Ctrl steps by five where the game can. On a priority for building or gathering, Shift changes every one of that kind instead.
- Enter: press a button, flip a switch, pick a choice. Some buttons must be held: keep Enter down. In a window with only one thing to press, Enter works from any line. On a question with Yes and No, it answers Yes, except where that deletes a profile's progress. With nothing to press, it closes the window.
- Backspace: the game's right click, where it has one. For example, it takes a worker out of a slot.
- Space or Shift+I: read the details of what you are on.
- F2: hear what it looks like.
- Home and End: first and last item.
- Ctrl+Up and Ctrl+Down: jump between the headings of a list.
- Escape: back, or close.

### Details

Space opens the details as a list of lines. Many lines name another thing, such as a good in a recipe or a building in an effect. Press Space on such a line to read that thing too. Escape goes back one step. A link to a page you already opened on the way goes back to that page.

This works for goods, buildings, recipes, effects, species, orders, glade events, traders and more, wherever they appear.

### Descriptions

F2 describes what something looks like, such as a building, villager, good, cornerstone, forest mystery, trader or world event. In the main menu it describes the background. It works in every menu and on both maps. A standing building is described as it looks at that moment: upgraded, at work, in the storm or half built. On a line with no look of its own, F2 describes what the window is about, or the character shown in it. The descriptions are only in English so far.

### Finding by typing

Type a name to jump to it, within the part of the screen you are in. You can type the starts of words: "wo ca" finds Woodcutters' Camp. Pressing one letter again goes to the next match.

Right after typing, Up and Down move through the matches, Backspace removes a letter, and Escape ends the search. Two seconds later the search is over and these keys do their usual work. Space adds a space only within a third of a second of a letter; after that it reads the details. Shift+I always reads the details.

### Text fields

Enter starts typing. Enter again keeps the text, Escape restores the old text. In a field with several lines, Escape finishes and keeps the text.

## Keys that work everywhere

- Question mark: list the keys that work right now. Again, or Escape, closes the list.
- Ctrl+M: the mod menu, with settings, key bindings and help.
- F9: go back to your screen reader, at full volume, if you chose a voice you cannot hear.
- F1: repeat the tutorial's current instruction.
- Alt+Up and Alt+Down: previous and next event in the history.

## Settlement

The map has the keyboard at first. Tab leaves the map for the parts of the screen around it, called the HUD here. Escape, or Tab past the last part, returns to the map. Escape on the map opens the game menu. In a settlement, Tab in the game menu reaches the deeds you track, with their progress.

### Moving around the map

- Arrows: move the cursor one tile. Each step plays a short sound for what is on the tile, or for the ground, and so does every other move of the cursor, such as a jump, a bookmark or the scanner. A building with blight cysts also plays the blight sound. Over an unexplored glade you hear mist, lower for a dangerous glade and lower again for a forbidden one, when the game tells you its danger. You can turn the sounds off or change their volume in the mod menu, under Settings, Map.
- Ctrl+arrows: skip to the next different tile, and say how many tiles that was.
- I: quick info on what is on the tile, such as construction progress, a building's problems, or the charges left in a resource.
- Shift+I: its full details.
- F2: what it looks like. On empty ground, what the land looks like in this season.
- Enter: open what is on the tile. On a tree, start marking trees.
- K: your coordinates. The Ancient Hearth is 0, 0. You hear them with every tile too, which you can turn off in the mod menu, under Settings, Map.
- H: go to the Ancient Hearth. Alt+H: hear the way to it.

### Time

- Space: pause or resume.
- 1, 2, 3 and 4, also on the numpad: normal speed, 1.5 times, 2 times, 3 times.
- Alt+Space: pause or resume from inside any menu.

### Quick readouts

- S: reputation, impatience and hostility.
- V: a species' population, free workers and resolve. Press again for the next species.
- T: season, time left in it, and year.
- O: the orders you track, with progress.

Hold Alt with S, V, T or O to hear the same inside a menu.

### The HUD

Press Tab to go through its parts. A part with nothing in it is skipped.

1. Waiting: blueprints, cornerstones, newcomers, orders to pick or deliver, trade routes to collect, a trader in the village, a pick at the Forsaken Altar.
2. Build: the buildings you can build, with their cost. Right opens a category, or type a building's name from anywhere in Build. Enter places it.
3. Status: reputation, impatience, hostility, season, difficulty, corruption, rainwater, woodcutters and alerts. Then lists that Right opens: forest mysteries, the biome's land, effects, and cornerstones and perks.
4. Species: a row for each species. Right goes along it: resolve, villagers with any free housing, favoring, which Enter switches, then each need with how many have it met. After the species, the Shared needs row has the needs two or more species have, and a last line has the totals for all species.
5. Goods: what is in storage, by category, and whether it is rising or falling. Type a good's name to find it. Enter on a good opens its recipes.
6. Game screens: orders, recipes, trade routes, consumption, payments and trends. Then when the next blueprints, cornerstones, newcomers, trader and altar charge come. Each moves to Waiting once it needs you.

On an alert, Enter goes to what it is about, and Backspace dismisses it.

Be careful with Woodcutters in Status: Enter removes every woodcutter, Backspace adds one.

Shortcuts, from the map and from anywhere in the HUD:

- Shift+S: Status.
- Shift+V: Species.
- Shift+G: Goods.
- Shift+O: the orders window.
- Shift+R: the recipes window.
- Shift+T: the trends window.
- Shift+C: the consumption window.

### Placing a building

Choose a building in Build, or press C on one you already have. Then:

- Arrows: move. Each tile starts with what is in the way, if anything is. You hold the building by its south-west corner, so it extends east and north of the cursor.
- R: rotate.
- F: mirror.
- D: what the building would reach from here.
- Space: place it, and keep placing more.
- Enter: place it and finish.
- Escape: stop placing.

### The building under the cursor

- Enter: open its panel.
- M: move it. Arrows choose the place, Space or Enter puts it down, Escape cancels. If moving costs goods, press twice to confirm.
- R and F: rotate and mirror it where it stands.
- C: place another one, turned the same way.
- Ctrl+D: deactivate or activate it.
- Shift+Space: destroy it. The game asks first. This also removes gathering nodes, fishing ponds and geysers.
- E: where its entrance is.
- D: what it reaches. Gathering camps name the resources in range, production buildings their suppliers and the nearest warehouse, houses their hearth. On a tree, node, pond or fertile soil, D says which of your buildings reach it.
- B: Blightrot Cysts here, or the way to the nearest ones, with the total and the predicted corruption.
- P: Rain Engines here, or the way to the nearest running ones.
- Ctrl+P: stop the engines here.

### Workers

- W: who works in the building under the cursor, and which species are good at it.
- Right bracket and Left bracket: choose a species, and hear how many are free and what they are good at here.
- Shift+Right bracket: add a worker of that species.
- Shift+Left bracket: remove a worker.
- Period and Comma: go to the next and previous building that takes workers. Glade events are included once you have started them.
- Shift+Period and Shift+Comma: choose which buildings those keys visit: all, gathering, production, service or events.

### Priority

On a construction site, a gathering node or a fishing pond:

- Equals and Minus: raise and lower its priority, from -5 to 5. The numpad's plus and minus do the same.
- With Ctrl: straight to the highest or lowest.
- With Shift: change every one of that kind.
- With Ctrl and Shift: every one of that kind, to the highest or lowest.

On keyboards where Shift+Minus types a question mark, such as German ones, that key opens the key list instead. Use Shift with the numpad's minus.

### Marking trees

Woodcutters cut marked trees first.

- X: mark or unmark the tree under the cursor.
- Enter on a tree: choose several. Starting on a marked tree unmarks instead.

While choosing:

- Space: the first time, the corner of a rectangle. The second time, the opposite corner. After that, Space adds or removes single trees.
- Tab: switch between rectangle and single trees.
- C: when unmarking, select every marked tree.
- Enter: apply. With only the first corner set, it uses the cursor as the opposite corner. If that would open a glade, the mod warns you, and Enter again confirms.
- Escape: cancel.

A woodcutters' camp also has a part called Mode. There you choose whether it avoids glades or cuts only marked trees.

### Bookmarks

Bookmarks work on both maps, and each map has its own ten. The settlement map's are cleared when you start a new settlement. The world map's stay until the cycle ends and the map changes.

- Ctrl with 0 to 9: set a bookmark.
- Shift with 0 to 9: go to it.
- Alt with 0 to 9: hear the way to it.

## The scanner

The scanner finds things on the settlement map and on the world map. Things are sorted into categories, subcategories, items and instances. An item is everything with one name, such as all Clay nodes. An instance is one of them, nearest first.

- Ctrl+Page Down and Ctrl+Page Up: category.
- Shift+Page Down and Shift+Page Up: subcategory.
- Page Down and Page Up: item.
- Alt+Page Down and Alt+Page Up: instance.
- Home: move the cursor there.
- Backspace: put the cursor back where it was. This also works after H, a bookmark or an event jump.
- End: distance and direction.
- Alt+I: quick info, without moving. Alt+Shift+I: full details.
- Alt+F2: what it looks like.
- Ctrl+F: search by name. Type, then press Enter. The arrows, Home, End, Delete and Ctrl+V work as in any text box. The results are a category of their own until you change category.

"3 e, 5 n" means 3 tiles east and 5 north. A setting gives the words in full.

Settlement categories:

- Buildings, by build menu category.
- Construction Sites.
- Needs Attention: buildings with a problem, such as idle workers, no fuel, missing goods or Blightrot, and glade events nobody has started while their timer runs.
- Resources: trees and plants, small and large gathering nodes, ore and geysers, fertile soil.
- Glades you have not opened, by danger, with how many trees deep they lie. Also places that effects have revealed.
- Glade Events and Ruins.

You can make your own categories in the mod menu, under Settings, Scanner.

## Building panels

Enter on a building opens its panel. Each section is one Tab stop, and only the sections the building has are there.

- The first part: name, description, the Deactivate or Activate button, Move, and Previous and Next building. Comma and Period do the same as those two from anywhere in the panel.
- Construction: progress, materials and priority, until it is built.
- Workers: Enter on an empty slot lets you pick a species, and Shift+Enter on the species fills every slot. Backspace takes a worker out, and Shift+Backspace empties every slot.
- Tabs: production buildings split their panel into tabs. The sections after this one belong to the tab you pick.
- Recipes: each says whether it is on, and what it lacks. Enter turns it on or off. Right opens it: what it makes, its priority, its limit and its ingredients.
- Ingredients and Produced Goods: send ingredients back to the warehouse, or have goods collected.
- Rain Engine, Upgrades, Effects and Statistics, where the building has them.

On a recipe's limit, Left and Right change it by one, with Ctrl by five and with Shift by ten. Enter types a number.

An ingredient with alternatives says how many there are. Enter opens the choice. There, Enter allows or forbids a good, and Right and Left change its priority.

### Hearth

The panel has the fire and how long it lasts, the fuels it may burn, sacrifices, the hearth's level with what the next one needs, and, on tabs of their own, corruption and the Commons services.

On a fuel, Enter allows or forbids it, and Left and Right change its priority. On a sacrifice, Left and Right set its level.

### Glade events

1. Threats: what the event does now, and what comes next and when.
2. Decision: when there are several ways to solve it, each says "not selected" until you pick one with Enter. Right opens it: goods needed, effects while working, and rewards. With only one way, this part is called Requirements.
3. Enter on a needed good with alternatives lets you choose another.
4. Rewards, when they are a part of their own. If there are rewards to choose from, or an Accept rewards line, press Enter on one before you start.
5. Workers. The event needs at least one before it can start.
6. The start button. If something is missing, it says what.

Once started, the panel shows progress, and Cancel, which you hold. When it is solved, workers carry the rewards to the warehouse.

### Strider Port

Set the expedition's level with Left and Right, choose the goods for the strider and the crew, pick a blueprint category if one is asked for, and press the start button. Then assign workers to bring the goods. When the strider is back, the rewards are listed before you claim them.

### Warehouse

Goods, the town's statistics and effects, and in the main warehouse the haulers' priorities and the abilities you brought from the world map. Enter on a good tracks it. Right opens the amount to keep in reserve. In the grid view, that is Backspace.

## Windows

### Orders

Each order reads its objectives and progress. Enter delivers an order that is ready, or picks one for an open slot. Right opens its Tracked switch. Space reads its rewards.

### Blueprints and cornerstones

Enter picks. Space on a blueprint reads its recipes, and whether each is new, better or worse than what you have. Reroll and the other buttons are after Tab.

At the cornerstone limit, the game asks which one to give up: mark it with Enter, then press Confirm.

### Trader

One list: the trader, then Sell, Buy and Perks, how the deal stands, and Trade. Enter on Sell, Buy or Perks opens that part, and Escape goes back.

In Sell and Buy, each good is the amount on offer out of all there is:

- Left and Right: change it by one. Ctrl steps by five, Shift by ten.
- Enter: type an amount. More than there is means all of it.
- Backspace: the game's Auto, which picks the amount that evens out the deal.

Each change says the new amount, both totals, and whether the trader accepts.

You do not get full value for what you sell. Compare the totals, not the single prices.

Open this window from a trading post, or from the trader's line in Game screens. While a trader is in the village, it is also in Waiting. With no trader there, the window says who comes next and when.

### Trade routes

Active routes, offers by town, then the towns. Enter on a finished route collects it. Enter on an offer accepts it, and Right opens its amount.

### Recipes

Every good, and the buildings that make it, in closed groups by category. At the top of the list: list by product or by ingredient, and Show All. The window opens on the goods, or on the good itself when you open it from a building or a good. Right opens a category, and Right on a good its limits, then each recipe. Show All includes buildings you do not have.

### Consumption

Switches for what villagers may eat and use: raw food, each good for everyone, and each species on its own. Goods are in closed groups by category, such as Complex food and Clothing. Raw food comes first: its line switches all of it, and Right opens each food. A species' line switches everything for it, and Right opens its categories.

### Trends

Each good says whether it is rising or falling. Moving onto one picks it; Tab then reaches it: how much is stored, then closed groups for the gains and losses of the last minute and the last 5 minutes, the amount every 10 seconds, where Right on a line shows what changed then, and the amount every minute.

## World map

The world map is made of hexes. The arrow keys do not move on it. Each move of the cursor plays a short sound: storm clouds while a hex is unexplored, stone for the Smoldering City, and elsewhere the trees that grow most in that land.

- Q, W and E: north-west, north, north-east.
- Z, X and C: south-west, south, south-east.
- Numpad 7, 8, 9, 1, 2 and 3: the same directions. Numpad 5 reads the hex you are on.
- Enter: choose the hex, to embark or to open what is there. If you cannot settle there, the mod says why.
- I: read what the hex offers. Shift+I: the same as a page of details.
- F2: what the hex looks like.
- D: whether you can embark here, how far a caravan can go, and the way to your last town.
- K: your coordinates. The Smoldering City is 0, 0. One hex north is 0, 1, and one hex northeast is 1, 0.5.
- H: go to the Smoldering City. Alt+H: hear the way to it.
- T: the cycle.
- S: seals.
- R: Citadel resources.
- L: your level.
- Shift+E: the cycle's summary, where you can end the cycle.

Hold Alt with T, S, R or L to hear the same inside a menu.

The scanner works here too, with settlements, biomes, world events, modifiers, seals and points of interest.

Tab enters the HUD: Royal Resupply when it waits, the cycle, tracked deeds, the cycle's effects, seals, Citadel resources, the tutorials, and Game screens with the Smoldering City, the daily expedition and the training expedition.

### Embarking

Enter on a hex in range opens the embark screen. Tab through it:

1. The tabs Caravans, Summary and Conditions.
2. The page of that tab. On Caravans, Enter picks a caravan.
3. Embark bonuses: the points you have left, then each bonus as a switch.
4. Difficulty, the settlement's name, and Embark.

### The Smoldering City

Upgrades, deeds, your home and the rest are in its first part. In your home, Tab goes from the conversation to the room and its decorations. In Upgrades, Right opens a structure. Enter on an upgrade picks it and moves to Buy, and Enter there buys it.

### Training expedition

One Tab stop per group of settings: difficulty, biome and seed, species, reputation, seasons, forest mysteries, Blightrot, towns, goods, perks, modifiers and saved templates. Embark is last.

## Events

The mod says what happens in the game: seasons, orders, traders, villagers lost, glades opened, buildings finished and more. Events wait their turn and never cut off what is being said.

Opening a glade tells you what is in it. The mod also warns you 30 seconds before a glade event's threat strikes, and before the trader leaves. That is game time, so it passes faster at higher speeds.

- Alt+Up and Alt+Down: step through past events, from anywhere. Stepping starts at the newest one.
- Shift+Home, on the settlement map: move the cursor to where the newest event happened, or the one you chose with Alt+Up and Alt+Down. A new event puts you back at the newest. Backspace returns.

Each event has its own switch in the mod menu, under Settings, Game events. The game's own alerts are chosen in the game's Options, under Alerts.

## Settings

Ctrl+M opens the mod menu from anywhere. Settings are saved at once, in `BepInEx\config\ATSAccessibility\settings.json`.

- Speech: the voice. Automatic uses your screen reader. You can choose another voice, and its rate, pitch and volume where it has them.
- Announcements and Controls: what is said about each control, such as its type ("button") or its position ("3 of 10"). Hint text is the game's explanation of a section, spoken when you enter it.
- Game events: a switch for each event.
- Map: coordinates with every tile, separately for the settlement map and the world map, compass directions in full words, and the footstep sounds and their volume.
- Scanner: move the cursor along, coordinates, one compass direction, a direction beep, and your own categories.
- General: menu wrap, Treeviews suck mode (see below), and the check for updates when the game starts.

### Treeviews suck mode

For players who prefer nested menus to groups that open and close. It is off until you turn it on in the settings, under General. It changes every list with groups, such as the build menu, goods, the options and the encyclopedia.

- Right, or Enter on a line that does nothing else: go into the submenu.
- Left: go back to the line you came in by. On a line where Left changes a number, move to another line first.
- Up and Down: move on your level, from one submenu straight into the next. You go round after the last line of them all.
- Ctrl+Up and Ctrl+Down: the first line of the previous and next submenu.
- Home and End: the first and last line of the submenu you are in.
- Typing finds a line at any level.

Key Bindings lists the keys you can change. Enter sets a new one, Backspace adds another, clears it or resets it. The menu keys, the arrows, the scanner's Page keys, the numbered bookmarks and the review keys are fixed.

## Languages

The mod uses the language you choose in the game. It has all 18: English, Brazilian Portuguese, Czech, French, German, Hungarian, Italian, Japanese, Korean, Latin American Spanish, Polish, Russian, Simplified Chinese, Spanish, Thai, Traditional Chinese, Turkish and Ukrainian.

## Troubleshooting

### The mod says nothing

1. Press F9. It goes back to your screen reader.
2. Make sure your screen reader was running before the game, and restart the game.
3. Check that `winhttp.dll` and the `BepInEx` folder are in the folder that holds `Against the Storm.exe`.
4. Check that `BepInEx\plugins\ATSAccessibility` holds `ATSAccessibility.dll`, `prism.dll`, `loadstar.dll`, and the folders `module` and `assets`.
5. Some antivirus programs remove `winhttp.dll`. If it is gone, restore it or install again.
6. On a Mac, run Set Up in Sommelier again.

### The mod says it cannot take over the keyboard

A game update changed something the mod needs. Look for a mod update.

### Settings are broken

Quit the game and delete `BepInEx\config\ATSAccessibility\settings.json`. Every setting goes back to its default.

### Reporting a problem

Open an issue at https://github.com/rashadnaqeeb/ats-accessibility-mod/issues. Say what you did, what you heard, and what you expected. Attach `BepInEx\LogOutput.log` from the game folder, copied before you start the game again. For lag, say roughly when it happened: the log notes slow frames.

## License

MIT. The licenses of the software inside the mod are in `BepInEx\plugins\ATSAccessibility\licenses`.
