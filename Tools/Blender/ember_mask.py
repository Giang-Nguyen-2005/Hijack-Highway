"""Ember Gearheart metallic/smoothness map from the baked colour (run after ember_bake.py).

Plain Python (numpy + Pillow):  python Tools/Blender/ember_mask.py
Writes Assets/Art/Characters/Ember/Ember_Mask.png in the URP Lit layout: R = metallic, A = smoothness
(_MetallicGlossMap with the smoothness source on the metallic map's alpha). Each texel is classed by its
baked colour, so the map follows the same facets as Color_Baked.png.
"""
import os
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
DIR = os.path.join(HERE, '..', '..', 'Assets', 'Art', 'Characters', 'Ember')
SRC = os.path.join(DIR, 'Color_Baked.png')
DST = os.path.join(DIR, 'Ember_Mask.png')
SIZE = 2048

# class: (metallic, smoothness)
LOOK = {
    'cloth':   (0.0, 0.12),   # maroon overalls, cream shirt, orange patches: matte cotton/canvas
    'hair':    (0.0, 0.55),   # satin sheen on the orange hair (and the orange irises)
    'skin':    (0.0, 0.32),
    'scarf':   (0.0, 0.22),
    'leather': (0.0, 0.45),   # goggle frame and strap, glove, dark shoe panels
    'metal':   (0.85, 0.62),  # buckles, rivets
}


def classify(rgb):
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    mx = rgb.max(-1); mn = rgb.min(-1); d = mx - mn
    v = mx
    s = np.where(mx > 0, d / np.maximum(mx, 1e-6), 0)
    h = np.zeros_like(mx)
    m = d > 1e-6
    rc = np.where(m, (mx - r) / np.maximum(d, 1e-6), 0)
    gc = np.where(m, (mx - g) / np.maximum(d, 1e-6), 0)
    bc = np.where(m, (mx - b) / np.maximum(d, 1e-6), 0)
    h = np.where(r == mx, bc - gc, np.where(g == mx, 2 + rc - bc, 4 + gc - rc))
    h = (h / 6.0) % 1.0 * 360.0
    out = np.full(mx.shape, 'cloth', dtype=object)
    out[(v < 0.30)] = 'leather'
    out[(s < 0.14) & (v >= 0.45) & (v < 0.86)] = 'metal'
    out[(h >= 12) & (h < 40) & (s >= 0.18) & (s < 0.55) & (v >= 0.75)] = 'skin'
    out[(h >= 6) & (h < 24) & (s >= 0.72) & (v >= 0.60)] = 'hair'
    out[((h >= 350) | (h < 6)) & (s >= 0.70) & (v >= 0.65)] = 'scarf'
    return out


def main():
    img = Image.open(SRC).convert('RGB').resize((SIZE, SIZE), Image.LANCZOS)
    rgb = np.asarray(img, dtype=np.float32) / 255.0
    cls = classify(rgb)
    met = np.zeros(cls.shape, np.float32); smo = np.zeros(cls.shape, np.float32)
    for k, (mv, sv) in LOOK.items():
        met[cls == k] = mv; smo[cls == k] = sv
    out = np.zeros(cls.shape + (4,), np.uint8)
    out[..., 0] = (met * 255).round(); out[..., 3] = (smo * 255).round()
    Image.fromarray(out, 'RGBA').save(DST)
    used = {k: round(float((cls == k).mean()), 3) for k in LOOK}
    print('wrote', os.path.normpath(DST), used)


if __name__ == '__main__':
    main()
