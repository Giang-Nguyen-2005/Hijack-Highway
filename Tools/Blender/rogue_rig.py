# Fixes the Meshy Pixel Rogue rig in Blender before rogue_clips.py. Expects Rogue_Armature /
# Rogue_Mesh imported from the Meshy FBX.
# 1. Head, face and hair were split over Head, Neck, the extra headfront bone and even the
#    shoulders/arms, so arm or neck motion smeared the face. They now follow Head only.
# 2. The knees sat ~3 mm behind the hip-ankle line (hyperextended bind pose), so Unity's
#    Humanoid IK on the car roof bent them backward. They move 3 cm forward.
# 3. Hair bones (add_hair_bones below) let the ponytail and bangs swing.
import bpy

ARM = bpy.data.objects['Rogue_Armature']
MESH = bpy.data.objects['Rogue_Mesh']
M = MESH.matrix_world
vg = {g.name: g for g in MESH.vertex_groups}
HEAD = vg['mixamorig:Head']
LIMBS = ('Shoulder', 'Arm')

for v in MESH.data.vertices:
    w = {MESH.vertex_groups[g.group].name: g.weight for g in v.groups}
    hw = w.get('mixamorig:Head', 0) + w.get('headfront', 0)
    if hw <= 0:
        continue
    if (M @ v.co).z > 1.33 and hw / (sum(w.values()) or 1) >= 0.25:
        for n in w:
            if n != 'mixamorig:Head':
                vg[n].remove([v.index])
        HEAD.add([v.index], 1.0, 'REPLACE')
        continue
    if 'headfront' in w:
        HEAD.add([v.index], hw, 'REPLACE')
        vg['headfront'].remove([v.index])
    w = {MESH.vertex_groups[g.group].name: g.weight for g in v.groups}
    if w.get('mixamorig:Head', 0) > 0.3:
        limb = [n for n in w if any(n.endswith(s) for s in LIMBS)]
        if limb:
            HEAD.add([v.index], w['mixamorig:Head'] + sum(w[n] for n in limb), 'REPLACE')
            for n in limb:
                vg[n].remove([v.index])

bpy.context.view_layer.objects.active = ARM
bpy.ops.object.mode_set(mode='EDIT')
for side in ('Left', 'Right'):
    ARM.data.edit_bones['mixamorig:' + side + 'Leg'].head.y -= 0.03  # forward is -Y
bpy.ops.object.mode_set(mode='OBJECT')


# Hair rig: chains from the mesh's hair islands (positions measured on the Meshy model).
# The ponytail sweeps over the right shoulder; its root (first 18% of its length) stays on Head.
from mathutils import Vector
from mathutils.geometry import intersect_point_line

CHAINS = {
    'RogueTail': [(-0.015, 0.007, 1.58), (-0.279, 0.163, 1.522), (-0.179, 0.083, 1.311)],
    'RogueTuft': [(-0.037, -0.037, 1.585), (-0.21, 0.007, 1.638)],
    'RogueBang_R': [(-0.069, -0.132, 1.486), (-0.078, -0.208, 1.216)],
    'RogueBang_L': [(0.028, -0.176, 1.476), (0.083, -0.137, 1.257)],
}


def islands():
    import bmesh
    bm = bmesh.new(); bm.from_mesh(MESH.data); bm.verts.ensure_lookup_table()
    seen, out = set(), []
    for v in bm.verts:
        if v.index in seen:
            continue
        stack, comp = [v], []
        seen.add(v.index)
        while stack:
            x = stack.pop(); comp.append(x.index)
            for e in x.link_edges:
                o = e.other_vert(x)
                if o.index not in seen:
                    seen.add(o.index); stack.append(o)
        out.append(comp)
    return out


def add_hair_bones():
    pts = [M @ v.co for v in MESH.data.vertices]
    isl = islands()
    Ai = ARM.matrix_world.inverted()
    bpy.ops.object.mode_set(mode='EDIT')
    E = ARM.data.edit_bones
    names = {}
    for k, ch in CHAINS.items():
        par, ns = E['mixamorig:Head'], []
        for i in range(len(ch) - 1):
            n = k + str(i + 1) if len(ch) > 2 else k
            b = E.get(n) or E.new(n)
            b.head, b.tail = Ai @ Vector(ch[i]), Ai @ Vector(ch[i + 1])
            b.parent, b.use_connect, b.roll = par, i > 0, 0
            par = b; ns.append(n)
        names[k] = ns
    E['RogueTuft'].parent = E['RogueTail1']
    bpy.ops.object.mode_set(mode='OBJECT')
    # The 42-vertex fan behind the tuft sits beside the ponytail root; it follows RogueTuft.
    tail_root = Vector(CHAINS['RogueTail'][0])
    for c in isl:
        if len(c) == 42:
            for i in c:
                hw = max(0.0, 1 - (pts[i] - tail_root).length / 0.06)
                for g in list(MESH.data.vertices[i].groups):
                    if MESH.vertex_groups[g.group].name != 'mixamorig:Head':
                        MESH.vertex_groups[g.group].remove([i])
                HEAD.add([i], hw, 'REPLACE')
                vg.setdefault('RogueTuft', MESH.vertex_groups.get('RogueTuft') or MESH.vertex_groups.new(name='RogueTuft'))
                vg['RogueTuft'].add([i], 1 - hw, 'REPLACE')
    for k, ns in names.items():
        ch = [Vector(c) for c in CHAINS[k]]
        root = ch[0]
        comp = min((c for c in isl if 40 < len(c) < 200),
                   key=lambda c: min((pts[i] - root).length for i in c))   # island holding the root
        L = [(ch[i + 1] - ch[i]).length for i in range(len(ch) - 1)]
        for n in ns:
            if n not in vg:
                vg[n] = MESH.vertex_groups.new(name=n)
        for i in comp:
            p, best, acc = pts[i], None, 0
            for s in range(len(ch) - 1):
                _, t = intersect_point_line(p, ch[s], ch[s + 1]); t = max(0, min(1, t))
                d = (ch[s] + (ch[s + 1] - ch[s]) * t - p).length
                if best is None or d < best[0]:
                    best = (d, acc + t * L[s])
                acc += L[s]
            u = best[1] / sum(L)
            hw = max(0.0, 1 - u / 0.18)
            for g in list(MESH.data.vertices[i].groups):
                if MESH.vertex_groups[g.group].name != 'mixamorig:Head':
                    MESH.vertex_groups[g.group].remove([i])
            if len(ns) == 1:
                vg[ns[0]].add([i], 1 - hw, 'REPLACE')
            else:
                w2 = max(0, min(1, (best[1] - L[0] + 0.04) / 0.08))
                vg[ns[0]].add([i], (1 - hw) * (1 - w2), 'REPLACE')
                vg[ns[1]].add([i], (1 - hw) * w2, 'REPLACE')
            HEAD.add([i], hw, 'REPLACE')


add_hair_bones()
