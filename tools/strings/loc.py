#!/usr/bin/env python3
"""String tools for the mod. See docs/strings.md.

  loc.py find "some English text"      the old string it carries over from
  loc.py find --area trader            suggestions for every unmapped string of an area
  loc.py convert [area ...]            carry the old translations over
  loc.py check [area ...]              check code, tables, translations and mappings
  loc.py todo [--lang de] [area ...]   what is still untranslated, or made from an older English
  loc.py record [--lang de]            remember the English each translation was made from
  loc.py terms --lang de               the game's words the mod uses most
  loc.py game "some words" --lang de   search the game's own texts
  loc.py names --lang de sheet.json    fill plurals.json from a sheet of names
"""
import argparse
import sys
from pathlib import Path

import check
import convert
import find
import game
import sources
from tables import Project


def main(argv=None, report=print):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--root", default=Path(__file__).resolve().parents[2], help="project folder, for trial runs")
    parser.add_argument("--legacy", help="folder of the old .properties files")
    commands = parser.add_subparsers(dest="command", required=True)

    c = commands.add_parser("find", help="find the old key for a string")
    c.add_argument("text", nargs="*", help="English text or an old key; with --area, new keys")
    c.add_argument("--area", help="suggest for this area's unmapped strings")
    c.add_argument("--add", action="store_true", help="with --area: write the certain ones into the mapping file")
    c.add_argument("--limit", type=int, default=3, help="how many suggestions")

    c = commands.add_parser("convert", help="carry the old translations over")
    c.add_argument("areas", nargs="*")
    c.add_argument("--overwrite", action="append", default=[], metavar="KEY",
                   help="replace this key even where someone edited the translation")
    c.add_argument("--dry-run", action="store_true", help="report, write nothing")

    c = commands.add_parser("check", help="check everything; fails on errors")
    c.add_argument("areas", nargs="*")

    c = commands.add_parser("todo", help="list what is untranslated")
    c.add_argument("areas", nargs="*")
    c.add_argument("--lang", action="append", default=[], help="only this language")
    c.add_argument("--out", help="write language, area, key and English text to this JSON file")
    c.add_argument("--same", action="store_true", help="list translations identical to English instead")

    c = commands.add_parser("record", help="remember the English each translation was made from")
    c.add_argument("--lang", action="append", default=[], help="only this language")
    c.add_argument("--keep", action="append", default=[], metavar="KEY",
                   help="the translation still fits although the English changed")

    for name, about in (("terms", "the game's words the mod uses most"), ("game", "search the game's own texts"),
                        ("names", "make a sheet for plurals.json, or write the table from a filled one")):
        c = commands.add_parser(name, help=about)
        c.add_argument("--lang", required=True)
        c.add_argument("--game-texts", help="folder of the game's texts, one JSON file per language")
        if name == "game":
            c.add_argument("text", nargs="+", help="English words")
            c.add_argument("--limit", type=int, default=15)
        if name == "names":
            c.add_argument("sheet", help="the sheet's JSON file; made when it does not exist")

    a = parser.parse_args(argv)
    project = Project(a.root, a.legacy)
    if a.command == "find":
        if a.area:
            return find.run_area(project, a.area, a.text, a.add, a.limit, report)
        if not a.text or a.add:
            parser.error("find needs a text, or --area")
        return find.run_text(project, " ".join(a.text), a.limit, report)
    if a.command == "convert":
        return convert.run(project, a.areas, report, a.overwrite, a.dry_run)
    if a.command == "check":
        return check.run(project, a.areas, report)
    if a.command == "record":
        return sources.run(project, a.lang, a.keep, report)
    if a.command == "terms":
        return game.run_terms(project, a.lang, a.game_texts, report)
    if a.command == "game":
        return game.run_search(" ".join(a.text), a.lang, a.game_texts, a.limit, report)
    if a.command == "names":
        return game.run_names(project, a.lang, a.sheet, a.game_texts, report)
    return check.run_todo(project, a.lang, a.areas, report, a.out, a.same)


if __name__ == "__main__":
    for stream in (sys.stdout, sys.stderr):  # Windows consoles and pipes default to a code page
        stream.reconfigure(encoding="utf-8", errors="replace")
    sys.exit(main())
