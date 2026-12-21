# Character-select clips for Pixel Rogue (run in Blender after rogue_rig.py).
#   Rogue_SelectIntro: 90 frames (3.0 s) landing, ponytail flip + 360 spin, finger gun, settle.
#   Rogue_SelectIdle : 120 frames (4.0 s) seamless loop; its frame 0 equals the intro's last frame.
# Everything is computed as pose-space matrices (no Blender constraints): analytic two-bone IK
# for arms and legs bends knees and elbows only about their hinge, planted feet are locked in
# world space, the ponytail is a damped spring driven by head motion. Then keys are baked.
import bpy, math
from mathutils import Vector, Quaternion, Matrix

ARM = bpy.data.objects[globals().get('ARM_NAME', 'Rogue_Armature')]   # chicken_select.py reuses this solver
P = 'mixamorig:'
REST = {b.name: b.matrix_local.copy() for b in ARM.data.bones}
PARENT = {b.name: (b.parent.name if b.parent else None) for b in ARM.data.bones}
ORDER = [b.name for b in ARM.data.bones]          # parents come before children
FWD, UP, LAT = Vector((0, -1, 0)), Vector((0, 0, 1)), Vector((1, 0, 0))   # her front, up, her left


def head(n):
    return REST[P + n].translation.copy() if (P + n) in REST else REST[n].translation.copy()


def rad(d):
    return math.radians(d)


def rz(d):
    return Quaternion(UP, rad(d))


def ease(t):                       # smootherstep: zero velocity and acceleration at both ends
    t = max(0.0, min(1.0, t))
    return t * t * t * (t * (6 * t - 15) + 10)


def lerp(a, b, t):
    if isinstance(a, (int, float)):
        return a + (b - a) * t
    return type(a)(x + (y - x) * t for x, y in zip(a, b))


def _pchip1(fr, vals, f):
    """Monotone cubic (Fritsch-Carlson) through the keys: velocity stays continuous through a key,
    so the motion only comes to rest where it reverses or where two keys hold the same value."""
    n = len(fr)
    if f <= fr[0]:
        return vals[0]
    if f >= fr[-1]:
        return vals[-1]
    h = [fr[i + 1] - fr[i] for i in range(n - 1)]
    d = [(vals[i + 1] - vals[i]) / h[i] for i in range(n - 1)]
    m = [0.0] * n                                   # first and last keys start/end at rest
    for i in range(1, n - 1):
        if d[i - 1] * d[i] > 0:
            w1, w2 = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]
            m[i] = (w1 + w2) / (w1 / d[i - 1] + w2 / d[i])
    i = max(k for k in range(n - 1) if fr[k] <= f)
    t = (f - fr[i]) / h[i]
    t2, t3 = t * t, t * t * t
    return ((2 * t3 - 3 * t2 + 1) * vals[i] + (t3 - 2 * t2 + t) * h[i] * m[i]
            + (-2 * t3 + 3 * t2) * vals[i + 1] + (t3 - t2) * h[i] * m[i + 1])


def spline(keys, f):
    fr = [k[0] for k in keys]
    v0 = keys[0][1]
    if isinstance(v0, (tuple, list)):
        return tuple(_pchip1(fr, [k[1][c] for k in keys], f) for c in range(len(v0)))
    return _pchip1(fr, [k[1] for k in keys], f)


def channel(keys, f):
    """keys: [(frame, value)]. Spline through the keys (was: eased stop at every key)."""
    return spline(keys, f)


# ---------------------------------------------------------------- rig measurements
L_THIGH = (head('LeftLeg') - head('LeftUpLeg')).length
L_SHIN = (head('LeftFoot') - head('LeftLeg')).length
L_UPARM = (head('LeftForeArm') - head('LeftArm')).length
L_FORE = (head('LeftHand') - head('LeftForeArm')).length
ANKLE_FROM_BALL = {s: head(s + 'Foot') - head(s + 'ToeBase') for s in ('Left', 'Right')}
HEEL_DROP = head('LeftFoot').z                      # ankle height with the sole flat
HIPS_REST = head('Hips')
REST_TOE_OUT = {s: math.degrees(math.atan2((head(s + 'ToeBase') - head(s + 'Foot')).x,
                                           -(head(s + 'ToeBase') - head(s + 'Foot')).y)) for s in ('Left', 'Right')}


def rot(name):
    return REST[name].to_quaternion()


# ---------------------------------------------------------------- two-bone IK
def two_bone(root, target, pole, l1, l2):
    d = target - root
    dist = min(d.length, (l1 + l2) * 0.9995)
    dn = d.normalized()
    a = (l1 * l1 + dist * dist - l2 * l2) / (2 * l1 * dist)
    a = max(-1.0, min(1.0, a))
    off = pole - root
    perp = (off - dn * off.dot(dn))
    if perp.length < 1e-6:
        perp = Vector((0, 0, 1)) - dn * dn.z
    perp.normalize()
    joint = root + dn * (l1 * a) + perp * (l1 * math.sqrt(1 - a * a))
    end = root + dn * dist
    two_bone.hinge = dn.cross(perp).normalized()      # continuous even when the limb is straight
    return joint, end


def frame_rot(d, h):
    d = d.normalized(); h = (h - d * h.dot(d)).normalized(); c = d.cross(h)
    return Matrix((d, h, c)).transposed()


def limb_rot(rest_root, rest_joint, rest_end, rest_hinge, root, joint, end, hinge):
    """Rotations (armature space) taking the rest upper/lower bones onto the solved chain,
    both sharing the hinge axis so the joint bends only about it."""
    R1 = frame_rot(joint - root, hinge) @ frame_rot(rest_joint - rest_root, rest_hinge).inverted()
    R2 = frame_rot(end - joint, hinge) @ frame_rot(rest_end - rest_joint, rest_hinge).inverted()
    return R1.to_quaternion(), R2.to_quaternion()


def rest_hinge(upper, lower, end, pole_dir):
    d = head(lower) - head(upper)
    return d.cross(pole_dir).normalized()


HINGE_ARM = {s: rest_hinge(s + 'Arm', s + 'ForeArm', s + 'Hand', -FWD) for s in ('Left', 'Right')}
HINGE_LEG = {s: rest_hinge(s + 'UpLeg', s + 'Leg', s + 'Foot', FWD) for s in ('Left', 'Right')}


# ---------------------------------------------------------------- fingers
def palm_normal(side):
    acc = Vector()
    for f in ('Index', 'Middle', 'Ring', 'Pinky'):
        if any(P + side + 'Hand' + f + j not in REST for j in '123'):
            continue
        a, b, c = head(side + 'Hand' + f + '1'), head(side + 'Hand' + f + '2'), head(side + 'Hand' + f + '3')
        d = (b - a).normalized()
        acc += ((c - b) - d * (c - b).dot(d))
    if acc.length < 1e-6:                    # straight two-bone fingers (chicken wing): palm faces the body
        hb = ARM.data.bones[P + side + 'Hand']
        d = (hb.tail_local - hb.head_local).normalized()
        acc = Vector((-1 if side == 'Left' else 1, 0, 0))
        acc -= d * acc.dot(d)
    return acc.normalized()


PALM = {s: palm_normal(s) for s in ('Left', 'Right')}


def curl_axis(side, bone):
    b = ARM.data.bones[P + bone]
    d = (b.tail_local - b.head_local).normalized()
    return d.cross(PALM[side]).normalized()          # + curls the tip toward the palm


# Finger presets: per finger curl (deg per joint, 3 joints). Thumb: curl toward palm.
HANDS = {
    'relaxed': dict(Index=(8, 14, 10), Middle=(12, 18, 12), Ring=(15, 20, 13), Pinky=(18, 22, 14), Thumb=(4, 8, 6)),
    'open': dict(Index=(0, 4, 3), Middle=(2, 6, 4), Ring=(4, 8, 5), Pinky=(5, 8, 6), Thumb=(-6, 0, 0)),
    'spread': dict(Index=(-4, 2, 2), Middle=(-2, 3, 2), Ring=(0, 4, 3), Pinky=(0, 5, 4), Thumb=(-10, -4, 0)),
    'fist': dict(Index=(70, 85, 55), Middle=(75, 90, 55), Ring=(78, 90, 55), Pinky=(80, 90, 55), Thumb=(25, 30, 20)),
    'gun': dict(Index=(-2, 0, 0), Middle=(75, 90, 55), Ring=(78, 90, 55), Pinky=(80, 90, 55), Thumb=(-18, -8, 0)),
    'flick': dict(Index=(-6, -2, 0), Middle=(-4, 0, 0), Ring=(-2, 2, 2), Pinky=(0, 3, 3), Thumb=(-8, 0, 0)),
}


def hand_curls(spec):
    """spec: preset name or (spec_a, spec_b, t) blend, nested blends allowed."""
    if isinstance(spec, str):
        return HANDS[spec]
    a, b, t = spec
    ca, cb = hand_curls(a), hand_curls(b)
    return {k: lerp(ca[k], cb[k], t) for k in ca}


# ---------------------------------------------------------------- pose solve
def spherical(abd, fwd, side):
    """Direction from the shoulder: fwd raise (0 down, 90 forward), abd raise (0 down, 90 out)."""
    v = Quaternion(LAT, -rad(fwd)) @ Vector((0, 0, -1))   # swing forward (toward -Y)
    v = Quaternion(FWD, side * rad(abd)) @ v               # swing out to her side
    return v.normalized()


def solve(p):
    """p: pose parameters (see IDLE). Returns pose-space matrices for every bone."""
    pose = {}
    yaw, pitch, roll = p['yaw'], p['pitch'], p['roll']
    Rh = rz(yaw) @ Quaternion(LAT, rad(-pitch)) @ Quaternion(FWD, rad(roll))
    pivot = Vector(p.get('pivot', (0, 0, 0)))
    hip_pos = HIPS_REST + Vector(p['hips'])
    hip_pos = pivot + rz(p.get('orbit', 0)) @ (hip_pos - pivot)
    pose[P + 'Hips'] = Matrix.Translation(hip_pos) @ (Rh @ rot(P + 'Hips')).to_matrix().to_4x4()

    def follow(name, extra=Quaternion()):
        par = PARENT[name]
        m = pose[par] @ REST[par].inverted() @ REST[name]
        loc = m.translation.copy()
        world_rot = Rh_acc[par] @ extra
        Rh_acc[name] = world_rot
        pose[name] = Matrix.Translation(loc) @ (world_rot @ rot(name)).to_matrix().to_4x4()

    Rh_acc = {P + 'Hips': Rh}
    bend, side_b, twist = p['spine']                  # total degrees, split evenly
    for n in ('Spine', 'Spine1', 'Spine2'):
        follow(P + n, rz(twist / 3) @ Quaternion(LAT, rad(-bend / 3)) @ Quaternion(FWD, rad(side_b / 3)))
    nyaw, nnod, ntilt = p['head']
    bob = p.get('bob', 0)                             # neck pitches forward, head counter-rotates: slides the head
    follow(P + 'Neck', rz(nyaw * 0.4) @ Quaternion(LAT, rad(-nnod * 0.4 + bob)) @ Quaternion(FWD, rad(ntilt * 0.4)))
    follow(P + 'Head', rz(nyaw * 0.6) @ Quaternion(LAT, rad(-nnod * 0.6 - bob)) @ Quaternion(FWD, rad(ntilt * 0.6)))
    chest = Rh_acc[P + 'Spine2']

    for side, s in (('Left', 1), ('Right', -1)):
        k = side[0]
        a = p['arm' + k]
        follow(P + side + 'Shoulder', Quaternion(FWD, rad(-s * a.get('shrug', 0))))
        sh = pose[P + side + 'Shoulder'] @ REST[P + side + 'Shoulder'].inverted() @ REST[P + side + 'Arm']
        root = sh.translation
        if 'target' in a:
            target = Vector(a['target'])
        elif 'ctarget' in a:                          # offset from the shoulder, in chest space
            target = root + chest @ Vector(a['ctarget'])
        else:
            reach = (L_UPARM + L_FORE) * a.get('reach', 0.97)
            target = root + chest @ spherical(a['abd'], a['fwd'], s) * reach
        pole = root + chest @ Vector(a.get('pole', (s * 0.15, 0.5, -0.15)))
        joint, end = two_bone(root, target, pole, L_UPARM, L_FORE)
        hinge = two_bone.hinge
        R1, R2 = limb_rot(head(side + 'Arm'), head(side + 'ForeArm'), head(side + 'Hand'),
                          HINGE_ARM[side], root, joint, end, hinge)
        tw = Quaternion((end - joint).normalized(), rad(s * a.get('twist', 0)))
        R2 = tw @ R2
        pose[P + side + 'Arm'] = Matrix.Translation(root) @ (R1 @ rot(P + side + 'Arm')).to_matrix().to_4x4()
        pose[P + side + 'ForeArm'] = Matrix.Translation(joint) @ (R2 @ rot(P + side + 'ForeArm')).to_matrix().to_4x4()
        Rh_acc[P + side + 'ForeArm'] = R2
        wf, ws = a.get('wrist', (0, 0))
        flex = Quaternion(R2 @ HINGE_ARM[side], rad(wf))
        sideb = Quaternion(R2 @ PALM[side], rad(ws))
        Rhand = flex @ sideb @ R2
        Rh_acc[P + side + 'Hand'] = Rhand
        pose[P + side + 'Hand'] = Matrix.Translation(end) @ (Rhand @ rot(P + side + 'Hand')).to_matrix().to_4x4()
        curls = hand_curls(a.get('hand', 'relaxed'))
        for f, (c1, c2, c3) in curls.items():
            for j, c in zip('123', (c1, c2, c3)):
                n = P + side + 'Hand' + f + j
                if n not in REST:                         # rigs with fewer finger joints
                    continue
                par = PARENT[n]
                ax = Rh_acc[par] @ curl_axis(side, side + 'Hand' + f + j)
                Rh_acc[n] = Quaternion(ax, rad(c)) @ Rh_acc[par]
                m = pose[par] @ REST[par].inverted() @ REST[n]
                pose[n] = Matrix.Translation(m.translation) @ (Rh_acc[n] @ rot(n)).to_matrix().to_4x4()

    for side, s in (('Left', 1), ('Right', -1)):
        k = side[0]
        ft = p['foot' + k]
        ball = Vector(ft['ball'])
        fyaw = ft['yaw']                                 # absolute toe-out in degrees (+ = outward)
        Ry = rz(s * (fyaw - s * REST_TOE_OUT[side]) + ft.get('turn', 0))
        lat = Ry @ LAT
        heel = Quaternion(lat, rad(ft.get('heel', 0)))   # + lifts the heel, pivoting on the ball
        Rfoot = heel @ Ry
        ankle = ball + Rfoot @ ANKLE_FROM_BALL[side]
        hipj = (pose[P + 'Hips'] @ REST[P + 'Hips'].inverted() @ REST[P + side + 'UpLeg']).translation
        toe_rest = head(side + 'ToeBase') - head(side + 'Foot')
        knee_dir = Ry @ Vector((toe_rest.x, toe_rest.y, 0)).normalized()   # kneecap over the toes
        pole = hipj + (ankle - hipj) * 0.5 + knee_dir * 0.6
        joint, end = two_bone(hipj, ankle, pole, L_THIGH, L_SHIN)
        hinge = two_bone.hinge
        R1, R2 = limb_rot(head(side + 'UpLeg'), head(side + 'Leg'), head(side + 'Foot'),
                          HINGE_LEG[side], hipj, joint, end, hinge)
        pose[P + side + 'UpLeg'] = Matrix.Translation(hipj) @ (R1 @ rot(P + side + 'UpLeg')).to_matrix().to_4x4()
        pose[P + side + 'Leg'] = Matrix.Translation(joint) @ (R2 @ rot(P + side + 'Leg')).to_matrix().to_4x4()
        pose[P + side + 'Foot'] = Matrix.Translation(end) @ (Rfoot @ rot(P + side + 'Foot')).to_matrix().to_4x4()
        toe = Quaternion(lat, rad(-ft.get('heel', 0) * ft.get('toe_flat', 1.0) - ft.get('toe_up', 0))) @ Rfoot
        m = pose[P + side + 'Foot'] @ REST[P + side + 'Foot'].inverted() @ REST[P + side + 'ToeBase']
        pose[P + side + 'ToeBase'] = Matrix.Translation(m.translation) @ (toe @ rot(P + side + 'ToeBase')).to_matrix().to_4x4()
        Rh_acc[P + side + 'ToeBase'] = toe

    # Hair: spring angles relative to the head (lift, swing), bangs follow at a smaller scale.
    lift, swing = p.get('hair', (0, 0))
    hr = Rh_acc[P + 'Head']
    for n, sc in (('RogueTail1', 0.6), ('RogueTail2', 1.0), ('RogueBang_L', 0.35), ('RogueBang_R', 0.35)):
        if n not in REST:
            continue
        par = PARENT[n]
        q = hr @ Quaternion(LAT, rad(lift * sc)) @ Quaternion(FWD, rad(swing * sc))
        if n == 'RogueTail2':
            q = Rh_acc['RogueTail1'] @ Quaternion(LAT, rad(lift * 0.4)) @ Quaternion(FWD, rad(swing * 0.4))
        Rh_acc[n] = q
        m = pose[par] @ REST[par].inverted() @ REST[n]
        pose[n] = Matrix.Translation(m.translation) @ (q @ rot(n)).to_matrix().to_4x4()
    for name in ORDER:                                 # everything else rides along rigidly
        if name not in pose:
            par = PARENT[name]
            if par is None:
                pose[name] = REST[name].copy()
            else:
                pose[name] = pose[par] @ REST[par].inverted() @ REST[name]
    return pose


def to_basis(pose):
    out = {}
    for name in ORDER:
        par = PARENT[name]
        if par is None:
            out[name] = REST[name].inverted() @ pose[name]
        else:
            out[name] = (REST[par].inverted() @ REST[name]).inverted() @ pose[par].inverted() @ pose[name]
    return out


def bake(name, poses, start=0):
    act = bpy.data.actions.get(name)
    if act:
        bpy.data.actions.remove(act)
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    ARM.animation_data_create()
    ARM.animation_data.action = act
    prev = {}
    for i, pose in enumerate(poses):
        f = start + i
        for bn, m in to_basis(pose).items():
            pb = ARM.pose.bones[bn]
            pb.rotation_mode = 'QUATERNION'
            loc, q, _ = m.decompose()
            if bn in prev and prev[bn].dot(q) < 0:
                q = -q
            prev[bn] = q
            pb.rotation_quaternion = q
            pb.keyframe_insert('rotation_quaternion', frame=f, group=bn)
            if bn == P + 'Hips':
                pb.location = loc
                pb.keyframe_insert('location', frame=f, group=bn)
    for fc in act.fcurves:
        for kp in fc.keyframe_points:
            kp.interpolation = 'LINEAR'
    act.frame_range = (start, start + len(poses) - 1)
    return act


# ================================================================ clip design
BALL_L = (0.170, -0.172, 0.0)
BALL_R = (-0.168, -0.165, 0.0)
IDLE_ROLL, IDLE_SIDE, IDLE_TILT = -7, 5, -6
# Idle base: contrapposto. Weight on her right leg, free left knee eased forward, pelvis dropped on the
# free side, chest counter-tilted, chin a touch down so she looks up into the camera.
IDLE = dict(yaw=0, pitch=1, roll=IDLE_ROLL, hips=(-0.035, 0, -0.0015), spine=(3, IDLE_SIDE, -6), head=(4, 4, IDLE_TILT),
            armL=dict(abd=13, fwd=14, reach=0.93, pole=(0.15, 0.5, -0.1), hand='relaxed', twist=10, wrist=(6, 0)),
            armR=dict(abd=19, fwd=-3, reach=0.975, pole=(-0.12, 0.5, -0.1), hand=('relaxed', 'open', 0.3), twist=-5, wrist=(-4, 0)),
            footL=dict(ball=BALL_L, yaw=8, heel=0, turn=0),
            footR=dict(ball=BALL_R, yaw=9, heel=0, turn=0),
            hair=(0, 0))


def merge(base, **kw):
    d = {k: (dict(v) if isinstance(v, dict) else v) for k, v in base.items()}
    for k, v in kw.items():
        if isinstance(v, dict) and isinstance(d.get(k), dict):
            d[k].update(v)
        else:
            d[k] = v
    return d


def arm_channel(keys, f):
    """keys: [(frame, armdict)]. Numeric fields follow a spline through every key that has them
    (missing fields are carried from the neighbours); 'hand' presets blend per segment."""
    names = set().union(*[set(a) for _, a in keys])
    filled = []
    for i, (fk, a) in enumerate(keys):
        a = dict(a)
        for k in names:
            if k not in a:
                nb = next((b[k] for _, b in keys[i + 1:] if k in b), None)
                if nb is None:
                    nb = next(b[k] for _, b in reversed(keys[:i]) if k in b)
                a[k] = nb
        filled.append((fk, a))
    out = {}
    for k in names:
        if k == 'hand':
            continue
        out[k] = spline([(fk, a[k]) for fk, a in filled], f)
    if f <= keys[0][0]:
        out['hand'] = filled[0][1].get('hand', 'relaxed')
    elif f >= keys[-1][0]:
        out['hand'] = filled[-1][1].get('hand', 'relaxed')
    else:
        for (f0, a0), (f1, a1) in zip(filled, filled[1:]):
            if f <= f1:
                h0, h1 = a0.get('hand', 'relaxed'), a1.get('hand', 'relaxed')
                out['hand'] = (h0, h1, ease((f - f0) / (f1 - f0))) if h0 != h1 else h0
                break
    return out


def foot_channel(keys, f):
    return arm_channel(keys, f)


# ---------------------------------------------------------------- Clip 1: intro (frames 0-90)
SPIN0, SPIN1 = 36, 50            # 360 clockwise (seen from above) on the ball of the left foot
PIVOT = BALL_L


def hop_height(f):               # feet fall from 25 cm and touch on frame 6 (gravity, not eased)
    return 0.25 * max(0.0, 1 - (f / 6.0) ** 2) if f < 6 else 0.0


def spin_yaw(f):
    return -360 * ease((f - SPIN0) / (SPIN1 - SPIN0))


def spot(f):
    """Head spotting: hold the camera until the neck reaches 65 deg, whip round, settle."""
    fa = next(i for i in range(SPIN0, SPIN1 + 1) if spin_yaw(i) <= -65)
    if f < SPIN0 or f > SPIN1 + 6:
        return 0.0
    if f < fa:
        return -spin_yaw(f)
    if f < fa + 2:
        return 65.0
    if f < fa + 6:
        return lerp(65.0, -35.0, ease((f - fa - 2) / 4.0))
    return lerp(-35.0, 0.0, ease((f - fa - 6) / float(SPIN1 + 6 - fa - 6)))


def intro_params(f):
    p = merge(IDLE)
    yaw = spin_yaw(f)
    # hips: height, weight shift (x), forward tip; z already includes the hop
    hz = channel([(0, 0.03), (6, -0.03), (9, -0.08), (12, -0.12), (18, -0.10), (26, 0.0), (30, -0.012),
                  (34, -0.004), (44, 0.0), (50, -0.018), (54, 0.003), (60, 0.003), (72, 0.003), (80, IDLE['hips'][2])], f)
    hx = channel([(0, 0), (18, 0.0), (26, 0.05), (34, 0.10), (50, 0.10), (54, 0.03), (60, 0.05), (72, 0.05), (80, IDLE['hips'][0])], f)
    hy = channel([(0, 0.0), (6, 0.04), (9, 0.10), (12, 0.14), (18, 0.11), (26, 0.01), (30, 0.0)], f)
    p['hips'] = (hx, hy, hz + hop_height(f))
    p['pitch'] = channel([(0, -3), (6, 2), (12, 8), (18, 6), (26, 1), (54, 1), (59, 4), (63, 4), (65, 1), (70, 3), (80, IDLE['pitch'])], f)
    p['roll'] = channel([(0, 0), (26, -2), (34, -3), (50, -2), (54, 0), (60, 2), (72, 2), (80, IDLE_ROLL)], f)
    p['yaw'] = yaw
    p['pivot'] = (PIVOT[0], PIVOT[1], 0)
    p['orbit'] = yaw
    # spine (overlap: 2 frames behind the hips)
    g = max(0, f - 2)
    p['spine'] = (channel([(0, 0), (6, 3), (12, 7), (18, 6), (26, 2), (54, 2), (60, 7), (64, 3), (70, 6), (72, 6), (80, IDLE['spine'][0])], g),
                  channel([(0, 0), (26, -3), (34, -2), (54, 0), (60, -5), (72, -5), (80, IDLE_SIDE)], g),
                  channel([(0, 0), (30, 6), (34, 10), (36, 0), (54, 0), (60, GUN_CHEST), (64, GUN_CHEST - 6), (70, GUN_CHEST - 1), (72, GUN_CHEST - 1), (80, IDLE['spine'][2])], g)
                  + max(-25, min(25, (spin_yaw(f - 2) - yaw) * 0.6)))
    # head (4 frames behind), spotting during the spin
    h = max(0, f - 4)
    nod = channel([(0, -6), (6, 4), (12, 10), (18, 6), (26, -2), (30, -4), (54, -2), (60, 8), (64, 2), (69, 7), (72, 7), (80, IDLE['head'][1])], h)
    tilt = channel([(0, 0), (26, 4), (30, 8), (36, 0), (54, 0), (60, -12), (72, -10), (80, IDLE_TILT)], h)
    turn = channel([(0, 0), (26, 6), (30, 10), (34, 0), (72, 0), (80, IDLE['head'][0])], h)
    turn += spot(f)
    p['head'] = (turn, nod, tilt)
    # arms (5 frames behind the hips for overlap; contacts use their own timing)
    fa = max(0, f - 5)
    side_out = dict(abd=45, fwd=10, reach=0.985, hand='spread', twist=-10, wrist=(-8, 0))
    tuck = dict(abd=-6, fwd=62, reach=0.62, hand=('relaxed', 'fist', 0.4), twist=10, wrist=(5, 0))
    p['armL'] = arm_channel([(0, dict(IDLE['armL'], abd=55, fwd=14, reach=0.985, hand='spread', twist=-10)),
                             (8, dict(IDLE['armL'], abd=40, fwd=8, reach=0.98, hand='spread')),
                             (14, dict(IDLE['armL'], **side_out)), (22, dict(IDLE['armL'], abd=26, fwd=10, reach=0.97)),
                             (31, dict(IDLE['armL'], abd=24, fwd=12, reach=0.97)),
                             (36, dict(IDLE['armL'], **tuck)), (47, dict(IDLE['armL'], **tuck)),
                             (55, dict(IDLE['armL'], abd=14, fwd=6, reach=0.99, hand='relaxed')),
                             (72, dict(IDLE['armL'], abd=13, fwd=5, reach=0.99)), (80, IDLE['armL'])], fa)
    # right arm: balance -> hand by the hair -> flick (elbow leads) -> tuck -> finger gun -> lower.
    # One continuous path of shoulder-relative points (chest space); extra keys keep it on arcs.
    p['armR'] = arm_channel(RIGHT_PATH, f)
    # feet
    air = f < 6
    fall = hop_height(f)
    footL = dict(IDLE['footL'])
    footR = dict(IDLE['footR'])
    if f <= 9:
        heel = channel([(0, 32), (6, 24), (9, 0)], f)
        footL.update(ball=(BALL_L[0] - 0.02, BALL_L[1], fall), heel=heel, toe_flat=0.0 if air else 1.0)
        footR.update(ball=(BALL_R[0] + 0.02, BALL_R[1], fall), heel=heel, toe_flat=0.0 if air else 1.0)
        if not air:
            footL['ball'] = BALL_L; footR['ball'] = BALL_R
    # left: pivot foot, heel lifts slightly while turning on the ball
    footL['heel'] = footL['heel'] + channel([(32, 0), (36, 14), (48, 14), (52, 0)], f)
    footL['turn'] = yaw
    # right: heel up, push, lift 5 cm and orbit with the body, replant at its start spot
    if 30 <= f <= 54:
        rh = channel([(30, 0), (34, 28), (36, 20), (40, 10), (49, 15), (52, 0)], f)
        lift = channel([(34, 0), (36, 0.05), (48, 0.05), (50, 0)], f)
        rel = Vector(BALL_R) - Vector(PIVOT)
        ball = Vector(PIVOT) + rz(yaw) @ rel + Vector((0, 0, lift))
        footR.update(ball=tuple(ball), heel=rh, turn=yaw, toe_flat=1.0 if lift < 0.005 else 0.3)
    p['footL'], p['footR'] = footL, footR
    if f >= SPIN1:                       # after the full turn, -360 deg is the same pose as 0: unwind it
        p['yaw'] += 360; p['orbit'] += 360
        for ft in (footL, footR):
            if 'turn' in ft:
                ft['turn'] += 360
    return p


GUN_CHEST = 10          # chest turn (deg) that brings her right shoulder forward for the shot
GUN_TWIST = -20         # thumb points up (searched: -20 deg keeps it within 15 deg of vertical)
REACH = 0.0  # set below


def ct(abd, fwd, reach, side=-1):
    """Shoulder-relative point (chest space) matching the spherical arm parameters."""
    return tuple(spherical(abd, fwd, side) * ((L_UPARM + L_FORE) * reach))


def right_path():
    base = dict(IDLE['armR']); base.pop('abd'); base.pop('fwd'); base.pop('reach')
    k = lambda **kw: dict(base, **kw)
    bal = lambda abd, fwd, r, **kw: k(ctarget=ct(abd, fwd, r), **kw)
    # The shooting shoulder turns toward the camera; aim the hand back at it in chest space.
    gun_pt = tuple(rz(-GUN_CHEST) @ Vector(ct(4, 80, 0.993)))   # hand at shoulder height
    gun = k(ctarget=gun_pt, pole=(-0.15, 0.1, -0.6), hand='gun', twist=GUN_TWIST, wrist=(0, 0))
    bang = dict(gun, ctarget=(gun_pt[0], gun_pt[1] + 0.01, gun_pt[2] + 0.08), wrist=(-12, 0))
    return [
        (0, bal(52, 12, 0.985, hand='spread', twist=-10)),
        (8, bal(42, 10, 0.98, hand='spread')),
        (19, bal(46, 8, 0.985, hand='spread', twist=-10, wrist=(-6, 0))),
        (24, k(ctarget=(-0.25, -0.12, 0.05), pole=(-0.45, 0.05, -0.3), hand='relaxed', twist=25)),
        (28, k(ctarget=(-0.15, -0.07, 0.20), pole=(-0.45, 0.0, -0.25), hand='relaxed', twist=40, wrist=(-10, 0))),
        (30, k(ctarget=(-0.155, -0.065, 0.205), pole=(-0.45, 0.0, -0.22), hand='relaxed', twist=40, wrist=(-10, 0))),
        (32, k(ctarget=(-0.21, -0.01, 0.24), pole=(-0.5, 0.15, 0.1), hand='flick', twist=35, wrist=(15, 0))),
        (34, k(ctarget=(-0.20, 0.09, 0.19), pole=(-0.5, 0.3, 0.05), hand='flick', twist=25, wrist=(12, 0))),
        (36, k(ctarget=(-0.10, -0.12, 0.02), pole=(-0.4, 0.3, -0.2), hand=('relaxed', 'fist', 0.3), twist=15, wrist=(5, 0))),
        (39, k(ctarget=(0.07, -0.22, -0.09), pole=(-0.3, 0.3, -0.3), hand=('relaxed', 'fist', 0.4), twist=10, wrist=(5, 0))),
        (51, k(ctarget=(0.07, -0.22, -0.09), pole=(-0.3, 0.3, -0.3), hand=('relaxed', 'fist', 0.4), twist=10, wrist=(5, 0))),
        (55, k(ctarget=(0.0, -0.26, 0.0), pole=(-0.25, 0.2, -0.5), hand='gun', twist=GUN_TWIST * 0.7, wrist=(0, 0))),
        (59, gun), (62, gun), (64, bang), (70, dict(gun, ctarget=(gun_pt[0], gun_pt[1], gun_pt[2] + 0.005))), (72, gun),
        (75, k(ctarget=ct(30, 55, 0.985), pole=(-0.15, 0.4, -0.3), hand='relaxed', twist=GUN_TWIST * 0.3)),
        (79, k(ctarget=ct(18, 20, 0.97), pole=(-0.12, 0.5, -0.1), hand='relaxed')),
        (83, k(ctarget=ct(IDLE['armR']['abd'], IDLE['armR']['fwd'], IDLE['armR']['reach']))),
        (90, k(ctarget=ct(IDLE['armR']['abd'], IDLE['armR']['fwd'], IDLE['armR']['reach']))),
    ]


RIGHT_PATH = right_path()


# ---------------------------------------------------------------- Clip 2: idle (frames 0-120)
def idle_params(f):
    """Living idle: weight rolls from her right leg to her left and back, a soft knee groove on
    every second, two breaths, a glance off to her left with a chin lift, then a little nod back
    to camera, and the hands keep fidgeting. Every offset is zero at frames 0 and 120."""
    p = merge(IDLE)
    cyc = lambda per, lag=0: (1 - math.cos(2 * math.pi * (f - lag) / per)) / 2
    env = channel([(0, 0), (8, 1), (112, 1), (120, 0)], f)               # lagged channels start/end at rest
    sw_keys = [(0, 0), (28, 0), (50, 1), (74, 1), (98, 0), (120, 0)]      # 0 = on her right leg, 1 = on her left
    sw = channel(sw_keys, f)
    swl = channel(sw_keys, max(0, f - 2))                                  # chest 2 frames behind the hips
    swh = channel(sw_keys, max(0, f - 4))                                  # head 4 frames behind
    bob, bobl, bobh = cyc(30), cyc(30, 2) * env, cyc(30, 4) * env          # knee groove, 4 per loop
    breath = cyc(60)
    hx0, hy0, hz0 = IDLE['hips']
    p['hips'] = (lerp(hx0, 0.03, sw), 0.004 * bob, hz0 + lerp(0, 0.0015, sw) - 0.007 * bob)
    p['roll'] = lerp(IDLE_ROLL, 6, sw)
    p['pitch'] = IDLE['pitch'] + 1.2 * bob
    b0, s0, t0 = IDLE['spine']
    p['spine'] = (b0 - 1.5 * breath + 1.5 * bobl, lerp(s0, -4, swl), lerp(t0, 7, swl))
    glance = channel([(0, 0), (34, 0), (40, 26), (52, 24), (58, 0), (120, 0)], max(0, f - 1))
    chin = channel([(0, 0), (34, 0), (40, -7), (52, -5), (58, 2), (63, 6), (70, 0), (120, 0)], f)
    h0, n0, tl0 = IDLE['head']
    p['head'] = (h0 + glance + lerp(0, -6, swh), n0 + chin + 1.8 * bobh + 0.6 * breath, lerp(tl0, 7, swh))
    # arms ride the weight shift: the free side hangs slightly forward, the loaded side back
    aL, aR = dict(IDLE['armL']), dict(IDLE['armR'])
    aL.update(abd=lerp(aL['abd'], 17, swl), fwd=lerp(aL['fwd'], 2, swl) + 2 * bobl, reach=lerp(aL['reach'], 0.975, swl),
              shrug=1.2 * breath + 1.5 * bobl)
    aR.update(abd=lerp(aR['abd'], 13, swl), fwd=lerp(aR['fwd'], 13, swl) + 2 * bobl, reach=lerp(aR['reach'], 0.93, swl),
              shrug=1.2 * breath + 1.5 * bobl)
    # hands: right fingers open and curl back (fidget), left fingers tap the groove
    fid = channel([(0, 0), (76, 0), (82, 1), (88, 0.2), (92, 0.8), (100, 0), (120, 0)], f)
    aR['hand'] = ((IDLE['armR']['hand'], 'open', fid) if fid > 0 else IDLE['armR']['hand'])
    aR['wrist'] = (IDLE['armR']['wrist'][0] + channel([(0, 0), (84, 0), (90, 10), (100, 0), (120, 0)], f), 0)
    tap = cyc(15, 1) * env * 0.35
    aL['hand'] = ('relaxed', 'fist', tap) if tap > 0 else 'relaxed'
    p['armL'], p['armR'] = aL, aR
    return p


# ---------------------------------------------------------------- ponytail spring
def head_point(pose):
    m = pose[P + 'Head']
    return m @ (REST[P + 'Head'].inverted() @ Vector(head('HeadTop_End')))


def spring_hair(poses, loops=1, impulses=None, start=(0, 0, 0, 0)):
    """Damped spring (lift, swing) driven by head-top acceleration and yaw speed.
    Returns per-frame (lift, swing)."""
    n = len(poses)
    pts = [head_point(q) for q in poses]
    yaw = [Matrix(q[P + 'Head'].to_3x3()).to_quaternion() for q in poses]
    out = []
    lift, swing, vl, vs = start
    w, z = 2 * math.pi / 14.0, 0.32
    for _ in range(loops):
        out = []
        for i in range(n):
            ip, inx = (i - 1) % n, (i + 1) % n
            acc = pts[inx] - 2 * pts[i] + pts[ip]
            if loops == 1 and (i == 0 or i == n - 1):
                acc = Vector()
            hr = yaw[i].inverted()
            al = hr @ acc
            dq = yaw[inx] @ yaw[ip].inverted() if loops > 1 or 0 < i < n - 1 else Quaternion()
            spin = math.degrees(dq.to_axis_angle()[1]) * (1 if dq.to_axis_angle()[0].z >= 0 else -1) / 2
            tl = -al.z * 2600 + abs(spin) * 0.6
            ts = al.x * 1800 + spin * 0.5
            if impulses and i in impulses:
                vl += impulses[i][0]; vs += impulses[i][1]
            al_ = w * w * (tl - lift) - 2 * z * w * vl
            as_ = w * w * (ts - swing) - 2 * z * w * vs
            vl += al_; vs += as_
            lift += vl; swing += vs
            lift = max(-35, min(45, lift)); swing = max(-35, min(35, swing))
            out.append((lift, swing))
    return out


# ---------------------------------------------------------------- build both clips
# ---------------------------------------------------------------- follow-through and life
# Each part chases its keyed value through a damped spring, so the chest, head and arms lag the hips,
# overshoot a little and settle on their own rhythm (keys alone only shifted one curve in time).
SPRINGS = {'spine': (2.4, 0.62), 'head': (2.0, 0.5), 'arm': (3.2, 0.58)}   # Hz, damping ratio
ARM_FIELDS = ('abd', 'fwd', 'reach', 'ctarget', 'twist', 'shrug', 'wrist')


def _vec(v):
    return list(v) if isinstance(v, (tuple, list)) else [v]


def follow(params, loops=1):
    """Run the springs over the frame list. loops>1: cyclic, the last pass is kept so it wraps."""
    n = len(params)
    out = [merge(q) for q in params]
    chans = [('spine', None), ('head', None)] + [('arm' + k, fld) for k in 'LR' for fld in ARM_FIELDS]
    for name, fld in chans:
        hz, z = SPRINGS['arm' if fld else name]
        w = 2 * math.pi * hz / 30.0
        get = (lambda q: q[name]) if fld is None else (lambda q: q[name].get(fld))
        if get(params[0]) is None:
            continue
        x = _vec(get(params[0])); v = [0.0] * len(x)
        for _ in range(loops):
            for i in range(n):
                tgt = get(params[i])
                if tgt is None or len(_vec(tgt)) != len(x):
                    continue
                tgt = _vec(tgt)
                for c in range(len(x)):
                    a_ = w * w * (tgt[c] - x[c]) - 2 * z * w * v[c]
                    v[c] += a_; x[c] += v[c]
                val = tuple(x) if isinstance(get(params[i]), (tuple, list)) else x[0]
                if fld is None:
                    out[i][name] = val
                else:
                    out[i][name] = dict(out[i][name]); out[i][name][fld] = val
    return out


def micro(f, period=None):
    """Small, never-repeating-looking drift (sum of sines); with a period every term wraps."""
    def wave(seed, amp):
        tot = 0.0
        for k, (c, ph) in enumerate(((1, 0.3), (2, 1.7), (3, 4.1), (5, 2.6))):
            cyc = c if period else (0.23, 0.41, 0.67, 1.13)[k]
            fr = (cyc / period) if period else cyc / 30.0
            tot += math.sin(2 * math.pi * fr * f + ph * seed) / (k + 1)
        return amp * tot / 2.08
    return dict(spine=(wave(1, 0.6), wave(2, 0.5), wave(3, 0.8)), head=(wave(4, 1.2), wave(5, 0.8), wave(6, 0.8)),
                arm=(wave(7, 0.8), wave(8, 0.8)))


def add_micro(q, m, gain=1.0):
    q = merge(q)
    q['spine'] = tuple(a + gain * b for a, b in zip(q['spine'], m['spine']))
    q['head'] = tuple(a + gain * b for a, b in zip(q['head'], m['head']))
    for k, dv in zip('LR', m['arm']):
        a = q['arm' + k]
        if 'abd' in a and 'ctarget' not in a and 'target' not in a:
            a = dict(a); a['abd'] = a['abd'] + gain * dv; q['arm' + k] = a
    return q


def build_clips():
    idle_raw = [add_micro(idle_params(f), micro(f, 120)) for f in range(120)]
    idle_p = follow(idle_raw, loops=4)
    idle_p.append(idle_p[0])                                          # frame 120 == frame 0
    idle_body = [solve(q) for q in idle_p]
    idle_hair = spring_hair(idle_body[:120], loops=4)
    idle_hair.append(idle_hair[0])
    idle_poses = [solve(dict(q, hair=h)) for q, h in zip(idle_p, idle_hair)]

    # Intro: springs settle long before frame 90; the last frames ease into the idle's first frame.
    intro_raw = []
    for f in range(91):
        g = ease((f - 54) / 20.0) * (1 - ease((f - 80) / 8.0))        # drift only while she poses
        intro_raw.append(add_micro(intro_params(f), micro(f), 0.6 * g))
    intro_p = follow(intro_raw)
    for f in range(80, 91):
        intro_p[f] = blend_params(intro_p[f], idle_p[0], ease((f - 80) / 10.0))
    intro_body = [solve(q) for q in intro_p]
    hair = spring_hair(intro_body, impulses={31: (14, -6), 33: (8, -4)})
    end = idle_hair[0]
    final = []
    for f, (q, h) in enumerate(zip(intro_p, hair)):
        t = ease((f - 72) / 12.0)                                     # settle into the idle hair state
        final.append(solve(dict(q, hair=lerp(h, end, t))))
    final[-1] = idle_poses[0]                                         # exact hand-off
    return final, idle_poses


def blend_params(a, b, t):
    out = merge(a)
    for k in ('pitch', 'roll', 'yaw', 'hips', 'spine', 'head'):
        out[k] = lerp(a[k], b[k], t)
    for k in ('armL', 'armR'):
        x, y = a[k], dict(b[k])
        if 'ctarget' in x and 'abd' in y:                              # express the idle arm as a point too
            y['ctarget'] = ct(y['abd'], y['fwd'], y['reach'], 1 if k == 'armL' else -1)
            for f_ in ('abd', 'fwd', 'reach'):
                y.pop(f_)
        same = [f for f in x if f in y and f != 'hand' and (('ctarget' in x) == ('ctarget' in y))]
        out[k] = dict(x)
        for f in same:
            out[k][f] = lerp(x[f], y[f], t)
    return out


# ================================================================ self-check
def qang(q):
    a = math.degrees(q.angle)
    return min(a, 360 - a)


def pt(pose, n, tail=False):
    b = ARM.data.bones[n if n in REST else P + n]
    v = b.tail_local if tail else b.head_local
    return pose[b.name] @ (REST[b.name].inverted() @ v)


def ang(u, v):
    return math.degrees(u.angle(v)) if u.length > 1e-9 and v.length > 1e-9 else 0.0


def rel_angle(pose, child, parent):
    """Angle of the child's rotation relative to its parent, compared with the rest pose."""
    rc = (pose[P + parent].to_quaternion().inverted() @ pose[P + child].to_quaternion())
    r0 = (REST[P + parent].to_quaternion().inverted() @ REST[P + child].to_quaternion())
    return qang(r0.inverted() @ rc)


def check(name, poses, planted):
    """planted(f) -> set of feet ('Left'/'Right') planted at frame f, plus 'ball'/'heel' flags."""
    rep = {}
    worst = lambda k, v, f: rep.__setitem__(k, max(rep.get(k, (-1e9, 0)), (v, f)))
    least = lambda k, v, f: rep.__setitem__(k, min(rep.get(k, (1e9, 0)), (v, f)))
    prev = None
    for f, q in enumerate(poses):
        for s in ('Left', 'Right'):
            hip, knee, ank = pt(q, s + 'UpLeg'), pt(q, s + 'Leg'), pt(q, s + 'Foot')
            kb = ang(knee - hip, ank - knee)
            worst('knee max ' + s, kb, f); least('knee min ' + s, kb, f)
            toe = pt(q, s + 'ToeBase') - ank
            mid = hip + (ank - hip) * ((knee - hip).dot(ank - hip) / max(1e-9, (ank - hip).length_squared))
            fwd_dir = Vector((toe.x, toe.y, 0)).normalized()
            least('knee forward of hip-ankle line ' + s, (knee - mid).dot(fwd_dir), f)
            sh, el, wr = pt(q, s + 'Arm'), pt(q, s + 'ForeArm'), pt(q, s + 'Hand')
            eb = ang(el - sh, wr - el)
            worst('elbow max ' + s, eb, f)
            hand_dir = pt(q, s + 'Hand', True) - wr
            worst('wrist vs forearm ' + s, ang(wr - el, hand_dir) - ang(head(s + 'Hand') - head(s + 'ForeArm'),
                                                                        Vector(ARM.data.bones[P + s + 'Hand'].tail_local) - head(s + 'Hand')), f)
            worst('ankle rel rest ' + s, rel_angle(q, s + 'Foot', s + 'Leg'), f)
            # hand to face: face centre in front of the head
            hq = q[P + 'Head'].to_quaternion() @ REST[P + 'Head'].to_quaternion().inverted()
            face = pt(q, 'Head') + hq @ Vector((0, -0.10, 0.09))
            tips = [pt(q, s + 'Hand')] + [pt(q, s + 'Hand' + fg + '3', True) for fg in ('Index', 'Middle', 'Thumb')]
            least('hand-face clearance ' + s, min((t - face).length for t in tips) - 0.09, f)
            # hand to torso capsule (hips -> neck), radius 0.12
            a_, b_ = pt(q, 'Hips'), pt(q, 'Neck')
            def cap(t):
                u = max(0, min(1, (t - a_).dot(b_ - a_) / (b_ - a_).length_squared))
                return (t - (a_ + (b_ - a_) * u)).length - 0.12
            least('hand-torso clearance ' + s, min(cap(t) for t in tips), f)
            # hand to thigh (8-10 cm wanted at the sides), thigh radius ~7 cm
            th0, th1 = pt(q, s + 'UpLeg'), pt(q, s + 'Leg')
            u = max(0, min(1, (wr - th0).dot(th1 - th0) / (th1 - th0).length_squared))
            least('hand-thigh gap ' + s, (wr - (th0 + (th1 - th0) * u)).length - 0.07, f)
            # hands to the ponytail
            hair = [pt(q, n_, t_) for n_ in ('RogueTail1', 'RogueTail2') for t_ in (False, True) if n_ in REST]
            if hair:
                least('hand-ponytail clearance ' + s, min((t - h).length for t in tips for h in hair), f)
            toe_dir = pt(q, s + 'ToeBase', True) - pt(q, s + 'ToeBase')
            body = q[P + 'Hips'].to_quaternion() @ REST[P + 'Hips'].to_quaternion().inverted()
            bf = body @ FWD
            sgn = 1 if s == 'Left' else -1
            out_ = math.degrees(math.atan2(sgn * bf.cross(Vector((toe_dir.x, toe_dir.y, 0))).z * -1, bf.dot(Vector((toe_dir.x, toe_dir.y, 0)))))
            worst('toe-out ' + s, out_, f)
            # elbow into the torso
            least('elbow-torso clearance ' + s, cap(el) + 0.12 - 0.15, f)
            shin = pt(q, s + 'Leg') - ank; foot_v = pt(q, s + 'ToeBase') - ank
            d0 = ang(head(s + 'Leg') - head(s + 'Foot'), head(s + 'ToeBase') - head(s + 'Foot'))
            worst('ankle dorsiflex (up) ' + s, d0 - ang(shin, foot_v), f)
            worst('ankle plantarflex (down) ' + s, ang(shin, foot_v) - d0, f)
        if prev is not None:
            for s in ('Left', 'Right'):
                if s in planted(f) and s in planted(f - 1):
                    for part, tail in (('ToeBase', False),):
                        d = (pt(q, s + part, tail) - pt(prev, s + part, tail))
                        worst('planted ball slide ' + s, Vector((d.x, d.y, 0)).length * 1000, f)
                    if 'heel' + s in planted(f) and 'heel' + s in planted(f - 1):
                        d = pt(q, s + 'Foot') - pt(prev, s + 'Foot')
                        worst('planted ankle drift ' + s, d.length * 1000, f)
            for bn in REST:
                if not PARENT[bn] or bn.startswith('Rogue'):
                    continue
                la = prev[PARENT[bn]].to_quaternion().inverted() @ prev[bn].to_quaternion()
                lb = q[PARENT[bn]].to_quaternion().inverted() @ q[bn].to_quaternion()
                worst('max local turn per frame', qang(la.inverted() @ lb), f)
        prev = q
    return rep


def pose_diff(a, b):
    return max(max((a[n].translation - b[n].translation).length * 1000,
                   qang(a[n].to_quaternion().inverted() @ b[n].to_quaternion())) for n in REST)
