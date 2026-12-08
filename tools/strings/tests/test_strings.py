"""Run: python3 -m unittest discover tools/strings/tests"""
import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import convert
import csharp
import legacy
import loc
import tables

OLD_EN = r"""
# Section note
# {0}=good, {1}=price
trade.row={0}, {1:F2} each
build=Build {0} {1}
twice={0} and {0} again
stars=, {0} stars
lost={0} of {1}
plain=Cannot afford
gone=Only English
title=Trader
title.other=Trader
word.a=Open
word.b=Open
"""
OLD_DE = r"""
trade.row={0}, je {1:F2}
build={1}: {0} bauen
twice={0}
stars=, {0} Sterne
lost={0}
plain=Zu teuer
title=Händler
title.other=Händler
word.a=Offen
word.b=Öffnen
"""


class Case(unittest.TestCase):
    """A small project in a temporary folder."""

    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name).resolve()
        self.put("legacy/Strings/en.properties", OLD_EN)
        self.put("legacy/Strings/de.properties", OLD_DE)

    def put(self, path, content):
        path = self.root / path
        path.parent.mkdir(parents=True, exist_ok=True)
        if not isinstance(content, str):
            content = json.dumps(content, ensure_ascii=False)
        path.write_bytes(content.encode("utf-8"))

    def english(self, strings, mapping=None, area="trade"):
        self.put(f"assets/locale/en/{area}.json", strings)
        if mapping is not None:
            self.put(f"assets/locale/en/{area}.map", mapping)

    def german(self, area="trade"):
        path = self.root / f"assets/locale/de/{area}.json"
        return json.loads(path.read_text(encoding="utf-8")) if path.exists() else None

    def run_tool(self, *arguments, fails=False):
        lines = []
        code = loc.main(["--root", str(self.root), *arguments], report=lambda t: lines.append(str(t)))
        output = "\n".join(lines)
        self.assertEqual(code, 1 if fails else 0, output)
        return output


class Properties(unittest.TestCase):
    def text(self, line):
        return legacy.parse("k=" + line)["k"].text

    def test_escapes(self):
        self.assertEqual(self.text(r"\ a\=b\tc\nd\\n e\s"), " a=b\tc\nd\\n e ")

    def test_unicode_escapes(self):
        self.assertEqual(self.text(r"caf\u00e9 \uD83D\uDE00 \\u00e9 \ux"), "café \U0001F600 \\u00e9 ux")

    def test_lines(self):
        parsed = legacy.parse("# c\r\n a.b = x = y \r\n!note\nnoequals\n=x\nk=one\nk=two\n")
        self.assertEqual({k: o.text for k, o in parsed.items()}, {"a.b": " x = y ", "k": "two"})
        self.assertEqual(parsed["a.b"].comment, "c")

    def test_unusual_line_separator_stays_in_the_text(self):
        self.assertEqual(self.text("a\u2028b\x85c"), "a\u2028b\x85c")

    def test_placeholders(self):
        self.assertEqual(legacy.placeholders("{1} {0:0.##} {1,5:F1} {x}"), {0, 1})
        self.assertEqual(legacy.formats("{1} {0:0.##} {2,5:F1}"), {0: "0.##", 2: "F1"})


class Mapping(Case):
    def read(self, text):
        self.put("x.map", text)
        return tables.read_map(self.root / "x.map")

    def test_lines(self):
        entries, problems = self.read("# c\n\n a.combo box = old.key {name}, count\r\nb=old\n")
        self.assertEqual(problems, [])
        self.assertEqual([(e.key, e.old, e.names) for e in entries.values()],
                         [("a.combo box", "old.key", ["name", "count"]), ("b", "old", [])])

    def test_bad_lines(self):
        _, problems = self.read("novalue\na = old 0\nb = old x x\nc = old\nc = old\n")
        self.assertEqual([line for line, _ in problems], [1, 2, 3, 5])


class Convert(Case):
    def test_names_order_and_formats(self):
        self.english({"build": "Build {count} {name}", "row": "{good}, {price} each"},
                     "build = build count name\nrow = trade.row good price\n")
        output = self.run_tool("convert")
        self.assertEqual(self.german(), {"build": "{name}: {count} bauen", "row": "{good}, je {price}"})
        self.assertIn("formatted price as F2", output)
        self.assertNotIn("wording changed", output)

    def test_glue_is_trimmed_like_the_english(self):
        self.english({"stars": "{n} stars"}, "stars = stars n")
        self.run_tool("convert")
        self.assertEqual(self.german(), {"stars": "{n} Sterne"})

    def test_repeated_placeholder(self):
        self.english({"t": "{a} and {a} again"}, "t = twice a")
        self.run_tool("convert")
        self.assertEqual(self.german(), {"t": "{a}"})

    def test_failures_are_reported_and_the_rest_converts(self):
        self.english({"lost": "{a} of {b}", "gone": "Only English", "ok": "Cannot afford", "v": "Build {count} {x}",
                      "n": "Build {count} {name}"},
                     "lost = lost a b\ngone = gone\nok = plain\nv = build count name\nn = build count\n"
                     "none = plain\nok2 = nothing\n")
        output = self.run_tool("convert", fails=True)
        self.assertEqual(self.german(), {"ok": "Zu teuer"})
        self.assertIn("lost has placeholders {0}, English has {0} {1}", output)
        self.assertIn("gone is missing in this language", output)
        self.assertIn("only in the new English: x; only in the mapping: name", output)
        self.assertIn("needs 2 variable names, 1 given", output)
        self.assertIn("none is not in the English table", output)

    def test_changed_wording_is_noted(self):
        self.english({"a": "Too expensive"}, "a = plain")
        self.assertIn("wording changed", self.run_tool("convert"))
        self.english({"a": "cannot afford"})
        self.assertNotIn("wording changed", self.run_tool("convert"))

    def test_running_again_changes_nothing(self):
        self.english({"a": "Cannot afford"}, "a = plain")
        self.run_tool("convert")
        files = {p: p.stat().st_mtime_ns for p in self.root.rglob("*") if p.is_file()}
        self.assertIn("1 unchanged", self.run_tool("convert"))
        self.assertEqual(files, {p: p.stat().st_mtime_ns for p in self.root.rglob("*") if p.is_file()})

    def test_dry_run_writes_nothing(self):
        self.english({"a": "Cannot afford"}, "a = plain")
        self.assertIn("1 added", self.run_tool("convert", "--dry-run"))
        self.assertIsNone(self.german())

    def test_edited_translation_is_kept_until_told_otherwise(self):
        self.english({"a": "Cannot afford", "n": "New"}, "a = plain")
        self.run_tool("convert")
        self.put("assets/locale/de/trade.json", {"n": "Neu", "a": "Nicht genug"})
        for _ in range(2):
            self.assertIn("kept, because someone edited it. Now: Nicht genug", self.run_tool("convert"))
            self.assertEqual(self.german(), {"a": "Nicht genug", "n": "Neu"})
        self.assertIn("It was: Nicht genug", self.run_tool("convert", "--overwrite", "a"))
        self.assertEqual(self.german(), {"a": "Zu teuer", "n": "Neu"})

    def test_translation_written_by_hand_before_the_mapping_is_kept(self):
        self.english({"a": "Cannot afford"}, "a = plain")
        self.put("assets/locale/de/trade.json", {"a": "Hand"})
        self.assertIn("kept", self.run_tool("convert"))
        self.assertEqual(self.german(), {"a": "Hand"})

    def test_own_output_follows_the_mapping(self):
        self.english({"a": "Build {count} {name}"}, "a = build count name")
        self.run_tool("convert")
        self.english({"a": "Build {n} {what}"}, "a = build n what")
        self.assertIn("1 updated", self.run_tool("convert"))
        self.assertEqual(self.german(), {"a": "{what}: {n} bauen"})

    def test_removed_mapping_removes_own_output_only(self):
        self.english({"a": "Cannot afford", "b": "Trader"}, "a = plain\nb = title")
        self.run_tool("convert")
        self.put("assets/locale/de/trade.json", {"a": "Zu teuer", "b": "Krämer"})
        self.english({"a": "Cannot afford", "b": "Trader"}, "")
        self.run_tool("convert")
        self.assertEqual(self.german(), {"b": "Krämer"})

    def test_broken_files_are_left_alone(self):
        self.english({"a": "Cannot afford"}, "a = plain")
        self.run_tool("convert")
        self.english({"a": "Cannot afford"}, "a plain")
        self.run_tool("convert", fails=True)
        self.assertEqual(self.german(), {"a": "Zu teuer"})
        self.english({"a": "Cannot afford"}, "a = plain")
        self.put("assets/locale/de/trade.json", "{ broken")
        self.assertIn("left alone", self.run_tool("convert", fails=True))
        self.assertEqual((self.root / "assets/locale/de/trade.json").read_text(), "{ broken")


class CheckTables(Case):
    def setUp(self):
        super().setUp()
        self.put("src/A.cs", 'class A { string x = Loc.T("a", new { n = 1 }); string y = Loc.T("b"); }')
        self.english({"_comment": "for translators", "a": "{n} of them", "b": "Bee"})

    def test_clean(self):
        self.put("assets/locale/de/trade.json", {"a": "{n} davon"})
        self.assertIn("Untranslated: de 1", self.run_tool("check"))
        self.assertIn("trade b: Bee", self.run_tool("todo", "--lang", "de"))

    def test_bad_translations(self):
        self.put("assets/locale/de/trade.json", {"a": "davon", "b": "{x} Biene", "c": "?"})
        output = self.run_tool("check", fails=True)
        self.assertIn("a lacks {n}", output)
        self.assertIn("b has unknown {x}", output)
        self.assertIn("c is not in the English table", output)

    def test_leftover_old_placeholder(self):
        self.put("assets/locale/de/trade.json", {"a": "{n} {0}", "b": "{0:F1}"})
        output = self.run_tool("check", fails=True)
        self.assertIn("variables need names", output)
        self.assertIn("b has a brace", output)

    def test_bad_json(self):
        for content, problem in (('{"a": "x",}', "not valid JSON"), ('{"a": "{n}", "a": "{n}"}', "appears twice"),
                                 ('{"a": 3}', "not a string"), ("[]", "not a JSON object")):
            self.put("assets/locale/de/trade.json", content)
            self.assertIn(problem, self.run_tool("check", fails=True))

    def test_broken_english_table_does_not_blame_the_code(self):
        self.english("{")
        output = self.run_tool("check", fails=True)
        self.assertIn("Errors: 1.", output)

    def test_table_without_english(self):
        self.put("assets/locale/de/other.json", {})
        self.assertIn("no English table of this name", self.run_tool("check", fails=True))

    def test_mapping(self):
        self.english({"a": "{n} of them", "b": "Bee"}, "a = nothing n\nb = plain\nz = plain\nb = build x y")
        output = self.run_tool("check", fails=True)
        self.assertIn("trade.map:1: error: a: the old key nothing does not exist", output)
        self.assertIn("trade.map:3: error: z is not in the English table", output)
        self.assertIn("trade.map:4: error: b is mapped twice", output)

    def test_one_area(self):
        self.english({"unused": "x"}, area="other")
        self.run_tool("check", "trade")
        self.run_tool("check", "other", fails=True)

    def test_what_needs_translating(self):
        self.assertFalse(tables.translatable("{name}"))
        self.assertFalse(tables.translatable("@Game_Text Words"))
        self.assertTrue(tables.translatable("{count} {species}"))
        self.assertTrue(tables.translatable("Bee"))

    def test_todo_file(self):
        out = self.root / "todo.json"
        self.run_tool("todo", "--out", str(out))
        self.assertEqual(json.loads(out.read_text()), {"de": {"trade": {"a": "{n} of them", "b": "Bee"}}})


class CheckCode(Case):
    def check(self, code, strings, fails=False, **more):
        self.put("src/A.cs", code)
        self.english(strings)
        for area, table in more.items():
            self.english(table, area=area)
        return self.run_tool("check", fails=fails)

    def test_shapes(self):
        self.check("""
            #region it's a "trap
            const string Table = "trade";
            void F() {
                Loc.T(on ? "a1" : off ? "a2" : "a3"); // Loc.T("comment")
                Loc.T(x switch { 1 => "b1", _ => "b2" });
                Loc.T("race." + id + ".many");
                Loc.T($"kind.{(id == "x" ? 1 : 2):D2}");
                Message.Localized(Table, "c", new { name, unit.Count, @class = 1, n = F(1, 2) });
                LocalizationManager.GetOrDefault("trade", "d", null);
                Loc.T("trade", "e"); Loc.T(table: "trade", key: "f", new { x });
                Say($"{Loc.T("g")} {{Loc.T("no")}}", '"', @"C:\\", \"\"\"raw "Loc.T("no2")" \"\"\");
                key = "h"; Loc.T(key);
                /* Loc.T("no3") */
            }""".replace('\\"', '"'),
            {"a1": "x", "a2": "x", "a3": "x", "b1": "x", "b2": "x", "race.fox.many": "x", "kind.01": "x",
             "c": "{name} {Count} {class} {n}", "d": "{free}", "e": "x", "f": "{x}", "g": "x", "h": "x"})

    def test_missing(self):
        output = self.check("""Loc.T("no"); Loc.T(a ? "yes" : "no2"); Loc.T("pre." + x);
            Message.Localized("trade", "no3"); Message.Localized("nowhere", "yes");""", {"yes": "x"}, fails=True)
        for text in ("A.cs:1: error: Loc.T: no is not", "no2 is not", "pre.* is not", "A.cs:2",
                     "no3 is not in the trade table", "no English table nowhere", "Errors: 5."):
            self.assertIn(text, output)

    def test_keys_handed_to_own_methods(self):
        output = self.check("""class A {
            string L(string key) => Message.Localized("trade", key).Resolve();
            void Say(int x, string k, object o = null) { Speak(Loc.T(k, o)); }
            A(string id, string labelKey = "") : base(id) { }
            void M() { L("no1"); Say(1, "no2"); new A("not.a.key", "no3"); new A(labelKey: "no4", id: "i");
                       var o = new B { TitleKey = "no5" }; L("yes"); new A("/x/y", "/yes/no6"); } }""",
                            {"yes": "x"}, fails=True)
        for n in range(1, 7):
            self.assertIn(f"no{n} is not", output)
        self.assertIn("Errors: 6.", output)

    def test_unused(self):
        output = self.check('Loc.T("a"); // loc-used: from.game.*, z', {"a": "x", "from.game.b": "x", "z": "x", "u": "x"},
                            fails=True)
        self.assertIn("u is not used", output)
        self.assertIn("Errors: 1.", output)

    def test_used_in_the_named_table_only(self):
        output = self.check('Message.Localized("trade", "a");', {"a": "x"}, fails=True, other={"a": "x"})
        self.assertIn("other.json: error: a is not used", output)

    def test_key_in_two_tables(self):
        self.assertIn("several tables", self.check('Loc.T("a");', {"a": "x"}, fails=True, other={"a": "x"}))

    def test_variables(self):
        output = self.check('Loc.T("a"); Loc.T("a", new { m = 1 }); Loc.T("a", vars); Loc.T("a", new { n, z });',
                            {"a": "{n}"}, fails=True)
        self.assertEqual(output.count("needs variables not passed: n"), 2)
        self.assertEqual(output.count("does not use"), 2)


GLADES = {"one": "{count} glade revealed", "other": "{count} glades revealed"}


class Plurals(Case):
    """Entries whose value is an object of plural forms."""

    def setUp(self):
        super().setUp()
        self.put("legacy/Strings/pl.properties", "plain=Za drogo\n")
        self.put("legacy/Strings/th.properties", "plain=x\n")
        self.put("src/A.cs", 'class A { string x = Loc.T("glades", new { count = 1 }); string y = Loc.T("b"); '
                             'string z = Loc.T("plurals." + kind + "." + name, new { count }); }')
        self.english({"glades": GLADES, "b": "Bee", "_note": "comment"})
        self.english({"plurals.deposit.Clay Deposit": {"one": "{count} Clay Deposit", "other": "{count} Clay Deposits"}},
                     area="plurals")

    def translate(self, language, table, area="trade"):
        self.put(f"assets/locale/{language}/{area}.json", table)

    def test_read_and_helpers(self):
        self.put("t.json", {"a": "x", "p": {"other": "{n} b", "one": "{n} a {m}"}})
        table = tables.read(self.root / "t.json")
        self.assertTrue(tables.is_plural(table["p"]))
        self.assertFalse(tables.is_plural(table["a"]))
        self.assertEqual(list(tables.forms(table["p"])), ["one", "other"])
        self.assertEqual(tables.variables_of(table["p"]), {"n", "m"})
        self.assertEqual(tables.text_of(table["p"]), "one: {n} a {m} / other: {n} b")
        self.assertEqual(tables.text_of("x"), "x")
        self.assertEqual(tables.categories("pl"), ("one", "few", "many"))
        self.assertEqual(tables.categories("th"), ("other",))
        self.assertEqual(tables.categories("xx"), ("one", "other"))

    def test_bad_entries(self):
        for content, problem in (({"a": {}}, "no forms"), ({"a": {"one": "x", "lots": "y"}}, "not a plural category"),
                                 ({"a": {"one": 1}}, "one form of a is not a string"),
                                 ({"a": {"one": {"other": "x"}}}, "one form of a is not a string"),
                                 ({"_c": {"one": "x"}}, "_c is not a string"), ({"a": ["x"]}, "plural forms"),
                                 ('{"a": {"one": "x", "one": "y"}}', "appears twice")):
            self.put("t.json", content)
            with self.assertRaises(tables.BadTable) as caught:
                tables.read(self.root / "t.json")
            self.assertIn(problem, str(caught.exception))

    def test_clean_translations(self):
        self.translate("de", {"glades": {"one": "{count} Lichtung", "other": "{count} Lichtungen"}, "b": "Biene"})
        self.translate("pl", {"glades": {"one": "{count} polana", "few": "{count} polany", "many": "{count} polan"}})
        self.translate("th", {"glades": {"other": "{count} ทุ่ง"}, "b": "ผึ้ง"})
        output = self.run_tool("check")
        self.assertIn("English strings: 3.", output)
        self.assertIn("de 1, pl 2, th 1", output)

    def test_english_entry(self):
        self.english({"glades": {"one": "glade", "other": "{count} glades", "few": "{count}"}, "b": "Bee"})
        output = self.run_tool("check", fails=True)
        self.assertIn("glades has the plural form few, which en does not use", output)
        self.assertIn("glades: its plural forms have different variables", output)
        self.english({"glades": {"other": "{count} glades{"}, "b": "Bee"})
        output = self.run_tool("check", fails=True)
        self.assertIn("glades lacks the plural form one", output)
        self.assertIn("glades (other) has a brace", output)

    def test_bad_translations(self):
        self.translate("pl", {"glades": {"one": "{count} polana", "few": "{n} polany", "other": "polan"}, "b": {"one": "x"}})
        self.translate("de", {"glades": "Lichtungen", "b": "Biene"})
        self.translate("th", {"glades": {"other": ""}})
        output = self.run_tool("check", fails=True)
        self.assertIn("pl/trade.json: error: glades lacks the plural form many", output)
        self.assertIn("glades has the plural form other, which pl does not use", output)
        self.assertIn("glades (few) lacks {count}, has unknown {n}", output)
        self.assertIn("glades (other) lacks {count}", output)
        self.assertIn("pl/trade.json: error: b is a plural entry, but the English is not", output)
        self.assertIn("de/trade.json: error: glades is a plain string, but the English is not", output)
        self.assertIn("th/trade.json: error: glades (other) lacks {count}", output)
        self.translate("th", {"glades": {"other": " "}})
        self.english({"glades": {"one": "One glade", "other": "Glades"}, "b": "Bee"})
        self.assertIn("glades (other) is blank", self.run_tool("check", fails=True))

    def test_todo(self):
        self.translate("pl", {"glades": {"one": "{count} polana", "few": "{count} polany"}, "b": "Pszczoła"})
        output = self.run_tool("todo", "--lang", "pl", "--lang", "de", fails=True)
        self.assertIn("pl: 2 untranslated", output)  # glades lacks many, and the plurals table
        self.assertIn("glades lacks the plural form many", output)
        self.assertIn("trade glades: one: {count} glade revealed / other: {count} glades revealed", output)
        self.assertIn("de: 3 untranslated", output)
        out = self.root / "todo.json"
        self.run_tool("todo", "--lang", "de", "--out", str(out), fails=True)  # the error in pl
        self.assertEqual(json.loads(out.read_text())["de"]["trade"], {"glades": GLADES, "b": "Bee"})

    def test_same_as_english(self):
        self.translate("de", {"glades": {"one": "{count} Lichtung", "other": "{count} glades revealed"}, "b": "Biene"})
        output = self.run_tool("todo", "--lang", "de", "--same")
        self.assertIn("de: 1 same as English", output)
        self.assertIn("trade glades: one: {count} Lichtung / other: {count} glades revealed", output)

    def test_code(self):
        self.put("src/A.cs", 'class A { string x = Loc.T("glades", new { n = 1 }); string y = Loc.T("b"); } '
                             '// loc-used: plurals.deposit.*')
        output = self.run_tool("check", fails=True)
        self.assertIn("glades needs variables not passed: count", output)
        self.assertIn("Errors: 1.", output)

    def test_unused_plural_entry(self):
        self.put("src/A.cs", 'class A { string y = Loc.T("b"); } // loc-used: plurals.*')
        self.assertIn("glades is not used by the code", self.run_tool("check", fails=True))

    def test_convert_leaves_plural_entries_alone(self):
        self.english({"glades": GLADES, "b": "Cannot afford"}, "b = plain")
        mine = {"glades": {"one": "{count} Lichtung", "other": "{count} Lichtungen"}}
        self.translate("de", mine)
        self.translate("de", {"plurals.deposit.Clay Deposit": {"one": "{count} Lehm", "other": "{count} Lehme"}},
                       area="plurals")
        self.assertIn("3 added", self.run_tool("convert"))
        self.assertEqual(self.german(), {**mine, "b": "Zu teuer"})
        self.assertIn("3 unchanged", self.run_tool("convert"))
        self.english({"glades": GLADES, "b": "Cannot afford"}, "")
        self.run_tool("convert")
        self.assertEqual(self.german(), mine)
        self.run_tool("check")

    def test_game_text(self):
        table = {"glades": GLADES, "b": "@Game_Cost Cannot afford"}
        self.english(table, "")
        self.assertIn("English strings: 3. Untranslated: de 2,", self.run_tool("check"))
        self.assertNotIn("Game_Cost", self.run_tool("find", "--area", "trade"))
        self.translate("de", {"b": "Zu teuer"})  # a translation may replace a game text that reads badly
        self.run_tool("check")
        self.translate("de", {"b": " "})
        self.assertIn("b is blank", self.run_tool("check", fails=True))
        self.translate("de", {"b": "@Game_Cost Zu teuer"})
        self.assertIn("only an English table may name a game text", self.run_tool("check", fails=True))
        self.translate("de", {})
        self.english(table, "b = plain")
        self.assertIn("b is read from the game, so it needs no old translation", self.run_tool("check", fails=True))
        self.english({"glades": GLADES, "b": "@Game_Cost"}, "")
        self.assertIn("a game text is @", self.run_tool("check", fails=True))

    def test_plural_entry_is_never_mapped(self):
        self.english({"glades": GLADES, "b": "Cannot afford"}, "glades = plain\nb = plain")
        problem = "glades is a plural entry. Those are never carried over"
        self.assertIn(problem, self.run_tool("convert", fails=True))
        self.assertIn(problem, self.run_tool("check", fails=True))
        self.english({"glades": GLADES, "b": "Cannot afford"}, "")
        output = self.run_tool("find", "--area", "trade")
        self.assertNotIn("glades", output)
        self.assertIn("glades is a plural entry", self.run_tool("find", "--area", "trade", "glades"))


class Record(Case):
    """Translations remember the English they were made from."""

    def setUp(self):
        super().setUp()
        self.put("src/A.cs", 'Loc.T("a", new { n }); Loc.T("b");')
        self.english({"a": "{n} of them", "b": "Bee"})
        self.translate({"a": "{n} davon", "b": "Biene"})
        self.assertIn("Not recorded yet, run loc.py record: de 2", self.run_tool("check"))
        self.assertIn("de: 2 recorded, 0 stale", self.run_tool("record"))
        self.assertNotIn("recorded", self.run_tool("check"))

    def translate(self, table):
        self.put("assets/locale/de/trade.json", table)

    def test_changed_english_shows_until_the_translation_follows(self):
        self.english({"a": "{n} of them", "b": "Wasp"})
        for _ in range(2):
            self.assertIn("Made from an older English: de 1", self.run_tool("check"))
            self.assertIn("trade b: Wasp Was: Bee Translation: Biene", self.run_tool("todo"))
            self.assertIn("0 recorded, 1 stale", self.run_tool("record"))
        out = self.root / "todo.json"
        self.run_tool("todo", "--out", str(out))
        self.assertEqual(json.loads(out.read_text()), {"de": {"trade": {"b": "Wasp"}}})
        self.translate({"a": "{n} davon", "b": "Wespe"})
        self.assertIn("1 recorded, 0 stale", self.run_tool("record"))
        self.assertNotIn("older English", self.run_tool("check"))
        self.assertNotIn("Bee", (self.root / "tools/strings/sources/english.json").read_text())

    def test_keep(self):
        self.english({"a": "{n} of them", "b": "A bee"})
        self.assertIn("1 recorded, 0 stale", self.run_tool("record", "--keep", "b"))
        self.assertNotIn("older English", self.run_tool("check"))
        self.run_tool("record", "--keep", "nothing", fails=True)

    def test_what_no_longer_works_is_removed(self):
        self.english({"a": "{count} of them"})
        self.assertIn("2 removed", self.run_tool("record"))
        self.assertEqual(self.german(), {})

    def test_a_new_translation_that_does_not_fit_is_kept_for_its_author(self):
        self.english({"a": "{count} of them", "b": "Bee"})
        self.translate({"a": "{zahl} davon", "b": "Biene"})
        self.assertIn("a does not fit its English", self.run_tool("record", fails=True))
        self.assertEqual(self.german()["a"], "{zahl} davon")


class Game(Case):
    """The commands that read the game's own texts."""

    def setUp(self):
        super().setUp()
        self.english({"t": "@Trends Trends", "b": "Bee"})
        self.english({"plurals.ore.A": {"one": "{count} Vein", "other": "{count} Veins"},
                      "plurals.ore.B": {"one": "{count} Vein", "other": "{count} Veins"},
                      "plurals.times": {"one": "{name} x{count}", "other": "{name} x{count}"}}, area="plurals")
        self.put("game/en.json", {"Trends": "Trends", "Ore_Vein": "Vein", "Profession_Vein": "Vein"})
        self.put("game/de.json", {"Trends": "Verlauf", "Ore_Vein": "Ader", "Profession_Vein": "Falsch"})

    def run_game(self, command, *more, **how):
        return self.run_tool(command, "--lang", "de", "--game-texts", str(self.root / "game"), *more, **how)

    def test_lookups(self):
        self.assertIn("t: Trends = Verlauf", self.run_game("terms"))
        self.assertIn("Ore_Vein: Vein = Ader", self.run_game("game", "vei"))

    def test_names(self):
        sheet = self.root / "sheet.json"
        self.run_game("names", str(sheet))
        self.assertEqual(json.loads(sheet.read_text()), {"Vein": {"game": "Ader", "one": "", "other": ""}})
        forms = {"one": "{count} Ader", "other": "{count} Adern"}
        self.put("sheet.json", {"Vein": {"game": "Ader", **forms}})
        self.translate_times()
        self.run_game("names", str(sheet))
        self.assertEqual({k: v for k, v in self.german("plurals").items() if "ore" in k},
                         {"plurals.ore.A": forms, "plurals.ore.B": forms})
        self.assertIn("plurals.times", self.german("plurals"))
        self.put("sheet.json", {"Vein": {"one": "Ader", "other": "{count} Adern"}})
        self.run_game("names", str(sheet), fails=True)

    def test_names_of_goods(self):
        self.english({"plurals.good.P": {"one": "{count} Plank", "other": "{count} Planks"}}, area="plurals")
        self.put("game/en.json", {"Good_Planks_Name": "Planks", "Building_Planks_Name": "Planks"})
        self.put("game/de.json", {"Good_Planks_Name": "Bretter", "Building_Planks_Name": "Falsch"})
        sheet = self.root / "sheet.json"
        self.run_game("names", str(sheet))
        self.assertEqual(json.loads(sheet.read_text()), {"good: Plank": {"game": "Bretter", "one": "", "other": ""}})

    def translate_times(self):
        self.put("assets/locale/de/plurals.json", {"plurals.times": {"one": "{name} x{count}", "other": "{name} x{count}"}})


class Find(Case):
    def test_text(self):
        self.assertIn("new.key = build count what", self.run_tool("find", "Build {count} {what}"))
        self.assertIn("Context: Section note {0}=good, {1}=price", self.run_tool("find", "trade.row"))
        self.assertIn("plain: Cannot afford", self.run_tool("find", "can't afford it"))
        self.assertIn("Nothing similar", self.run_tool("find", "zebra"))

    def test_area(self):
        self.english({"t": "Trader", "b": "Build {n} {x}", "o": "Open", "s": "{n} stars", "z": "Zebra"}, "t = title")
        output = self.run_tool("find", "--area", "trade", "--add")
        self.assertEqual((self.root / "assets/locale/en/trade.map").read_text(),
                         "t = title\nb = build n x\ns = stars n\n")
        self.assertIn("Mapping line: o = word.a", output)  # German says two different things
        self.assertIn("Mapping line: o = word.b", output)
        self.assertIn("Certain: 2. To choose: 1. New: 1.", output)
        self.run_tool("convert")


if __name__ == "__main__":
    unittest.main()
