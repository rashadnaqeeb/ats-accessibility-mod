"""Finds the old string a new one carries over from, and writes the mapping line."""
import difflib
import re

import convert
import legacy
import tables
from tables import ENGLISH

ANY = re.compile(r"\{\w+(?:[,:][^{}]*)?\}")


def plain(text):
    """Text for comparing: no case, no outer punctuation, every placeholder alike."""
    return ANY.sub("{}", text).strip(convert.EDGE).casefold()


def words(text):
    return set(re.findall(r"\w+", ANY.sub(" ", text).casefold()))


def ordered_names(text):
    """Variable names of a new string, in order of first use."""
    return list(dict.fromkeys(tables.VARIABLE.findall(text)))


def names_for(old_text, new_text):
    """A name for each old placeholder, matched by order of appearance, or None when the counts differ."""
    indexes = list(dict.fromkeys(int(m.group(1)) for m in legacy.PLACEHOLDER.finditer(old_text)))
    names = ordered_names(new_text)
    if len(indexes) != len(names) or sorted(indexes) != list(range(len(indexes))):
        return None
    return [names[indexes.index(i)] for i in range(len(indexes))]


def mapping_line(key, old_key, names):
    return " ".join([key, "=", old_key, *names])


class Finder:
    def __init__(self, old):
        self.old = old
        self.english = old[ENGLISH]
        self.plain = {k: plain(o.text) for k, o in self.english.items()}
        self.words = {k: words(o.text) for k, o in self.english.items()}

    def exact(self, text):
        wanted = plain(text)
        return [k for k, p in self.plain.items() if p == wanted]

    def distinct(self, keys):
        """One key for each set of translations that really differ, not just in case or outer punctuation."""
        def spoken(strings, key):
            if key not in strings:
                return None
            return legacy.PLACEHOLDER.sub(r"{\1}", strings[key].text).strip(convert.EDGE).casefold()

        groups = {}
        for key in keys:
            groups.setdefault(tuple(spoken(s, key) for s in self.old.values()), key)
        return list(groups.values())

    def search(self, text, limit=5):
        """The old keys closest to the text, which may also be an old key or part of one."""
        if text in self.english:
            return [text]
        wanted, asked = plain(text), words(text)
        scored = []
        for key, candidate in self.plain.items():
            if candidate == wanted:
                score = 2.0
            elif asked & self.words[key]:
                shared = len(asked & self.words[key]) / len(asked)
                score = (difflib.SequenceMatcher(None, wanted, candidate).ratio() + shared) / 2
            elif not asked and "{}" in wanted:
                score = difflib.SequenceMatcher(None, wanted, candidate).ratio()
            else:
                score = 0
            if " " not in text and text.casefold() in key.casefold():
                score = max(score, 0.9)
            if score > 0.4:
                scored.append((-score, len(candidate), key))
        return [key for _, _, key in sorted(scored)[:limit]]

    def describe(self, key, new_key, new_text, report):
        old = self.english[key]
        report(f"{key}: {old.text}")
        if old.comment:
            report(f"  Context: {old.comment}")
        names = names_for(old.text, new_text) if new_text is not None else None
        if names is None:
            names = [f"name{i}" for i in range(max(old.indexes, default=-1) + 1)]
            if names and new_text is not None:
                report("  The variables differ from the new string.")
        report("  Mapping line: " + mapping_line(new_key or "new.key", key, names))


def run_text(project, text, limit, report):
    finder = load(project, report)
    if not finder:
        return 1
    found = finder.search(text, limit)
    for key in found:
        finder.describe(key, None, text if tables.variables(text) else None, report)
    if not found:
        report("Nothing similar. It is a new string.")
    return 0


def run_area(project, area, keys, add, limit, report):
    """Suggests old keys for an area's unmapped strings; with add, writes the certain ones to the mapping file."""
    finder = load(project, report)
    if not finder:
        return 1
    try:
        english = tables.read(project.table_path(ENGLISH, area))
    except (OSError, tables.BadTable) as e:
        report(f"error: {area}: {e}")
        return 1
    path = project.map_path(area)
    content = path.read_text(encoding="utf-8-sig") if path.exists() else ""
    mapped = tables.read_map(path)[0] if path.exists() else {}
    unknown = [k for k in keys if k not in english]
    if unknown:
        report(f"error: not in the English table: {', '.join(unknown)}")
        return 1
    lines, unsure, new = [], [], []
    for key in keys or [k for k in english if k not in mapped and not k.startswith("_")
                        and not tables.is_plural(english[k]) and tables.translatable(english[k])]:
        if tables.is_plural(english[key]):
            report(f"{key} is a plural entry. Those are never carried over from the old strings")
            continue
        if key in mapped:
            report(f"{key} is already mapped to {mapped[key].old}")
            continue
        text = english[key]
        # Only strings the converter takes without a wording note are certain.
        exact = {}
        for old_key in finder.exact(text):
            names = names_for(finder.english[old_key].text, text)
            if names is not None and convert.fit(convert.rename(finder.english[old_key].text, names), text)[1]:
                exact[old_key] = names
        # The closest in case and punctuation first.
        closest = sorted(exact, key=lambda k: convert.rename(finder.english[k].text, exact[k]) != text)
        found = finder.distinct(closest)
        if len(found) == 1:
            lines.append(mapping_line(key, found[0], exact[found[0]]))
            continue
        found = found or finder.search(text, limit)
        (unsure if found else new).append((key, text, found))
    if lines:
        report("Same English text and only one translation:" if not add else f"Added to {project.show(path)}:")
        for line in lines:
            report("  " + line)
        if add:
            path.parent.mkdir(parents=True, exist_ok=True)
            with open(path, "w", encoding="utf-8", newline="\n") as f:
                f.write(content + ("\n" if content and not content.endswith("\n") else "") + "\n".join(lines) + "\n")
    for key, text, found in unsure:
        report(f"Choose for {key}: {text}")
        for old_key in found:
            finder.describe(old_key, key, text, report)
    for key, text, _ in new:
        report(f"New, nothing similar: {key}: {text}")
    report(f"Certain: {len(lines)}. To choose: {len(unsure)}. New: {len(new)}.")
    return 0


def load(project, report):
    old = legacy.load_all(project.legacy)
    if ENGLISH not in old:
        report(f"error: no old strings in {project.legacy}")
        return None
    return Finder(old)
