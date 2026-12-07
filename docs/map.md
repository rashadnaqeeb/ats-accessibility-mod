# The map core

The two map screens and the seams other threads build on. Code: `src/Map/`, `src/Screens/Settlement/SettlementScreen.cs`, `src/Screens/WorldMap/WorldMapScreen.cs`. Strings: `assets/locale/en/map.json`.

## What exists

- `SettlementScreen` (key `settlement.map`): active whenever a settlement is loaded. `WorldMapScreen` (key `worldmap.map`): active whenever the world map is loaded. Both are `MapScreen`, layer 0.
- `SettlementMap`: the settlement's shared parts. `HexMap`: the world map's. Both are static and hold the same members: `Cursor`, `Hud`, `Modes`, `Keys`, `Loaded`, `HasKeyboard`, `AddActivator`.
- The map has the keyboard by default. Tab enters the HUD. Tab past the last stop, or Escape, returns to the map and says "Map".

## Who gets a key

- A mod screen (a panel, popup or details reader) covers the map, or a popup of the game's is open: the map's keys are all off.
- The HUD is focused: the menu keys only. No map key works there.
- The map has the keyboard: the map's keys first (`InputCategory.Settlement` or `WorldMap`), then the menu keys they do not use.
- A mode is active on the settlement map: the mode keys (`InputCategory.Placement`) first, then the same.
- Escape on the bare map is passed to the game, which opens its menu. Every other game hotkey is blocked.
- A key that must work under panels and popups (Alt+Space to pause) is registered in `InputCategory.Global`, and its handler checks `FocusMode.Active` and `SettlementMap.Loaded` itself. Follow that pattern for Alt+S and the like.

## Rules for every seam

- Register at load: keys in your area's `RegisterInput`, everything else (stops, pieces, Enter handlers, the placement starter, `Cursor.Moved` listeners) in `RegisterScreens`. Any area may register, in any order.
- Nothing registered is kept across a module reload, so there is nothing to undo in Dispose.
- Speech: only a line that answers a key the player just pressed may interrupt. Anything the game starts queues (`Tts.Speak(text)` with no second argument).
- Text from the game is passed through. The mod's own words come from a string table.

## HUD stops

For S3 (settlement) and W1 (world map).

- `SettlementMap.Hud.Add("build", 100, b => { ... })`. The world map: `HexMap.Hud.Add(...)`.
- The key names the Tab stop and must be stable. Stops are built in ascending order.
- The callback gets a `GraphBuilder` already inside its own `BeginStop(key)`. Declare the controls fresh from the live game on every call, as in any screen's `Build`. Close every context and row you open.
- A stop that declares nothing this render is absent from the Tab order.
- The placeholder stop disappears as soon as one real stop is registered.
- A stop whose build throws loses one render and then sits out for two seconds, so the other stops keep working. It is logged.
- Type-ahead is on in the HUD. Letters are map keys only while the map has the keyboard.
- To send the player back to the map from a stop: `Navigation.Blur()`.
- What closing a screen opened from a stop lands on is that screen's choice. A window the player opens to work in (orders, trade, recipes) sets `IsPlayerWindow => true` and closes onto the map. A pick popup (blueprints, cornerstones, newcomers) leaves it false and returns to its HUD line, so the next pending item is at hand; the map then does not say "Map".

## Map keys and tools

For S2 (scanner, bookmarks, range guide, quick readouts) and W1.

- Register through the map, not `InputManager`: `SettlementMap.Keys.Register("settlement.scanner.next", "settlement.bind.scanner.next", handler).AddBinding(Key.PageDown)`. World map: `HexMap.Keys.Register(...)`.
- Such a key is live only while the map has the keyboard, and an active mode is offered it first.
- The cursor: `SettlementMap.Cursor.Position` (a `Vector2Int`, x and y of the game's field grid, where world is x, 0, y). `HexMap.Cursor.Position` (a `Vector3Int`, the game's cube coordinates, capital at 0, 0, 0).
- Move it: `Cursor.JumpTo(position)` moves, brings the camera and reads the tile, interrupting. That is right when a key caused it. `JumpTo(position, announce: false)` moves silently so you can speak your own line.
- Follow it: `Cursor.Moved += position => ...`. Subscribe at load.
- Read a place: `TileReadout.Describe(position)` or `HexReadout.Describe(position)`. The live facts: `TileInfo.At(position)` (field, object on it, hidden glade) and `HexInfo.At(position)`.
- `SettlementMap.Cursor.CoordinatesOf(position)` gives the spoken coordinates, relative to the main hearth. `TileCursor.Home()` is that hearth tile.
- The cursor's own action keys are constants in `SettlementMap.Actions` and `HexMap.Actions`.

## Hex geometry

The world map has one geometry, `HexGeometry` in `src/Map` (arithmetic and tests in `HexMath`). The scanner and every readout that says where something lies must use it and have none of their own. It is ported from the Civ V mod's HexGeom.

- The grid is flat-topped, as measured on screen. The six steps, clockwise: north (0,-1,1), north-east (1,-1,0), south-east (1,0,-1), south (0,1,-1), south-west (-1,1,0), north-west (-1,0,1). Indexes: `HexMath.N`, `NE`, `SE`, `S`, `SW`, `NW`. There is no step straight east or west.
- The layout is one table, `HexMath.Steps`. Names and keys hang off it.
- Keys: Q north-west, W north, E north-east, Z south-west, X south, C south-east. The numpad mirrors them: 7, 8, 9, 1, 2, 3, and 5 reads the current hex. The arrow keys do not move the hex cursor, so Ctrl+arrows and the arrows themselves are free for tools.
- `HexGeometry.Distance(from, to)`: steps.
- `HexGeometry.Path(from, to)`: the way there along the two directions that span it, "2n, 3ne". Empty for the same hex: say your own "here" (`map.hex.here`).
- `HexGeometry.Bearing(from, to)`: distance and the nearest of eight compass points, "5e".
- `HexGeometry.BearingAngle(from, to)`: radians counter-clockwise from east, or null. `BearingInArc(from, to, centre, halfWidth)` with `ArcEast`, `ArcNorth`, `ArcWest`, `ArcSouth` and `QuarterArc` for a directional scan.
- `HexGeometry.Displacement(from, to)`: a `Vector2` of columns (right) and rows (up), raw grid units, for a beep's pan and pitch.
- `HexGeometry.Coordinates(position)`: spoken coordinates relative to the capital, "1, 0.5".
- `HexGeometry.Rank(centre, target)`: tie-break among equal distances, in spoken order. `Within(centre, radius)`: every position in range.
- `HexGeometry.Neighbour(position, direction)`, `Offset(direction)`, `DirectionName(direction)`, `DirectionText("ne")`.
- Directions are short ("2ne") by default and long ("2 northeast") with the player's setting `MapSettings.LongDirections`. Always go through `HexGeometry` so the setting applies.
- K on the world map speaks the way from the cursor to the capital, or the coordinates when coordinate reading (Alt+K, `MapSettings.Coordinates`) is on.

## Readout pieces

- A tile readout is a list of pieces joined with commas. Add one without touching the core: `TileReadout.Add("rainpunk", 460, tile => ...)`. Hexes: `HexReadout.Add("distance", 350, hex => ...)`.
- A piece returns a short phrase or null. It reads the live game each time.
- Order values of the core's pieces are in `TileReadout.Order` (glade 100, object 200, ground 300, impassable 400, blight 450, villagers 500, coordinates 900; 0 is free for a mode's prefix such as "selected") and `HexReadout.Order` (unexplored 100, biome 200, kind 300, coordinates 900).
- By default a piece is skipped under fog (an unrevealed glade, an unexplored hex). Pass `PieceVisibility.Hidden` or `Both` to speak there.
- Pass `transient: true` for a phrase that changes without the tile changing. Ctrl+arrow compares tiles without those.
- A piece that throws loses its own phrase and is logged once.

## Enter on a tile or hex

- `SettlementMap.AddActivator(100, tile => { ...; return true; })`. Handlers run in ascending order until one returns true.
- The core's handler runs last, at 1000. On a tile it does what a click does: `GameInputService.Pick` on the object, which opens the game's panel. On a hex it raises the game's `OnFieldClicked`, as the pointer does.
- Trees (marking) and lakes (fish) belong to S2: register them below 1000.

## Details

- I on a tile or hex (also F1 in the settlement) calls `SettlementMap.OpenDetails(tile)` or `HexMap.OpenDetails(hex)`, which hand the game's live object to `Details.Open` (`src/UI/Tooltips`). One plain line is spoken; anything longer opens the details reader over the map, and Escape returns.
- The object for a tile is `SettlementMap.DetailsThing(tile)`: the glade state under fog, else what stands on the tile, else the ground. For a hex it is the `WorldField`.
- The map writes no details text. A kind that reads wrong is fixed in its renderer.

## Map modes

For S2: placement, moving, roads, tree marking.

- A mode is a class derived from `MapMode`. Start it with `SettlementMap.Modes.Enter(mode)`. One mode is active at a time; starting another ends the first.
- `OnEnter`: arm the game and say what started. `OnLeave(end)`: undo it. `end` is Finished (the mode called `Modes.Leave(this)`), Cancelled (Escape), Replaced (another mode started) or Dropped (the game, a failure, or the map going away). Speech in `OnLeave` may interrupt for every case but Dropped.
- Keys: every map key is offered to the mode's `OnKey(actionKey)` before the map handles it. Return true to take it. So a mode can leave the arrows to the cursor and listen to `Cursor.Moved`, or take `SettlementMap.Actions.Up` and the rest over.
- Keys that exist only in modes: `SettlementMap.Keys.RegisterModeKey("settlement.mode.rotate", labelKey).AddBinding(Key.R)`. They are live only while a mode is active and outrank map and menu keys on the same chord, so a mode can own Tab. Modes share them: register one per meaning, not one per mode. A mode key the active mode does not take (`OnKey` returns false) falls through to the map or menu key on that chord.
- Escape goes to `OnCancel()`. Return true to stay in the mode; otherwise the mode ends as Cancelled.
- `StillValid` is polled every frame while the map screen is the focused screen. Return false when the game has dropped the state the mode stands for. Under a popup it is not polled: check the game's state again in `OnKey` if it matters.
- `Tick()` runs every frame while the map screen is the focused screen.
- While a mode is active the player can still Tab into the HUD. The mode stays active and gets no keys there.

## How the build menu starts placement

- S3's build stop calls `SettlementMap.BeginPlacement(buildingModel)` when the player chooses a building. That blurs the HUD, so the map has the keyboard, and calls the placement starter.
- S2 supplies the starter once at load: `SettlementMap.SetPlacementStarter(model => { SettlementMap.Modes.Enter(new MyPlacement(model)); return true; })`. Return false when the game refuses.
- Until a starter is set, `BeginPlacement` enters `PlaceholderMode`. Delete that class and its strings (`map.placeholder.*`) once the real ones exist.

## Pause and speed

- `GameClock.TogglePause()` and `GameClock.SetSpeed(1..4)` make the same calls as the game's hotkeys and speak the result. Use them rather than the service, so a refusal is spoken.

## Camera

- The cursor moves the camera itself, a little each frame, and holds it on the cursor's place (`CameraFollow`). Nothing is patched. It runs only while the map screen is the focused screen.
- The hold lets go when the mouse drags the map or the game sets a camera target of its own, and waits while the game has the camera locked. Moving the cursor clears the game's camera target.
- A cursor's `Position`, `Describe` and the readouts answer a default or null with no map loaded. They do not throw.
