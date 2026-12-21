RIG = 'Ember_Armature'
ELBOW_HINGE = True
exec(open(r"C:\Users\Giang\UnityLearn\HIJACK HIGHWAY\Tools\Blender\rabbit_anim.py").read())

# Ember Gearheart clips (Meshy rig, run ember_rig.py and ember_lowpoly.py first). IntroRun and
# AirDive reuse the Thief / Street Dive clips in Unity. Takes: Riding, Jumping, Landing,
# Falling, Ember_Victory. Character: a cocky young mechanic; goggles up on her forehead,
# two pigtails on the EmberTail_L/R bones (parented to Head).
FY = FOOT_Y['Left']


def tails(lift, out, swing):
    """Pigtails in degrees. lift + throws them back and up (airborne), - slaps them down (landing);
    out + flares both away from the head; swing + sways both toward her left."""
    return {'EmberTail_L': (lift, -out + swing, 0), 'EmberTail_R': (lift, out + swing, 0)}


def build_e(name, keys, loop=True):
    out = []
    for f, p in keys:
        p = dict(p)
        t = p.pop('tails', (0, 0, 0))
        # Unity's Humanoid keeps only the elbow hinge of a forearm: fold any frontal 'fore'
        # raise into the hinge bend instead of letting the retarget drop it.
        for k in ('L', 'R'):
            fore = p.get('fore' + k, p.get('fore', 0))
            p['elbow' + k] = p.get('elbow' + k, p.get('elbow', 0)) + abs(fore) * 0.8
        p['fore'] = 0
        p.pop('foreL', None); p.pop('foreR', None)
        p['bones'] = dict(p.get('bones', {}), **tails(*t))
        out.append((f, p))
    return build(name, out, loop)


def P_(base, **kw):
    d = dict(base)
    d.update(kw)
    return d


# Low surf crouch, weight on the back (right) foot, left arm out for balance.
RIDE = dict(hips=(0.0, -0.13), pitch=16, roll=-2, spine=(5, 0, -4), chest=(3, 0, -8), neck=(-6, 0, 4),
            head=(-10, 0, 8), flap=-12, flapL=18, fore=0, elbow=30, hand=0, sweep=-4,
            feet={'Left': (FY - 0.19, FOOT_Z), 'Right': (FY + 0.12, FOOT_Z)}, spread=3)


# Hand poses found by a grid search on this rig (Humanoid-safe joints: arm swing and twist
# plus the elbow hinge). GOGGLES puts the right hand on the goggle rim above her right eye.
def goggles(base, t):
    """Right hand up to the goggles; t in 0..1 slides them a little."""
    return P_(base, flapR=GOG['flap'], elbowR=GOG['elbow'] + 8 * t, twistR=GOG['twist'], handR=10,
              sweepR=GOG['sweep'], head=(-4, 0, -8), roll=-1)


def fist_hip(base, side='L'):
    return P_(base, **{'flap' + side: 10, 'elbow' + side: 85, 'twist' + side: 90, 'hand' + side: -15,
                       'sweep' + side: 20})


GOG = dict(flap=80, elbow=90, twist=-60, sweep=-30)   # tune_goggles((-0.044, -0.141, 1.555)): 1.8 cm off


def hand_at(p, side='Right'):
    data = pose(p)
    for pb in ARM.pose.bones:
        pb.location = (0, 0, 0); pb.rotation_quaternion = (1, 0, 0, 0)
    for bn, (loc, q) in data.items():
        pb = ARM.pose.bones[bn]
        pb.rotation_mode = 'QUATERNION'
        if loc is not None: pb.location = loc
        pb.rotation_quaternion = q
    bpy.context.view_layer.update()
    pb = ARM.pose.bones[P + side + 'HandMiddle1'] if (P + side + 'HandMiddle1') in ARM.pose.bones else ARM.pose.bones[P + side + 'Hand']
    return ARM.matrix_world @ pb.head, ARM.matrix_world @ ARM.pose.bones[P + side + 'ForeArm'].head


def tune_goggles(target=(-0.075, -0.115, 1.585)):
    """Grid search the right-hand goggle touch on the standing pose; keeps the elbow out to the side."""
    from mathutils import Vector
    T = Vector(target)
    best = None
    for flap in range(70, 141, 10):
        for elbow in range(60, 141, 10):
            for twist in range(-120, 1, 20):
                for sweep in (-30, -15, 0, 15):
                    p = dict(STAND, flapR=flap, elbowR=elbow, twistR=twist, sweepR=sweep, handR=10)
                    h, e = hand_at(p)
                    err = (h - T).length + (0.05 if e.x > -0.20 else 0)     # elbow should flare out
                    if best is None or err < best[0]:
                        best = (err, flap, elbow, twist, sweep)
    for pb in ARM.pose.bones:
        pb.location = (0, 0, 0); pb.rotation_quaternion = (1, 0, 0, 0)
    GOG.update(flap=best[1], elbow=best[2], twist=best[3], sweep=best[4])
    return best


STAND = dict(hips=(0, 0), pitch=0, flap=0, fore=0)


# ---------- Riding: surf crouch, tap the goggles, glance back, pigtails bounce, loop 150f ----------
def riding():
    b = RIDE
    rd = P_(b, tails=(0, 6, 0))
    back = P_(b, head=(-6, 0, -46), neck=(-4, 0, -18), chest=(2, 0, -16), spine=(5, 0, -8))
    k = [(1, rd), (14, P_(b, hips=(0, -0.11), tails=(6, 8, -6))), (26, P_(b, hips=(0, -0.145), tails=(-8, 4, 4))),
         (36, P_(back, tails=(4, 8, 14))), (44, P_(back, tails=(0, 6, -8))), (54, P_(back, head=(-8, 0, -40))),
         (64, P_(b, tails=(0, 6, 10))),                                                        # glance behind
         (76, goggles(b, 0)), (82, P_(goggles(b, 1), tails=(4, 6, 0))), (88, goggles(b, 0)),
         (94, P_(goggles(b, 1), tails=(-2, 6, 0))), (104, P_(b, tails=(0, 8, -6))),                # snug the goggles
         (114, P_(b, hips=(0, -0.155), head=(-16, 0, 8), tails=(12, 10, 0))),
         (121, P_(b, hips=(0, -0.115), tails=(-10, 4, 0))),                                    # bump
         (134, P_(b, tails=(2, 6, 4))), (151, rd)]
    return build_e('Riding', k)


# ---------- Jumping: crouch, spring with a fist to the sky, knees tucked, reach (60f) ----------
def jumping():
    crouch = P_(RIDE, hips=(0.02, -0.25), pitch=30, flap=6, sweep=45, fore=10, head=(-18, 0, 0),
                feet={'Left': (FY - 0.10, FOOT_Z), 'Right': (FY + 0.07, FOOT_Z)})
    launch = P_(RIDE, hips=(-0.02, 0.05), pitch=4, roll=0, flapR=150, elbowR=20, flapL=60, fore=20, sweep=-20,
                head=(6, 0, 0), feet={'Left': (FY + 0.03, FOOT_Z - 0.03), 'Right': (FY + 0.12, FOOT_Z)})
    tuck = P_(RIDE, hips=(0, 0), pitch=20, roll=6, flapR=140, elbowR=30, flapL=40, elbowL=80, sweep=-25,
              head=(-8, 0, -6), feet={'Left': (FY - 0.24, 0.46), 'Right': (FY - 0.04, 0.40)})
    apex = P_(tuck, roll=8, flapR=150, head=(-4, 0, -10))
    reach = P_(RIDE, hips=(0, -0.02), pitch=10, flap=50, fore=30, sweep=-15, head=(-10, 0, 0),
               feet={'Left': (FY - 0.22, FOOT_Z + 0.06), 'Right': (FY + 0.05, FOOT_Z + 0.08)})
    k = [(1, RIDE), (8, P_(crouch, tails=(12, 6, 0))), (13, P_(launch, tails=(-30, 2, 0))),
         (20, P_(tuck, tails=(20, 14, 6))), (30, P_(apex, tails=(42, 18, -8))), (42, P_(apex, roll=5, tails=(36, 14, 8))),
         (50, P_(tuck, roll=2, tails=(30, 10, 0))), (56, P_(reach, tails=(28, 8, 4))), (61, P_(reach, tails=(26, 6, 0)))]
    return build_e('Jumping', k, loop=False)


# ---------- Landing: three-point landing, left fist to the roof, then back to the crouch (45f) ----------
# Shallow on purpose: the game adds its own landing crouch while RoofBalanceIK pins the feet.
def landing():
    touch = P_(RIDE, hips=(0, -0.08), pitch=14, flap=35, fore=25)
    three = P_(RIDE, hips=(-0.02, -0.18), pitch=30, roll=-4, spread=3, flapL=40, elbowL=-10, sweepL=-100,
               handL=-25, flapR=50, elbowR=10, sweepR=75, head=(-16, 0, 6), neck=(-6, 0, 0),
               feet={'Left': (FY - 0.15, FOOT_Z), 'Right': (FY + 0.10, FOOT_Z)})
    k = [(1, P_(touch, tails=(28, 10, 0))), (6, P_(three, tails=(-32, 2, 0))), (12, P_(three, tails=(14, 10, 0))),
         (16, P_(three, head=(-6, 0, 4), tails=(-6, 6, 0))), (24, P_(three, hips=(-0.01, -0.16), tails=(3, 6, 0))),
         (32, P_(RIDE, hips=(0, -0.12), tails=(0, 6, -4))), (46, P_(RIDE, tails=(0, 6, 0)))]
    return build_e('Landing', k, loop=False)


# ---------- Falling: arms windmilling, legs scissoring, pigtails streaming up, loop 72f ----------
def falling():
    k = []
    frames = list(range(1, 74, 6))
    for i, f in enumerate(frames):
        up = i % 2 == 0
        kick = (i // 2) % 2 == 0
        k.append((f, dict(hips=(0, 0), pitch=-12 + (5 if up else -4), roll=(8 if kick else -8),
                          chest=(-8, 0, 6 if kick else -6), neck=(8, 0, 0),
                          head=(-18 if up else -8, 0, 10 if kick else -10),
                          flapL=115 if up else 45, flapR=50 if up else 112, foreL=15 if up else -5,
                          foreR=-5 if up else 15, handL=20 if up else -15, handR=-15 if up else 20,
                          sweep=-20 if up else 15,
                          feet={'Left': (FY - 0.30 if kick else FY, 0.40 if kick else 0.18),
                                'Right': (FY if kick else FY - 0.30, 0.18 if kick else 0.40)},
                          spread=3, tails=(60 if up else 46, 22 if up else 16, 10 if kick else -10))))
    k[-1] = (frames[-1], k[0][1])
    return build_e('Falling', k)


# ---------- Victory for the Skin Shop: hop, fist pump, goggles snap, thumb-to-chest pose (75f) ----------
def victory():
    down = P_(STAND, hips=(0, -0.12), pitch=10, flap=-5, fore=30, head=(-10, 0, 0))
    pump = P_(STAND, hips=(0, 0.17), pitch=-4, flapR=150, elbowR=40, flapL=30, foreL=20, head=(8, 0, -6),
              feet={'Left': (FY + 0.04, FOOT_Z + 0.20), 'Right': (FY + 0.06, FOOT_Z + 0.21)})
    fist = P_(STAND, flapR=150, elbowR=40, flapL=25, head=(6, 0, -6))
    pose_ = fist_hip(goggles(P_(STAND, roll=3, spine=(0, 0, 6)), 1), 'L')
    k = [(1, STAND), (7, P_(down, tails=(10, 6, 0))), (15, P_(pump, tails=(-26, 4, 0))),
         (23, P_(down, flapR=120, tails=(26, 10, 0))), (30, P_(fist, tails=(-8, 6, 0))),
         (34, P_(fist, elbowR=80)), (38, fist), (42, P_(fist, elbowR=80)), (48, P_(fist, tails=(0, 6, 8))),
         (56, P_(pose_, tails=(4, 8, -10))), (62, P_(pose_, tails=(0, 6, 8))), (68, P_(pose_, head=(-6, 0, -14))),
         (76, STAND)]
    return build_e('Ember_Victory', k, loop=False)


ALL = [riding, jumping, landing, falling, victory]


def export_all(path, mesh='Ember_LowPoly'):
    """Put every take on its own NLA track and export armature + mesh with just these takes."""
    acts = [f() for f in ALL]
    ad = ARM.animation_data
    names = [a.name for a in acts]
    for t in list(ad.nla_tracks):
        if t.name in names:
            ad.nla_tracks.remove(t)
    for a in acts:
        t = ad.nla_tracks.new(); t.name = a.name
        st = t.strips.new(a.name, int(a.frame_range[0]), a); st.extrapolation = 'NOTHING'
    was = {t.name: t.mute for t in ad.nla_tracks}
    for t in ad.nla_tracks:
        t.mute = t.name not in names
    ad.action = None
    for pb in ARM.pose.bones:
        pb.location = (0, 0, 0); pb.rotation_quaternion = (1, 0, 0, 0)
    M = bpy.data.objects[mesh]
    sel = {o.name: o.select_get() for o in bpy.context.view_layer.objects}
    for o in bpy.context.view_layer.objects:
        o.select_set(o in (ARM, M))
    bpy.context.view_layer.objects.active = ARM
    bpy.context.scene.render.fps = FPS
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False,
                             axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE',
                             path_mode='STRIP', bake_anim=True, bake_anim_use_all_actions=False,
                             bake_anim_use_nla_strips=True, bake_anim_force_startend_keying=True,
                             bake_anim_simplify_factor=0.0)
    for t in ad.nla_tracks:
        t.mute = was.get(t.name, True)
    for n, v in sel.items():
        bpy.context.view_layer.objects[n].select_set(v)
    return names
