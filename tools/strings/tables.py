"""The new string tables: assets/locale/<language>/<area>.json, and the mapping files next to the English ones."""
import json
import re
from pathlib import Path

ENGLISH = "en"
VARIABLE = re.compile(r"\{(\w+)\}")  # the same pattern as Message.cs
NAME = re.compile(r"[A-Za-z_]\w*")


def variables(text):
    return set(VARIABLE.findall(text))


def brace_problem(text):
    """Why the text has a brace the game would read aloud, or None."""
    if re.search(r"[{}]", VARIABLE.sub("", text)):
        return "has a brace that is not part of a {name} variable"
    bad = [v for v in variables(text) if not NAME.fullmatch(v)]
    if bad:
        return "has {%s}: variables need names, not numbers" % bad[0]
    return None


def translatable(text):
    """False for "{name}" alone, which is the same in every language."""
    return bool(VARIABLE.sub("", text).strip())


class BadTable(Exception):
    pass


def read(path):
    """A table as a dict. Raises BadTable when the file is not a flat JSON object of strings."""
    def pairs(items):
        table = {}
        for key, value in items:
            if key in table:
                raise BadTable(f"key {key} appears twice")
            table[key] = value
        return table

    try:
        table = json.loads(Path(path).read_text(encoding="utf-8-sig"), object_pairs_hook=pairs)
    except ValueError as e:
        raise BadTable(f"not valid JSON: {e}")
    if not isinstance(table, dict):
        raise BadTable("not a JSON object")
    for key, value in table.items():
        if not isinstance(value, str):
            raise BadTable(f"the value of {key} is not a string")
    return table


def write(path, data, **options):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    text = json.dumps(data, ensure_ascii=False, indent=2, **options) + "\n"
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)


class Entry:
    """One mapping line: new key = old key, then a name for each of {0}, {1} and so on."""

    def __init__(self, key, old, names, line):
        self.key, self.old, self.names, self.line = key, old, names, line


def read_map(path):
    """Returns (entries by new key, list of (line number, problem))."""
    entries, problems = {}, []
    for number, line in enumerate(Path(path).read_text(encoding="utf-8-sig").splitlines(), 1):
        line = line.strip()
        if not line or line.startswith("#"):
            continue
        key, eq, rest = line.partition("=")
        key, words = key.strip(), rest.split()
        if not key or not words:
            problems.append((number, "expected: new.key = old.key name name"))
            continue
        names = [w.strip("{},") for w in words[1:]]
        bad = [n for n in names if not NAME.fullmatch(n)]
        if bad:
            problems.append((number, f"{key}: {bad[0]!r} is not a variable name"))
        elif len(set(names)) < len(names):
            problems.append((number, f"{key}: the same variable name is given twice"))
        elif key in entries:
            problems.append((number, f"{key} is mapped twice"))
        else:
            entries[key] = Entry(key, words[0], names, number)
    return entries, problems


class Project:
    """Where everything lives. Every path can be moved, for tests and trial runs."""

    def __init__(self, root, legacy=None):
        self.root = Path(root).resolve()
        self.locale = self.root / "assets" / "locale"
        self.legacy = Path(legacy).resolve() if legacy else self.root / "legacy" / "Strings"
        self.state = self.root / "tools" / "strings" / "state"
        self.source = self.root / "src"

    def table_path(self, language, area):
        return self.locale / language / f"{area}.json"

    def map_path(self, area):
        return self.locale / ENGLISH / f"{area}.map"

    def areas(self):
        return sorted(p.stem for p in (self.locale / ENGLISH).glob("*.json"))

    def maps(self):
        return sorted(p.stem for p in (self.locale / ENGLISH).glob("*.map"))

    def languages(self):
        """Every translation language: the old ones, plus any folder added since."""
        found = {p.stem for p in self.legacy.glob("*.properties")}
        if self.locale.is_dir():
            found |= {p.name for p in self.locale.iterdir() if p.is_dir()}
        return sorted(found - {ENGLISH})

    def show(self, path):
        try:
            return Path(path).relative_to(self.root).as_posix()
        except ValueError:
            return str(path)
