"""Procedural 32x32 textures for the Firebox, following TEXTURE-STANDARD.md.
Usage: python3 gen_tex.py <assets/<modid>/textures>  (writes shared materials to block/material/)   (palette.py must sit next to this script)
"""
import sys, os, random
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from palette import *

OUT = os.path.join(sys.argv[1], "block", "material")  # argv[1] = assets/<modid>/textures
os.makedirs(OUT, exist_ok=True)
S = 32

def clamp(c): return tuple(max(0, min(255, int(round(v)))) for v in c)
def jit(c, a, r): return clamp([v + r.randint(-a, a) for v in c])
def mix(a, b, t): return clamp([a[i] * (1 - t) + b[i] * t for i in range(3)])
def save(img, name):
    img.save(os.path.join(OUT, name + ".png")); print("wrote", name)

# ---------- Masonry ----------
def _vnoise(r, cell=4):
    """Tileable value noise on the S×S grid, bilinear, range about -1..1."""
    n = S // cell
    g = [[r.uniform(-1, 1) for _ in range(n)] for _ in range(n)]
    out = [[0.0] * S for _ in range(S)]
    for y in range(S):
        for x in range(S):
            gx, gy = x / cell, y / cell
            x0, y0 = int(gx) % n, int(gy) % n; x1, y1 = (x0 + 1) % n, (y0 + 1) % n
            fx, fy = gx - int(gx), gy - int(gy)
            fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
            a = g[y0][x0] * (1 - fx) + g[y0][x1] * fx
            b = g[y1][x0] * (1 - fx) + g[y1][x1] * fx
            out[y][x] = a * (1 - fy) + b * fy
    return out

def masonry(hi, base, shade, deep, mortar, mortar_deep, seed, row_h=8, brick_w=16, tint=None, variants=None):
    """Running bond with heavy per-brick shading (see TEXTURE-STANDARD.md §4 Brick).
    Value is built as a multiplier on the brick's own colour:
      per-brick tone (5 steps) + hue variant, 2-scale value noise (blotches + fine grain),
      clay streaks, 2px top/left bevel highlight, 2px bottom/right shade, pits, chipped corners.
    Mortar is recessed: darkest right under a brick, with sandy speckles."""
    r = random.Random(seed)
    big, mid = _vnoise(r, 8), _vnoise(r, 4)
    img = Image.new("RGB", (S, S)); px = img.load()
    bricks = {}
    def brick(key, bw, bh):
        if key not in bricks:
            rb = random.Random(hash((seed, key)) & 0xffffffff)
            col = base
            if variants and rb.random() < 0.35: col = mix(base, rb.choice(variants), rb.uniform(0.35, 0.7))
            tone = rb.choice([-0.16, -0.08, 0, 0, 0.07, 0.14])
            pits = {(rb.randrange(1, bw - 1), rb.randrange(1, bh - 1)) for _ in range(rb.randint(1, 3))}
            streak = rb.randrange(2, bh - 1) if rb.random() < 0.5 else None
            sx0 = rb.randrange(0, bw // 2); sx1 = sx0 + rb.randrange(3, bw)
            chips = set()
            for _ in range(rb.choice([0, 0, 1, 2])):
                cx, cy = rb.choice([(0, 0), (bw - 1, 0), (0, bh - 1), (bw - 1, bh - 1)])
                chips |= {(cx, cy), (cx + (1 if cx == 0 else -1), cy), (cx, cy + (1 if cy == 0 else -1))} if rb.random() < 0.5 else {(cx, cy)}
            bricks[key] = (col, tone, pits, streak, sx0, sx1, chips)
        return bricks[key]
    bw, bh = brick_w - 1, row_h - 1
    for y in range(S):
        row = y // row_h; off = (brick_w // 2) if row % 2 else 0
        for x in range(S):
            lx, ly = (x + off) % brick_w, y % row_h
            key = (row, ((x + off) % S) // brick_w)
            if ly == row_h - 1 or lx == brick_w - 1:
                c = mortar
                if ly == row_h - 1 and lx != brick_w - 1: c = mortar_deep          # shadow under the brick
                if lx == brick_w - 1 and ly == 0: c = mortar_deep
                if r.random() < 0.12: c = mix(c, MORTAR_SAND, 0.6)
                c = jit(c, 3, r)
            else:
                col, tone, pits, streak, sx0, sx1, chips = brick(key, bw, bh)
                if (lx, ly) in chips:
                    c = jit(mortar, 3, r)
                else:
                    m = 1 + tone + big[y][x] * 0.10 + mid[y][x] * 0.09 + r.uniform(-0.11, 0.11)
                    if ly == 0: m += 0.24
                    elif ly == 1: m += 0.09
                    if lx == 0: m += 0.14
                    elif lx == 1: m += 0.04
                    if ly == bh - 1: m -= 0.22
                    elif ly == bh - 2: m -= 0.08
                    if lx == bw - 1: m -= 0.16
                    if streak is not None and ly == streak and sx0 <= lx <= sx1: m -= 0.08
                    if (lx, ly) in pits: m -= 0.35
                    if (lx - 1, ly - 1) in pits: m += 0.12                          # lit lower-right lip
                    c = clamp([v * m for v in col])
                    if r.random() < 0.05: c = jit(deep, 3, r)
                    elif r.random() < 0.04: c = jit(hi, 3, r)
            if tint: c = tint(x, y, c)
            px[x, y] = c
    return img

save(masonry(BRICK_HI, BRICK, BRICK_SHADE, BRICK_DEEP, MORTAR, MORTAR_DEEP, 1, variants=[BRICK_RED, BRICK_GREY]), "brick")

# Arch voussoirs: short bricks (8px), one step darker than the wall, black joints, so the frame reads as a separate course
save(masonry(BRICK, BRICK_SHADE, BRICK_DEEP, MORTAR_DEEP, OUTLINE, OUTLINE, 7, row_h=8, brick_w=8, variants=[BRICK_RED, BRICK_GREY]), "archbrick")

save(masonry(SOOT_HI, SOOT, SOOT_DEEP, SOOT_DEEP, MORTAR_DEEP, OUTLINE, 2), "chamber-unlit")

def glow_tint(x, y, c):
    t = (y / (S - 1)) ** 1.4
    return mix(c, FIRE_RED, 0.25 + 0.5 * t)
save(masonry(SOOT_HI, SOOT, SOOT_DEEP, SOOT_DEEP, MORTAR_DEEP, OUTLINE, 2, tint=glow_tint), "chamber-lit")

# ---------- Fire ----------
def draw_flames(px, seed, lo, hi, transparent):
    """Tongue silhouettes rising from the bottom: dark-red rim, orange body, amber, yellow core."""
    r = random.Random(seed)
    tongues = []
    x = r.randint(-2, 2)
    while x < S:
        w = r.randint(5, 8); h = r.uniform(lo, hi)
        tongues.append((x + w / 2, w / 2 + 1, h)); x += w - r.randint(1, 2)
    def height_at(xf):
        best = 0
        for cx, hw, h in tongues:
            d = abs(xf - cx) / hw
            if d < 1: best = max(best, h * (1 - d ** 1.6))
        return best
    for x in range(S):
        h = height_at(x + 0.5)
        for y in range(S):
            up = S - 1 - y
            if up >= h:
                continue
            depth = h - up
            if depth < 1.5: c = FIRE_RED
            elif depth < 4 or up > h * 0.6: c = FIRE_ORANGE
            elif up > h * 0.25: c = FIRE_AMBER
            else: c = FIRE_CORE
            if up < 2 and depth > 2: c = FIRE_CORE
            px[x, y] = jit(c, 4, r) + ((255,) if transparent else ())

img = masonry(FIRE_RED, FIRE_BACK, mix(FIRE_BACK, OUTLINE, 0.3), mix(FIRE_BACK, OUTLINE, 0.5),
              mix(FIRE_BACK, OUTLINE, 0.6), mix(FIRE_BACK, OUTLINE, 0.7), 3)
draw_flames(img.load(), 11, 8, 18, False)
save(img, "fireback-lit")

for name, seed, lo, hi in (("flames-back", 21, 12, 24), ("flames-front", 31, 6, 13)):
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    draw_flames(im.load(), seed, lo, hi, True)
    save(im, name)

# ---------- Coals ----------
def coals(lit, seed=3):
    r = random.Random(seed)
    img = Image.new("RGB", (S, S)); px = img.load()
    pts = [(r.uniform(0, S), r.uniform(0, S)) for _ in range(20)]
    for y in range(S):
        for x in range(S):
            ds = sorted(min((x - a + dx) ** 2 + (y - b + dy) ** 2 for dx in (-S, 0, S) for dy in (-S, 0, S))
                        for a, b in pts)
            edge = ds[1] ** 0.5 - ds[0] ** 0.5
            if edge < 0.8:
                c = (FIRE_CORE if edge < 0.35 else FIRE_AMBER) if lit else mix(COAL, ASH, 0.6)
            elif edge < 1.6:
                c = FIRE_ORANGE if lit else mix(COAL, ASH, 0.25)
            else:
                c = COAL
                if r.random() < 0.05: c = COAL_HI
                if lit and r.random() < 0.05: c = FIRE_RED
            px[x, y] = jit(c, 4, r)
    return img
save(coals(False), "coals-unlit")
save(coals(True), "coals-lit")

# ---------- Steel ----------
def rivet(px, x, y):
    px[x, y] = RIVET_HI; px[x + 1, y] = mix(RIVET_HI, STEEL, 0.5)
    px[x, y + 1] = mix(RIVET_HI, STEEL, 0.5); px[x + 1, y + 1] = RIVET_SHADE

def steel(seed=4):
    """Plate with 1px bevel, a rust-brown seam band across the middle and rivet rows either side."""
    r = random.Random(seed)
    img = Image.new("RGB", (S, S)); px = img.load()
    for y in range(S):
        for x in range(S):
            c = jit(STEEL, 3, r)
            if r.random() < 0.05: c = jit(STEEL_SHADE, 2, r)
            if x == 0 or y == 0: c = jit(STEEL_HI, 2, r)
            if x == S - 1 or y == S - 1: c = jit(STEEL_DEEP, 2, r)
            if y in (14, 15, 16, 17): c = jit(RUST if y in (15, 16) else RUST_DEEP, 3, r)
            if y == 13: c = jit(STEEL_DEEP, 2, r)
            if y == 18: c = jit(STEEL_HI, 2, r)
            px[x, y] = c
    for x in range(3, S - 3, 6):
        rivet(px, x, 9); rivet(px, x, 21)
    return img
save(steel(), "steel")

def grate(lit, seed=5):
    img = Image.new("RGB", (S, S)); px = img.load(); r = random.Random(seed)
    for y in range(S):
        for x in range(S):
            c = jit(STEEL, 3, r)
            if x == 0 or y == 0: c = jit(STEEL_HI, 2, r)
            if x == S - 1 or y == S - 1: c = jit(STEEL_DEEP, 2, r)
            px[x, y] = c
    for i in range(5):
        y0 = 5 + i * 5
        for y in range(y0, y0 + 3):
            for x in range(5, S - 5):
                if lit:
                    t = 1 - abs(x - S / 2 + 0.5) / (S / 2)
                    c = mix(FIRE_RED, FIRE_AMBER, t) if y > y0 else mix(FIRE_BACK, FIRE_RED, t)
                else:
                    c = OUTLINE if y > y0 else SOOT_DEEP
                px[x, y] = jit(c, 3, r)
            px[4, y] = STEEL_DEEP; px[S - 5, y] = STEEL_HI
        for x in range(5, S - 5): px[x, y0 + 3] = STEEL_HI
    for cx, cy in ((1, 1), (S - 3, 1), (1, S - 3), (S - 3, S - 3)): rivet(px, cx, cy)
    return img
save(grate(False), "grate-unlit")
save(grate(True), "grate-lit")
