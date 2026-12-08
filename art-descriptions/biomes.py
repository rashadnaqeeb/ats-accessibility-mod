"""Render each biome as a starting settlement: real terrain, real trees, Ancient Hearth and main storage,
seen from the game camera in each season's colour grading. Writes out/biomes/..."""
import json, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import numpy as np
from PIL import Image
from gamedata import GameData
from render import Assets, Scene, Renderer

OUT = HERE + "/out/biomes"
os.makedirs(OUT, exist_ok=True)
g = GameData(levels=False, bundles=True)
a = Assets(g)
R = Renderer(800)
cont = dict(g.env.container.items())
rng = np.random.default_rng(7)
FOLDER = {"Royal Woodlands": "Forest/Forest Map 01", "Bay": "Bay/Bay 01", "Cave": "Cave/Cave Map 01",
          "Coral Forest": "Coral Forest/Coral Forest 01", "Cursed Royal Woodlands": "Cursed Forest/Cursed Map 01",
          "Moorlands": "Moorlands/Moorlands Map 01", "Poro Biome": "Poro Biome/Poro Biome 01",
          "Sealed Biome": "Sealed Biome/Sealed Map 01", "The Marshlands": "Marshlands/Marshlands Map 01",
          "Wasteland": "Wasteland/Wasteland Map 01"}


def deref(o):
    return o.deref() if hasattr(o, "deref") else o


def go_of(o):
    return o if o.type.name == "GameObject" else o.read(check_read=False).m_GameObject.deref()


def linear(c):
    return np.where(c <= .04045, c/12.92, ((c+.055)/1.055)**2.4)


def srgb(c):
    c = np.clip(c, 0, None)
    return np.where(c <= .0031308, c*12.92, 1.055*c**(1/2.4)-.055)


def terrain(prefab, cx, cz, half=34, ppu=36):
    """Bake the terrain around the start position into one textured mesh."""
    for c in children(prefab):
        comps = {getattr(x, "component", x).deref().type.name: getattr(x, "component", x).deref() for x in c[0].m_Component}
        if "Terrain" in comps:
            td, pos = comps["Terrain"].read().m_TerrainData.read(), c[1].m_LocalPosition
            break
    hm = td.m_Heightmap
    n, sc = hm.m_Resolution, hm.m_Scale
    H = np.array(hm.m_Heights, "f8").reshape(n, n)/32766*sc.y + pos.y
    ix = np.arange(max(0, int((cx-half-pos.x)/sc.x)), min(n, int((cx+half-pos.x)/sc.x)+1))
    iz = np.arange(max(0, int((cz-half-pos.z)/sc.z)), min(n, int((cz+half-pos.z)/sc.z)+1))
    X, Z = np.meshgrid(ix, iz)
    V = np.c_[(X*sc.x+pos.x).ravel(), H[Z, X].ravel(), (Z*sc.z+pos.z).ravel()]
    gz, gx = np.gradient(H, sc.z, sc.x)
    N = np.c_[-gx[Z, X].ravel(), np.ones(X.size), -gz[Z, X].ravel()]
    w, h = len(ix), len(iz)
    q = (np.arange(h-1)[:, None]*w + np.arange(w-1)).ravel()
    T = np.vstack([np.c_[q, q+w, q+1], np.c_[q+1, q+w, q+w+1]])
    lo, hi = V.min(0), V.max(0)
    UV = np.c_[(V[:, 0]-lo[0])/(hi[0]-lo[0]), (V[:, 2]-lo[2])/(hi[2]-lo[2])]
    px = int((hi[0]-lo[0])*ppu)
    u = lo[0]+(np.arange(px)+.5)/ppu-pos.x  # terrain-local coordinates of every baked pixel
    v = lo[2]+(np.arange(px)+.5)*(hi[2]-lo[2])/(hi[0]-lo[0])/ppu-pos.z
    size = (n-1)*sc.x
    out = np.zeros((px, px, 3))
    alph = [np.asarray(t.read().image.convert("RGBA"))[::-1]/255. for t in td.m_SplatDatabase.m_AlphaTextures]
    for i, l in enumerate(td.m_SplatDatabase.m_TerrainLayers):
        A = alph[i//4][:, :, i % 4]
        m = A.shape[0]
        im = Image.fromarray((A*255).astype("u1"))
        box = (u[0]/size*m, v[0]/size*m, u[-1]/size*m, v[-1]/size*m)
        W = np.asarray(im.resize((px, px), Image.BILINEAR, box=box))/255.
        if W.max() == 0:
            continue
        l = l.read()
        t = np.asarray(l.m_DiffuseTexture.read().image.convert("RGB"))[::-1]/255.
        th, tw = t.shape[:2]
        s = t[((v/l.m_TileSize.y) % 1*th).astype(int)][:, ((u/l.m_TileSize.x) % 1*tw).astype(int)]
        out += linear(s)*W[..., None]
    tex = Image.fromarray((np.clip(srgb(out), 0, 1)*255).astype("u1")[::-1]).convert("RGBA")
    k = ("terrain", prefab.path_id)
    a.tex_c[k] = tex
    mat = dict(name="terrain", shader="", tex=k, st=(1, 1, 0, 0), color=(1, 1, 1, 1), cutoff=0., transparent=False, emis=None,
               emis_col=(0, 0, 0), fx=False)
    return dict(V=V, N=N, UV=UV, C=None, T=T, mat=mat, name="terrain"), lambda x, z: H[int(round((z-pos.z)/sc.z)), int(round((x-pos.x)/sc.x))]


def children(go):
    t = next(getattr(c, "component", c).deref() for c in go.read().m_Component if getattr(c, "component", c).deref().type.name == "Transform")
    return [(c.read().m_GameObject.read(), c.read()) for c in t.read().m_Children]


def place(draws, x, y, z, rot=0., s=1.):
    c, n = np.cos(rot)*s, np.sin(rot)*s
    M = np.array([[c, 0, n], [0, s, 0], [-n, 0, c]])
    return [(id(d["mat"]), d["mat"], d["V"] @ M.T + [x, y, z], d["N"] @ M.T, d["UV"], d["T"]) for d in draws]


def grade(im, prof):
    """Approximate URP ColorAdjustments + SplitToning + Vignette."""
    x = linear(np.asarray(im)/255.)

    def val(c, k, d):
        p = prof.get(c, {}).get(k)
        return p["m_Value"] if p and p.get("m_OverrideState") else d
    rgb = lambda c: np.array([c["r"], c["g"], c["b"]])
    W = np.array([.2126, .7152, .0722])
    x = x*2**val("ColorAdjustments", "postExposure", 0.)
    x = np.maximum((x/.4135884)**1, 0)*.4135884
    ct = val("ColorAdjustments", "contrast", 0.)/100+1
    L = np.log2(x*5.555556+.047996)*.073492+.386  # LogC-style contrast around mid grey, as URP does
    x = np.maximum((2**(((L-.4135884)*ct+.4135884-.386)/.073492)-.047996)/5.555556, 0)
    cf = val("ColorAdjustments", "colorFilter", None)
    if cf:
        x = x*linear(rgb(cf))
    sh, hi = val("SplitToning", "shadows", None), val("SplitToning", "highlights", None)
    if sh or hi:
        b = val("SplitToning", "balance", 0.)/100
        s = np.clip(srgb(x), 0, 1)
        l = np.clip((s @ W)+b, 0, 1)[..., None]
        soft = lambda p, q: np.where(q < .5, 2*p*q+p*p*(1-2*q), np.sqrt(p)*(2*q-1)+2*p*(1-q))
        s = soft(s, .5+((rgb(sh) if sh else .5)-.5)*(1-l))
        s = soft(s, .5+((rgb(hi) if hi else .5)-.5)*l)
        x = linear(s)
    sat = val("ColorAdjustments", "saturation", 0.)/100+1
    l = (x @ W)[..., None]
    x = np.maximum(l+(x-l)*sat, 0)
    vi = val("Vignette", "intensity", 0.)
    if vi:
        h, w = x.shape[:2]
        yy, xx = np.mgrid[0:h, 0:w]
        d = np.stack([np.abs(xx/w-.5), np.abs(yy/h-.5)], -1)*vi*3
        f = np.clip(1-(d**2).sum(-1), 0, 1)**(val("Vignette", "smoothness", .2)*5)
        vc = val("Vignette", "color", None)
        vc = linear(rgb(vc)) if vc else np.zeros(3)
        x = x*(vc+(1-vc)*f[..., None])
    return Image.fromarray((np.clip(srgb(x), 0, 1)*255).astype("u1"))


def profiles(prefab):
    out = {}
    for c, t in children(prefab):
        if "Weather Effects" not in c.m_Name:
            continue
        for k in t.m_Children:
            x = k.read().m_GameObject.read()
            if not x.m_Name.startswith("PostProcessing_"):
                continue
            for m in x.m_Component:
                r = getattr(m, "component", m).deref()
                if g.script.get(g.key(r), ("", ""))[1] == "Volume":
                    p = g.deref(r.assets_file, g.fields(r)["sharedProfile"])
                    q = {}
                    for cc in g.fields(p)["components"]:
                        o = g.deref(p.assets_file, cc)
                        f = g.fields(o)
                        if f.get("active", 1):
                            q[g.script[g.key(o)][1]] = f
                    out[x.m_Name.split("_")[1]] = q
    return out


man = []
for o in g.models("BiomeModel"):
    f = g.fields(o)
    n = f["m_Name"]
    if n not in FOLDER or (sys.argv[1:] and n not in sys.argv[1:]):
        continue
    title = g.texts[f["displayName"]["key"]]
    base = f"Assets/Maps/{FOLDER[n]}/"
    pf = deref(next(v for k, v in cont.items() if k.startswith(base) and k.endswith(".prefab")))
    j = json.loads(deref(next(v for k, v in cont.items() if k.startswith(base) and k.endswith(".json"))).read().m_Script)
    cx, cz = j["initialPositions"][0]["x"]+.5, j["initialPositions"][0]["y"]+.5
    ground, height = terrain(pf, cx, cz)
    parts = []
    kinds = []
    for r in g.fields(g.deref(o.assets_file, f["mapResources"]))["resourcesRules"]:
        m = g.deref(o.assets_file, r["resource"])
        kinds.append([Scene(a, go_of(g.deref(m.assets_file, p))).draws for p in g.fields(m)["prefabs"]])
    # Ragged starting glade plus two neighbouring ones; everything else is forest, species in patches like the game
    glades = [(cx, cz, 7.5), (cx+15, cz+8, 4.), (cx-9, cz+15, 4.5)]
    ph = rng.uniform(0, 6.28, 4)
    for x in np.arange(cx-27, cx+28):
        for z in np.arange(cz-20, cz+32):
            if j["Map"][int(x)][int(z)] == 30 or any(np.hypot(x-a0, z-b0) < r0+np.sin(3*np.arctan2(z-b0, x-a0)+ph[0])*1.2 for a0, b0, r0 in glades):
                continue
            s = (np.sin(x*.2+ph[1])+np.sin(z*.2+ph[2])+np.sin((x+z)*.13+ph[3])+3)/6
            kd = kinds[min(int(s*len(kinds)), len(kinds)-1)]
            parts += place(kd[rng.integers(len(kd))], x+rng.uniform(-.1, .1), 0, z+rng.uniform(-.1, .1), rng.uniform(0, 6.28), rng.uniform(.9, 1.1))
    for key, dx, dz in (("mainHearth", -2, -2), ("mainStorage", 2.5, -1)):
        m = g.deref(o.assets_file, f[key])
        parts += place(Scene(a, go_of(g.deref(m.assets_file, g.fields(m)["prefab"])), tier=0).draws, cx+dx, 0, cz+dz)
    sc = Scene.__new__(Scene)
    sc.a, sc.quads, sc.draws = a, [], [ground]
    by = {}
    for p in parts:
        by.setdefault(p[0], []).append(p)
    for ps in by.values():
        off = np.cumsum([0]+[len(p[2]) for p in ps[:-1]])
        sc.draws.append(dict(mat=ps[0][1], V=np.vstack([p[2] for p in ps]), N=np.vstack([p[3] for p in ps]), C=None, name="",
                             UV=np.vstack([p[4] for p in ps]), T=np.vstack([p[5]+i for p, i in zip(ps, off)])))
    pr = profiles(pf)
    cam = lambda yaw, pitch, dist, fov, size=(1280, 720): R.view(sc, yaw, pitch, size=size, bg=(.12, .14, .17), persp=(
        (cx-np.sin(np.radians(yaw))*np.cos(np.radians(pitch))*dist, np.sin(np.radians(pitch))*dist,
         cz-np.cos(np.radians(yaw))*np.cos(np.radians(pitch))*dist), fov))
    game = cam(25, 50, 23, 40)
    files = []
    for nm, im in [("plain", game), ("close", cam(25, 22, 15, 45)), ("above", cam(25, 62, 36, 40))] + [(s, grade(game, p)) for s, p in pr.items()]:
        im.save(f"{OUT}/{title} - {nm}.png")
        files.append(f"{title} - {nm}.png")
    R.free(sc)
    man.append(dict(name=n, title=title, desc=g.texts.get(f["description"]["key"], ""), files=files, seasons=list(pr)))
    print(title, len(parts), list(pr), flush=True)
json.dump(man, open(HERE+"/out/biomes.json", "w"), indent=1, ensure_ascii=False)
