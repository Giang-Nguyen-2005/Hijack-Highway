# Ember Gearheart mouth rig (run in Blender after ember_hands.py, which rebuilds the mesh from its backup).
# The Meshy face has the mouth painted on one closed edge chain. This script:
#   1. rips that chain open between the two corners (the lower lip gets its own copies of the vertices),
#   2. tucks a small mouth bag behind the slit: upper teeth (white), a dark back wall, a dark-red floor;
#      at rest the bag is flat behind the closed lips, so nothing shows until the jaw opens,
#   3. adds three bones under Head: EmberJaw (pivot under the ears, rotates the chin and lower lip down) and
#      EmberMouth_L / EmberMouth_R, pivoting 3 cm inside the cheek with their tails on the corners (swung for smiles),
#   4. weights the chin and lower lip to EmberJaw (fading out towards the cheeks, the corners and the neck)
#      and a small disc around each corner to its corner bone.
# Unity keeps the three bones as extra transforms of the Humanoid avatar, like EmberGoggles and the pigtails.
# Re-running only redoes the bones and the weights: the rip and the bag are made once per mesh build.
import bpy, bmesh, math
from mathutils import Vector

ARM = bpy.data.objects['Ember_Armature']
MESH = bpy.data.objects['Ember_LowPoly']
P = 'mixamorig:'
HEAD = P + 'Head'
JAW, CORNER_L, CORNER_R = 'EmberJaw', 'EmberMouth_L', 'EmberMouth_R'
# the painted mouth line, her right corner to her left corner (+x is her left)
CHAIN = [(-0.011, -0.077, 1.426), (-0.005, -0.082, 1.428), (0.002, -0.086, 1.429), (0.008, -0.087, 1.427),
         (0.016, -0.088, 1.429), (0.023, -0.085, 1.428), (0.031, -0.082, 1.426)]
JAW_PIVOT = Vector((0.010, -0.005, 1.452))
JAW_TIP = Vector((0.010, -0.080, 1.400))
MID_X = 0.010
# corner bones pivot inside the cheek and point at the corner: clips key rotations only, so a smile is a small
# swing of that bone (up and out) rather than a translation
CORNER_BACK = Vector((0.0, 0.03, 0.0))
BAG_DEPTH = 0.011
MARK = 'EmberMouthBag'          # face-map-like marker: a vertex group holding the bag, so re-runs skip the rip


def _chain_verts(bm):
    out = []
    for c in CHAIN:
        c = Vector(c)
        v = min(bm.verts, key=lambda v: (v.co - c).length)
        assert (v.co - c).length < 0.002, ('mouth vertex not found', c, v.co)
        out.append(v)
    return out


def _line_z(x):
    pts = [Vector(c) for c in CHAIN]
    if x <= pts[0].x:
        return pts[0].z
    for a, b in zip(pts, pts[1:]):
        if x <= b.x:
            t = (x - a.x) / (b.x - a.x)
            return a.z + (b.z - a.z) * t
    return pts[-1].z


def _colour_uv(me, test):
    uvl = me.uv_layers['UV_Bake'].data
    img = bpy.data.images['Color_Baked']
    W = img.size[0]; px = img.pixels[:]
    best = None
    for p in me.polygons:
        uv = sum((uvl[i].uv for i in p.loop_indices), Vector((0, 0))) / len(p.loop_indices)
        x = int(uv.x * (W - 1)); y = int(uv.y * (W - 1)); i = (y * W + x) * 4
        c = Vector(px[i:i + 3])
        s = test(c)
        if s is not None and (best is None or s < best[0]):
            best = (s, uv.copy())
    return best[1]


def rip_and_bag():
    me = MESH.data
    if MESH.vertex_groups.get(MARK):
        return 'already ripped'
    white = _colour_uv(me, lambda c: (3 - c.x - c.y - c.z) if min(c) > 0.8 and max(c) - min(c) < 0.08 else None)
    dark = _colour_uv(me, lambda c: c.length if c.x > c.z and c.length < 0.12 else None)
    floor = _colour_uv(me, lambda c: abs(c.x - 0.35) + c.y + c.z if c.x > 2.5 * c.y and c.x > 0.2 and c.x < 0.5 else None)
    bm = bmesh.new(); bm.from_mesh(me)
    dl = bm.verts.layers.deform.verify()
    uvb = bm.loops.layers.uv['UV_Bake']; uvm = bm.loops.layers.uv['UVMap_Meshy']
    bm.verts.ensure_lookup_table()
    U = _chain_verts(bm)
    inner = U[1:-1]
    # faces under the line that touch an inner chain vertex move onto the lower copies
    lower = {}
    for v in inner:
        for f in v.link_faces:
            c = f.calc_center_median()
            if c.z < _line_z(c.x) - 0.0003:
                lower[f.index] = f
    dup = {}
    for v in inner:
        n = bm.verts.new(v.co)
        n[dl].clear()
        for k, w in v[dl].items():
            n[dl][k] = w
        dup[v] = n
    for f in list(lower.values()):
        vs = [dup.get(v, v) for v in f.verts]
        data = [(l[uvb].uv.copy(), l[uvm].uv.copy()) for l in f.loops]
        mat, smooth = f.material_index, f.smooth
        bm.faces.remove(f)
        nf = bm.faces.new(vs)
        nf.material_index, nf.smooth = mat, smooth
        for l, (a, b) in zip(nf.loops, data):
            l[uvb].uv = a; l[uvm].uv = b
    L = [U[0]] + [dup[v] for v in inner] + [U[-1]]
    # the bag: upper band (teeth), back wall, lower band (floor)
    n = len(U)
    def depth(i):
        t = min(i, n - 1 - i) / ((n - 1) / 2)
        return BAG_DEPTH * (0.35 + 0.65 * math.sin(t * math.pi / 2))
    UI, LI = [], []
    for i in range(n):
        d = depth(i)
        UI.append(bm.verts.new(U[i].co + Vector((0, d, -0.0004))))
        LI.append(bm.verts.new(L[i].co + Vector((0, d * 0.9, -0.0010))))
    made = []
    def quad(vs, uv, inward):
        f = bm.faces.new(vs)
        f.material_index = 0; f.smooth = False
        for l in f.loops:
            l[uvb].uv = uv; l[uvm].uv = uv
        f.normal_update()
        if f.normal.dot(inward) < 0:
            f.normal_flip()
        made.append(f)
    for i in range(n - 1):
        quad((U[i], U[i + 1], UI[i + 1], UI[i]), white, Vector((0, -0.3, -1)))
        quad((UI[i], UI[i + 1], LI[i + 1], LI[i]), dark, Vector((0, -1, 0)))
        quad((LI[i], LI[i + 1], L[i + 1], L[i]), floor, Vector((0, -0.3, 1)))
    head_i = MESH.vertex_groups[HEAD].index
    for v in UI + LI:
        v[dl][head_i] = 1.0
    bm.verts.index_update()
    lower_ids = {v.index for v in L[1:-1]} | {v.index for v in LI[1:-1]}
    bag_ids = {v.index for v in UI + LI}
    bm.normal_update()
    bm.to_mesh(me); bm.free(); me.update()
    g = MESH.vertex_groups.new(name=MARK)
    g.add(list(bag_ids), 1.0, 'REPLACE')
    lw = MESH.vertex_groups.get('EmberLowerLip') or MESH.vertex_groups.new(name='EmberLowerLip')
    lw.add(list(lower_ids), 1.0, 'REPLACE')
    return dict(lower_faces=len(lower), bag_faces=len(made), uv=dict(white=tuple(white), dark=tuple(dark), floor=tuple(floor)))


def add_bones():
    vl = bpy.context.view_layer
    prev = vl.objects.active
    if bpy.context.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    ARM.hide_set(False)
    vl.objects.active = ARM
    bpy.ops.object.mode_set(mode='EDIT')
    eb = ARM.data.edit_bones
    for name, h, t in ((JAW, JAW_PIVOT, JAW_TIP),
                       (CORNER_L, Vector(CHAIN[-1]) + CORNER_BACK, Vector(CHAIN[-1])),
                       (CORNER_R, Vector(CHAIN[0]) + CORNER_BACK, Vector(CHAIN[0]))):
        b = eb.get(name) or eb.new(name)
        b.head, b.tail, b.roll = h, t, 0
        b.parent = eb[HEAD]; b.use_connect = False; b.use_deform = True
    bpy.ops.object.mode_set(mode='OBJECT')
    vl.objects.active = prev


def _ss(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def mouth_weights():
    me = MESH.data
    for n in (JAW, CORNER_L, CORNER_R):          # earlier weights go back to Head
        g = MESH.vertex_groups.get(n)
        if g:
            for v in me.vertices:
                for e in v.groups:
                    if e.group == g.index and e.weight > 0:
                        MESH.vertex_groups[HEAD].add([v.index], e.weight, 'ADD')
            MESH.vertex_groups.remove(g)
    gi = {g.name: g.index for g in MESH.vertex_groups}
    head_i = gi[HEAD]
    lower_i, bag_i = gi.get('EmberLowerLip'), gi.get(MARK)
    cl, cr = Vector(CHAIN[-1]), Vector(CHAIN[0])
    out = {}
    for v in me.vertices:
        gw = {g.group: g.weight for g in v.groups}
        if gw.get(head_i, 0) < 0.5:
            continue
        co = v.co
        if co.y > -0.02 or not (1.355 < co.z < 1.47) or abs(co.x - MID_X) > 0.07:
            continue
        is_lower = lower_i in gw
        is_bag = bag_i in gw
        below = is_lower or (not is_bag and co.z < _line_z(co.x) - 0.0003 and abs(co.x - MID_X) < 0.06)
        j = 0.0
        if below:
            j = (1 - _ss((abs(co.x - MID_X) - 0.030) / 0.030)) \
                * _ss((-0.025 - co.y) / 0.03) \
                * _ss((co.z - 1.365) / 0.02)
            dc = min((co - cl).length, (co - cr).length)
            j *= 0.25 + 0.75 * _ss(dc / 0.012)
        if is_bag and is_lower:
            j = 1.0
        cL = 1 - _ss((co - cl).length / 0.016)
        cR = 1 - _ss((co - cr).length / 0.016)
        if is_bag:
            cL *= 0.5; cR *= 0.5
        if j <= 0 and cL <= 0 and cR <= 0:
            continue
        out[v.index] = (j, cL, cR)
    gj, gl, gr = (MESH.vertex_groups.new(name=n) for n in (JAW, CORNER_L, CORNER_R))
    names = {g.index: g.name for g in MESH.vertex_groups}
    skip = {gj.index, gl.index, gr.index, gi.get('EmberLowerLip'), gi.get(MARK)}
    for vi, (j, cL, cR) in out.items():
        c = min(1.0, cL + cR)
        keep = (1 - c) * (1 - j)
        for e in me.vertices[vi].groups:
            if e.group not in skip:
                MESH.vertex_groups[names[e.group]].add([vi], e.weight * keep, 'REPLACE')
        if j > 0:
            gj.add([vi], (1 - c) * j, 'REPLACE')
        if cL > 0:
            gl.add([vi], cL, 'REPLACE')
        if cR > 0:
            gr.add([vi], cR, 'REPLACE')
    return dict(weighted=len(out), jaw_full=sum(1 for t in out.values() if t[0] > 0.99))


def run():
    r = rip_and_bag()
    add_bones()
    w = mouth_weights()
    return r, w
