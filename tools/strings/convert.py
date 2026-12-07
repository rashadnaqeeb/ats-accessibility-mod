"""Carries old translations over into the new tables, for the keys listed in the mapping files."""
import hashlib

import legacy
import tables
from tables import BadTable, ENGLISH

SPACE = " \t\r\n\u00a0\u3000"
# Punctuation that only glued an old fragment to its neighbours, in all our languages.
EDGE = SPACE + ",.:;…，。：；、．"
TRIMS = [(chars, left, right) for chars in (SPACE, EDGE)
         for left, right in ((True, False), (False, True), (True, True))]


def rename(text, names):
    """"{1:F2} of {0}" with names [a, b] becomes "{b} of {a}"."""
    return legacy.PLACEHOLDER.sub(lambda m: "{%s}" % names[int(m.group(1))], text)


def trim(text, how):
    chars, left, right = how
    if left:
        text = text.lstrip(chars)
    if right:
        text = text.rstrip(chars)
    return text


def fit(old_english, new_english):
    """How the new English differs from the old: (trim to apply to translations or None, is it the same text)."""
    new = new_english.casefold()
    if old_english.casefold() == new:
        return None, True
    for how in TRIMS:
        if trim(old_english, how).casefold() == new:
            return how, True
    return None, False


def entry_problem(entry, english, old_english):
    """Why this mapping line cannot work in any language, or None."""
    if entry.key not in english:
        return f"{entry.key} is not in the English table"
    if tables.is_game_text(english[entry.key]):
        return f"{entry.key} is read from the game, so it needs no old translation"
    if tables.is_plural(english[entry.key]):
        return f"{entry.key} is a plural entry. Those are never carried over from the old strings: remove the line"
    if entry.old not in old_english:
        return f"{entry.key}: the old key {entry.old} does not exist"
    old = old_english[entry.old]
    needed = max(old.indexes, default=-1) + 1
    if len(entry.names) != needed:
        return f"{entry.key}: {entry.old} needs {needed} variable names, {len(entry.names)} given. Old text: {old.text}"
    carried = {entry.names[i] for i in old.indexes}
    wanted = tables.variables(english[entry.key])
    if carried != wanted:
        parts = []
        if wanted - carried:
            parts.append("only in the new English: " + ", ".join(sorted(wanted - carried)))
        if carried - wanted:
            parts.append("only in the mapping: " + ", ".join(sorted(carried - wanted)))
        return f"{entry.key}: variables differ, " + "; ".join(parts)
    return None


def translate(entry, how, old_english, old_strings):
    """(new text, None) or (None, why not) for one language."""
    if entry.old not in old_strings:
        return None, f"{entry.old} is missing in this language"
    old = old_strings[entry.old].text
    expected = old_english[entry.old].indexes
    got = legacy.placeholders(old)
    if got != expected:
        def spell(s):
            return " ".join("{%d}" % i for i in sorted(s)) or "none"
        return None, f"{entry.old} has placeholders {spell(got)}, English has {spell(expected)}. Text: {old}"
    text = rename(old, entry.names)
    if how:
        text = trim(text, how)
    if not text.strip():
        return None, f"{entry.old} is blank in this language"
    problem = tables.brace_problem(text)
    if problem:
        return None, f"{entry.old} {problem}. Text: {old}"
    return text, None


def digest(value):
    """A short hash of a string, or of a plural entry, which the converter never writes."""
    text = value if isinstance(value, str) else tables.json.dumps(value, sort_keys=True, ensure_ascii=False)
    return hashlib.sha256(text.encode("utf-8")).hexdigest()[:16]


def ordered(table, english):
    """English key order first, anything else after it."""
    result = {k: table[k] for k in english if k in table}
    result.update((k, v) for k, v in table.items() if k not in result)
    return result


def convert_area(project, area, old, report, overwrite=(), dry_run=False):
    """Converts one area into every old language. Returns the number of problems."""
    problems = 0
    map_name = project.show(project.map_path(area))

    def fail(where, text):
        nonlocal problems
        problems += 1
        report(f"{where}: error: {text}")

    entries, bad_lines = tables.read_map(project.map_path(area))
    for line, text in bad_lines:
        fail(f"{map_name}:{line}", text)
    if bad_lines:
        # A mistyped line must not look like a removed one, which would delete its translations.
        report(f"{area}: nothing converted until the mapping file is fixed")
        return problems
    try:
        english = tables.read(project.table_path(ENGLISH, area))
        state_path = project.state / f"{area}.json"
        state = tables.json.loads(state_path.read_text(encoding="utf-8")) if state_path.exists() else {}
    except (OSError, ValueError, BadTable) as e:
        fail(map_name, f"cannot convert {area}: {e}")
        return problems

    good = {}
    for entry in entries.values():
        problem = entry_problem(entry, english, old[ENGLISH])
        if problem:
            fail(f"{map_name}:{entry.line}", problem)
            continue
        source = old[ENGLISH][entry.old].text
        renamed = rename(source, entry.names)
        how, same = fit(renamed, english[entry.key])
        good[entry.key] = (entry, how)
        if not same:
            report(f"{map_name}:{entry.line}: note: {entry.key}: the English wording changed, check the old "
                   f"translations still fit. Old: {renamed} New: {english[entry.key]}")
        suffixes = [f"{entry.names[i]} as {suffix}" for i, suffix in sorted(legacy.formats(source).items())]
        if suffixes:
            report(f"{map_name}:{entry.line}: note: {entry.key}: the old string formatted {', '.join(suffixes)}. "
                   "The code must now do that before passing it.")

    new_state = {}
    counts = dict.fromkeys(("added", "updated", "unchanged", "removed", "kept"), 0)
    for language in sorted(set(old) - {ENGLISH}):
        path = project.table_path(language, area)
        name = project.show(path)
        record = state.get(language, {})
        try:
            table = tables.read(path) if path.exists() else {}
        except BadTable as e:
            fail(name, f"left alone: {e}")
            new_state[language] = record
            continue
        before, kept = dict(table), {}

        for key, (entry, how) in good.items():
            text, problem = translate(entry, how, old[ENGLISH], old[language])
            current = table.get(key)
            ours = current is not None and record.get(key) == digest(current)
            if problem:
                fail(name, f"{key}: {problem}")
                continue  # an earlier conversion of it is removed below
            if current is None:
                counts["added"] += 1
            elif current == text:
                counts["unchanged"] += 1
            elif ours:
                counts["updated"] += 1
            elif key in overwrite:
                counts["updated"] += 1
                report(f"{name}: note: {key}: edited text replaced. It was: {current}")
            else:
                counts["kept"] += 1
                report(f"{name}: note: {key}: kept, because someone edited it. "
                       f"Now: {current} Conversion: {text}")
                if key in record:
                    kept[key] = record[key]
                continue
            table[key] = text
            kept[key] = digest(text)

        # What we wrote earlier and no longer stand behind goes; what a person edited stays.
        for key in record:
            if key in kept or key not in table:
                continue
            if record[key] == digest(table[key]):
                del table[key]
                counts["removed"] += 1
                report(f"{name}: note: {key}: removed, it no longer converts from the mapping")

        new_state[language] = kept
        if table != before and not dry_run:
            tables.write(path, ordered(table, english))

    report(f"{area}: {len(good)} of {len(entries)} mapped keys, in {len(old) - 1} languages: "
           + (", ".join(f"{n} {word}" for word, n in counts.items() if n) or "nothing to do"))
    new_state = {k: v for k, v in new_state.items() if v}
    if new_state != state and not dry_run:
        tables.write(state_path, new_state, sort_keys=True)
    return problems


def run(project, areas, report, overwrite=(), dry_run=False):
    old = legacy.load_all(project.legacy)
    if ENGLISH not in old:
        report(f"error: no old strings in {project.legacy}")
        return 1
    known = project.maps()
    problems = 0
    for area in areas or known:
        if area not in known:
            report(f"error: no mapping file {project.show(project.map_path(area))}")
            problems += 1
            continue
        problems += convert_area(project, area, old, report, overwrite, dry_run)
    if not known and not areas:
        report("No mapping files yet, nothing to convert.")
    report(f"{'Trial run, nothing written. ' if dry_run else ''}Problems: {problems}")
    return 1 if problems else 0
