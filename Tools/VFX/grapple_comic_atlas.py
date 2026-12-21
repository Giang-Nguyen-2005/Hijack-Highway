"""Green Hook comic VFX atlas -> Assets/Resources/Grapple/Comic/ComicFX.png
Usage: python Tools/VFX/grapple_comic_atlas.py Assets/Resources/Grapple/Comic/ComicFX.png
Cell rects printed at the end must match GrappleComicFX.cs.

Channel layout (linear data, not colour):
  R  silhouette (navy ink coverage, the whole shape including the outline)
  G  inner fill (ivory/accent area drawn over the ink)
  B  accent mix inside the fill (0 = ivory, 1 = accent: lime, gold...)
  A  order: brush-sweep reveal / erode threshold
The shader HijackHighway/GrappleComic tints and animates it.
"""
import math, random, sys
import numpy as np
from PIL import Image, ImageDraw

S = 2                      # supersample
W, H = 1024, 1024
R = Image.new("L", (W * S, H * S), 0)
G = Image.new("L", (W * S, H * S), 0)
B = Image.new("L", (W * S, H * S), 0)
A = Image.new("L", (W * S, H * S), 0)
dR, dG, dB, dA = (ImageDraw.Draw(i) for i in (R, G, B, A))
rects = {}

def cell(name, x, y, w, h):
    rects[name] = (x, y, w, h)
    return (x * S, y * S, w * S, h * S)

def v(x):  # order value to byte
    return int(max(0, min(255, round(x * 255))))

def bez(p0, p1, p2, n):
    out = []
    for i in range(n + 1):
        t = i / n
        a = (1 - t) ** 2; b = 2 * (1 - t) * t; c = t * t
        out.append((a * p0[0] + b * p1[0] + c * p2[0], a * p0[1] + b * p1[1] + c * p2[1]))
    return out

def normals(pts):
    ns = []
    for i in range(len(pts)):
        a = pts[max(0, i - 1)]; b = pts[min(len(pts) - 1, i + 1)]
        dx, dy = b[0] - a[0], b[1] - a[1]
        l = math.hypot(dx, dy) or 1
        ns.append((-dy / l, dx / l))
    return ns

def brush(pts, widths, order0, order1, pad, accent_side=0, accent_tail=None, gaps=(), chisel=0.0):
    """Tapered brush stroke drawn as quads so every slice can carry its own order value.
    widths: half width per point. pad: ink outline thickness. accent_side: +1/-1 paints that half
    of the fill with the accent, 0 none. accent_tail: t from which the whole fill is accent.
    gaps: list of (t0, t1) where the fill breaks (dry brush) and only ink shows. chisel: skews the
    first edge so the start reads as a cut nib."""
    ns = normals(pts)
    n = len(pts)
    def edge(i, w, side):
        x, y = pts[i]; nx, ny = ns[i]
        sk = chisel * (1 - i / (n - 1)) ** 3 * w
        return (x + nx * w * side + (pts[min(n-1,i+1)][0]-x) * sk * side * .0,
                y + ny * w * side)
    for layer in ("ink", "fill"):
        for i in range(n - 1):
            t = i / (n - 1); t2 = (i + 1) / (n - 1)
            o = v(order0 + (order1 - order0) * t)
            if layer == "ink":
                w0, w1 = widths[i] + pad, widths[i + 1] + pad
                if widths[i] <= 0 and widths[i+1] <= 0: continue
                if chisel and i == 0:
                    # cut nib: the first slice is a slanted wedge
                    w0 = widths[i] + pad
                cut = chisel if i == 0 else 0
                q = [edge(i, w0, 1), edge(i + 1, w1, 1), edge(i + 1, w1, -1), edge(i, w0 * (1 - cut), -1)]
                dR.polygon(q, fill=255); dA.polygon(q, fill=o)
            else:
                if any(a <= t <= b for a, b in gaps): continue
                w0, w1 = widths[i], widths[i + 1]
                if w0 <= .5 and w1 <= .5: continue
                cut = chisel if i == 0 else 0
                q = [edge(i, w0, 1), edge(i + 1, w1, 1), edge(i + 1, w1, -1), edge(i, w0 * (1 - cut), -1)]
                dG.polygon(q, fill=255); dA.polygon(q, fill=o)
                tail = accent_tail is not None and t >= accent_tail
                dB.polygon(q, fill=255 if tail else 0)
                if accent_side and not tail:
                    q2 = [edge(i, w0 * .9, accent_side), edge(i + 1, w1 * .9, accent_side),
                          pts[i + 1], pts[i]]
                    dB.polygon(q2, fill=255)

def profile(n, W0, start=.55, peak=.3, tip=1.6):
    """Half widths: blunt-ish start, fat early belly, long sharp tip."""
    out = []
    for i in range(n + 1):
        t = i / n
        if t < peak:
            w = start + (1 - start) * math.sin(t / peak * math.pi / 2)
        else:
            w = (1 - (t - peak) / (1 - peak)) ** (1 / tip)
        out.append(W0 * w)
    return out

def poly(points, ink_pad, order, accent=0, ink_only=False):
    """Solid shape with ink outline (offset by drawing a fattened copy first)."""
    cx = sum(p[0] for p in points) / len(points); cy = sum(p[1] for p in points) / len(points)
    fat = []
    for x, y in points:
        dx, dy = x - cx, y - cy; l = math.hypot(dx, dy) or 1
        fat.append((x + dx / l * ink_pad, y + dy / l * ink_pad))
    dR.polygon(fat, fill=255); dA.polygon(fat, fill=v(order))
    if ink_only: return
    dG.polygon(points, fill=255); dB.polygon(points, fill=v(accent)); dA.polygon(points, fill=v(order))

rng = random.Random(7)

# ---------------------------------------------------------------- 1. Lock mark (anchor indicator)
x0, y0, w, h = cell("Lock", 0, 0, 384, 384)
cx, cy = x0 + w / 2, y0 + h / 2
U = w / 2
pad = 9 * S
# three asymmetric bevelled slashes; (start deg, end deg, radius, half width, order window, bulge)
strokes = [(203, 294, .70, .13, (0, .42), .55),
           (329, 33, .78, .1, (.22, .62), .35),
           (96, 153, .63, .115, (.42, .82), .7)]
for a0, a1, rad, hw, (o0, o1), bulge in strokes:
    if a1 < a0: a1 += 360
    p0 = (cx + math.cos(math.radians(a0)) * U * rad, cy - math.sin(math.radians(a0)) * U * rad)
    p2 = (cx + math.cos(math.radians(a1)) * U * rad * 1.06, cy - math.sin(math.radians(a1)) * U * rad * 1.06)
    am = math.radians((a0 + a1) / 2)
    mid = ((p0[0] + p2[0]) / 2, (p0[1] + p2[1]) / 2)
    arc = (cx + math.cos(am) * U * rad, cy - math.sin(am) * U * rad)
    p1 = (mid[0] + (arc[0] - mid[0]) * (1 + bulge), mid[1] + (arc[1] - mid[1]) * (1 + bulge))
    pts = bez(p0, p1, p2, 40)
    # accent on the inner side (toward the hook point)
    ns = normals(pts)
    k = len(pts) // 2
    side = 1 if ((cx - pts[k][0]) * ns[k][0] + (cy - pts[k][1]) * ns[k][1]) > 0 else -1
    brush(pts, profile(40, U * hw, start=.75, peak=.22, tip=1.3), o0, o1, pad,
          accent_side=side, gaps=[(.62, .66)], chisel=.6)
# chevrons pointing at the centre, sitting in the gaps
for ang, rad, sz, o in [(312, .56, .13, .84), (70, .62, .11, .9), (176, .54, .1, .95)]:
    a = math.radians(ang)
    tipx, tipy = cx + math.cos(a) * U * rad, cy - math.sin(a) * U * rad
    dx, dy = cx - tipx, cy - tipy; l = math.hypot(dx, dy); dx, dy = dx / l, dy / l
    px, py = -dy, dx
    s = U * sz
    back = (tipx - dx * s, tipy - dy * s)
    pts = [(tipx, tipy), (back[0] + px * s * .95 - dx * s * .35, back[1] + py * s * .95 - dy * s * .35),
           (back[0] - dx * s * .05, back[1] - dy * s * .05),
           (back[0] - px * s * .95 - dx * s * .35, back[1] - py * s * .95 - dy * s * .35)]
    poly(pts, 7 * S, o, accent=1)
# tiny centre tick
s = U * .045
poly([(cx, cy - s * 1.5), (cx + s, cy), (cx, cy + s * 1.5), (cx - s, cy)], 5 * S, .97, accent=1)

# ---------------------------------------------------------------- 2. Impact star (Perfect / Super Launch)
x0, y0, w, h = cell("Star", 384, 0, 384, 384)
cx, cy = x0 + w / 2 - 6 * S, y0 + h / 2 + 4 * S
U = w / 2
spikes = [(8, .96, .16), (58, .62, .2), (101, .88, .14), (148, .55, .19), (196, .92, .13),
          (243, .6, .17), (292, .78, .15), (334, .5, .2)]
outer = []
for i, (ang, ln, wid) in enumerate(spikes):
    a = math.radians(ang)
    nxt = spikes[(i + 1) % len(spikes)]
    am = math.radians((ang + (nxt[0] if nxt[0] > ang else nxt[0] + 360)) / 2)
    outer.append((cx + math.cos(a) * U * ln, cy - math.sin(a) * U * ln))
    vr = .26 + .06 * rng.random()
    outer.append((cx + math.cos(am) * U * vr, cy - math.sin(am) * U * vr))
# ink silhouette, fattened
def ring_order(px, py):
    return min(1, math.hypot(px - cx, py - cy) / (U * .95))
fat = []
for x, y in outer:
    dx, dy = x - cx, y - cy; l = math.hypot(dx, dy) or 1
    fat.append((x + dx / l * 13 * S, y + dy / l * 13 * S))
# order radial: draw as triangles fanning from the centre so the radial order is per sub-wedge
def fan(points, layer):
    n = len(points)
    for i in range(n):
        a = points[i]; b = points[(i + 1) % n]
        steps = 10
        for k in range(steps):
            t0, t1 = k / steps, (k + 1) / steps
            q = [(cx + (a[0] - cx) * t0, cy + (a[1] - cy) * t0), (cx + (a[0] - cx) * t1, cy + (a[1] - cy) * t1),
                 (cx + (b[0] - cx) * t1, cy + (b[1] - cy) * t1), (cx + (b[0] - cx) * t0, cy + (b[1] - cy) * t0)]
            o = v(ring_order(*q[1]) * .5 + ring_order(*q[0]) * .5)
            if layer == "ink":
                dR.polygon(q, fill=255); dA.polygon(q, fill=o)
            else:
                dG.polygon(q, fill=255); dA.polygon(q, fill=o)
                dB.polygon(q, fill=255 if t1 <= .42 else 0)
fan(fat, "ink"); fan(outer, "fill")
# navy speed nicks cut into the ivory spikes
for i in range(0, len(outer), 2):
    x, y = outer[i]
    dx, dy = x - cx, y - cy
    p0 = (cx + dx * .5, cy + dy * .5); p1 = (cx + dx * .72, cy + dy * .72)
    dG.line([p0, p1], fill=0, width=int(4 * S))
# loose shards
for ang, rr, sz in [(28, .9, .07), (170, .86, .06), (262, .84, .08)]:
    a = math.radians(ang); px, py = cx + math.cos(a) * U * rr, cy - math.sin(a) * U * rr
    s = U * sz
    poly([(px + math.cos(a) * s * 1.6, py - math.sin(a) * s * 1.6), (px + math.cos(a + 2.2) * s, py - math.sin(a + 2.2) * s),
          (px + math.cos(a - 2.0) * s * .8, py - math.sin(a - 2.0) * s * .8)], 5 * S, .9, accent=1)

# ---------------------------------------------------------------- 3. Glint (Perfect window sparkle)
x0, y0, w, h = cell("Glint", 768, 0, 256, 256)
cx, cy = x0 + w / 2, y0 + h / 2
U = w / 2
pts = []
arms = [(90, .92), (0, .5), (270, .66), (180, .42)]
for i, (ang, ln) in enumerate(arms):
    a = math.radians(ang + 7)
    pts.append((cx + math.cos(a) * U * ln, cy - math.sin(a) * U * ln))
    am = math.radians(ang + 7 - 45)
    pts.append((cx + math.cos(am) * U * .12, cy - math.sin(am) * U * .12))
ring_cx, ring_cy, ringU = cx, cy, U
def glint_order(x, y): return min(1, math.hypot(x - cx, y - cy) / (U * .9))
fat = []
for x, y in pts:
    dx, dy = x - cx, y - cy; l = math.hypot(dx, dy) or 1
    fat.append((x + dx / l * 9 * S, y + dy / l * 9 * S))
for layer, P in (("ink", fat), ("fill", pts)):
    n = len(P)
    for i in range(n):
        a = P[i]; b = P[(i + 1) % n]
        for k in range(8):
            t0, t1 = k / 8, (k + 1) / 8
            q = [(cx + (a[0] - cx) * t0, cy + (a[1] - cy) * t0), (cx + (a[0] - cx) * t1, cy + (a[1] - cy) * t1),
                 (cx + (b[0] - cx) * t1, cy + (b[1] - cy) * t1), (cx + (b[0] - cx) * t0, cy + (b[1] - cy) * t0)]
            o = v(glint_order(*q[1]))
            if layer == "ink": dR.polygon(q, fill=255); dA.polygon(q, fill=o)
            else:
                dG.polygon(q, fill=255); dA.polygon(q, fill=o); dB.polygon(q, fill=255 if t1 <= .5 else 0)

# ---------------------------------------------------------------- 4. Ink shards (4 x 64x128)
for k in range(4):
    x0, y0, w, h = cell(f"Shard{k}", 768 + k * 64, 256, 64, 128)
    cx = x0 + w / 2; top = y0 + 10 * S; bot = y0 + h - 10 * S
    r = random.Random(30 + k)
    lean = (r.random() - .5) * w * .3
    pts = [(cx + lean, top), (cx + w * .28, top + (bot - top) * (.45 + .1 * r.random())),
           (cx + w * .12, bot), (cx - w * .2, bot - (bot - top) * .12), (cx - w * .26, top + (bot - top) * .5)]
    poly(pts, 4 * S, 0, ink_only=True)
    # ivory glint along one edge
    dG.line([(cx + lean * .7 - w * .02, top + 18 * S), (cx + w * .14, top + (bot - top) * .5)], fill=255, width=int(5 * S))

# ---------------------------------------------------------------- 5. Tension ticks (256x128)
x0, y0, w, h = cell("Ticks", 768, 384, 256, 128)
for k, (ox, ln, hw) in enumerate([(.2, .8, .075), (.48, .62, .065), (.74, .72, .07)]):
    p0 = (x0 + w * ox - w * .06, y0 + h * (.9 - .02 * k)); p2 = (x0 + w * ox + w * .1, y0 + h * (.1 + ln * .0))
    p1 = ((p0[0] + p2[0]) / 2 + w * .02, (p0[1] + p2[1]) / 2)
    brush(bez(p0, p1, p2, 16), profile(16, h * hw, start=.8, peak=.25), k * .25, k * .25 + .4, 6 * S,
          accent_side=1, chisel=.5)

# ---------------------------------------------------------------- 6. Speedlines (768x128)
x0, y0, w, h = cell("Speed", 0, 384, 768, 128)
r = random.Random(11)
for k in range(7):
    yy = y0 + h * (.12 + .76 * k / 6) + (r.random() - .5) * 6 * S
    xa = x0 + w * (.02 + .3 * r.random()); xb = x0 + w * (.7 + .28 * r.random())
    pts = bez((xa, yy), ((xa + xb) / 2, yy + (r.random() - .5) * 4 * S), (xb, yy), 30)
    hw = h * (.022 + .02 * r.random())
    # thin tail (left) to sharp head (right): reversed profile
    prof = list(reversed(profile(30, hw, start=.0, peak=.82, tip=1.2)))
    brush(pts, prof, (xa - x0) / w, (xb - x0) / w, 4 * S, accent_tail=.86 if k % 3 == 0 else None)

# ---------------------------------------------------------------- 7. Ribbon brush (768x128), u along length
x0, y0, w, h = cell("Ribbon", 0, 512, 768, 128)
cy = y0 + h / 2
# solid band so a ribbon mesh can stretch it; dry-brush streaks toward the tail (u=0)
dR.rectangle([x0, y0 + h * .1, x0 + w, y0 + h * .9], fill=255)
dG.rectangle([x0, y0 + h * .26, x0 + w, y0 + h * .74], fill=255)
dB.rectangle([x0, y0 + h * .4, x0 + w, y0 + h * .6], fill=255)
for xx in range(w * S):
    dA.line([(x0 * 1 + xx, y0), (x0 + xx, y0 + h * S)], fill=v(xx / (w * S)))
r = random.Random(5)
for k in range(26):
    yy = y0 + h * (.12 + .76 * r.random())
    xe = x0 + w * (.05 + .6 * r.random() ** 1.5)
    dR.line([(x0, yy), (xe, yy)], fill=0, width=int((2 + 4 * r.random()) * S))
    dG.line([(x0, yy), (xe * .97, yy)], fill=0, width=int((2 + 3 * r.random()) * S))
# torn ragged top/bottom edges
for xx in range(0, w * S, 6 * S):
    j = r.random() * h * .1
    dR.rectangle([x0 + xx, y0, x0 + xx + 6 * S, y0 + h * .1 + j], fill=0)
    j = r.random() * h * .1
    dR.rectangle([x0 + xx, y0 + h * .9 - j, x0 + xx + 6 * S, y0 + h], fill=0)

# ---------------------------------------------------------------- 8. Landing shockwave (384), flat on the road
x0, y0, w, h = cell("Shock", 0, 640, 384, 384)
cx, cy = x0 + w / 2, y0 + h / 2
U = w / 2
arcs = [(-38, 52, .78, .075), (64, 128, .84, .05), (141, 222, .8, .085), (236, 300, .86, .045)]
for k, (a0, a1, rad, hw) in enumerate(arcs):
    pts = []
    for i in range(33):
        t = i / 32
        a = math.radians(a0 + (a1 - a0) * t)
        rr = rad + .03 * math.sin(t * 9 + k)
        pts.append((cx + math.cos(a) * U * rr, cy - math.sin(a) * U * rr))
    o0 = .05 + .17 * k
    brush(pts, profile(32, U * hw, start=.5, peak=.35, tip=1.4), o0, o0 + .35, 7 * S,
          accent_side=1, gaps=[(.48, .52)] if k % 2 == 0 else [], chisel=.5)
# outward flecks
for ang in [20, 95, 170, 205, 262, 330]:
    a = math.radians(ang + rng.random() * 10)
    rr = .9 + .06 * rng.random(); s = U * (.035 + .02 * rng.random())
    px, py = cx + math.cos(a) * U * rr, cy - math.sin(a) * U * rr
    poly([(px + math.cos(a) * s * 2.2, py - math.sin(a) * s * 2.2), (px + math.cos(a + 1.9) * s, py - math.sin(a + 1.9) * s),
          (px - math.cos(a) * s * .6, py + math.sin(a) * s * .6), (px + math.cos(a - 1.9) * s, py - math.sin(a - 1.9) * s)],
         4 * S, .6 + .3 * rng.random(), accent=0)

# ---------------------------------------------------------------- 9/10. Gate halves (left side, inner edge on the right)
def gate(name, x, gold):
    x0, y0, w, h = cell(name, x, 640, 192, 384)
    r = random.Random(3 if gold else 2)
    inner = x0 + w * .86          # edge facing the opening
    top, bot = y0 + h * .05, y0 + h * .95
    # torn paper spine: tall slanted bar with a ragged outer edge
    spine = []
    for i in range(21):
        t = i / 20
        spine.append((x0 + w * (.18 + .06 * math.sin(t * 3.1)) + (r.random() - .5) * w * .07, top + (bot - top) * t))
    bar = spine + list(reversed([(x0 + w * .46, top + (bot - top) * i / 20) for i in range(21)]))
    poly(bar, 8 * S, 0, accent=1 if gold else 0)
    # halftone dots knocked out of the bar fill (ink shows through)
    for yy in range(int(top + 20 * S), int(bot - 20 * S), int(14 * S)):
        for xx in range(int(x0 + w * .26), int(x0 + w * .42), int(14 * S)):
            fy = (yy - top) / (bot - top)
            rad = (3.5 * S) * (1 - abs(fy - .5) * 1.6)
            if rad > 1: dG.ellipse([xx - rad, yy - rad, xx + rad, yy + rad], fill=0)
    # three stacked chevrons pointing in toward the opening, middle one biggest
    for k, (fy, sz) in enumerate([(.24, .8), (.5, 1.0), (.76, .8)]):
        cyy = top + (bot - top) * fy
        s = w * .22 * sz
        tip = (inner, cyy - s * .15)
        P = [tip, (inner - s * 1.15, cyy - s * 1.05), (inner - s * .62, cyy - s * .05), (inner - s * 1.15, cyy + s * .95)]
        poly(P, 7 * S, 0, accent=0 if gold else 1)
    if gold:
        # lightning bolt across the bar
        bx = x0 + w * .32; by = top + (bot - top) * .38
        s = w * .14
        bolt = [(bx + s * .5, by - s * 1.6), (bx - s * .7, by + s * .2), (bx, by + s * .2), (bx - s * .5, by + s * 1.7),
                (bx + s * .8, by - s * .3), (bx + s * .05, by - s * .3)]
        poly(bolt, 6 * S, 0, accent=0)
        # star cap at the top
        sx, sy = x0 + w * .33, top + (bot - top) * .07
        P = []
        for i in range(10):
            a = math.radians(90 + i * 36 + 6)
            rr = w * (.22 if i % 2 == 0 else .09) * (1.15 if i == 0 else 1)
            P.append((sx + math.cos(a) * rr, sy - math.sin(a) * rr))
        poly(P, 6 * S, 0, accent=1)
    # order for the tear: ragged noise, low near the inner edge so the opening rips first
    return (x0, y0, w, h)

gate_cells = [gate("Gate", 384, False), gate("GateGold", 576, True)]

# ---------------------------------------------------------------- finish
def down(img):
    return img.resize((W, H), Image.LANCZOS)
r_, g_, b_, a_ = (np.array(down(i)).astype(np.float32) for i in (R, G, B, A))
# tear order for the gates: torn-paper noise, overriding A
yy, xx = np.mgrid[0:H, 0:W]
for (x0, y0, w, h) in gate_cells:
    x0, y0, w, h = x0 // S, y0 // S, w // S, h // S
    sub = (slice(y0, y0 + h), slice(x0, x0 + w))
    rs = np.random.RandomState(9)
    coarse = rs.rand(h // 16 + 2, w // 16 + 2)
    n = np.array(Image.fromarray((coarse * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)).astype(np.float32) / 255
    fine = rs.rand(h // 4 + 2, w // 4 + 2)
    n2 = np.array(Image.fromarray((fine * 255).astype(np.uint8)).resize((w, h), Image.BILINEAR)).astype(np.float32) / 255
    gx = (xx[sub] - x0) / w
    order = .55 * n + .2 * n2 + .35 * (1 - gx)
    order = (order - order.min()) / (order.max() - order.min())
    a_[sub] = order * 255
# shard crumble order
for k in range(4):
    x0, y0, w, h = rects[f"Shard{k}"]
    rs = np.random.RandomState(40 + k)
    n = np.array(Image.fromarray((rs.rand(h // 8 + 2, w // 8 + 2) * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC))
    a_[y0:y0 + h, x0:x0 + w] = n
out = np.stack([r_, g_, b_, a_], -1).clip(0, 255).astype(np.uint8)
# keep fill inside the ink silhouette
out[..., 1] = np.minimum(out[..., 1], out[..., 0])
Image.fromarray(out, "RGBA").save(sys.argv[1])

# C# rect table, uv space (origin bottom left)
for k, (x, y, w, h) in rects.items():
    print(f'{k}: new Vector4({x / W:.5f}f, {1 - (y + h) / H:.5f}f, {w / W:.5f}f, {h / H:.5f}f),')
