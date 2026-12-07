# Strings

Every text the mod speaks is in `assets/locale/en/<area>.json`. Text that comes from the game is already translated and is never added there.

The tools need Python 3.9 or later and nothing else. Run them from the repo folder. On Windows, type `py` instead of `python3`.

## Add a string

1. Add it to your area's English table: `"trader.sell.row": "{good}, {stored} stored"`. Keys are unique across all tables, so start each with its area name.
2. Variables have names in braces. Format numbers in code before passing them: `{price:F2}` does not work.
3. Speak it with `Message.Localized("trader", "trader.sell.row", new { good, stored })`, or the `Loc.T` shorthand, which finds the key in whichever table holds it.
4. A key that starts with an underscore is a comment for translators.

Do not write into the other languages' tables. New strings are translated at the end.

## The game's words

The player hears only words the game shows players, never the names the code uses. The game's whole English text is in `~/ats-rig/game-texts/en.json`, with one file per language beside it. Look a term up there before writing it, and when translating, use the word the game uses in that language.

Where the game has a text for exactly the same thing, do not write a string: name the game's text. The value is `@`, the game's key, a space, and the English words:

`"settlement.windows.trends": "@GameUI_TrendsPopup_Header Trends"`

- The mod reads that text from the game, so every language is right by itself. It is never translated, and it has no mapping line.
- The English words are for the reader, and are spoken only while the game's texts are not loaded.
- The game's text must have no placeholders such as `{0}`. A colon at its end is dropped.
- It must be the same thing, not only the same English word: "Level" of a building and "Level" of the player can differ in another language.

What the code calls things, and what the game calls them:

- `Spring`: geyser.
- `Poro`: Giant Fluffbeak, or Fluffbeak.
- `Lake`: fishing pond.
- `Deposit` (`ResourceDeposit`): gathering node, or resource node.
- `NaturalResource`: tree.
- `Relic`: glade event. Some are a ruin or a cache; say the thing's own name where there is one.
- Highlighted relic, revealed location: a location revealed. The effects say "Reveals the location of".
- `RewardChase`: the Treasure Stag, and its hideout.
- `Institution`: service building.
- `Race`: species.
- `Goal`: deed.
- `Capital`: the Smoldering City. The level and its resources belong to the Citadel.
- Trade town: neighboring town.
- `Hub` (of a hearth): Hearth level.
- Blight: the thing is Blightrot and a growth is a Blightrot Cyst. "Blight" alone only in names: Blight Post, Blight Fighter. What it does to the hearth is Corruption.
- `BlightFuel`: Purging Fire.
- Ethereal: ephemeral.
- Sleeping (a building): inactive. The button says Deactivate and Activate.
- `SeasonalEffect`: Forest Mystery.
- `PreparationPoints`: Embarkation Points. Bonus preparation points: Reserve Embarkation Points.
- Profession specialties: Proficiency and Comfortable.
- `Ironman`: Queen's Hand Trial.
- `CustomGame`: training expedition.
- `MetaCurrency`: Citadel resources.

## Plural forms

A string that changes with a number is a plural entry. Its value is an object with one text per plural category:

`"events.glades.revealed": { "one": "{count} glade revealed", "other": "{count} glades revealed" }`

- The mod picks the form by the rule of the player's language, then fills the variables as usual.
- `{count}` is the usual variable. All forms of an entry have the same variables.
- Any table may hold plural entries next to plain strings. Comments stay plain strings.
- The old strings had no plural entries, so they are never carried over. A mapping line that names one is an error.

The categories each language needs, exactly these and no others:

- English, German, Spanish, Latin American Spanish, French and Portuguese: `one`, `other`.
- Polish and Russian: `one`, `few`, `many`.
- Thai and both Chinese: `other`.
- Any other language: `one`, `other`.

The table `plurals.json` holds the plural names of things the game names only in the singular. Its keys are `plurals.<kind>.<model name>`, such as `"plurals.deposit.Clay Deposit": { "one": "{count} Clay Deposit", "other": "{count} Clay Deposits" }`. Its keys are built at run time, so the code declares them with `// loc-used: plurals.*`.

A thing with no entry, or with an entry not translated into the player's language, is said as "Clay Deposit x3". The mod never uses an English plural in another language.

How the tools treat them:

- Check fails when an entry lacks a category of its language or has one the language does not use, when a form's variables differ from the English, when a form is blank, and when the English has a plural entry and the translation a plain string, or the other way round.
- Todo lists an English plural entry as untranslated when the language lacks it, or lacks any of its categories. The second case is also an error in check. It prints the forms on one line, `one: ... / other: ...`; `--out` writes the English forms as an object.
- The count of English strings counts a plural entry once.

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
- A plural entry is wrong: see Plural forms.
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
