"""Looks things up in the game's own texts, one JSON file per language, which are not in this repo."""
import re
from pathlib import Path

import tables
from tables import ENGLISH

DEFAULT = Path.home() / "ats-rig" / "game-texts"
# Where the things in plurals.json get their names. A "Carpenter" is also a profession.
NAMES = ("Building_", "Relic_", "Deposit_", "Lake_", "Ore_", "Spring_", "Resource_")
GOODS = ("Good_", "Water_")


class GameTexts:
    def __init__(self, folder=None):
        self.folder = Path(folder) if folder else DEFAULT
        self.tables = {}

    def of(self, language):
        if language not in self.tables:
            path = self.folder / f"{language}.json"
            self.tables[language] = tables.json.loads(path.read_text(encoding="utf-8-sig"))
        return self.tables[language]

    def line(self, key, language):
        def flat(text):
            return " ".join(text.split())
        return f"{flat(self.of(ENGLISH).get(key, 'no such text'))} = {flat(self.of(language).get(key, 'no such text'))}"


def run_terms(project, language, folder, report):
    """The words the mod uses most, then the game texts the mod speaks as they are."""
    game = GameTexts(folder)
    terms = (Path(__file__).parent / "terms.txt").read_text(encoding="utf-8")
    for line in terms.partition("\n\n")[2].splitlines():  # after the notes about the file itself
        key, _, note = line.partition("#")
        key, note = key.strip(), note.strip()
        if key:
            report(game.line(key, language) + (f"  ({note})" if note else ""))
        elif note:
            report(f"\n{note}")
    report("\nGame texts the mod speaks as they are. Where one reads badly aloud, translate the key to replace it.")
    for area in project.areas():
        replaced = {}
        if project.table_path(language, area).exists():
            replaced = tables.read(project.table_path(language, area))
        for key, value in tables.read(project.table_path(ENGLISH, area)).items():
            if not key.startswith("_") and tables.is_game_text(value):
                report(f"{key}: {game.line(value.split()[0][1:], language)}"
                       + (f"  (replaced by: {replaced[key]})" if key in replaced else ""))
    return 0


def run_search(text, language, folder, limit, report):
    """The game's texts that contain some English words, the shortest first."""
    game = GameTexts(folder)
    rx = re.compile(r"(?<!\w)" + re.escape(text), re.I)
    found = sorted((len(v), k) for k, v in game.of(ENGLISH).items() if rx.search(v))
    for _, key in found[:limit]:
        report(f"{key}: {game.line(key, language)}")
    report(f"Found: {len(found)}" + (f", {limit} shown" if len(found) > limit else ""))
    return 0


def english_names(project):
    """English name of one, as "good: Plank" for a good -> the plural keys of the things so named."""
    names = {}
    for key, value in tables.read(project.table_path(ENGLISH, "plurals")).items():
        if tables.is_plural(value) and value["one"].startswith("{count} "):
            good = "good: " if key.startswith("plurals.good.") else ""
            names.setdefault(good + value["one"][len("{count} "):], []).append(key)
    return names


def run_names(project, language, sheet, folder, report):
    """Without a sheet, makes one: every thing in plurals.json once, with the game's own name for it. With a filled
    sheet, writes the language's plurals.json entries from it."""
    path = Path(sheet)
    names, wanted = english_names(project), tables.categories(language)
    if not path.exists():
        game, by_name = GameTexts(folder), {}
        for key, text in game.of(ENGLISH).items():
            by_name.setdefault(text.strip().casefold(), []).append(key)
        english, result, there = tables.read(project.table_path(ENGLISH, "plurals")), {}, {}
        if project.table_path(language, "plurals").exists():
            there = tables.read(project.table_path(language, "plurals"))
        for name, keys in names.items():
            # The game names most goods in the plural.
            found = [k for text in (name.removeprefix("good: "), english[keys[0]]["other"].removeprefix("{count} "))
                     for k in by_name.get(text.casefold(), [])]
            found = [k for k in found if k.startswith(GOODS if name.startswith("good: ") else NAMES)] or found
            entry = {"game": " / ".join(dict.fromkeys(game.of(language).get(k, "") for k in found))}
            entry.update((c, there.get(keys[0], {}).get(c, "")) for c in wanted)
            result[name] = entry
        tables.write(path, result)
        report(f"{path}: {len(result)} names. Fill in {', '.join(wanted)}, each with {{count}}; "
               "leave a name blank to have it said as \"Name x3\". Then run the same command again.")
        return 0
    filled = tables.json.loads(path.read_text(encoding="utf-8"))
    table = tables.read(project.table_path(language, "plurals")) if project.table_path(language, "plurals").exists() else {}
    problems = written = 0
    for name, entry in filled.items():
        forms = {c: entry.get(c, "").strip() for c in wanted}
        if name not in names or any(forms.values()) and not all("{count}" in t for t in forms.values()):
            report(f"error: {name}: " + ("not in the English table" if name not in names
                                         else "every form needs {count}, or leave all blank"))
            problems += 1
            continue
        for key in names[name]:
            table.pop(key, None)
            if any(forms.values()):
                table[key] = forms
                written += 1
    english = tables.read(project.table_path(ENGLISH, "plurals"))
    tables.write(project.table_path(language, "plurals"), {k: table[k] for k in english if k in table})
    report(f"{language}: {written} entries written")
    return 1 if problems else 0
