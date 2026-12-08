#!/usr/bin/env python3
"""Check the translations of the descriptions of how things look.

check.py [language ...]

Every file in assets/looks/<language> must have the English file's shape: the same names, the same
states, and for each name the same sentences and conditions in the same order. Says what is wrong,
then how many descriptions each language has. A description that is missing is no error: the mod
speaks the English one.
"""
import glob, json, os, sys

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "assets", "looks")

def shape(entry):
	return entry.get("states"), [list(slot) if isinstance(slot, dict) else None for slot in entry["text"]]

def blank(entry):
	texts = [text for slot in entry["text"] for text in (slot.values() if isinstance(slot, dict) else [slot])]
	return any(not isinstance(text, str) or not text.strip() for text in texts)

def load(language):
	return {os.path.basename(path): json.load(open(path, encoding="utf-8"))
		for path in sorted(glob.glob(os.path.join(ROOT, language, "*.json")))}

def main(languages):
	english = load("en")
	total = sum(len(entries) for entries in english.values())
	errors = 0
	for language in languages or sorted(d for d in os.listdir(ROOT) if d != "en" and os.path.isdir(os.path.join(ROOT, d))):
		done = 0
		for file, entries in load(language).items():
			for name, entry in entries.items():
				source = english.get(file, {}).get(name)
				if source is None: wrong = "not in the English"
				elif shape(entry) != shape(source): wrong = "other states, sentences or conditions than the English"
				elif blank(entry): wrong = "an empty sentence"
				else:
					done += 1
					continue
				errors += 1
				print(f"{language}/{file}: {name}: {wrong}")
		print(f"{language}: {done} of {total}")
	print("Errors:", errors)
	return 1 if errors else 0

sys.exit(main(sys.argv[1:]))
