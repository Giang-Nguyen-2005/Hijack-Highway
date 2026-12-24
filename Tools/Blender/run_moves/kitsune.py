"""Kitsune Striker: a low ninja lunge on the roof, a leap with his arms streaming behind him, a landing with one palm on the roof.
The first stance (KitsuneGameplay.fbx) had the hips turned left and the feet right, more than 100 degrees apart."""
LOOSE = {'KitsuneHair': (190, 14, .5, 16), 'KitsuneSash': (110, 9, 1.1, 60)}
GAME = "C:/Users/Giang/UnityLearn/HIJACK HIGHWAY/Assets/Art/Characters/Kitsune/KitsuneGameplay.fbx"
PUSH = P(hip=(0, .06, -.36), hr=(34, 0, -30), sp=(18, 0, -6), hd=(-34, 0, 34), aL=(.5, -.75, -.6), aR=(.5, -.75, -.6), bL=8, bR=8, cL=20, cR=20, fL=(.12, .34, 0), fR=(.16, -.32, .03), rL=(0, -20), rR=(20, 50))
LEAP = P(hip=(0, .10, .10), hr=(34, 0, -10), sp=(4, 0, 0), hd=(-32, 0, 10), aL=(.36, -.74, -.62), aR=(.36, -.74, -.62), bL=6, bR=6, eL=(1, 0, -.4), eR=(1, 0, -.4), cL=14, cR=14,
         fL=(.10, .12, .30), fR=(.12, -.34, .06), rL=(20, 2), rR=(52, 6), air=.9)
NINJA = P(LEAP, hip=(0, .02, .04), hr=(48, 4, -8), sp=(8, 0, 4), hd=(-50, 0, 6), aL=(.40, -.66, -.72), aR=(.34, -.70, -.60), tL=-50, tR=-50, fL=(.10, .24, .54), fR=(.11, -.36, .14), rL=(34, 2), rR=(58, 4), air=1.)
READY = P(hip=(0, 0, 0), hr=(18, 0, -30), sp=(14, 0, -6), hd=(-24, 0, 32), aL=(.95, .35, .15), aR=(.6, .5, .45), bL=16, bR=20, cL=10, cR=12, fL=(.12, .36, .26), fR=(.18, -.06, .32), rL=(4, -16), rR=(18, 34), air=1.)


def flip(p):
    """The same pose for the other side of the body."""
    q = dict(p)
    for a in 'abetwcfr': q[a + 'L'], q[a + 'R'] = p[a + 'R'], p[a + 'L']
    for k in ('hr', 'sp', 'hd'): q[k] = (p[k][0], -p[k][1], -p[k][2])
    q['hip'] = (-p['hip'][0],) + tuple(p['hip'][1:]); return q


# a low lunge, right foot ahead; hips, chest and both feet all look the same way
RIDE = P(hip=(0, .03, -.24), hr=(16, 0, 22), sp=(12, 0, 4), hd=(-18, 0, -26), aL=(.8, -.55, -.62), aR=(.85, -.12, -.70), bL=12, bR=16, eL=(.4, -1, 0), eR=(.4, -1, 0), wL=6, wR=6, cL=16, cR=22,
         fL=(.17, -.42, 0), fR=(.13, .36, 0), rL=(0, 44), rR=(0, -4))


def riding():
    b = P(RIDE, hip=(.02, .07, -.28), hr=(19, 2, 25), sp=(15, 2, 6), hd=(-23, 0, -31), aL=(.85, -.6, -.45), aR=(.9, -.2, -.55))
    c = P(RIDE, hip=(-.02, 0, -.21), hr=(13, -2, 19), sp=(9, -2, 2), hd=(-14, 0, -21), aL=(.75, -.5, -.75), aR=(.8, 0, -.82))
    def road(p, u): p['hip'] = (p['hip'][0], p['hip'][1], p['hip'][2] + .006 * math.sin(u * 2 * math.pi * 4))
    return frames([(0, RIDE), (32, b), (64, RIDE), (96, c), (128, RIDE)], 128, True, road)


# right palm on the roof, left arm thrown up behind, then he rises into the lunge
SLAM = P(RIDE, hip=(0, .04, -.60), hr=(40, 0, 20), sp=(26, 0, 6), hd=(-46, 0, -24), aL=(.75, -.75, .10), aR=(.30, .42, -1), bL=6, bR=6, eR=(1, -.3, 0), wL=0, wR=-40, cL=10, cR=4,
         fL=(.20, -.50, .03), fR=(.20, .30, 0), rL=(24, 40), rR=(0, 4))


def hijack():
    t = P(RIDE, hip=(0, 0, -.14), hr=(18, 0, 24), aL=(.9, -.3, .2), aR=(.7, .5, .2), fL=(.18, -.36, 0), fR=(.16, .34, 0), rR=(0, 0))
    h = P(SLAM, hip=(0, .04, -.57), hr=(38, 0, 21), aL=(.75, -.75, 0))
    up = P(RIDE, hip=(0, .05, -.30), hr=(20, 0, 23), sp=(14, 0, 4), hd=(-24, 0, -27), aL=(.85, -.6, -.4), aR=(.85, .1, -.55), fL=(.18, -.44, 0), fR=(.15, .35, 0), rL=(4, 42))
    return frames([(0, t), (4, SLAM), (10, h), (22, up), (36, RIDE)], 36)


def swingland():
    """Letting go of the rope keeps its own landing, then settles into the new stance."""
    a = taken(GAME, 'Kitsune_SwingLand', 2); out = []
    for i, p in enumerate(a):
        p = a[min(i, 11)]; u = max(0., min(1., (i - 9) / 13)); out.append(blend(p, RIDE, u * u * (3 - 2 * u)) if u > 0 else p)
    return out


def jumping():
    n2 = P(NINJA, hr=(54, -4, -4), sp=(6, 0, -4), aL=(.34, -.70, -.58), aR=(.42, -.62, -.74), fL=(.10, .14, .46), fR=(.11, -.30, .18))
    sw = P(NINJA, hr=(36, 0, -18), sp=(10, 0, 0), hd=(-38, 0, 18), aL=(.95, -.35, -.35), aR=(.9, -.45, -.25), tL=-20, tR=-20, fL=(.11, .30, .38), fR=(.15, -.20, .28), rL=(16, -6), rR=(40, 18))
    return [flip(p) for p in frames([(0, PUSH), (5, LEAP), (15, NINJA), (36, n2), (49, sw), (60, READY)], 60)]


def airdive():
    d = P(NINJA, hr=(56, 0, -10), fL=(.10, .10, .34), fR=(.11, -.34, .04))
    return [flip(p) for p in frames([(0, LEAP), (4, d), (8, P(d, hr=(40, 0, -18), aL=(.8, -.5, -.4), aR=(.7, -.5, -.3))), (13, READY)], 13)]


def falling():
    a = P(hip=(0, 0, 0), hr=(-26, 12, 14), sp=(-10, 6, 10), hd=(18, 0, -14), aL=(.8, .1, 1), aR=(1, -.4, .1), bL=26, bR=16, cL=6, cR=6, fL=(.15, .44, .44), fR=(.2, -.10, .18), rL=(16, 8), rR=(38, 10), air=1.)
    b = P(a, hr=(-20, -10, -8), sp=(-8, -6, -10), hd=(14, 0, 12), aL=(1, -.4, .1), aR=(.8, .1, 1), bL=16, bR=26, fL=(.18, -.10, .18), fR=(.17, .44, .44), rL=(38, 10), rR=(16, 8))
    return frames([(0, a), (17, b), (34, a), (51, b), (68, a)], 68, True)


CLIPS = [('Kitsune_Riding', riding, True), ('Kitsune_Jumping', jumping, False), ('Kitsune_AirDive', airdive, False), ('Kitsune_Hijack', hijack, False), ('Kitsune_SwingLand', swingland, False), ('Kitsune_Falling', falling, True)]
