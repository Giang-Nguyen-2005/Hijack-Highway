exec(open(r"C:\Users\Giang\UnityLearn\HIJACK HIGHWAY\Tools\Blender\chicken_anim.py").read())

# ---------- shared poses ----------
RIDE = dict(hips=(0.0, -0.10), pitch=18, chest=(5, 0, 0), spine=(3, 0, 0), neck=(-6, 0, 0), head=(-16, 0, 0),
            flap=42, fore=12, hand=8, sweep=8,
            feet={'Left': (-0.22, 0.13), 'Right': (0.04, 0.13)}, spread=7)


def P_(base, **kw):
    d = dict(base)
    d.update(kw)
    return d


# ---------- Riding: surf balance on a car roof, loop 90f ----------
def riding():
    keys = []
    for i, f in enumerate([1, 23, 46, 68, 91]):
        ph = [0, 1, 0, -1, 0][i]
        keys.append((f, P_(RIDE,
                           roll=5 * ph, hips=(0.0, -0.10 - 0.025 * abs(ph)),
                           chest=(5, -3 * ph, 4 * ph), head=(-16 + 4 * abs(ph), -2 * ph, -6 * ph),
                           neck=(-6 - 4 * abs(ph), 0, 0),
                           flapL=42 + 14 * ph, flapR=42 - 14 * ph,
                           foreL=12 + 10 * ph, foreR=12 - 10 * ph)))
    # quick nervous wing flutter in the middle of each half (chicken twitch)
    keys.insert(1, (12, P_(keys[0][1], flapL=60, flapR=60, fore=25, head=(-10, 0, 0))))
    keys.insert(4, (57, P_(keys[3][1], flapL=60, flapR=60, fore=25, head=(-10, 0, 0))))
    keys.sort(key=lambda k: k[0])
    return build('Riding', keys)


# ---------- Jumping: crouch, launch, frantic flapping, reach for the next roof (60f) ----------
def jumping():
    crouch = P_(RIDE, hips=(0.02, -0.18), pitch=30, flap=8, sweep=35, fore=0, head=(-30, 0, 0), neck=(-5, 0, 0),
                feet={'Left': (-0.16, 0.13), 'Right': (0.0, 0.13)})
    launch = P_(RIDE, hips=(-0.04, 0.03), pitch=12, flap=80, sweep=-10, fore=30, head=(-8, 0, 0), neck=(0, 0, 0),
                feet={'Left': (-0.02, 0.10), 'Right': (0.10, 0.12)})
    tuck_up = P_(RIDE, hips=(0, 0), pitch=8, flap=100, fore=35, hand=25, sweep=-5, head=(-12, 0, 0), neck=(-4, 0, 0),
                 feet={'Left': (-0.22, 0.34), 'Right': (-0.12, 0.30)})
    tuck_dn = P_(tuck_up, flap=-5, fore=-10, hand=-15, sweep=15, head=(-18, 0, 0))
    reach = P_(RIDE, hips=(0, 0), pitch=10, flap=60, fore=20, sweep=0, head=(-14, 0, 0),
               feet={'Left': (-0.25, 0.16), 'Right': (-0.02, 0.18)})
    keys = [(1, RIDE), (7, crouch), (11, launch), (15, tuck_up), (19, tuck_dn), (23, tuck_up), (27, tuck_dn),
            (31, tuck_up), (35, tuck_dn), (39, tuck_up), (44, P_(tuck_dn, flap=10)), (50, P_(tuck_up, flap=85)),
            (55, reach), (61, P_(reach, flap=50))]
    return build('Jumping', keys)


# ---------- Landing: impact squash, wings out, settle into Riding (45f) ----------
# Shallow on purpose: the game adds its own landing crouch while RoofBalanceIK pins the feet.
def landing():
    impact = P_(RIDE, hips=(0.02, -0.13), pitch=26, flap=75, fore=35, hand=20, sweep=-5, head=(-32, 0, 0),
                neck=(-2, 0, 0), chest=(10, 0, 0), feet={'Left': (-0.20, 0.13), 'Right': (0.06, 0.13)})
    bounce = P_(RIDE, hips=(0.0, -0.06), pitch=14, flap=30, fore=0, head=(-8, 0, 0))
    keys = [(1, P_(RIDE, hips=(0, -0.02), flap=60, feet={'Left': (-0.22, 0.13), 'Right': (0.04, 0.13)})),
            (5, impact), (10, P_(impact, hips=(0.02, -0.12), flap=55)), (18, bounce),
            (26, P_(RIDE, flapL=55, flapR=55, fore=25)), (34, P_(RIDE, flap=38)), (46, RIDE)]
    return build('Landing', keys)


# ---------- Falling: panicked flailing, loop 72f ----------
def falling():
    keys = []
    frames = list(range(1, 74, 6))
    for i, f in enumerate(frames):
        up = i % 2 == 0
        kick = (i // 2) % 2 == 0
        keys.append((f, dict(hips=(0, 0), pitch=-12 + (6 if up else -4), roll=(8 if kick else -8),
                             chest=(-8, 0, 6 if kick else -6), neck=(10, 0, 0),
                             head=(-25 if up else -10, 0, 12 if kick else -12),
                             flapL=110 if up else 20, flapR=100 if up else 30,
                             foreL=40 if up else -15, foreR=35 if up else -10, handL=30 if up else -20,
                             handR=25 if up else -20, sweep=-15 if up else 20,
                             feet={'Left': (-0.30 if kick else -0.02, 0.30 if kick else 0.16),
                                   'Right': (-0.02 if kick else -0.30, 0.16 if kick else 0.30)},
                             spread=14)))
    keys[-1] = (frames[-1], keys[0][1])
    return build('Falling', keys)


# ---------- Running (IntroRun): bobbing chicken sprint, loop 20f ----------
def running():
    def contact(left):
        f = {'Left': (-0.34, 0.13), 'Right': (0.14, 0.30)}
        if not left:
            f = {'Left': (0.14, 0.30), 'Right': (-0.34, 0.13)}
        return dict(hips=(0.0, -0.03), pitch=24, yaw=(7 if left else -7), chest=(4, 0, -5 if left else 5),
                    neck=(-4, 0, 0), head=(-18, 0, 0), flapL=60 if left else 25, flapR=25 if left else 60,
                    fore=25, sweep=25, hand=15, feet=f, spread=4)

    def passing(left):
        f = {'Left': (-0.10, 0.13), 'Right': (-0.14, 0.38)}
        if not left:
            f = {'Left': (-0.14, 0.38), 'Right': (-0.10, 0.13)}
        return dict(hips=(0.0, -0.08), pitch=26, yaw=0, chest=(6, 0, 0), neck=(-14, 0, 0), head=(-6, 0, 0),
                    flap=42, fore=10, sweep=25, hand=10, feet=f, spread=4)
    keys = [(1, contact(True)), (6, passing(True)), (11, contact(False)), (16, passing(False)),
            (21, contact(True))]
    return build('Running', keys)


# ---------- AirDive: superhero chicken dive toward the next car, loop 30f ----------
def airdive():
    base = dict(hips=(0, 0), pitch=60, chest=(12, 0, 0), neck=(-25, 0, 0), head=(-35, 0, 0),
                flap=20, fore=-5, sweep=55, hand=-10,
                feet={'Left': (0.10, 0.28), 'Right': (0.16, 0.24)}, spread=5)
    keys = [(1, base), (8, P_(base, sweep=62, flap=28, roll=4, head=(-38, 0, 4))),
            (16, P_(base, sweep=50, flap=15)), (24, P_(base, sweep=62, flap=28, roll=-4, head=(-38, 0, -4))),
            (31, base)]
    return build('AirDive', keys)


ALL = [riding, jumping, landing, falling, running, airdive]
