# ATS Accessibility Mod

A screen reader mod for Against the Storm. It speaks the whole game and lets you play it with the keyboard.

**The game and its DLCs are fully playable with this mod.** All core gameplay mechanics are accessible.

If this is your first time playing, start with the [tutorial](https://github.com/rashadnaqeeb/ats-accessibility-mod/blob/master/tutorial.md). It guides you in detail through the first tutorial mission, and I highly recommend you read it, as it explains each keyboard command at the moment you need it. The rest of this read me is a reference, for when you forget a key or want to know what a screen can do.

Both live here on GitHub rather than in your game folder, so they are always up to date. In the game, press Ctrl+M and choose Help to open either one.

Lost in the game? Press the question mark at any time. It lists every key that works at that moment.

## Installing

### With Loadstone

The easiest way to install is [Loadstone](https://github.com/bradjrenshaw/loadstone), an accessible mod manager for screen reader mods.

1. Download `Loadstone.exe` from [Loadstone's latest release](https://github.com/bradjrenshaw/loadstone/releases/latest) and run it.
2. Choose ATS Accessibility in the list of mods and press Install. Loadstone finds your Steam copy of the game on its own. For GOG, Epic or a demo, browse to the game folder.
3. Press Launch in Loadstone, or start the game the way you usually do.

To update, open Loadstone and press Update on the mod's page. This works even if you installed the mod by hand. The same page uninstalls the mod.

### Installing by hand

1. Quit the game.
2. Find your Against the Storm folder. In Steam, open the game's menu and choose Manage, then Browse local files. It is usually `C:\Program Files (x86)\Steam\steamapps\common\Against the Storm`.
3. If you had an older version of the mod, delete the folder `BepInEx\plugins\ATSAccessibility`. Old versions also left `README.md`, `tutorial.html`, `tutorial.md` and `nvdaControllerClient64.dll` in the game folder. Delete any of those you find.
4. Extract the contents of the release zip straight into the game folder.
5. Start the game. That's it!

To uninstall, delete the `BepInEx` folder, `winhttp.dll`, `doorstop_config.ini` and `.doorstop_version` from the game folder. If you use other BepInEx mods, delete only `BepInEx\plugins\ATSAccessibility`.

### Requirements

- Windows, or a Mac with CrossOver (see below).
- Against the Storm from Steam. GOG, Epic and demo copies should work, but I have not tested them.
- A screen reader. Without one, the mod falls back to a Windows voice.

### On a Mac, with CrossOver

The Windows game runs on an Apple Silicon Mac and speaks through VoiceOver. You need the paid version of CrossOver, [NotProton](https://github.com/NotProtonNot/NotProton), and [Sommelier](https://github.com/rashadnaqeeb/sommelier), whose page explains how to install them.

1. In Steam, set Against the Storm to run with NotProton, and start it once.
2. Install this mod by hand, as above. The game folder is the one Steam opens with Browse local files.
3. In Sommelier, select the game, choose Details, then Set Up.

Run Set Up in Sommelier again after each update of the mod.

---

## Navigation Model

Every menu, window and panel in the game works the same way, so once you know these keys you know them everywhere.

A screen is split into parts. Tab and Shift+Tab move between the parts, and the arrow keys move around inside one. Some lists are trees: a group starts closed, Right opens it and Left closes it again. If you would rather have plain submenus than groups that open and close, see Treeviews suck mode under Settings.

- Tab / Shift+Tab: Next and previous part of the screen
- Up/Down: Move through a list. Past the end you wrap round to the other end, with a sound. A setting turns this off.
- Right/Left: Open and close a group, or move along the columns of a table
- Enter: Press a button, flip a switch, pick a choice
- Backspace: The game's right click, where it has one. For example, it takes a worker out of a slot.
- Space or Shift+I: Read the details of what you are on
- F2: Hear what it looks like
- Home/End: First and last item
- Ctrl+Up/Down: Jump between the headings of a list
- Escape: Back, or close

On a number or a slider, Left and Right change the value instead. Shift makes a large step, and Ctrl steps by five where the game allows it. On a building or gathering priority, Shift changes every one of that kind instead.

A few things about Enter worth knowing:

- Some buttons in the game must be held, such as cancelling a glade event. Keep Enter down until it is done. Letting go early cancels.
- In a window with only one thing to press, Enter works from any line.
- On a Yes or No question, Enter answers Yes. The one exception is anything that deletes a profile's progress: there you have to pick Yes yourself.
- In a window with nothing to press, Enter closes it.

### Details

Space opens the details of whatever you are on, as a list of lines. Many lines name something else, such as a good in a recipe or a building in an effect. Press Space or Enter on such a line to read that thing too, and Escape to go back one step. If a link leads to a page you already opened on the way, it takes you back to it rather than opening another copy.

This works for goods, buildings, recipes, effects, species, orders, glade events, traders and more, wherever they appear. When in doubt, press Space.

### Descriptions

F2 describes what something looks like: a building, villager, good, cornerstone, forest mystery, trader, world event and so on. In the main menu it describes the background. It works in every menu and on both maps. A standing building is described as it looks right now, whether upgraded, at work, in the storm or half built. On a line with no look of its own, F2 describes what the window is about, or the character shown in it. For now, the descriptions are only in English.

### Type-ahead search

Most lists let you type a name to jump to it, within the part of the screen you are in. You don't have to type whole words: "wo ca" finds Woodcutters' Camp. Pressing the same letter again goes to the next item starting with it, so single letters work for first-letter navigation. If nothing matches, the mod says so and stays where it was.

Right after typing:

- Up/Down: Move through the matches
- Home/End: First and last match
- Backspace: Remove a letter
- Escape: End the search

Two seconds after your last key, the search is over and these keys go back to their usual work. Space adds a space to the search only within a third of a second of a letter. After that, it reads the details. Shift+I always reads the details, so use it if Space keeps getting swallowed.

### Text fields

Enter starts typing. Enter again keeps the text, and Escape puts back the old text. In a field with several lines, Escape finishes and keeps the text. While you type, the arrows, Home, End, Delete and Ctrl+V work as in any text box.

---

## Keys That Work Everywhere

- Question mark: List the keys that work right now. Each kind of key is a group that Right opens. The list ends with links to the tutorial and this read me. Press the question mark again, or Escape, to close it.
- Ctrl+M: The mod menu, with settings, key bindings and help
- F1: Repeat the tutorial's current instruction, during the game's tutorials
- Alt+Up/Down: Previous and next event in the history

---

## Settlement Map

When a settlement loads, the keyboard is on the map. Tab leaves the map for the parts of the screen around it, which I call the HUD. Escape, or Tab past the last part, brings you back to the map. Escape on the map opens the game menu. In a settlement, Tab in the game menu reaches the deeds you track, with their progress.

### Basics

- Arrows: Move the cursor one tile
- Ctrl+Arrows: Skip to the next different tile, and hear how many tiles that was
- I: Quick info on the tile, such as construction progress, a building's problems, or the charges left in a resource
- Shift+I: Its full details
- F2: What it looks like. On empty ground, what the land looks like in this season.
- Enter: Open what is on the tile. On a tree, start marking trees.
- K: Your coordinates. The Ancient Hearth is 0, 0.
- H: Go to the Ancient Hearth
- Alt+H: Hear the way to the Ancient Hearth

You hear the coordinates with every tile too. If you find that noisy, turn it off in the mod menu, under Settings, Map.

Every step also plays a short footstep sound for what is on the tile, or for the ground, and so does every other move of the cursor, such as a jump, a bookmark or the scanner. A building with blight cysts also plays the blight sound. Over an unexplored glade you hear fog, lower for a dangerous glade and lower again for a forbidden one, once the game tells you its danger. You can turn the sounds off or change their volume in the mod menu, under Settings, Map.

### Time

- Space: Pause/Resume
- 1-4, also on the numpad: Normal speed, 1.5 times, 2 times, 3 times
- Alt+Space: Pause/Resume from inside any menu

### Quick Stats

- S: Reputation, impatience and hostility
- V: A species' population, free workers and resolve. Press again for the next species.
- T: Season, time left in it, and the year
- O: The orders you track, with their progress

Alt+S, Alt+V, Alt+T and Alt+O do the same from inside menus and building panels, without getting in the way of the menu's search.

### The HUD

Press Tab to go through its parts. A part with nothing in it is skipped.

1. Waiting: Everything that waits for you. Blueprints, cornerstones, newcomers, orders to pick or deliver, trade routes to collect, a trader in the village, a pick at the Forsaken Altar.
2. Build: The buildings you can build, with their cost. Right opens a category, or type a building's name from anywhere in Build. Enter starts placing it.
3. Status: Reputation, impatience, hostility, season, difficulty, corruption, rainwater, woodcutters and alerts. Then lists that Right opens: forest mysteries, the biome's land, effects, and cornerstones and perks.
4. Species: A row for each species. Right goes along it: resolve, villagers with any free housing, favoring, which Enter switches, then each need with how many have it met. After the species, the Shared needs row has the needs two or more species share, and a last line has the totals for all species. Enter on a species lists where its villagers work, and Enter on a building there takes you to it on the map. This is handy for tracking down villagers you have lost track of.
5. Goods: What is in storage, by category, and whether each is rising or falling. Type a good's name to find it. Enter on a good opens its recipes.
6. Game screens: Orders, recipes, trade routes, consumption, payments and trends. Then when the next blueprints, cornerstones, newcomers, trader and altar charge come. Each moves to Waiting once it needs you. At the end are the game's Read More topics: Enter opens one, Backspace dismisses it.

On an alert in Status, Enter takes you to what it is about, and Backspace dismisses it. Shift+Enter on Corruption stops every rain engine in the settlement.

Be careful with Woodcutters in Status: Enter removes every woodcutter, and Backspace adds one.

Direct shortcuts, from the map and from anywhere in the HUD:

- Shift+S: Status
- Shift+V: Species
- Shift+G: Goods
- Shift+O: The orders window
- Shift+R: The recipes window
- Shift+T: The trends window
- Shift+C: The consumption window

### Placing a Building

Choose a building in Build, or press C on one you already have. You are now in build mode:

- Arrows: Move it. Each tile starts with what is in the way, if anything is. You hold the building by its south-west corner, so it extends east and north of the cursor.
- R: Rotate it, and hear its new shape
- F: Mirror it
- E: Where its entrance would be
- D: What the building would reach from here. For a gathering camp, this is the resources in range.
- Space: Place it, and keep placing more
- Enter: Place it and finish
- Shift+Space: Remove what is under the cursor, such as a road you laid in the wrong place
- Escape: Stop placing

Roads and farm fields are laid one tile at a time: Space on each tile, then Enter or Escape when you are done. If you cannot afford another, or you have reached the building's limit, the mod tells you.

### Building Interaction

With the cursor on a building:

- Enter: Open its panel
- M: Move it. The arrows choose the new place, Space or Enter puts it down, and Escape cancels. If moving costs goods, press M twice to confirm.
- R and F: Rotate and mirror it where it stands
- C: Place another one, turned the same way
- Ctrl+D: Deactivate or activate it
- Shift+Space: Destroy it. The game asks first. This also removes gathering nodes, fishing ponds and geysers.
- E: Where its entrance is. This is where workers come and go.
- D: What it reaches. Gathering camps name the resources in range, production buildings their suppliers and the nearest warehouse, and houses their hearth. You can also press D on a tree, node, pond or fertile soil for the reverse: which of your buildings reach it.
- B: Blightrot Cysts here, or the way to the nearest ones, with the total and the predicted corruption
- P: Rain Engines here, or the way to the nearest running ones
- Ctrl+P: Stop the engines here, without opening the panel

### Workers

Assigning and unassigning workers is the main thing you do in this game, so you can do it straight from the map without opening any panel:

- W: Who works in the building under the cursor, and which species are good at it
- Right bracket / Left bracket: Choose a species, and hear how many are free and what they are good at here
- Shift+Right bracket: Add a worker of that species
- Shift+Left bracket: Remove a worker

And to get around the buildings that take workers:

- Period/Comma: Go to the next and previous building that takes workers. Glade events are included once you have started them.
- Shift+Period/Comma: Choose which buildings those keys visit: all, gathering, production, service or events

### Priority on the Map

For construction sites, gathering nodes and fishing ponds, you can change the priority straight from the cursor:

- Equals/Minus: Raise and lower its priority, from -5 to 5. The numpad's plus and minus do the same.
- Ctrl+Equals/Minus: Straight to the highest or lowest
- Shift+Equals/Minus: Change every one of that kind
- Ctrl+Shift+Equals/Minus: Every one of that kind, straight to the highest or lowest

Note: on keyboards where Shift+Minus types a question mark, such as German ones, that key opens the key list instead. Use Shift with the numpad's minus.

### Marking Trees

Woodcutters cut marked trees first, so marking is how you choose which trees go.

- X: Mark or unmark the tree under the cursor
- Enter on a tree: Mark several at once. If you start on a marked tree, you unmark instead.

While choosing:

- Space: The first time, sets the corner of a rectangle. The second time, the opposite corner, which selects every tree in between. After that, Space adds or removes single trees.
- Tab: Switch between rectangle and single trees
- C: When unmarking, select every marked tree
- Enter: Apply. With only the first corner set, the cursor is used as the opposite corner. If cutting those trees would open a glade, the mod warns you, and Enter again confirms.
- Escape: Cancel

A woodcutters' camp's panel also has a part called Mode, where you choose whether it avoids glades or cuts only marked trees.

### Bookmarks

The mod gives you ten numbered bookmarks on each map. The settlement map's are cleared when you start a new settlement. The world map's stay until the cycle ends and the map changes. Both survive quitting the game.

- Ctrl+0-9: Set a bookmark at the cursor
- Shift+0-9: Jump to it
- Alt+0-9: Hear the way to it

---

## The Scanner

The scanner finds things for you, on the settlement map and on the world map. It sorts them into a hierarchy: categories, subcategories, items and instances. An item is everything with one name, such as all Clay nodes. An instance is one of them, and instances are sorted nearest first.

- Ctrl+PageUp/Down: Change category
- Shift+PageUp/Down: Change subcategory
- PageUp/Down: Change item
- Alt+PageUp/Down: Cycle through the instances of an item
- Home: Move the cursor there
- Backspace: Put the cursor back where it was. This also works after H, a bookmark or an event jump.
- End: Distance and direction
- Alt+I: Quick info, without moving the cursor
- Alt+Shift+I: Full details
- Alt+F2: What it looks like
- Ctrl+F: Search by name. Type what you are looking for and press Enter. The results are a category of their own until you change category.

"3 e, 5 n" means 3 tiles east and 5 north. A setting gives the directions as full words.

On the settlement map, the categories are:

- Buildings, by build menu category
- Construction Sites
- Needs Attention: buildings with a problem, such as idle workers, no fuel, missing goods or Blightrot, and glade events nobody has started while their timer runs
- Resources: trees and plants, small and large gathering nodes, ore and geysers, and fertile soil
- Glades you have not opened, by danger, with how many trees deep they lie. Also places that effects have revealed, such as fertile soil found by the humans' starting ability.
- Glade Events and Ruins

You can make your own categories in the mod menu, under Settings, Scanner. If you prefer, the scanner can move the cursor along as you go through instances; turn that on in the same place.

---

## Building Panels

Enter on a building opens its panel. Each section is a part of its own, so Tab moves between them, and only the sections the building has are there.

- The first part: Name, description, the Deactivate or Activate button, Move, and Previous and Next building. Comma and Period do the same as those last two from anywhere in the panel.
- Construction: Progress, materials and priority, until it is built.
- Workers: Enter on an empty slot lets you pick a species, and Shift+Enter on the species fills every empty slot. Backspace takes a worker out, and Shift+Backspace empties every slot.
- Tabs: Production buildings split their panel into tabs. The sections after this one belong to the tab you pick.
- Recipes: Each says whether it is on, and what it lacks. Enter turns it on or off. Right opens it: what it makes, its priority, its limit and its ingredients.
- Ingredients: Send ingredients back to the warehouse.
- Produced goods: Enter asks for a good to be collected now, and Backspace or Shift+Enter asks for it to be collected always.
- Rain Engine, Upgrades, Effects and Statistics, where the building has them.

On a recipe's limit, Left and Right change it by one, with Ctrl by five and with Shift by ten. Enter lets you type a number.

An ingredient names the goods it may use, and says how many others are switched off. Enter opens the choice. There, Enter allows or forbids a good, and Right and Left change its priority. You can allow any combination, for example both Clay and Stone for Bricks, and your workers will use whatever happens to be available.

### Hearth

The hearth's panel has the fire and how long it lasts, the fuels it may burn, sacrifices, the hearth's level with what the next one needs, and, on tabs of their own, corruption and the Commons services.

On a fuel, Enter allows or forbids it, and Left and Right change its priority. On a sacrifice, Left and Right set its level. Level 0 is off.

### Glade Events

Glade events are what you find when you open a glade: shrines, caches, wrecks and the like. Most of them do something nasty on a timer until you solve them. Their panel has these parts:

1. Threats: What the event does now, and what comes next and when.
2. Decision: When there are several ways to solve it, each says "not selected" until you pick one with Enter. Right opens it: the goods needed, the effects while working, and the rewards. With only one way, this part is called Requirements instead. Enter on a needed good with alternatives lets you choose another.
3. Rewards, when they are a part of their own. If there are rewards to choose from, or an Accept rewards line, press Enter on one before you start.
4. Workers: The event needs at least one before it can start.
5. The start button. If something is missing, it tells you what.

Once started, the panel shows the progress, and Cancel, which you hold. The mod warns you 30 seconds before a threat strikes. When the event is solved, a Goods to collect part lists what is left, and workers carry it to the warehouse. Most glade events disappear once everything has been carried away.

### Strider Port

Set the expedition's level with Left and Right, choose the goods for the strider and the crew, pick a blueprint category if one is asked for, and press the start button. Then assign workers to bring the goods. When the strider comes back, the rewards are listed before you claim them.

### Warehouse

Goods, the town's statistics and effects, and in the main warehouse the haulers' priorities and the abilities you brought from the world map. Enter on a good tracks it. Right opens the amount to keep in reserve. In the grid view, that is Backspace.

---

## Windows

### Orders

Each order reads its objectives, progress, time left and rewards. Enter delivers an order that is ready, or picks one for an open slot. Right moves to its Tracked switch: tracked orders are the ones O reads from the map. In a normal game you can have many orders at once, so it is useful to track only the ones you are working on. Space opens an order's full page.

### Blueprints and Cornerstones

Enter picks. Each blueprint says, for each of its recipes, whether it is new, better or worse than what you already have. Space opens its page, with its cost and ingredients. Reroll and the other buttons are after Tab.

When you hit the cornerstone limit, the game asks which one to give up: mark it with Enter, then press Confirm.

### Trader

One list: the trader, then Sell, Buy and Perks, how the deal stands, and Trade. Enter on Sell, Buy or Perks opens that part, and Escape goes back.

In Sell and Buy, each good reads as the amount on offer out of all there is:

- Left/Right: Change it by one. Ctrl steps by five, Shift by ten.
- Enter: Type an amount. More than there is means all of it.
- Backspace: The game's Auto, which picks the amount that evens out the deal.

Each change tells you the new amount, both totals, and whether the trader accepts.

Note: trading is unfair. Just because something says it is worth 2.5 Amber does not mean you will get 2.5 Amber for it. Compare the totals, not the single prices.

In Perks, Enter on a perk buys it. If you have unlocked it, you can also attack the trader for their goods, which is likely to get villagers killed. There is also a button to call the next trader immediately, at the cost of some impatience.

Open this window from a trading post, or from the trader's line in Game screens. While a trader is in the village, it is also in Waiting. With no trader there, the window says who comes next and when.

### Trade Routes

Active routes, offers by town, the towns, then the goods in your storage. Enter on a finished route collects it. Enter on an offer accepts it, and Right opens its amount. There are also switches to collect finished routes automatically and to show only offers you can afford, and each town has a button to buy one more offer.

### Recipes

Every good, and the buildings that make it, in closed groups by category. At the top of the list you choose whether to list by product or by ingredient, and Show All, which includes buildings you do not have yet. The window opens on the goods, or on the good itself when you open it from a building or a good. Right opens a category, and Right on a good its limits, then each recipe.

### Consumption

Switches for what villagers may eat and use: raw food, each good for everyone, and each species on its own. Goods are in closed groups by category, such as Complex food and Clothing. Raw food comes first: its line switches all of it, and Right opens each food. A species' line switches everything for it, and Right opens its categories. Backspace on a good opens its recipes.

### Trends

Each good says whether it is rising or falling. Moving onto one picks it, and Tab then reaches its numbers: how much is stored, then closed groups for the gains and losses of the last minute and the last 5 minutes, the amount every 10 seconds, where Right on a line shows what changed then, and the amount every minute.

---

## World Map

The world map is made of hexes, and the arrow keys do not move on it. Instead you use the six keys around S, which match the six directions of a hex. Each move plays a short sound: fog while a hex is unexplored, stone for the Smoldering City, and elsewhere the trees that grow most in that land. At the edge of the map you hear a bump.

- Q, W, E: North-west, north, north-east
- Z, X, C: South-west, south, south-east
- Numpad 7, 8, 9, 1, 2, 3: The same directions. Numpad 5 reads the hex you are on.
- Enter: Choose the hex, to embark or to open what is there. If you cannot settle there, the mod tells you why.
- I: What the hex offers
- Shift+I: The same, as a page of details
- F2: What the hex looks like
- D: Whether you can embark here, how far a caravan can go, and the way to the town it would leave from
- K: Your coordinates. The Smoldering City is 0, 0. One hex north is 0, 1, and one hex north-east is 1, 0.5.
- H: Go to the Smoldering City
- Alt+H: Hear the way to it
- T: The cycle
- S: Seals
- R: Citadel resources
- L: Your level
- Shift+E: The cycle's summary, where you can end the cycle

Alt+T, Alt+S, Alt+R and Alt+L do the same from inside a menu.

The scanner works here too, with settlements, biomes, world events, modifiers, seals and points of interest.

Tab enters the HUD: Royal Resupply when it waits, the cycle, tracked deeds, the cycle's effects, seals, Citadel resources, the tutorials, and Game screens with the Smoldering City, the daily expedition and the training expedition.

### Embarking

Enter on a hex in range opens the embark screen. Tab through it:

1. The tabs: Caravans, Summary and Conditions.
2. The page of that tab. On Caravans, Enter picks a caravan, and Space opens its villagers, goods and effects.
3. Embark bonuses: The points you have, then each bonus as a switch.
4. Difficulty, the settlement's name, and Embark.

### The Smoldering City

Upgrades, deeds, your home and the rest are in its first part. In your home, Tab goes from the conversation to the room and its decorations. In Upgrades, Right opens a structure. Enter on an upgrade picks it and moves to Unlock, and Enter there buys it.

### Training Expeditions

Training expeditions let you set up a custom game. There is one part per group of settings: difficulty, biome and seed, species, reputation, seasons, forest mysteries, Blightrot, towns, goods, perks, modifiers and saved templates. Embark is last. Shift+Tab from the first group reaches your Citadel resources. On a good, Left and Right change the amount, Shift by ten, and Enter lets you type a number.

---

## Automatic Announcements

The mod tells you what happens in the game as it happens: seasons, orders, traders, villagers lost, glades opened, buildings finished and more. Announcements wait their turn and never cut off what is being said.

Opening a glade tells you what is in it. The mod also warns you 30 seconds before a glade event's threat strikes, and before the trader leaves. That is game time, so it passes faster at higher speeds.

- Alt+Up/Down: Step through past events, from anywhere. Stepping starts at the newest one.
- Shift+Home, on the settlement map: Move the cursor to where the newest event happened, or to the one you chose with Alt+Up and Alt+Down. A new event puts you back at the newest. Backspace returns.

Each announcement can be turned on or off in the mod menu, under Settings, Game events. Some alerts belong to the game itself, and those are in the game's Options, under Alerts.

---

## Settings

Ctrl+M opens the mod menu from anywhere. Settings are saved as soon as you change them, in `BepInEx\config\ATSAccessibility\settings.json`.

- Speech: The voice. Automatic uses your screen reader, but you can choose another voice, and its rate, pitch and volume where it has them.
- Announcements and Controls: What is said about each control, such as its type ("button") or its position ("3 of 10"). Hint text is the game's explanation of a section, spoken when you enter it.
- Game events: A switch for each announcement.
- Map: Coordinates with every tile, separately for the settlement map and the world map, compass directions as full words, and the footstep sounds and their volume.
- Scanner: Moving the cursor along, coordinates, one compass direction, a direction beep and how far away it fades out, and your own categories.
- General: Menu wrap, Treeviews suck mode (see below), and the check for updates when the game starts.

Key Bindings lists the keys you can change. Enter sets a new one, and Backspace adds another, clears it or resets it. The menu keys other than F2, the map arrows, the scanner's Page keys, the numbered bookmarks and the event history keys are fixed.

### Treeviews Suck Mode

For players who prefer nested menus to groups that open and close. It is off until you turn it on in the settings, under General. It changes every list with groups, such as the build menu, goods, the options and the encyclopedia.

- Right, or Enter on a line that does nothing else: Go into the submenu
- Left: Go back to the line you came in by. On a line where Left changes a number, move to another line first.
- Up/Down: Move on your level, from one submenu straight into the next. You wrap round after the last line of them all.
- Ctrl+Up/Down: The first line of the previous and next submenu
- Home/End: The first and last line of the submenu you are in
- Typing finds a line at any level.

---

## Languages

The mod speaks the language you choose in the game, and it has all 18: English, Brazilian Portuguese, Czech, French, German, Hungarian, Italian, Japanese, Korean, Latin American Spanish, Polish, Russian, Simplified Chinese, Spanish, Thai, Traditional Chinese, Turkish and Ukrainian.

---

## Troubleshooting

### The mod says nothing

1. Make sure your screen reader was running before the game started, and restart the game.
2. Check that `winhttp.dll` and the `BepInEx` folder are in the folder that holds `Against the Storm.exe`.
3. Check that `BepInEx\plugins\ATSAccessibility` holds `ATSAccessibility.dll`, `prism.dll`, `loadstar.dll`, and the folders `module` and `assets`.
4. Some antivirus programs remove `winhttp.dll`. If it is gone, restore it or install again.
5. On a Mac, run Set Up in Sommelier again.

### The mod says it cannot take over the keyboard

A game update changed something the mod relies on. Look for a mod update.

### Settings are broken

Quit the game and delete `BepInEx\config\ATSAccessibility\settings.json`. Every setting goes back to its default.

### Reporting a problem

Open an issue at https://github.com/rashadnaqeeb/ats-accessibility-mod/issues. Say what you did, what you heard, and what you expected. Attach `BepInEx\LogOutput.log` from the game folder, copied before you start the game again. For lag, say roughly when it happened: the log notes slow frames.

## License

MIT. The licenses of the software inside the mod are in `BepInEx\plugins\ATSAccessibility\licenses`.
