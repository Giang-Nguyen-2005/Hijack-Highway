# Fixes the Meshy "Ember Gearheart" rig in Blender (Ember_Armature / Ember_Mesh, imported from the
# Meshy FBX with the Mixamo skeleton). Run once on a fresh import.
# 1. The thigh pouch on her right leg was skinned to the right thumb (the hand hangs beside it), so any
#    arm motion stretched it into a flap. Arm-chain weights on vertices that are far from that bone
#    along the surface (but close in a straight line) go to the nearest hip/leg bone instead.
#    The same test catches hair skinned to the shoulders and arms.
# 2. Head, face, eyes and hair were split over Head, Neck and the extra headfront bone, so neck motion
#    smeared the face and slid the eyes. They now follow Head only.
# 3. Pigtail bones (EmberTail_L/R) under Head, so the pigtails can swing later.
import bpy, bmesh, heapq
from collections import defaultdict
from mathutils import Vector
from mathutils.geometry import intersect_point_line

ARM = bpy.data.objects['Ember_Armature']
MESH = bpy.data.objects['Ember_Mesh']
P = 'mixamorig:'
B = ARM.data.bones
me = MESH.data
vg = {g.name: g for g in MESH.vertex_groups}
names = [g.name for g in MESH.vertex_groups]
co = [v.co.copy() for v in me.vertices]


def weights(i):
    return {MESH.vertex_groups[g.group].name: g.weight for g in me.vertices[i].groups}


def segd(p, b):
    a, t = b.head_local, b.tail_local
    _, u = intersect_point_line(p, a, t)
    u = max(0.0, min(1.0, u))
    return (p - (a + (t - a) * u)).length


adj = defaultdict(list)
for e in me.edges:
    a, b = e.vertices
    d = (co[a] - co[b]).length
    adj[a].append((b, d)); adj[b].append((a, d))


def surface_far(bone_name):
    """Vertices weighted to bone_name that are much farther from it over the surface than in a
    straight line: they were skinned by proximity across a gap (pouch beside the hand, hair over
    the shoulder)."""
    b = B[bone_name]
    W = [weights(i) for i in range(len(co))]
    mine = [i for i, w in enumerate(W) if w.get(bone_name, 0) > 0.02]
    own = [i for i, w in enumerate(W) if w and max(w, key=w.get) == bone_name]
    if not mine or not own:
        return []
    ds = sorted(segd(co[i], b) for i in own)
    cut = ds[int(len(ds) * 0.3)]
    seeds = [i for i in own if segd(co[i], b) <= cut]
    dist = {i: 0.0 for i in seeds}
    heap = [(0.0, i) for i in seeds]
    while heap:
        d, i = heapq.heappop(heap)
        if d > dist.get(i, 9e9) or d > 0.8:
            continue
        for j, l in adj[i]:
            if d + l < dist.get(j, 9e9):
                dist[j] = d + l
                heapq.heappush(heap, (d + l, j))
    return [i for i in mine if dist.get(i, 9e9) > 2.0 * segd(co[i], b) + 0.12]


# ---- 1. arm-chain weights that crossed a gap
ARM_CHAIN = [n for n in names if n in B and any(s in n for s in ('Shoulder', 'Arm', 'Hand'))]
BODY = [P + n for n in ('Hips', 'Spine', 'LeftUpLeg', 'RightUpLeg')]
moved = 0
for bn in ARM_CHAIN:
    for i in surface_far(bn):
        w = weights(i).get(bn, 0)
        vg[bn].remove([i])
        if co[i].z > 1.38:
            vg[P + 'Head'].add([i], w, 'ADD')
        else:
            tgt = min(BODY, key=lambda n: segd(co[i], B[n]))
            vg[tgt].add([i], w, 'ADD')
        moved += 1

# ---- 2. head and face follow Head only
islands = [-1] * len(co)
k = 0
for s in range(len(co)):
    if islands[s] >= 0:
        continue
    st = [s]; islands[s] = k
    while st:
        x = st.pop()
        for j, _ in adj[x]:
            if islands[j] < 0:
                islands[j] = k; st.append(j)
    k += 1
members = defaultdict(list)
for i, isl in enumerate(islands):
    members[isl].append(i)
HEAD = vg[P + 'Head']
head_only = set()
for isl, ids in members.items():                 # eyes and other small head pieces
    zs = [co[i].z for i in ids]
    if min(zs) > 1.40 and len(ids) < 200:
        head_only.update(ids)
for i in range(len(co)):
    w = weights(i)
    hw = w.get(P + 'Head', 0) + w.get('headfront', 0)
    if co[i].z > 1.40 and hw / (sum(w.values()) or 1) >= 0.25:
        head_only.add(i)
for i in head_only:
    for n in weights(i):
        if n != P + 'Head':
            vg[n].remove([i])
    HEAD.add([i], 1.0, 'REPLACE')
for i in range(len(co)):                           # what is left on headfront goes to Head
    w = weights(i)
    if 'headfront' in w:
        HEAD.add([i], w['headfront'], 'ADD')
        vg['headfront'].remove([i])

# ---- 3. pigtail bones (root at the hair tie, tip at the end of the tuft; measured on this mesh)
# The model is asymmetric: her right tie sits further back, near the centre of the head.
TAILS = {'EmberTail_L': (Vector((0.142, 0.086, 1.471)), Vector((0.250, 0.135, 1.345)), 1),
         'EmberTail_R': (Vector((-0.075, 0.112, 1.488)), Vector((-0.190, 0.190, 1.350)), -1)}
for n in TAILS:                                     # re-running: hand old pigtail weights back to Head
    g = MESH.vertex_groups.get(n)
    if g:
        for i in range(len(co)):
            w = weights(i).get(n, 0)
            if w:
                HEAD.add([i], w, 'ADD')
        MESH.vertex_groups.remove(g)
bpy.context.view_layer.objects.active = ARM
bpy.ops.object.mode_set(mode='EDIT')
eb = ARM.data.edit_bones
for n, (h, t, _) in TAILS.items():
    b = eb.get(n) or eb.new(n)
    b.head, b.tail = h, t
    b.parent = eb[P + 'Head']
    b.use_connect = False
    b.roll = 0
bpy.ops.object.mode_set(mode='OBJECT')
img = bpy.data.images['Ember_Color']
Wd, Hd = img.size
px = img.pixels[:]
uv = me.uv_layers.active.data
vcol = defaultdict(lambda: [0.0, 0.0, 0.0, 0])
for p in me.polygons:
    for li in p.loop_indices:
        vi = me.loops[li].vertex_index
        x, y = uv[li].uv
        o = (int(y % 1 * Hd) % Hd * Wd + int(x % 1 * Wd) % Wd) * 4
        c = vcol[vi]; c[0] += px[o]; c[1] += px[o + 1]; c[2] += px[o + 2]; c[3] += 1
HAIR = (0.949, 0.384, 0.176)
tailed = 0
for n, (h, t, side) in TAILS.items():
    g = MESH.vertex_groups.get(n) or MESH.vertex_groups.new(name=n)
    axis = (t - h)
    L = axis.length
    axis.normalize()
    for i in range(len(co)):
        p = co[i]
        s = (p - h).dot(axis) / L                       # 0 at the tie, 1 at the tip
        # every vertex of the tuft, inner faces included (a colour test tore the tuft open)
        if not (0.0 < s < 1.2 and (p - (h + axis * L * s)).length < 0.11 and side * (p.x - h.x) > -0.01):
            continue
        w = max(0.0, min(1.0, (s - 0.10) / 0.35))
        w = w * w * (3 - 2 * w)
        if w <= 0:
            continue
        hw = weights(i).get(P + 'Head', 0)
        g.add([i], w, 'REPLACE')
        HEAD.add([i], max(0.0, hw * (1 - w)), 'REPLACE')
        tailed += 1

# ---- normalise every vertex to 1 and to at most 4 bones (Unity's default skin quality)
for i in range(len(co)):
    w = sorted(weights(i).items(), key=lambda x: -x[1])
    keep, drop = w[:4], w[4:]
    for n, _ in drop:
        MESH.vertex_groups[n].remove([i])
    tot = sum(x for _, x in keep)
    if tot > 0:
        for n, x in keep:
            MESH.vertex_groups[n].add([i], x / tot, 'REPLACE')
print('ember_rig: moved', moved, 'gap weights; head-only', len(head_only), '; pigtail verts', tailed)
