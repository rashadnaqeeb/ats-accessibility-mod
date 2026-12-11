# Writing a screen

How to make one of the game's views readable. Read `docs/design.md` first. This page says which pieces to use and how.

## The idea

- A screen is a class that says three things: when it is showing, what it contains, and how Escape leaves it.
- "What it contains" is declared fresh from the live game view every time the mod needs it (several times a second). Declare nodes; keep nothing. Every label and value is a closure that reads the game at the moment of speaking.
- Every action presses or sets the game's own live control. A screen never calls the service a button would have called.
- Focus follows the game object a node was made from, so when the game rebuilds a list under the player, focus stays on the same thing.

## Before you write

1. Open the game's view class in `~/ats-rig/game-source` and read it: its fields, what `Show` or `SetUp` does, what each button's listener does.
2. Look at a `/gui` dump of the live view if the layout matters (which texts sit beside which control, what is hidden). See "Trying it in the game".
3. Decide the stops: each part of the view a sighted player sees as one block is one Tab stop.

## A popup

The game has 66 popup classes, all subclasses of `Popup`. A popup is covered by registering a `PopupScreen<T>` (or a subclass of it) for its class; nothing else counts as covering it. A popup with no such screen is not read, and while it is on top every mod screen under it stands aside, so the game keeps its own keys there.

### A message with buttons: one line

If the popup is only texts and plain controls, register the base class as it is, from your area's `<Area>Registration.RegisterScreens`:

`ScreenManager.Register(new PopupScreen<DLCLandingPopup>(title: p => p.headerText));`

It reads the popup's shown texts as lines and its shown controls as nodes, in the order the popup holds them. The options:

- `title`: the popup's own title text. It is spoken as the screen's name when the popup opens, and focus lands on the first thing under it. Most popups keep their title in no field, as a child of their content object named "HeaderText" or "Header"; that one is found by itself, so pass `title` only when the title is somewhere else (`PopupScreens.Header(popup, "Name")` finds a child by another name).
- `titleKey`: a string of yours to use as the name, when the popup shows no title.
- `close`: the control Escape presses, when the default is wrong (see "Escape").
- `content`: the object to read, when the popup's content object also holds things that are not the popup's own.
- `keepPlace: true`: reopen on the control the player was on. For a popup the game hides and shows again around another one.

A close cross that nothing names is read last, as "Close". Good slots and effect slots are read as lines ("10 Planks", "Box of Tools: 6") with their details on Space.

Use this only when what it reads is what a sighted player understands from the popup. Look at the `/graph` dump: if a slot reads as a bare number, or an icon's meaning is lost, write a subclass.

### Anything else: a short subclass

```csharp
public sealed class NewcomersScreen: PopupScreen<NewcomersPopup> {
	public NewcomersScreen() : base(titleKey: "choices.newcomers.title", close: p => p.hideButton) { }

	protected override void Build(GraphBuilder b, NewcomersPopup popup) {
		b.BeginStop("groups");
		foreach (var slot in popup.slots) {
			if (!GraphBuilderControls.Shown(slot)) continue;
			b.Button(slot.button, () => Describe(slot));
		}
		b.BeginStop("buttons");
		b.Button(popup.hideButton);
	}
}
```

- `Build` gets the live popup. Declare from it, top to bottom.
- The base class finds the popup in the game's popup list, makes the screen active while the popup is shown, puts it at the right height in the stack when popups are stacked, and removes it when the popup closes. You write none of that.
- You can mix: declare the special parts yourself and let a reader do the rest (see "Reading a part of a view").

## A view that is not a popup

Building panels, the embark view, tooltips that take over, the key binding prompt: use `ViewScreen<T>` with the game's view class.

```csharp
public sealed class HearthScreen: ViewScreen<HearthPanel> {
	protected override HearthPanel Locate() => PreviewPanel.currentPreview as HearthPanel;
	protected override bool IsShown(HearthPanel panel) => panel.IsActive();
	protected override void Build(GraphBuilder b, HearthPanel panel) { ... }
}
```

- `IsShown`: how the game itself knows the view is up (an active content object, a private `shown` flag). Required.
- `Locate`: where the view object is, shown or not. Required. Take it from where the game already holds it: a static, a field of a controller, a child of a popup. It is called at most twice a second while the view is missing and not again once found. Search the scene (`Object.FindObjectOfType<T>(true)`) only when nothing holds the view, and then only in the scene that has it.
- `Layer`: `Layers.Panel` by default. Use `Layers.Overlay` for something the game shows over popups.
- `Resolve`: override it instead of `Locate` when the game swaps the view object and holds the current one in a cheap place, and read that place every frame: `protected override BuildingPanel Resolve() => PreviewPanel.currentPreview as BuildingPanel;` (`Locate` must still be written; return the same thing.)
- A view can stay up while the game runs a map mode started from it (moving a building, picking a place on the map). The map needs the keyboard then, so `IsShown` must answer false while the mode runs (`GameMB.ModeService`): the screen stands aside, the map screen under it has the keys, and the screen comes back when the mode ends.
- `Subject`: when one view serves many things in turn (a building panel moved on by "next building"), return the game's object it is showing now. When that object changes the screen starts afresh in place: its name is spoken again and focus goes back to the top, and the screen under it is not read in between.

## Declaring content

`GraphBuilder` builds the screen. The extension methods in `ATSAccessibility.UI.Controls` add one live control per line.

### Stops, lists, names

- `b.BeginStop("name")`: start a Tab stop. Everything added until the next `BeginStop` belongs to it. Up and Down move inside a stop; Tab moves between stops.
- `b.PushContext(label, Loc.T("common.role.list"))` ... `b.PopContext()`: names a block. The name is spoken once, when focus enters it.
- `b.PushList(label)` ... `b.PopContext()`: the same, for a block that may be one line or several: it says "list" only with two or more lines. Building panel sections use it.
  A stop of two or more lines that no context names gets one of no name, "list", by itself (`GraphBuilder.ListUnnamedStops`), so Tab into it never sounds like a lone control. Naming the stop is still better.
- `b.StartRow()` ... `b.EndRow()`: controls side by side, moved through with Left and Right.
- `b.SetStart(id)`: where focus lands first (for example the picked tab).
- `b.BeginGroup(id, GraphNodes.Group(label))` ... `b.EndGroup()`: a tree section that Right expands and Left collapses. Enter does both too, unless the header has an activation of its own (a recipe line that Enter switches on and off).
- Tables: `GraphSheet` (see its class comment). Use it when rows have columns the player reads and compares. Never for values the player changes: see "Values the player changes".

### One control, one line

Each of these skips a control that is null or that the game is not showing (inactive, under a fully transparent CanvasGroup, or on a switched-off Canvas: `GraphBuilderControls.Shown`), so list every control the view has. Each returns the node for adjusting in the same line.

- `b.Button(control)`: Unity `Button`, the game's `ButtonAdv` and `MultiButton`, `AmountButton`, anything with a click handler. Enter is the left click. Backspace is the right click when the control is a `MultiButton` with a right listener.
- `b.HoldButton(chargedButton)`: a `ChargedButton`, which the game makes the player hold down. Enter must be held too.
- `b.Toggle(toggle)`: Unity `Toggle`, the game's `ToggleButton`, `ToggleMultiButton` and `MasterToggle` (on, off or mixed).
- `b.Toggle(button, () => isOn)`: a plain button the view treats as a switch.
- `b.Slider(slider)`: Left and Right step it, Shift for a large step. Pass `value:` when the game shows the number its own way.
- `b.Stepper(label, value, minusButton, plusButton)`: a number between a minus and a plus button. Left and Right click the game's buttons; with Shift or Ctrl it is the game's own Shift or Ctrl and click (see "Clicks with Shift or Ctrl").
- `b.Dropdown(dropdown)`: Enter opens the options as a list starting on the current one.
- `b.TextField(inputField)`: Enter starts typing in the game's own field (see "Typing").
- `b.Tab(tabsButton)`, `b.Tab(animatedTab, panel)`, `b.Tab(button, () => picked)`: tabs and category buttons.
- `b.Choice(button, () => picked)`: one of several exclusive buttons (a camp's cutting modes, an upgrade's perks). It says "selected" while picked.
- `b.Text(tmpText)`: a line of the game's text. Skipped while hidden or empty.
- `b.Line("key", () => text)`: a line you compose from the game's models and your strings.
- `b.Line(slot, () => text)`: the same for a line that stands for a game object which is not a control (a slot, a row): it takes that object's identity, so focus follows the object. Without the text it is every shown text under the object, joined.
- `b.Good(goodSlot)`, `b.Effect(effectSlot)`: the game's two commonest slots as lines, "10 Planks" and the effect's name and amount, with details on Space.
- `b.LabelValue(labelValueSlot)`: a label and its value from one of the game's statistics lists, "Production time: 00:30".
- `ControlNodes.Effect(effectSlot)`: an effect slot in a building's panel, in the same words as `b.Effect`. Enter presses the slot's preview button where the game shows one. Add it with `b.AddItem`.
- `b.Dialogue(bubbleObject, popup)` or `b.Dialogue(popup, "Dialogue")`: the speech bubble a popup opens with, as one line.
- `b.Close(popup.closeButton)`: a dialogue's close button, last; a cross with no name reads "Close". A window with Tab stops has none: Escape is enough.

The second argument of most is `label`: a closure giving the name. Leave it out and the control is named as on screen: the text inside it; for a toggle, slider, dropdown or text field with none, the text beside it in its row; else a text field's placeholder; else its tooltip's name. Pass it when that is wrong or when the name should say more: `b.Button(slot.button, () => slot.nameText.text)`. A picture button with no tooltip has no name at all and would be a silent node: always pass a label for those.

Adjusting a node, chained after any of the above:

- `.WithValue(() => text)`: a live value spoken after the name ("Change Profile, Default"). A value that changes while focused is spoken.
- `.WithThing(() => model)`: what Space reads, for a thing of the game's (see "Details"). It also says what the thing does. `.WithDetails(action)` is for anything else, such as `Details.OfText(...)`. Import `ATSAccessibility.UI.Controls` in the file, as every screen does for the one-line methods.
- `.WithRightClick(control)`, `.WithModifiedClick(control, ClickModifier.More)` or `.WithSecondary(action)`: what Backspace does, when the factory cannot see it. The first two take a result to say after the click (`.WithModifiedClick(button, ClickModifier.More, () => text)`); without one the node says its state line, as after Enter.
- `.WithLiveName()`: the name is spoken again when it changes under the focus (a slot that fills). Not for a name that changes by itself all the time.
- `.Pressing(control)` or `.Pressing(control, ClickModifier.More)`: make Enter click this control, for a node that was not built over it.
- `.WithPrice(goodSlot)`: the price a good slot shows, after the name ("Reroll, 10 Amber").
- `.WithResult(() => text)`: what to say after a press the control took (see "Saying what a press did").
- `.WithRefusal(() => reason)`: when the press is refused, say why instead of "Unavailable": the game's own reason where it shows one ("Not enough Amber"), else a few words of the mod's own in the game's terms ("No charges left"). Return null when that reason does not hold, so other refusals fall through. Put it last in the line.
- `.WithAnswer(state => text)`: say more in answer to a press or a step. It is given the node's own answer and stays silent when the node does, as after a refusal ("off, 230 citadel resources").
- `.WithDeadClick(() => reason)`: for a control whose click the game takes and answers only with its failed sound. The reason is asked before the press and spoken as the refusal after it. Return null when the click will do its job.
- `.With(part)`: any other announcement part (`GraphNodes.SelectedPart`, `GraphNodes.TooltipPart`).
- A node of your own where Backspace deletes typed text (a line the player types into the mod, not a game field) sets `SecondaryRepeats = true`, so holding Backspace keeps deleting. A right click never repeats.

A node that is not over one control: build it with `GraphNodes` (`Button`, `Toggle`, `ChoiceOption`, `Text`, `Heading`) and add it with `b.AddItem(id, node)`. Its actions must still press game controls: `ControlNodes.Click(control)` and `ControlNodes.RightClick(control)` press and speak the refusal, and `Set` changes a value.

Other node factories in `ControlNodes`: `ButtonOrLine(button, pressable, label)` for a slot whose button the game switches on and off, and `TypedStepper(label, value, minus, plus, field)` for a number that Left and Right step and Enter types.

### Saying what a press did

A node speaks when focus lands on it and when one of its live parts changes. A press that changes something elsewhere says nothing by itself: the player hears the game's click and no more. Say the result:

- `b.Button(popup.rerollButton).WithResult(() => Names(popup))`: asked right after an Enter the control took, and spoken. A refused press says "Unavailable" and no result. There is a form that reads something just before the press (`.WithResult(() => before, was => text)`), for a result that names what the press removed, and one for a line that is not over the control it presses (`.WithResult(control, () => text)`).
- A pick popup (blueprints, cornerstones, orders) fills the same slot objects with the next pick. Focus identity is the slot, so focus has not moved and nothing is read: the player would not know the options changed. `.WithPick(slot, shown, offer, name, line, first)` on an option's node says "Picked: name", and when another pick follows at once, the option now under the focus. See its comment in `ControlNodes`.
- A text that counts down or up by itself (a timer, a progress count) must not be a live part, or it is spoken at every tick: `.WithValue(() => timerText.text, live: false)`. It is then read when focus lands on the node.
- For words composed from several pieces use `Spoken.Join(a, b, c)` (empty pieces drop out), `Spoken.Texts(object)`, `Spoken.Good(slot)`, `Spoken.Goods(slots)`, `Spoken.Effect(model)`.
- A good's bare name is `Spoken.GoodName(good)`; "3 Planks" is `Spoken.Good(good)`. `Details.NameOf(good)` includes the amount, so it is not a name for a label that states the amount itself.

### Values the player changes

Left and Right change the value of a focused node that has one (a slider, a stepper, anything with `OnAdjust`), before any navigation. Shift is a large step. Ctrl is the same step with Ctrl held, for the game's "by five" where the step clicks a game button. There are no Plus and Minus keys.

Such a node takes Left and Right for itself, so it never goes in a table row, where it would block the way between columns, and never beside another control in a `StartRow`. Give each changeable value a line of its own:

- in a plain list (the options pages: one setting per line), or
- under a tree group that Right expands and Left collapses.

The example to follow, a building's recipes. The recipes are a list. Each recipe is one line, a group: Enter turns the recipe on or off, Right expands it. Under it, one line each: its priority (a stepper), its limit (a stepper), its ingredients. Up and Down move between lines; on the priority line Left and Right change the priority; on the recipe line Left collapses it.

```csharp
foreach (var slot in panel.recipeSlots) {
	if (!GraphBuilderControls.Shown(slot)) continue;
	var recipe = ControlNodes.Toggle(slot.toggleButton, () => slot.IsOn(), () => slot.nameText.text);
	b.BeginGroup(ControlNodes.Id(slot), recipe);
	b.Stepper(() => Loc.T("buildings.recipe.priority"), () => slot.prioPanel.counter.text, slot.prioPanel.minusButton, slot.prioPanel.plusButton);
	b.Stepper(() => Loc.T("buildings.recipe.limit"), () => slot.limitPanel.input.text, slot.limitPanel.minusButton, slot.limitPanel.plusButton);
	b.EndGroup();
}
```

(The member names in this example are placeholders: take the real ones from the view class.) A group header may be any node, so it can be a toggle; the announcer adds "expanded" or "collapsed".

### Identity

- The one-line methods give each node the identity of its control: focus follows the control object.
- For `b.AddItem`, use `ControlId.Referenced(gameObjectOrModel, "area:kind:" + stableKey)` when a game object stands behind the node, and `ControlId.Structural("area:name")` when none does.
- Never key by list position when rows can come and go: the next row would silently take over the focus. Key by the row's object.
- Several nodes may share one game object as their reference (a recipe's header, priority and limit lines), as long as their keys differ: focus stays on the line it was on, and follows the object if all of them move.

### Reading a part of a view

`ViewReader` declares everything shown under one object: texts as lines, known controls as their nodes, a control's name text spoken with the control and not again. It is how the one-line popup screen works, and a subclass can use it for the plain part of a view:

```csharp
Reader(b, popup)                       // in a PopupScreen; or new ViewReader(b)
	.Skip(popup.closeButton)           // declared elsewhere, or not wanted
	.On<GoodSlot>(slot => b.Button(slot.button, () => Describe(slot)))   // a slot class: you declare it
	.Use(popup.speedSlider, ControlNodes.Slider(popup.speedSlider, null, () => popup.speedText.text))
	.Read(popup.listParent);
```

- `On<T>` is the important one: when the reader meets an object with the game component `T`, it calls you and does not read inside. Give every slot class a handler.
- `At(object, () => ...)` does the same for one particular object (a row you want as one line).
- It never reads inside a control: a button is its name and nothing more. A button that holds more than a name (a slot that is itself a button, with a price and a state inside) needs an `On<T>` handler or its own line.
- It reads only the object you hand it. Do not point it at a canvas or a HUD.
- It leaves out: hidden and transparent objects, switched-off canvases, scrollbars, and buttons nothing names. A progress bar is not a control; the text it carries is read as a line.

## Pressing and setting

All in `ATSAccessibility.UI.Controls`. The one-line methods already use them; you need them only for a node you build yourself.

- `Press.Left(control)`, `Press.Right(control)`: a real pointer click through Unity's event system. Returns false when the control could not be used; then call `ControlNodes.Refuse()`, which says "Unavailable", or "Locked for now" while a tutorial runs. A key that presses a control outside any node gives its reason with `ControlNodes.Refuse(() => reason)`.
- `Press.CanPress(control)`: shown, enabled, not blocked from above (the tutorial's locks), and its own gate open.
- `Press.Usable(control)`: what a node's `enabled` should be: `CanPress`, or the control is not shown at all. A control the game hides is going away with the next render and must not be read as "disabled" meanwhile. Combine your own conditions with it (`model.CanConstruct() && Press.Usable(slot.button)`).
- `Press.Hold(chargedButton)`: for hold-to-confirm buttons.
- `Set.Slider`, `Set.SliderStep`, `Set.Dropdown`, `Set.Text`: write through the Unity control so the game's listeners run.

Facts about the game's controls that decide what works:

- `ButtonAdv` does not fire `Button.onClick` and ignores `interactable`: it asks its own `CanInteract`. A refusing one is still clicked, so its failed-click sound plays.
- Some views lock a button by disabling the `Button` component, not `interactable`. `Press.CanPress` covers both.
- The game's search boxes and their clear buttons are left out: typing finds things better. Where the game fills one itself (the recipes window opened for one good), empty it and land on the result in the whole list.
- A name field acts when its edit ends, not per letter. An amount field acts per letter.
- A dropdown may refuse a pick and put the old value back (a locked difficulty). The live value says what happened.

### Clicks with Shift or Ctrl

The game's click handlers ask its input service, at the moment of the click, whether a modifier is held: ten at a time on a recipe limit, "apply everywhere" on a priority, "all workers" on a worker slot, the next priority on an ingredient. The mod can send such a click without the key:

- `Press.Left(control, ClickModifier.More)` (Shift by default), `ClickModifier.Control` (Ctrl), `ClickModifier.Alternative` (Alt). For the length of that one click the game's input service answers that the modifier is held, so the game's own handler takes its modified path. The mod writes no game state.
- A stepper's large step (Shift and Left or Right) already is `ClickModifier.More`. Ctrl and Left or Right is a plain click with Ctrl really held, which the game reads itself.
- For a button, give the modified click to Backspace with `.WithModifiedClick(control, ClickModifier.More)`, or to a key of your own.
- During a click sent with a modifier the game sees that modifier only, whatever the player really holds (Shift held for the large step does not leak into a Ctrl click). A plain click (`ClickModifier.None`) lets the keys the player really holds through: that is how Ctrl and Left or Right reaches the game. Read the view's handler to know what each modifier means there, and say it in your key help.

## The game's pick rings and amount pickers

The game has small widgets that pop up under the mouse and take it over. They are covered already, in `src/Screens/Common/PickerScreens.cs`, whoever opens them. Your screen only presses the slot that opens one; the widget's screen takes the focus and gives it back when the widget closes. Do not declare their content in your screen.

- The ring of alternative goods (`GoodsMenu`: a glade event's or the poro's requirement that takes one of several goods). Each good reads its name, the amount needed and the amount in storage ("Stone 20, 36 in storage"). Enter picks it. The game has nothing to click here: it marks the good under the mouse and watches the raw mouse button. So the mod sends the slot the pointer through the event system, which marks it, and then runs the ring's own click handler, which takes the marked good, refuses a locked one with the game's failed sound (the mod says why: selected already, or picked in another slot), and closes the ring. `docs/design.md` lists the other places where the mod calls a view's handler instead of pressing a control.
- The ring of alternative ingredients (`IngredientsMenu`, from a recipe's ingredient slot). Each ingredient is a switch: Enter allows or forbids it. Right or Backspace is the game's Shift and click, which moves its priority one step round 0 to 3; Left goes the other way (three such clicks).
- Every ring built on `RadialMenu`: a worker slot's species (`RacesMenu`, with "Remove worker"), the cornerstone forge's hook, effect and picture rings, a port's building category. One screen serves them all. The picked choice says "selected"; a species reads its name and how many are free.
- The storage good editor (`SimpleStorageGoodSlotTooltip`, a right click on a good in the main storage's grid view): the amount to keep back as a switch and a number, and tracked on or off, under the game's own labels.
- The build menu's list of buildings (`BuildingsSmallListTooltip`). Title: the category. Enter on a building is the left click (the game starts placing it and closes the list, and the keyboard goes to the map), Backspace the right click, Space its details.

For another widget of this kind (a `Tooltip` subclass the game keeps in its tooltips service), derive from `TooltipScreen<T>`: it finds the instance and is active while the object is on. Put it in `PickerScreens.cs`, with the others.

## Typing

`b.TextField(field)` is all a screen does. On Enter the game's own field gets the real keyboard focus and the mod's keys stand down:

- The mod speaks "Editing name, text", then each typed or deleted run, the character under the caret when it moves, and the result when the edit ends.
- Enter confirms and Escape puts the old text back: the field does both itself, and the game's listener decides what the text does. The result is spoken once: a number typed in one go and just echoed is not said again on Enter.
- A field of several lines has no confirming key; there Escape ends the edit and keeps the text.
- A field the game focuses by itself (its "auto focus text boxes" option) is put down again at once. An edit always starts with the player's Enter.

To test without a keyboard: Enter on the node, set the field's `text` by eval (the change is echoed), then call `DeactivateInputField()` on it.

## Details (Space)

Space (or Shift+I) on a node runs its `NodeVtable.OnDetails`. A screen never writes tooltip text and never speaks details itself. It sets the slot from `ATSAccessibility.UI.Tooltips.Details`, usually with `.WithDetails(...)` on the node:

- `Details.Of(model)`: the node shows a thing the game has an object for. Pass the game's own object as is: `GoodModel`, `Good`, `GoodRef`, `GoodsSet`, `BuildingModel`, a live `Building`, `RecipeModel`, `EffectModel`, `RaceModel`, `NeedModel`, `OrderModel`, `OrderState`, `OrderPickState`, `TraderModel`, `TraderVisitState`, `RelicModel`, a live `Relic`, `ModifierModel`, a seasonal effect model, a map object, a villager.
- `Details.Of(() => slot.model)`: the same when the object under the node can be replaced: it is looked up when the key is pressed.
- Context wrappers, where the page should show live numbers for a pair: `new PerkDetails(effect, perkState)`, `new BuildingPerkDetails(perk, building)`, `new RaceNeed(race, need)`, `new RaceResolveEffect(race, effect)`, `new OrderObjective(logic, objectiveState)` (namespace `ATSAccessibility.UI.Tooltips.Renderers`).
- `Details.OfControl(control)`: whatever the game's own tooltip shows for a live control. This is the default every one-line control method sets, so a node built from a game control needs nothing. Override it with `Details.Of(model)` when the screen knows the model: the page is then richer and follows the game live.
- `Details.OfText(() => text)` or `Details.OfText(() => header, () => body)`: plain text the screen already has.

What the player gets: one plain line is spoken at once. Anything longer opens the details reader, a child screen: Up and Down move through the lines, Space or Enter on a line that names another thing opens that thing's page, Escape goes back one page and finally to the node. The screen does nothing for any of this.

Rules:

- Do not build details text in a screen. If a thing has no renderer, or a page lacks a fact the game shows, change the renderer in `src/UI/Tooltips`.
- Do not call `Details.OpenControl` from a label or on every frame: it may show the game's tooltip for a moment. It belongs on a key press. `Details.NameOf(thing)` and `Details.NameOfControl(control)` are cheap and safe in a label; the second names an icon-only button from its tooltip, and the one-line control methods already use it.
- Opening details answers a key press, so it interrupts speech. Nothing else about details speaks on its own.

## Escape

A screen's Escape presses the view's own close control.

- `PopupScreen` default: the button the game itself presses on Escape (the one carrying `BackableButton`), else the click catcher behind the popup when the game lets a click there close it.
- Many popups' close buttons do more than hide (release a time lock, save). Calling `Hide()` skips that. If the default is not the right button, pass `close: p => p.closeButton`.
- A view with no close control that takes the game's Escape itself (it implements the game's `IBackable`: building panels, the pick rings, and the popups that swallow Escape) is sent its own `Back()`, exactly what the game's Escape does to it.
- A popup the game does not let the player leave already ends up doing nothing, or what the game does (a refusal sound).

## Type-ahead

Letters typed on a screen search the focused Tab stop and land on the best match. A letter that takes the search past everything in the list is not searched anew: the search says nothing matches, stays on its hit, and keeps that letter aside (further letters join it, so typing a word that is not there never wanders off elsewhere). While a search is live, Backspace takes the last letter off and searches again (held, it keeps deleting; with nothing left it says "Search cleared"); it never right-clicks then. Backspace takes the letters that matched nothing off first. A search stays live for two seconds after the last letter typed or taken off, or the last step through its results; after that Backspace is the right click again, and the next letter starts a new search. Space types a space into the search only within 0.2 seconds of the last letter typed or taken off; later it reads the details, and Shift+I reads them at any time. A screen does nothing for any of this.

## Speech

- Terse: the name, then the value. Role words ("button") and positions are added by the control type and the announcer, and are settings: do not write them into labels.
- Pass the game's text through raw. The speech layer strips rich text and names icons. Never clean tags yourself.
- Only speech that answers a key the player just pressed may interrupt (`Tts.Speak(text, interrupt: true)`): moving focus, the result of a command. Everything the game starts queues: a popup it opens by itself, a value changing under the focus, an event. `Tts.Speak` queues by default and the navigator follows this already; a screen rarely calls `Tts.Speak` at all.
- State changes are spoken by the node: the value part is live, and an activation speaks the node's state line. Do not add your own "now on" speech.
- A button that goes disabled because the player pressed it stays silent; you need do nothing.
- A screen says its name when it opens. It does not say it again when focus comes back to it from something that was over it (its own dropdown list or details, a popup or picker opened from it): then only the control focus returns to is read, without the list, group or tab it sits in. A screen that comes back with nothing focused (the map) does say its name.

## Layers

`Screen.Layer` decides which screen is on top. Use `Layers`:

- `Layers.Base` (0): the scene itself. Main menu, settlement, world map.
- `Layers.Panel` (10): panels docked on the scene.
- `Layers.Popup` (100): popups. `PopupScreen` adds the popup's place in the game's own order.
- `Layers.Overlay` (150): what the game shows over popups.
- `Layers.Mod` (200): the mod's own menus.

A popup or view screen is `Exclusive`: the keys of the scene under it are off while it is up.

## Files, strings, keys

- A screen: `src/Screens/<Area>/<Name>Screen.cs`, namespace `ATSAccessibility.Screens.<Area>`. Small screens of one family may share a file.
- Register it in `src/Screens/<Area>/<Area>Registration.cs`, in `RegisterScreens`. One instance per screen.
- Strings: `assets/locale/en/<area>.json`, keys starting with the area name. Speak them with `Loc.T("area.key", new { name })`. See `docs/strings.md`; run `python3 tools/strings/loc.py check` before committing.
- Keys: the keys every menu shares exist already (arrows, Tab, Enter, Backspace, Space, Home and End, Escape, letters; Shift and Ctrl with Left, Right, Enter and Backspace). A screen needs a key of its own only for something no control stands for. Register it in the same file's `RegisterInput` with `InputManager.Register("area.action", "area.bind.action", InputCategory.UI, handler).AddBinding(Key.X)`.
- Everything a screen hooks must be undone when the module unloads. A screen that only declares content hooks nothing.

## Checking your work

- `dotnet build`, `dotnet test`, `python3 tools/strings/loc.py check`.
- No field on the screen holds game state. A reference to the view object is fine; a copied list, count or text is not.
- No call to a game service that a visible control would have made.
- No English in code.
- Controls the view hides are not declared (the one-line methods see to it; your own loops must check `GraphBuilderControls.Shown`).

## Trying it in the game

`CONTRIBUTING.md` says how to get a build into the game. With the dev server on:

- `/graph` prints the focused screen as it would be spoken, one line per node. It is the fastest way to see a whole screen.
- `/gui?path=<ViewName>` prints the game's live view: its texts, its controls and what is hidden.

Check every time:

- A popup the game opens by itself is announced without cutting off speech.
- Escape closes it, and focus returns where it was.
- A disabled control says "disabled", and refuses with its reason (the game's words where it has them, else the mod's own), else "Unavailable" ("Locked for now" during a tutorial). Left and Right on a value that is at its end stay silent.
- Nothing is read twice.

## Changing the shared code

If a control kind has no factory, a factory names a whole class of rows wrongly, or the reader mishandles something, fix it in `src/UI` rather than working around it in your area. A helper that only your area needs stays in your area.
