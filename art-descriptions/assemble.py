"""Build descriptions from their state slots, and check every combination of states.

assemble.py FILE [batch list]            check a file (and that it covers its batch)
assemble.py FILE KEY [state=value ...]   print one paragraph as spoken
"""
import itertools, json, os, re, sys
HERE = os.path.dirname(os.path.abspath(__file__))
SHARED = json.load(open(os.path.join(HERE, "shared.json")))
BANNED = re.compile(r"\b(now|still|already|yet|again|anymore|no longer|used to|ha(s|ve) (been|become|grown|turned)|new|newly|also|instead|upgraded|extra|"
	r"models?|textures?|sprites?|tiles?et|renders?|assets?|seems?|appears?|image|picture shows|we see|relics?|prefabs?)\b|—", re.I)
STYLE = re.compile(r"\b(harp(y|ies)|human|beaver|fox|lizard|frog|bat)(s|s'|'s|es'|es)?'? (style|fashion|architecture|design)|\b(typical|the usual|as usual|like the other|same as the)\b", re.I)

def matches(cond, state):
    return all(state[k] in v.split(",") for k, v in (c.split("=") for c in cond.split("&")))

def build(entry, state):
    out = []
    for slot in entry["text"]:
        for part in (SHARED[slot] if isinstance(slot, str) and slot[0] == "@" else [slot]):
            hits = [part] if isinstance(part, str) else [t for c, t in part.items() if matches(c, state)]
            if len(hits) > 1: raise ValueError(f"two sentences match {state}: {hits}")
            out += hits
    return out

def check(data, batch):
    bad = 0
    def say(*a):
        nonlocal bad; bad += 1; print(*a)
    for name, d in data.items():
        states = d.get("states", {}); seen = {}; words = []
        for combo in itertools.product(*states.values()):
            try: parts = build(d, dict(zip(states, combo)))
            except (ValueError, KeyError) as e: say(name, "-", repr(e)); break
            for p in parts: seen[p] = 1
            words.append(len(" ".join(parts).split()))
        fixed = {t for t in d["text"] if isinstance(t, str)}
        for s in seen:
            if not re.match(r"^[A-Z\"'].*[.!?]$", s): say(name, "- not a sentence:", s)
            for m in BANNED.finditer(s): say(name, "- banned word", repr(m.group()), "in:", s)
            if STYLE.search(s): say(name, "- leans on knowledge of a style:", s)
            if s not in fixed and re.match(r"^(It|They|He|She|This|These|Them|Its|Their)\b", s): say(name, "- slot leans on its neighbour:", s)
        if re.match(r"^(The |An? )?[\w' ]{0,40}\b(is|are) ", str(next(iter(seen), ""))): print("look at the opening of", name, "-", next(iter(seen))[:80])
        if words and max(words) > 260: say(name, "- long:", max(words), "words")
    if batch:
        want = {i["key"] for i in json.load(open(batch))}
        for k in sorted(want - set(data)): say("missing", k)
        for k in sorted(set(data) - want): say("not in the batch", k)
    print(len(data), "descriptions,", bad, "problems")

if __name__ == "__main__":
    data = json.load(open(sys.argv[1])); rest = sys.argv[2:]
    if rest and rest[0] in data:
        st = {k: v[0] for k, v in data[rest[0]].get("states", {}).items()}; st.update(a.split("=") for a in rest[1:])
        print(" ".join(build(data[rest[0]], st)))
    else: check(data, rest[0] if rest else None)
