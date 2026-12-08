"""Link description keys that are not plain model names to the game's models and prefabs: data/keys.json."""
import json, struct, sys, re, collections
from gamedata import GameData
g = GameData(); out = {}
D3 = json.load(open("out/3d.json")); same = {(e["cat"], e["name"]): e.get("same_as") for e in D3}; title = {(e["cat"], e["name"]): e["title"] for e in D3}
def name(o):
    r = o.read(check_read=False); return r.m_Name if o.type.name == "GameObject" else r.m_GameObject.read().m_Name
for cls, cat in (("ResourceDepositModel", "deposits"), ("NaturalResourceModel", "trees"), ("LakeModel", "lakes"), ("OreModel", "ores"), ("SpringModel", "springs")):
    for o in g.models(cls):
        f = g.fields(o); ps = f.get("prefabs") or [f.get("prefab")]
        for i, p in enumerate(ps):
            x = g.deref(o.assets_file, p)
            if not x: continue
            k = f"{f['m_Name']} {i+1}" if "prefabs" in f else f["m_Name"]; k = same.get((cat, k)) or k
            key = f"{cat}/{title.get((cat, k), k)}" if cat == "trees" else f"{cat}/{k}"
            out.setdefault(cat, []).append(dict(model=f["m_Name"], prefab=name(x), key=key))
json.dump(out, open("data/keys.json", "w"), indent=1)
print({k: len(v) for k, v in out.items()})
if "-refs" in sys.argv:
    def path(go):
        n = [go.m_Name]; t = next(c.component.read() for c in go.m_Component if c.component.type.name in ("Transform", "RectTransform"))
        while t.m_Father.path_id: t = t.m_Father.read(); n.append(t.m_GameObject.read().m_Name)
        return "/".join(reversed(n))
    want = [(o, o.peek_name()) for o in g.env.objects if o.type.name == "Sprite" and "ortrait" in o.peek_name() and not re.search("small|frame", o.peek_name(), re.I)]
    for o in g.env.objects:  # a pointer is the number of the file in this file's list, then the object's id
        if o.type.name != "MonoBehaviour": continue
        af = o.assets_file; ids = {af.name.lower(): 0, **{e.path.split("/")[-1].lower(): i + 1 for i, e in enumerate(af.externals)}}; raw = None
        for sp, n in want:
            i = ids.get(sp.assets_file.name.lower())
            if i is None: continue
            raw = raw or o.get_raw_data()
            if struct.pack("<iq", i, sp.path_id) in raw:
                try: where = path(o.read(check_read=False).m_GameObject.read())
                except Exception: where = getattr(o.read(check_read=False), "m_Name", "")
                print(n, "<-", g.script.get(g.key(o)), where)
    for o in g.env.objects:
        s = g.script.get(g.key(o), ("", ""))[1] if o.type.name == "MonoBehaviour" else ""
        if s.endswith("CapitalStructure") or s == "CapitalHome":
            f = g.fields(o); m = g.deref(o.assets_file, f.get("model")); v = g.deref(o.assets_file, f.get("view"))
            print("CITY", s, path(o.read(check_read=False).m_GameObject.read()), "model", g.fields(m)["m_Name"] if m else None, "view", path(v.read(check_read=False).m_GameObject.read()) if v else None)
