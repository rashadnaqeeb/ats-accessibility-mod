"""Offline access to the Against the Storm asset files: objects, typed models, pointer resolution."""
import os, functools, warnings
import UnityPy
from UnityPy.helpers.TypeTreeGenerator import TypeTreeGenerator

GAME = os.environ.get("ATS_DATA", os.path.expanduser(
    "~/Library/Application Support/Steam/steamapps/common/Against the Storm/Against the Storm_Data"))
UNITY = "2021.3.45f2"


class GameData:
    def __init__(self, levels=True, bundles=False):
        files = ["globalgamemanagers", "globalgamemanagers.assets", "resources.assets"]
        files += [f"sharedassets{i}.assets" for i in range(7)]
        if levels:
            files += [f"level{i}" for i in range(7)]
        paths = [f"{GAME}/{f}" for f in files]
        paths += [f"{GAME}/Resources/unity default resources", f"{GAME}/Resources/unity_builtin_extra"]
        if bundles:
            b = f"{GAME}/StreamingAssets/aa/StandaloneWindows64"
            paths += [f"{b}/{f}" for f in os.listdir(b) if f.endswith(".bundle")]
        self.env = UnityPy.load(*paths)
        self.env.path = GAME  # where UnityPy looks for .resS texture streams
        self.files = {}
        for o in self.env.objects:
            self.files.setdefault(o.assets_file.name.lower(), o.assets_file)
        self.script = {}   # (file, path_id) -> (namespace, class)
        cache = {}
        for o in self.env.objects:
            if o.type.name != "MonoBehaviour":
                continue
            try:
                p = o.read(check_read=False).m_Script
                k = (o.assets_file.name, p.m_FileID, p.m_PathID)
                if k not in cache:
                    s = p.read()
                    cache[k] = (s.m_Namespace, s.m_ClassName)
                self.script[self.key(o)] = cache[k]
            except Exception:
                pass
        g = TypeTreeGenerator(UNITY)
        for f in sorted(os.listdir(GAME + "/Managed")):
            # CgSDK*.dll are native libraries sitting in the managed folder
            if f.endswith(".dll") and not f.startswith("CgSDK"):
                with open(f"{GAME}/Managed/{f}", "rb") as fh:
                    g.load_dll(fh.read())
        self.env.typetree_generator = g
        for f in self.files.values():
            f.environment.typetree_generator = g

    @staticmethod
    def key(o):
        return (o.assets_file.name, o.path_id)

    def deref(self, af, p):
        """Resolve a raw {m_FileID, m_PathID} dict found in an object of file `af`."""
        if not p or not p.get("m_PathID"):
            return None
        f = af
        if p["m_FileID"]:
            name = os.path.basename(af.externals[p["m_FileID"] - 1].path).lower()
            f = self.files.get(name)
            if f is None:
                return None
        return f.objects.get(p["m_PathID"])

    def models(self, cls):
        for o in self.env.objects:
            if o.type.name == "MonoBehaviour" and self.script.get(self.key(o), ("", ""))[1] == cls:
                yield o

    def fields(self, o):
        """Read a MonoBehaviour's serialized fields as a dict.

        The generated type tree is wrong for string arrays (RaceModel, BiomeModel), so this reads
        field by field and stops at the first one that cannot be parsed; everything before it is good.
        """
        from UnityPy.helpers import TypeTreeHelper as H
        node = o.generate_monobehaviour_node()
        r = o.reader
        o.reset()
        cfg = H.TypeTreeConfig(as_dict=True, assetsfile=o.assets_file, has_registry=False)
        out = {}
        for c in node.m_Children:
            if c.m_Name in ("maleNames", "corsairDrizzleProfiles"):
                break
            try:
                out[c.m_Name] = H.read_value(c, r, cfg)
            except Exception:
                break
        return out

    @functools.cached_property
    def texts(self):
        """Localization key -> English text."""
        import json
        for o in self.env.objects:
            if o.type.name == "TextAsset" and o.peek_name() == "en":
                d = o.read()
                return json.loads(d.m_Script)
        return {}
