"""Flat art: portraits, icons and event paintings straight from the files, plus the layered Smoldering City
and home screens assembled the way the game lays them out. Writes out/2d/... and out/2d.json."""
import json, os, re, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from gamedata import GameData
from render import Assets, Scene, Renderer

OUT = HERE + "/out/2d"
g = GameData()
a = Assets(g)
R = Renderer(800)
man = []


def text(f, k):
    v = f.get(k)
    return g.texts.get(v.get("key"), "") if isinstance(v, dict) else ""


def save(im, cat, name, title="", desc="", **kw):
    os.makedirs(f"{OUT}/{cat}", exist_ok=True)
    fn = f"{cat}/" + re.sub(r"[^\w\-. ()']", "_", name) + ".png"
    im.save(f"{OUT}/{fn}")
    man.append(dict(cat=cat, name=name, title=title, desc=desc, file=fn, size=im.size, **kw))


SPRITES = [("RaceModel", "portraits", ["icon", "widePortrait"]), ("TraderModel", "traders", ["icon"]),
           ("GoodModel", "goods", ["icon"]), ("WorldEventModel", "worldevents", ["icon"]),
           ("WorldSealModel", "seals", ["icon"]), ("BiomeModel", "biomes", ["icon"]),
           ("CapitalStructureModel", "citybuildings", ["icon"]), ("SealKitModel", "sealkits", ["icon"]),
           ("SealPartModel", "sealparts", ["icon"]), ("WaterModel", "waters", ["icon", "roundIcon"]),
           ("MetaCurrencyModel", "currencies", ["icon"]), ("TwitchFactionModel", "factions", ["icon"]),
           ("FactionModel", "factions", ["tradeRoutesFrame"])]
for cls, cat, keys in SPRITES:
    for o in g.models(cls):
        f = g.fields(o)
        for k in keys:
            s = g.deref(o.assets_file, f.get(k))
            if s:
                save(s.read().image.convert("RGBA"), cat, f["m_Name"] + ("" if k == keys[0] else " " + k),
                     text(f, "displayName"), text(f, "description"), sprite=s.peek_name())

# Portraits that no model points at: altar, newcomers, seal keeper, cat, elders...
used = {m["sprite"] for m in man}
for o in g.env.objects:
    if o.type.name == "Sprite":
        n = o.peek_name()
        if re.search(r"portrait|^Crest |^Wiki_|Event_Illustration", n, re.I) and n not in used and not re.search("small|frame|round", n, re.I):
            used.add(n)
            save(o.read().image.convert("RGBA"), "other", n, sprite=n)


def find(level, name, parent=None):
    for o in g.files[level].objects.values():
        if o.type.name in ("Transform", "RectTransform"):
            t = o.read()
            x = t.m_GameObject.deref()
            if x.peek_name() == name:
                p = t.m_Father.read().m_GameObject.read().m_Name if t.m_Father.m_PathID else None
                if parent is None or p == parent:
                    return x


# Home: the empty room, then each decoration in place and on its own
room = find("level3", "BG ROOM")
wide = dict(size=(1600, 900), bg=(0, 0, 0))
save(R.view(Scene(a, room, quads=True), 0, 0, **wide), "home", "Empty room")
decos, stages = [], []
for cls, lst in (("HomeDecoration", decos), ("HomeDecorationSetElement", stages)):
    for o in g.models(cls):
        f = g.fields(o)
        go = g.deref(o.assets_file, f["m_GameObject"]).read()
        m = g.deref(o.assets_file, f["model"])
        lst.append((go.m_Name, g.fields(m), next(r for r in go.m_Component if g.script.get(g.key(getattr(r, "component", r).deref()), ("", ""))[1] == "Image")))
names = set()
for n, f, im in decos + stages:
    if f["m_Name"] in names:  # the popup exists in both the world map and settlement scenes
        continue
    names.add(f["m_Name"])
    r = getattr(im, "component", im).deref()
    s = g.deref(r.assets_file, g.fields(r)["m_Sprite"])
    save(s.read().image.convert("RGBA"), "home", f["m_Name"], text(f, "displayName"), text(f, "description"), sprite=s.peek_name())
save(R.view(Scene(a, room, quads=True, show={n for n, _, _ in decos} | {"Stage 10"}), 0, 0, **wide), "home", "Fully decorated room")
poses = sorted({g.deref(o.assets_file, g.fields(o)["m_GameObject"]).peek_name() for o in g.models("BodyPose")})
icon = find("level3", "Icon", "Content")
for o in g.files["level3"].objects.values():  # the dialogue character's layered figure
    if o.type.name == "RectTransform" and o.read().m_GameObject.read().m_Name == "Arms":
        icon = o.read().m_Father.read().m_GameObject.deref()
for p in poses:
    if "HEAD" in p:
        s = Scene(a, icon, quads=True, show={p, "ARM_NEUTRAL 1", "BODY_NEUTRAL 1", "SHOULDER_NEUTRAL 1"})
        save(R.view(s, 0, 0, size=(900, 900)), "homecharacter", p)

# Smoldering City, from the game's own camera position
city = find("level3", "Capital", "Capital")
s = Scene(a, city, quads=True, in_place=True)
s.draws = []
for nm, x, fov in (("whole view", -100, 60), ("left", -110, 35), ("centre", -100, 35), ("right", -90, 35)):
    save(R.view(s, 0, 0, size=(1920, 1080), bg=(0, 0, 0), persp=((x, 0, -20), fov)), "city", nm)
for q in s.quads:
    if q["name"] in ("Citadel", "Market", "BrassForge", "Vanguard Spire", "Cathedral", "PioneersGate", "First Dawn Headquaters",
                     "Obsidian Archives", "Home"):
        save(a.tex_c[q["mat"]["tex"]], "city", q["name"])
json.dump(man, open(HERE + "/out/2d.json", "w"), indent=1, ensure_ascii=False)
import collections
print(collections.Counter(m["cat"] for m in man))
