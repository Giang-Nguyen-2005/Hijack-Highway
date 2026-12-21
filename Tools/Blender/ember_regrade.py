"""Ember Gearheart: regrade Color.png toward the concept sheet (run with plain Python: numpy + Pillow).

The Meshy texture's overalls are a dark purple-maroon (87,12,40); the concept is a brighter berry red
(~116,28,48). Shift that hue band 8 degrees toward red, ease saturation and lift value; deepen the
hair orange a touch. Writes Color_LowPoly.png next to the source and leaves Color.png untouched.
"""
import sys
import numpy as np
from PIL import Image

src, dst = sys.argv[1], sys.argv[2]
img = Image.open(src).convert('RGBA')
a = np.asarray(img).astype(np.float32) / 255.0
rgb = a[..., :3]
hsv = np.asarray(Image.fromarray((rgb * 255).astype(np.uint8)).convert('HSV')).astype(np.float32) / 255.0
h, s, v = hsv[..., 0] * 360.0, hsv[..., 1], hsv[..., 2]

def band(center, width):
    d = np.abs((h - center + 180.0) % 360.0 - 180.0)
    return np.clip(1.0 - d / width, 0.0, 1.0)

maroon = band(338, 22) * np.clip((s - 0.35) / 0.2, 0, 1) * np.clip((0.75 - v) / 0.15, 0, 1)
h2 = h + 8.0 * maroon
s2 = s * (1 - 0.10 * maroon)
v2 = v * (1 + 0.35 * maroon)
hair = band(18, 10) * np.clip((s - 0.55) / 0.15, 0, 1) * np.clip((v - 0.6) / 0.15, 0, 1)
h2 = h2 - 4.0 * hair
s2 = np.clip(s2 + 0.12 * hair, 0, 1)
v2 = v2 * (1 - 0.06 * hair)
out = np.stack([(h2 % 360.0) / 360.0, np.clip(s2, 0, 1), np.clip(v2, 0, 1)], -1)
res = Image.fromarray((out * 255 + 0.5).astype(np.uint8), 'HSV').convert('RGB')
res.putalpha(img.getchannel('A'))
res.save(dst)
print('regraded', round(float(maroon.mean()) * 100, 1), '% maroon,', round(float(hair.mean()) * 100, 1), '% hair')
