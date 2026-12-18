"""One-time rig fixes for the Meshy Rabbit Runner, run in Blender before rabbit_clips.py.

Expects the imported objects renamed to Rabbit_Armature / Rabbit_Mesh.
1. Adds RabbitEar_L/R (parented to Head) and weights the ears to them.
   The left ear is a loose 68-vertex island; the right ear is part of the main shell.
2. Re-weights the cross-body bag and its buckle to the torso only. Meshy had them on
   RightUpLeg and RightForeArm, so the bag stretched whenever a leg kicked or an arm rose.
"""
import bpy, bmesh
from mathutils import Vector

arm = bpy.data.objects['Rabbit_Armature']
mesh = bpy.data.objects['Rabbit_Mesh']
P = [mesh.matrix_world @ v.co for v in mesh.data.vertices]


def islands():
    bm = bmesh.new(); bm.from_mesh(mesh.data); bm.verts.ensure_lookup_table()
    isl, cid = {}, 0
    for v in bm.verts:
        if v.index in isl: continue
        st = [v]; isl[v.index] = cid
        while st:
            x = st.pop()
            for e in x.link_edges:
                o = e.other_vert(x)
                if o.index not in isl: isl[o.index] = cid; st.append(o)
        cid += 1
    sizes = {}
    for c in isl.values(): sizes[c] = sizes.get(c, 0) + 1
    return isl, sizes


def smooth(e0, e1, x):
    t = min(max((x - e0) / (e1 - e0), 0), 1)
    return t * t * (3 - 2 * t)


isl, sizes = islands()
main = max(sizes, key=sizes.get)
ear_l = [i for i, c in isl.items() if sizes[c] == 68]
ear_r = [i for i, c in isl.items() if c == main and P[i].z > 1.50 and P[i].x < -0.03 and P[i].y < 0.0]

# --- ear bones ---
for o in bpy.context.view_layer.objects: o.select_set(False)
arm.select_set(True); bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='EDIT')
inv = arm.matrix_world.inverted()
for name, head, tail in (('RabbitEar_L', (0.069, -0.053, 1.515), (0.10, -0.12, 1.66)),
                         ('RabbitEar_R', (-0.075, -0.055, 1.516), (-0.097, -0.101, 1.70))):
    b = arm.data.edit_bones.get(name) or arm.data.edit_bones.new(name)
    b.head = inv @ Vector(head); b.tail = inv @ Vector(tail)
    b.parent = arm.data.edit_bones['mixamorig:Head']; b.use_connect = False; b.use_deform = True; b.roll = 0
bpy.ops.object.mode_set(mode='OBJECT')
for name, idx, (z0, z1) in (('RabbitEar_L', ear_l, (1.505, 1.545)), ('RabbitEar_R', ear_r, (1.52, 1.565))):
    vg = mesh.vertex_groups.get(name) or mesh.vertex_groups.new(name=name)
    for i in idx:
        w = smooth(z0, z1, P[i].z)
        if w <= 0: continue
        for g in mesh.data.vertices[i].groups:
            if g.group != vg.index: g.weight *= (1 - w)
        vg.add([i], w, 'REPLACE')

# --- bag to torso ---
keep = {'mixamorig:Hips', 'mixamorig:Spine', 'mixamorig:Spine1', 'mixamorig:Spine2', 'mixamorig:Neck',
        'mixamorig:LeftShoulder', 'mixamorig:RightShoulder'}
groups = {g.name: g for g in mesh.vertex_groups}
names = {g.index: g.name for g in mesh.vertex_groups}
bag = [i for i, c in isl.items() if sizes[c] in (246, 17) and 0.7 < P[i].z < 1.3]
for i in bag:
    w = {names[g.group]: g.weight for g in mesh.data.vertices[i].groups if g.weight > 0}
    drop = [n for n in w if n not in keep]
    if not drop: continue
    kept = {n: x for n, x in w.items() if n in keep}
    z = P[i].z
    torso = ('mixamorig:Hips' if z < 0.85 else 'mixamorig:Spine' if z < 0.95 else
             'mixamorig:Spine1' if z < 1.08 else 'mixamorig:Spine2')
    kept[torso] = kept.get(torso, 0) + sum(w[n] for n in drop)
    total = sum(kept.values())
    for n in drop: groups[n].remove([i])
    for n, x in kept.items(): groups[n].add([i], x / total, 'REPLACE')
print('ears', len(ear_l), len(ear_r), 'bag', len(bag))
