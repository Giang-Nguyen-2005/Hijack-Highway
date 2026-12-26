"""Cars that belong to one map, in the style of the Rgsdev pack (CC0): large flat faces, one colour per part, the pack's own wheels
and material names, so Unity gives them the same materials (Rgs_*.mat). Units of the pack: x right, front to -y, z up, a car is 5 long
and is drawn at .78 in the game. The body is one object named after the car, every wheel its own with the origin in its hub.

blender -b --factory-startup -P Tools/Blender/map_cars.py -- <out folder> [Name,Name] [fbx] [views]
"fbx" writes <Name>.fbx, "views" a picture of each car from the front and from the camera of a run.
"""
import bpy, bmesh, math, sys, random
from pathlib import Path
from mathutils import Vector as V, Matrix as M
ARGS = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else ['.']
OUT = Path(ARGS[0]).resolve(); OUT.mkdir(parents=True, exist_ok=True)
PACK = str(Path(__file__).resolve().parents[2] / 'Assets/Art/Models/Vehicles/Rgsdev_LowPoly') + '/'
COLORS = {'body beige': 'FBECB5', 'body black': '030000', 'body blue': '013DBC', 'body dark blue': '000E4E', 'body dark green': '005926', 'body dark grey': '576078',
    'body dark purple': '3A0E19', 'body dark yellow': 'DB8F14', 'body grey': 'A1AFC8', 'body light blue': '058AD1', 'body light yellow': 'FFFD30', 'body red': 'C6261C',
    'body white': 'FFF9FF', 'body yellow': 'FFCE3D', 'headlights': 'D4CFE6', 'rear lights': '9A0620', 'tires': '030000', 'wheels': 'D4CFE6', 'windows': '365C82'}
RED, WHITE, BLACK, BEIGE, NAVY, YELLOW, ACID, OCHRE, GREY, DARK, GREEN, BROWN, SKY = ('body ' + n for n in
    ('red', 'white', 'black', 'beige', 'dark blue', 'yellow', 'light yellow', 'dark yellow', 'grey', 'dark grey', 'dark green', 'dark purple', 'light blue'))
GLASS, LAMP, STOP, TYRE, RIM = 'windows', 'headlights', 'rear lights', 'tires', 'wheels'


def lin(h): return tuple(((int(h[i:i + 2], 16) / 255 + .055) / 1.055) ** 2.4 for i in (0, 2, 4)) + (1,)


def material(name):
    m = bpy.data.materials.get(name)
    if m: return m
    m = bpy.data.materials.new(name); m.use_nodes = True; p = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    p.inputs['Base Color'].default_value = m.diffuse_color = lin(COLORS[name]); p.inputs['Roughness'].default_value = .22 if name == GLASS else .55; m.use_backface_culling = True; return m


class Car:
    def __init__(s, name): s.name, s.faces, s.wheels = name, [], []

    def add(s, bm, mat, at=None):
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        if at: bm.transform(at)
        for f in bm.faces: s.faces.append(([v.co.copy() for v in f.verts], mat))
        bm.free()

    def solid(s, points, faces, mat):
        bm = bmesh.new(); v = [bm.verts.new(p) for p in points]
        for f in faces: bm.faces.new([v[i] for i in f])
        s.add(bm, mat)

    def side(s, outline, wide, mat, both=True):
        """A part drawn from the side: outline in (y, z). wide(y, z) is its half width, or (inner, outer) x for a part of one side."""
        one = callable(wide); n = len(outline)
        spans = [lambda y, z: (-wide(y, z), wide(y, z))] if one else [lambda y, z: wide] + ([lambda y, z: (-wide[0], -wide[1])] if both else [])
        for sp in spans:
            a = [(sp(y, z)[0], y, z) for y, z in outline]; b = [(sp(y, z)[1], y, z) for y, z in outline]
            s.solid(a + b, [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)], mat)

    def across(s, outline, y0, y1, mat):
        """A part drawn from the front: outline in (x, z), pulled from y0 to y1."""
        n = len(outline); s.solid([(x, y0, z) for x, z in outline] + [(x, y1, z) for x, z in outline],
            [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)], mat)

    def box(s, x, y, z, mat, both=False):
        p = [(a, b, c) for c in z for b in y for a in x]; s.solid(p, [(0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)], mat)
        if both: s.box((-x[1], -x[0]), y, z, mat)

    def plate(s, points, mat, lift=.015, out=None, both=False):
        """A flat patch just above a face: glass, lamps, a number plate. out tells which side is up."""
        p = [V(q) for q in points]; n = (p[1] - p[0]).cross(p[2] - p[0]).normalized(); out = V(out)
        if n.dot(out) < 0: p.reverse(); n = -n
        s.faces.append(([q + n * lift for q in p], mat))
        if both: s.plate([(-x, y, z) for x, y, z in points], mat, lift, (-out.x, out.y, out.z))

    def bar(s, a, b, r, mat, n=4, both=False, r2=None):
        a, b = V(a), V(b); ax = (b - a).normalized(); u = ax.cross(V((0, 0, 1)) if abs(ax.z) < .95 else V((0, 1, 0))).normalized(); w = ax.cross(u); q = [math.tau * (i + .5) / n for i in range(n)]
        s.solid([a + (u * math.cos(t) + w * math.sin(t)) * r for t in q] + [b + (u * math.cos(t) + w * math.sin(t)) * (r2 or r) for t in q],
            [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)], mat)
        if both: s.bar((-a.x, a.y, a.z), (-b.x, b.y, b.z), r, mat, n, False, r2)

    def turned(s, profile, at, mat, n=10):
        """Turned about the vertical: profile in (radius, z)."""
        bm = bmesh.new(); rings = [[bm.verts.new((at[0] + r * math.cos(math.tau * (i + .5) / n), at[1] + r * math.sin(math.tau * (i + .5) / n), at[2] + z)) for i in range(n)] for r, z in profile]
        for p, q in zip(rings, rings[1:]):
            for i in range(n): bm.faces.new((p[i], p[(i + 1) % n], q[(i + 1) % n], q[i]))
        bm.faces.new(rings[0]); bm.faces.new(rings[-1]); s.add(bm, mat)

    def wheel(s, where, at, radius, width=None, kind='Van', tilt=None): s.wheels.append((where, at, radius, width, kind, tilt))

    def four(s, x, front, rear, r, r2=None, width=None, kind='Van'):
        for a, y, q in (('front', front, r), ('rear', rear, r2 or r)):
            for b, g in (('left', 1), ('right', -1)): s.wheel(f'{a} {b}', (g * x, y, q), q, width, kind)

    def build(s):
        root = bpy.data.collections.new(s.name); bpy.context.scene.collection.children.link(root)
        me = bpy.data.meshes.new(s.name); names = []; vs = []; fs = []
        for p, m in s.faces:
            if m not in names: names.append(m)
            fs.append(tuple(range(len(vs), len(vs) + len(p)))); vs += [tuple(q) for q in p]
        me.from_pydata(vs, [], fs)
        for m in names: me.materials.append(material(m))
        for f, (_, m) in zip(me.polygons, s.faces): f.material_index = names.index(m)
        bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4]); bm.to_mesh(me); bm.free()
        body = bpy.data.objects.new(s.name, me); root.objects.link(body); s.objects = [body]
        for where, at, r, width, kind, tilt in s.wheels:
            o = tyre(kind, 'right' in where, r, width)
            if where == 'spare':
                turn = M.Translation(at) @ (M.Rotation(tilt[2], 4, 'Z') if tilt else M.Identity(4)); base = len(me.materials); bm = bmesh.new(); bm.from_mesh(me)
                more = o.data; more.transform(turn); n = len(bm.faces); bm.from_mesh(more); bm.faces.ensure_lookup_table()
                for f in bm.faces[n:]: f.material_index += base
                bm.to_mesh(me); bm.free()
                for m in more.materials: me.materials.append(m)
                bpy.data.objects.remove(o); continue
            o.name = f'{s.name} wheel {where}'; o.data.name = o.name; root.objects.link(o); o.location = at; s.objects.append(o)
            if tilt: o.rotation_euler = tilt
        return s.objects


STORE = {}
def tyre(kind, right, radius, width):
    """A wheel of the pack, scaled to a radius and a width, origin in the hub."""
    if kind not in STORE:
        old = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=f'{PACK}{kind}/{kind}.fbx'); new = [o for o in bpy.data.objects if o not in old]; STORE[kind] = {}
        for o in new:
            for side in ('left', 'right'):
                if o.name.split('.')[0].endswith('wheel front ' + side):
                    me = o.data.copy(); me.transform(o.matrix_world); p = [v.co for v in me.vertices]
                    c = V([(min(q[i] for q in p) + max(q[i] for q in p)) / 2 for i in range(3)]); me.transform(M.Translation(-c)); STORE[kind][side] = me
        for o in new: bpy.data.objects.remove(o)
    me = STORE[kind]['right' if right else 'left'].copy(); p = [v.co for v in me.vertices]; r = max(abs(q.z) for q in p); w = 2 * max(abs(q.x) for q in p); k = radius / r
    me.transform(M.Diagonal((width / w if width else k, k, k, 1)))
    for i, m in enumerate(me.materials): me.materials[i] = material(m.name.split('.')[0])
    return bpy.data.objects.new('wheel', me)


def arch(y, r, z0, n=5, z=None):
    """Points of a wheel cut-out in the lower edge at z0, from front to rear."""
    z = z or .40; a0 = math.asin(max(-1, min(1, (z0 - z) / r))); return [(y - r * math.cos(t), z + r * math.sin(t)) for t in [a0 + (math.pi - 2 * a0) * i / (n - 1) for i in range(n)]]


def mix(a, b, t): return a + (b - a) * max(0, min(1, t))


def ramen_truck():
    """Blossom Street: a small noodle stall on wheels. A bowl on the cab, a tiled roof, curtains and lanterns at the back."""
    c = Car('Ramen Truck'); hw = lambda y, z: 1.16 if z < 1.22 else mix(1.16, 1.0, (z - 1.22) / .85)
    c.side([(-2.32, .42), (-2.40, .62), (-2.40, 1.02), (-2.30, 1.22), (-1.95, 2.04), (-1.72, 2.08), (-.86, 2.08), (-.86, .42)] + arch(-1.55, .53, .42)[::-1], hw, RED)
    c.plate([(-1.02, -2.27, 1.29), (1.02, -2.27, 1.29), (.90, -1.985, 1.957), (-.90, -1.985, 1.957)], GLASS, out=(0, -1, .4))
    c.plate([(hw(0, 1.3), -2.06, 1.30), (hw(0, 1.3), -1.12, 1.30), (hw(0, 1.94), -1.12, 1.94), (hw(0, 1.94), -1.80, 1.94)], GLASS, out=(1, 0, 0), both=True)
    c.plate([(-1.165, -2.40, .82), (1.165, -2.40, .82), (1.165, -2.40, 1.0), (-1.165, -2.40, 1.0)], WHITE, out=(0, -1, 0))
    for x in (-.80, .80): c.plate([(x + .20 * math.cos(math.tau * i / 8 + .39), -2.42, .80 + .20 * math.sin(math.tau * i / 8 + .39)) for i in range(8)], LAMP, out=(0, -1, 0))
    c.plate([(-.27, -2.39, .52), (.27, -2.39, .52), (.27, -2.40, .66), (-.27, -2.40, .66)], WHITE, .02, (0, -1, 0)); c.box((-1.18, 1.18), (-2.44, -2.28), (.36, .50), BLACK)
    for g in (-1, 1): c.box(tuple(sorted((g * 1.18, g * 1.40))), (-2.10, -2.02), (1.30, 1.62), RED)
    # floor and stall
    c.side([(-.86, .50), (-.86, .78), (2.42, .78), (2.42, .50)] + arch(1.55, .53, .50)[::-1], lambda y, z: 1.10, BLACK)
    c.box((-1.24, 1.24), (-.80, 2.40), (.78, 1.28), BEIGE); c.box((-1.16, 1.16), (-.72, 2.02), (1.28, 2.20), BLACK)
    for y in (-.80, .74, 2.28): c.box((1.12, 1.24), (y, y + .12), (1.28, 2.20), BROWN, both=True)
    c.box((-1.24, 1.24), (-.80, -.70), (1.28, 2.20), BEIGE)
    c.box((-1.34, 1.34), (2.36, 2.66), (1.24, 1.32), OCHRE); c.box((1.20, 1.44), (-.70, 2.30), (1.24, 1.32), OCHRE, both=True)
    for x in (-.66, 0, .66): c.turned([(.10, 0), (.17, .13), (.17, .15)], (x, 2.52, 1.32), WHITE if x else RED, 8)      # bowls on the counter
    # curtains: at the back and on both sides, every cloth a little apart
    for i in range(4):
        x = -1.08 + i * .55; c.box((x, x + .50), (2.40, 2.44), (1.72, 2.16), RED); c.plate([(x + .15, 2.44, 1.84), (x + .35, 2.44, 1.84), (x + .35, 2.44, 2.02), (x + .15, 2.44, 2.02)], WHITE, .01, (0, 1, 0))
    for i in range(5):
        y = -.60 + i * .56; c.box((1.26, 1.30), (y, y + .50), (1.76, 2.16), RED, both=True); c.plate([(1.30, y + .15, 1.86), (1.30, y + .35, 1.86), (1.30, y + .35, 2.03), (1.30, y + .15, 2.03)], WHITE, .01, (1, 0, 0), both=True)
    # tiled roof with raised eaves and a flat ridge to stand on
    roof = [(1.72, 2.26), (1.30, 2.36), (.86, 2.60), (.58, 2.80)]; low = [(x - (.02 if i == 0 else 0), z - .13) for i, (x, z) in enumerate(roof)]
    c.across([(-x, z) for x, z in roof] + roof[::-1] + low + [(-x, z) for x, z in low[::-1]], -.98, 2.74, NAVY)
    for i in range(7):
        y = -.92 + i * .585
        for (x0, z0), (x1, z1) in zip(roof, roof[1:]): c.bar((x0, y, z0 + .02), (x1, y, z1 + .02), .055, SKY, 4, both=True)
    c.box((-.60, .60), (-1.02, 2.78), (2.78, 2.86), NAVY); c.box((.50, .62), (-1.02, 2.78), (2.80, 2.93), SKY, both=True)
    for i in range(7): c.box((-.50, .50), (-.965 + i * .585, -.875 + i * .585), (2.84, 2.885), SKY)
    for y in (-1.0, 2.70): c.box((-.66, .66), (y, y + .10), (2.74, 2.98), NAVY)
    for x in (-1.42, 1.42):                                                                                              # lanterns
        c.bar((x, 2.56, 2.16), (x, 2.56, 2.08), .03, BLACK); c.turned([(.12, 0), (.12, .06)], (x, 2.56, 2.04), BLACK, 8); c.turned([(.12, 0), (.24, .10), (.24, .34), (.12, .44)], (x, 2.56, 1.60), RED, 8)
        c.turned([(.245, .17), (.245, .26)], (x, 2.56, 1.60), WHITE, 8); c.turned([(.12, 0), (.12, .06)], (x, 2.56, 1.55), BLACK, 8)
    # the bowl on the cab
    b = (0, -1.42, 2.08); c.turned([(.34, 0), (.34, .08), (.62, .34), (.76, .62)], b, WHITE, 12); c.turned([(.715, .47), (.775, .58)], b, RED, 12); c.turned([(.70, .55), (.70, .585)], b, ACID, 12)
    c.turned([(.24, .58), (.17, .72)], (.24, -1.62, 2.08), YELLOW, 8); c.turned([(.24, .58), (.20, .66)], (-.28, -1.30, 2.08), WHITE, 8); c.turned([(.10, .65), (.08, .69)], (-.28, -1.30, 2.08), OCHRE, 6)
    c.solid([(-.50, -1.75, 2.62), (-.10, -1.95, 2.62), (-.10, -1.97, 3.06), (-.50, -1.77, 3.06), (-.48, -1.71, 2.62), (-.08, -1.91, 2.62), (-.08, -1.93, 3.06), (-.48, -1.73, 3.06)], [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)], GREEN)
    for d in (0, .14): c.bar((.10 + d, -1.10, 2.66), (.98 + d * .7, -1.22 + d, 3.10), .035, BROWN)
    # tail
    c.box((-1.16, 1.16), (2.40, 2.50), (.44, .60), BLACK); c.plate([(-.27, 2.40, .84), (.27, 2.40, .84), (.27, 2.40, 1.0), (-.27, 2.40, 1.0)], WHITE, .02, (0, 1, 0))
    c.plate([(.82, 2.40, .84), (1.18, 2.40, .84), (1.18, 2.40, 1.06), (.82, 2.40, 1.06)], STOP, .02, (0, 1, 0), both=True)
    c.four(.96, -1.55, 1.55, .41); return c


def snowcat():
    """Snow Pass: a tracked snow groomer with a blade in front."""
    c = Car('Snowcat'); belt = [(-2.10, .62), (-1.86, .20), (-1.50, 0), (1.55, 0), (1.95, .18), (2.24, .66), (2.12, .98), (1.80, 1.14), (-1.70, 1.02), (-2.02, .90)]
    c.side(belt, (.86, 1.58), TYRE)
    n = len(belt); total = sum((V(belt[i]) - V(belt[(i + 1) % n])).length for i in range(n)); step = total / 30; d = 0; k = 0
    for i in range(n):                                                                                                    # cleats around the belt
        a, b = V(belt[i]), V(belt[(i + 1) % n]); ln = (b - a).length; t = (b - a) / ln; o = V((t.y, -t.x))
        while d < ln:
            m = a + t * d; q = [m - t * .07, m + t * .07, m + t * .05 + o * .07, m - t * .05 + o * .07]; c.side([tuple(v) for v in q], (.84, 1.60), DARK); d += step
        d -= ln
    for a, y, z in (('front', -1.72, .56), ('rear', 1.86, .66)):
        for b, g in (('left', 1), ('right', -1)): c.wheel(f'{a} {b}', (g * 1.56, y, z), .33, .22)
    for y, r, z in ((-.98, .34, .40), (-.18, .34, .40), (.62, .34, .40), (1.34, .34, .40)):
        c.bar((1.50, y, z), (1.63, y, z), r, RIM, 10, both=True); c.bar((1.62, y, z), (1.66, y, z), r * .42, DARK, 8, both=True)
    c.side([(-1.95, .55), (-2.08, .95), (-2.02, 1.26), (2.20, 1.26), (2.24, .60), (1.9, .40), (-1.7, .40)], lambda y, z: .88, BLACK)
    c.box((.80, 1.64), (-1.90, 2.16), (1.16, 1.28), RED, both=True)                                                       # guards over the tracks
    hw = lambda y, z: 1.18 if z < 1.72 else mix(1.18, 1.0, (z - 1.72) / 1.0)
    c.side([(-2.06, 1.18), (-2.10, 1.48), (-1.92, 1.72), (-1.42, 2.66), (-1.24, 2.72), (.36, 2.72), (.52, 2.60), (.62, 1.72), (.62, 1.18)], hw, RED)
    c.plate([(-1.02, -1.89, 1.78), (1.02, -1.89, 1.78), (.88, -1.46, 2.585), (-.88, -1.46, 2.585)], GLASS, out=(0, -1, .5))
    for y0, y1, top in ((-1.66, -.62, -1.30), (-.48, .44, -.48)):
        c.plate([(hw(0, 1.80), y0, 1.80), (hw(0, 1.80), y1, 1.80), (hw(0, 2.56), y1 - (.04 if y1 > 0 else 0), 2.56), (hw(0, 2.56), top, 2.56)], GLASS, out=(1, 0, .1), both=True)
    c.plate([(-.86, .60, 1.86), (.86, .60, 1.86), (.80, .535, 2.52), (-.80, .535, 2.52)], GLASS, .03, (0, 1, 0))
    c.plate([(1.18, -.62, 1.30), (1.18, -.48, 1.30), (1.18, -.48, 1.70), (1.18, -.62, 1.70)], WHITE, out=(1, 0, 0), both=True); c.plate([(1.18, -1.95, 1.44), (1.18, .62, 1.44), (1.18, .62, 1.58), (1.18, -2.02, 1.58)], WHITE, out=(1, 0, 0), both=True)
    c.plate([(.62, -2.09, 1.30), (1.06, -2.09, 1.30), (1.06, -2.10, 1.48), (.62, -2.10, 1.48)], LAMP, .02, (0, -1, 0), both=True); c.plate([(-.48, -2.08, 1.26), (.48, -2.08, 1.26), (.48, -2.10, 1.46), (-.48, -2.10, 1.46)], BLACK, .02, (0, -1, 0))
    # engine deck, snow on it, exhaust
    c.side([(.62, 1.26), (.62, 1.80), (1.96, 1.72), (2.20, 1.54), (2.20, 1.26)], lambda y, z: 1.06, RED)
    c.solid([(-.80, .78, 1.78), (.74, .74, 1.78), (.86, 1.40, 1.745), (.60, 1.84, 1.72), (-.66, 1.88, 1.72), (-.90, 1.30, 1.75), (-.42, 1.02, 1.98), (.34, 1.00, 2.02), (.30, 1.50, 1.93), (-.40, 1.52, 1.90)],
        [(0, 1, 7, 6), (1, 2, 8, 7), (2, 3, 8), (3, 4, 9, 8), (4, 5, 9), (5, 0, 6, 9), (6, 7, 8, 9)], WHITE)
    for z in (1.32, 1.41, 1.50): c.box((-.52, .52), (2.19, 2.23), (z, z + .045), BLACK)
    c.bar((.92, .84, 1.26), (.92, .84, 2.44), .085, GREY, 8); c.bar((.92, .84, 2.42), (.92, 1.06, 2.62), .085, GREY, 8)
    c.box((-1.30, 1.30), (2.18, 2.30), (.92, 1.24), YELLOW)
    for i in range(5): x = -1.16 + i * .52; c.plate([(x, 2.30, .92), (x + .22, 2.30, .92), (x + .38, 2.30, 1.24), (x + .16, 2.30, 1.24)], BLACK, .012, (0, 1, 0))
    c.plate([(1.02, 2.30, 1.0), (1.26, 2.30, 1.0), (1.26, 2.30, 1.16), (1.02, 2.30, 1.16)], STOP, .03, (0, 1, 0), both=True)
    # roof: lamps in front, two orange beacons behind
    c.box((-.86, .86), (-1.30, -1.16), (2.72, 2.80), BLACK)
    for x in (-.66, -.22, .22, .66): c.box((x - .16, x + .16), (-1.36, -1.14), (2.78, 3.02), BLACK); c.plate([(x - .13, -1.36, 2.81), (x + .13, -1.36, 2.81), (x + .13, -1.36, 2.99), (x - .13, -1.36, 2.99)], LAMP, .012, (0, -1, 0))
    for x in (-.78, .78): c.turned([(.15, 0), (.15, .05)], (x, .16, 2.72), BLACK, 8); c.turned([(.13, .05), (.13, .20), (.08, .27)], (x, .16, 2.72), OCHRE, 8)
    for g in (1, -1): c.box(tuple(sorted((g * 1.16, g * 1.42))), (-1.62, -1.54), (1.92, 2.34), BLACK)
    # blade
    blade = [(-2.72, .06), (-2.58, .36), (-2.60, .80), (-2.80, 1.16), (-2.90, 1.13), (-2.71, .78), (-2.69, .38), (-2.84, .03)]
    c.side(blade, lambda y, z: 1.86, YELLOW)
    for g in (1, -1):
        for x in (1.30, 1.62): c.side([(y + (.012 if i < 4 else -.012), z) for i, (y, z) in enumerate(blade)], tuple(sorted((g * x, g * (x + .15)))), BLACK, both=False)
    c.bar((.62, -1.95, .62), (.62, -2.62, .52), .09, BLACK, both=True); c.bar((.30, -2.02, 1.02), (.30, -2.62, .86), .06, GREY, both=True)
    c.solid([(-1.55, -2.86, .02), (1.50, -2.86, .02), (1.30, -3.30, .02), (.40, -3.52, .02), (-.70, -3.42, .02), (-1.40, -3.24, .02), (-1.0, -2.80, .66), (-.10, -2.78, .82), (.95, -2.80, .60)],
        [(5, 4, 6), (4, 7, 6), (4, 3, 7), (3, 8, 7), (3, 2, 8), (2, 1, 8), (0, 5, 6), (0, 6, 7, 8, 1), (0, 1, 2, 3, 4, 5)], WHITE)
    return c


def dune_buggy():
    """Red Canyon: tubes, big tyres, an open engine and a spare wheel on the tail."""
    c = Car('Dune Buggy'); hw = lambda y, z: mix(.42, .80, (y + 2.35) / 1.5) * (1 if z > .8 else .86); F, B = -1.62, 1.52
    c.side([(-2.34, .72), (-2.42, .92), (-1.30, 1.30), (-.92, 1.34), (-.86, 1.16), (.92, 1.16), (1.02, 1.42), (1.30, 1.38), (1.36, .66), (1.10, .48), (-1.90, .50)], hw, ACID)
    c.plate([(-.24, -2.20, .985), (.24, -2.20, .985), (.42, -1.34, 1.28), (-.42, -1.34, 1.28)], BLACK, .012, (0, -.3, 1)); c.plate([(-.34, -1.24, 1.305), (.34, -1.24, 1.305), (.34, -.98, 1.332), (-.34, -.98, 1.332)], GREY, .012, (0, 0, 1))
    c.plate([(hw(-1, 1), -.80, .74), (hw(-1, 1) + .0, .86, .74), (hw(-1, 1), .70, 1.04), (hw(-1, 1), -.60, 1.04)], BLACK, .02, (1, 0, 0), both=True)
    for x in (-.38, .38): c.box((x - .27, x + .27), (.02, .56), (1.12, 1.28), RED); c.solid([(x - .27, .50, 1.20), (x + .27, .50, 1.20), (x + .24, .74, 1.98), (x - .24, .74, 1.98), (x - .27, .66, 1.20), (x + .27, .66, 1.20), (x + .24, .86, 1.94), (x - .24, .86, 1.94)], [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)], RED)
    c.bar((.38, -.86, 1.30), (.38, -.44, 1.52), .035, BLACK); c.bar((.38, -.46, 1.51), (.38, -.42, 1.53), .20, BLACK, 8)
    # cage
    r = .062; A0, A1, C1, C0 = (.74, -1.02, 1.30), (.66, -.42, 2.34), (.66, .86, 2.40), (.72, 1.92, 1.30)
    for a, b in ((A0, A1), (A1, C1), (C1, C0), ((.74, .92, 1.16), C1), ((.74, .10, 1.16), (.66, .22, 2.37)), (C0, (.70, 1.30, .74))): c.bar(a, b, r, BLACK, 6, both=True)
    for p in (A0, A1, C1, C0): c.bar((-p[0], p[1], p[2]), p, r, BLACK, 6)
    c.bar((-.72, .92, 1.20), (.66, .87, 2.36), .045, BLACK, 6)
    c.solid([(-.74, -.50, 2.40), (.74, -.50, 2.40), (.74, .92, 2.46), (-.74, .92, 2.46), (-.74, -.50, 2.47), (.74, -.50, 2.47), (.74, .92, 2.53), (-.74, .92, 2.53)], [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], ACID)
    c.plate([(-.20, -.50, 2.47), (.20, -.50, 2.47), (.20, .92, 2.53), (-.20, .92, 2.53)], BLACK, .012, (0, 0, 1))
    c.box((-.70, .70), (-.66, -.52), (2.44, 2.52), BLACK)
    for x in (-.51, -.17, .17, .51): c.box((x - .13, x + .13), (-.72, -.50), (2.50, 2.72), BLACK); c.plate([(x - .10, -.72, 2.53), (x + .10, -.72, 2.53), (x + .10, -.72, 2.69), (x - .10, -.72, 2.69)], LAMP, .012, (0, -1, 0))
    # engine and exhausts
    c.box((-.40, .40), (1.18, 1.86), (.78, 1.32), GREY); c.box((-.58, .58), (1.30, 1.74), (1.22, 1.50), DARK); c.turned([(.24, 0), (.24, .16), (.16, .20)], (0, 1.52, 1.50), RED, 8)
    c.bar((.46, 1.70, .92), (.46, 2.22, .96), .085, GREY, 8, both=True); c.bar((.46, 2.20, .95), (.46, 2.44, 1.22), .10, GREY, 8, both=True); c.plate([(.46 + .07 * math.cos(i * math.tau / 6), 2.44 + .045 * math.sin(i * math.tau / 6), 1.22 + .055 * math.sin(i * math.tau / 6) * -1) for i in range(6)], BLACK, .015, (0, .7, .7), both=True)
    # axles, springs, guards, bumpers
    for y, z, x, w in ((F, .60, .98, .52), (B, .76, 1.02, .66)):
        c.bar((.30, y - .20, .62), (x + .1, y, z), .055, BLACK, 6, both=True); c.bar((.30, y + .24, .62), (x + .1, y, z), .055, BLACK, 6, both=True); c.bar((.56, y + .10, 1.34), (x, y, z + .06), .085, RED, 8, both=True)
    for y, rad_, z, x0, x1 in ((F, .74, .60, 1.02, 1.56), (B, .92, .76, 1.04, 1.76)):
        q = [(y + rad_ * math.cos(t), z + rad_ * math.sin(t)) for t in [math.radians(a) for a in (150, 115, 80, 45)]]; c.side(q + [(a + (y - a) * .07, b + (z - b) * .07) for a, b in q[::-1]], (x0, x1), ACID)
        c.bar((.70, y, 1.22), (x0 + .05, y, z + rad_ - .04), .04, BLACK, 6, both=True)
    c.bar((-.86, -2.62, .84), (.86, -2.62, .84), .07, BLACK, 6); c.bar((.40, -2.30, .84), (.52, -2.62, .84), .055, BLACK, 6, both=True); c.bar((.40, -2.24, .98), (.52, -2.62, 1.18), .05, BLACK, 6, both=True); c.bar((-.52, -2.62, 1.18), (.52, -2.62, 1.18), .055, BLACK, 6)
    for x in (-.30, .30): c.bar((x, -2.44, 1.16), (x, -2.60, 1.16), .17, BLACK, 8); c.plate([(x + .14 * math.cos(i * math.tau / 8), -2.60, 1.16 + .14 * math.sin(i * math.tau / 8)) for i in range(8)], LAMP, .012, (0, -1, 0))
    c.bar((-.72, 2.02, 1.30), (.72, 2.02, 1.30), .05, BLACK, 6); c.box((.56, .82), (1.94, 2.02), (1.36, 1.54), STOP, both=True)
    c.bar((-.66, .92, 2.40), (-.76, 1.20, 3.22), .022, BLACK, 4); c.solid([(-.76, 1.20, 3.21), (-.725, 1.10, 2.89), (-.765, 1.72, 3.13), (-.74, 1.21, 3.21), (-.705, 1.11, 2.89), (-.745, 1.73, 3.13)], [(0, 1, 2), (5, 4, 3), (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0)], RED)
    c.four(1.28, F, B, .60, .76, None, 'Monster Truck')
    c.bar((.70, 1.72, 1.50), (.10, 2.06, 1.72), .045, BLACK, 6, both=True); c.bar((.40, 1.98, 1.30), (.08, 2.08, 1.70), .045, BLACK, 6, both=True); c.box((-.16, .16), (2.00, 2.12), (1.58, 1.86), BLACK)
    c.wheel('spare', (0, 2.18, 1.72), .50, .34, 'Van', (0, 0, math.pi / 2)); return c


CARS = {'Ramen Truck': ramen_truck, 'Snowcat': snowcat, 'Dune Buggy': dune_buggy}


def stage(w, h, scale):
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_EEVEE_NEXT'; sc.eevee.taa_render_samples = 24; sc.view_settings.view_transform = 'Standard'; sc.render.resolution_x, sc.render.resolution_y = w, h
    sc.world = bpy.data.worlds.new('W'); sc.world.use_nodes = True; b = sc.world.node_tree.nodes['Background']; b.inputs[0].default_value = (.60, .72, .92, 1); b.inputs[1].default_value = .75
    s = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN')); s.data.energy = 3.4; s.data.angle = .02; s.rotation_euler = (.75, .35, .4); sc.collection.objects.link(s)
    bpy.ops.mesh.primitive_plane_add(size=400); g = bpy.data.materials.new('Road'); g.use_nodes = True; p = next(n for n in g.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'); p.inputs['Base Color'].default_value = (.16, .20, .29, 1); p.inputs['Roughness'].default_value = 1; bpy.context.object.data.materials.append(g)
    c = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); sc.collection.objects.link(c); sc.camera = c; c.data.type = 'ORTHO'; c.data.ortho_scale = scale; c.data.clip_end = 300; return c


def aim(cam, at, direction): v = V(direction).normalized(); cam.location = V(at) + v * 60; cam.rotation_euler = (-v).to_track_quat('-Z', 'Y').to_euler()


if __name__ == '__main__':
    bpy.ops.wm.read_factory_settings(use_empty=True); names = [n for n in (ARGS[1].split(',') if len(ARGS) > 1 and ARGS[1] else CARS)]; made = {}
    for n in names:
        made[n] = CARS[n]().build(); t = sum(len(p.vertices) - 2 for o in made[n] for p in o.data.polygons); q = [o.matrix_world @ v.co for o in made[n] for v in o.data.vertices]; bpy.context.view_layer.update()
        q = [o.matrix_world @ v.co for o in made[n] for v in o.data.vertices]; print('CAR', n, t, 'tris', [round(max(p[i] for p in q) - min(p[i] for p in q), 2) for i in range(3)], len(made[n][0].data.materials), 'colours')
    if 'fbx' in ARGS:
        for n in names:
            for o in bpy.context.view_layer.objects: o.select_set(o in made[n])
            bpy.context.view_layer.objects.active = made[n][0]; bpy.ops.export_scene.fbx(filepath=str(OUT / f'{n}.fbx'), use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', bake_anim=False)
    if 'views' in ARGS:
        cam = stage(760, 620, 7.4)
        for n in names:
            for k in names:
                for o in made[k]: o.hide_render = k != n
            for tag, d in (('front', (-.75, -1, .55)), ('back', (.35, 1, .85))): aim(cam, (0, 0, 1.25), d); bpy.context.scene.render.filepath = str(OUT / f'{n}_{tag}.png'); bpy.ops.render.render(write_still=True)
