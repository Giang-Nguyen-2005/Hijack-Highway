# Skin Shop select clips for Ember Gearheart (run in Blender after ember_goggles.py; reuses rogue_select.py's solver).
#   Ember_SelectIntro: 165 frames (5.5 s; authored on a 120-frame sheet, played 1.4x slower after the landing). Drops in and absorbs the landing, winds the gloved right fist back and
#       punches it into her open left palm, sets her left fist on her hip, reaches up and pulls the goggles down
#       over her eyes ("down to work"), taps the rim, holds a cocky beat, pushes the goggles back up with one
#       finger and settles. Its last frame is frame 0 of the idle.
#   Ember_SelectIdle : 168 frames (5.6 s) seamless loop (authored on 120, played 1.4x slower). Contrapposto on her right leg, two breaths, a weight
#       roll, the left hand tugs the right glove's cuff twice, a glance to her left, pigtails on springs.
# Contacts are exact: a hand "lock" solves the wrist so a chosen grip point (pinch, index tip, knuckles, palm)
# lands on an anchor that moves with the body (goggle bridge, left palm, right wrist).
# Mouth (ember_mouth.py): 'jaw' opens EmberJaw in degrees, 'mouth'=(left, right) moves the corners: 1 = smile
# (up, out, back), negative = lips pressed.
# Signs: + pitch/bend/nod lean back, + tilt toward her right shoulder, + yaw/turn to her left.
import bpy, math, os
from mathutils import Vector, Quaternion, Matrix
from mathutils.kdtree import KDTree

ARM_NAME = 'Ember_Armature'
HERE = os.path.dirname(globals().get('__file__') or r"C:\Users\Giang\UnityLearn\HIJACK HIGHWAY\Tools\Blender\x")
exec(open(os.path.join(HERE, 'rogue_select.py'), encoding='utf-8').read(), globals())

GOG, TAIL_L, TAIL_R, HEAD = 'EmberGoggles', 'EmberTail_L', 'EmberTail_R', P + 'Head'
GOG_PIVOT = REST[GOG].translation.copy()
BRIDGE = Vector((0.027, -0.100, 1.624))      # front of the goggle bridge at rest (between the lenses)
GOG_DOWN = 58.0                              # degrees about +X: lenses over her eyes
JAW, CORNER_L, CORNER_R = 'EmberJaw', 'EmberMouth_L', 'EmberMouth_R'
JAW_PIVOT = REST[JAW].translation.copy()
SMILE = Vector((0.0040, 0.0026, 0.0052))     # corner offset at mouth=1 (out, back, up); x mirrors per side
PRESS = Vector((-0.0016, 0.0008, -0.0014))   # at mouth=-1
JAW_GAIN, MOUTH_GAIN = 1.7, 1.3               # expression strength (raised after review: the first pass read too faint)
HOP_END = 8                                  # the drop plays in real time, the rest 1.4x slower
N_INTRO, N_IDLE = 165, 168
SLOW = (N_INTRO - HOP_END) / (120.0 - HOP_END)


def tw(f):                                   # output frame -> authored frame (intro)
    return f if f <= HOP_END else HOP_END + (f - HOP_END) / SLOW


def fi(src):                                 # authored frame -> output frame (intro)
    return int(round(src if src <= HOP_END else HOP_END + (src - HOP_END) * SLOW))

HANDS.update({
    'pinch': dict(Index=(38, 40, 25), Middle=(62, 80, 50), Ring=(70, 85, 50), Pinky=(75, 85, 50), Thumb=(18, 22, 15)),
    'index': dict(Index=(4, 6, 4), Middle=(70, 88, 55), Ring=(76, 90, 55), Pinky=(80, 90, 55), Thumb=(28, 30, 20)),
    'palm': dict(Index=(0, 2, 2), Middle=(0, 2, 2), Ring=(2, 3, 2), Pinky=(3, 4, 3), Thumb=(-10, -2, 0)),
    'grab': dict(Index=(45, 55, 35), Middle=(48, 58, 35), Ring=(50, 60, 35), Pinky=(52, 60, 35), Thumb=(25, 30, 20)),
    # hanging hand: the first two joints carry the curl, the tips stay soft, the pinky curls most (no claw)
    'loose': dict(Index=(16, 26, 8), Middle=(20, 30, 10), Ring=(24, 34, 12), Pinky=(30, 38, 14), Thumb=(0, 6, 4)),
    # holding a cuff: index and thumb pinch, the other fingers lie on top instead of digging in
    'cuff': dict(Index=(34, 40, 22), Middle=(22, 26, 12), Ring=(18, 22, 10), Pinky=(16, 20, 10), Thumb=(18, 20, 10)),
})


def ball_for(ankle_xy, yaw, side):
    s = 1 if side == 'Left' else -1
    Ry = rz(s * (yaw - s * REST_TOE_OUT[side]))
    a = ANKLE_FROM_BALL[side]
    b = Vector((ankle_xy[0], ankle_xy[1], 0)) - Ry @ Vector((a.x, a.y, 0))
    return (b.x, b.y, 0.0)


YAW_L, YAW_R = 10, 13
BALL_L = ball_for((0.150, 0.000), YAW_L, 'Left')
BALL_R = ball_for((-0.105, 0.012), YAW_R, 'Right')
ctl = lambda abd, fwd, r: ct(abd, fwd, r, 1)
ctr = lambda abd, fwd, r: ct(abd, fwd, r, -1)

ARM_L = dict(ctarget=ctl(19, 4, 0.965),   # clear of the baggy trousers (ember_select_check.TrouserProfile)
            pole=(0.15, 0.5, -0.1), hand='relaxed', twist=8, wrist=(2, 0), shrug=0)
ARM_R = dict(ctarget=ctr(29, 15, 0.965),    # gloved fist hangs out and a touch forward of the side pocket
            pole=(-0.12, 0.5, -0.1), hand='loose', twist=-5, wrist=(-4, 0), shrug=0)
IDLE = dict(yaw=0, pitch=1, roll=-5, hips=(-0.032, 0.0, 0.010), spine=(3, 4, -5), head=(3, 2, -5), bob=0,
            armL=ARM_L, armR=ARM_R, gog=0.0,
            footL=dict(ball=BALL_L, yaw=YAW_L, heel=0, turn=0),
            footR=dict(ball=BALL_R, yaw=YAW_R, heel=0, turn=0))
# Left fist on her hip, elbow out and back (wrist on the iliac crest, not inside it).
HIP_L = dict(ctarget=(0.142, 0.035, -0.262), pole=(0.6, 0.35, 0.05), hand='fist', twist=-30, wrist=(-25, 0), shrug=2)


# ---------------------------------------------------------------- extra bones: goggles and pigtails
def _about(pivot, q):
    return Matrix.Translation(pivot) @ q.to_matrix().to_4x4() @ Matrix.Translation(-pivot)


# Finger fan: the Mixamo rest pose splays the fingers wide. Real relaxed fingers rest against each other, so the
# whole curled finger is turned about the palm normal at its knuckle, taking out this share of the rest splay
# (index floats a little more, the pinky tucks in). Applied after the curl, like an abduction before it.
FAN_CLOSE = dict(Index=0.6, Ring=0.6, Pinky=0.7)
FAN_IN = dict(Index=9.0, Ring=11.0, Pinky=22.0)     # plus this many degrees toward the middle finger (her knuckles sit wide)
THUMB_TUCK = 0.55                                   # share of the turn that lays the thumb tip beside the index's middle joint


def _fan_rest():
    out = {}
    for side in ('Left', 'Right'):
        n = PALM[side].normalized()
        dm = (REST[P + side + 'HandMiddle2'].translation - REST[P + side + 'HandMiddle1'].translation)
        dm = (dm - n * dm.dot(n)).normalized()
        for f, k in FAN_CLOSE.items():
            d = (REST[P + side + 'Hand' + f + '2'].translation - REST[P + side + 'Hand' + f + '1'].translation)
            d = (d - n * d.dot(n)).normalized()
            ang = math.atan2(dm.cross(d).dot(n), dm.dot(d))
            v = REST[P + side + 'HandMiddle1'].translation - REST[P + side + 'Hand' + f + '1'].translation
            toward = 1.0 if n.cross(d).dot(v) > 0 else -1.0
            out[(side, f)] = Quaternion(n, -k * ang + toward * rad(FAN_IN[f]))
        t1 = REST[P + side + 'HandThumb1'].translation
        tip = ARM.data.bones[P + side + 'HandThumb3'].tail_local
        aim = REST[P + side + 'HandIndex2'].translation
        out[(side, 'Thumb')] = Quaternion().slerp((tip - t1).rotation_difference(aim - t1), THUMB_TUCK)
    return out


FAN = _fan_rest()


def fan_fingers(q, p=None, close=1.0):
    for side in ('Left', 'Right'):
        hb = P + side + 'Hand'
        # the tuck is for a resting thumb: a thumb that pinches, grips or spreads keeps its own pose
        tc = hand_curls(p['arm' + side[0]].get('hand', 'relaxed'))['Thumb'][0] if p else 0.0
        tuck = max(0.0, 1.0 - abs(tc) / 15.0)
        hr = (q[hb] @ REST[hb].inverted()).to_quaternion()
        for f in list(FAN_CLOSE) + ['Thumb']:
            b1 = P + side + 'Hand' + f + '1'
            k = q[b1].translation.copy()
            r = FAN[(side, f)]
            if f == 'Thumb':
                r = Quaternion().slerp(r, tuck)
            if close != 1.0:
                r = Quaternion().slerp(r, close)
            w = hr @ r @ hr.inverted()
            W = Matrix.Translation(k) @ w.to_matrix().to_4x4() @ Matrix.Translation(-k)
            for j in '123':
                n = P + side + 'Hand' + f + j
                q[n] = W @ q[n]
    return q


def extras(q, p):
    fan_fingers(q, p)
    hm = q[HEAD] @ REST[HEAD].inverted()
    q[GOG] = hm @ _about(GOG_PIVOT, Quaternion(LAT, rad(p.get('gog', 0.0)))) @ REST[GOG]
    for n, (lift, swing) in zip((TAIL_L, TAIL_R), p.get('tails', ((0, 0), (0, 0)))):
        r = Quaternion(LAT, rad(lift)) @ Quaternion(FWD, rad(swing))
        q[n] = hm @ _about(REST[n].translation, r) @ REST[n]
    q[JAW] = hm @ _about(JAW_PIVOT, Quaternion(LAT, rad(JAW_GAIN * p.get('jaw', 0.0)))) @ REST[JAW]
    for n, sx, m in ((CORNER_L, 1, MOUTH_GAIN * p.get('mouth', (0, 0))[0]), (CORNER_R, -1, MOUTH_GAIN * p.get('mouth', (0, 0))[1])):
        o = SMILE * m if m >= 0 else PRESS * -m
        piv = REST[n].translation
        arm = ARM.data.bones[n].tail_local - piv                 # pivot inside the cheek -> corner
        rot = arm.rotation_difference(arm + Vector((o.x * sx, o.y, o.z)))
        q[n] = hm @ _about(piv, rot) @ REST[n]
    return q


def solve_e(p):
    return extras(solve(p), p)


# ---------------------------------------------------------------- hand locks
def _rot(q, bone):
    return q[bone].to_quaternion() @ REST[bone].to_quaternion().inverted()


def grip_point(q, side, kind):
    if kind == 'pinch':
        return (pt(q, side + 'HandIndex3', True) + pt(q, side + 'HandThumb3', True)) / 2
    if kind == 'index':
        return pt(q, side + 'HandIndex3', True)
    if kind == 'knuckles':
        k = pt(q, side + 'HandMiddle1')
        return k + (k - pt(q, side + 'Hand')).normalized() * 0.015 + _rot(q, P + side + 'Hand') @ PALM[side] * 0.03
    if kind == 'palm':
        c = (pt(q, side + 'Hand') + pt(q, side + 'HandMiddle1')) / 2
        return c + _rot(q, P + side + 'Hand') @ PALM[side] * 0.025
    if kind == 'wrist':
        return pt(q, side + 'Hand')
    raise KeyError(kind)


def anchor(q, at, off):
    off = Vector(off)
    if at == 'bridge':
        m = q[GOG] @ REST[GOG].inverted()
        return m @ BRIDGE + _rot(q, GOG) @ off
    if at == 'palmL':
        return grip_point(q, 'Left', 'palm') + _rot(q, P + 'LeftHand') @ off
    if at == 'wristR':                           # on the glove's cuff, a little up the forearm
        w, e = pt(q, 'RightHand'), pt(q, 'RightForeArm')
        return w + (e - w).normalized() * 0.085 + _rot(q, P + 'RightForeArm') @ off
    raise KeyError(at)


def solve_locked(p, iters=3):
    q = solve_e(p)
    locks = [(k, p['arm' + k]['lock']) for k in 'RL' if p['arm' + k].get('lock') and p['arm' + k]['lock']['w'] > 1e-4]
    if not locks:
        return q
    free = {k: pt(q, ('Left' if k == 'L' else 'Right') + 'Hand') for k, _ in locks}
    p2 = merge(p)
    for _ in range(iters):
        for k, lk in locks:
            side = 'Left' if k == 'L' else 'Right'
            want = anchor(q, lk['at'], lk.get('off', (0, 0, 0)))
            w = pt(q, side + 'Hand')
            tgt = w + (want - grip_point(q, side, lk['grip']))
            a = dict(p2['arm' + k]); a.pop('ctarget', None)
            a['target'] = tuple(free[k].lerp(tgt, lk['w']))
            p2['arm' + k] = a
        q = solve_e(p2)
    return q


# ---------------------------------------------------------------- Clip 1: intro (0-120)
def hop_height(f):                          # falls from 25 cm, toes touch on frame 6 (gravity, not eased)
    return 0.25 * max(0.0, 1 - (f / 6.0) ** 2) if f < 6 else 0.0


def gog_angle(f):
    return channel([(0, 0), (50, 0), (52, 6), (56, GOG_DOWN - 4), (58, GOG_DOWN + 5), (61, GOG_DOWN - 1.5), (64, GOG_DOWN),
                    (92, GOG_DOWN), (94, GOG_DOWN - 10), (98, -6), (101, 2), (104, 0), (120, 0)], f)


SIDE_POLE = (-0.5, -0.4, -0.6)


def keys_r():
    k = lambda **kw: dict(ARM_R, **kw)
    wind = dict(pole=(-0.5, 0.45, -0.2), hand='fist', twist=-20, wrist=(-15, 0))
    return [
        (0, k(ctarget=ctr(58, 12, 0.985), pole=(-0.4, 0.4, -0.2), hand=('open', 'spread', 0.4), twist=-10, wrist=(-8, 0))),
        (7, k(ctarget=ctr(66, 6, 0.98), pole=(-0.4, 0.4, -0.2), hand=('open', 'spread', 0.4), wrist=(-12, 0))),
        (13, k(ctarget=ctr(44, 4, 0.97), pole=(-0.3, 0.45, -0.15), hand=('relaxed', 'fist', 0.5))),
        (19, k(ctarget=(-0.10, 0.16, -0.30), **wind)),                      # fist cocked back by her hip
        (23, k(ctarget=(-0.09, 0.20, -0.25), **wind)),
        (26, k(ctarget=(0.09, -0.17, -0.15), pole=(-0.6, 0.25, -0.3), hand='fist', twist=-35, wrist=(-5, 0))),
        (28, k(ctarget=(0.20, -0.30, -0.10), pole=(-0.6, 0.2, -0.3), hand='fist', twist=-40, wrist=(0, 0))),
        (36, k(ctarget=(0.20, -0.30, -0.10), pole=(-0.6, 0.2, -0.3), hand='fist', twist=-40, wrist=(0, 0))),
        (40, k(ctarget=(0.02, -0.26, -0.20), pole=(-0.5, 0.3, -0.3), hand=('fist', 'relaxed', 0.5), twist=-20)),
        # up beside her face to the right rim of the goggles: elbow out and forward, palm toward her head, fingers up
        (44, k(ctarget=(-0.10, -0.18, 0.05), pole=SIDE_POLE, hand=('relaxed', 'pinch', 0.5), twist=-30, wrist=(10, 0))),
        (48, k(ctarget=(-0.11, -0.09, 0.29), pole=SIDE_POLE, hand='pinch', twist=-30, wrist=(20, 0))),
        (58, k(ctarget=(-0.12, -0.11, 0.17), pole=SIDE_POLE, hand='pinch', twist=-30, wrist=(20, 0))),
        # let go and pump the fist down by her ribs: "let's go"
        (65, k(ctarget=(-0.05, -0.16, -0.16), pole=(-0.4, 0.6, -0.2), hand='fist', twist=-20, wrist=(-5, 0))),
        (68, k(ctarget=(-0.06, -0.11, -0.28), pole=(-0.4, 0.6, -0.2), hand='fist', twist=-20, wrist=(-12, 0))),
        (70, k(ctarget=(-0.065, -0.115, -0.27), pole=(-0.4, 0.6, -0.2), hand='fist', twist=-20, wrist=(-10, 0))),
        (74, k(ctarget=(-0.15, -0.13, -0.32), pole=(-0.3, 0.45, -0.2), hand=('relaxed', 'fist', 0.8), twist=-15, wrist=(-6, 0))),
        (80, k(ctarget=(-0.16, -0.12, -0.33), pole=(-0.3, 0.45, -0.2), hand=('relaxed', 'fist', 0.8), twist=-15, wrist=(-6, 0))),
        (86, k(ctarget=(-0.13, -0.16, -0.02), pole=(-0.5, -0.1, -0.5), hand=('relaxed', 'pinch', 0.5), twist=-25, wrist=(10, 0))),
        (91, k(ctarget=(-0.12, -0.11, 0.17), pole=SIDE_POLE, hand='pinch', twist=-30, wrist=(20, 0))),
        (98, k(ctarget=(-0.11, -0.09, 0.29), pole=SIDE_POLE, hand='pinch', twist=-30, wrist=(20, 0))),
        (103, k(ctarget=(-0.06, -0.16, 0.02), pole=(-0.5, 0.2, -0.3), hand=('index', 'relaxed', 0.6), twist=-35, wrist=(0, 0))),
        (110, k(ctarget=ctr(26, 10, 0.97), hand=('relaxed', 'fist', 0.4))),
        (120, dict(ARM_R)),
    ]


def keys_l():
    k = lambda **kw: dict(ARM_L, **kw)
    catch = dict(pole=(0.3, 0.3, -0.7), hand='palm', twist=-30, wrist=(-20, 0))   # palm faces her right, fingers up
    return [
        (0, k(ctarget=ctl(55, 12, 0.985), pole=(0.4, 0.4, -0.2), hand=('open', 'spread', 0.4), twist=-10, wrist=(-8, 0))),
        (7, k(ctarget=ctl(64, 6, 0.98), pole=(0.4, 0.4, -0.2), hand=('open', 'spread', 0.4), wrist=(-12, 0))),
        (14, k(ctarget=ctl(40, 6, 0.97), pole=(0.3, 0.45, -0.15), hand='relaxed')),
        (21, k(ctarget=(0.05, -0.31, -0.10), **catch)),                      # open palm waits in front of her chest
        (27, k(ctarget=(0.05, -0.31, -0.10), **catch)),
        (29, k(ctarget=(0.062, -0.30, -0.105), **catch)),                     # knocked back a touch by the punch
        (36, k(ctarget=(0.06, -0.30, -0.10), **dict(catch, hand=('palm', 'grab', 0.6)))),
        (40, k(ctarget=(0.05, -0.20, -0.25), pole=(0.6, 0.2, -0.3), hand=('grab', 'fist', 0.5), twist=-10)),
        (43, k(ctarget=(0.15, -0.07, -0.235), pole=(0.6, 0.3, -0.1), hand='fist', twist=-20, wrist=(-15, 0))),  # out and over the hip, not through it
        (46, dict(HIP_L)), (100, dict(HIP_L)),
        (106, k(ctarget=(0.19, -0.08, -0.30), pole=(0.4, 0.45, -0.15), hand=('fist', 'relaxed', 0.6), twist=-5)),
        (114, dict(ARM_L)), (120, dict(ARM_L)),
    ]


KEYS_R, KEYS_L = keys_r(), keys_l()
LOCK_R = [  # (start, full, hold_until, gone, lock dict)
    (23, 28, 35, 39, dict(at='palmL', grip='knuckles', off=(-0.022, 0, 0))),      # glove into the palm
    (46, 50, 59, 62, dict(at='bridge', grip='pinch', off=(-0.085, 0.0, 0.0))),      # pinch the right rim, pull down
    (88, 92, 98, 101, dict(at='bridge', grip='pinch', off=(-0.085, 0.0, 0.0))),       # same grip pushes them back up
]


def lock_at(locks, f):
    for a, b, c, d, lk in locks:
        if a <= f <= d:
            w = ease((f - a) / (b - a)) if f < b else (1.0 if f <= c else 1 - ease((f - c) / (d - c)))
            return dict(lk, w=w)
    return None


LIFT = 0.024      # the intro's hip heights were keyed against a 2.4 cm lower stance


def intro_params(f):
    p = merge(IDLE)
    hx0, hy0, hz0 = IDLE['hips']
    hz = channel([(0, 0.03), (6, -0.03), (9, -0.085), (12, -0.11), (17, -0.07), (22, -0.035), (26, -0.03), (28, -0.045),
                  (31, -0.04), (36, -0.03), (44, -0.02), (50, -0.02), (56, -0.032), (60, -0.026), (66, -0.022),
                  (72, -0.02), (86, -0.02), (92, -0.016), (98, -0.026), (104, -0.018), (112, hz0 - LIFT)], f) + LIFT
    hx = channel([(0, 0), (17, 0), (23, 0.02), (28, -0.02), (36, -0.02), (46, -0.035), (70, -0.04), (86, -0.04),
                  (100, -0.035), (112, hx0)], f)
    hy = channel([(0, 0), (6, 0.04), (10, 0.10), (13, 0.12), (19, 0.06), (26, 0.015), (34, 0.01), (44, 0.0), (112, hy0)], f)
    p['hips'] = (hx, hy, hz + hop_height(f))
    p['pitch'] = channel([(0, -3), (6, 3), (12, 9), (18, 5), (24, 1), (28, 3), (34, 1), (60, 1), (100, 1), (112, IDLE['pitch'])], f)
    p['roll'] = channel([(0, 0), (19, 2), (28, -3), (36, -3), (48, -6), (86, -6), (100, -5), (112, IDLE['roll'])], f)
    g = max(0, f - 2)
    p['spine'] = (channel([(0, 0), (6, -3), (12, -9), (18, -4), (23, 2), (28, -6), (32, -3), (40, 0), (50, -3), (58, -5),
                           (64, 2), (72, 4), (86, 4), (94, 0), (100, 6), (106, 3), (112, IDLE['spine'][0])], g),
                  channel([(0, 0), (19, -4), (28, 5), (36, 4), (46, 3), (70, 5), (86, 5), (112, IDLE['spine'][1])], g),
                  channel([(0, 0), (19, -16), (24, -12), (28, 14), (32, 10), (38, 8), (46, 0), (66, -4), (86, -6),
                           (100, -3), (112, IDLE['spine'][2])], g))
    h = max(0, f - 3)
    nod = channel([(0, -6), (6, 3), (10, -10), (16, -4), (23, -2), (28, -12), (31, -7), (38, -5), (46, -2), (52, -8),
                   (58, -10), (62, -4), (66, 6), (70, 3), (86, 2), (92, -6), (99, 10), (104, 4), (112, IDLE['head'][1])], h)
    tilt = channel([(0, 0), (19, -4), (28, 6), (38, 4), (52, 2), (62, 0), (67, -14), (72, -11), (86, -12), (94, -4),
                    (100, 8), (106, 2), (112, IDLE['head'][2])], h)
    turn = channel([(0, 0), (19, -8), (28, 12), (36, 10), (46, 4), (62, 0), (67, -8), (86, -6), (96, 0), (100, 6),
                    (112, IDLE['head'][0])], h)
    p['head'] = (turn, nod, tilt)
    p['gog'] = gog_angle(f)
    # effort breath on the landing, a short 'hah' on the punch, a grin once the goggles are down
    p['jaw'] = channel([(0, 3), (5, 5), (9, 1.5), (14, 0), (24, 0), (27, 6), (30, 4), (36, 0.5), (44, 0), (60, 0),
                        (64, 1.5), (70, 1), (86, 0.5), (92, 0), (96, 2.5), (101, 1), (108, 0), (120, 0)], f)
    p['mouth'] = (channel([(0, 0), (24, 0), (27, -0.3), (34, 0.4), (44, 0.2), (56, 0.1), (62, 0.9), (70, 1.0),
                           (86, 0.9), (94, 0.6), (104, 0.5), (112, 0.25), (120, 0.25)], f),
                  channel([(0, 0), (24, 0), (27, -0.3), (34, 0.15), (44, 0.1), (56, 0.05), (62, 0.6), (70, 0.7),
                           (86, 0.6), (94, 0.4), (104, 0.3), (112, 0.15), (120, 0.15)], f))
    p['armR'] = arm_channel(KEYS_R, f)
    p['armL'] = arm_channel(KEYS_L, max(0, f - 1))
    shrug = channel([(0, 0), (26, 0), (28, 9), (32, 3), (38, 0), (120, 0)], f)
    p['armR']['shrug'] = p['armR'].get('shrug', 0) + shrug
    p['armL']['shrug'] = p['armL'].get('shrug', 0) + shrug * 0.7
    p['armR']['lock'] = lock_at(LOCK_R, f)
    fl, fr = dict(IDLE['footL']), dict(IDLE['footR'])
    if f <= 9:
        heel = channel([(0, 30), (6, 22), (9, 0)], f)
        air, fall = f < 6, hop_height(f)
        flat = channel([(0, 0), (2, 0), (6, 1)], f)
        fl.update(ball=(BALL_L[0] + 0.02, BALL_L[1], fall) if air else BALL_L, heel=heel, toe_flat=flat)
        fr.update(ball=(BALL_R[0] - 0.02, BALL_R[1], fall) if air else BALL_R, heel=heel, toe_flat=flat)
    # the free (left) heel peels up as she leans into the right leg for the cocky beat
    fl['heel'] = fl.get('heel', 0) + channel([(0, 0), (64, 0), (70, 9), (86, 9), (94, 0), (120, 0)], f)
    p['footL'], p['footR'] = fl, fr
    return p


# ---------------------------------------------------------------- Clip 2: idle (0-120)
LOCK_IDLE_L = [(22, 27, 48, 53, dict(at='wristR', grip='pinch', off=(0.0, 0.0, 0.0)))]


def idle_params(f):
    p = merge(IDLE)
    cyc = lambda per, lag=0: (1 - math.cos(2 * math.pi * (f - lag) / per)) / 2
    sw_keys = [(0, 0), (60, 0), (80, 1), (100, 1), (116, 0), (120, 0)]       # 1 = weight rolls onto her left
    sw, swl, swh = channel(sw_keys, f), channel(sw_keys, max(0, f - 2)), channel(sw_keys, max(0, f - 4))
    breath = cyc(60)
    hx0, hy0, hz0 = IDLE['hips']
    p['hips'] = (lerp(hx0, 0.03, sw), hy0, hz0 - 0.003 * breath)
    p['roll'] = lerp(IDLE['roll'], 5, sw)
    b0, s0, t0 = IDLE['spine']
    # glove fuss: both hands meet in front of her belly; she looks down at it, tugs the cuff twice
    fuss = channel([(0, 0), (16, 0), (26, 1), (50, 1), (60, 0), (120, 0)], f)
    tug = channel([(0, 0), (31, 0), (33, 1), (36, 0), (40, 0), (42, 1), (45, 0), (120, 0)], f)
    p['spine'] = (b0 - 1.5 * breath - 4 * fuss, lerp(s0, -4, swl), lerp(t0, 6, swl) + 4 * fuss)
    glance = channel([(0, 0), (64, 0), (69, 30), (82, 28), (88, 0), (120, 0)], max(0, f - 1))
    chin = channel([(0, 0), (64, 0), (69, 5), (82, 4), (88, -3), (93, 0), (120, 0)], f)
    h0, n0, tl0 = IDLE['head']
    p['head'] = (h0 + glance - 10 * fuss + lerp(0, -5, swh), n0 + chin - 14 * fuss + 2 * tug + 0.8 * breath,
                 lerp(tl0, 6, swh) + 4 * fuss)
    aL, aR = dict(IDLE['armL']), dict(IDLE['armR'])
    held_r = dict(ctarget=(-0.06, -0.30, -0.25), pole=(-0.7, 0.3, -0.15), hand='fist', twist=-55, wrist=(-10, 0))
    held_l = dict(ctarget=(-0.10, -0.23, -0.27), pole=(0.5, 0.3, -0.35), hand='cuff', twist=30, wrist=(5, 0))
    r_keys = [(0, ARM_R), (16, ARM_R), (26, dict(ARM_R, **held_r)), (50, dict(ARM_R, **held_r)),
              (32, dict(ARM_R, **dict(held_r, ctarget=(-0.055, -0.30, -0.26), wrist=(-18, 0)))),
              (21, dict(ARM_R, ctarget=ctr(27, 32, 0.93))),                  # forward first, clear of the pocket
              (55, dict(ARM_R, ctarget=ctr(28, 30, 0.93))),
              (60, ARM_R), (120, ARM_R)]
    r_keys.sort(key=lambda kv: kv[0])
    l_keys = [(0, ARM_L), (17, ARM_L), (22, dict(ARM_L, ctarget=ctl(22, 34, 0.93))), (27, dict(ARM_L, **held_l)), (49, dict(ARM_L, **held_l)), (55, dict(ARM_L, ctarget=ctl(24, 32, 0.93))), (61, ARM_L), (120, ARM_L)]
    aR = arm_channel(r_keys, f)
    aL = arm_channel(l_keys, max(0, f - 1))
    # the tugs pull her right wrist out a little: the right fist follows, the left hand stays locked on it
    aR['ctarget'] = tuple(a + b for a, b in zip(aR['ctarget'], (0.012 * tug, -0.01 * tug, -0.012 * tug)))
    for a, k in ((aL, 1), (aR, -1)):
        a['shrug'] = a.get('shrug', 0) + 1.5 * breath
    side_free = (1 - fuss)
    aL['ctarget'] = tuple(a + b for a, b in zip(aL['ctarget'], (0.0, 0.012 * sw * side_free, 0.006 * breath * side_free)))
    aL['lock'] = lock_at(LOCK_IDLE_L, f)
    flex = channel([(0, 0), (100, 0), (104, 1), (108, 0.3), (112, 1), (117, 0), (120, 0)], f)   # glove flex
    if flex > 0:
        aR['hand'] = (aR['hand'], 'spread', flex)
    p['armL'], p['armR'] = aL, aR
    p['gog'] = 0.0
    # resting half smile; lips press while she works the glove, a one-sided smirk on the glance
    smirk = channel([(0, 0), (64, 0), (70, 1), (82, 1), (90, 0), (120, 0)], f)
    p['mouth'] = (0.25 - 0.55 * fuss + 0.75 * smirk + 0.25 * flex, 0.15 - 0.45 * fuss - 0.05 * smirk + 0.15 * flex)
    p['jaw'] = 0.8 * tug
    return p


# ---------------------------------------------------------------- pigtail springs
def tail_springs(poses, loops=1, impulses=None):
    hair = spring_hair(poses, loops=loops, impulses=impulses)
    n = len(hair)
    out = []
    for i in range(n):
        lift, swing = hair[i]
        l2, s2 = hair[(i - 2) % n] if loops > 1 or i >= 2 else hair[0]   # her right tail 2 frames behind
        out.append(((0.9 * lift, 0.9 * swing), (0.9 * l2, 0.9 * s2)))
    return out


# ---------------------------------------------------------------- hand path smoothing
HAND_SIGMA = 1.6      # frames; Gaussian on the wrist paths, pinned where a hand is locked to something


def _gauss(vals, sigma, loop):
    n = len(vals)
    r = int(math.ceil(3 * sigma))
    ws = [math.exp(-0.5 * (k / sigma) ** 2) for k in range(-r, r + 1)]
    out = []
    for i in range(n):
        acc, tot = Vector(), 0.0
        for k, w in zip(range(-r, r + 1), ws):
            j = (i + k) % n if loop else min(n - 1, max(0, i + k))
            acc += vals[j] * w; tot += w
        out.append(acc / tot)
    return out


def smooth_hands(params, loop=False, sigma=HAND_SIGMA):
    """Solve once, take the wrist paths (contacts included), low-pass them and pin the frames where a lock is
    fully on, then hand those positions back as plain wrist targets. Removes the kinks where a hand blends
    into or out of a contact and where keys crowd together, without moving any contact."""
    poses = [solve_locked(q) for q in params]
    n = len(params) - (1 if loop else 0)                   # loop: the last frame repeats the first
    out = [merge(q) for q in params]
    for k, side in (('L', 'Left'), ('R', 'Right')):
        W = [pt(poses[i], side + 'Hand') for i in range(n)]
        pin = []
        for i in range(n):                                  # a contact pins both hands (the anchor hand too)
            w = max((params[i]['arm' + s_].get('lock') or {}).get('w', 0.0) for s_ in 'LR')
            pin.append(ease((w - 0.6) / 0.4))
        S = _gauss(W, sigma, loop)
        for i in range(len(params)):
            j = i % n
            a = dict(out[i]['arm' + k]); a.pop('ctarget', None); a['lock'] = None
            a['target'] = tuple(S[j].lerp(W[j], pin[j]))
            out[i]['arm' + k] = a
    return out


# ---------------------------------------------------------------- build
_idle_tail0 = ((0, 0), (0, 0))


def build():
    global _idle_tail0
    sc = 120.0 / N_IDLE
    idle_raw = [add_micro(idle_params(f * sc), micro(f * sc, 120), 0.7) for f in range(N_IDLE)]
    idle_p = follow(idle_raw, loops=4)
    body = [solve_locked(q) for q in idle_p]
    tails = tail_springs(body, loops=4)
    _idle_tail0 = tails[0]
    idle_p.append(idle_p[0]); tails.append(tails[0])
    idle_s = smooth_hands(idle_p, loop=True)
    idle = [solve_locked(dict(q, tails=t)) for q, t in zip(idle_s, tails)]

    intro_raw = []
    for f in range(N_INTRO + 1):
        a = tw(f)
        g = ease((a - 64) / 10.0) * (1 - ease((a - 84) / 6.0))
        intro_raw.append(add_micro(intro_params(a), micro(a), 0.6 * g))
    intro_p = follow(intro_raw)
    for f in range(fi(106), N_INTRO + 1):
        t = ease((tw(f) - 106) / 14.0)
        q = blend_params(intro_p[f], idle_p[0], t)
        q['gog'] = lerp(intro_p[f]['gog'], 0.0, t)
        q['jaw'] = lerp(intro_p[f]['jaw'], idle_p[0]['jaw'], t)
        q['mouth'] = tuple(lerp(x, y, t) for x, y in zip(intro_p[f]['mouth'], idle_p[0]['mouth']))
        q['armR']['lock'] = None
        intro_p[f] = q
    intro_s = smooth_hands(intro_p)
    for f in range(fi(108), N_INTRO + 1):                  # land exactly on the idle's (smoothed) first wrists
        t = ease((tw(f) - 108) / 12.0)
        for k in 'LR':
            a = dict(intro_s[f]['arm' + k])
            a['target'] = tuple(Vector(a['target']).lerp(Vector(idle_s[0]['arm' + k]['target']), t))
            intro_s[f]['arm' + k] = a
    body = [solve_locked(q) for q in intro_s]
    tails_i = tail_springs(body, impulses={fi(28): (10, 8), fi(58): (-6, 0), fi(99): (12, -4)})
    final = []
    for f, (q, t) in enumerate(zip(intro_s, tails_i)):
        k = ease((tw(f) - 104) / 14.0)
        tt = tuple(tuple(lerp(a, b, k) for a, b in zip(x, y)) for x, y in zip(t, _idle_tail0))
        final.append(solve_locked(dict(q, tails=tt)))
    final[-1] = idle[0]
    return final, idle, intro_p, idle_p


# ---------------------------------------------------------------- checks
def _mesh_points():
    me = bpy.data.objects['Ember_LowPoly']
    gi = {g.index: g.name for g in me.vertex_groups}
    face, torso, gog, legs = [], [], [], []
    for v in me.data.vertices:
        if not v.groups:
            continue
        g = max(v.groups, key=lambda e: e.weight)
        name = gi.get(g.group, '')
        if name == GOG and g.weight > 0.5:
            gog.append((GOG, v.co.copy()))
        elif name in (HEAD, P + 'Neck') and v.co.z > 1.40 and v.co.y < 0.0:
            face.append((name, v.co.copy()))
        elif name in (P + 'Hips', P + 'Spine', P + 'Spine1', P + 'Spine2'):
            torso.append((name, v.co.copy()))
        elif name in (P + 'LeftUpLeg', P + 'RightUpLeg') and v.co.z > 0.6:
            legs.append((name, v.co.copy()))
    return face, torso, gog, legs


def _kd(q, pts):
    kd = KDTree(len(pts))
    for i, (b, co) in enumerate(pts):
        kd.insert(q[b] @ REST[b].inverted() @ co, i)
    kd.balance()
    return kd


def hand_points(q, side):
    out = [pt(q, side + 'Hand')]
    for fg in ('Index', 'Middle', 'Ring', 'Pinky', 'Thumb'):
        for j in '123':
            out.append(pt(q, side + 'Hand' + fg + j))
        out.append(pt(q, side + 'Hand' + fg + '3', True))
    return out


def clearance(poses, params):
    face, torso, gog, legs = _mesh_points()
    rep = {}
    least = lambda k, v, f: rep.__setitem__(k, min(rep.get(k, (1e9, 0)), (round(v, 4), f)))
    worst = lambda k, v, f: rep.__setitem__(k, max(rep.get(k, (-1e9, 0)), (round(v, 4), f)))
    for f, (q, p) in enumerate(zip(poses, params)):
        kf, kt, kl = _kd(q, face), _kd(q, torso), _kd(q, legs)
        for s in ('Left', 'Right'):
            hp = hand_points(q, s)
            least('hand-face ' + s, min(kf.find(x)[2] for x in hp), f)
            least('hand-torso ' + s, min(kt.find(x)[2] for x in hp), f)
            least('hand-trousers ' + s, min(kl.find(x)[2] for x in hp), f)
            least('elbow-torso ' + s, kt.find(pt(q, s + 'ForeArm'))[2], f)
            lk = p['arm' + s[0]].get('lock')
            if lk and lk['w'] > 0.999:
                d = (anchor(q, lk['at'], lk.get('off', (0, 0, 0))) - grip_point(q, s, lk['grip'])).length
                worst('lock error mm ' + s, d * 1000, f)
        if gog:
            kg = _kd(q, gog)
            least('goggles-face (lens down only)' if p.get('gog', 0) > 40 else 'goggles-face',
                  min(kf.find(q[GOG] @ REST[GOG].inverted() @ co)[2] for _, co in gog[::3]), f)
    return rep


def run_checks(intro, idle, intro_p, idle_p):
    out = {}
    out['intro'] = check('intro', intro, lambda f: ({'Left', 'Right'} | ({'heelRight'} if tw(f) >= 10 else set())
                                                    | ({'heelLeft'} if tw(f) >= 10 and not 63 <= tw(f) <= 95 else set()))
                         if f >= 7 else set())
    out['idle'] = check('idle', idle, lambda f: {'Left', 'Right', 'heelLeft', 'heelRight'})
    out['intro clear'] = clearance(intro, intro_p)
    out['idle clear'] = clearance(idle, idle_p + [idle_p[0]])
    out['join'] = pose_diff(intro[-1], idle[0])
    out['loop'] = pose_diff(idle[0], idle[-1])
    return out


def export_shop(path):
    intro, idle, intro_p, idle_p = build()
    bake('Ember_SelectIntro', intro, 0)
    bake('Ember_SelectIdle', idle, 0)
    ad = ARM.animation_data
    names = ('Ember_SelectIntro', 'Ember_SelectIdle', 'Ember_Victory')
    was = {t.name: t.mute for t in ad.nla_tracks}
    for n in names[:2]:
        for t in [t for t in ad.nla_tracks if t.name == n]:
            ad.nla_tracks.remove(t)
        a = bpy.data.actions[n]
        t = ad.nla_tracks.new(); t.name = n
        st = t.strips.new(n, int(a.frame_range[0]), a); st.extrapolation = 'NOTHING'
    for t in ad.nla_tracks:
        t.mute = t.name not in names
    ad.action = None
    sel = {o.name: o.select_get() for o in bpy.context.view_layer.objects}
    hidden = ARM.hide_get()
    ARM.hide_set(False)
    for o in bpy.context.view_layer.objects:
        o.select_set(o == ARM)
    bpy.context.view_layer.objects.active = ARM
    bpy.context.scene.render.fps = 30
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE'}, add_leaf_bones=False,
                             axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL',
                             bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=True,
                             bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0)
    ARM.hide_set(hidden)
    for t in ad.nla_tracks:
        t.mute = was.get(t.name, True)
    for n, v in sel.items():
        bpy.context.view_layer.objects[n].select_set(v)
    return intro, idle, intro_p, idle_p
