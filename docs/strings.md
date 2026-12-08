# Strings

Every text the mod speaks is in `assets/locale/en/<area>.json`. Text that comes from the game is already translated and is never added there.

The tools need Python 3.9 or later and nothing else. Run them from the repo folder. On Windows, type `py` instead of `python3`.

## Add a string

1. Add it to your area's English table: `"trader.sell.row": "{good}, {stored} stored"`. Keys are unique across all tables, so start each with its area name.
2. Variables have names in braces. Format numbers in code before passing them: `{price:F2}` does not work.
3. Speak it with `Message.Localized("trader", "trader.sell.row", new { good, stored })`, or the `Loc.T` shorthand, which finds the key in whichever table holds it.
4. A key that starts with an underscore is a comment for translators.

Do not write into the other languages' tables. New strings are translated at the end.

After changing, renaming or removing an English string, run `python3 tools/strings/loc.py record` and commit what it writes. See Changed English.

## The game's words

The player hears only words the game shows players, never the names the code uses. The game's whole English text is in `~/ats-rig/game-texts/en.json`, with one file per language beside it. Look a term up there before writing it, and when translating, use the word the game uses in that language.

Where the game has a text for exactly the same thing, do not write a string: name the game's text. The value is `@`, the game's key, a space, and the English words:

`"settlement.windows.trends": "@GameUI_TrendsPopup_Header Trends"`

- The mod reads that text from the game, so every language is right by itself. It needs no translation, and it has no mapping line.
- A translation may hold the key all the same, to replace a game text that reads badly aloud: an abbreviation, a lone dash, a wrong number or sense.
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

## Descriptions of how things look

What F2 says is not in the string tables. It is in `assets/looks/en`, one file per kind of thing, and `loc.py` does not check it. `assets/looks/keys.json` says which things share a description. `tools/looks/import.py` writes both from the writers' folder, `art-descriptions` (run `python3 tools/looks/import.py art-descriptions`), so a change to the English is made there, or it is lost at the next import. A translation is a folder beside `en` with the same files and keys. Any description it lacks is spoken in English.

## Plural forms

A string that changes with a number is a plural entry. Its value is an object with one text per plural category:

`"events.glades.revealed": { "one": "{count} glade revealed", "other": "{count} glades revealed" }`

- The mod picks the form by the rule of the player's language, then fills the variables as usual.
- `{count}` is the usual variable. All forms of an entry have the same variables.
- Any table may hold plural entries next to plain strings. Comments stay plain strings.
- The old strings had no plural entries, so they are never carried over. A mapping line that names one is an error.

The categories each language needs, exactly these and no others:

- English, German, Spanish, Latin American Spanish, French, Portuguese and Italian: `one`, `other`.
- Polish, Russian and Ukrainian: `one`, `few`, `many`. In Russian and Ukrainian `one` is also 21, 31 and so on.
- Czech: `one`, `few` (2 to 4), `other` (the rest, and 0).
- Thai, both Chinese, Japanese and Korean: `other`.
- Hungarian and Turkish: `other`. A counted noun stays singular there.
- Any other language: `one`, `other`.

The table `plurals.json` holds the plural names of things the game names only in the singular. Its keys are `plurals.<kind>.<model name>`, such as `"plurals.deposit.Clay Deposit": { "one": "{count} Clay Deposit", "other": "{count} Clay Deposits" }`. Its keys are built at run time, so the code declares them with `// loc-used: plurals.*`.

Goods are there too (`plurals.good.*`), every one of them, because some languages change the name after any number. The speech layer puts them into every line that has a number and a good's name (`CountedGoods`). `EnglishCounts` does the same for the nouns the game's English counts badly ("1 trade routes").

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

The languages are the game's, with its codes as folder names: cs, de, es, es-LATAM, fr, hu, it, ja, ko, pl, pt (Brazilian), ru, th, tr, ua (Ukrainian), zh-CN and zh-CT (Traditional). A new one also needs its plural rule in `src/Localization/PluralRules.cs` and in `tools/strings/tables.py`.

The game's own text in each language is the glossary. These commands read it from `~/ats-rig/game-texts`:

- `python3 tools/strings/loc.py terms --lang de` prints the words the mod uses most, as the game says them, then every game text the mod speaks as it is. The list of words is `tools/strings/terms.txt`.
- `python3 tools/strings/loc.py game "gathering node" --lang de` finds English words in the game's texts and shows the same texts in the language.
- `python3 tools/strings/loc.py names --lang de sheet.json` makes a sheet with every name in `plurals.json` once. Fill in the forms and run it again: it writes the table. Leave out a form you are not sure of by leaving the whole name blank.

How to write a string:

- It is heard, not read. Terse and natural, as a fellow player would say it.
- Variables are filled with the game's names in their dictionary form. Build the string so that they can stay that way: "Building: {name}", not a construction that needs a case ending or an article.
- Adjectives such as "active" or "locked" follow things of any gender. Prefer a form that fits all.
- Do not gender the player. No abbreviations a screen reader mangles.

What is left to do:

- `python3 tools/strings/loc.py todo --lang de` lists what is untranslated, with the English text, and then the translations made from an older English.
- `--out todo.json` writes the same list to a file, for all languages unless you name one.
- `--same` lists translations that are identical to the English.

## Changed English

`tools/strings/sources` remembers which English each translation was made from. When the English changes, `check` counts the translation as made from an older English, and `todo` lists it with the old and the new text. The mod keeps speaking it meanwhile.

`python3 tools/strings/loc.py record` brings that memory up to date. Run it after translating, and after changing English:

- A new translation, or one that was changed along with its English, is recorded as current.
- A translation that did not change while its English did stays on the list. If it is still right, say so with `--keep the.key`.
- A translation whose English key is gone, or that no longer fits (other variables, a plural entry now), is removed. The mod then speaks English there until it is translated again.

Tests for the tools: `python3 -m unittest discover tools/strings/tests`
