# Details and tooltips

What the player hears on Space or F1.

## The parts

- `Details`: the entry point for screens. `Details.Of(thing)`, `Details.OfControl(control)`, `Details.OfText(...)` give the action for `NodeVtable.OnDetails`. `Details.Open` and `Details.NameOf` are for callers with no node (the map).
- `DetailsScreen`: the reader. A child screen with one line per node. Space or Enter on a line opens what the line names. Escape goes back one.
- `DetailsDoc`: the lines of one page, written by a renderer.
- `DetailsRenderer`: one per kind of thing, under `Renderers/`, listed in `DetailsRenderers`.
- `TooltipReader`: from a live game control to the thing its tooltip shows.
- `Icons`, `TextLinks`: icon tags in game text to names and to links. The cleaning itself is `src/TextUtil.cs`.
- `GameData`: safe access to the game's settings, texts and time format.

## Writing a renderer

A renderer takes the game's own typed object and writes what the game's tooltip or panel shows for it.

1. Read the game's view for the thing first (its tooltip class, its panel, its encyclopedia preview). Write the same facts in the same order.
2. Read live, on every call. Keep nothing in fields. The page calls the renderer again twice a second while it is open, so keep it cheap.
3. `Name` is the short localized name, used as the label of links. The page's first line is `Title`, which is the name unless overridden. `Render` writes the lines after it.
4. Text from the game goes in raw, markup and icons included: `doc.Text(model.Description)`. It is cleaned when spoken, and goods named by icons in it become links without any work. Things the text names in words can be passed as `doc.Text(text, things)`: each paragraph links the ones it says.
5. Each fact is its own line. `doc.Fact(label, value)` writes "label: value" and nothing when the value is empty. `doc.Line(text, things...)` links the line to the things it names. `doc.Link(thing)` is a line that is the thing's name. `doc.List(label, things)` is one line that lists several, each a link ("Needs: Planks, Bricks"); never join names and collect links by hand.
6. A thing is linked by passing the game's object itself (a `GoodModel`, a `BuildingModel`, an `EffectModel`). Space on the line opens that thing with its own renderer. Link everything a line names that has a renderer. A line given links of its own gets no icon links on top.
7. Every word the mod adds is a string in `assets/locale/en/tooltips.json`, key `tooltips.<kind>.<what>`. Prefer the game's own text keys (`GameData.Text(key, args)`) where the game has the label already: they are translated.
8. Work from anywhere: a renderer may be called at the main menu, on the world map or in a settlement. Guard settlement services with `GameData.InSettlement`.
9. No English in code, no tables of names, no caching of anything the game can change.

10. `doc.Heading(text)` names the lines after it. Use it where the game's view has a heading over several lines. The lines that belong to no heading come first, or after `doc.EndSection()`.

`GoodRenderer` is the example to follow.

## Testing

Debug builds have `ATSAccessibility.UI.Tooltips.DetailsDev` for the dev server's eval:

- `DetailsDev.Page(thing)`: the page as text, links in square brackets.
- `DetailsDev.Control(path)`: the page for the game object at a hierarchy path.
- `DetailsDev.Clean(raw)`: a string as spoken.
