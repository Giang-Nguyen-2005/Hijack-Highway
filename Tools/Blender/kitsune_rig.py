# Rigs the textured Kitsune Striker mesh for the game (new skin, no Meshy rig).
#   blender -b --factory-startup -P kitsune_rig.py -- <character_textured.blend> <Pixel_Rogue.fbx> <out dir>
# 1. Mesh scaled to 1.70 m like the other runners, feet on Z=0, facing -Y.
# 2. Pixel Rogue's Mixamo skeleton without its hair bones, with the joints moved onto this mesh. Fingers get
#    two bones each (the mesh has one mid-joint loop). Extra cloth bones: KitsuneSleeve_L/R, KitsuneSashA1/A2/B,
#    KitsuneHair.
# 3. Weights: bone heat on a closed voxel copy (the game mesh has small holes, which break bone heat),
#    copied back to the game mesh, then hard rules for head, mask, shoes, sash and pocket.
# 4. Writes Kitsune.fbx (bind pose only; the clips are retargeted in Unity) and kitsune_rig.blend.
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

SRC, ROGUE, OUT = sys.argv[sys.argv.index("--") + 1:][:3]
P = "mixamorig:"
H = 1.70
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

# ---- 1. mesh
with bpy.data.libraries.load(SRC) as (a, b):
    b.objects = ["Character"]
mesh = b.objects[0]
scene.collection.objects.link(mesh)
mesh.name = mesh.data.name = "Kitsune_Mesh"
me = mesh.data
lo = min(v.co.z for v in me.vertices); hi = max(v.co.z for v in me.vertices)
K = H / (hi - lo)
for v in me.vertices:
    v.co = Vector((v.co.x * K, v.co.y * K, (v.co.z - lo) * K))
me.update()
mesh.vertex_groups.clear()

# ---- 2. skeleton
before = set(bpy.data.objects)
bpy.ops.import_scene.fbx(filepath=ROGUE)
new = [o for o in bpy.data.objects if o not in before]
arm = next(o for o in new if o.type == "ARMATURE")
for o in new:
    if o is not arm:
        bpy.data.objects.remove(o)
arm.animation_data.action = None
actions = {a.name.split("|")[-1]: a for a in bpy.data.actions}
for pb in arm.pose.bones:
    pb.matrix_basis.identity()
arm.name = arm.data.name = "Kitsune_Armature"

bvh = BVHTree.FromObject(mesh, bpy.context.evaluated_depsgraph_get())


def mid_y(x, z):
    """Centre of the body part nearest the front at this x, z (first pair of surface hits)."""
    ys, o = [], Vector((x, -2, z))
    while len(ys) < 12:
        h = bvh.ray_cast(o, Vector((0, 1, 0)))[0]
        if h is None:
            break
        ys.append(h.y); o = h + Vector((0, 1e-4, 0))
    return (ys[0] + ys[-1]) / 2 if ys else None


# joints measured on the front view, in model heights (x is her left)
J = {"hips": (0, .535), "spine": (0, .585), "spine1": (0, .635), "spine2": (0, .69), "neck": (0, .775),
     "head": (0, .812), "headtop": (0, .985),
     "clav": (.022, .765), "shoulder": (.086, .752), "elbow": (.150, .620), "wrist": (.219, .507), "hand": (.243, .452),
     "hip": (.047, .512), "knee": (.092, .275), "ankle": (.120, .068)}
C = {}
for k, (x, z) in J.items():
    ys = [mid_y(s * x * H, z * H) for s in ((1, -1) if x else (1,))]
    C[k] = Vector((x * H, float(np.mean([y for y in ys if y is not None])), z * H))
# depths where the front and back hits are not one body part (sleeve around the arm, chin over the neck)
for k, y in (("spine2", -.008), ("neck", .035), ("head", .034), ("headtop", .02), ("clav", .035), ("elbow", .045), ("hip", -.015)):
    C[k].y = y
C["knee"].y = min(C["knee"].y, (C["hip"].y + C["ankle"].y) / 2 - .02)   # slightly bent forward, or IK flips it
foot = [v.co for v in me.vertices if v.co.z < .05 * H and v.co.x > 0]
toe_y = min(p.y for p in foot); toe_x = np.mean([p.x for p in foot if p.y < toe_y + .05])
C["ball"] = Vector((C["ankle"].x + (toe_x - C["ankle"].x) * .6, C["ankle"].y + (toe_y - C["ankle"].y) * .6, .022))
C["toe"] = Vector((toe_x, toe_y, .022))
for k, v in C.items():
    print("RIG joint", k, [round(x, 3) for x in v])


def side(k, s):
    return Vector((C[k].x * s, C[k].y, C[k].z))


bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode="EDIT")
E = arm.data.edit_bones
KEEP = ["Hips", "Spine", "Spine1", "Spine2", "Neck", "Head"] + [s + n for s in ("Left", "Right")
        for n in ("Shoulder", "Arm", "ForeArm", "Hand", "UpLeg", "Leg", "Foot", "ToeBase")]
for eb in list(E):
    if eb.name not in [P + n for n in KEEP]:
        E.remove(eb)
for eb in E:
    eb.use_connect = False


def put(n, h, t):
    E[P + n].head, E[P + n].tail = h, t


put("Hips", C["hips"], C["spine"]); put("Spine", C["spine"], C["spine1"]); put("Spine1", C["spine1"], C["spine2"])
put("Spine2", C["spine2"], C["neck"]); put("Neck", C["neck"], C["head"]); put("Head", C["head"], C["headtop"])
for n, s in (("Left", 1), ("Right", -1)):
    put(n + "Shoulder", side("clav", s), side("shoulder", s)); put(n + "Arm", side("shoulder", s), side("elbow", s))
    put(n + "ForeArm", side("elbow", s), side("wrist", s)); put(n + "Hand", side("wrist", s), side("hand", s))
    put(n + "UpLeg", side("hip", s), side("knee", s)); put(n + "Leg", side("knee", s), side("ankle", s))
    put(n + "Foot", side("ankle", s), side("ball", s)); put(n + "ToeBase", side("ball", s), side("toe", s))
# fingers: knuckle, middle joint, tip, measured on the vertices of each hand (metres)
FINGER = {
    "Left": dict(Index=((.412, -.082, .787), (.430, -.095, .747), (.414, -.105, .698)),
                 Middle=((.427, -.058, .788), (.443, -.067, .742), (.432, -.073, .682)),
                 Ring=((.430, -.030, .788), (.443, -.028, .728), (.423, -.033, .675)),
                 Pinky=((.420, .004, .778), (.420, .011, .732), (.403, .008, .695)),
                 Thumb=((.350, -.050, .830), (.338, -.066, .798), (.318, -.090, .757))),
    "Right": dict(Index=((-.418, -.100, .788), (-.424, -.115, .753), (-.422, -.129, .701)),
                  Middle=((-.430, -.075, .790), (-.442, -.085, .739), (-.441, -.097, .686)),
                  Ring=((-.432, -.045, .790), (-.436, -.049, .719), (-.416, -.062, .674)),
                  Pinky=((-.418, -.012, .778), (-.406, -.012, .736), (-.383, -.027, .697)),
                  Thumb=((-.346, -.075, .828), (-.334, -.112, .795), (-.325, -.137, .760)))}
EXTRA = []


def extra(name, parent, h, t):
    b = E.new(name); b.head, b.tail = Vector(h), Vector(t); b.parent = E[parent]; b.use_connect = False
    b.use_deform = False                     # bone heat ignores it; weighted by hand below
    EXTRA.append(name)


for n in ("Left", "Right"):
    for fg, (k0, k1, k2) in FINGER[n].items():
        extra(P + n + "Hand" + fg + "1", P + n + "Hand", k0, k1)
        extra(P + n + "Hand" + fg + "2", P + n + "Hand" + fg + "1", k1, k2)
for n, s in (("Left", 1), ("Right", -1)):
    a_, c_ = side("shoulder", s), side("wrist", s)
    extra("KitsuneSleeve_" + n[0], P + n + "Arm", a_.lerp(c_, .28), a_.lerp(c_, .60))
extra("KitsuneSashA1", P + "Hips", (.085, -.125, 1.005), (.088, -.140, .925))
extra("KitsuneSashA2", "KitsuneSashA1", (.088, -.140, .925), (.095, -.155, .835))
extra("KitsuneSashB", P + "Hips", (.115, -.090, .985), (.160, -.090, .885))
extra("KitsuneHair", P + "Head", (0, .04, 1.52), (0, .10, 1.66))
bpy.ops.object.mode_set(mode="OBJECT")

# ---- 3. weights
proxy = mesh.copy(); proxy.data = me.copy(); proxy.name = "proxy"
scene.collection.objects.link(proxy)
proxy.data.materials.clear()
bpy.ops.object.select_all(action="DESELECT")
proxy.select_set(True); bpy.context.view_layer.objects.active = proxy
bm = bmesh.new(); bm.from_mesh(proxy.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0)
bm.to_mesh(proxy.data); bm.free()
r = proxy.modifiers.new("vox", "REMESH"); r.mode = "VOXEL"; r.voxel_size = .009
bpy.ops.object.modifier_apply(modifier="vox")
bm = bmesh.new(); bm.from_mesh(proxy.data)              # keep the main shell only
seen, parts = set(), []
for v0 in bm.verts:
    if v0 in seen:
        continue
    st, part = [v0], []; seen.add(v0)
    while st:
        q = st.pop(); part.append(q)
        for e in q.link_edges:
            o = e.other_vert(q)
            if o not in seen:
                seen.add(o); st.append(o)
    parts.append(part)
parts.sort(key=len, reverse=True)
print("RIG proxy shells", [len(p) for p in parts[:8]])
bmesh.ops.delete(bm, geom=[v for p in parts[1:] for v in p], context="VERTS")
bm.to_mesh(proxy.data); bm.free()
d = proxy.modifiers.new("dec", "DECIMATE"); d.ratio = min(1, 24000 / max(1, len(proxy.data.polygons) * 2))
bpy.ops.object.modifier_apply(modifier="dec")
# bone heat is unreliable at small sizes: solve it ten times larger
for o in (proxy, arm):
    o.scale = (10, 10, 10)
bpy.ops.object.select_all(action="DESELECT"); proxy.select_set(True); arm.select_set(True)
bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
arm.select_set(True); bpy.context.view_layer.objects.active = arm
bpy.ops.object.parent_set(type="ARMATURE_AUTO")
bones = [b.name for b in arm.data.bones]
idx = {n: i for i, n in enumerate(bones)}
proxy.parent = None
for v in proxy.data.vertices:
    v.co /= 10
arm.scale = (.1, .1, .1)
bpy.ops.object.select_all(action="DESELECT"); arm.select_set(True); bpy.context.view_layer.objects.active = arm
bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
pv = proxy.data.vertices
PW = np.zeros((len(pv), len(bones)))
gn = {g.index: g.name for g in proxy.vertex_groups}
for v in pv:
    for g in v.groups:
        if gn[g.group] in idx:
            PW[v.index, idx[gn[g.group]]] = g.weight
empty = PW.sum(1) < 1e-4
print("RIG proxy verts", len(pv), "without weights", int(empty.sum()))
kd = KDTree(int((~empty).sum()))
for i in np.where(~empty)[0]:
    kd.insert(pv[i].co, int(i))
kd.balance()
X = np.array([v.co[:] for v in me.vertices])
W = np.zeros((len(X), len(bones)))
for i, p in enumerate(X):
    for _, j, d in kd.find_n(Vector(p), 4):
        W[i] += PW[j] / (d + 1e-3)
W /= W.sum(1, keepdims=True)


def only(mask, name):
    W[mask] = 0; W[mask, idx[P + name]] = 1


def band(v, a, b):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


z, ax = X[:, 2] / H, np.abs(X[:, 0]) / H
ed = np.array([e.vertices[:] for e in me.edges])
# connected pieces of the mesh: each forearm with its hand is one, so the shorts beside it can be told apart
ws, inv = np.unique(np.round(X, 5), axis=0, return_inverse=True)
inv = inv.ravel(); group = np.arange(len(ws)); changed = True
while changed:
    before_ = group.copy()
    ga, gb = inv[ed[:, 0]], inv[ed[:, 1]]
    m_ = np.minimum(group[ga], group[gb])
    np.minimum.at(group, ga, m_); np.minimum.at(group, gb, m_)
    changed = (group != before_).any()
island = group[inv]
forearm = np.zeros(len(X), bool)
for g_ in np.unique(island):
    r_ = island == g_
    if r_.sum() > 100 and ax[r_].min() > .08 and X[r_, 2].min() > .6:
        forearm |= r_
print("RIG forearm pieces", int(forearm.sum()))
# head, hair, mask: rigid on Head; the neck column blends over 2 cm
neck = np.hypot(X[:, 0], X[:, 1] - C["neck"].y) < .062
hair = (z > .795) & ~neck & (ax < .16)
only((z > .826) & (ax < .16), "Head"); only(hair, "Head")
col = neck & (z > .765) & (z <= .826)
t = band(z[col], .79, .82)[:, None]
base = W[col].copy(); base[:, idx[P + "Head"]] = 0
base /= np.maximum(base.sum(1, keepdims=True), 1e-6)
hw = np.zeros_like(base); hw[:, idx[P + "Head"]] = 1
W[col] = base * (1 - t) + hw * t
low = z < .765
W[low, idx[P + "Head"]] = 0

for n, s in (("Left", 1), ("Right", -1)):
    mine = X[:, 0] * s > 0
    a, b, c = (np.array(side(k, s)) for k in ("shoulder", "elbow", "wrist"))
    d = (c - b) / np.linalg.norm(c - b)
    along = ((X - c) @ d)                                  # metres past the wrist
    arm_zone = mine & forearm & (z < .56)
    # hands and fingers are rigid; the bracer / wristband follow the forearm
    only(arm_zone & (along > .012), n + "Hand")
    k = arm_zone & (along > -.03) & (along <= .012)
    t = band(along[k], -.03, .012)[:, None]
    W[k] = 0; W[k, idx[P + n + "Hand"]] = t[:, 0]; W[k, idx[P + n + "ForeArm"]] = 1 - t[:, 0]
    # wide sleeve: only the upper arm moves it, so the elbow bends inside instead of folding the cloth
    u = (c - a) / np.linalg.norm(c - a)
    rel = X - a; tt = rel @ u
    dist = np.linalg.norm(rel - tt[:, None] * u, axis=1)
    sleeve = mine & ~forearm & (ax > .10) & (z > .575) & (z < .73) & (dist > .052)
    fw = W[sleeve, idx[P + n + "ForeArm"]] * .85
    W[sleeve, idx[P + n + "ForeArm"]] -= fw; W[sleeve, idx[P + n + "Arm"]] += fw
    # chunky shoes: rigid sole and boot, small bend at the ball
    boot = mine & (z < .118)
    ball = side("ball", s).y
    t = band(-(X[boot, 1] - ball), -.03, .03)
    W[boot] = 0; W[boot, idx[P + n + "ToeBase"]] = t * .8; W[boot, idx[P + n + "Foot"]] = 1 - t * .8
    sock = mine & (z >= .118) & (z < .15) & (ax < .2)
    t = band(z[sock], .118, .15)
    W[sock] = 0; W[sock, idx[P + n + "Foot"]] = 1 - t; W[sock, idx[P + n + "Leg"]] = t
    # nothing on the legs may follow an arm, and the reverse
    legs = (z < .56) & ~forearm
    for q in ("Shoulder", "Arm", "ForeArm", "Hand"):
        W[legs & mine, idx[P + n + q]] = 0
    other = "Right" if n == "Left" else "Left"
    for q in ("Shoulder", "Arm", "ForeArm", "Hand", "Leg", "Foot", "ToeBase"):
        W[mine, idx[P + other + q]] = 0

s0 = W.sum(1)
print("RIG vertices left without weight", int((s0 < 1e-5).sum()))
for i in np.where(s0 < 1e-5)[0]:
    p = Vector(X[i])
    best = min(arm.data.bones, key=lambda q: ((q.head_local + q.tail_local) / 2 - p).length)
    W[i, idx[best.name]] = 1
W /= W.sum(1, keepdims=True)

# light smoothing along edges, not on rigid parts
rigid = W.max(1) > .999
for _ in range(2):
    acc, cnt = W.copy(), np.ones(len(X))
    np.add.at(acc, ed[:, 0], W[ed[:, 1]]); np.add.at(acc, ed[:, 1], W[ed[:, 0]])
    np.add.at(cnt, ed[:, 0], 1); np.add.at(cnt, ed[:, 1], 1)
    S = acc / cnt[:, None]
    W[~rigid] = S[~rigid]

# ---- 3b. fingers, sleeves, sash ends, hair (moved out of the bones they rode on so far)
def move(rows, src, dst, share):
    """Give `share` of the weight each vertex has on src to dst."""
    d_ = W[rows, idx[src]] * share
    W[rows, idx[src]] -= d_; W[rows, idx[dst]] += d_


def seg(p, a, b):
    ab = b - a
    t_ = ((p - a) @ ab) / (ab @ ab)
    return t_, np.linalg.norm(p - (a + np.clip(t_, 0, 1)[:, None] * ab), axis=1)


for n, s in (("Left", 1), ("Right", -1)):
    H_ = np.where((W[:, idx[P + n + "Hand"]] > .999))[0]
    p = X[H_]
    dist, along1, along2, names = [], [], [], list(FINGER[n])
    for fg in names:
        k0, k1, k2 = (np.array(q) for q in FINGER[n][fg])
        t1, d1 = seg(p, k0, k1); t2, d2 = seg(p, k1, k2)
        dist.append(np.minimum(d1, d2)); along1.append(t1); along2.append(t2)
    dist = np.array(dist); near = dist.argmin(0)
    for j, fg in enumerate(names):
        m_ = near == j
        rows, t1, t2 = H_[m_], along1[j][m_], along2[j][m_]
        a1 = band(t1, .0, .55) if fg != "Thumb" else band(t1, .1, .9)
        a2 = band(t2, -.22, .22)
        h1, f1, f2 = (idx[P + n + "Hand"], idx[P + n + "Hand" + fg + "1"], idx[P + n + "Hand" + fg + "2"])
        W[rows, f2] = a1 * a2; W[rows, f1] = a1 * (1 - a2); W[rows, h1] = 1 - a1
        print("RIG finger", n, fg, "verts", len(rows), "bending", int((a1 > .5).sum()))
    # bare arm and bracer: a clean elbow, so the bracer turns with the forearm in one piece
    b_, c_ = np.array(side("elbow", s)), np.array(side("wrist", s))
    fa = np.where(forearm & (X[:, 0] * s > 0) & (W[:, idx[P + n + "Hand"]] < 1e-4))[0]
    te = (X[fa] - b_) @ (c_ - b_) / ((c_ - b_) @ (c_ - b_))
    fa, te = fa[te < .95], te[te < .95]                    # not the fingers, which left the hand bone above
    t_ = band(te, -.14, .12)
    W[fa] = 0; W[fa, idx[P + n + "ForeArm"]] = t_; W[fa, idx[P + n + "Arm"]] = 1 - t_
    print("RIG arm", n, len(fa), "along the forearm", te.min().round(2), te.max().round(2))
    a_, c_ = np.array(side("shoulder", s)), np.array(side("wrist", s))
    t_, d_ = seg(X, a_, c_)
    cuff = np.where(~forearm & (X[:, 0] * s > .13) & (X[:, 2] > .575 * H) & (d_ > .045) & (t_ > .2) & (t_ < .75))[0]
    share = band(t_[cuff], .26, .5) * band(d_[cuff], .045, .06)
    for q in ("Arm", "ForeArm"):
        move(cuff, P + n + q, "KitsuneSleeve_" + n[0], share)
    print("RIG sleeve", n, len(cuff))

# the two sash ends are their own small pieces of the mesh
for g_ in np.unique(island):
    r_ = np.where(island == g_)[0]
    c_, top, bot = X[r_].mean(0), X[r_, 2].max(), X[r_, 2].min()
    if len(np.unique(inv[r_])) > 20 or not (.05 < c_[0] < .16 and .85 < c_[2] < 1.0 and c_[1] < -.05):
        continue
    W[r_] = 0
    if bot < .86:
        t_ = band(X[r_, 2], .945, .895)
        W[r_, idx["KitsuneSashA1"]] = 1 - t_; W[r_, idx["KitsuneSashA2"]] = t_
    else:
        W[r_, idx["KitsuneSashB"]] = 1
    print("RIG sash end", len(r_), c_.round(3), "z", round(bot, 3), round(top, 3))
# loose hair at the back and top; the mask side and the face stay on the head
hr = np.where((W[:, idx[P + "Head"]] > .999) & (X[:, 2] > 1.42) & (X[:, 0] < .06))[0]
rd = np.linalg.norm(X[hr] - np.array([0, .02, 1.53]), axis=1)
move(hr, P + "Head", "KitsuneHair", .85 * band(rd, .10, .17) * band(X[hr, 1], -.03, .06))
W /= W.sum(1, keepdims=True)
for b_ in arm.data.bones:
    b_.use_deform = True
order = np.argsort(-W, 1)[:, 4:]                       # four bones per vertex, as Unity uses
np.put_along_axis(W, order, 0, 1)
W /= W.sum(1, keepdims=True)

bpy.data.objects.remove(proxy)
for n in bones:
    g = mesh.vertex_groups.new(name=n)
    for i in np.where(W[:, idx[n]] > 1e-4)[0]:
        g.add([int(i)], float(W[i, idx[n]]), "REPLACE")
mesh.parent = arm
mod = mesh.modifiers.new("Armature", "ARMATURE"); mod.object = arm

# ---- 4. export
bpy.ops.object.select_all(action="DESELECT")
arm.select_set(True); mesh.select_set(True); bpy.context.view_layer.objects.active = arm
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "Kitsune.fbx"), use_selection=True, object_types={"ARMATURE", "MESH"},
                         add_leaf_bones=False, axis_forward="-Z", axis_up="Y", apply_scale_options="FBX_SCALE_ALL",
                         mesh_smooth_type="FACE", path_mode="STRIP", bake_anim=False)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "kitsune_rig.blend"))
print("RIG done", len(me.vertices), "verts", len(bones), "bones; test takes:", list(actions))
