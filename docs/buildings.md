# Building panels

How the game's building panel is read, and how to add a building. Code: `src/Screens/Buildings/`. Strings: `assets/locale/en/buildings.json`. Read `docs/screens.md` first.

## How it works

- The game has one panel object per kind of building (`WorkshopPanel`, `CampPanel`, `HearthPanel` and so on), all subclasses of `BuildingPanel`. It shows one at a time and holds it in `PreviewPanel.currentPreview`; the building is `BuildingPanel.currentBuilding`.
- One screen, `BuildingScreen` (key `view.buildingpanel`), covers all of them. No building gets a screen of its own.
- What the screen contains is a list of sections. Each section is one Tab stop and has a spoken name. A section that declares nothing this render is absent.
- A panel class says which sections it has by registering a layout. Layouts run from the base class down, so a layout only adds what its class adds.
- Enter on the map opens the panel (`docs/map.md`). Escape closes it through the panel's own `Back()`, as the game's Escape does.
- The first line is the building's name with its state ("Lumber Mill, paused"). There is no separate title. When "Next building" puts another building into the same panel, the new name is spoken and focus stays on the button.

## The sections

In Tab order. Orders are the constants in `BuildingSections.Order`.

- Status (100), every panel: name and state (Space: the building's page), label, description, specializations, then the header buttons: Paused (a switch over the game's sleep button), Move, Previous building, Next building (also Comma and Period anywhere in the panel, `InputCategory.BuildingPanel`).
- Construction (200), while the building is not finished: progress, each material as delivered of needed, the construction priority.
- Workers (300): one line per worker slot, with the worker's name, species, task and the good in hand, or "Empty". Enter opens the game's ring of species; Backspace takes the worker out.
- Tabs (400), production panels: the panel's own tabs (Main, Storage, Rainpunk, Upgrades, Effects, Stats, as the building has them). The game shows one tab's parts at a time, so the sections after this one belong to the picked tab.
- Recipes (500): see below.
- Ingredients in the building (600), workshops and the blight post: Enter on a good sends it back to the warehouse.
- Produced goods (700): Enter asks for a good to be collected now; Backspace or Shift+Enter asks for it always.
- Rainpunk (800), workshops: the unlock button and water type while locked; otherwise one line per engine (Left and Right lower and raise the level asked for) with the perk of each level, Stop, the water left, the tank and blightrot. Fuel rod (850) follows where the game shows it.
- Upgrades (900): the levels with their perks, the cost of the picked perk, the Upgrade button.
- Effects (1000): the effects in force on the building.
- Statistics (1100), production panels: speed and chances per worker.

Sections of single panels: the cutting modes (camp), Fields (farm), Water (rain collector, geyser pump), Blight fuel (blight post), Active effects (decoration).

A section is named by the header text the game shows on that part of the panel ("Produced Goods", "Fuel Reserves"), which is already in the player's language. Only where the game shows none does the name come from `buildings.json`.

## Recipes

- A list, one line per recipe: its name, on or off, and what it lacks to run ("not enough Dye"). Enter turns it on or off with the slot's own toggle button.
- Right expands a recipe into lines of its own: what it produces and in what time, its priority, its limit, the switch between the building's own limit and the shared one, each ingredient, and "Show in recipes".
- On Priority and Limit, Left and Right press the slot's minus and plus buttons. On a limit Shift is the game's Shift and click (ten) and Ctrl its Ctrl and click (five). A recipe's priority only steps by one.
- Enter on Limit types a number into the game's own field.
- An ingredient with alternatives says how many ("3 to choose from") and is a button: Enter opens the game's ring of ingredients, which has its own screen (`PickerScreens.cs`).
- Every line of a recipe is identified by the recipe's state object, not by the slot. The game hands out the slots again when a priority changes; focus follows the recipe.

## Keys with Shift

The game reads Shift at the moment of a click, and Shift+Enter and Shift+Backspace send the same click as Enter and Backspace. So:

- a worker slot: Shift+Enter then a species fills every empty slot; Shift+Backspace empties every slot;
- a produced good: Shift+Enter asks for it to be collected always;
- a camp's mode: Shift+Enter sets it on every camp;
- a construction priority: Shift and Left or Right applies it to every construction site.

## Adding a building

A special building adds its sections from its own area, in a few lines, without touching `src/Screens/Buildings/`.

1. Read the game's panel class and its sub-panels in `~/ats-rig/game-source/Eremite.Buildings.UI*`.
2. In your area's `RegisterScreens`, register a layout for the panel class:

```csharp
BuildingSections.For<HydrantPanel>((sections, panel) =>
	sections.Add("fuel", BuildingSections.Order.Storage, "buildings.section.fuel",
		b => ProductionSections.BlightFuel(b, panel.fuelPanel), panel.fuelPanel));
```

3. `sections.Add(key, order, nameKey, build, part)`: `key` names the Tab stop and must be stable; `order` places it among the shared sections; `nameKey` is your string for the spoken name (null for none); `build` declares the nodes from the live panel, as in any screen's `Build`; `part` (optional) is the game's sub-panel the section reads, whose own header text then names the section.
4. To change what a base class declared: `sections.Remove(BuildingSections.Workers)`, or `Add` with the same key, which replaces the section.
5. Keep nothing. The layout runs on every render with the live panel; every label is a closure.
6. A section or a layout that throws sits out for two seconds and is logged; the rest of the panel keeps working.
7. A class may have several layouts, so you can add a section to a panel that is not yours (`For<WorkshopPanel>`, or `For<ProductionBuildingPanel>` for all of them) without editing its owner's files.
8. For a node that is not over one control, use `BuildingNodes.Id(owner, part)` or `b.Line(owner, part, text)`. The node is then known by that object and that part of it, and focus follows the object.

`DecorationPanel` in `PanelLayouts.cs` is the smallest example: one section, a few lines.

## Pieces to reuse

All public and static, in `src/Screens/Buildings/`:

- `RecipeSections.Recipes(b, slots)`: the recipe list for any slot class built on `BaseRecipeSlot`. For a slot class it does not know: `Begin(b, slot)`, then `Output`, `Priority`, `Limit`, `Ingredients`, your own lines, then `End(b)`.
- `ProductionSections`: `Storage` (a `BuildingStoragePanel`), `IngredientsStorage`, `Rainpunk`, `FuelRods`, `BlightFuel` (a `BlightFuelPanel`), `Water`.
- `CommonSections`: `Priority` (any `BasePriorityPanel`), `Material` (a `RangeGoodSlot`), `Perk` (a `PerkSlot`), `Effect` (an `EffectSlot`), `Objective` (an `ObjectiveSlot`), `VillagerName`, and the shared sections themselves.
- `BuildingNodes`: `b.Line(owner, part, text)` for a line that belongs to a slot or a model, `Fact(label, value)`, `PanelOf(slots)` for the box whose header names a section made from a list of slots.
- Goods are worded by `Spoken.Good(good)` ("3 Planks") and `Spoken.GoodName(good)`. A button that should say what came of the press takes `.WithResult(control, result)`.

## Who has which panel

- `src/Screens/Buildings`: the shared sections, WorkshopPanel, CampPanel, FarmPanel, GathererHutPanel, CollectorPanel, MinePanel, BlightPostPanel, ExtractorPanel, RainCatcherPanel, SimplePanel, DecorationPanel.
- `src/Screens/BuildingsCivic`: HearthPanel, RelicPanel, PortPanel.
- `src/Screens/BuildingsService`: StoragePanel, ShrinePanel, InstitutionPanel, HousePanel, PoroPanel, HydrantPanel, FishingHutPanel.
- `src/Map/Tools`: the panels of map objects (villager, automaton, deposit, ore, spring, lake). They are `PreviewPanel` subclasses but not building panels; each is its own `ViewScreen`.

## What the panel does not have

- Destroying a building is not in the panel: the game does it from the map (its removal tool).
- Move presses the panel's own button, which starts the game's moving mode on the map. The game leaves the panel open meanwhile, so the screen stands aside while `ModeService.BuildingMovingMode` is on and the map has the keyboard; it comes back when the move ends. The map's `MoveMode` starts by itself when the game's mode turns on (`docs/map.md`).
- "Build Farm Field" on a farm presses the panel's slot, which asks the game to start placing a field. The screen stands aside in the same way, and the map's `PlacementMode` starts by itself.
