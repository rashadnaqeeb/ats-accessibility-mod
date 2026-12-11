# Settings, keys and help

How to add a setting or a key so that the mod menu (Ctrl+M), the key list and the key help (question mark) show it. None of those screens is ever edited for it. Code: `src/Settings/`, `src/Input/`, `src/Screens/Mod/`.

## Add a setting

Do it in your area's `RegisterSettings`, which runs before the saved file is read.

1. Make a category under your area's name, with a label from your string table:
   `var category = new CategorySetting("map", "map.settings", localizationKey: "map.settings");`
2. Add settings to it. The second argument is only a fallback; pass the string key there as well.
   `category.Add(new BoolSetting("coordinates", "map.settings.coordinates", true, "map.settings.coordinates"));`
3. Put it in the tree: `ModSettings.Root.Add(category);`
4. Keep the setting in a static field and read `.Value` when you need it. Set the field to null when the module unloads.

The saved name is the path of keys (`map.coordinates`). Do not rename keys once released. Only values that differ from the default are saved, so a default can be changed later.

### The kinds, and how the player changes them

- `BoolSetting`: Enter flips it.
- `IntSetting`: Left and Right change it by its step, with Shift by five steps.
- `ChoiceSetting`: Enter opens the list of choices. Pass a function in place of the list when the choices can change.
- `StringSetting`: Enter opens a line to type in.
- `ActionSetting`: a button; Enter runs it. It may open a screen of yours with `ScreenManager.Current.PushChild(...)`. Set `Value` to have it say where things stand ("Voice, Automatic"). Nothing is saved for it.
- `NullableBoolSetting`: follows another switch until the player changes it. It says "on, inherited" or "on, overridden". Backspace makes it follow again.
- `CategorySetting` inside a category: a group that Right expands.

Act on a change at once through the setting's `Changed` event, or just read the value live.

### What the menu does with them

- `Hidden = true`: never shown. For state your own editor saves (the scanner's custom categories). Give it a label all the same: a reset names it.
- `VisibleWhen = () => ...`: shown only while the function says so, asked on every render.
- `Inline = true` on a category: its settings are shown in the parent's group, without a heading of their own.
- `SortPriority`: lower comes first. Equal ones keep the order they were added in. At the top level speech is -100, announcements -50, "General" 50, the per-control details 100; leave yours at 0.
- A category whose only shown setting is a switch with the key `enabled` is read as one switch under the category's name ("Season changes, on"). Use it when each thing may get more settings later.
- A category with nothing to show is left out.

### A part of the tree that changes while the menu is open

Add, remove or relabel (`LabelProvider`) settings at any time: the menu reads the tree on every render. After adding or removing, call `ModSettings.Reindex()` and `ModSettings.MarkDirty()`.

### Reset

Every top category ends with a reset, and the last Tab stop resets all of them. The question lists every changed setting by name, hidden ones too, so nothing a player made is lost unannounced. Your code must cope with its settings going back to default while the mod runs.

## Add a key

In your area's `RegisterInput`:

`InputManager.Register("trade.offer", "economy.bind.offer", InputCategory.UI, Offer).AddBinding(Key.O, ctrl: true);`

For a map key use the map's `Keys.Register` (see `docs/map.md`).

That is all. The action is then listed under "Key bindings" in its category, can be given another key, is saved, and shows in the key help while it is live. The label should read well before a key: "Next scanner item: Page Down".

### Rules for keys

- Two actions of one category may not share a key. Two categories may: the focused screen decides which one is live.
- An "everywhere" (Global) key must not be used in any other category, since it is always live. The same goes for the keys that work anywhere in a settlement (`SettlementAnywhere`) or on the world map (`WorldMapAnywhere`), except that these two may share a key with each other.
- A default key added in a later version may be one a player has given to another action. At load the new default then gives way to the player's key.
- A Ctrl or Shift version of the same key on the same action is a variant (Shift+Left is Left in large steps). It is not listed on its own, and it moves along when the player picks a new key.
- The menu keys, building panel keys and "everywhere" keys cannot be plain letters, which search in menus. Punctuation, digits and keys with a modifier are free.
- `.Fixed()` makes an action's keys unchangeable: it is not in the key list, and no other action can take its keys. The menu keys, the arrow and Page keys and the numbered bookmarks are fixed. Letters and punctuation stay changeable, because their place differs between keyboards.
- Ctrl+M can be changed but never left with no key.

## Key help

The question mark opens and closes it, anywhere except in a text field, in the scanner's search prompt, or in the middle of a type-ahead search, where it is text. It is bound to the typed character (`new CharBinding('?')`), not to Shift+Slash, so it works on every keyboard layout; held down, it fires once. The key that types it runs nothing else in that press, even if its place on the keyboard has a command (Shift+Minus on a German keyboard). A screen that is a line to type into sets `TakesTypedText`.

The help reads the registered actions, the live bindings the dispatcher uses, and the focused control:

- actions that belong together share a line ("Move cursor: arrow keys"): give fixed ones the same label, and others `.HelpAs("area.bind.both")`;
- one closed group per live category, with the focused screen's own first, in a single list that ends with the Escape line and the Tutorial and Read me buttons;
- a key that another category has taken at that moment is left out;
- Backspace, Space, Enter and the table keys are listed only when the focused control answers them, Escape only when the screen closes on it.

A `UI` category action of your own is listed on every menu. If it belongs to one screen only, give that screen an input category of its own.

F9 (speech reset) is never listed (`KeyHelp.Unlisted`).

In the mod menu, "Help" offers the tutorial and the read me, which open on GitHub in the browser (`DocsScreen`). They no longer come with the mod.

## Speech

- Voice: "Speech", "Voice" in the settings. The list has Automatic, then screen readers, SAPI and the other kinds of voice, and the clipboard.
- Rate, pitch and volume are shown only while the voice in use takes them. A screen reader does not.
- F9 goes back to Automatic at full volume (the rate is kept) and looks for a screen reader again.
- When Loadstar cannot speak, the mod tries plain Prism, then SAPI directly, then the clipboard. The voice list then has Automatic, SAPI and the clipboard.
- To force one: a file `speech-backend.txt` in the plugin folder with `loadstar`, `prism`, `sapi` or `clipboard`.
- Debug builds: `SpeechManager.Describe()` tells the backend, the voice and where the last line went, also while muted.

## The start-up line

The first load of a launch says "Stormwatcher" and the version, the same line as the top of the mod menu. A reload says nothing.

## The update check

Once per launch, a release build asks GitHub for the latest release and says "A mod update is available. Please run the installer." or "Mod is up to date". The switch is under "General". A debug build never asks by itself.
