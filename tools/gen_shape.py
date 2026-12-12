"""Generate Vintage Story shape JSON for the Firebox (unlit + lit), following TEXTURE-STANDARD.md.
Usage: python3 gen_shape.py <modid> <outdir>
Front faces NORTH (-Z), the vanilla convention for horizontally oriented blocks.
Geometry: dark brick body, 3-voxel-deep front wall with a stepped round-arch fire mouth,
a 1-voxel-proud brick arch ring, coal bed, and (lit only) two alpha-cutout flame planes.
"""
import json, sys, os

MODID, OUT = sys.argv[1], sys.argv[2]
ALL = ["north", "east", "south", "west", "up", "down"]

def uv(face, f, t):
    x1, y1, z1 = f; x2, y2, z2 = t
    return {
        "north": [16 - x2, 16 - y2, 16 - x1, 16 - y1],
        "south": [x1, 16 - y2, x2, 16 - y1],
        "east":  [16 - z2, 16 - y2, 16 - z1, 16 - y1],
        "west":  [z1, 16 - y2, z2, 16 - y1],
        "up":    [x1, z1, x2, z2],
        "down":  [x1, 16 - z2, x2, 16 - z1],
    }[face]

def el(name, f, t, tex, hidden=(), glow=None, uvo=None, only=None):
    faces = {}
    for fc in ALL:
        if only and fc not in only:
            continue
        code = tex if isinstance(tex, str) else tex.get(fc, tex.get("*"))
        face = {"texture": "#" + code, "uv": (uvo or {}).get(fc, uv(fc, f, t))}
        if fc in hidden: face["enabled"] = False
        if glow and glow.get(fc): face["glow"] = glow[fc]
        faces[fc] = face
    return {"name": name, "from": list(f), "to": list(t), "faces": faces}

# Opening half-widths (centred on x=8) for the front wall, by row band (y0, y1, half_width)
WALL = [(0, 2, 0), (2, 8, 4), (8, 9, 3.5), (9, 10, 3), (10, 11, 2), (11, 14, 0)]
# Arch ring bands (y0, y1, outer_half, inner_half): a 1-voxel brick frame around the mouth, incl. a sill
RING = [(0.5, 2, 5.5, 0), (2, 8, 5.5, 4), (8, 9, 5.5, 3.5), (9, 10, 5, 3), (10, 11, 4.5, 2), (11, 12, 3, 0), (12, 13, 2, 0)]
WALL_DEPTH = 3

def build(lit):
    G = (lambda d: d) if lit else (lambda d: None)
    E = []
    # Body behind the front wall; its north face is the chamber back wall.
    E.append(el("Body", (0, 0, WALL_DEPTH), (16, 14, 16), {"*": "brick", "north": "back"},
                hidden=("up",), glow=G({"north": 200})))
    # Front wall, one element (or a left/right pair) per row band
    for i, (y0, y1, hw) in enumerate(WALL):
        top, bottom = y1 == 14, y0 == 0
        ud = {"up": "chamber", "down": "chamber"}
        if bottom: ud["down"] = "brick"
        hidden = ["south"] + (["up"] if top else [])
        gl = G({"up": 80, "down": 80, "east": 80, "west": 80})
        if hw == 0:
            E.append(el(f"Wall{i}", (0, y0, 0), (16, y1, WALL_DEPTH),
                        {"*": "brick", **ud}, hidden=hidden, glow=G({k: 80 for k in ud if ud[k] == "chamber"})))
        else:
            E.append(el(f"Wall{i}L", (0, y0, 0), (8 - hw, y1, WALL_DEPTH),
                        {"*": "brick", "east": "chamber", **ud}, hidden=hidden, glow=gl))
            E.append(el(f"Wall{i}R", (8 + hw, y0, 0), (16, y1, WALL_DEPTH),
                        {"*": "brick", "west": "chamber", **ud}, hidden=hidden, glow=gl))
    # Arch ring, proud of the wall by 1 voxel
    for i, (y0, y1, o, hw) in enumerate(RING):
        if hw == 0:
            E.append(el(f"Arch{i}", (8 - o, y0, -1), (8 + o, y1, 0), "archbrick", hidden=("south",)))
        else:
            E.append(el(f"Arch{i}L", (8 - o, y0, -1), (8 - hw, y1, 0), "archbrick", hidden=("south",)))
            E.append(el(f"Arch{i}R", (8 + hw, y0, -1), (8 + o, y1, 0), "archbrick", hidden=("south",)))
    # Steel cap band with the heat grate on top. Side UVs pick the rivet row of steel.png.
    band = {fc: None for fc in ("north", "south", "east", "west")}
    E.append(el("TopPlate", (0, 14, 0), (16, 16, 16), {"*": "steel", "up": "grate"},
                glow=G({"up": 60}),
                uvo={"north": [0, 4, 16, 6], "south": [0, 4, 16, 6], "east": [0, 4, 16, 6], "west": [0, 4, 16, 6]}))
    # Coal bed on the hearth, plus lumps
    cg = G({f: 255 for f in ALL})
    E.append(el("CoalBed", (4, 2, 0.25), (12, 3, WALL_DEPTH), "coals", hidden=("down", "south"), glow=cg))
    for i, (x, z, h) in enumerate([(4.5, 0.75, 1.0), (6.5, 1.5, 1.5), (9, 0.5, 1.0), (10.5, 1.75, 0.75)]):
        E.append(el(f"Lump{i+1}", (x, 3, z), (x + 1.5, 3 + h, z + 1.25), "coals", hidden=("down",), glow=cg))
    # Flames: zero-thickness planes, front face only, alpha cutout (lit shape only)
    if lit:
        E.append(el("FlamesBack", (4, 3, 2.6), (12, 10.5, 2.6), "flamesback",
                    glow={"north": 255}, uvo={"north": [0, 1, 16, 16]}, only=("north",)))
        E.append(el("FlamesFront", (4, 3, 1.2), (12, 7.5, 1.2), "flamesfront",
                    glow={"north": 255}, uvo={"north": [0, 7, 16, 16]}, only=("north",)))

    p = f"{MODID}:block/material/"
    st = "lit" if lit else "unlit"
    tex = {
        "brick": p + "brick",
        "archbrick": p + "archbrick",
        "chamber": p + f"chamber-{st}",
        "back": p + ("fireback-lit" if lit else "chamber-unlit"),
        "coals": p + f"coals-{st}",
        "steel": p + "steel",
        "grate": p + f"grate-{st}",
    }
    if lit:
        tex["flamesback"] = p + "flames-back"
        tex["flamesfront"] = p + "flames-front"
    return {"editor": {"allAngles": False, "entityTextureMode": False},
            "textureWidth": 16, "textureHeight": 16, "textures": tex, "elements": E}

os.makedirs(OUT, exist_ok=True)
for lit in (False, True):
    p = os.path.join(OUT, f"firebox-{'lit' if lit else 'unlit'}.json")
    with open(p, "w") as fh:
        json.dump(build(lit), fh, indent="\t")
    print("wrote", p, len(build(lit)["elements"]), "elements")
