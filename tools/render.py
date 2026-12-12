"""Orthographic ray-cast preview of a VS shape JSON (no rotations supported; the firebox uses none).
Usage: python3 render.py <shape.json> <texture_dir> <out.png> [yaw_deg]
Texture codes are resolved by basename against texture_dir.
"""
import json, sys, os, math
import numpy as np
from PIL import Image

shape = json.load(open(sys.argv[1]))
TD, OUT = sys.argv[2], sys.argv[3]
yaw = math.radians(float(sys.argv[4]) if len(sys.argv) > 4 else 35)
tex = {k: np.asarray(Image.open(os.path.join(TD, *v.split(":")[-1].split("/")) + ".png").convert("RGBA"), dtype=float)
       for k, v in shape["textures"].items()}

W = H = 480
pitch = math.radians(float(os.environ.get('PITCH', 30)))
# camera looks from the front-left-above (north side is -Z)
fwd = np.array([math.sin(yaw) * math.cos(pitch), -math.sin(pitch), math.cos(yaw) * math.cos(pitch)])
right = np.cross(fwd, [0, 1, 0]); right /= np.linalg.norm(right); right = -right
up = np.cross(right, fwd); up = -up if up[1] < 0 else up
EXT = float(os.environ.get("EXTENT", 1)); center = np.array([8, 7, 8.0]) * EXT; scale = 26 * EXT / W
img = np.zeros((H, W, 3)) + [34, 38, 44]
depth = np.full((H, W), np.inf)
ys, xs = np.mgrid[0:H, 0:W]
P = center[None, None] + ((xs - W / 2) * scale)[..., None] * right + ((H / 2 - ys) * scale)[..., None] * up - fwd * 40
Dd = fwd
light = {"up": 1.0, "north": 0.8, "south": 0.8, "east": 0.6, "west": 0.6, "down": 0.5}
NORM = {"north": (2, -1), "south": (2, 1), "east": (0, 1), "west": (0, -1), "up": (1, 1), "down": (1, -1)}

for el in shape["elements"]:
    f, t = np.array(el["from"], float), np.array(el["to"], float)
    for fc, face in el["faces"].items():
        if face.get("enabled", True) is False: continue
        ax, sgn = NORM[fc]
        if Dd[ax] * sgn >= 0: continue  # back-facing
        if not face.get('glow') and False: pass
        plane = t[ax] if sgn > 0 else f[ax]
        s = (plane - P[..., ax]) / Dd[ax]
        X = P + s[..., None] * Dd
        o = [a for a in range(3) if a != ax]
        inside = np.ones((H, W), bool)
        for a in o: inside &= (X[..., a] >= f[a] - 1e-6) & (X[..., a] <= t[a] + 1e-6)
        hit = inside & (s < depth)
        if not hit.any(): continue
        x, y, z = X[..., 0], X[..., 1], X[..., 2]
        # local (u,v) in block units consistent with gen_shape uv conventions
        if fc == "north": u, v = 16 - x, 16 - y
        elif fc == "south": u, v = x, 16 - y
        elif fc == "east": u, v = 16 - z, 16 - y
        elif fc == "west": u, v = z, 16 - y
        elif fc == "up": u, v = x, z
        else: u, v = x, 16 - z
        # map element-face local coords onto the face's uv rect
        uvr = face["uv"]
        def rng(fc):
            if fc == "north": return 16 - t[0], 16 - f[0], 16 - t[1], 16 - f[1]
            if fc == "south": return f[0], t[0], 16 - t[1], 16 - f[1]
            if fc == "east": return 16 - t[2], 16 - f[2], 16 - t[1], 16 - f[1]
            if fc == "west": return f[2], t[2], 16 - t[1], 16 - f[1]
            if fc == "up": return f[0], t[0], f[2], t[2]
            return f[0], t[0], 16 - t[2], 16 - f[2]
        u0, u1, v0, v1 = rng(fc)
        uu = uvr[0] + (u - u0) / max(u1 - u0, 1e-9) * (uvr[2] - uvr[0])
        vv = uvr[1] + (v - v0) / max(v1 - v0, 1e-9) * (uvr[3] - uvr[1])
        T = tex[face["texture"][1:]]
        th, tw = T.shape[:2]
        tx = np.clip((uu / 16 * tw).astype(int), 0, tw - 1)
        ty = np.clip((vv / 16 * th).astype(int), 0, th - 1)
        col = T[ty, tx][..., :3]
        hit &= T[ty, tx][..., 3] >= 128
        g = face.get("glow", 0) / 255
        shade = light[fc] * 0.85 + 0.15
        col = col * (shade + (1 - shade) * g)
        img[hit] = col[hit]; depth[hit] = s[hit]

Image.fromarray(np.clip(img, 0, 255).astype(np.uint8)).save(OUT)
print("wrote", OUT)
