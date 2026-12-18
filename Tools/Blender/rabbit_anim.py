"""Procedural rabbit animations (shared IK/pose helpers from chicken_anim.py) for Hijack Highway (Mixamo rig from Meshy).

Character faces -Y, left side is +X, up is +Z (Blender armature space).
Rotations are given in degrees about armature-space axes (X, Y, Z) and
converted to each bone's local rest frame, so values read the same for every bone:
  +X  pitches forward (top of a vertical bone moves toward -Y / front)
  legs: thigh/shin angles are solved by a small 2-bone IK so feet stay planted.
  wings: 'flap' raises both wings (left about -Y, right about +Y).
"""
import bpy, math
from mathutils import Quaternion, Vector, Matrix, Euler

ARM = bpy.data.objects[globals().get('RIG', 'Rabbit_Armature')]
FPS = 30
P = 'mixamorig:'
L1, L2 = 0.27, 0.225  # thigh, shin
REST = {b.name: b.matrix_local.copy() for b in ARM.data.bones}


def q_world(rx=0, ry=0, rz=0):
    return Euler((math.radians(rx), math.radians(ry), math.radians(rz)), 'XYZ').to_quaternion()


def hinge(name, deg):
    """Rotation about the bone's own sagittal hinge: + swings a down-pointing bone backward."""
    b = ARM.data.bones[name]
    d = (b.tail_local - b.head_local).normalized()
    h = Vector((0, -1, 0)).cross(d).normalized()
    return Quaternion(h, math.radians(deg))


ELBOW_HINGE = globals().get('ELBOW_HINGE', False)


def elbow_hinge(side, deg):
    """+deg folds the forearm forward (toward -Y) about the elbow's hinge axis."""
    b = ARM.data.bones[P + side + 'ForeArm']
    d = (b.tail_local - b.head_local).normalized()
    axis = d.cross(Vector((0, -1, 0))).normalized()
    if (Quaternion(axis, 0.3) @ d).y > d.y:
        axis = -axis
    return Quaternion(axis, math.radians(deg))


def to_local(name, q):
    r = REST[name].to_3x3().to_quaternion()
    return r.inverted() @ q @ r


def _rest_angle(name):
    b = ARM.data.bones[name]
    d = b.tail_local - b.head_local
    return math.atan2(d.y, -d.z)


def _len(name):
    b = ARM.data.bones[name]
    d = b.tail_local - b.head_local
    return Vector((0, d.y, d.z)).length


L1, L2 = _len(P + 'LeftUpLeg'), _len(P + 'LeftLeg')


def leg_ik(side, hip_pitch, hip_off, foot):
    """Return (thigh, shin, foot) world-X angles (deg) as local pose values.
    hip_off: world offset of the Hips bone (y, z). foot: world (y, z) of the ankle target."""
    up = REST[P + side + 'UpLeg'].translation
    hips = REST[P + 'Hips'].translation
    # hip joint position after hips pitch about hips head
    rel = Vector((0, up.y - hips.y, up.z - hips.z))
    rel.rotate(Euler((math.radians(hip_pitch), 0, 0)))
    H = Vector((0, hips.y + hip_off[0] + rel.y, hips.z + hip_off[1] + rel.z))
    F = Vector((0, foot[0], foot[1]))
    v = F - H
    D = min(max(v.length, 0.05), L1 + L2 - 0.002)
    tv = math.atan2(v.y, -v.z)  # 0 = straight down, + = toward back
    a = math.acos((L1 * L1 + D * D - L2 * L2) / (2 * L1 * D))
    b = math.acos((L2 * L2 + D * D - L1 * L1) / (2 * L2 * D))
    thigh_w = tv - a   # knee forward
    shin_w = tv + b
    # rotation about +X moves a down-pointing bone toward +Y, same sign as tv
    t0 = _rest_angle(P + side + 'UpLeg'); s0 = _rest_angle(P + side + 'Leg')
    th = math.degrees(thigh_w - t0) - hip_pitch
    sh = math.degrees((shin_w - s0) - (thigh_w - t0))
    ft = -math.degrees(shin_w - s0)  # bring foot back to flat
    return th, sh, ft


_lf = ARM.data.bones[P + 'LeftFoot'].head_local
FOOT_Y = {'Left': _lf.y, 'Right': _lf.y}
FOOT_Z = _lf.z


def pose(p):
    """p: dict with optional keys
       hips: (dy, dz) offset, pitch, yaw, roll
       spine, chest, neck, head: (rx, ry, rz)
       flapL/flapR: wing raise deg, foreL/foreR: forearm extra raise, sweepL/sweepR: wings back(+)
       feet: {'Left': (y, z), 'Right': (y, z)} ankle targets, or legs: {'Left': (thigh, shin, foot)} FK
    Returns {bone: (loc Vector or None, local quaternion)}"""
    out = {}
    hp = p.get('pitch', 0); hy = p.get('yaw', 0); hr = p.get('roll', 0)
    off = p.get('hips', (0, 0))
    hipsq = q_world(hp, hr, hy)
    # Hips location in bone-local space
    r = REST[P + 'Hips'].to_3x3()
    loc = r.inverted() @ Vector((0, off[0], off[1]))
    out[P + 'Hips'] = (loc, to_local(P + 'Hips', hipsq))
    for key, bone in (('spine', 'Spine'), ('chest', 'Spine2'), ('neck', 'Neck'), ('head', 'Head'), ('spine1', 'Spine1')):
        if key in p:
            out[P + bone] = (None, to_local(P + bone, q_world(*p[key])))
    for side, s in (('Left', 1), ('Right', -1)):
        k = side[0]
        flap = p.get('flap' + k, p.get('flap', 0))
        fore = p.get('fore' + k, p.get('fore', 0))
        sweep = p.get('sweep' + k, p.get('sweep', 0))
        hand = p.get('hand' + k, p.get('hand', 0))
        # raise: left wing about -Y, right about +Y; sweep back: about Z
        aq = q_world(-sweep * 0.3, -s * flap, s * sweep)
        tw = p.get('twist' + k, p.get('twist', 0))  # roll the upper arm about itself (+ elbow points back)
        if tw:
            ab = ARM.data.bones[P + side + 'Arm']
            aq = aq @ Quaternion((ab.tail_local - ab.head_local).normalized(), math.radians(s * tw))
        out[P + side + 'Arm'] = (None, to_local(P + side + 'Arm', aq))
        elbow = p.get('elbow' + k, p.get('elbow', 0))  # + bends the forearm forward
        if ELBOW_HINGE:
            # Humanoid forearms only bend about the elbow hinge (plus twist); any other rotation
            # is dropped by Unity's retarget, so bend about the hinge of the rest arm.
            fq = q_world(0, -s * fore, s * sweep * 0.3) @ elbow_hinge(side, elbow)
        else:
            fq = q_world(0, -s * fore, s * sweep * 0.3 - s * elbow)
        out[P + side + 'ForeArm'] = (None, to_local(P + side + 'ForeArm', fq))
        out[P + side + 'Hand'] = (None, to_local(P + side + 'Hand', q_world(0, -s * hand, 0)))
        if 'feet' in p and side in p['feet']:
            fy, fz = p['feet'][side]
            th, sh, ft = leg_ik(side, hp, off, (fy, fz))
        elif 'legs' in p and side in p['legs']:
            th, sh, ft = p['legs'][side]
        else:
            th, sh, ft = leg_ik(side, hp, off, (FOOT_Y[side], FOOT_Z))
        spread = p.get('spread', 0) * s  # + moves the knee outward
        # Bend each leg about its own hinge. The Meshy rabbit stands with legs angled outward,
        # and bending about the world X axis added thigh twist that Unity's Humanoid retarget
        # turned into knees splayed sideways.
        out[P + side + 'UpLeg'] = (None, to_local(P + side + 'UpLeg', q_world(0, -spread, 0) @ hinge(P + side + 'UpLeg', th)))
        out[P + side + 'Leg'] = (None, to_local(P + side + 'Leg', hinge(P + side + 'Leg', sh)))
        toe = p.get('toe' + k, 0)
        out[P + side + 'Foot'] = (None, to_local(P + side + 'Foot', hinge(P + side + 'Leg', ft + p.get('footextra' + k, 0))))
        out[P + side + 'ToeBase'] = (None, to_local(P + side + 'ToeBase', q_world(toe, 0, 0)))
    # ears: (rx, ry, rz) about armature axes; +X tips them forward, -X lays them back
    for side in ('L', 'R'):
        n = 'RabbitEar_' + side
        if n in REST and ('ear' + side in p or 'ear' in p):
            out[n] = (None, to_local(n, q_world(*p.get('ear' + side, p.get('ear')))))
    for n, rot in p.get('bones', {}).items():
        out[n] = (None, to_local(n, q_world(*rot)))
    return out


def build(name, keys, loop=True):
    """keys: list of (frame, posedict). For loops, the first pose is repeated at the end frame."""
    act = bpy.data.actions.get(name)
    if act:
        bpy.data.actions.remove(act)
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    ARM.animation_data_create()
    ARM.animation_data.action = act
    for pb in ARM.pose.bones:
        pb.rotation_mode = 'QUATERNION'
    prev = {}
    for frame, p in keys:
        data = pose(p)
        for bn, (loc, q) in list(data.items()):
            if bn in prev and prev[bn].dot(q) < 0:
                q = -q
                data[bn] = (loc, q)
            prev[bn] = q
        for pb in ARM.pose.bones:
            pb.location = (0, 0, 0)
            pb.rotation_quaternion = (1, 0, 0, 0)
        for bn, (loc, q) in data.items():
            pb = ARM.pose.bones[bn]
            if loc is not None:
                pb.location = loc
            pb.rotation_quaternion = q
        for pb in ARM.pose.bones:
            pb.keyframe_insert('rotation_quaternion', frame=frame, group=pb.name)
            if pb.name == P + 'Hips':
                pb.keyframe_insert('location', frame=frame, group=pb.name)
    act.frame_range = (keys[0][0], keys[-1][0])
    # make loops seamless: keep quaternion signs continuous
    for fc in act.fcurves:
        for kp in fc.keyframe_points:
            kp.interpolation = 'BEZIER'
    return act


def lerp_pose(a, b, t):
    out = {}
    for k in set(a) | set(b):
        va, vb = a.get(k), b.get(k)
        if va is None: out[k] = vb; continue
        if vb is None: out[k] = va; continue
        if isinstance(va, dict):
            out[k] = {s: tuple(x + (y - x) * t for x, y in zip(va[s], vb[s])) for s in va}
        elif isinstance(va, tuple):
            out[k] = tuple(x + (y - x) * t for x, y in zip(va, vb))
        else:
            out[k] = va + (vb - va) * t
    return out
