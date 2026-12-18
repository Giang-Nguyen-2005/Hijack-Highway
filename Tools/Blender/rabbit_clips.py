RIG = 'Rabbit_Armature'
exec(open(r"C:\Users\Giang\UnityLearn\HIJACK HIGHWAY\Tools\Blender\rabbit_anim.py").read())

# Rabbit-only clips. IntroRun and AirDive reuse the Thief / Street Dive clips in Unity.
# Ears: RabbitEar_L/R were added to the Meshy rig (parented to Head) so they can twitch.
FY = FOOT_Y['Left']
RIDE = dict(hips=(0.0, -0.13), pitch=16, spine=(4, 0, 0), chest=(4, 0, 0), neck=(-6, 0, 0), head=(-10, 0, 0),
            flap=22, fore=10, elbow=30, hand=0, sweep=-6, ear=(0, 0, 0),
            feet={'Left': (FY - 0.16, FOOT_Z), 'Right': (FY + 0.10, FOOT_Z)}, spread=0)


def P_(base, **kw):
    d = dict(base)
    d.update(kw)
    return d


def scratch(base, t):
    """Right hand up to the right ear; t in 0..1 rubs the forearm."""
    return P_(base, flapR=125, foreR=55 + 12 * t, elbowR=0, handR=20, sweepR=0, head=(-4, 0, -12),
              earR=(25, 20, -10), earL=(0, 0, 0), roll=-3)


# ---------- Riding: surf stance with rabbit fidgets, loop 150f (5 s) ----------
def riding():
    b = RIDE
    k = [(1, b),
         (16, P_(b, earL=(-25, 0, 10))), (19, P_(b, earL=(10, 0, -5))), (23, b),               # ear twitch
         (34, P_(b, head=(-8, 0, 32), neck=(-6, 0, 12), chest=(4, 0, 6))),                     # look left
         (50, P_(b, head=(-8, 0, 32), neck=(-6, 0, 12), chest=(4, 0, 6), earR=(-15, 0, 0))),
         (60, P_(b, head=(-8, 0, -30), neck=(-6, 0, -12), chest=(4, 0, -6))),                  # look right
         (72, b),
         (82, scratch(b, 0)), (86, scratch(b, 1)), (90, scratch(b, 0)), (94, scratch(b, 1)),    # scratch ear
         (98, scratch(b, 0)), (110, b),
         (118, P_(b, head=(-4, 0, 0))), (120, P_(b, head=(-12, 0, 0))), (122, P_(b, head=(-4, 0, 0))),  # nose twitch
         (124, P_(b, head=(-12, 0, 0), earL=(-12, 0, 0), earR=(-12, 0, 0))), (130, b),
         (151, b)]
    return build('Riding', k)


# ---------- Jumping: bunny hop with tucked legs, ears back then perked (60f) ----------
def jumping():
    crouch = P_(RIDE, hips=(0.03, -0.30), pitch=34, flap=5, sweep=40, fore=10, head=(-24, 0, 0), ear=(-35, 0, 0),
                feet={'Left': (FY - 0.10, FOOT_Z), 'Right': (FY + 0.06, FOOT_Z)})
    launch = P_(RIDE, hips=(-0.02, 0.04), pitch=8, flap=120, fore=20, sweep=-25, head=(-6, 0, 0), ear=(-55, 0, 0),
                feet={'Left': (FY + 0.04, FOOT_Z - 0.03), 'Right': (FY + 0.12, FOOT_Z)})
    tuck = P_(RIDE, hips=(0, 0), pitch=22, flap=60, fore=70, sweep=-45, head=(-14, 0, 0), ear=(-40, 0, 0),
              feet={'Left': (FY - 0.24, 0.42), 'Right': (FY - 0.16, 0.40)})
    apex = P_(tuck, ear=(15, 0, 0), earL=(15, 12, 0), earR=(15, -12, 0), flap=75, fore=55)
    reach = P_(RIDE, hips=(0, -0.02), pitch=12, flap=55, fore=30, sweep=-15, head=(-10, 0, 0), ear=(-10, 0, 0),
               feet={'Left': (FY - 0.22, FOOT_Z + 0.06), 'Right': (FY + 0.04, FOOT_Z + 0.08)})
    k = [(1, RIDE), (8, crouch), (13, launch), (20, tuck), (30, apex), (40, P_(apex, ear=(5, 0, 0))),
         (48, P_(tuck, ear=(-10, 0, 0))), (55, reach), (61, P_(reach, ear=(-5, 0, 0)))]
    return build('Jumping', k)


# ---------- Landing: soft two-foot touch, hands to the roof, ear flick (45f) ----------
# Keep the squash shallow: PlayerVisualAnimator adds up to ~.15 m of procedural crouch on
# landing and RoofBalanceIK pins the feet, so a deep clip squash folded and splayed the knees.
def landing():
    touch = P_(RIDE, hips=(0, -0.08), pitch=14, flap=50, fore=25, ear=(-20, 0, 0))
    squash = P_(RIDE, hips=(0.03, -0.17), pitch=26, spread=3, flap=50, fore=-5, elbow=-20, sweep=-110, hand=-25, head=(-26, 0, 0),
                neck=(-8, 0, 0), ear=(28, 0, 0), feet={'Left': (FY - 0.14, FOOT_Z), 'Right': (FY + 0.08, FOOT_Z)})
    k = [(1, touch), (6, squash), (12, P_(squash, ear=(-25, 0, 0))), (16, P_(squash, earL=(20, 15, 0), earR=(-10, 0, 0))),
         (20, P_(squash, ear=(5, 0, 0))), (30, P_(RIDE, hips=(0, -0.11), ear=(-8, 0, 0))), (46, RIDE)]
    return build('Landing', k)


# ---------- Falling: ears flung up/back, limbs flailing, loop 72f ----------
def falling():
    k = []
    frames = list(range(1, 74, 6))
    for i, f in enumerate(frames):
        up = i % 2 == 0
        kick = (i // 2) % 2 == 0
        k.append((f, dict(hips=(0, 0), pitch=-14 + (5 if up else -4), roll=(7 if kick else -7),
                          chest=(-8, 0, 6 if kick else -6), neck=(8, 0, 0),
                          head=(-22 if up else -10, 0, 10 if kick else -10),
                          flapL=118 if up else 40, flapR=108 if up else 55, foreL=15 if up else -10,
                          foreR=10 if up else -5, handL=25 if up else -20, handR=20 if up else -20,
                          sweep=-20 if up else 15,
                          earL=(-70 if up else -45, 25 if up else 10, 0), earR=(-60 if up else -50, -25 if up else -8, 0),
                          feet={'Left': (FY - 0.30 if kick else FY, 0.40 if kick else 0.18),
                                'Right': (FY if kick else FY - 0.30, 0.18 if kick else 0.40)},
                          spread=4)))
    k[-1] = (frames[-1], k[0][1])
    return build('Falling', k)


# ---------- Victory: three happy bunny hops for the Skin Shop (75f) ----------
STAND = dict(hips=(0, 0), pitch=0, flap=0, fore=0, ear=(0, 0, 0))


def victory():
    def down(e):
        return P_(STAND, hips=(0, -0.14), pitch=12, flap=20, fore=30, head=(-12, 0, 0), ear=e)

    def air(h, e):
        return P_(STAND, hips=(0, h), pitch=-4, flap=122, fore=12, hand=10, head=(6, 0, 0), ear=e,
                  feet={'Left': (FY + 0.06, FOOT_Z + h + 0.03), 'Right': (FY + 0.06, FOOT_Z + h + 0.03)})
    k = [(1, STAND), (7, down((-10, 0, 0))), (14, air(0.20, (-40, 0, 0))), (21, down((25, 0, 0))),
         (28, air(0.24, (-45, 0, 0))), (35, down((20, 0, 0))), (43, air(0.30, (-50, 0, 0))),
         (52, down((30, 0, 0))), (60, P_(STAND, flap=118, fore=25, earL=(10, 18, 0), earR=(10, -18, 0), head=(4, 0, 0))),
         (68, P_(STAND, flap=118, fore=25, earL=(-10, 8, 0), earR=(-10, -8, 0), head=(4, 0, 0))), (76, STAND)]
    return build('Rabbit_Victory', k)


ALL = [riding, jumping, landing, falling, victory]
