"""Large Firebox (3x3x3 multiblock): part shapes, part textures, and a merged preview shape.
Usage: python3 gen_large.py <modid> <assets/<modid> dir> <preview_shape_out.json>
Parts (front = north, -Z):
  casing      x24  brick wall block with riveted steel bands (forms horizontal bands when stacked)
  mouth       x1   controller; front-centre of the middle layer; arched opening straight through the block
  grate       x1   centre of the structure; iron grate on legs with a coal bed; cross flame planes when lit
  outlet      x1   top-centre; casing sides, big heat grate on top (consumers sit on it)
"""
import json, sys, os, random, copy
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from palette import *

MODID, AD, PREVIEW = sys.argv[1], sys.argv[2], sys.argv[3]
SHP = os.path.join(AD, "shapes/block/machine/largefirebox")
TEX = os.path.join(AD, "textures/block/machine/largefirebox")
MAT = os.path.join(AD, "textures/block/material")
os.makedirs(SHP, exist_ok=True); os.makedirs(TEX, exist_ok=True)
ALLF = ["north", "east", "south", "west", "up", "down"]

def uv(face, f, t):
    x1, y1, z1 = f; x2, y2, z2 = t
    return {"north": [16 - x2, 16 - y2, 16 - x1, 16 - y1], "south": [x1, 16 - y2, x2, 16 - y1],
            "east": [16 - z2, 16 - y2, 16 - z1, 16 - y1], "west": [z1, 16 - y2, z2, 16 - y1],
            "up": [x1, z1, x2, z2], "down": [x1, 16 - z2, x2, 16 - z1]}[face]

def el(name, f, t, tex, hidden=(), glow=None, uvo=None, only=None):
    faces = {}
    for fc in ALLF:
        if only and fc not in only: continue
        code = tex if isinstance(tex, str) else tex.get(fc, tex.get("*"))
        face = {"texture": "#" + code, "uv": (uvo or {}).get(fc, uv(fc, f, t))}
        if fc in hidden: face["enabled"] = False
        if glow and glow.get(fc): face["glow"] = glow[fc]
        faces[fc] = face
    return {"name": name, "from": list(f), "to": list(t), "faces": faces}

def shape(elements, tex):
    return {"editor": {"allAngles": False, "entityTextureMode": False}, "textureWidth": 16, "textureHeight": 16,
            "textures": tex, "elements": elements}

M = f"{MODID}:block/material/"
L = f"{MODID}:block/machine/largefirebox/"

# ---------------- textures ----------------
def clamp(c): return tuple(max(0, min(255, int(round(v)))) for v in c)
def jit(c, a, r): return clamp([v + r.randint(-a, a) for v in c])
def mix(a, b, t): return clamp([a[i] * (1 - t) + b[i] * t for i in range(3)])
def rivet(px, x, y):
    px[x, y] = RIVET_HI; px[x + 1, y] = mix(RIVET_HI, STEEL, 0.5)
    px[x, y + 1] = mix(RIVET_HI, STEEL, 0.5); px[x + 1, y + 1] = RIVET_SHADE

def steel_band(px, y0, r):
    """4px riveted steel band: Hi top line, body, Deep bottom line, rivets every 6px."""
    for y in range(y0, y0 + 4):
        for x in range(32):
            c = jit(STEEL, 3, r)
            if y == y0: c = jit(STEEL_HI, 2, r)
            if y == y0 + 3: c = jit(STEEL_DEEP, 2, r)
            px[x, y] = c
    for x in range(2, 32, 6): rivet(px, x, y0 + 1)

r = random.Random(40)
brick = Image.open(os.path.join(MAT, "brick.png")).convert("RGB")
casing = Image.new("RGB", (32, 32)); casing.paste(brick.crop((0, 0, 32, 24)), (0, 4))
px = casing.load(); steel_band(px, 0, r); steel_band(px, 28, r)
casing.save(os.path.join(TEX, "casing.png"))

top = Image.new("RGB", (32, 32)); px = top.load()
for y in range(32):
    for x in range(32):
        c = jit(STEEL, 3, r)
        if r.random() < 0.05: c = jit(STEEL_SHADE, 2, r)
        if x == 0 or y == 0: c = jit(STEEL_HI, 2, r)
        if x == 31 or y == 31: c = jit(STEEL_DEEP, 2, r)
        if x in (15, 16): c = jit(STEEL_DEEP if x == 15 else STEEL_HI, 2, r)   # plate seam
        px[x, y] = c
for i in range(2, 30, 6):
    rivet(px, i, 2); rivet(px, i, 28); rivet(px, 2, i); rivet(px, 28, i)
top.save(os.path.join(TEX, "casing-top.png"))
print("wrote casing textures")

# ---------------- shapes ----------------
# Casing: plain cube
CAS = {"casing": L + "casing", "casingtop": L + "casing-top"}
casing_shape = shape([el("Casing", (0, 0, 0), (16, 16, 16), {"*": "casing", "up": "casingtop", "down": "casingtop"})], CAS)

# Outlet: casing sides, heat grate top, sooty/glowing grate underneath
def outlet(lit):
    st = "lit" if lit else "unlit"
    g = {"up": 60, "down": 140} if lit else None
    return shape([el("Outlet", (0, 0, 0), (16, 16, 16), {"*": "casing", "up": "grate", "down": "grateunder"}, glow=g)],
                 {**CAS, "grate": M + f"grate-{st}", "grateunder": M + f"chamber-{st}"})

# Mouth: thick wall with a tall round arch straight through; arch ring, steel sill and keystone
WALL = [(0, 2, 0), (2, 10, 6), (10, 11, 5.5), (11, 12, 5), (12, 13, 4.5), (13, 14, 3.5), (14, 15, 2), (15, 16, 0)]
DEPTH = 4  # front wall thickness; behind it the block is open chamber (floor + ceiling slabs only)
RING = [(1, 2, 7.5, 0), (2, 10, 7.5, 6), (10, 11, 7.5, 5.5), (11, 12, 7, 5), (12, 13, 6.5, 4.5), (13, 14, 5.5, 3.5), (14, 15, 4.5, 2), (15, 16, 3, 0)]
def mouth(lit):
    st = "lit" if lit else "unlit"
    G = (lambda d: d) if lit else (lambda d: None)
    E = []
    for i, (y0, y1, hw) in enumerate(WALL):
        ud = {"up": "chamber", "down": "chamber"}
        if y0 == 0: ud["down"] = "casingtop"
        if y1 == 16: ud["up"] = "casingtop"
        gl = G({"up": 90, "down": 90, "east": 90, "west": 90})
        if hw == 0:
            E.append(el(f"Wall{i}", (0, y0, 0), (16, y1, DEPTH), {"*": "casing", "south": "chamber", **ud},
                        glow=G({k: 90 for k in ud if ud[k] == "chamber"})))
        else:
            E.append(el(f"Wall{i}L", (0, y0, 0), (8 - hw, y1, DEPTH), {"*": "casing", "east": "chamber", "south": "chamber", **ud}, glow=gl))
            E.append(el(f"Wall{i}R", (8 + hw, y0, 0), (16, y1, DEPTH), {"*": "casing", "west": "chamber", "south": "chamber", **ud}, glow=gl))
    for i, (y0, y1, o, hw) in enumerate(RING):
        if hw == 0:
            E.append(el(f"Arch{i}", (8 - o, y0, -1), (8 + o, y1, 0), "archbrick", hidden=("south",)))
        else:
            E.append(el(f"Arch{i}L", (8 - o, y0, -1), (8 - hw, y1, 0), "archbrick", hidden=("south",)))
            E.append(el(f"Arch{i}R", (8 + hw, y0, -1), (8 + o, y1, 0), "archbrick", hidden=("south",)))
    E.append(el("Floor", (0, 0, DEPTH), (16, 2, 16), {"*": "chamber", "down": "casingtop"}, hidden=("north",),
                glow=G({"up": 90})))
    E.append(el("Ceiling", (0, 14, DEPTH), (16, 16, 16), {"*": "chamber", "up": "casingtop"}, hidden=("north",),
                glow=G({"down": 90})))
    E.append(el("Keystone", (7, 14.5, -1.5), (9, 16, -1), "steel", hidden=("south",),
                uvo={f: [0, 8, 4, 13] for f in ALLF}))
    E.append(el("Sill", (0.5, 0.5, -1.5), (15.5, 1.5, 0), "steel", hidden=("south",),
                uvo={"north": [0, 4, 16, 6], "up": [0, 4, 16, 6]}))
    # Front of the fire bed lives in the mouth block so the fire is visible from any normal viewing angle
    cg = {f: 255 for f in ALLF} if lit else None
    E.append(el("Bed", (1, 2, DEPTH + 0.5), (15, 3.5, 16), "coals", hidden=("down",), glow=cg))
    E.append(el("Bed2", (2.5, 3.5, DEPTH + 3), (13.5, 4.5, 16), "coals", hidden=("down",), glow=cg))
    rr = random.Random(5)
    for i in range(5):
        x, z = rr.uniform(2, 12.5), rr.uniform(DEPTH + 1, 13)
        E.append(el(f"Lump{i}", (x, 3.5, z), (x + 1.5, 4.5, z + 1.5), "coals", hidden=("down",), glow=cg))
    tex = {**CAS, "chamber": M + f"chamber-{st}", "archbrick": M + "archbrick", "steel": M + "steel", "coals": M + f"coals-{st}"}
    if lit:
        E.append(el("FlamesBack", (1, 3.5, 12), (15, 14, 12), "flames", glow={"north": 255},
                    uvo={"north": [0, 0, 16, 16]}, only=("north",)))
        E.append(el("FlamesFront", (1, 3.5, DEPTH + 2), (15, 9.5, DEPTH + 2), "flamesfront", glow={"north": 255},
                    uvo={"north": [0, 7, 16, 16]}, only=("north",)))
        tex.update({"flames": M + "flames-back", "flamesfront": M + "flames-front"})
    return shape(E, tex)

# Grate: legs, grate plate, stepped coal mound, cross flame planes when lit
def grate(lit):
    st = "lit" if lit else "unlit"
    cg = {f: 255 for f in ALLF} if lit else None
    E = []
    for i, (x, z) in enumerate([(1, 1), (13, 1), (1, 13), (13, 13)]):
        E.append(el(f"Leg{i}", (x, 0, z), (x + 2, 3, z + 2), "steel", hidden=("up",)))
    E.append(el("Plate", (0.5, 3, 0.5), (15.5, 4, 15.5), {"*": "steel", "up": "grate", "down": "grate"},
                uvo={"north": [0, 4, 15, 5], "south": [0, 4, 15, 5], "east": [0, 4, 15, 5], "west": [0, 4, 15, 5]}))
    E.append(el("Coal1", (1.5, 4, 1.5), (14.5, 6, 14.5), "coals", hidden=("down",), glow=cg))
    E.append(el("Coal2", (3, 6, 3), (13, 7.5, 13), "coals", hidden=("down",), glow=cg))
    E.append(el("Coal3", (5, 7.5, 5), (11, 8.5, 11), "coals", hidden=("down",), glow=cg))
    rr = random.Random(9)
    for i in range(6):
        x, z = rr.uniform(2, 12.5), rr.uniform(2, 12.5)
        E.append(el(f"Lump{i}", (x, 6, z), (x + 1.5, 7, z + 1.5), "coals", hidden=("down",), glow=cg))
    if lit:
        E.append(el("FlameNS", (1, 6, 8), (15, 16, 8), "flames", glow={"north": 255, "south": 255},
                    uvo={"north": [0, 0, 16, 16], "south": [0, 0, 16, 16]}, only=("north", "south")))
        E.append(el("FlameEW", (8, 6, 1), (8, 16, 15), "flames", glow={"east": 255, "west": 255},
                    uvo={"east": [0, 0, 16, 16], "west": [0, 0, 16, 16]}, only=("east", "west")))
        E.append(el("FlameFront", (2, 5, 3.5), (14, 11, 3.5), "flamesfront", glow={"north": 255},
                    uvo={"north": [0, 4, 16, 16]}, only=("north",)))
    tex = {"steel": M + "steel", "grate": M + f"grate-{st}", "coals": M + f"coals-{st}"}
    if lit: tex.update({"flames": M + "flames-back", "flamesfront": M + "flames-front"})
    return shape(E, tex)

out = {"casing": casing_shape}
for lit in (False, True):
    st = "lit" if lit else "unlit"
    out[f"mouth-{st}"] = mouth(lit); out[f"grate-{st}"] = grate(lit); out[f"outlet-{st}"] = outlet(lit)
for k, v in out.items():
    with open(os.path.join(SHP, k + ".json"), "w") as fh: json.dump(v, fh, indent="\t")
    print("wrote", k, len(v["elements"]), "elements")

# ---------------- merged preview (lit) ----------------
def place(shp, ox, oy, oz, prefix):
    s = copy.deepcopy(shp); tex = {}
    for e in s["elements"]:
        e["from"] = [e["from"][0] + ox, e["from"][1] + oy, e["from"][2] + oz]
        e["to"] = [e["to"][0] + ox, e["to"][1] + oy, e["to"][2] + oz]
        for f in e["faces"].values(): f["texture"] = "#" + prefix + f["texture"][1:]
    return s["elements"], {prefix + k: v for k, v in s["textures"].items()}

def preview(st):
    E, T = [], {}
    for y in range(3):
        for z in range(3):
            for x in range(3):
                if (x, y, z) == (1, 1, 1): part = out[f"grate-{st}"]
                elif (x, y, z) == (1, 1, 0): part = out[f"mouth-{st}"]
                elif (x, y, z) == (1, 2, 1): part = out[f"outlet-{st}"]
                else: part = casing_shape
                # skip interior casing faces we can't see: keep it simple, renderer handles depth
                e, t = place(part, x * 16, y * 16, z * 16, f"p{x}{y}{z}_")
                E += e; T.update(t)
    return shape(E, T)
for st in ("unlit", "lit"):
    p = PREVIEW.replace(".json", f"-{st}.json")
    json.dump(preview(st), open(p, "w"))
    print("wrote", p)
