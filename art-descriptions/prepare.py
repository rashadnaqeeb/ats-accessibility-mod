"""Collect the pictures of every thing into one or a few sheets, and split the writing into batches (out/batches)."""
import json, os, re, glob, collections
from PIL import Image, ImageDraw
G = "out/game/"; os.makedirs("out/sheets", exist_ok=True); os.makedirs("out/batches", exist_ok=True)
D3 = json.load(open("out/3d.json")); D2 = json.load(open("out/2d.json")); B = json.load(open("out/biomes.json"))
REL = [l.rstrip("\n").split("|") for l in open(G + "relics.txt")]
PF = {n: p for n, t, p in REL}; SHOT = {}
for n, t, p in REL:
    if os.path.exists(f"{G}relic {n} a.png"): SHOT.setdefault(p, n)
STATES = dict((l[1:].split(" | ", 1)) for l in open(G + "states.txt").read().split("\n") if " | " in l)
POSES = dict(re.findall(r"\('((?:Calm|Angry) Ghost \d+)', '[^']+', '[^']+'\) \{'([^']+)'", open("out/game/layers.txt").read()))
def load(f, crop=False):
    im = Image.open(f)
    if im.mode != "RGB":
        im = im.convert("RGBA"); bg = Image.new("RGBA", im.size, (120, 120, 120, 255)); im = Image.alpha_composite(bg, im).convert("RGB")
    if crop:
        w, h = im.size; im = im.crop((w // 8, h // 10, w * 7 // 8, h * 9 // 10))
    return im
def sheet(name, pics, cols, w):
    """pics: (label, file, crop)"""
    cells = []
    for label, f, crop in pics:
        im = load(f, crop); k = w / im.width; cells.append((label, im.resize((w, max(1, int(im.height * k))))))
    rows = [cells[i:i + cols] for i in range(0, len(cells), cols)]
    hs = [max(c.height for _, c in r) + 18 for r in rows]
    s = Image.new("RGB", (w * cols, sum(hs)), (60, 60, 60)); dr = ImageDraw.Draw(s); y = 0
    for r, h in zip(rows, hs):
        for i, (label, c) in enumerate(r):
            s.paste(c, (i * w, y + 18)); dr.text((i * w + 4, y + 3), label, fill="white")
        y += h
    f = "out/sheets/" + re.sub(r"[^\w .()-]", "_", name) + ".png"; s.save(f); return os.path.abspath(f)
items = collections.OrderedDict(); alias = {}
def add(group, key, title, sheets, **kw):
    items.setdefault(group, []).append(dict(key=key, title=title, pictures=sheets, **{k: v for k, v in kw.items() if v}))
ex = os.path.exists
for e in D3:
    c, n = e["cat"], e["name"]; key = f"{c}/{n}"; desc = re.sub(r"<[^>]+>|\{\d\}", "", e.get("desc") or "")[:160]
    if n in ("Explorers Lodge", "Fuel Rods Workshop", "Biome Grass Spawner", "Pump Automaton"): continue
    if c in ("trees", "hexes", "worldevents"): continue
    if e.get("same_as"): alias[key] = f"{c}/{e['same_as']}"; continue
    if not e.get("files"): continue
    f0 = "out/3d/" + e["files"][0]; st = {}; sh = []; note = None
    if c == "buildings":
        lv = sorted(glob.glob(f"{G}level {glob.escape(n)} * a.png"))
        if lv:
            st["level"] = [str(i) for i in range(len(lv))]
            for i, f in enumerate(lv):
                s = [x for x in e["files"] if (f"tier {i}" in x if i else "tier" not in x)]
                for x in s: sh.append(sheet(f"{n} L{i}{' v'+x[-5] if 'variant' in x else ''}", [(f"level {i} studio {'choice '+x[-5] if 'variant' in x else ''}", "out/3d/" + x, 0), (f"level {i} in game", f, 1)], 2, 800))
            if any("variant" in x for x in e["files"]): st["choice"] = ["0", "1"]; note = "At level 2 one of two sets of parts shows: choice 0 or choice 1. Use level=2&choice=0 and level=2&choice=1 for what differs between them. The level 2 in-game picture shows neither set."
        elif len(e["files"]) > 1:
            st["hub"] = [str(i) for i in range(len(e["files"]))]
            sh = [sheet(f"{n} H{i}", [(f"hub level {i} studio", "out/3d/" + x, 0)], 1, 900) for i, x in enumerate(e["files"])]
            note = "A hearth with a fire: states fire lit and out. The flames are orange. Hub levels 1 to 3 surround the fire with more and more." ; st["fire"] = ["lit", "out"]
        else:
            p = [("studio", f0, 0)]
            for s in "ab":
                f = f"{G}{n} - active {s}.png"
                if ex(f): p.append(("in game", f, 1))
            sh = [sheet(n, p[:2], 2, 800)]
            if len(p) > 2: sh.append(sheet(n + " back", p[2:], 1, 700))
        ch = STATES.get(n, "none")
        if ch != "none":
            flag = "lived in" if ch.startswith("Inhabited") else "working"
            st[flag.replace(" ", "")] = ["no", "yes"]; note = (note or "") + f" The in-game pictures show it {flag}. These parts switch on or move when it is (names from the game files: Lightshaft and Glow are lit windows, VFX is smoke, steam, fire or sparks, Mill is a wheel): " + ch.split("|", 1)[1].strip()
        if ex(f"{G}{n} - dry a.png") and n not in ("Clan Hall", "Guild House"):
            st["storm"] = ["no", "yes"]; sh.append(sheet(n + " storm", [(f"{l} {s}", f"{G}{n} - {l} {s}.png", 1) for l in ("dry", "storm") for s in "ab"], 2, 750)); note = (note or "") + " Parts of it fold or unfold in the storm. Describe the part, not the dark light." + (" Here the folding parts belong to upgrade levels and are not in the storm pictures: look for folded purple cloth or fans in the level pictures, and if you find them write only the folded look, without a storm slot." if "Harpy House" in n else "")
    elif c in ("events", "ghosts", "ruins"):
        s = SHOT.get(PF.get(n)); p = [("studio", f0, 0)]
        if s: p += [("in game", f"{G}relic {s} a.png", 1)]
        sh = [sheet(f"{c} {n}", p, len(p), 800)]
        if s: sh.append(sheet(f"{c} {n} back", [("in game, other side", f"{G}relic {s} b.png", 1)], 1, 700))
        if c == "ghosts": note = "Animation name: " + POSES.get(n, "?"); 
        extra = sorted(glob.glob(f"{G}relic {glob.escape(n)} - *.png"))
        if extra:
            sh.append(sheet(f"{c} {n} states", [(os.path.basename(x)[6:-4], x, 1) for x in extra], 2, 750)); ks = {"Fishmen Soothsayer": ("no", "Blue", "Red")}.get(n, ("no", "yes")); st["working"] = list(ks)
    elif c == "villagers":
        sh = [sheet("villager " + n, [("studio", f0, 0), ("face", f"{G}villager {n} 2.png", 1), ("front", f"{G}villager {n} 0.png", 1), ("back", f"{G}villager {n} 1.png", 1)], 2, 750)]
    elif c == "springs":
        sh = [sheet("geyser " + n, [("studio", f0, 0), ("in game", f"{G}spring {n[:-2]}.png", 1)], 2, 700)]
    else: sh = [sheet(f"{c} {n}", [("studio", f0, 0)], 1, 900)]
    add({"lakes": "nature", "ores": "nature", "springs": "nature", "creatures": "nature", "deposits": "nature", "worldseals": "world", "modifiers": "world", "villagers": "people"}.get(c, c), key, e["title"], sh, desc=desc, states=st, note=note, effects=e.get("effects"))
for n in [n for n, t, p in REL if n.startswith("Ruined") and "(no reward)" in n]:
    p = PF[n]; o = [x for x, t, q in REL if q == p and any(e["name"] == x and e["cat"] == "ruins" for e in D3)]
    if o: alias["ruins/" + n] = "ruins/" + o[0]
    elif SHOT.get(p) == n: add("ruins", "ruins/" + n, dict((a, b) for a, b, _ in REL)[n], [sheet("ruins " + n, [("in game", f"{G}relic {n} {s}.png", 1) for s in "ab"], 2, 800)], note="Only in-game pictures exist. Ignore what stands around it.")
for p in set(PF.values()):
    ms = [n for n in PF if PF[n] == p and not n.startswith("DebugNode")]
    done = [k for n in ms for k in (f"events/{n}", f"ghosts/{n}", f"ruins/{n}") if any(i["key"] == k for g in items.values() for i in g)]
    for n in ms:
        ks = [f"{c}/{n}" for c in ("events", "ghosts", "ruins")]
        if done and not any(k in done or k in alias for k in ks): alias[done[0].split("/")[0] + "/" + n] = done[0]
for c, g in (("trees", "nature"), ("hexes", "world")):
    by = collections.OrderedDict()
    for e in D3:
        if e["cat"] == c and not e.get("same_as") and e.get("files"): by.setdefault(e["title"], []).append(e)
    for t, es in by.items():
        if t == "Tutorial": continue
        add(g, f"{c}/{t}", t, [sheet(f"{c} {t}", [(x["name"], "out/3d/" + x["files"][0], 0) for x in es[:9]], min(3, len(es)), 560)], note="Several variants of one kind. Write one description true of all: what they share, then how they vary." + (" A piece of the world map seen from above, six-sided." if c == "hexes" else ""))
for b in B:
    t = b["title"]; add("world", f"biomes/{b['name']}", t, [sheet("biome " + t, [(k, f"out/biomes/{t} - {k}.png", 0) for k in ("plain", "close", "above")], 2, 750), sheet("biome seasons " + t, [(k, f"out/biomes/{t} - {k}.png", 0) for k in ("Drizzle", "Clearance", "Storm")], 2, 750)], states={"season": ["Drizzle", "Clearance", "Storm"]}, desc=b["desc"][:200], note="The land of a settlement in this biome: ground, trees, plants, colors, mood. The stone beast with the fire, the red-roofed storehouse and the shape of the clearing are not part of it. Put the season's light and weather in one slot. In the drizzle light rain falls and the light is soft and gray; in the clearance no heavy rain falls and it is bright and warm; in the storm heavy rain falls and all is dark blue. Colors per biome differ: use the pictures.")
def small(cat, group, per, cols, w, note=None):
    es = [e for e in D2 if e["cat"] == cat]
    for i in range(0, len(es), per):
        f = sheet(f"2d {cat} {i}", [(e["title"] or e["name"], "out/2d/" + e["file"], 0) for e in es[i:i + per]], cols, w)
        for e in es[i:i + per]: add(group, f"{cat}/{e['name']}", e["title"] or e["name"], [f], note=note)
small("goods", "goods", 12, 4, 330)
small("worldevents", "paintings", 1, 1, 900, "A painting in an event window.")
small("traders", "paintings", 2, 2, 600, "A portrait.")
small("portraits", "people", 2, 2, 600, "The portrait of a species, head and shoulders.")
small("seals", "home", 8, 4, 330, "The seal's emblem, an icon.")
small("citybuildings", "home", 7, 4, 330, "A small icon.")
small("factions", "home", 5, 2, 600, "An emblem.")
small("home", "home", 1, 1, 900, "In the player's room in the Smoldering City. The empty and the fully decorated room are whole views; each decoration is cut out alone. For a decoration, write one or two sentences that can follow the empty room's description in the same paragraph. Uniforms hang in the room; only one shows at a time.")
small("city", "home", 1, 1, 1100, "The Smoldering City, a painted panorama. 'whole view', 'left', 'centre' and 'right' are views of all of it: write the whole view in full and one sentence or two for the others. Each building is cut out alone: write sentences that can follow the whole view in the same paragraph.")
heads = [e for e in D2 if e["cat"] == "homecharacter"]
for i in range(0, len(heads), 6): hs = sheet(f"2d heads {i}", [(e["name"], "out/2d/" + e["file"], 0) for e in heads[i:i + 6]], 3, 500); [add("home", f"homecharacter/{e['name']}", e["name"], [hs], note="The character who talks to the player at home, with one expression. For each: 'text' is one sentence on the face and gesture only. For the first one, write a full description of the character, and end with the expression.") for e in heads[i:i + 6]]
for e in D2:
    if e["cat"] == "other" and "ortrait" in e["name"]: add("people", f"portraits/{e['name']}", e["name"], [sheet("2d " + e["name"], [("", "out/2d/" + e["file"], 0)], 1, 600)], note="A portrait.")
json.dump(alias, open("data/aliases.json", "w"), indent=1, sort_keys=True)
SIZE = {"goods": 80, "home": 80, "paintings": 45, "people": 45, "nature": 45}
for f in glob.glob("out/batches/*.json"): os.remove(f)
for g, l in items.items():
    k = SIZE.get(g, 38); n = -(-len(l) // k); k = -(-len(l) // n)
    for i in range(n): json.dump(l[i * k:(i + 1) * k], open(f"out/batches/{g}{i + 1 if n > 1 else ''}.json", "w"), indent=1)
    print(g, len(l), "in", n)
print("aliases", len(alias))
