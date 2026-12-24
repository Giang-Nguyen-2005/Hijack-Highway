"""Ember Gearheart: a cocky mechanic on a skateboard. Knees bounce to a beat, she jumps with a fist to the sky and one knee up, and stomps down on both feet."""
LOOSE = {'EmberTail': (150, 11, .9, 60)}
RIDE = P(hip=(.02, .02, -.13), hr=(8, 0, 22), sp=(4, 0, 6), hd=(-8, 0, -28), aL=(.85, -.35, -.75), aR=(.8, .35, -.72), bL=26, bR=30, eL=(.4, -1, 0), eR=(.4, -1, 0), cL=45, cR=45,
         fL=(.24, -.26, 0), fR=(.17, .32, 0), rL=(0, 46), rR=(0, 4))


def riding():
    # two beats: dip and rise with the shoulders, then a look over the car ahead with the fists loose
    a = RIDE
    d = P(a, hip=(.03, .03, -.21), hr=(12, 2, 24), sp=(8, -2, 8), hd=(-14, 0, -32), aL=(.9, -.25, -.6), aR=(.85, .25, -.6), sh=6)
    u = P(a, hip=(.01, 0, -.10), hr=(5, -2, 20), sp=(1, 2, 4), hd=(-3, 0, -24), aL=(.8, -.45, -.85), aR=(.75, .45, -.8))
    e = P(a, hip=(-.05, .03, -.17), hr=(10, -4, 16), sp=(6, 6, 0), hd=(-10, -3, -16), aL=(1, -.1, -.35), aR=(.75, .1, -.95), bL=16)
    return frames([(0, a), (12, d), (25, u), (38, d), (52, u), (74, e), (96, u), (109, d), (120, a)], 120, True)


FIST = dict(aR=(.18, .22, 1), bR=12, eR=(1, 0, 0), cR=82, wR=0)
PUSH = P(RIDE, hip=(0, .05, -.32), hr=(26, 0, 16), sp=(16, 0, 4), hd=(-26, 0, -20), aL=(.6, -.8, -.6), aR=(.55, -.6, -.75), cR=80, cL=60, rL=(16, 40))
STAR = P(hip=(0, .02, .04), hr=(4, -6, 10), sp=(-8, 4, 4), hd=(-2, 4, -12), aL=(1, -.35, -.15), bL=14, cL=40, eL=(.2, -1, -.3), **FIST, sh=6,
         fL=(.16, -.36, .20), fR=(.13, .26, .46), rL=(48, 12), rR=(24, 4), air=1.)
READY = P(hip=(0, 0, 0), hr=(14, 0, 8), sp=(10, 0, 2), hd=(-18, 0, -10), aL=(1, .1, .35), aR=(.9, .2, .5), bL=22, bR=22, cL=50, cR=60, fL=(.2, .10, .20), fR=(.2, .30, .24), rL=(8, 14), rR=(4, 8), air=1.)


def jumping():
    s2 = P(STAR, hr=(10, -2, 8), sp=(-4, 2, 2), aL=(1, -.2, .1), fL=(.16, -.28, .26), fR=(.14, .30, .42))
    return frames([(0, PUSH), (5, P(STAR, hip=(0, .06, .12), hr=(8, -2, 12), fL=(.15, -.16, .02), fR=(.14, .10, .22), air=.8)), (15, STAR), (34, s2), (48, P(STAR, aR=(.6, .2, .9), hr=(12, 0, 8), fL=(.18, -.06, .26), fR=(.17, .32, .36))), (60, READY)], 60)


def airdive():
    k = P(READY, hr=(24, 0, 14), sp=(2, 0, 4), hd=(-20, 0, -14), aL=(.8, -.7, -.1), **FIST, fL=(.15, -.34, .14), fR=(.13, .34, .40), rL=(46, 10), rR=(16, 4))
    return frames([(0, P(STAR, air=.8, fL=(.15, -.16, .02), fR=(.14, .10, .22))), (4, k), (8, P(k, aR=(.7, .3, .9))), (13, READY)], 13)


STOMP = P(hip=(0, -.04, -.42), hr=(34, 0, 10), sp=(20, 0, 4), hd=(-40, 0, -12), aL=(1, -.25, -.35), aR=(1, -.15, -.45), bL=14, bR=14, eL=(0, -1, .2), eR=(0, -1, .2), cL=80, cR=80, sh=-4,
          fL=(.36, -.06, 0), fR=(.32, .16, 0), rL=(0, 32), rR=(0, 18))


def hijack():
    t = P(READY, air=0., hip=(0, 0, -.10), hr=(14, 0, 10), fL=(.34, -.04, 0), fR=(.30, .18, 0), rL=(0, 30), rR=(0, 16))
    h = P(STOMP, hip=(0, -.03, -.38), hr=(30, 0, 10), aL=(1, -.3, -.5), aR=(1, -.2, -.6))
    pop = P(RIDE, hip=(.01, .02, -.07), hr=(2, -2, 18), sp=(-3, 2, 4), hd=(0, 0, -20), aL=(.75, -.4, -.9), aR=(.7, .3, -.9), fL=(.27, -.20, 0), fR=(.20, .28, 0), rL=(0, 42), rR=(0, 8), sh=5)
    return frames([(0, t), (4, STOMP), (10, h), (22, pop), (30, P(RIDE, hip=(.02, .02, -.17))), (38, RIDE)], 38)


def falling():
    a = P(hip=(0, 0, 0), hr=(-20, 10, -8), sp=(-10, 6, -8), hd=(12, 0, 10), aL=(.9, .2, .8), aR=(1, -.3, .3), bL=30, bR=24, cL=8, cR=8, fL=(.18, -.05, .20), fR=(.2, .40, .40), rL=(30, 10), rR=(12, 10), air=1.)
    b = P(a, hr=(-14, -10, 10), sp=(-8, -6, 8), hd=(10, 0, -12), aL=(1, -.3, .3), aR=(.9, .2, .8), bL=24, bR=30, fL=(.2, .40, .40), fR=(.18, -.05, .20), rL=(12, 10), rR=(30, 10))
    return frames([(0, a), (15, b), (30, a), (45, b), (60, a)], 60, True)


CLIPS = [('Ember_Riding', riding, True), ('Ember_Jumping', jumping, False), ('Ember_AirDive', airdive, False), ('Ember_Hijack', hijack, False), ('Ember_Falling', falling, True)]
