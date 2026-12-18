RIG = 'Rogue_Armature'
ELBOW_HINGE = True
exec(open(r"C:\Users\Giang\UnityLearn\HIJACK HIGHWAY\Tools\Blender\rabbit_anim.py").read())

# Pixel Rogue clips (Meshy rig, run rogue_rig.py first). IntroRun and AirDive reuse the
# Thief / Street Dive clips in Unity. Takes: Riding, Jumping, Landing, Falling, Rogue_Victory.
FY = FOOT_Y['Left']

# Hair bones added by rogue_rig.py (parented to Head): RogueTail1/2 (ponytail), RogueTuft,
# RogueBang_L/R. A pose's hair=(lift, swing, bang) in degrees: lift + throws the hair up and
# back (airborne, falling), - lets it slam down (landing); swing sways the ponytail sideways.
def hair_bones(lift, swing, bang):
    # RogueTuft is parented to RogueTail1 and stays unrotated so the two hair pieces of the
    # ponytail root never split apart. Amounts are scaled down to keep the low-poly hair tidy.
    lift *= 0.6
    return {'RogueTail1': (lift * 0.6, 0, swing), 'RogueTail2': (lift, 0, swing * 1.3),
            'RogueBang_L': (bang * 0.7, 0, 0), 'RogueBang_R': (bang * 0.7, 0, 0)}


def build_r(name, keys):
    out = []
    for f, p in keys:
        p = dict(p)
        h = p.pop('hair', (0, 0, 0))
        # Unity's Humanoid keeps only the elbow hinge of a forearm, so fold the frontal-plane
        # 'fore' raise into the hinge bend instead of letting the retarget drop it.
        for k in ('L', 'R'):
            fore = p.get('fore' + k, p.get('fore', 0))
            p['elbow' + k] = p.get('elbow' + k, p.get('elbow', 0)) + abs(fore) * 0.8
        p['fore'] = 0
        p.pop('foreL', None); p.pop('foreR', None)
        p['bones'] = dict(p.get('bones', {}), **hair_bones(*h))
        out.append((f, p))
    return build(name, out)
RIDE = dict(hips=(0.0, -0.12), pitch=14, roll=2, spine=(4, 0, 4), chest=(3, 0, 6), neck=(-6, 0, -4),
            head=(-8, 0, -6), flap=-15, fore=0, elbow=25, hand=0, sweep=-4,
            feet={'Left': (FY - 0.17, FOOT_Z), 'Right': (FY + 0.11, FOOT_Z)}, spread=0)


def P_(base, **kw):
    d = dict(base)
    d.update(kw)
    return d


# Hand targets below were grid-searched against the rig (rest arms hang ~48 deg below level)
# using only Humanoid-safe joints: arm swing/twist plus elbow hinge (ELBOW_HINGE).
def hair_clip(base, t):
    """Left hand up to the orange hair clip on the left temple; t in 0..1 slides it."""
    return P_(base, flapL=100, foreL=0, elbowL=75 + 10 * t, twistL=-90, handL=15, sweepL=-10, head=(-4, 0, 12), roll=2)


def hip_hand(base):
    """Right fist on the hip, elbow out: the rogue's cocky stance."""
    return P_(base, flapR=10, foreR=0, elbowR=80, twistR=90, handR=-15, sweepR=20)


# ---------- Riding: cocky surf stance, glance back, fix the hair clip, loop 150f (5 s) ----------
def riding():
    b = RIDE
    cocky = hip_hand(b)
    back = P_(cocky, head=(-6, 0, 48), neck=(-4, 0, 18), chest=(2, 0, 14), spine=(4, 0, 8))
    k = [(1, b), (12, cocky), (30, P_(cocky, hips=(0, -0.10))),
         (40, P_(back, hair=(0, -14, 0))), (48, P_(back, hair=(0, 6, 0))), (58, back), (68, P_(cocky, hair=(0, 10, 0))),                                                    # glance behind
         (80, hair_clip(cocky, 0)), (86, hair_clip(cocky, 1)), (92, hair_clip(cocky, 0)),        # fix hair clip
         (98, hair_clip(cocky, 1)), (108, cocky),
         (118, P_(cocky, hips=(0, -0.14), head=(-14, 0, -6), hair=(10, 0, 6))), (124, P_(cocky, hips=(0, -0.11), hair=(-8, 0, -4))),  # bounce
         (136, b), (151, b)]
    return build_r('Riding', k)


# ---------- Jumping: crouch, spring with arms swung up, tucked side kick, reach (60f) ----------
def jumping():
    crouch = P_(RIDE, hips=(0.02, -0.24), pitch=30, flap=8, sweep=45, fore=10, head=(-18, 0, 0),
                feet={'Left': (FY - 0.10, FOOT_Z), 'Right': (FY + 0.07, FOOT_Z)})
    launch = P_(RIDE, hips=(-0.02, 0.05), pitch=6, roll=0, flap=115, fore=25, sweep=-20, head=(4, 0, 0),
                feet={'Left': (FY + 0.03, FOOT_Z - 0.03), 'Right': (FY + 0.12, FOOT_Z)})
    tuck = P_(RIDE, hips=(0, 0), pitch=18, roll=-8, flapL=95, flapR=40, foreL=20, foreR=75, elbowR=60,
              sweep=-30, head=(-10, 0, 8),
              feet={'Left': (FY - 0.26, 0.44), 'Right': (FY - 0.02, 0.30)})
    apex = P_(tuck, roll=-10, flapL=105, head=(-6, 0, 12))
    reach = P_(RIDE, hips=(0, -0.02), pitch=10, flap=50, fore=30, sweep=-15, head=(-10, 0, 0),
               feet={'Left': (FY - 0.22, FOOT_Z + 0.06), 'Right': (FY + 0.05, FOOT_Z + 0.08)})
    k = [(1, RIDE), (8, P_(crouch, hair=(10, 0, 8))), (13, P_(launch, hair=(-30, -8, -18))), (20, P_(tuck, hair=(15, 10, 10))),
         (30, P_(apex, hair=(40, 14, 30))), (42, P_(apex, roll=-6, hair=(35, -10, 25))),
         (50, P_(tuck, roll=-2, hair=(30, 0, 22))), (56, P_(reach, hair=(30, 6, 20))), (61, P_(reach, hair=(28, 0, 18)))]
    return build_r('Jumping', k)


# ---------- Landing: hero landing, right palm to the roof, left arm back (45f) ----------
# Shallow on purpose: the game adds its own landing crouch while RoofBalanceIK pins the feet.
def landing():
    touch = P_(RIDE, hips=(0, -0.08), pitch=14, flap=35, fore=25)
    hero = P_(RIDE, hips=(0.03, -0.17), pitch=28, roll=4, spread=2, flapR=45, foreR=-5, elbowR=-15, sweepR=-105,
              handR=-25, flapL=70, foreL=10, elbowL=10, sweepL=60, handL=10, head=(-14, 0, -8),
              neck=(-6, 0, 0), feet={'Left': (FY - 0.14, FOOT_Z), 'Right': (FY + 0.09, FOOT_Z)})
    k = [(1, P_(touch, hair=(28, 0, 18))), (6, P_(hero, hair=(-30, 8, -22))), (12, P_(hero, hair=(14, -6, 10))),
         (16, P_(hero, head=(-6, 0, -4), hair=(-6, 3, -4))), (24, P_(hero, hips=(0.02, -0.15), hair=(3, 0, 2))),
         (32, P_(hip_hand(RIDE), hips=(0, -0.11))), (46, RIDE)]
    return build_r('Landing', k)


# ---------- Falling: arms windmilling, legs scissoring, loop 72f ----------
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
                          spread=3, hair=(55 if up else 40, 14 if kick else -14, 40 if up else 28))))
    k[-1] = (frames[-1], k[0][1])
    return build_r('Falling', k)


# ---------- Victory: hop, fist pump, cocky hand-on-hip finish for the Skin Shop (75f) ----------
STAND = dict(hips=(0, 0), pitch=0, flap=0, fore=0)


def victory():
    down = P_(STAND, hips=(0, -0.12), pitch=10, flap=-5, fore=30, head=(-10, 0, 0))
    pump = P_(STAND, hips=(0, 0.18), pitch=-4, flapL=150, foreL=5, elbowL=40, handL=0, flapR=30, foreR=20,
              head=(8, 0, 6), feet={'Left': (FY + 0.04, FOOT_Z + 0.20), 'Right': (FY + 0.06, FOOT_Z + 0.21)})
    fist = P_(STAND, flapL=150, foreL=5, elbowL=40, flapR=25, head=(6, 0, 6))
    pose = hip_hand(P_(STAND, roll=-4, flapL=150, foreL=5, elbowL=40, head=(-4, 0, -10), spine=(0, 0, -6)))
    k = [(1, STAND), (7, P_(down, hair=(8, 0, 5))), (15, P_(pump, hair=(-25, 0, -15))), (23, P_(down, flapL=120, hair=(25, 6, 15))),
         (30, P_(fist, hair=(-8, -4, -5))),
         (34, P_(fist, elbowL=80)), (38, fist), (42, P_(fist, elbowL=80)), (48, fist),
         (58, P_(pose, hair=(0, -12, 0))), (64, P_(pose, hair=(0, 8, 0))), (68, P_(pose, head=(-6, 0, 14))), (76, STAND)]
    return build_r('Rogue_Victory', k)


ALL = [riding, jumping, landing, falling, victory]
