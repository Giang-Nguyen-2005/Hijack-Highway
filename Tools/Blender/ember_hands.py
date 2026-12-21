# Rebuilds Ember's hands as clean low-poly geometry that bends well on the existing Mixamo finger bones
# (run in Blender on Ember_LowPoly after ember_bake.py / ember_goggles.py).
# The Meshy hands had 1-4 vertices per finger bone, so fingers collapsed when they curled. Each new hand is:
#   palm: an 8-sided loft from inside the cuff to the knuckles (Hand bone),
#   fingers: tapered 6-sided tubes along each finger chain with a pair of rings around every joint
#            (weighted 75/25 and 25/75 between the two bones) so a curl folds cleanly instead of pinching,
#   right hand: fingerless glove (palm and first finger segment glove-dark) and the burgundy pad on its back.
# Colours come from Color_Baked.png by pointing every UV of a new face at a pixel of the right colour, so the
# baked texture and Ember_Mask.png need no change. The original mesh data is kept as Ember_LowPoly_preHands.
# Re-running rebuilds from that copy.
import bpy, bmesh, math
from mathutils import Vector, Matrix

OBJ, ARM_NAME, P = 'Ember_LowPoly', 'Ember_Armature', 'mixamorig:'
BACKUP = 'Ember_LowPoly_preHands'
CUT = 0.004            # old hand faces further than this past the wrist (along the hand) are removed
PALM_START = -0.006    # the new palm starts just inside the cuff so the seam is hidden
FINGER_R = dict(Thumb=0.0145, Index=0.0132, Middle=0.0136, Ring=0.0128, Pinky=0.0112)
TIP_LEN = 0.72          # the Mixamo tip bones run long: the fingertip ends this far along the last bone
FLAT = 0.82            # finger height / width
JOINT_D = 0.0055       # half gap between the two rings at a joint
FINGERS = ('Thumb', 'Index', 'Middle', 'Ring', 'Pinky')


def _arm():
    return bpy.data.objects[ARM_NAME]


def _bone(n):
    return _arm().data.bones[P + n]


def _pos(n, tail=False):
    b = _bone(n)
    return (b.tail_local if tail else b.head_local).copy()


# ---------------------------------------------------------------- colour picks (face UV centres)
def _face_uv(me, uvl, p):
    return sum((uvl[i].uv for i in p.loop_indices), Vector((0, 0))) / len(p.loop_indices)


def colour_uvs(obj):
    """UV points whose baked colour is skin, glove dark, and pad burgundy."""
    me = obj.data
    uvl = me.uv_layers['UV_Bake'].data
    img = bpy.data.images['Color_Baked']
    W = img.size[0]
    px = img.pixels[:]

    def col(uv):
        x = min(W - 1, max(0, int(uv.x * (W - 1)))); y = min(W - 1, max(0, int(uv.y * (W - 1))))
        i = (y * W + x) * 4
        return Vector(px[i:i + 3])
    gi = {g.index: g.name for g in obj.vertex_groups}

    def dom(p):
        names = []
        for v in p.vertices:
            gs = me.vertices[v].groups
            names.append(gi[max(gs, key=lambda e: e.weight).group] if gs else '')
        return max(set(names), key=names.count)
    skin, dark, pad = [], [], []
    for p in me.polygons:
        if p.material_index != 0:
            continue
        d = dom(p)
        uv = _face_uv(me, uvl, p)
        c = col(uv)
        if d in (P + 'LeftForeArm', P + 'RightForeArm'):
            if c.x > 0.75 and 0.45 < c.y < 0.8 and c.z > 0.35:
                skin.append((abs(c.x - 0.93) + abs(c.y - 0.72), uv.copy(), c))
        if d.startswith(P + 'RightHand'):
            if c.length < 0.25:
                dark.append((c.length, uv.copy(), c))
            elif c.x > 0.35 and c.y < 0.15 and c.z < 0.25:
                pad.append((-c.x, uv.copy(), c))
    pick = lambda lst: sorted(lst, key=lambda t: t[0])[len(lst) // 4][1] if lst else None
    return dict(skin=pick(skin), dark=pick(dark), pad=pick(pad))


# ---------------------------------------------------------------- geometry
def _frame(d, up):
    d = d.normalized()
    up = (up - d * up.dot(d)).normalized()
    side = d.cross(up)
    return side, up


def _ring(c, d, up, w, h, n, phase=0.0):
    side, up = _frame(d, up)
    out = []
    for k in range(n):
        a = 2 * math.pi * (k + phase) / n
        out.append(c + side * (math.cos(a) * w) + up * (math.sin(a) * h))
    return out


def hand_spec(side):
    s = 1 if side == 'Left' else -1
    wrist = _pos(side + 'Hand')
    knuck = {f: _pos(side + 'Hand' + f + '1') for f in FINGERS}
    kc = (knuck['Index'] + knuck['Middle'] + knuck['Ring'] + knuck['Pinky']) / 4
    hand_dir = (kc - wrist).normalized()
    across = (knuck['Pinky'] - knuck['Index'])
    across = (across - hand_dir * across.dot(hand_dir)).normalized()
    back = hand_dir.cross(across) * s            # back of the hand (away from the palm)
    # make sure "back" points away from the thumb side's curl: test against the rest finger curl
    tip = _pos(side + 'HandMiddle3', True)
    if (tip - kc).dot(back) > 0:
        back = -back
    return dict(s=s, wrist=wrist, knuck=knuck, kc=kc, dir=hand_dir, across=across, back=back)


def build_hand(side):
    """Returns (verts[(co, {bone: w})], faces[(idx..., cls)])."""
    sp = hand_spec(side)
    V, F = [], []

    def add(co, w):
        V.append((co, w)); return len(V) - 1

    hb = P + side + 'Hand'
    # palm: rings from inside the cuff to just past the knuckles, 8 sides, wider at the knuckles
    span = (sp['knuck']['Pinky'] - sp['knuck']['Index']).length
    L = (sp['kc'] - sp['wrist']).length
    rows = []
    centre_shift = sp['across'] * 0.0
    for t, wid, th in ((PALM_START / L, 0.030, 0.017), (0.35, 0.040, 0.019), (0.78, span / 2 + 0.010, 0.016),
                       (1.0, span / 2 + 0.008, 0.013)):
        c = sp['wrist'] + (sp['kc'] - sp['wrist']) * t + centre_shift
        side_v, up_v = sp['across'], sp['back']
        ring = []
        for k in range(8):
            a = 2 * math.pi * (k + 0.5) / 8
            ca, sa = math.cos(a), math.sin(a)
            # rounded rectangle: push the corners out
            r = 1.0 / max(abs(ca), abs(sa)) ** 0.35
            ring.append(add(c + side_v * (ca * wid * r) + up_v * (sa * th * r), {hb: 1.0}))
        rows.append(ring)
    for r0, r1 in zip(rows, rows[1:]):
        for k in range(8):
            F.append(((r0[k], r0[(k + 1) % 8], r1[(k + 1) % 8], r1[k]), 'palm'))
    F.append((tuple(reversed(rows[0])), 'palm'))
    F.append((tuple(rows[-1]), 'palm'))
    # fingers
    for f in FINGERS:
        chain = [side + 'Hand' + f + j for j in '123']
        pts = [_pos(c) for c in chain] + [_pos(chain[-1], True)]
        pts[3] = pts[2] + (pts[3] - pts[2]) * TIP_LEN
        bones = [P + c for c in chain]
        r0 = FINGER_R[f] * (1.15 if f == 'Thumb' else 1.0)
        rings = []                              # (centre, dir, radius, weights, class)
        d0 = (pts[1] - pts[0]).normalized()
        start = pts[0] - d0 * (0.014 if f != 'Thumb' else 0.004)
        rings.append((start, d0, r0 * 1.05, {hb: 1.0}, 'root'))
        for j in range(3):
            a, b = pts[j], pts[j + 1]
            d = (b - a).normalized()
            seg = (b - a).length
            par = hb if j == 0 else bones[j - 1]
            r = r0 * (1.0 - 0.07 * j)
            if f == 'Thumb' and j == 0:
                r *= 1.2
            rings.append((a - d * JOINT_D, d, r, {par: 0.75, bones[j]: 0.25}, 'j'))
            rings.append((a + d * JOINT_D, d, r * 0.97, {par: 0.25, bones[j]: 0.75}, 'j'))
            rings.append((a + d * seg * 0.55, d, r * 0.93, {bones[j]: 1.0}, 'mid'))
        dl = (pts[3] - pts[2]).normalized()
        rings.append((pts[3] - dl * 0.006, dl, r0 * 0.78, {bones[2]: 1.0}, 'tipring'))
        gloved = side == 'Right'
        idx = []
        for k, (c, d, r, w, cls) in enumerate(rings):
            ring = _ring(c, d, sp['back'], r, r * FLAT, 6, 0.5)
            idx.append([add(co, w) for co in ring])
        tipv = add(pts[3] + dl * 0.002, {bones[2]: 1.0})
        # glove covers the root ring through the middle of the first segment on the right hand
        glove_upto = 4 if gloved else 0
        for k in range(len(idx) - 1):
            cls = 'dark' if k < glove_upto else 'skin'
            if f == 'Thumb' and gloved:
                cls = 'dark' if k < 3 else 'skin'
            a, b = idx[k], idx[k + 1]
            for m in range(6):
                F.append(((a[m], a[(m + 1) % 6], b[(m + 1) % 6], b[m]), cls))
        last = idx[-1]
        for m in range(6):
            F.append(((last[m], last[(m + 1) % 6], tipv), 'skin'))
        F.append((tuple(reversed(idx[0])), 'dark' if gloved else 'skin'))
    # palm colour: glove on the right, skin on the left
    F = [(fv, ('dark' if side == 'Right' else 'skin') if cls == 'palm' else cls) for fv, cls in F]
    if side == 'Right':                         # burgundy pad on the back of the glove
        c = sp['wrist'] + (sp['kc'] - sp['wrist']) * 0.45 + sp['back'] * 0.016
        hx, hy, hz = sp['across'] * 0.022, sp['back'] * 0.005, sp['dir'] * 0.018
        corners = [c + hx * i + hy * j + hz * k for i in (-1, 1) for j in (-1, 1) for k in (-1, 1)]
        ids = [add(co, {hb: 1.0}) for co in corners]
        q = lambda a, b, c_, d: (ids[a], ids[b], ids[c_], ids[d])
        for fv in (q(0, 1, 3, 2), q(4, 6, 7, 5), q(0, 4, 5, 1), q(2, 3, 7, 6), q(0, 2, 6, 4), q(1, 5, 7, 3)):
            F.append((fv, 'pad'))
    return V, F, sp


# ---------------------------------------------------------------- apply to the mesh
def _restore_backup(obj):
    bk = bpy.data.meshes.get(BACKUP)
    if bk is None:
        bk = obj.data.copy(); bk.name = BACKUP; bk.use_fake_user = True
        return obj.data
    old = obj.data
    new = bk.copy(); new.name = old.name + '_tmp'
    obj.data = new
    nm = old.name
    bpy.data.meshes.remove(old)
    new.name = nm
    return new


def apply():
    obj = bpy.data.objects[OBJ]
    if bpy.context.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    me = _restore_backup(obj)
    uvs = colour_uvs(obj)
    gi = {g.index: g.name for g in obj.vertex_groups}
    bm = bmesh.new(); bm.from_mesh(me)
    dl = bm.verts.layers.deform.verify()
    uvb = bm.loops.layers.uv['UV_Bake']; uvm = bm.loops.layers.uv['UVMap_Meshy']
    bm.verts.ensure_lookup_table()
    removed = 0
    for side in ('Left', 'Right'):
        sp = hand_spec(side)
        handset = {P + side + 'Hand'} | {P + side + 'Hand' + f + j for f in FINGERS for j in '123'}
        kill = []
        for f in bm.faces:
            ok = True
            for v in f.verts:
                dv = v[dl]
                if not dv:
                    ok = False; break
                gname = gi[max(dv.items(), key=lambda kv: kv[1])[0]]
                if gname not in handset or (v.co - sp['wrist']).dot(sp['dir']) < CUT:
                    ok = False; break
            if ok:
                kill.append(f)
        removed += len(kill)
        bmesh.ops.delete(bm, geom=kill, context='FACES')
    bm.verts.ensure_lookup_table()
    gindex = {g.name: g.index for g in obj.vertex_groups}
    added = 0
    made = []
    for side in ('Left', 'Right'):
        V, F, sp = build_hand(side)
        new = []
        for co, w in V:
            v = bm.verts.new(co)
            for bn, ww in w.items():
                v[dl][gindex[bn]] = ww
            new.append(v)
        for fv, cls in F:
            try:
                face = bm.faces.new([new[i] for i in fv])
            except ValueError:
                continue
            face.material_index = 0
            face.smooth = False
            made.append(face)
            uv = uvs['pad' if cls == 'pad' else ('dark' if cls == 'dark' else 'skin')] or uvs['skin']
            for lp in face.loops:
                lp[uvb].uv = uv
                lp[uvm].uv = uv
            added += 1
    bmesh.ops.recalc_face_normals(bm, faces=made)
    bm.normal_update()
    bm.to_mesh(me); bm.free()
    me.update()
    return dict(removed=removed, added=added, uvs={k: (tuple(round(x, 4) for x in v) if v else None) for k, v in uvs.items()})


# ---------------------------------------------------------------- v2: one connected, organic hand per side
# The tube hands above read as sticks glued to a box (gaps at the knuckles, a shelf at the palm edge). v2 builds
# the same palm and finger shapes, fuses them with a voxel remesh (fingers grow out of the palm like real
# knuckles and webbing), softens, decimates back to a faceted low-poly hand (~VOX_FACES faces), and skins it
# with Blender's bone-heat weights, which blend smoothly across every knuckle. Colours as before.
VOX = 0.0022
VOX_FACES = 420


def _delete_old_hands(bm, obj):
    gi = {g.index: g.name for g in obj.vertex_groups}
    dl = bm.verts.layers.deform.verify()
    for side in ('Left', 'Right'):
        sp = hand_spec(side)
        handset = {P + side + 'Hand'} | {P + side + 'Hand' + f + j for f in FINGERS for j in '123'}
        kill = []
        for f in bm.faces:
            ok = True
            for v in f.verts:
                dv = v[dl]
                if not dv:
                    ok = False; break
                gname = gi[max(dv.items(), key=lambda kv: kv[1])[0]]
                if gname not in handset or (v.co - sp['wrist']).dot(sp['dir']) < CUT:
                    ok = False; break
            if ok:
                kill.append(f)
        bmesh.ops.delete(bm, geom=kill, context='FACES')


def _temp_hand(side):
    V, F, sp = build_hand(side)
    me = bpy.data.meshes.new('EM_tmp_hand_' + side)
    me.from_pydata([co for co, _ in V], [], [fv for fv, cls in F if cls != 'pad'])
    me.update()
    o = bpy.data.objects.new(me.name, me)
    bpy.context.scene.collection.objects.link(o)
    return o


def _ctx(active, selected):
    return bpy.context.temp_override(active_object=active, object=active, selected_objects=selected,
                                     selected_editable_objects=selected, view_layer=bpy.context.view_layer)


def _seg_dist(p, a, b):
    ab = b - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-12)))
    return (p - (a + ab * t)).length, t


def _segment_weights(o, side, power=5.0):
    """Skin by distance to each bone segment (inverse-distance^power over the two nearest bones). Smooth across
    every knuckle because the two neighbouring segments are equally near there; robust on any topology
    (bone heat fails on small, decimated hands)."""
    sp = hand_spec(side)
    segs = [(P + side + 'ForeArm', _pos(side + 'ForeArm'), sp['wrist'])]
    segs.append((P + side + 'Hand', sp['wrist'], sp['kc']))
    for f in FINGERS:
        chain = [side + 'Hand' + f + j for j in '123']
        pts = [_pos(c) for c in chain] + [_pos(chain[-1], True)]
        pts[3] = pts[2] + (pts[3] - pts[2]) * TIP_LEN
        if f == 'Thumb':
            segs.append((P + side + 'Hand', sp['wrist'], pts[0]))
        for j in range(3):
            segs.append((P + chain[j], pts[j], pts[j + 1]))
    groups = {}
    for name, _, _ in segs:
        if name not in groups:
            groups[name] = o.vertex_groups.get(name) or o.vertex_groups.new(name=name)
    for v in o.data.vertices:
        best = {}
        for name, a, b in segs:
            d, _ = _seg_dist(v.co, a, b)
            best[name] = min(best.get(name, 9.0), d)
        top = sorted(best.items(), key=lambda kv: kv[1])[:2]
        ws = [(n, 1.0 / (d + 0.0015) ** power) for n, d in top]
        tot = sum(w for _, w in ws)
        for n, w in ws:
            if w / tot > 0.02:
                groups[n].add([v.index], w / tot, 'REPLACE')


GLOVE_END = 0.004    # the fingerless glove stops this far past the middle knuckle of each finger


def _finger_pts(side, f):
    chain = [side + 'Hand' + f + j for j in '123']
    pts = [_pos(c) for c in chain] + [_pos(chain[-1], True)]
    pts[3] = pts[2] + (pts[3] - pts[2]) * TIP_LEN
    return pts


def _glove_cut(o, side):
    """Cut a clean ring round each finger where the glove ends, so the glove edge is a straight cuff instead of
    a saw-tooth of whole faces. Returns the indices of the bare-skin faces."""
    bm = bmesh.new(); bm.from_mesh(o.data)
    fingers = {f: _finger_pts(side, f) for f in FINGERS}

    def owner(c):
        best = (9.0, None)
        for f, pts in fingers.items():
            for j in range(3):
                d, _ = _seg_dist(c, pts[j], pts[j + 1])
                if d < best[0]:
                    best = (d, f)
        sp = hand_spec(side)
        d, _ = _seg_dist(c, sp['wrist'], sp['kc'])
        return None if d < best[0] else best[1]
    planes = {}
    for f, pts in fingers.items():
        d = (pts[2] - pts[1]).normalized()
        planes[f] = (pts[1] + d * GLOVE_END, d)
        co, no = planes[f]
        geom = [x for x in bm.faces if owner(x.calc_center_median()) == f]
        geom = list({e for x in geom for e in x.edges}) + list({v for x in geom for v in x.verts}) + geom
        bmesh.ops.bisect_plane(bm, geom=geom, plane_co=co, plane_no=no, clear_inner=False, clear_outer=False)
    bm.faces.ensure_lookup_table()
    skin = set()
    for x in bm.faces:
        c = x.calc_center_median()
        f = owner(c)
        if f and (c - planes[f][0]).dot(planes[f][1]) > 0:
            skin.add(x.index)
    bm.to_mesh(o.data); bm.free(); o.data.update()
    return skin


def _transfer_weights(o, side):
    """Skin the fused hand from the tube hand it was made from: each vertex takes the weights of the nearest
    point on the tube surface (barycentric blend of that triangle). The tubes carry exact per-bone weights with
    two blend rings per knuckle, and a vertex on the side of a finger is always nearest its own finger's tube."""
    from mathutils.bvhtree import BVHTree
    from mathutils.geometry import barycentric_transform
    V, F, sp = build_hand(side)
    tris = []
    for fv, cls in F:
        if cls == 'pad':
            continue
        for k in range(1, len(fv) - 1):
            tris.append((fv[0], fv[k], fv[k + 1]))
    cos = [co for co, _ in V]
    bvh = BVHTree.FromPolygons(cos, tris)
    names = sorted({n for _, w in V for n in w})
    groups = {n: (o.vertex_groups.get(n) or o.vertex_groups.new(name=n)) for n in names}
    for v in o.data.vertices:
        loc, nrm, ti, dist = bvh.find_nearest(v.co)
        a, b, c = tris[ti]
        A_, B_, C_ = Vector(cos[a]), Vector(cos[b]), Vector(cos[c])
        # barycentric coordinates of loc in triangle ABC
        v0, v1, v2 = B_ - A_, C_ - A_, loc - A_
        d00, d01, d11, d20, d21 = v0.dot(v0), v0.dot(v1), v1.dot(v1), v2.dot(v0), v2.dot(v1)
        den = d00 * d11 - d01 * d01
        if abs(den) < 1e-14:
            wb = wc = 0.0
        else:
            wb = (d11 * d20 - d01 * d21) / den
            wc = (d00 * d21 - d01 * d20) / den
        wa = 1 - wb - wc
        acc = {}
        for idx, bw in ((a, wa), (b, wb), (c, wc)):
            bw = max(0.0, bw)
            for n, w in V[idx][1].items():
                acc[n] = acc.get(n, 0.0) + w * bw
        tot = sum(acc.values()) or 1.0
        for n, w in acc.items():
            if w / tot > 0.01:
                groups[n].add([v.index], w / tot, 'REPLACE')


def apply_v2():
    obj = bpy.data.objects[OBJ]
    arm = _arm()
    if bpy.context.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    me = _restore_backup(obj)
    uvs = colour_uvs(obj)
    bm = bmesh.new(); bm.from_mesh(me)
    _delete_old_hands(bm, obj)
    bm.to_mesh(me); bm.free(); me.update()
    report = {}
    parts = []
    for side in ('Left', 'Right'):
        o = _temp_hand(side)
        m = o.modifiers.new('vox', 'REMESH'); m.mode = 'VOXEL'; m.voxel_size = VOX; m.use_smooth_shade = False
        s = o.modifiers.new('soft', 'SMOOTH'); s.factor = 0.6; s.iterations = 4
        d = o.modifiers.new('dec', 'DECIMATE'); d.decimate_type = 'COLLAPSE'
        with _ctx(o, [o]):
            for mod in ('vox', 'soft'):
                bpy.ops.object.modifier_apply(modifier=mod)
        d.ratio = min(1.0, VOX_FACES / max(1, len(o.data.polygons)))
        with _ctx(o, [o]):
            bpy.ops.object.modifier_apply(modifier='dec')
        skin_faces = _glove_cut(o, side) if side == 'Right' else None
        _transfer_weights(o, side)
        report[side] = dict(faces=len(o.data.polygons))
        # keep only the hand chain and forearm groups, renormalise
        keep = {P + side + 'Hand', P + side + 'ForeArm'} | {P + side + 'Hand' + f + j for f in FINGERS for j in '123'}
        for g in list(o.vertex_groups):
            if g.name not in keep:
                o.vertex_groups.remove(g)
        names = {g.index: g.name for g in o.vertex_groups}
        for v in o.data.vertices:
            tot = sum(e.weight for e in v.groups)
            if tot < 1e-6:
                o.vertex_groups[P + side + 'Hand'].add([v.index], 1.0, 'REPLACE')
            else:
                for e in v.groups:
                    e.weight /= tot
        # colours: right palm and first finger segments are the glove
        uvl_b = o.data.uv_layers.new(name='UV_Bake'); uvl_m = o.data.uv_layers.new(name='UVMap_Meshy')
        for p in o.data.polygons:
            cnt = {}
            for vi in p.vertices:
                for e in o.data.vertices[vi].groups:
                    cnt[names[e.group]] = cnt.get(names[e.group], 0) + e.weight
            dom = max(cnt, key=cnt.get) if cnt else ''
            gloved = side == 'Right' and p.index not in skin_faces
            uv = uvs['dark'] if gloved else uvs['skin']
            for li in p.loop_indices:
                uvl_b.data[li].uv = uv; uvl_m.data[li].uv = uv
            p.use_smooth = False
            p.material_index = 0
        for md in list(o.modifiers):
            o.modifiers.remove(md)
        o.parent = None
        o.data.materials.clear()
        for mat in obj.data.materials:
            o.data.materials.append(mat)
        o.matrix_world = obj.matrix_world.copy()
        parts.append(o)
    # join into the character mesh
    for x in bpy.context.view_layer.objects:
        x.select_set(False)
    for o in parts:
        o.select_set(True)
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    with _ctx(obj, parts + [obj]):
        bpy.ops.object.join()
    report['total_faces'] = len(obj.data.polygons)
    return report
