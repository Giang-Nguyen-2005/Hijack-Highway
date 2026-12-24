# Character-select clips for Kitsune Striker (reuses the solver in rogue_select.py).
#   blender -b <kitsune_rig.blend> -P kitsune_select.py -- <out.blend>
#   Kitsune_SelectIntro: 116 frames (3.87 s), keyed at 60 fps. A flame fox runs round the stage and leaps (he is
#                        hidden); then, counted on his own clock (clip frame = clock + LEAD), 30 he twists out of
#                        the fire, 37 lands in a wide low lunge and skids, 52-66 rises in a full turn on the left
#                        foot, 65-74 the fox sign wipes across his eyes, 80 it snaps, 108 = frame 0 of the idle.
#   Kitsune_IdleFoxfire / IdleMask / IdlePuppets: now and then on top of the idle; each starts and ends on its pose.
#   Kitsune_SelectIdle : 120 frames (4.0 s), seamless loop.
# Frame numbers below are 30 fps frames; every clip is sampled twice per frame.
# Signs in this solver: + pitch/bend/nod lean back, + tilt toward his right shoulder, + yaw/twist to his left.
import bpy, math, os, sys
import numpy as np
from mathutils import Vector, Quaternion, Matrix

ARM_NAME = 'Kitsune_Armature'
HERE = os.path.dirname(os.path.abspath(__file__))
exec(open(os.path.join(HERE, 'rogue_select.py'), encoding='utf-8').read(), globals())

SUB = 2                                             # samples per 30 fps frame
SPRINGS = {k: (hz / SUB, z) for k, (hz, z) in {'spine': (3.0, 0.68), 'head': (2.6, 0.62), 'arm': (4.2, 0.7)}.items()}
SOLE = head('LeftToeBase').z                        # height of the ball joint with the sole on the floor

# ---------------------------------------------------------------- hands (two bones per finger)
HANDS = {
    'relaxed': dict(Index=(6, 12, 0), Middle=(10, 16, 0), Ring=(12, 18, 0), Pinky=(14, 18, 0), Thumb=(0, 6, 0)),
    'open': dict(Index=(-14, -10, 0), Middle=(-12, -8, 0), Ring=(-10, -8, 0), Pinky=(-12, -10, 0), Thumb=(-14, -6, 0)),
    'fist': dict(Index=(62, 80, 0), Middle=(66, 84, 0), Ring=(68, 84, 0), Pinky=(68, 82, 0), Thumb=(18, 30, 0)),
    'claw': dict(Index=(-14, 24, 0), Middle=(-10, 26, 0), Ring=(-10, 26, 0), Pinky=(-14, 24, 0), Thumb=(-16, 14, 0)),
}


_curl_axis, _pt = curl_axis, pt


def curl_axis(side, bone):
    """The thumb closes toward the point where the curled middle finger ends, the other fingers toward the palm."""
    if 'Thumb' not in bone:
        return _curl_axis(side, bone)
    b = ARM.data.bones[P + bone]
    k = ARM.data.bones[P + side + 'HandMiddle1']
    down = (k.tail_local - k.head_local).normalized()
    goal = k.head_local + PALM[side] * .085 + down * .02
    return (b.tail_local - b.head_local).normalized().cross((goal - b.head_local).normalized()).normalized()


def pt(pose, n, tail=False):                         # the solver's checks ask for a third finger bone
    return _pt(pose, n if (n in REST or P + n in REST) else n.replace('3', '2'), tail)


def finger_tip(side, f, c1, c2):
    """Fingertip in rest armature space with the hand at rest and the two joints curled."""
    b1, b2 = ARM.data.bones[P + side + 'Hand' + f + '1'], ARM.data.bones[P + side + 'Hand' + f + '2']
    q1 = Quaternion(curl_axis(side, side + 'Hand' + f + '1'), rad(c1))
    q2 = q1 @ Quaternion(curl_axis(side, side + 'Hand' + f + '2'), rad(c2))
    mid = b1.head_local + q1 @ (b2.head_local - b1.head_local)
    return mid + q2 @ (b2.tail_local - b2.head_local)


def find_fox(side):
    """Kitsune sign: index and little finger up, middle and ring meet the thumb to make the snout."""
    best = {}
    thumbs = [(a, b, finger_tip(side, 'Thumb', a, b)) for a in range(-40, 91, 5) for b in range(-40, 71, 5)]
    mids = [(a, b, finger_tip(side, 'Middle', a, b)) for a in range(30, 96, 5) for b in range(0, 91, 5)]
    rings = [(a, b, finger_tip(side, 'Ring', a, b)) for a in range(30, 96, 5) for b in range(0, 91, 5)]
    err = 1e9
    for ta, tb, t in thumbs:
        m = min(mids, key=lambda q: (q[2] - t).length + .0002 * abs(q[0] - q[1]))
        r = min(rings, key=lambda q: (q[2] - t).length + .0002 * abs(q[0] - q[1]))
        e = max((m[2] - t).length, (r[2] - t).length) + .00005 * (abs(ta) + abs(tb))
        if e < err:
            err, best = e, dict(Index=(-10, -14, 0), Pinky=(-10, -14, 0), Middle=(m[0], m[1], 0), Ring=(r[0], r[1], 0), Thumb=(ta, tb, 0))
    print('FOX', side, 'tip gap %.1f mm' % (err * 1000), best)
    return best


HANDS['fox'] = find_fox('Right')

# ---------------------------------------------------------------- stance
# Contrapposto: weight on the left leg with that hip up and the left hand on it, right leg relaxed and turned out.
BALL_L = (0.150, -0.150, SOLE)
BALL_R = (-0.215, -0.150, SOLE)


def ctl(abd, fwd, reach):
    return ct(abd, fwd, reach, 1)


def ctr(abd, fwd, reach):
    return ct(abd, fwd, reach, -1)


ARM_L = dict(ctarget=(0.115, -0.01, -0.262), pole=(0.55, 0.38, -0.12), hand=('relaxed', 'fist', 0.45), twist=0, wrist=(0, 0), shrug=2)
ARM_R = dict(ctarget=ctr(20, 9, 0.945), pole=(-0.22, 0.5, -0.1), hand='relaxed', twist=-4, wrist=(6, 0), shrug=0)
IDLE = dict(yaw=-6, pitch=1, roll=6, hips=(0.045, 0.0, -0.012), spine=(4, -6, 4), head=(5, -4, 5), bob=0,
            armL=ARM_L, armR=ARM_R,
            footL=dict(ball=BALL_L, yaw=14, heel=0, turn=0),
            footR=dict(ball=BALL_R, yaw=34, heel=0, turn=0), hair=(0, 0))

APPEAR, LAND, RISE, SPIN_END, SIGN, SNAP, BACK, END = 30, 37, 52, 66, 74, 80, 88, 108
LEAD = 8                                             # extra frames for the fox before his clock starts
DROP = 0.30                                          # metres fallen after the burst
LUNGE_R0, LUNGE_R1 = (-0.47, 0.06), (-0.66, 0.10)    # right foot at touch-down and after the skid
PLANT = Vector((-0.17, -0.36, 0.100))                # right wrist while the fingertips are on the floor


def aim(side, pose, want_d, want_n, twists, flexes, sides):
    """Forearm twist and wrist angles that point a hand along want_d with its palm toward want_n."""
    want_d, want_n = Vector(want_d).normalized(), Vector(want_n).normalized()
    hb = ARM.data.bones[P + side + 'Hand']
    d0, inv = (hb.tail_local - hb.head_local).normalized(), REST[P + side + 'Hand'].to_quaternion().inverted()
    best, err, k = None, 1e9, 'arm' + side[0]
    q = merge(pose)
    for tw in twists:
        q[k] = dict(q[k], twist=tw, wrist=(0, 0))
        s_ = solve(q); R0 = s_[P + side + 'Hand'].to_quaternion() @ inv                 # wrist angles added below, as in solve()
        for wf in flexes:
            for ws in sides:
                R = Quaternion(R0 @ HINGE_ARM[side], rad(wf)) @ Quaternion(R0 @ PALM[side], rad(ws)) @ R0
                a, b = (R @ d0).angle(want_d), (R @ PALM[side]).angle(want_n)
                e = 1.3 * a + b + .0012 * (abs(tw) * .5 + abs(wf) + 1.5 * abs(ws))
                if e < err:
                    err, best = e, (tw, wf, ws, math.degrees(a), math.degrees(b))
    print('AIM', side, 'twist %d, wrist %d/%d, off by %d deg (direction), %d deg (palm)' % best)
    return best[0], (best[1], best[2])


ARM_L['twist'], ARM_L['wrist'] = aim('Left', IDLE, (-0.25, -0.75, -0.6), (-1, 0.1, 0.05), range(-120, 121, 10), range(-60, 61, 10), range(-30, 31, 10))
# the sign: beside the cheek, fingers up, snout toward the camera and a little inward
SIGN_POSE = merge(IDLE, yaw=-4, hips=(0.05, -0.01, -0.02), spine=(2, -8, 12), head=(-4, -7, 11))
SIGN_ARM = dict(ARM_R, ctarget=(-0.075, -0.255, 0.105), pole=(-0.42, 0.0, -0.55), hand='fox', shrug=4)
SIGN_POSE['armR'] = SIGN_ARM
SIGN_ARM['twist'], SIGN_ARM['wrist'] = aim('Right', SIGN_POSE, (-0.10, -0.12, 1), (0.45, -0.85, -0.1), range(-180, 181, 10), range(-60, 61, 10), range(-30, 31, 10))
SIGN_POSE['armR'] = SIGN_ARM


def hop(f):
    return 0.0 if f >= LAND else DROP * (1 - ((max(f, APPEAR) - APPEAR) / (LAND - APPEAR)) ** 2)


def turn_at(f):
    """Body turn: a twist out of the fire, then one full turn to his left on the ball of the left foot."""
    if f < RISE:
        return channel([(30, -165), (33.5, -70), (37, 0)], f)
    return 360 * ease((f - RISE) / float(SPIN_END - RISE))


def intro_params(f):
    p, i, g = merge(IDLE), IDLE, SIGN_POSE
    yaw = turn_at(f)
    turning = RISE < f < SPIN_END
    hz = channel([(30, -0.16), (37, -0.24), (41, -0.485), (45, -0.455), (50, -0.462), (53, -0.480), (59, -0.17),
                  (65, 0.004), (69, -0.030), (74, g['hips'][2]), (78, g['hips'][2] + .004), (80, g['hips'][2] - .012), (84, g['hips'][2]), (98, i['hips'][2])], f)
    hx = channel([(30, 0.0), (37, -0.02), (42, 0.075), (53, 0.085), (59, 0.12), (65, 0.11), (74, g['hips'][0]), (86, g['hips'][0]), (98, i['hips'][0])], f)
    hy = channel([(30, 0.0), (37, 0.04), (42, 0.075), (53, 0.070), (60, -0.03), (66, -0.03), (74, g['hips'][1]), (86, g['hips'][1]), (98, i['hips'][1])], f)
    p['hips'] = (hx, hy, hz + hop(f))
    pv = Vector((BALL_L[0], BALL_L[1], 0)) if f >= RISE else Vector()       # in the air he turns about his own axis
    p['pivot'], p['orbit'] = tuple(pv), yaw
    p['yaw'] = yaw + channel([(30, 0), (41, -16), (53, -18), (62, 0), (74, g['yaw']), (86, g['yaw']), (98, i['yaw'])], f)
    p['pitch'] = channel([(30, -4), (37, -8), (41, -30), (46, -28), (53, -30), (61, 3), (67, 2), (98, i['pitch'])], f)
    p['roll'] = channel([(30, 0), (41, -7), (53, -8), (62, 0), (74, 7), (86, 7), (98, i['roll'])], f)
    lead = max(-24, min(24, (turn_at(f + 2) - yaw) * .35)) if f > RISE - 2 else 0
    p['spine'] = (channel([(30, -16), (37, -14), (42, -40), (47, -33), (53, -38), (62, 7), (68, 9), (74, g['spine'][0]), (78, 5), (80, 0), (84, g['spine'][0]), (98, i['spine'][0])], f),
                  channel([(30, 0), (42, 15), (53, 16), (62, 0), (74, g['spine'][1]), (86, g['spine'][1]), (98, i['spine'][1])], f),
                  lead + channel([(30, 0), (37, -10), (42, 24), (52, 26), (56, -10), (62, 0), (68, 18), (74, g['spine'][2]), (80, g['spine'][2] + 3), (86, g['spine'][2]), (98, i['spine'][2])], f))
    # head: down on impact, eyes come up to the camera, stays on it as long as it can during the turn, chin tucked at the sign
    look = 0.0
    if turning:
        look = lerp(-min(yaw, 58.0), min(360 - yaw, 58.0), ease((yaw - 80) / 180.0))
    p['head'] = (look + channel([(30, 0), (41, -6), (47, 2), (53, 2), (62, 0), (74, g['head'][0]), (86, g['head'][0]), (98, i['head'][0])], f),
                 channel([(30, -10), (37, -4), (41, -8), (48, 44), (53, 44), (60, 8), (66, 2), (70, -9), (74, g['head'][1]), (78, g['head'][1] - 3), (80, g['head'][1] + 6), (84, g['head'][1]), (98, i['head'][1])], f),
                 channel([(30, 0), (41, 8), (48, -4), (53, -4), (62, 0), (74, g['head'][2]), (86, g['head'][2]), (98, i['head'][2])], f))
    dn = lambda t, y, z: (t[0], t[1] + y, t[2] + z)
    s, tw, (wf, ws) = SIGN_ARM, SIGN_ARM['twist'], SIGN_ARM['wrist']
    floor = dict(ARM_R, ctarget=ctr(16, 52, 0.95), pole=(-0.55, 0.25, 0.1), hand='claw')
    p['armR'] = arm_channel([
        (30, dict(ARM_R, ctarget=(0.10, -0.22, -0.16), pole=(-0.5, 0.2, -0.2), hand='fist')),
        (36, dict(ARM_R, ctarget=ctr(24, 55, 0.88), pole=(-0.55, 0.25, 0.1), hand='claw')),
        (41, floor), (51, floor),
        (54.5, dict(floor, ctarget=ctr(54, 56, 0.94), hand='relaxed')),
        (58, dict(ARM_R, ctarget=ctr(66, 14, 0.96), pole=(-0.4, 0.4, -0.1), hand='open', twist=-10, wrist=(-10, 0))),
        (62, dict(s, ctarget=(0.12, -0.24, -0.06), pole=(-0.5, 0.0, -0.3), hand=('relaxed', 'fox', .5), twist=tw * .6, wrist=(wf * .5, 0))),
        (66, dict(s, ctarget=(0.235, -0.27, 0.09), pole=(-0.5, -0.1, -0.2), twist=tw * .85, wrist=(wf * .8, ws))),
        (70, dict(s, ctarget=(0.115, -0.325, 0.165), pole=(-0.5, -0.05, -0.35))),
        (74, s), (77, dict(s, ctarget=dn(s['ctarget'], .03, .015), wrist=(wf + 6, ws))),
        (80, dict(s, ctarget=dn(s['ctarget'], -.085, -.02), wrist=(wf - 16, ws))),
        (84, s), (BACK, s),
        (94, dict(ARM_R, ctarget=(-0.21, -0.20, -0.20), pole=(-0.35, 0.4, -0.25), hand=('relaxed', 'open', .5), twist=tw * .3, wrist=(0, 0))),
        (101, ARM_R), (END, ARM_R)], f)
    back = dict(ARM_L, ctarget=ctl(84, -34, 0.97), pole=(0.3, 0.5, 0.25), hand='open', twist=0, wrist=(-14, 0), shrug=8)
    p['armL'] = arm_channel([
        (30, dict(ARM_L, ctarget=(-0.06, -0.24, -0.12), pole=(0.5, 0.2, -0.2), hand='fist', twist=0, wrist=(0, 0))),
        (37, dict(back, ctarget=ctl(70, 18, 0.93))), (43, back),
        (52, dict(back, ctarget=ctl(80, -40, 0.97))),
        (57, dict(back, ctarget=ctl(64, 34, 0.90), wrist=(0, 0), hand='relaxed', shrug=2)),
        (61, dict(back, ctarget=(-0.10, -0.25, -0.10), pole=(0.5, 0.2, -0.3), wrist=(6, 0), hand='relaxed', shrug=0)),
        (67, dict(back, ctarget=ctl(66, 4, 0.96), pole=(0.35, 0.5, -0.1), wrist=(-12, 0), shrug=2)),
        (71, dict(ARM_L, ctarget=ctl(52, -4, 0.80))),
        (76, ARM_L), (END, ARM_L)], f)
    # feet, laid out in the unturned frame and carried round by the turn
    h = hop(f)
    carry = lambda b: tuple(pv + rz(yaw) @ (Vector(b) - pv))
    fl, fr = dict(IDLE['footL']), dict(IDLE['footR'])
    fl['ball'] = carry((BALL_L[0], BALL_L[1], SOLE + h)); fl['turn'] = yaw
    fl['heel'] = channel([(30, 52), (37, 20), (39.5, 0), (51, 0), (55, 22), (63, 20), (67, 0)], f)
    fl['yaw'] = channel([(30, 20), (53, 26), (62, 14)], f)
    if f < RISE:
        k = ease((f - LAND) / 7.0) if f > LAND else 0.0
        k = 1 - (1 - min(1, max(0, f - LAND) / 7.0)) ** 3
        near = ease((f - 30) / 7.0)
        x = lerp(-0.20, LUNGE_R0[0], near) if f < LAND else lerp(LUNGE_R0[0], LUNGE_R1[0], k)
        y = lerp(0.16, LUNGE_R0[1], near) if f < LAND else lerp(LUNGE_R0[1], LUNGE_R1[1], k)
        fr['ball'] = carry((x, y, SOLE + h + (.16 * (1 - near) if f < LAND else 0)))
        fr['heel'] = channel([(30, 60), (37, 14), (39.5, 0)], f); fr['yaw'] = channel([(30, 25), (38, 58)], f)
    else:
        q = lambda a, b, c, d, e: channel([(RISE, a), (57, b), (61, c), (64, d), (68, e)], f)
        fr['ball'] = carry((q(LUNGE_R1[0], -.50, -.10, -.14, BALL_R[0]), q(LUNGE_R1[1], .02, -.06, -.12, BALL_R[1]), SOLE + channel([(RISE, 0), (57, .07), (61, .20), (64, .12), (68, 0)], f)))
        fr['heel'] = channel([(RISE, 0), (57, 26), (61, 46), (65, 26), (69, 0)], f); fr['yaw'] = channel([(RISE, 58), (61, 24), (68, 34)], f)
        fr['toe_flat'] = channel([(RISE, 1), (56, .25), (64, .25), (68, 1)], f)
    fr['turn'] = yaw
    if h > .004:
        fl['toe_flat'] = fr['toe_flat'] = 0.2
    if f >= SPIN_END:                                  # a full turn is the same pose as none
        p['yaw'] -= 360; p['orbit'] -= 360; fl['turn'] -= 360; fr['turn'] -= 360
    p['footL'], p['footR'] = fl, fr
    p['plant'] = channel([(36, 0), (40, 1), (51, 1), (56, 0)], f)
    return p


def solve_planted(p):
    """The right wrist blends to a fixed point on the floor by p['plant']."""
    w = p.get('plant', 0)
    if w <= 0:
        return solve(p)
    q = solve(p)
    root = q[P + 'RightArm'].translation
    chest = q[P + 'Spine2'].to_quaternion() @ REST[P + 'Spine2'].to_quaternion().inverted()
    p = merge(p)
    want = chest.inverted() @ (PLANT - root)
    p['armR']['ctarget'] = tuple(lerp(Vector(p['armR']['ctarget']), want, w))
    return solve(p)


def idle_params(f):
    """Two breaths, a slow sway of the hips over the standing leg, a glance aside with the chin up, and the free
    hand flexing once. Every offset is zero at frames 0 and 120."""
    p = merge(IDLE)
    cyc = lambda per, lag=0: (1 - math.cos(2 * math.pi * (f - lag) / per)) / 2
    sw = lambda lag: channel([(0, 0), (12, 0), (46, 1), (70, 1), (108, 0), (120, 0)], max(0, f - lag))
    br, brl = cyc(60), cyc(60, 5)
    hx, hy, hz = IDLE['hips']
    p['hips'] = (hx - .022 * sw(0), hy - .004 * sw(0), hz - .004 * br - .003 * sw(0))
    p['roll'] = IDLE['roll'] - 3.5 * sw(0)
    p['yaw'] = IDLE['yaw'] + 3 * sw(0)
    b, s, t = IDLE['spine']
    p['spine'] = (b + 2.0 * br, s + 3.5 * sw(3), t - 5 * sw(3))
    look = channel([(0, 0), (26, 0), (38, 1), (64, 1), (80, 0), (120, 0)], f)
    h, n, tl = IDLE['head']
    p['head'] = (h - 26 * look, n - 1.4 * brl + 6 * look, tl - 5 * look - 2 * sw(6))
    c = ARM_L['ctarget']
    p['armL'] = dict(ARM_L, ctarget=(c[0] - .004 * sw(0), c[1] + .003 * sw(0), c[2] - .005 * br + .006 * sw(0)), shrug=ARM_L['shrug'] + 1.6 * br)
    c = ARM_R['ctarget']
    flex = channel([(0, 0), (70, 0), (78, 1), (86, .3), (94, .9), (106, 0), (120, 0)], f)
    p['armR'] = dict(ARM_R, ctarget=(c[0] - .008 * brl - .012 * sw(5), c[1] - .010 * brl - .020 * sw(5), c[2] + .004 * brl), shrug=1.6 * br,
                     hand=('relaxed', 'open', flex) if flex > 0 else 'relaxed', wrist=(ARM_R['wrist'][0] - 6 * flex, 0))
    return p


# ---------------------------------------------------------------- cloth and hair: damped particles on the bone tips
CLOTH = {  # bone: (stiffness Hz, damping, gravity share, max angle deg)
    'KitsuneSashA1': (1.7, 0.30, 0.9, 85), 'KitsuneSashA2': (1.5, 0.26, 1.0, 95), 'KitsuneSashB': (1.9, 0.28, 0.9, 80),
    'KitsuneSleeve_L': (3.2, 0.34, 0.35, 30), 'KitsuneSleeve_R': (3.2, 0.34, 0.35, 30), 'KitsuneHair': (3.6, 0.30, 0.0, 9)}


def cloth(poses, loops=1):
    n, dt, sub = len(poses), 1 / (30.0 * SUB), 4
    out = [dict(q) for q in poses]
    for name in [b for b in ORDER if b in CLOTH]:                     # parents first
        hz, z, grav, amax = CLOTH[name]
        b = ARM.data.bones[name]
        par, L, w = PARENT[name], b.length, 2 * math.pi * hz
        local = REST[par].inverted() @ REST[name]
        rest_dir = (b.tail_local - b.head_local).normalized()
        x = v = None
        for lap in range(loops):
            for i in range(n):
                q = out[i]
                base = q[par] @ local
                R = q[par].to_quaternion() @ REST[par].to_quaternion().inverted()
                h, d0 = base.translation, (R @ rest_dir).normalized()
                goal_dir = (d0 * (1 - grav * .55) + Vector((0, 0, -1)) * grav * .55).normalized()
                goal = h + goal_dir * L
                if x is None:
                    x, v, h_prev = goal.copy(), Vector(), h.copy()
                for k in range(sub):
                    hs = h_prev.lerp(h, (k + 1) / sub)
                    a = (hs + goal_dir * L - x) * w * w - v * 2 * z * w
                    v += a * (dt / sub); x_new = x + v * (dt / sub)
                    if 'Sash' in name:                                # keep the sash outside the left thigh and the body
                        c0, c1 = q[P + 'LeftUpLeg'].translation, q[P + 'LeftLeg'].translation
                        u = max(0, min(1, (x_new - c0).dot(c1 - c0) / (c1 - c0).length_squared))
                        off = x_new - (c0 + (c1 - c0) * u)
                        if off.length < .118:
                            x_new += off.normalized() * (.118 - off.length)
                    dd = (x_new - hs).normalized()
                    ang_ = d0.angle(dd)
                    if ang_ > rad(amax):
                        dd = Quaternion(d0.cross(dd).normalized(), rad(amax)) @ d0
                    x_new = hs + dd * L
                    v = v.lerp((x_new - x) / (dt / sub), .5)
                    x = x_new
                h_prev = h.copy()
                rot_ = d0.rotation_difference((x - h).normalized())
                q[name] = Matrix.Translation(h) @ (rot_ @ base.to_quaternion()).to_matrix().to_4x4()
    return out


def build_kitsune():
    n_idle, n_intro = 120 * SUB, END * SUB
    idle_p = follow([add_micro(idle_params(i / SUB), micro(i / SUB, 120), .5) for i in range(n_idle)], loops=4)
    idle = cloth([solve(q) for q in idle_p], loops=4)
    idle.append(idle[0])
    raw = [intro_params(i / SUB) for i in range(APPEAR * SUB, n_intro + 1)]
    par = follow(raw)
    for k, q in enumerate(par):                                       # contacts and the snap keep their own timing
        f = APPEAR + k / SUB
        q['plant'] = raw[k]['plant']
        if f >= 92:
            t = ease((f - 92) / (END - 92.0))
            for c in ('pitch', 'roll', 'yaw', 'hips', 'spine', 'head'):
                q[c] = lerp(q[c], idle_p[0][c], t)
            for c in ('armL', 'armR'):
                for fld in ('ctarget', 'pole', 'twist', 'wrist', 'shrug'):
                    q[c][fld] = lerp(q[c][fld], idle_p[0][c][fld], t)
    body = [solve_planted(q) for q in par]
    seen = cloth([body[0]] * 20 + body)[20:]                          # cloth settled before the first visible frame
    for k in range(len(seen)):                                        # cloth eases into the idle's first frame
        f = APPEAR + k / SUB
        if f >= 94:
            t = ease((f - 94) / (END - 94.0))
            for name in CLOTH:
                a, b = seen[k][name], idle[0][name]
                pa, pb = seen[k][PARENT[name]], idle[0][PARENT[name]]
                q0, q1 = pa.to_quaternion().inverted() @ a.to_quaternion(), pb.to_quaternion().inverted() @ b.to_quaternion()
                seen[k][name] = Matrix.Translation(a.translation) @ (pa.to_quaternion() @ q0.slerp(q1, t)).to_matrix().to_4x4()
    seen[-1] = idle[0]
    intro = [seen[0]] * ((APPEAR + LEAD) * SUB) + seen
    return intro, idle, par


# ---------------------------------------------------------------- idle actions
def hold(side, pose, ctarget, pole, hand, d, n, most=130):
    """Arm keys that put the wrist at ctarget with the fingers along d and the palm toward n."""
    k = 'arm' + side[0]
    a = dict(ARM_L if side == 'Left' else ARM_R, ctarget=tuple(ctarget), pole=pole, hand=hand, shrug=2)
    q = merge(pose); q[k] = a
    a['twist'], a['wrist'] = aim(side, q, d, n, range(-most, most + 1, 10), range(-60, 61, 10), range(-30, 31, 10))
    return a


def chest_point(side, pose, world):
    q = solve(pose)
    chest = q[P + 'Spine2'].to_quaternion() @ REST[P + 'Spine2'].to_quaternion().inverted()
    return chest.inverted() @ (Vector(world) - q[P + side + 'Arm'].translation)


def shift(a, x=0, y=0, z=0, **kw):
    c = a['ctarget']
    return dict(a, ctarget=(c[0] + x, c[1] + y, c[2] + z), **kw)


HANDS['cup'] = dict(Index=(8, 22, 0), Middle=(12, 24, 0), Ring=(14, 26, 0), Pinky=(14, 26, 0), Thumb=(-10, 6, 0))
HANDS['foxL'] = find_fox('Left')
for k_ in ('fox', 'foxL'):                          # the snout opens to talk
    o_ = HANDS[k_]
    HANDS[k_ + '_open'] = dict(o_, Middle=lerp(o_['Middle'], (18, 18, 0), .55), Ring=lerp(o_['Ring'], (18, 18, 0), .55), Thumb=lerp(o_['Thumb'], (0, 0, 0), .6))

CUP = hold('Right', IDLE, (-0.045, -0.255, -0.115), (-0.35, 0.3, -0.45), 'cup', (0.30, -0.95, 0.12), (0, -0.1, 1))
MASK_POSE = merge(IDLE, head=(-6, -4, -4))
MASK_AT = solve(MASK_POSE)[P + 'Head'] @ Vector((0.180, 0.170, 0.100))        # outer cheek of the mask
MASK_ARM = hold('Left', MASK_POSE, chest_point('Left', MASK_POSE, MASK_AT + Vector((0.075, -0.030, -0.105))), (0.55, -0.05, -0.35), 'cup', (-0.55, 0.15, 0.8), (-0.75, 0.65, 0.0))
PUP_R = hold('Right', IDLE, (-0.040, -0.290, -0.050), (-0.40, 0.05, -0.50), 'fox', (0.05, -0.10, 1), (0.85, -0.5, 0))
PUP_L = hold('Left', IDLE, (0.085, -0.285, -0.075), (0.40, 0.05, -0.50), 'foxL', (-0.05, -0.10, 1), (-0.85, -0.5, 0))
TOSS, CATCH, SNUFF = 50, 72, 98                      # foxfire: the flame leaves the palm, comes back, is crushed


def add(p, key, *chans):
    p[key] = tuple(a + c for a, c in zip(p[key], chans))


def foxfire_params(f):
    """Flicks a blue flame onto his palm, tosses it up, catches it, closes his fist on it."""
    p = merge(IDLE)
    c = lambda *k: channel(list(k), f)
    add(p, 'hips', c((0, 0), (20, -.012), (44, -.018), (60, -.006), (74, -.014), (100, -.008), (128, 0)), 0,
        c((0, 0), (40, 0), (47, -.030), (54, .006), (68, 0), (75, -.034), (84, 0), (128, 0)))
    add(p, 'spine', c((0, 0), (20, -5), (42, -5), (48, -8), (56, 6), (68, 3), (75, -8), (86, 0), (128, 0)),
        c((0, 0), (24, 3), (86, 2), (128, 0)), c((0, 0), (22, 12), (80, 12), (100, 7), (128, 0)))
    add(p, 'head', c((0, 0), (18, -16), (76, -14), (90, 0), (128, 0)),
        c((0, 0), (16, -15), (44, -13), (52, -8), (60, 19), (66, 17), (74, -14), (82, -12), (91, 2), (100, 3), (128, 0)),
        c((0, 0), (22, 4), (60, -3), (92, 7), (110, 4), (128, 0)))
    tw, (wf, ws) = CUP['twist'], CUP['wrist']
    p['armR'] = arm_channel([
        (0, ARM_R), (9, dict(shift(ARM_R, x=-.02, y=.03, z=.03), hand='relaxed')),
        (17, dict(shift(CUP, x=-.03, y=.03, z=-.05), hand='fist', twist=tw * .8)), (20, dict(shift(CUP, z=-.02), hand='fist')),
        (25, dict(shift(CUP, z=.02), hand='open')), (32, CUP), (42, shift(CUP, z=.012)),
        (47, shift(CUP, z=-.055)), (52, dict(shift(CUP, y=-.01, z=.105), hand='open')), (60, dict(shift(CUP, z=.05), hand='open')),
        (69, dict(shift(CUP, z=.075), hand='open')), (75, shift(CUP, z=-.050)), (82, shift(CUP, z=.01)),
        (92, shift(CUP, x=.02, y=-.02, z=.035)), (95, shift(CUP, x=.02, y=-.02, z=.045)), (99, dict(shift(CUP, x=.02, y=-.035, z=.025), hand='fist')),
        (106, dict(shift(CUP, x=.01, y=-.02, z=.01), hand='fist')),
        (114, dict(ARM_R, ctarget=(-0.16, -0.17, -0.27), twist=tw * .3, hand='relaxed', pole=(-0.3, 0.4, -0.25))), (123, ARM_R), (128, ARM_R)], f)
    return p


def mask_params(f):
    """Hand off the hip, two small tugs to straighten the mask, a flick away with the chin up, hand back on the hip."""
    p = merge(IDLE)
    c = lambda *k: channel(list(k), f)
    add(p, 'hips', c((0, 0), (22, -.014), (56, -.014), (92, 0)), 0, c((0, 0), (22, -.006), (92, 0)))
    add(p, 'spine', c((0, 0), (22, -3), (50, -2), (60, 6), (92, 0)), c((0, 0), (22, 4), (56, 4), (92, 0)), c((0, 0), (22, -9), (50, -9), (62, 5), (92, 0)))
    h0 = IDLE['head']; m = MASK_POSE['head']
    p['head'] = (c((0, h0[0]), (20, m[0]), (50, m[0]), (60, 8), (72, 8), (92, h0[0])),
                 c((0, h0[1]), (20, m[1] - 3), (28, m[1]), (32, m[1] - 4), (37, m[1]), (41, m[1] - 5), (47, m[1]), (60, 6), (72, 5), (92, h0[1])),
                 c((0, h0[2]), (20, m[2]), (28, m[2]), (32, m[2] - 6), (37, m[2]), (41, m[2] - 7), (47, m[2]), (60, 9), (72, 8), (92, h0[2])))
    M = MASK_ARM; tug = lambda k: shift(M, x=.012 * k, y=.004 * k, z=-.014 * k)
    p['armL'] = arm_channel([
        (0, ARM_L), (9, dict(ARM_L, ctarget=(0.21, -0.12, -0.20), pole=(0.55, 0.2, -0.3), twist=ARM_L['twist'] * .4, wrist=(0, 0), hand='relaxed')),
        (17, dict(shift(M, x=.07, y=-.05, z=-.07), hand='open')), (24, M), (28, M), (32, tug(1)), (37, M), (41, tug(1.25)), (47, M),
        (54, dict(shift(M, x=.10, y=-.06, z=.02), hand='open', wrist=(M['wrist'][0] - 15, 0))),
        (63, dict(ARM_L, ctarget=(0.27, -0.16, -0.10), pole=(0.5, 0.25, -0.3), twist=ARM_L['twist'] * .3, wrist=(-8, 0), hand='open')),
        (74, dict(ARM_L, ctarget=(0.21, -0.06, -0.24), pole=(0.55, 0.33, -0.2), twist=ARM_L['twist'] * .8, hand='relaxed')), (84, ARM_L), (92, ARM_L)], f)
    return p


def puppet_params(f):
    """Two fox hands: the right one says something, the left one answers, then both say it to the camera."""
    p = merge(IDLE)
    c = lambda *k: channel(list(k), f)
    add(p, 'hips', c((0, 0), (22, -.030), (46, -.034), (62, -.004), (84, -.010), (128, 0)), 0,
        c((0, 0), (22, -.006), (84, -.006), (90, -.030), (95, -.004), (100, -.024), (106, 0), (128, 0)))
    add(p, 'spine', c((0, 0), (22, -4), (84, -2), (90, -7), (95, 0), (100, -5), (107, 1), (128, 0)),
        c((0, 0), (24, 5), (48, 5), (62, -3), (80, -2), (90, 2), (128, 0)), c((0, 0), (24, -8), (48, -8), (62, 7), (80, 6), (88, -2), (128, 0)))
    add(p, 'head', c((0, 0), (22, -25), (48, -25), (59, 20), (78, 20), (87, -4), (106, -4), (128, 0)),
        c((0, 0), (22, -9), (50, -8), (62, -8), (78, -7), (86, 1), (90, -5), (95, 4), (100, -4), (107, 2), (128, 0)),
        c((0, 0), (24, 7), (48, 7), (62, -9), (78, -9), (88, 6), (106, 6), (128, 0)))

    def talk(arm, name, beats):
        """Bob forward with the snout open, back with it shut."""
        out, (wf, ws) = [], arm['wrist']
        for b in beats:
            out += [(b, dict(arm, hand=name)), (b + 3.5, dict(shift(arm, y=-.022, z=-.028), wrist=(wf + 15, ws), hand=name + '_open')), (b + 7, dict(shift(arm, z=.008), hand=name))]
        return out
    up_r = [(0, ARM_R), (9, dict(ARM_R, ctarget=(-0.17, -0.17, -0.24), pole=(-0.4, 0.3, -0.35), twist=PUP_R['twist'] * .4)), (19, dict(shift(PUP_R, z=.02), hand='fox')), (24, PUP_R)]
    dn_r = [(110, PUP_R), (118, dict(ARM_R, ctarget=(-0.19, -0.16, -0.26), pole=(-0.35, 0.35, -0.3), twist=PUP_R['twist'] * .3, hand='relaxed')), (126, ARM_R), (128, ARM_R)]
    up_l = [(0, ARM_L), (10, dict(ARM_L, ctarget=(0.20, -0.15, -0.19), pole=(0.5, 0.2, -0.35), twist=PUP_L['twist'] * .4, wrist=(0, 0), hand='relaxed')), (22, dict(shift(PUP_L, z=.02), hand='foxL')), (27, PUP_L)]
    dn_l = [(109, PUP_L), (117, dict(ARM_L, ctarget=(0.21, -0.12, -0.21), pole=(0.55, 0.25, -0.25), twist=ARM_L['twist'] * .5, wrist=(0, 0), hand='relaxed')), (126, ARM_L), (128, ARM_L)]
    p['armR'] = arm_channel(up_r + talk(PUP_R, 'fox', (29, 37)) + [(50, PUP_R), (80, shift(PUP_R, z=-.004))] + talk(PUP_R, 'fox', (87, 97)) + dn_r, f)
    p['armL'] = arm_channel(up_l + [(54, shift(PUP_L, z=-.004))] + talk(PUP_L, 'foxL', (62, 70)) + [(82, PUP_L)] + talk(PUP_L, 'foxL', (87, 97)) + dn_l, f)
    return p


ACTIONS = {'Kitsune_IdleFoxfire': (foxfire_params, 128), 'Kitsune_IdleMask': (mask_params, 92), 'Kitsune_IdlePuppets': (puppet_params, 128)}


def build_action(fn, length):
    n = length * SUB
    q = follow([merge(IDLE)] + [fn(i / SUB) for i in range(1, n)] + [merge(IDLE)])
    for i in range(n + 1):                                            # the springs come to rest on the idle pose
        t = ease((i / SUB - (length - 12)) / 12.0)
        if t > 0:
            for c in ('hips', 'spine', 'head'):
                q[i][c] = lerp(q[i][c], IDLE[c], t)
            for c in ('armL', 'armR'):
                for fld in ('ctarget', 'pole', 'twist', 'wrist', 'shrug'):
                    q[i][c][fld] = lerp(q[i][c][fld], IDLE[c][fld], t)
    body = [solve(x) for x in q]
    return cloth([body[0]] * 40 + body)[40:]


def report(intro, idle):
    bad = []
    pin = lambda f: ({'Left'} if f >= 37 * SUB else set()) | ({'Right'} if 44 * SUB <= f <= RISE * SUB or f >= 68 * SUB else set())
    r = check('intro', intro[(APPEAR + LEAD) * SUB:], lambda i: pin(i + APPEAR * SUB))
    for k, (v, f) in sorted(r.items()):
        print('CHECK %-42s %8.3f  @%.1f' % (k, v, APPEAR + f / SUB))
    print('CHECK hand-off intro -> idle', round(pose_diff(intro[-1], idle[0]), 4))
    low = min((min((q[P + s + 'Hand' + fg + '2'] @ (REST[P + s + 'Hand' + fg + '2'].inverted() @ ARM.data.bones[P + s + 'Hand' + fg + '2'].tail_local)).z
                   for s in ('Left', 'Right') for fg in ('Index', 'Middle', 'Ring', 'Pinky', 'Thumb')), i) for i, q in enumerate(intro))
    print('CHECK lowest fingertip %.3f m @%.1f' % (low[0], low[1] / SUB))
    # smoothness: change of speed between samples, measured against the chest so the turn itself does not count
    worst = (0, 0, '')
    for i in range((LAND + LEAD + 1) * SUB, len(intro) - 1):
        for n in ('Head', 'LeftHand', 'RightHand', 'LeftForeArm', 'RightForeArm'):
            a, b, c = (intro[j][P + 'Spine2'].inverted() @ intro[j][P + n].translation for j in (i - 1, i, i + 1))
            j_ = (c - 2 * b + a).length * (30 * SUB) ** 2
            if j_ > worst[0]:
                worst = (j_, i / SUB, n)
    print('CHECK peak acceleration after landing %.0f m/s2 @%.1f %s' % worst)


if __name__ == '__main__':
    OUT = sys.argv[sys.argv.index('--') + 1]
    intro, idle, params = build_kitsune()
    report(intro, idle)
    for name, poses in (('Kitsune_SelectIntro', intro), ('Kitsune_SelectIdle', idle)):
        bake(name, poses)
    for name, (fn, length) in ACTIONS.items():
        poses = build_action(fn, length)
        bake(name, poses)
        r = check(name, poses, lambda i: {'Left', 'Right'})
        keep = [k for k in r if 'clearance' in k or 'gap' in k or 'slide' in k or 'wrist' in k or 'elbow max' in k]
        for k in sorted(keep):
            print('ACT %-20s %-32s %7.3f @%.1f' % (name, k, r[k][0], r[k][1] / SUB))
        rel = [{b: q[P + 'Spine2'].inverted() @ q[P + b].translation for b in ('LeftHand', 'RightHand', 'Head')} for q in poses]
        a, i, b = max(((rel[i + 1][b] - 2 * rel[i][b] + rel[i - 1][b]).length * (30 * SUB) ** 2, i, b) for i in range(1, len(rel) - 1) for b in rel[0])
        print('ACT %-20s peak acceleration %.0f m/s2 @%.1f %s, starts/ends off the idle by %.1f / %.1f' % (name, a, i / SUB, b, pose_diff(poses[0], idle[0]), pose_diff(poses[-1], idle[0])))
    sc = bpy.context.scene
    sc.render.fps = 30 * SUB
    bpy.ops.wm.save_as_mainfile(filepath=OUT)
    print('SELECT saved', OUT, len(intro), len(idle))
