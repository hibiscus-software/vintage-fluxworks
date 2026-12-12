"""Firebox GUI: pixel-art GUI textures + lit/unlit dialog mockups.
Usage: python3 gen_gui.py <gui_texture_outdir> <mockup_out.png>
Layout units are VS unscaled GUI pixels; the mockup is drawn at 2x.
"""
import sys, os
from PIL import Image, ImageDraw, ImageFont
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from palette import *

OUT, MOCK = sys.argv[1], sys.argv[2]
os.makedirs(OUT, exist_ok=True)
def mix(a, b, t): return tuple(int(a[i] * (1 - t) + b[i] * t) for i in range(3))
T = (0, 0, 0, 0)

# ---------- Flame icon 16x16 (full + empty) ----------
FLAME = [
    "......o.........",
    "......oo........",
    ".....oro........",
    ".....orro...o...",
    "....orrro..oo...",
    "....orarro.oro..",
    "...orraaro.orro.",
    "...oraaarrorrro.",
    "..oraayaaarrarro",
    "..oraayyaaaaaro.",
    ".oraayyyyaaaaro.",
    ".oraayyyyyaaaro.",
    ".orraayywyyaaro.",
    "..orraayyyaarro.",
    "...orrraaaarro..",
    "....oooooooo....",
]
def flame(full):
    im = Image.new("RGBA", (16, 16), T); px = im.load()
    cols = {"o": OUTLINE, "r": FIRE_RED, "a": FIRE_ORANGE, "y": FIRE_AMBER, "w": FIRE_CORE} if full else \
           {"o": OUTLINE, "r": SOOT_HI, "a": SOOT, "y": SOOT, "w": SOOT_HI}
    for y, row in enumerate(FLAME):
        for x, ch in enumerate(row):
            if ch in cols: px[x, y] = cols[ch] + (255,)
    return im
flame(True).save(os.path.join(OUT, "flame-full.png"))
flame(False).save(os.path.join(OUT, "flame-empty.png"))

# ---------- Thermometer gauge 12x64: frame (with transparent channel) + fill ----------
GW, GH = 12, 64
def gauge_frame():
    im = Image.new("RGBA", (GW, GH), T); px = im.load()
    for y in range(GH):
        for x in range(GW):
            edge = x in (0, GW - 1) or y in (0, GH - 1)
            bevel = x in (1, GW - 2) or y in (1, GH - 2)
            if edge: px[x, y] = OUTLINE + (255,)
            elif bevel: px[x, y] = (STEEL_HI if (x == 1 or y == 1) else STEEL_DEEP) + (255,)
            elif x in (2, GW - 3) or y in (2, GH - 3): px[x, y] = STEEL + (255,)
            else: px[x, y] = SOOT_DEEP + (255,)   # empty channel; the fill is drawn over it
    # tick marks every 1/6 on the right rail (0..1500 °C in 250 °C steps)
    for i in range(1, 6):
        y = 3 + round((GH - 7) * i / 6)
        px[GW - 3, y] = RIVET_HI + (255,)
    for cx, cy in ((2, 2), (2, GH - 4)):
        pass
    return im
def gauge_fill():
    im = Image.new("RGBA", (GW, GH), T); px = im.load()
    ramp = [FIRE_BACK, FIRE_RED, FIRE_ORANGE, FIRE_AMBER, FIRE_CORE, FIRE_WHITE]
    for y in range(3, GH - 3):
        t = 1 - (y - 3) / (GH - 7)          # 0 at bottom, 1 at top
        seg = min(int(t * (len(ramp) - 1)), len(ramp) - 2)
        c = mix(ramp[seg], ramp[seg + 1], t * (len(ramp) - 1) - seg)
        for x in range(3, GW - 3):
            px[x, y] = (mix(c, FIRE_WHITE, 0.25) if x == 3 else c) + (255,)
    return im
gauge_frame().save(os.path.join(OUT, "gauge-frame.png"))
gauge_fill().save(os.path.join(OUT, "gauge-fill.png"))

# ---------- Mockup (vanilla-style dialog chrome approximated) ----------
SC = 2
F = "/usr/share/fonts/truetype/dejavu/"
def font(sz, bold=False): return ImageFont.truetype(F + ("DejaVuSans-Bold.ttf" if bold else "DejaVuSans.ttf"), sz * SC)
BG, TITLE, INSET, TXT, DIM = (64, 52, 41), (48, 38, 30), (36, 29, 23), (232, 220, 200), (160, 146, 128)

def mock(state):
    W, H = 360, 176
    im = Image.new("RGB", (W * SC, H * SC), (28, 30, 34)); d = ImageDraw.Draw(im)
    s = lambda *v: [int(a * SC) for a in v]
    d.rounded_rectangle(s(0, 0, W, H), radius=6 * SC, fill=BG, outline=(20, 16, 12), width=SC)
    d.rounded_rectangle(s(0, 0, W, 30), radius=6 * SC, fill=TITLE)
    d.rectangle(s(0, 20, W, 30), fill=TITLE)
    d.text(s(12, 6), "Firebox", font=font(13, True), fill=TXT)
    d.text(s(W - 22, 5), "×", font=font(14), fill=DIM)

    # Flame (burn indicator) 40x40, fill height = burn fraction
    lit, frac = state["lit"], state["burn"]
    fx, fy = 24, 42
    e = flame(False).resize((40 * SC, 40 * SC), Image.NEAREST)
    im.paste(e, s(fx, fy), e)
    if frac > 0:
        f = flame(True).resize((40 * SC, 40 * SC), Image.NEAREST)
        cut = int(40 * SC * (1 - frac))
        f = f.crop((0, cut, 40 * SC, 40 * SC))
        im.paste(f, (fx * SC, fy * SC + cut), f)
    # Fuel slot 48x48 (vanilla slot look) + item
    sx, sy = 20, 96
    d.rounded_rectangle(s(sx, sy, sx + 48, sy + 48), radius=3 * SC, fill=INSET, outline=(26, 20, 16), width=SC)
    if state["fuel"]:
        lump = Image.open(state["coal_tex"]).convert("RGB").resize((30 * SC, 26 * SC), Image.NEAREST)
        m = Image.new("L", lump.size, 0); ImageDraw.Draw(m).ellipse((0, 0, *lump.size), fill=255)
        im.paste(lump, s(sx + 9, sy + 12), m)
        d.text(s(sx + 30, sy + 31), str(state["fuel"]), font=font(10, True), fill=TXT)
    d.text(s(sx + 12, sy + 50), "Fuel", font=font(9), fill=DIM)

    # Thermometer 18x108 (frame/fill textures scaled 1.5x horizontally, ~1.7x vertically)
    gx, gy, gw, gh = 96, 40, 18, 108
    fr = gauge_frame().resize((gw * SC, gh * SC), Image.NEAREST); im.paste(fr, s(gx, gy), fr)
    tf = state["temp"] / 1500
    if tf > 0:
        fl = gauge_fill().resize((gw * SC, gh * SC), Image.NEAREST)
        inner_top, inner_bot = gy * SC + int(3 / GH * gh * SC), (gy + gh) * SC - int(3 / GH * gh * SC)
        cut = int(inner_bot - (inner_bot - inner_top) * tf) - gy * SC
        fl = fl.crop((0, cut, gw * SC, gh * SC - int(3 / GH * gh * SC)))
        im.paste(fl, (gx * SC, gy * SC + cut), fl)
    # target marker (fuel burn temperature)
    if state["target"]:
        ty = gy + gh - 3 / GH * gh - (gh - 6 / GH * gh) * state["target"] / 1500
        d.polygon(s(gx - 1, ty, gx - 6, ty - 3, gx - 6, ty + 3), fill=FIRE_AMBER)
    for v in (0, 500, 1000, 1500):
        ty = gy + gh - 3 / GH * gh - (gh - 6 / GH * gh) * v / 1500
        d.text(s(gx + gw + 4, ty - 6), f"{v}", font=font(8), fill=DIM)
    d.text(s(gx + 2, gy + gh + 4), "°C", font=font(8), fill=DIM)

    # Readouts
    tx = 160
    d.text(s(tx, 42), "Temperature", font=font(9), fill=DIM)
    d.text(s(tx, 54), f"{state['temp']:,} °C", font=font(17, True), fill=FIRE_AMBER if lit else TXT)
    d.text(s(tx, 76), state["targettxt"], font=font(9), fill=DIM)
    d.text(s(tx, 96), "Heat output", font=font(9), fill=DIM)
    d.text(s(tx, 108), state["heat"], font=font(12, True), fill=TXT)
    d.text(s(tx, 130), "Burn time", font=font(9), fill=DIM)
    d.text(s(tx + 90, 130), state["time"], font=font(9, True), fill=TXT)
    # status pill
    col = {"Burning": FIRE_ORANGE, "Unlit": STEEL_SHADE, "Cooling": RUST}[state["status"]]
    d.rounded_rectangle(s(tx, 148, W - 14, 166), radius=4 * SC, fill=col)
    d.text(s(tx + 8, 151), state["statustxt"], font=font(9, True), fill=TXT)
    return im

coal_tex = os.path.join(os.path.dirname(os.path.dirname(OUT.rstrip("/"))), "block/material/coals-unlit.png")
coal_tex = coal_tex if os.path.exists(coal_tex) else None
states = [
    dict(lit=True, burn=0.62, fuel=7, temp=1046, target=1300, targettxt="Charcoal burns at 1,300 °C",
         heat="8.5 HU/s", time="2:29 left", status="Burning", statustxt="Burning", coal_tex=coal_tex),
    dict(lit=False, burn=0.0, fuel=12, temp=24, target=None, targettxt="No fuel burning",
         heat="0 HU/s", time="-", status="Unlit", statustxt="Unlit: light it with a torch", coal_tex=coal_tex),
]
a, b = mock(states[0]), mock(states[1])
sheet = Image.new("RGB", (a.width * 2 + 40, a.height + 20), (28, 30, 34))
sheet.paste(a, (10, 10)); sheet.paste(b, (a.width + 30, 10))
sheet.save(MOCK)
print("wrote", MOCK)
