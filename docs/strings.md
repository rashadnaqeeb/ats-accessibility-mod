# Strings

Every text the mod speaks is in `assets/locale/en/<area>.json`. Text that comes from the game is already translated and is never added there.

The tools need Python 3.9 or later and nothing else. Run them from the repo folder. On Windows, type `py` instead of `python3`.

## Add a string

1. Add it to your area's English table: `"trader.sell.row": "{good}, {stored} stored"`. Keys are unique across all tables, so start each with its area name.
2. Variables have names in braces. Format numbers in code before passing them: `{price:F2}` does not work.
3. Speak it with `Message.Localized("trader", "trader.sell.row", new { good, stored })`, or the `Loc.T` shorthand, which finds the key in whichever table holds it.
4. A key that starts with an underscore is a comment for translators.

Do not write into the other languages' tables. New strings are translated at the end.

## Carry over an old translation

The old mod's strings are in `legacy/Strings`. If your string means the same as an old one, its 10 translations carry over.

1. Write your English table first, then run:
   `python3 tools/strings/loc.py find --area trader --add`
2. Strings with the same English text and only one translation are now in `assets/locale/en/trader.map`. Read those lines: the tool matches text, not meaning.
3. For the rest it lists likely old strings with their context, each with a ready mapping line. Copy the line that has your meaning into the `.map` file. If none does, add nothing.

To search for one string: `python3 tools/strings/loc.py find "cannot afford"`. An old key, or part of one, works too.

A mapping line is the new key, an equals sign, the old key, then a name for `{0}`, `{1}` and so on, in that order:

`trader.sell.row = overlay.trader.good.sell good stored price`

- The names must be exactly the variables of your English string.
- The wording may differ a little. The converter then prints a note, so you can decide whether the old translations still fit.
- Commas, full stops and spaces that only glued an old fragment to its neighbours are trimmed from the translations when your English drops them.
- Lines starting with `#` are comments.

## Convert

`python3 tools/strings/loc.py convert trader`

- This writes the mapped strings into every language's `trader.json`. Without an area it does all of them. Run it as often as you like.
- Commit the tables together with `tools/strings/state/trader.json`. That file is how the converter knows its own output from a person's edits.
- A translation someone edited is kept and reported. To replace it anyway, add `--overwrite the.key`.
- If you remove a mapping line, the next run removes what it wrote for that line.
- `--dry-run` reports and writes nothing.

## Check

`python3 tools/strings/loc.py check trader`

Without an area it checks everything. It fails on any of these:

- A key the code uses is not in the English table, or an English key is not used.
- A call does not pass a variable its string needs.
- A translation has different variables from the English, or a key English does not have.
- A table is not valid JSON, or a mapping line is wrong.

It reads the source without compiling it, so help it a little:

- Write keys as literals. `on ? "a" : "b"`, `"race." + id` and constants are fine.
- A parameter or property that takes a key should have a name like `labelKey`, `nameKey` or `textKey`. Its literals are then checked too.
- If a key is only built at run time, say so in a comment, with a star for the changing part: `// loc-used: race.*, season.storm`

## For translators

- `python3 tools/strings/loc.py todo --lang de` lists what is untranslated, with the English text.
- `--out todo.json` writes the same list to a file, for all languages unless you name one.
- `--same` lists translations that are identical to the English.

Tests for the tools: `python3 -m unittest discover tools/strings/tests`
