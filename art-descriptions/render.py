"""Flatten a Unity prefab into drawable meshes and render it headlessly with OpenGL."""
import re
import numpy as np
import moderngl
from PIL import Image
from UnityPy.helpers.MeshHelper import MeshHandler

# Effect-only shaders: they need runtime animation and draw as opaque junk when treated as a surface.
# Their presence is recorded in Scene.effects instead.
FX = re.compile(r"hidden/vfx|particles/|/fx_|/fx |smoke|fog|mist|/clouds|explosion|textmeshpro|^ui/|sprites/|"
                r"glow|beam|aura|/light$|/line$|button|highlight|gui/|trail|shockwave|distortion", re.I)
SKIP_NAME = re.compile(r"footprint|collider|highlight|indicator|selection|shadow ?plane|range ?marker|debug", re.I)


def trs(t):
    p, q, s = t.m_LocalPosition, t.m_LocalRotation, t.m_LocalScale
    x, y, z, w = q.x, q.y, q.z, q.w
    m = np.eye(4)
    m[:3, :3] = np.array([
        [1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w)],
        [2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w)],
        [2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)]]) * [s.x, s.y, s.z]
    m[:3, 3] = [p.x, p.y, p.z]
    return m


class Assets:
    """Mesh / material / texture caches shared between renders."""

    def __init__(self, gd):
        self.gd, self.mesh_c, self.mat_c, self.tex_c = gd, {}, {}, {}

    @staticmethod
    def _k(r):
        return (r.assets_file.name, r.path_id)

    def mesh(self, ptr):
        r = ptr.deref()
        k = self._k(r)
        if k not in self.mesh_c:
            m = r.read()
            h = MeshHandler(m)
            h.process()
            n = len(h.m_Vertices or ())
            if not n:
                self.mesh_c[k] = None
                return None
            V = np.array(h.m_Vertices, "f8").reshape(n, -1)[:, :3]
            N = np.array(h.m_Normals, "f8").reshape(n, -1)[:, :3] if h.m_Normals else None
            UV = np.array(h.m_UV0, "f8").reshape(n, -1)[:, :2] if h.m_UV0 else np.zeros((n, 2))
            C = np.array(h.m_Colors, "f8").reshape(n, -1) if h.m_Colors else None
            T = [np.array(t, "i4").reshape(-1, 3) for t in h.get_triangles()]
            BI = np.array(h.m_BoneIndices, "i4").reshape(n, -1) if h.m_BoneIndices else None
            BW = np.array(h.m_BoneWeights, "f8").reshape(n, -1) if h.m_BoneWeights else None
            BP = [np.array([[getattr(b, f"e{i}{j}") for j in range(4)] for i in range(4)]) for b in (m.m_BindPose or [])]
            if N is None:
                N = np.zeros_like(V)
                for t in T:
                    f = np.cross(V[t[:, 1]]-V[t[:, 0]], V[t[:, 2]]-V[t[:, 0]])
                    for i in range(3):
                        np.add.at(N, t[:, i], f)
            self.mesh_c[k] = dict(name=m.m_Name, V=V, N=N, UV=UV, C=C, T=T, BI=BI, BW=BW, BP=BP)
        return self.mesh_c[k]

    def texture(self, ptr):
        r = ptr.deref()
        k = self._k(r)
        if k not in self.tex_c:
            im = r.read().image.convert("RGBA")
            if max(im.size) > 2048:
                im.thumbnail((2048, 2048))
            self.tex_c[k] = im
        return k

    def material(self, ptr):
        r = ptr.deref()
        k = self._k(r)
        if k not in self.mat_c:
            m = r.read()
            try:
                sh = m.m_Shader.read().m_ParsedForm.m_Name
            except Exception:
                sh = "?"
            sp = m.m_SavedProperties
            tex = {n: t for n, t in sp.m_TexEnvs if t.m_Texture and t.m_Texture.m_PathID}
            col = {n: (c.r, c.g, c.b, c.a) for n, c in sp.m_Colors}
            fl = dict(sp.m_Floats)
            tn = next((n for n in ("_BaseMap", "_MainTex", "_Texture") if n in tex), None)
            if tn is None and tex:
                tn = next((n for n in tex if not re.search(r"normal|bump|noise|mask|emis", n, re.I)), next(iter(tex)))
            d = dict(name=m.m_Name, shader=sh, tex=None, st=(1, 1, 0, 0), color=(1, 1, 1, 1), cutoff=0.0,
                     transparent=False, emis=None, emis_col=(0, 0, 0), fx=bool(FX.search(sh)), textures=list(tex))
            if tn:
                try:
                    d["tex"] = self.texture(tex[tn].m_Texture)
                    s, o = tex[tn].m_Scale, tex[tn].m_Offset
                    d["st"] = (s.x, s.y, o.x, o.y)
                except Exception as e:
                    d["tex_error"] = repr(e)[:100]
            urp = sh.startswith("Universal Render Pipeline")
            try:
                label = {p.m_Name: p.m_Description for p in m.m_Shader.read().m_ParsedForm.m_PropInfo.m_Props}
            except Exception:
                label = {}
            named = {label.get(n, n): c for n, c in col.items()}
            if urp or not tn:
                c = col.get("_BaseColor") or col.get("_Color") or (next(iter(col.values())) if col and not urp else None)
                if c:
                    d["color"] = tuple(min(1.0, x) for x in c)
            if not urp or fl.get("_AlphaClip"):
                d["cutoff"] = fl.get("_Cutoff", 0.5) if urp else 0.5
            if "Darker Color" in named:  # scrolling noise water: noise picks between two colours
                d["duo"] = (named["Darker Color"][:3], named["Lighter Color"][:3])
                d["cutoff"] = 0.
            if "Ghost Color" in named:
                d["rim"], d["cutoff"] = named["Ghost Color"][:3], 0.
            if "Biome_Hex" in sh:
                d["cutoff"] = 0.
            d["transparent"] = urp and fl.get("_Surface", 0) == 1
            kw = " ".join((m.m_ValidKeywords or []) if hasattr(m, "m_ValidKeywords") else []) + (getattr(m, "m_ShaderKeywords", "") or "")
            if "_EMISSION" in kw and max(col.get("_EmissionColor", (0, 0, 0))[:3]) > 0:
                d["emis_col"] = tuple(min(x, 1.6) for x in col["_EmissionColor"][:3])
                if "_EmissionMap" in tex:
                    try:
                        d["emis"] = self.texture(tex["_EmissionMap"].m_Texture)
                    except Exception:
                        pass
            self.mat_c[k] = d
        return self.mat_c[k]


class Scene:
    """Everything visible under one GameObject, in that object's root space."""

    def __init__(self, assets, go, skip=None, include_inactive=False, root_matrix=None, keep_fx=False, tier=None, branch=0,
                 quads=False, in_place=False, show=(), hide=(), material=None):
        """tier: upgrade level to show (None leaves the prefab's own state); branch: which tier-2 variant.
        quads: also draw SpriteRenderers and UI Images; in_place: keep scene coordinates instead of centring on
        the root; show/hide: object names to force on or off; material: pointer replacing every mesh material."""
        self.a, self.draws, self.effects, self.sprites, self.errors = assets, [], [], [], []
        self.skip, self.inactive, self.keep_fx = skip, include_inactive, keep_fx
        self.world, self.skinned = {}, []
        self.tier, self.branch, self.tiers, self.branches = tier, branch, set(), set()
        self.gd = assets.gd
        self.quads, self.want_quads, self.show, self.hide, self.material = [], quads, set(show), set(hide), material
        root = go.read()
        tr = self.comps(root).get("Transform") or self.comps(root).get("RectTransform")
        m = np.eye(4) if root_matrix is None else root_matrix
        # Keep the root's own rotation and scale, drop its position
        rm = trs(tr[0].read())
        if in_place:
            m, q = np.eye(4), tr[0].read()
            while q.m_Father.m_PathID:
                q = q.m_Father.read()
                m = trs(q) @ m
        else:
            rm[:3, 3] = 0
        self.walk(root, tr[0], m @ rm, True, set(), np.array([1920., 1080.]))
        for smr, act, name in self.skinned:
            if act:
                self.add_skinned(smr, name)

    def comps(self, g):
        out = {}
        for c in g.m_Component:
            p = getattr(c, "component", c)
            try:
                r = p.deref()
            except Exception:
                continue
            out.setdefault(r.type.name, []).append(r)
        return out

    def walk(self, g, tr, world, active, lod_hidden, rect=None):
        self.world[(tr.assets_file.name, tr.path_id)] = world
        cs = self.comps(g)
        scripts = {self.gd.script.get(self.gd.key(r), ("", ""))[1] for r in cs.get("MonoBehaviour", [])}
        name = g.m_Name
        if "HideIconGenerationElement" in scripts or SKIP_NAME.search(name) or ("Canvas" in cs and not self.want_quads) or (self.skip and self.skip(name, scripts)):
            active = False
        for lg in cs.get("LODGroup", []):
            for i, lod in enumerate(lg.read().m_LODs):
                for rr in lod.renderers if i else []:
                    try:
                        lod_hidden.add(rr.renderer.m_PathID)
                    except Exception:
                        pass
        if active:
            mr = [r for r in cs.get("MeshRenderer", []) if r.path_id not in lod_hidden]
            mf = cs.get("MeshFilter", [])
            if mr and mf:
                R, F = mr[0].read(), mf[0].read()
                if R.m_Enabled and F.m_Mesh.m_PathID and R.m_CastShadows != 3:
                    try:
                        me = self.a.mesh(F.m_Mesh)
                        if me is None:  # combined mesh baked empty by the developers
                            raise LookupError("empty mesh")
                        n3 = np.linalg.pinv(world[:3, :3]).T
                        self.add(me, me["V"] @ world[:3, :3].T + world[:3, 3], me["N"] @ n3.T, R, name)
                    except Exception as e:
                        self.errors.append(f"{name}: {e!r}"[:160])
            for r in cs.get("ParticleSystem", []) + cs.get("VisualEffect", []):
                self.effects.append(name)
            for r in cs.get("SpriteRenderer", []):
                self.sprites.append(name)
                if self.want_quads:
                    self.add_sprite(r, world)
            if self.want_quads and "Image" in scripts:
                for r in cs["MonoBehaviour"]:
                    if self.gd.script.get(self.gd.key(r), ("", ""))[1] == "Image":
                        self.add_image(r, tr, world, rect)
        for r in cs.get("SkinnedMeshRenderer", []):
            if r.path_id not in lod_hidden:
                self.skinned.append((r, active, name))
        for c in tr.read().m_Children:
            try:
                ct = c.deref()
                t = ct.read()
                cg = t.m_GameObject.read()
            except Exception:
                continue
            on = self.upgrade_state(cg)
            if on is None:
                on = bool(cg.m_IsActive) or self.inactive
            if cg.m_Name in self.show:
                on = True
            if cg.m_Name in self.hide:
                on = False
            lm, size = trs(t), rect
            if ct.type.name == "RectTransform" and rect is not None:
                lo, hi = np.array([t.m_AnchorMin.x, t.m_AnchorMin.y]), np.array([t.m_AnchorMax.x, t.m_AnchorMax.y])
                pv, ap = np.array([t.m_Pivot.x, t.m_Pivot.y]), np.array([t.m_AnchoredPosition.x, t.m_AnchoredPosition.y])
                size = rect*(hi-lo) + np.array([t.m_SizeDelta.x, t.m_SizeDelta.y])
                if tr.type.name == "RectTransform":
                    ppv = tr.read().m_Pivot
                    lm[:2, 3] = rect*(lo+(hi-lo)*pv - np.array([ppv.x, ppv.y])) + ap
            self.walk(cg, ct, world @ lm, active and on, lod_hidden, size)

    def quad(self, sprite, world, x0, y0, x1, y1, color, order, flip=(False, False)):
        k = self.a._k(sprite)
        if k not in self.a.tex_c:
            im = sprite.read().image.convert("RGBA")
            if max(im.size) > 4096:
                im.thumbnail((4096, 4096))
            self.a.tex_c[k] = im
        P = np.array([[x0, y0, 0, 1], [x1, y0, 0, 1], [x1, y1, 0, 1], [x0, y1, 0, 1.]]) @ world.T
        u = [1, 0] if flip[0] else [0, 1]
        v = [1, 0] if flip[1] else [0, 1]
        mat = dict(name=sprite.peek_name(), shader="/Unlit", tex=k, st=(1, 1, 0, 0), color=color, cutoff=0., transparent=True,
                   emis=None, emis_col=(0, 0, 0), fx=False)
        self.quads.append(dict(V=P[:, :3], N=np.tile([0, 0, -1.], (4, 1)), C=None, mat=mat, name=mat["name"], order=order,
                               UV=np.array([[u[0], v[0]], [u[1], v[0]], [u[1], v[1]], [u[0], v[1]]], "f8"),
                               T=np.array([[0, 1, 2], [0, 2, 3]], "i4")))

    def add_sprite(self, r, world):
        R = r.read()
        if not R.m_Enabled or not R.m_Sprite.m_PathID:
            return
        sp = R.m_Sprite.deref()
        s = sp.read()
        w, h = s.m_Rect.width/s.m_PixelsToUnits, s.m_Rect.height/s.m_PixelsToUnits
        if R.m_DrawMode:
            w, h = R.m_Size.x, R.m_Size.y
        c, px, py = R.m_Color, s.m_Pivot.x, s.m_Pivot.y
        self.quad(sp, world, -px*w, -py*h, (1-px)*w, (1-py)*h, (c.r, c.g, c.b, c.a),
                  (R.m_SortingLayer, R.m_SortingOrder, -world[2, 3], len(self.quads)), (R.m_FlipX, R.m_FlipY))

    def add_image(self, r, tr, world, size):
        f = self.gd.fields(r)
        sp = self.gd.deref(r.assets_file, f.get("m_Sprite"))
        if not f.get("m_Enabled") or sp is None:
            return
        c, pv = f["m_Color"], tr.read().m_Pivot
        self.quad(sp, world, -pv.x*size[0], -pv.y*size[1], (1-pv.x)*size[0], (1-pv.y)*size[1],
                  (c["r"], c["g"], c["b"], c["a"]), (99, 0, 0, len(self.quads)))

    def upgrade_state(self, g):
        """Same rule as the game's BuildingUpgradePart.Adjust; hearth HubView parts go by their 'Tier N' name."""
        for r in self.comps(g).get("MonoBehaviour", []):
            c = self.gd.script.get(self.gd.key(r), ("", ""))[1]
            if c == "BuildingUpgradePart":
                f = self.gd.fields(r)
                self.tiers.add(f["level"])
                if f["specificUpgrade"]:
                    self.branches.add(f["upgradeIndex"])
                if self.tier is None:
                    return None
                on = self.tier >= f["level"] and (not f["specificUpgrade"] or f["upgradeIndex"] == self.branch)
                return on != bool(f["reverseActivation"])
            if c == "HubView":
                n = int(re.search(r"\d+", g.m_Name).group())
                self.tiers.add(n)
                return None if self.tier is None else self.tier >= n
        return None

    def add_skinned(self, r, name):
        R = r.read()
        if not R.m_Enabled or not R.m_Mesh.m_PathID:
            return
        try:
            me = self.a.mesh(R.m_Mesh)
            V, N = me["V"], me["N"]
            if me["BI"] is not None and me["BP"] and R.m_Bones:
                V4 = np.c_[V, np.ones(len(V))]
                M = np.stack([self.world.get((b.assetsfile.name if not b.m_FileID else "", b.m_PathID), np.eye(4)) @ bp
                              for b, bp in zip(R.m_Bones, me["BP"])])
                BI = np.clip(me["BI"], 0, len(M)-1)
                BW = me["BW"] if me["BW"] is not None else np.ones((len(V), BI.shape[1]))/BI.shape[1]
                BW = BW/np.maximum(BW.sum(1, keepdims=True), 1e-9)
                MM = np.einsum("nk,nkij->nij", BW, M[BI])
                V = np.einsum("nij,nj->ni", MM, V4)[:, :3]
                N = np.einsum("nij,nj->ni", MM[:, :3, :3], N)
            else:
                k = R.m_GameObject.read()
                t = self.comps(k)["Transform"][0]
                w = self.world[(t.assets_file.name, t.path_id)]
                V, N = V @ w[:3, :3].T + w[:3, 3], N @ w[:3, :3].T
            self.add(me, V, N, R, name)
        except Exception as e:
            self.errors.append(f"skinned {name}: {e!r}"[:160])

    def add(self, me, V, N, R, name):
        sb = getattr(R, "m_StaticBatchInfo", None)
        first = sb.firstSubMesh if sb and sb.subMeshCount else 0
        for i, mp in enumerate(R.m_Materials):
            if not mp or not mp.m_PathID:
                continue
            ti = min(first+i, len(me["T"])-1)
            mat = self.a.material(self.material or mp)
            if mat["fx"] and not self.keep_fx:
                self.effects.append(f"{name} ({mat['name']})")
                continue
            self.draws.append(dict(V=V, N=N, UV=me["UV"], C=me["C"], T=me["T"][ti], mat=mat, name=name))


VS = """#version 330
in vec3 p; in vec3 n; in vec2 uv; uniform mat4 vp; uniform vec4 st; out vec3 N; out vec2 U; out vec3 W;
void main(){ gl_Position=vp*vec4(p,1); N=n; W=p; U=uv*st.xy+st.zw; }"""
FS = """#version 330
in vec3 N; in vec2 U; in vec3 W; out vec4 o; uniform sampler2D t; uniform sampler2D e; uniform vec4 col; uniform float cut;
uniform vec3 ec; uniform vec3 key; uniform vec3 eye; uniform float lit; uniform vec3 duoA; uniform vec3 duoB; uniform float duo; uniform vec3 rim; uniform float ground;
void main(){ if(W.y<ground) discard; vec4 c=texture(t,U)*col; if(c.a<cut) discard;
 if(duo>0.) c=vec4(mix(duoA,duoB,c.r),1.);
 vec3 n=normalize(N+vec3(1e-6)); if(dot(n,eye)<0.) n=-n;
 float k=max(dot(n,key),0.); vec3 l=mix(vec3(.50,.53,.60),vec3(.80,.82,.86),n.y*.5+.5)+k*vec3(.62,.58,.50);
 o=vec4(c.rgb*mix(vec3(1.),l,lit)+texture(e,U).rgb*ec+rim*pow(1.-max(dot(n,eye),0.),2.), cut>0.?1.:c.a); }"""


class Renderer:
    def __init__(self, size=800, ss=2):
        self.ctx = moderngl.create_standalone_context(require=330)
        self.n, self.ss = size, ss
        self.prog = self.ctx.program(vertex_shader=VS, fragment_shader=FS)
        self.tex = {}
        self.white = self.ctx.texture((1, 1), 4, b"\xff"*4)
        self._fbo = {}

    def fbo(self, w, h):
        if (w, h) not in self._fbo:
            self._fbo[(w, h)] = self.ctx.framebuffer([self.ctx.texture((w, h), 4)], self.ctx.depth_renderbuffer((w, h)))
        return self._fbo[(w, h)]

    def gltex(self, a, k):
        if k is None:
            return self.white
        if k not in self.tex:
            im = a.tex_c[k].transpose(Image.FLIP_TOP_BOTTOM)
            t = self.ctx.texture(im.size, 4, im.tobytes())
            t.build_mipmaps()
            t.anisotropy = 8
            self.tex[k] = t
        return self.tex[k]

    def view(self, scene, yaw, pitch, size=None, box=None, bg=(.43, .43, .43), persp=None, ground=-1e9):
        """yaw 0 looks along +Z (from the game's default camera side); pitch looks down. Orthographic unless
        `persp` = (eye, vertical fov in degrees) is given. Anything below height `ground` is hidden, as it is in game."""
        w, h = size or (self.n, self.n)
        W, H = w*self.ss, h*self.ss
        y, p = np.radians(yaw), np.radians(pitch)
        f = np.array([np.sin(y)*np.cos(p), -np.sin(p), np.cos(y)*np.cos(p)])
        r = np.array([np.cos(y), 0, -np.sin(y)])
        u = np.cross(f, r)
        R = np.stack([r, u, f])
        if persp:
            eye, fov = persp
            nr, fr, s = .3, 800., 1/np.tan(np.radians(fov)/2)
            P = np.array([[s*h/w, 0, 0, 0], [0, s, 0, 0], [0, 0, (fr+nr)/(fr-nr), -2*fr*nr/(fr-nr)], [0, 0, 1, 0]])
            Vm = np.eye(4)
            Vm[:3, :3] = R
            Vm[:3, 3] = -R @ np.array(eye)
            vp = P @ Vm
        else:
            pts = box if box is not None else np.vstack([d["V"][np.unique(d["T"])] for d in scene.draws + scene.quads])
            if (pts[:, 1] >= ground).any():
                pts = np.maximum(pts, [-1e9, ground, -1e9])
            q = pts @ R.T
            lo, hi = q.min(0), q.max(0)
            c, e = (lo+hi)/2, np.maximum(hi-lo, 1e-4)
            k = 1.88/max(e[0]/(w/h), e[1])
            vp = np.eye(4)
            vp[:3, :3] = R*np.array([[k*h/w], [k], [1.9/e[2]]])
            vp[:3, 3] = -c*np.array([k*h/w, k, 1.9/e[2]])
        fb = self.fbo(W, H)
        fb.use()
        ctx = self.ctx
        ctx.clear(*bg, 1)
        ctx.enable(moderngl.DEPTH_TEST)
        ctx.disable(moderngl.CULL_FACE)
        ctx.enable(moderngl.BLEND)
        ctx.blend_func = moderngl.SRC_ALPHA, moderngl.ONE_MINUS_SRC_ALPHA
        pr = self.prog
        pr["vp"].write(vp.T.astype("f4").tobytes())
        key = -f*.35 + u*.75 - r*.55
        pr["key"].value = tuple(key/np.linalg.norm(key))
        pr["eye"].value = tuple(-f)
        pr["t"].value, pr["e"].value = 0, 1
        pr["ground"].value = ground
        for d in sorted(scene.draws, key=lambda d: d["mat"]["transparent"]) + sorted(scene.quads, key=lambda d: d["order"]):
            m = d["mat"]
            if "order" in d:
                ctx.disable(moderngl.DEPTH_TEST)
            pr["duo"].value = 1. if "duo" in m else 0.
            pr["duoA"].value, pr["duoB"].value = m.get("duo", ((0, 0, 0), (0, 0, 0)))
            pr["rim"].value = m.get("rim", (0, 0, 0))
            if "vao" not in d:
                data = np.c_[d["V"], d["N"], d["UV"]].astype("f4")
                d["vao"] = ctx.vertex_array(pr, [(ctx.buffer(data.tobytes()), "3f 3f 2f", "p", "n", "uv")],
                                            ctx.buffer(d["T"].astype("i4").tobytes()))
            self.gltex(scene.a, m["tex"]).use(0)
            self.gltex(scene.a, m["emis"]).use(1)
            pr["st"].value, pr["cut"].value, pr["ec"].value = m["st"], m["cutoff"], m["emis_col"]
            pr["col"].value = tuple(m["color"][:3]) + ((m["color"][3],) if m["transparent"] else (1.0,))
            if not m["transparent"] and m["cutoff"] == 0:
                ctx.disable(moderngl.BLEND)
            else:
                ctx.enable(moderngl.BLEND)
            pr["lit"].value = 0. if m["shader"].endswith("/Unlit") else 1.
            fb.depth_mask = not m["transparent"]
            d["vao"].render()
        fb.depth_mask = True
        im = Image.frombytes("RGBA", (W, H), fb.read(components=4)).transpose(Image.FLIP_TOP_BOTTOM).convert("RGB")
        return im.resize((w, h), Image.LANCZOS)

    def sheet(self, scene, views=((35, 30), (-35, 30), (0, 12), (180, 25)), ground=-1e9):
        ims = [self.view(scene, y, p, ground=ground) for y, p in views]
        n, c = self.n, 2
        out = Image.new("RGB", (n*c, n*((len(ims)+1)//c)))
        for i, im in enumerate(ims):
            out.paste(im, (i % c*n, i//c*n))
        return out

    def free(self, scene):
        for d in scene.draws + scene.quads:
            if "vao" in d:
                d.pop("vao").release()
