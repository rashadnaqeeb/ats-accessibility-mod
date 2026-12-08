"""Render every 3D object worth describing to out/3d/<category>/<name>.png and write out/3d.json."""
import json, os, re, sys, time, traceback
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from gamedata import GameData
from render import Assets, Scene, Renderer
import numpy as np

OUT = HERE + "/out/3d"
only = set(sys.argv[1:])
g = GameData()
a = Assets(g)
R = Renderer(800)
man = []
done = {}
WORLD = np.array([[1, 0, 0, 0], [0, 0, -1, 0], [0, 1, 0, 0], [0, 0, 0, 1.]])  # world map pieces point along -Z


HEXKW = dict(root_matrix=WORLD)


class Ptr:
    """Minimal pointer wrapper around an already resolved object."""

    def __init__(self, o):
        self.o, self.m_PathID = o, o.path_id

    def deref(self):
        return self.o


def text(f, k):
    v = f.get(k)
    return g.texts.get(v.get("key"), "") if isinstance(v, dict) else ""


def go_of(o):
    return o if o.type.name == "GameObject" else o.read(check_read=False).m_GameObject.deref()


FLAT = ((0, 0),)*1


def emit(cat, name, title, desc, o, views=None, ground=-.03, **kw):
    if only and cat not in only:
        return
    go = go_of(o)
    e = dict(cat=cat, name=name, title=title, desc=desc, prefab=go.path_id, files=[])
    man.append(e)
    k = (cat, go.path_id, name.rsplit(" ", 1)[0] if cat == "hexes" else 0)
    if k in done:
        e["same_as"], e["files"] = done[k]["name"], done[k]["files"]
        return
    done[k] = e
    safe = re.sub(r"[^\w\-. ()']", "_", name)
    os.makedirs(f"{OUT}/{cat}", exist_ok=True)
    try:
        s = Scene(a, go, tier=0, **kw)
        variants = [("", s)]
        bs = sorted(s.branches) or [0]
        for t in sorted(s.tiers):
            for b in bs if t == max(s.tiers) else bs[:1]:
                variants.append((f" - tier {t}" + (f" variant {b}" if len(bs) > 1 and t == max(s.tiers) else ""),
                                 Scene(a, go, tier=t, branch=b, **kw)))
        for suf, s in variants:
            if not s.draws and not s.quads:
                e.setdefault("empty", []).append(suf or "base")
                continue
            fn = f"{cat}/{safe}{suf}.png"
            (R.view(s, 0, 0) if views == FLAT else R.sheet(s, views, ground) if views else R.sheet(s, ground=ground)).save(f"{OUT}/{fn}")
            e["files"].append(fn)
            R.free(s)
        s = variants[0][1]
        e.update(effects=sorted(set(s.effects)), sprites=sorted(set(s.sprites)), errors=s.errors,
                 notex=sorted({d["mat"]["name"] for d in s.draws if d["mat"]["tex"] is None}),
                 shaders=sorted({d["mat"]["shader"] for d in s.draws if not d["mat"]["shader"].startswith("Universal")}))
    except Exception:
        e["failed"] = traceback.format_exc()[-500:]


PEOPLE = ((180, 5), (215, 10), (145, 10), (0, 5))
t0 = time.time()
models = {}
for o in g.env.objects:
    if o.type.name == "MonoBehaviour" and g.key(o) in g.script:
        models.setdefault(g.script[g.key(o)], []).append(o)

for (ns, cls), objs in sorted(models.items()):
    cat = {"RaceModel": "villagers", "DecorationModel": "decorations", "RelicModel": "events", "AutomatonModel": "creatures",
           "GameNpcModel": "creatures", "ResourceDepositModel": "deposits", "NaturalResourceModel": "trees", "LakeModel": "lakes",
           "OreModel": "ores", "SpringModel": "springs", "ModifierModel": "modifiers", "WorldSealModel": "worldseals",
           "SealPartModel": "sealparts", "GoodModel": None, "WorldEventModel": "worldevents", "BiomeModel": "hexes"}.get(cls)
    if cat is None:
        if ns == "Eremite.Buildings" and cls.endswith("Model") and cls != "GoodModel" and "Recipe" not in cls:
            cat = "buildings"
        else:
            continue
    for o in objs:
        f = g.fields(o)
        n, ti, de = f["m_Name"], text(f, "displayName"), text(f, "description")
        af = o.assets_file
        c = cat
        if cls == "RelicModel":
            if "no reward" in n or n.startswith("DebugNode"):
                continue
            c = "ruins" if "Ruined" in n else "ghosts" if re.match(r"(Angry|Calm) Ghost \d", n) else "events"
        if cls == "RaceModel":
            for k in ("malePrefab", "femalePrefab"):
                emit(c, f"{n} {k[:-6]}", ti, de, g.deref(af, f[k]), PEOPLE)
        elif cls == "BiomeModel":
            seen = []
            for p in f["fields"]:
                if p["m_PathID"] not in seen:
                    seen.append(p["m_PathID"])
            for i, pid in enumerate(seen[:3]):
                emit(c, f"{n} {i+1}", ti, de, af.objects[pid], ((20, 55), (20, 35), (0, 90), (200, 35)), -1e9, material=Ptr(g.deref(af, f["material"])), **HEXKW)
        elif "prefabs" in f:
            for i, p in enumerate(f["prefabs"]):
                x = g.deref(af, p)
                if x:
                    emit(c, f"{n} {i+1}", ti, de, x)
        else:
            x = g.deref(af, f.get("iconGenerationPrefab") or f.get("prefab"))
            if not x:
                continue
            if cls in ("WorldSealModel", "WorldEventModel"):
                emit(c, n, ti, de, x, FLAT, quads=True, hide={"Highlight"})
            elif cls == "ModifierModel":
                ef = g.deref(af, f["effect"])
                q = g.fields(ef) if ef else {}
                emit(c, n, text(q, "displayName"), text(q, "description"), x, None, -1e9, root_matrix=WORLD)
            else:
                emit(c, n, ti, de, x, PEOPLE if c == "creatures" else None,
                     -1e9 if n in ("Port", "Farmfield") or c == "creatures" or cls == "RoadModel" else -.03)
cyst = next(x for x in g.env.objects if x.type.name == "GameObject" and x.peek_name() == "Blight Cyst")
emit("creatures", "Blight Cyst", "Blightrot Cyst", "", cyst, None, -1e9)
if only:  # partial run: keep the other categories' entries
    man = [e for e in json.load(open(HERE + "/out/3d.json")) if e["cat"] not in only] + man
json.dump(man, open(HERE + "/out/3d.json", "w"), indent=1, ensure_ascii=False)
import collections
for c in sorted({e["cat"] for e in man}):
    L = [e for e in man if e["cat"] == c]
    print(c, "models", len(L), "unique", sum("same_as" not in e for e in L), "images", len({x for e in L for x in e["files"]}),
          "FAILED", [e["name"] for e in L if "failed" in e], "EMPTY", [(e["name"]) for e in L if "base" in e.get("empty", [])][:12],
          "ERR", sum(bool(e.get("errors")) for e in L))
print("time", time.time()-t0)
