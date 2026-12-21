# Checks for ember_select.py on the real skinned mesh (run in Blender after building the clips):
#   penetration(): how deep the hands and forearms go into the trousers/hips, per frame (signed distance
#                  to the posed trouser surface, from the evaluated mesh, not from bone capsules).
#   smoothness():  per-frame speed and acceleration of the wrists and elbows; spikes in acceleration are
#                  what reads as a hitch.
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

P = 'mixamorig:'
LEG_BONES = {P + n for n in ('Hips', 'LeftUpLeg', 'RightUpLeg', 'LeftLeg', 'RightLeg')}


def _groups(obj):
    gi = {g.index: g.name for g in obj.vertex_groups}
    dom = []
    for v in obj.data.vertices:
        dom.append(gi.get(max(v.groups, key=lambda e: e.weight).group, '') if v.groups else '')
    return dom


def penetration(action, frames, sides=('Right', 'Left')):
    arm = bpy.data.objects['Ember_Armature']
    obj = bpy.data.objects['Ember_LowPoly']
    dom = _groups(obj)
    hand_sets = {s: {i for i, n in enumerate(dom) if n.startswith(P + s + 'Hand') or n == P + s + 'ForeArm'} for s in sides}
    leg_faces = [p.index for p in obj.data.polygons if sum(dom[v] in LEG_BONES for v in p.vertices) == len(p.vertices)]
    arm.animation_data.action = bpy.data.actions[action]
    dg = bpy.context.evaluated_depsgraph_get()
    out = {s: [] for s in sides}
    for f in frames:
        bpy.context.scene.frame_set(f)
        ev = obj.evaluated_get(dg)
        me = ev.to_mesh()
        co = [obj.matrix_world @ v.co for v in me.vertices]
        tris = [tuple(me.polygons[i].vertices) for i in leg_faces]
        bvh = BVHTree.FromPolygons(co, tris)
        for s in sides:
            worst = 0.0
            for i in hand_sets[s]:
                hit = bvh.find_nearest(co[i])
                if hit[0] is None:
                    continue
                loc, nrm, _, dist = hit
                if dist < 0.05 and (co[i] - loc).dot(nrm) < 0:
                    worst = max(worst, dist)
            out[s].append(worst)
        ev.to_mesh_clear()
    return out


def smoothness(poses, pt, names=('RightHand', 'RightForeArm', 'LeftHand', 'LeftForeArm'), loop=False):
    """Per joint: max speed (m/s) and max acceleration (m/s^2) with the frame where it peaks."""
    rep = {}
    n = len(poses)
    for nm in names:
        p = [pt(q, nm) for q in poses]
        vmax = amax = (0.0, 0)
        for f in range(1, n - 1):
            v = (p[f + 1] - p[f - 1]).length * 15.0
            a = (p[f + 1] - 2 * p[f] + p[f - 1]).length * 900.0
            vmax = max(vmax, (round(v, 2), f)); amax = max(amax, (round(a, 1), f))
        rep[nm] = dict(speed=vmax, accel=amax)
    return rep


def accel_curve(poses, pt, name):
    p = [pt(q, name) for q in poses]
    return [round((p[f + 1] - 2 * p[f] + p[f - 1]).length * 900.0, 1) for f in range(1, len(p) - 1)]


# ---------------------------------------------------------------- fast trouser test for pose search
class TrouserProfile:
    """x-extent of each trouser leg per 2 cm (z, y) cell, from the evaluated mesh at the current frame.
    A hand vertex is 'inside' when it falls within its leg's x-extent (grown by margin) in its cell."""
    def __init__(self, margin=0.015, cell=0.02):
        obj = bpy.data.objects['Ember_LowPoly']
        dom = _groups(obj)
        dg = bpy.context.evaluated_depsgraph_get()
        ev = obj.evaluated_get(dg)
        me = ev.to_mesh()
        self.cell, self.margin = cell, margin
        self.ext = {}
        for i, v in enumerate(me.vertices):
            if dom[i] not in LEG_BONES:
                continue
            w = obj.matrix_world @ v.co
            if not 0.45 < w.z < 1.0:
                continue
            side = 'L' if w.x > 0.02 else 'R'
            for dz in (-1, 0, 1):
                for dy in (-1, 0, 1):
                    k = (side, int(w.z // cell) + dz, int(w.y // cell) + dy)
                    lo, hi = self.ext.get(k, (1e9, -1e9))
                    self.ext[k] = (min(lo, w.x), max(hi, w.x))
        ev.to_mesh_clear()
        self.dom = dom
        self.rest = [v.co.copy() for v in obj.data.vertices]

    def depth(self, pose, rest_mats, side):
        """Deepest hand/forearm vertex (m) inside the trouser leg on that side; 0 when clear."""
        pre = P + side
        worst = 0.0
        sk = 'L' if side == 'Left' else 'R'
        for i, n in enumerate(self.dom):
            if not (n.startswith(pre + 'Hand') or n == pre + 'ForeArm'):
                continue
            w = pose[n] @ rest_mats[n] @ self.rest[i]
            k = (sk, int(w.z // self.cell), int(w.y // self.cell))
            if k not in self.ext:
                continue
            lo, hi = self.ext[k]
            lo -= self.margin; hi += self.margin
            if lo < w.x < hi:
                worst = max(worst, min(w.x - lo, hi - w.x))
        return worst
