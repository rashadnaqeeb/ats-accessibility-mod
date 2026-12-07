"""Checks the string tables against the code, the translations against English, and the mapping files."""
import re

import convert
import csharp
import legacy
import sources
import tables
from tables import BadTable, ENGLISH


def strings(path):
    """A table without its comments, which are keys starting with an underscore."""
    return {k: v for k, v in tables.read(path).items() if not k.startswith("_")}


class Check:
    def __init__(self, project, areas=()):
        self.project = project
        self.only = set(areas)
        self.errors, self.warnings = [], []
        self.english = {}       # area -> table
        self.translations = {}  # language -> area -> table
        self.sources = sources.Sources(project)

    def wanted(self, area):
        return not self.only or area in self.only

    def error(self, where, text):
        self.errors.append(f"{where}: error: {text}")

    def warn(self, where, text):
        self.warnings.append(f"{where}: warning: {text}")

    def run(self):
        self.load()
        self.check_translations()
        self.check_maps()
        if self.project.source.is_dir():
            self.check_code()
        else:
            self.warn(self.project.show(self.project.source), "no such folder, the code was not checked")
        return self

    def load(self):
        for area in self.project.areas():
            path = self.project.table_path(ENGLISH, area)
            try:
                self.english[area] = strings(path)
            except BadTable as e:
                self.error(self.project.show(path), e)
                continue
            if self.wanted(area):
                for key, value in self.english[area].items():
                    self.check_english(self.project.show(path), key, value)
        if not self.project.areas():
            self.error(self.project.show(self.project.locale / ENGLISH), "no English tables")

    def check_translations(self):
        for language in self.project.languages():
            loaded = self.translations[language] = {}
            for path in sorted((self.project.locale / language).glob("*.json")):
                area, name = path.stem, self.project.show(path)
                if not self.wanted(area):
                    continue
                try:
                    table = strings(path)
                except BadTable as e:
                    self.error(name, e)
                    continue
                if area not in self.english:
                    if not self.project.table_path(ENGLISH, area).exists():
                        self.error(name, "there is no English table of this name")
                    continue
                loaded[area] = table
                for key, value in table.items():
                    if key not in self.english[area]:
                        self.error(name, f"{key} is not in the English table")
                        continue
                    self.check_translation(name, language, key, value, self.english[area][key])

    def check_english(self, name, key, value):
        if tables.is_game_text(value) and (not tables.GAME_TEXT.fullmatch(value) or tables.variables(value)):
            self.error(name, f"{key}: a game text is @, the game's key, a space and the English words, "
                             f"with no variables. Text: {value}")
        if tables.is_plural(value):
            self.check_categories(name, key, value, ENGLISH)
            if len({frozenset(tables.variables(t)) for t in value.values()}) > 1:
                self.error(name, f"{key}: its plural forms have different variables. Text: {tables.text_of(value)}")
        for form, text in tables.forms(value).items():
            problem = tables.brace_problem(text)
            if problem:
                self.error(name, f"{label(key, form)} {problem}. Text: {text}")

    def check_categories(self, name, key, value, language):
        wanted = tables.categories(language)
        for category in wanted:
            if category not in value:
                self.error(name, f"{key} lacks the plural form {category}. Text: {tables.text_of(value)}")
        for category in value:
            if category not in wanted:
                self.error(name, f"{key} has the plural form {category}, which {language} does not use; "
                                 f"it uses {', '.join(wanted)}")

    def check_translation(self, name, language, key, value, english):
        if tables.is_game_text(value):
            self.error(name, f"{key}: only an English table may name a game text")
            return
        if tables.is_plural(value) != tables.is_plural(english):
            what = "a plural entry" if tables.is_plural(value) else "a plain string"
            self.error(name, f"{key} is {what}, but the English is not. English: {tables.text_of(english)}")
            return
        if tables.is_plural(value):
            self.check_categories(name, key, value, language)
        there = tables.variables_of(english)
        for form, text in tables.forms(value).items():
            here = tables.variables(text)
            problem = tables.brace_problem(text)
            if problem:
                self.error(name, f"{label(key, form)} {problem}. Text: {text}")
            elif here != there:
                parts = [f"{word} {{{v}}}" for word, group in
                         (("lacks", there - here), ("has unknown", here - there)) for v in sorted(group)]
                self.error(name, f"{label(key, form)} {', '.join(parts)}. Text: {text}")
            elif not text.strip() and (tables.translatable(english) or tables.is_game_text(english)):
                self.error(name, f"{label(key, form)} is blank")

    def check_maps(self):
        maps = [a for a in self.project.maps() if self.wanted(a)]
        if not maps:
            return
        path = self.project.legacy / f"{ENGLISH}.properties"
        if not path.exists():
            self.error(self.project.show(path), "mapping files exist but the old strings do not")
            return
        old = legacy.parse(path.read_text(encoding="utf-8-sig"))
        for area in maps:
            path = self.project.map_path(area)
            name = self.project.show(path)
            if not self.project.table_path(ENGLISH, area).exists():
                self.error(name, f"there is no English table {area}.json next to it")
                continue
            if area not in self.english:
                continue
            entries, problems = tables.read_map(path)
            problems += [(e.line, p) for e in entries.values()
                         for p in [convert.entry_problem(e, self.english[area], old)] if p]
            for line, text in sorted(problems):
                self.error(f"{name}:{line}", text)

    def check_code(self):
        project, english = self.project, self.english
        broken = set(project.areas()) - set(english)  # already reported; do not blame the code for them
        source = csharp.scan(csharp.read_source(project.source, project.show), set(project.areas()))
        owners = {}
        for area, table in english.items():
            for key in table:
                owners.setdefault(key, []).append(area)
        used = set()  # (area, key)

        def matching(pattern, table=None):
            if csharp.is_plain(pattern):
                found = [("".join(pattern), a) for a in owners.get("".join(pattern), ())]
            else:
                rx = csharp.regex(pattern)
                found = [(k, a) for k in owners if rx.fullmatch(k) for a in owners[k]]
            return [(a, k) for k, a in found if table is None or a == table]

        in_calls = set()
        for call in source.calls:
            where = f"{call.path}:{call.line}"
            about_us = call.table is None or self.wanted(call.table)
            if call.table is not None and call.table not in english:
                if about_us and call.table not in broken:
                    self.error(where, f"{call.text}: there is no English table {call.table}")
                continue
            for pattern in call.patterns:
                found = matching(pattern, call.table)
                used.update(found)
                shown = csharp.spell(pattern)
                in_calls.add(shown)
                if not found:
                    if about_us and not (broken and call.table is None):
                        place = f"the {call.table} table" if call.table else "any English table"
                        self.error(where, f"{call.text}: {shown} is not in {place}")
                    continue
                if not csharp.is_plain(pattern):
                    continue
                if len(found) > 1 and any(self.wanted(a) for a, _ in found):
                    self.error(where, f"{call.text}: {shown} is in several tables: {', '.join(a for a, _ in found)}")
                elif call.names is not None and self.wanted(found[0][0]):
                    template = tables.variables_of(english[found[0][0]][shown])
                    if template - call.names:
                        self.error(where, f"{call.text}: {shown} needs variables not passed: "
                                          + ", ".join(sorted(template - call.names)))
                    # With several possible keys, some may ignore a variable on purpose.
                    if len(call.patterns) == 1 and call.names - template:
                        self.warn(where, f"{call.text}: {shown} does not use: "
                                         + ", ".join(sorted(call.names - template)))

        for literal in source.literals:
            # A literal that is only the key of calls naming their table was counted above.
            if literal not in in_calls:
                used.update(matching((literal,)))
            if "/" in literal:
                for part in literal.split("/"):
                    used.update(matching((part,)))
        for pattern in [p for whole in source.patterns for p in csharp.segments(whole)]:
            # Only text that starts like a key. Otherwise " of " + x would match anything.
            if pattern[0] and re.fullmatch(r"[a-z][\w-]*[._][\w. -]*", pattern[0]) and csharp.spell(pattern) not in in_calls:
                used.update(matching(pattern))
        for pattern, path, line in source.declared:
            found = matching(pattern)
            used.update(found)
            if not found:
                self.error(f"{path}:{line}", f"loc-used: {csharp.spell(pattern)} matches no English key")

        for area, table in english.items():
            if self.wanted(area):
                for key in table:
                    if (area, key) not in used:
                        self.error(project.show(project.table_path(ENGLISH, area)), f"{key} is not used by the code")

    def untranslated(self, language):
        """Area -> {key: English} still missing in the language. A plural entry that lacks one of the
        language's categories is missing too."""
        done = self.translations.get(language, {})
        result = {}
        for area, table in self.english.items():
            if self.wanted(area):
                there = done.get(area, {})
                missing = {k: v for k, v in table.items() if tables.translatable(v)
                           and not complete(v, there.get(k), language)}
                if missing:
                    result[area] = missing
        return result

    def stale(self, language):
        """Area -> {key: English} whose translation was made from an older English."""
        result = {area: {k: self.english[area][k] for k in table if k in self.english[area]
                         and self.sources.is_stale(language, k, self.english[area][k])}
                  for area, table in self.translations.get(language, {}).items()}
        return {area: table for area, table in result.items() if table}

    def unrecorded(self, language):
        return sum(not self.sources.is_recorded(language, k)
                   for table in self.translations.get(language, {}).values() for k in table)

    def same_as_english(self, language):
        """Area -> {key: translation} where the translation, or a form of it, is the English one."""
        def same(key, value, english):
            if english is None or tables.is_plural(value) != tables.is_plural(english):
                return False
            ours, theirs = tables.forms(value), tables.forms(english)
            return any(theirs.get(form) == text and re.search(r"[^\W\d_]{4}", tables.VARIABLE.sub("", text))
                       for form, text in ours.items())

        return {area: {k: v for k, v in table.items() if same(k, v, self.english[area].get(k))}
                for area, table in self.translations.get(language, {}).items()}


def label(key, form):
    """How a report names one form: the key, or "key (few)" for a plural form."""
    return f"{key} ({form})" if form else key


def complete(english, translation, language):
    """Whether a translation exists, with every plural category of its language where English is a plural entry."""
    if translation is None:
        return False
    if tables.is_plural(english):
        return tables.is_plural(translation) and all(c in translation for c in tables.categories(language))
    return True


def run(project, areas, report):
    unknown = set(areas) - set(project.areas()) - set(project.maps())
    if unknown:
        report(f"error: no English table for {', '.join(sorted(unknown))}")
        return 1
    check = Check(project, areas).run()
    for line in check.errors + check.warnings:
        report(line)
    total = sum(len(t) for a, t in check.english.items() if check.wanted(a))
    missing = {lang: sum(map(len, check.untranslated(lang).values())) for lang in project.languages()}
    report(f"English strings: {total}. Untranslated: "
           + (", ".join(f"{lang} {n}" for lang, n in missing.items()) or "no languages"))
    stale = {lang: sum(map(len, check.stale(lang).values())) for lang in project.languages()}
    if any(stale.values()):
        report("Made from an older English: " + ", ".join(f"{lang} {n}" for lang, n in stale.items() if n))
    loose = {lang: check.unrecorded(lang) for lang in project.languages()}
    if any(loose.values()):
        report("Not recorded yet, run loc.py record: " + ", ".join(f"{lang} {n}" for lang, n in loose.items() if n))
    report(f"Errors: {len(check.errors)}. Warnings: {len(check.warnings)}.")
    return 1 if check.errors else 0


def run_todo(project, languages, areas, report, out=None, same=False):
    """Lists what is untranslated, and translations made from an older English. Never fails because of them."""
    unknown = sorted(set(languages) - set(project.languages())) + sorted(set(areas) - set(project.areas()))
    if unknown:
        report(f"error: unknown: {', '.join(unknown)}")
        return 1
    check = Check(project, areas)
    check.load()
    check.check_translations()
    result = {lang: check.same_as_english(lang) if same else check.untranslated(lang)
              for lang in languages or project.languages()}
    stale = {lang: {} if same else check.stale(lang) for lang in result}
    if out:
        both = {lang: {area: {**by_area.get(area, {}), **stale[lang].get(area, {})}
                       for area in check.english if area in by_area or area in stale[lang]}
                for lang, by_area in result.items()}
        tables.write(out, both)
    for lang, by_area in result.items():
        count = sum(map(len, by_area.values()))
        report(f"{lang}: {count} {'same as English' if same else 'untranslated'}")
        if not out:
            for area, table in by_area.items():
                for key, text in table.items():
                    report(f"{area} {key}: {tables.text_of(text)}")
        if stale[lang]:
            report(f"{lang}: {sum(map(len, stale[lang].values()))} made from an older English")
            for area, table in stale[lang].items() if not out else ():
                for key, text in table.items():
                    report(f"{area} {key}: {tables.text_of(text)} Was: {check.sources.made_from(lang, key)} "
                           f"Translation: {tables.text_of(check.translations[lang][area][key])}")
    for line in check.errors:
        report(line)
    return 1 if check.errors else 0
