# Character-select clips for Chicken Champion (run in Blender; reuses the solver in rogue_select.py).
#   Chicken_SelectIntro: 96 frames (3.2 s) hop-in landing, puff up, double-biceps flex with two pulses
#                        and head bobs, point at the camera, settle. Its last frame is the idle's frame 0.
#   Chicken_SelectIdle : 120 frames (4.0 s) seamless loop: weight onto his right foot, two breaths,
#                        two head bobs and a glance to his left, an impatient left toe tap, feather ruffle.
# Rig notes: short legs (hips 0.55 m over the ankles), short arms (0.38 m), two-joint feather fingers,
# no jaw, comb or tail bones, so the beak cannot open and the comb rides the head rigidly.
# Signs in this solver: + pitch/bend/nod lean back, + tilt toward his right shoulder, + yaw/turn to his left.
import bpy, math, os
from mathutils import Vector, Quaternion, Matrix
from mathutils.kdtree import KDTree

ARM_NAME = 'Chicken_Armature'
HERE = os.path.dirname(globals().get('__file__') or r"C:\Users\Giang\UnityLearn\HIJACK HIGHWAY\Tools\Blender\x")
exec(open(os.path.join(HERE, 'rogue_select.py'), encoding='utf-8').read(), globals())

HANDS.update({
    'point': dict(Index=(0, 0, 0), Middle=(70, 0, 60), Ring=(0, 0, 0), Pinky=(0, 0, 0), Thumb=(35, 0, 30)),
    'fist': dict(Index=(75, 0, 70), Middle=(75, 0, 70), Ring=(0, 0, 0), Pinky=(0, 0, 0), Thumb=(40, 0, 35)),
    'relaxed': dict(Index=(10, 0, 12), Middle=(14, 0, 16), Ring=(0, 0, 0), Pinky=(0, 0, 0), Thumb=(8, 0, 8)),
    'open': dict(Index=(2, 0, 2), Middle=(3, 0, 3), Ring=(0, 0, 0), Pinky=(0, 0, 0), Thumb=(0, 0, 0)),
})


def ball_for(ankle_xy, yaw, side):
    """Ball (ToeBase) position that puts the ankle at ankle_xy with the given toe-out."""
    s = 1 if side == 'Left' else -1
    Ry = rz(s * (yaw - s * REST_TOE_OUT[side]))
    a = ANKLE_FROM_BALL[side]
    b = Vector((ankle_xy[0], ankle_xy[1], 0)) - Ry @ Vector((a.x, a.y, 0))
    return (b.x, b.y, 0.0)


YAW_L, YAW_R = 11, 13                       # toe-out (rest mesh is 24 deg, the rules allow 15)
BALL_L = ball_for((0.166, -0.100), YAW_L, 'Left')
BALL_R = ball_for((-0.160, -0.104), YAW_R, 'Right')
IDLE_HZ = -0.001                            # about 10 deg of knee bend


def ctl(abd, fwd, reach):
    return ct(abd, fwd, reach, 1)


def ctr(abd, fwd, reach):
    return ct(abd, fwd, reach, -1)


ARM_L = dict(ctarget=ctl(41, 9, 0.985), pole=(0.15, 0.5, -0.1), hand='relaxed', twist=8, wrist=(5, 0), shrug=0)
ARM_R = dict(ctarget=ctr(38, 12, 0.98), pole=(-0.15, 0.5, -0.1), hand=('relaxed', 'open', 0.3), twist=-4, wrist=(-3, 0), shrug=0)
IDLE = dict(yaw=0, pitch=-1, roll=0, hips=(-0.004, 0.0, IDLE_HZ), spine=(4, 1.5, -2), head=(0, -4, 1), bob=0,
            armL=ARM_L, armR=ARM_R,
            footL=dict(ball=BALL_L, yaw=YAW_L, heel=0, turn=0, toe_up=0),
            footR=dict(ball=BALL_R, yaw=YAW_R, heel=0, turn=0, toe_up=0))


# ---------------------------------------------------------------- Clip 1: intro (frames 0-96)
def hop_height(f):                  # falls from 20 cm, toes touch on frame 6 (gravity, not eased)
    return 0.20 * max(0.0, 1 - (f / 6.0) ** 2) if f < 6 else 0.0


FLEX_L = (0.205, -0.030, 0.180)     # fist about 20 cm beside the head, forearm up, elbow out at shoulder height
FLEX_R = (-0.200, -0.035, 0.175)
SQZ = lambda t, s: (t[0] - s * 0.02, t[1], t[2] + 0.012)     # pulse: elbow 10 deg tighter


def arm_keys(side):
    s = 1 if side == 'L' else -1
    c = ctl if side == 'L' else ctr
    base = ARM_L if side == 'L' else ARM_R
    flex = FLEX_L if side == 'L' else FLEX_R
    k = lambda **kw: dict(base, **kw)
    fl = dict(pole=(s * 0.6, 0.05, -0.15), hand='fist', twist=s * -35, wrist=(-10, 0))
    keys = [
        (0, k(ctarget=c(60, 6, 0.975), pole=(s * 0.4, 0.4, -0.2), hand='open', wrist=(-6, 0))),   # wings out for the drop
        (6, k(ctarget=c(68, 3, 0.975), pole=(s * 0.4, 0.4, -0.2), hand='open', wrist=(-12, 0))),  # flare on impact
        (11, k(ctarget=c(57, 7, 0.975), pole=(s * 0.4, 0.4, -0.2), hand='open')),
        (17, k(ctarget=c(48, -8, 0.95), pole=(s * 0.45, 0.4, -0.05), hand='relaxed')),
        (26, k(ctarget=c(56, -26, 0.87), pole=(s * 0.45, 0.35, 0.15), hand='relaxed', shrug=6, twist=s * -8)),   # wind up behind, elbows up
        (29, k(ctarget=c(60, -24, 0.87), pole=(s * 0.45, 0.35, 0.15), hand='relaxed', shrug=7, twist=s * -10)),
        # the elbow swings from up to down; the pole passes behind so it never lines up with the arm
        (31, k(ctarget=(s * 0.27, 0.06, -0.06), pole=(s * 0.1, 0.6, 0.0), hand=('relaxed', 'fist', 0.4), shrug=6, twist=s * -16)),
        (33, k(ctarget=(s * 0.27, 0.0, 0.09), pole=(s * 0.2, 0.5, -0.3), hand=('relaxed', 'fist', 0.8), shrug=4, twist=s * -26)),
        (35, k(ctarget=flex, **fl)), (37, k(ctarget=flex, **fl)),
        (39, k(ctarget=SQZ(flex, s), shrug=10, **fl)), (42, k(ctarget=flex, shrug=1, **fl)),
        (48, k(ctarget=SQZ(flex, s), shrug=10, **fl)), (52, k(ctarget=flex, shrug=1, **fl)),
        (56, k(ctarget=flex, **fl)),
    ]
    if side == 'R':                  # point at the camera along an arc, then back down
        pnt = dict(pole=(-0.3, 0.4, -0.3), hand='point', twist=-25, wrist=(4, 0))
        keys += [(59, k(ctarget=(-0.24, -0.20, 0.06), pole=(-0.5, 0.2, -0.2), hand=('fist', 'point', 0.5), twist=-30)),
                 (62, k(ctarget=c(24, 72, 0.99), **pnt)), (66, k(ctarget=c(24, 71, 0.99), **pnt)),
                 (74, k(ctarget=c(25, 70, 0.99), **pnt)),
                 (79, k(ctarget=c(34, 38, 0.98), hand='relaxed', twist=-12)),
                 (86, dict(ARM_R)), (96, dict(ARM_R))]
    else:                            # left wing drops to his side
        keys += [(60, k(ctarget=(0.27, -0.04, 0.03), pole=(0.6, 0.1, -0.3), hand=('fist', 'relaxed', 0.5), twist=-10)),
                 (64, k(ctarget=c(50, 12, 0.97), pole=(0.3, 0.4, -0.2), hand='relaxed', twist=6)),
                 (69, k(ctarget=c(43, 10, 0.985), hand='relaxed')),
                 (86, dict(ARM_L)), (96, dict(ARM_L))]
    return keys


KEYS_L, KEYS_R = arm_keys('L'), arm_keys('R')


def intro_params(f):
    p = merge(IDLE)
    hx0, hy0, hz0 = IDLE['hips']
    hz = channel([(0, 0.02), (6, -0.010), (10, -0.050), (13, -0.040), (17, -0.025), (23, -0.004), (29, -0.003),
                  (32, -0.012), (35, -0.006), (38, -0.011), (42, -0.005), (48, -0.011), (52, -0.005), (56, -0.006),
                  (62, -0.012), (68, -0.011), (76, -0.010), (86, hz0)], f)
    hx = channel([(0, 0), (56, 0), (64, 0.04), (74, 0.04), (86, hx0)], f)
    hy = channel([(0, 0), (6, 0.015), (10, 0.045), (16, 0.025), (24, 0.0), (86, hy0)], f)
    p['hips'] = (hx, hy, hz + hop_height(f))
    p['pitch'] = channel([(0, -2), (6, -6), (10, -14), (16, -6), (24, 1), (56, 0), (64, -2), (74, -2), (86, IDLE['pitch'])], f)
    p['roll'] = channel([(0, 0), (56, 0), (64, 2), (74, 1.8), (86, IDLE['roll'])], f)
    g = max(0, f - 2)                                    # belly/chest 2 frames behind the hips
    p['spine'] = (channel([(0, 2), (6, -2), (10, -10), (13, -4), (17, 2), (24, 10), (29, 13), (32, 6), (35, 8),
                           (38, 6), (42, 8), (48, 6), (52, 8), (56, 8), (62, 4), (70, 5), (76, 5), (86, IDLE['spine'][0])], g),
                  channel([(0, 0), (56, 0), (64, -4), (74, -4), (86, IDLE['spine'][1])], g),
                  channel([(0, 0), (56, 0), (62, 8), (74, 7), (86, IDLE['spine'][2])], g))
    h = max(0, f - 3)                                    # head 3 frames behind
    nod = channel([(0, -4), (6, 4), (10, -8), (14, 3), (18, 0), (24, 5), (29, 7), (32, -2), (35, 0), (56, 0),
                   (62, -4), (74, -3), (86, IDLE['head'][1])], h)
    tilt = channel([(0, 0), (58, 0), (63, 15), (74, 13), (86, IDLE['head'][2])], h)
    turn = channel([(0, 0), (58, 0), (63, -6), (74, -5), (86, IDLE['head'][0])], h)
    p['head'] = (turn, nod, tilt)
    # chicken bobs: quick forward slide of the head on each flex pulse (neck forward, head counter-rotated)
    p['bob'] = channel([(0, 0), (8, 0), (10, 14), (14, 0), (35, 0), (37, 34), (40, -8), (43, 0),
                        (45, 0), (47, 34), (50, -8), (53, 0)], f)
    fa = max(0, f - 1)
    p['armL'] = arm_channel(KEYS_L, max(0, f - 2))       # the left wing trails the right a touch
    p['armR'] = arm_channel(KEYS_R, fa)
    fl, fr = dict(IDLE['footL']), dict(IDLE['footR'])
    if f <= 9:
        heel = channel([(0, 26), (6, 20), (9, 0)], f)
        air = f < 6
        fall = hop_height(f)
        flat = channel([(0, 0), (2, 0), (6, 1)], f)       # toes reach for the floor, touch first, then the heel rolls down
        fl.update(ball=(BALL_L[0] - 0.015, BALL_L[1], fall) if air else BALL_L, heel=heel, toe_flat=flat)
        fr.update(ball=(BALL_R[0] + 0.015, BALL_R[1], fall) if air else BALL_R, heel=heel, toe_flat=flat)
    p['footL'], p['footR'] = fl, fr
    return p


# ---------------------------------------------------------------- Clip 2: idle (frames 0-120)
def idle_params(f):
    p = merge(IDLE)
    cyc = lambda per, lag=0: (1 - math.cos(2 * math.pi * (f - lag) / per)) / 2
    sw_keys = [(0, 0), (6, 0), (44, 1), (90, 1), (114, 0), (120, 0)]     # 1 = weight on his right foot
    sw, swl, swh = channel(sw_keys, f), channel(sw_keys, max(0, f - 4)), channel(sw_keys, max(0, f - 5))
    breath = cyc(60)
    hx0, hy0, hz0 = IDLE['hips']
    p['hips'] = (lerp(hx0, -0.03, sw), hy0, hz0 - 0.004 * sw)
    p['roll'] = lerp(IDLE['roll'], -1.5, sw)            # free (left) hip drops
    b0, s0, t0 = IDLE['spine']
    p['spine'] = (b0 + 2.0 * breath, lerp(s0, -3.5, swl), lerp(t0, -5, swl))          # belly lags 4 frames
    bob = channel([(0, 0), (30, 0), (32, 30), (35, -6), (37, 0), (38, 0), (40, 30), (43, -6), (45, 0), (120, 0)], f)
    look = channel([(0, 0), (46, 0), (51, 1), (58, 1), (62, 0), (120, 0)], f)              # glance left, snap back
    h0, n0, tl0 = IDLE['head']
    p['head'] = (h0 + 38 * look + lerp(0, -4, swh), n0 + 0.8 * breath + 3 * look, tl0 - 15 * look + lerp(0, 3, swh))
    p['bob'] = bob
    aL, aR = dict(IDLE['armL']), dict(IDLE['armR'])
    # wings ride the weight and the breath; the loaded (right) side hangs a little further out
    aL['ctarget'] = tuple(a + b for a, b in zip(ARM_L['ctarget'], (0.0, 0.012 * sw, 0.006 * breath)))
    aR['ctarget'] = tuple(a + b for a, b in zip(ARM_R['ctarget'], (-0.012 * sw, -0.008 * sw, 0.006 * breath)))
    aL['shrug'] = aR['shrug'] = 2.0 * breath
    ruffle = channel([(0, 0), (96, 0), (100, 1), (104, 0.2), (108, 1), (113, 0), (120, 0)], f)
    if ruffle > 0:
        aL['hand'] = ('relaxed', 'open', ruffle)
        aR['hand'] = (ARM_R['hand'], 'open', ruffle)
    p['armL'], p['armR'] = aL, aR
    tap = channel([(0, 0), (72, 0), (75, 22), (78, 2), (81, 22), (84, 0), (120, 0)], f)   # toes up 4 cm, twice
    p['footL'] = dict(IDLE['footL'], toe_up=tap)
    return p


# ---------------------------------------------------------------- build
def build_clips():
    idle_raw = [add_micro(idle_params(f), micro(f, 120), 0.7) for f in range(120)]
    idle_p = follow(idle_raw, loops=4)
    idle_p.append(idle_p[0])
    idle_poses = [solve(q) for q in idle_p]
    intro_raw = []
    for f in range(97):
        g = ease((f - 60) / 10.0) * (1 - ease((f - 84) / 8.0))
        intro_raw.append(add_micro(intro_params(f), micro(f), 0.6 * g))
    intro_p = follow(intro_raw)
    for f in range(84, 97):
        t = ease((f - 84) / 12.0)
        q = blend_params(intro_p[f], idle_p[0], t)
        q['bob'] = lerp(intro_p[f].get('bob', 0), idle_p[0].get('bob', 0), t)
        intro_p[f] = q
    intro = [solve(q) for q in intro_p]
    intro[-1] = idle_poses[0]
    return intro, idle_poses


# ---------------------------------------------------------------- mesh clearance (round belly, comb)
def _body_points():
    me = bpy.data.objects['Chicken_Mesh']
    gi = {g.index: g.name for g in me.vertex_groups}
    torso, comb = [], []
    for v in me.data.vertices:
        if not v.groups:
            continue
        g = max(v.groups, key=lambda e: e.weight)
        name = gi.get(g.group, '')
        if name in (P + 'Hips', P + 'Spine', P + 'Spine1', P + 'Spine2') and abs(v.co.x) < 0.33 and v.co.z > 0.45:
            torso.append((name, v.co.copy()))
        elif name in (P + 'Head', 'headfront') and v.co.z > 1.42:
            comb.append((P + 'Head', v.co.copy()))
    return torso, comb


TORSO, COMB = _body_points()


def clearance(poses):
    rep = {}
    least = lambda k, v, f: rep.__setitem__(k, min(rep.get(k, (1e9, 0)), (v, f)))
    worst = lambda k, v, f: rep.__setitem__(k, max(rep.get(k, (-1e9, 0)), (v, f)))
    for f, q in enumerate(poses):
        kd = KDTree(len(TORSO)); kc = KDTree(len(COMB))
        for i, (b, co) in enumerate(TORSO):
            kd.insert(q[b] @ REST[b].inverted() @ co, i)
        for i, (b, co) in enumerate(COMB):
            kc.insert(q[b] @ REST[b].inverted() @ co, i)
        kd.balance(); kc.balance()
        for s in ('Left', 'Right'):
            el, wr = pt(q, s + 'ForeArm'), pt(q, s + 'Hand')
            tips = [pt(q, s + 'Hand' + fg + '3', True) for fg in ('Index', 'Middle', 'Thumb')]
            least('hand-belly ' + s, kd.find(wr)[2], f)
            least('forearm-belly ' + s, kd.find((el + wr) / 2)[2], f)
            least('tips-belly ' + s, min(kd.find(t)[2] for t in tips), f)
            least('hand-comb ' + s, min(kc.find(t)[2] for t in [wr] + tips), f)
            worst('hand over head bone (m) ' + s, max(t.z for t in [wr] + tips) - pt(q, 'Head').z, f)
    return rep


def run_checks(intro, idle):
    out = {}
    out['intro'] = check('intro', intro, lambda f: ({'Left', 'Right'} | ({'heelLeft', 'heelRight'} if f >= 10 else set())) if f >= 7 else set())
    out['idle'] = check('idle', idle, lambda f: {'Left', 'Right', 'heelLeft', 'heelRight'})
    out['intro clear'] = clearance(intro)
    out['idle clear'] = clearance(idle)
    out['join'] = pose_diff(intro[-1], idle[0])
    out['loop'] = pose_diff(idle[0], idle[-1])
    return out


def export_shop(path):
    """Bake both clips, put them on NLA tracks and export an armature-only FBX with just these takes."""
    intro, idle = build_clips()
    bake('Chicken_SelectIntro', intro, 0)
    bake('Chicken_SelectIdle', idle, 0)
    ad = ARM.animation_data
    names = ('Chicken_SelectIntro', 'Chicken_SelectIdle')
    was = {t.name: t.mute for t in ad.nla_tracks}
    for n in names:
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
    ARM.hide_set(False)                      # a hidden armature cannot be selected, and the FBX came out empty
    for o in bpy.context.view_layer.objects:
        o.select_set(o == ARM)
    bpy.context.view_layer.objects.active = ARM
    bpy.context.scene.render.fps = 30
    # The preview rig sits under an offset empty; exported as is, every take carried that 1 m sideways
    # and Unity built the shop avatar around it (body drifted left, feet tipped). Export from the origin.
    holder = ARM.parent
    held = holder.matrix_world.copy() if holder else None
    if holder:
        holder.matrix_world = Matrix.Identity(4)
        bpy.context.view_layer.update()
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE'}, add_leaf_bones=False,
                             axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL',
                             bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=True,
                             bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0)
    if holder:
        holder.matrix_world = held
    ARM.hide_set(hidden)
    for t in ad.nla_tracks:
        t.mute = was.get(t.name, True)
    for n, v in sel.items():
        bpy.context.view_layer.objects[n].select_set(v)
    return intro, idle
