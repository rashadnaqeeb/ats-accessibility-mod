"""Sheets of the live-effect shots, one per thing: out/sheets/live NAME.png, and lists of them by data file."""
import glob, json, os, sys
sys.argv = ["x"]; from PIL import Image
where = {}
for f in glob.glob("data/*.json"):
    if f.endswith("aliases.json"): continue
    for k in json.load(open(f)): where[k.split("/", 1)[1]] = (os.path.basename(f), k)
out = {}
for a in sorted(glob.glob("out/game/live * a.png")):
    n = os.path.basename(a)[5:-6]; ims = [Image.open(a[:-5] + s + ".png").resize((800, 600)) for s in "ab"]
    s = Image.new("RGB", (1600, 600)); s.paste(ims[0], (0, 0)); s.paste(ims[1], (800, 0)); f = os.path.abspath(f"out/sheets/live {n}.png"); s.save(f)
    if n in where: out.setdefault(where[n][0], {})[where[n][1]] = f
    else: print("no text for", n)
json.dump(out, open("out/batches_live.json", "w"), indent=1); print({k: len(v) for k, v in out.items()})
