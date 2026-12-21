# Ember Gearheart goggles bone (run in Blender after ember_lowpoly.py, ember_bake.py and the lens material).
# Adds EmberGoggles under Head with its root at the strap's pivot over the ears, and moves the lenses, the
# frame and the front of the strap onto it, so a lobby clip can pull the goggles from the forehead down over
# the eyes and push them back up. The weight fades out along the strap towards the ears; the back of the
# strap and all the hair stay on Head. Re-running rebuilds the bone and the weights from Head.
import bpy, math
import numpy as np
from mathutils import Vector

ARM = bpy.data.objects['Ember_Armature']
MESH = bpy.data.objects['Ember_LowPoly']
P = 'mixamorig:'
BONE = 'EmberGoggles'
PIVOT = Vector((0.02, 0.015, 1.535))     # strap anchors just above the ears
TIP = Vector((0.02, -0.125, 1.625))      # bridge of the goggles at rest (on the forehead)
FRONT_FULL, FRONT_ZERO = 38.0, 96.0      # strap weight vs horizontal angle from her front (deg)
FRAME_RADIUS = 0.055                     # dark faces this close to a lens are frame (weight 1)
EYE_BOX = dict(z=(1.44, 1.535), y_max=-0.045, x_abs=0.10)   # eyelashes/brows are dark too: never goggles


def add_bone():
    vl = bpy.context.view_layer
    prev = vl.objects.active
    mode = bpy.context.mode
    if mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    ARM.hide_set(False)
    vl.objects.active = ARM
    bpy.ops.object.mode_set(mode='EDIT')
    eb = ARM.data.edit_bones
    b = eb.get(BONE) or eb.new(BONE)
    b.head = PIVOT; b.tail = TIP
    b.roll = 0
    b.parent = eb[P + 'Head']
    b.use_connect = False
    b.use_deform = True
    bpy.ops.object.mode_set(mode='OBJECT')
    vl.objects.active = prev


def _face_colour(img, uvl):
    W = img.size[0]
    px = np.array(img.pixels[:], dtype=np.float32).reshape(W, W, 4)
    out = {}
    for p in MESH.data.polygons:
        u = sum((uvl[i].uv for i in p.loop_indices), uvl[p.loop_indices[0]].uv * 0) / len(p.loop_indices)
        out[p.index] = px[int(u.y * (W - 1)), int(u.x * (W - 1)), :3]
    return out


def goggle_weights():
    me = MESH.data
    lens_slots = {i for i, m in enumerate(me.materials) if m and m.name == 'Ember_Lens'}
    col = _face_colour(bpy.data.images['Color_Baked'], me.uv_layers['UV_Bake'].data)
    lens = [p for p in me.polygons if p.material_index in lens_slots]
    lens_pts = [p.center.copy() for p in lens]
    w = {}
    for p in lens:
        for v in p.vertices:
            w[v] = 1.0
    for p in me.polygons:
        c = p.center
        if p.material_index in lens_slots or c.z < 1.44 or col[p.index].max() >= 0.32:
            continue
        if EYE_BOX['z'][0] < c.z < EYE_BOX['z'][1] and c.y < EYE_BOX['y_max'] and abs(c.x - 0.02) < EYE_BOX['x_abs']:
            continue
        near = min((c - q).length for q in lens_pts)
        if near < FRAME_RADIUS:
            ww = 1.0
        else:
            th = abs(math.degrees(math.atan2(c.x - PIVOT.x, -(c.y - PIVOT.y))))
            t = (th - FRONT_FULL) / (FRONT_ZERO - FRONT_FULL)
            t = max(0.0, min(1.0, t))
            ww = 1 - t * t * (3 - 2 * t)
        if ww <= 0:
            continue
        for v in p.vertices:
            w[v] = max(w.get(v, 0.0), ww)
    return w


def apply_weights():
    me = MESH.data
    w = goggle_weights()
    vg = MESH.vertex_groups.get(BONE)
    if vg:                                   # give earlier goggle weight back to Head
        head = MESH.vertex_groups[P + 'Head']
        for v in me.vertices:
            for g in v.groups:
                if g.group == vg.index and g.weight > 0:
                    head.add([v.index], g.weight, 'ADD')
        MESH.vertex_groups.remove(vg)
    vg = MESH.vertex_groups.new(name=BONE)
    names = {g.index: g.name for g in MESH.vertex_groups}
    for vi, ww in w.items():
        v = me.vertices[vi]
        for g in v.groups:
            if g.group != vg.index:
                MESH.vertex_groups[names[g.group]].add([vi], g.weight * (1 - ww), 'REPLACE')
        vg.add([vi], ww, 'REPLACE')
    return len(w), sum(1 for x in w.values() if x >= 0.999)


def run():
    add_bone()
    return apply_weights()
