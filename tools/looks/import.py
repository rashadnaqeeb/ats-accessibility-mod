#!/usr/bin/env python3
"""Bring the descriptions of how things look into the mod.

import.py <art-descriptions folder>

Reads the writers' files (data/*.json, shared.json) and writes assets/looks/en/<kind>.json, one
file per kind of thing, and assets/looks/keys.json, which the mod uses in every language:
"aliases" (a thing that shares another's look) and "objects" (trees, nodes, ponds, ore and
geysers: the game's model name, and the name of the object on the map, to the description).
"""
import collections, glob, json, os, sys

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "assets", "looks")
# Pictures that are no thing of the game's, and things the game does not show.
SKIP = {"city/left", "city/centre", "city/right", "home/Fully decorated room", "factions/Forest", "factions/Town",
	"buildings/Explorers Lodge", "buildings/Fuel Rods Workshop", "creatures/Pump Automaton", "goods/TEMP_Meta_Exp"}
# The writers named a world map hex by the biome's English name. The mod has the model's.
HEXES = {"Coastal Grove": "Bay", "Rocky Ravine": "Cave", "Scarlet Orchard": "Moorlands", "Bamboo Flats": "Poro Biome",
	"Sealed Forest": "Sealed Biome", "Marshlands": "The Marshlands", "Ashen Thicket": "Wasteland"}

def write(path, data):
	os.makedirs(os.path.dirname(path), exist_ok=True)
	with open(path, "w", encoding="utf-8", newline="\n") as f:
		json.dump(data, f, ensure_ascii=False, indent="\t")
		f.write("\n")

def main(source):
	kinds = collections.defaultdict(dict)
	for path in sorted(glob.glob(os.path.join(source, "data", "*.json"))):
		if os.path.basename(path) in ("aliases.json", "keys.json"): continue
		for key, entry in json.load(open(path, encoding="utf-8")).items():
			if key in SKIP: continue
			kind, name = key.split("/", 1)
			if kind == "hexes": name = HEXES.get(name, name)
			if name in kinds[kind]: sys.exit("twice: " + key)
			kinds[kind][name] = entry
	for name, text in json.load(open(os.path.join(source, "shared.json"), encoding="utf-8")).items():
		kinds["shared"][name.lstrip("@")] = {"text": text}

	has = {kind + "/" + name for kind in kinds for name in kinds[kind]}
	aliases = {k: v for k, v in json.load(open(os.path.join(source, "data", "aliases.json"), encoding="utf-8")).items() if v not in SKIP}
	objects = {}
	for rows in json.load(open(os.path.join(source, "data", "keys.json"), encoding="utf-8")).values():
		for row in rows:
			key = aliases.get(row["key"], row["key"])
			# The first of a model's variants stands for the model.
			objects.setdefault(row["model"], key)
			objects.setdefault(row["model"] + "/" + row["prefab"], key)
	missing = sorted({v for v in list(aliases.values()) + list(objects.values()) if v not in has})
	if missing: sys.exit("no description: " + ", ".join(missing))

	for old in glob.glob(os.path.join(ROOT, "en", "*.json")): os.remove(old)
	for kind, entries in kinds.items(): write(os.path.join(ROOT, "en", kind + ".json"), dict(sorted(entries.items())))
	write(os.path.join(ROOT, "keys.json"), {"aliases": dict(sorted(aliases.items())), "objects": dict(sorted(objects.items()))})
	print(len(has), "descriptions in", len(kinds), "files")

main(sys.argv[1])
