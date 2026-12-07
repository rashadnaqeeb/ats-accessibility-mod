"""Remembers the English each translation was made from, so a translation whose English changed shows up.

tools/strings/sources/<language>.json holds, per key, a short hash of the English and one of the translation.
english.json beside them holds the English texts themselves, by hash, so a report can show the old wording."""
import convert
import tables
from tables import ENGLISH

FORGOTTEN = "(not known)"


def load(path):
    return tables.json.loads(path.read_text(encoding="utf-8")) if path.exists() else {}


class Sources:
    def __init__(self, project):
        self.folder = project.root / "tools" / "strings" / "sources"
        self.texts = load(self.folder / "english.json")
        self.records = {}  # language -> {key: "english translation", both hashes}

    def of(self, language):
        if language not in self.records:
            self.records[language] = load(self.folder / f"{language}.json")
        return self.records[language]

    def is_recorded(self, language, key):
        return key in self.of(language)

    def is_stale(self, language, key, english):
        """True when the English changed after the translation was made, and nobody has looked at it since."""
        record = self.of(language).get(key)
        return record is not None and record.split()[0] != convert.digest(english)

    def made_from(self, language, key):
        """The English this translation was made from."""
        return tables.text_of(self.texts.get(self.of(language)[key].split()[0], FORGOTTEN))

    def save(self, languages):
        for language in languages:
            tables.write(self.folder / f"{language}.json", self.of(language), sort_keys=True)
        for path in self.folder.glob("*.json"):
            if path.stem != "english":
                self.of(path.stem)
        used = {record.split()[0] for table in self.records.values() for record in table.values()}
        tables.write(self.folder / "english.json", {h: t for h, t in self.texts.items() if h in used}, sort_keys=True)


def fits(value, english, language):
    """Whether a translation still has the shape of its English: the same variables, and plural forms or not."""
    if tables.is_plural(value) != tables.is_plural(english):
        return False
    if tables.is_game_text(english):
        return not tables.variables_of(value)
    return (not tables.is_plural(value) or set(value) == set(tables.categories(language))) and all(
        tables.variables(text) == tables.variables_of(english) for text in tables.forms(value).values())


def run(project, languages, keep, report):
    """Records every translation that is new, or was changed along with its English. A translation whose English
    changed while it did not is kept on the stale list; one that can no longer work is removed."""
    try:
        english = {a: {k: v for k, v in tables.read(project.table_path(ENGLISH, a)).items() if not k.startswith("_")}
                   for a in project.areas()}
    except tables.BadTable as e:
        report(f"error: {e}")
        return 1
    sources, problems, keep = Sources(project), 0, set(keep)
    for key in keep - {k for table in english.values() for k in table}:
        report(f"error: {key} is not an English key")
        problems += 1
    languages = languages or project.languages()
    for language in languages:
        old, new = sources.of(language), {}
        recorded = stale = removed = 0
        for path in sorted((project.locale / language).glob("*.json")):
            try:
                table = tables.read(path)
            except tables.BadTable as e:
                report(f"{project.show(path)}: error: left alone: {e}")
                problems += 1
                area_keys = english.get(path.stem, {})
                new.update((k, v) for k, v in old.items() if k in area_keys)
                continue
            texts, kept = english.get(path.stem, {}), {}
            for key, value in table.items():
                if key.startswith("_"):
                    kept[key] = value
                    continue
                known = old.get(key, "").split()
                ours = convert.digest(value)
                source = texts.get(key)
                changed = source is None or bool(known) and known[0] != convert.digest(source)
                if source is None or changed and not fits(value, source, language):
                    if known and known[1] != ours and source is not None:
                        report(f"{project.show(path)}: error: {key} does not fit its English. Text: {tables.text_of(value)}")
                        problems += 1
                        kept[key] = value
                        new[key] = old[key]
                        continue
                    report(f"{language}: {key} removed, " + ("its English is gone" if source is None
                                                             else "it no longer fits its English"))
                    removed += 1
                    continue
                kept[key] = value
                if changed and known[1] == ours and key not in keep:
                    new[key] = old[key]
                    stale += 1
                    continue
                now = convert.digest(source)
                sources.texts[now] = source
                new[key] = f"{now} {ours}"
                recorded += new[key] != old.get(key)
            if kept != table:
                tables.write(path, kept)
        sources.records[language] = new
        report(f"{language}: {recorded} recorded, {stale} stale, {removed} removed")
    sources.save(languages)
    return 1 if problems else 0
