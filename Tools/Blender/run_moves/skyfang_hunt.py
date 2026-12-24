"""Skyfang Striker's shark skill, 60 frames a second. Lengths follow SlowMoJumpingState.Skyfang.cs: the dive hits at .48 s,
the first hit holds .115 s and throws her up for .46 s, the leap runs from beat 92 to 206, a bite lands .17 s into its clip."""
exec(open(HERE + '/skyfang.py').read())
FPS = 60
GLIDE = P(hip=(0, 0, 0), hr=(66, 0, 0), sp=(-14, 0, 0), hd=(-46, 0, 0), aL=(1, -.10, .02), aR=(1, -.10, .02), bL=10, bR=10, eL=(0, -1, -.4), eR=(0, -1, -.4), wL=6, wR=6, cL=6, cR=6, fL=(.10, -.08, .04), fR=(.12, -.20, .12), rL=(52, 4), rR=(58, 6), air=1.)
REAR = P(hip=(0, 0, 0), hr=(-20, 0, -22), sp=(-22, 0, -16), hd=(34, 0, 30), aL=(.75, .75, .30), aR=(.75, -.75, .85), bL=20, bR=78, eL=(0, -1, -.5), eR=(.6, -.6, .5), wL=10, wR=0, cL=10, cR=92, fL=(.12, .44, .48), fR=(.16, -.22, .32), rL=(24, 0), rR=(40, 12), air=1.)
SPEAR = P(hip=(0, 0, 0), hr=(52, 0, -26), sp=(6, 0, -18), hd=(-34, 0, 36), aL=(.45, .95, -.25), aR=(.80, -.80, .60), bL=8, bR=74, eL=(0, -1, -.5), eR=(.6, -.6, .5), cL=8, cR=92, fL=(.10, .16, .30), fR=(.12, -.36, .14), rL=(30, 0), rR=(56, 8), air=1.)
SLAM = P(hip=(0, -.02, -.52), hr=(36, 0, -40), sp=(38, 0, -14), hd=(-34, 0, -4), aL=(.85, -.75, .70), aR=(.10, .55, -1), bL=8, bR=4, eL=(0, -1, -.2), eR=(1, -.3, 0), wL=-10, wR=0, cL=8, cR=95, fL=(.18, .46, 0), fR=(.22, -.36, .03), rL=(0, -24), rR=(24, 62))
SQUASH = P(SLAM, hip=(0, -.03, -.60), hr=(44, 0, -42), sp=(44, 0, -14), aL=(.80, -.80, .85))
KICK = P(hip=(0, 0, 0), hr=(4, 0, 0), sp=(-20, 0, 0), hd=(14, 0, 0), aL=(.35, .25, 1), aR=(.35, .25, 1), bL=8, bR=8, eL=(1, -.3, 0), eR=(1, -.3, 0), cL=8, cR=8, fL=(.09, -.10, .02), fR=(.11, -.20, .06), rL=(58, 2), rR=(58, 2), air=1.)
TUCK = P(hip=(0, 0, 0), hr=(30, 0, 0), sp=(34, 0, 0), hd=(20, 0, 0), aL=(.35, .75, -.50), aR=(.35, .75, -.50), bL=60, bR=60, fL=(.12, .46, .62), fR=(.14, .36, .56), rL=(30, 0), rR=(34, 0), air=1.)
HANG = P(hip=(0, 0, 0), hr=(18, 6, 14), sp=(-14, 4, 8), hd=(38, 0, -10), aL=(1, -.25, .45), aR=(1, -.35, .20), bL=14, bR=22, cL=6, cR=6, wL=14, wR=10, fL=(.16, .34, .44), fR=(.22, -.22, .22), rL=(24, 6), rR=(46, 14), air=1.)
DROP = P(HANG, hr=(10, 0, -30), sp=(2, 0, -6), hd=(12, 0, 34), aL=(.9, .2, .75), aR=(.9, -.3, .75), fL=(.10, .40, .16), fR=(.16, -.32, .20), rL=(8, -30), rR=(16, 46), air=.6)
SURF = P(RIDE, hip=(0, -.02, -.26), hr=(16, 0, -46), sp=(8, -2, -4), aL=(1, .30, -.16), aR=(1, -.20, -.10), bL=14, bR=20, fL=(.10, .48, 0), fR=(.15, -.42, 0))
CROUCH = P(SURF, hip=(0, -.04, -.62), hr=(34, 0, -50), sp=(24, 0, -6), hd=(-38, 0, 52), aL=(1, .25, .30), aR=(1, -.25, .42), fL=(.12, .54, 0), fR=(.18, -.48, 0))
WIND_L = P(SURF, hip=(-.10, -.02, -.36), hr=(18, -10, -66), sp=(8, -8, -22), hd=(-14, 4, 92), aL=(.35, .75, .55), aR=(1, -.3, .1), bL=60, bR=16, cL=60)
CUT_L = P(SURF, hip=(.14, .02, -.40), hr=(22, 16, -34), sp=(12, 14, 14), hd=(-16, -6, 34), aL=(1, .12, -.02), aR=(1, -.45, .45), bL=4, bR=14, cL=4, wL=-8)
WIND_R = P(SURF, hip=(.10, 0, -.36), hr=(18, 10, -30), sp=(8, 8, 18), hd=(-12, -4, 6), aL=(1, -.1, .15), aR=(.30, .75, .60), bL=16, bR=70, cR=60)
CUT_R = P(SURF, hip=(-.14, .02, -.40), hr=(20, -16, -62), sp=(12, -14, -20), hd=(-16, 6, 48), aL=(1, -.10, .50), aR=(1, .20, -.02), bL=14, bR=4, cR=4, wR=-8)
back = lambda p, turns=1: P(p, hr=(p['hr'][0] - 360 * turns, *p['hr'][1:]))                       # the same pose after a back flip


def glide():
    a = P(GLIDE, aL=(1, -.06, .10), aR=(1, -.14, -.06)); b = P(GLIDE, hr=(63, 3, 0), sp=(-17, 0, 0), aL=(1, -.16, -.10), aR=(1, -.06, .12), fL=(.10, -.16, .09), fR=(.12, -.12, .07))
    c = P(GLIDE, hr=(68, -3, 0), aL=(1, -.10, .14), aR=(1, -.16, -.08), fL=(.10, -.10, .05), fR=(.12, -.22, .13))
    return frames([(0, a), (34, b), (68, c), (100, a)], 100, True)


def dive():
    hold = P(REAR, hr=(-26, 0, -26), sp=(-26, 0, -20), bR=88)
    return frames([(0, P(GLIDE, hr=(46, 0, -4), sp=(-12, 0, 0), aL=(1, .30, -.18), aR=(1, .10, -.10), fL=(.10, .06, .12))), (9, REAR), (15, hold), (21, SPEAR), (28, P(SPEAR, hr=(40, 0, -14), sp=(14, 0, -2), aR=(.5, .1, .6), bR=60, fL=(.15, .36, .18), fR=(.17, -.36, .18), rR=(44, 16), air=.7)), (40, P(SPEAR, hr=(36, 0, -10), sp=(16, 0, 2), aR=(.45, .2, .55), bR=54, fL=(.16, .42, .15), fR=(.18, -.36, .19), rR=(42, 18), air=.65))], 40)


def vault():
    return frames([(0, SLAM), (3, SQUASH), (7, P(SQUASH, hip=(0, -.03, -.63))), (12, KICK), (16, KICK), (21, back(TUCK, .42)), (26, back(TUCK, .86)), (31, back(P(GLIDE, hr=(52, 0, 0), aL=(1, .1, .3), aR=(1, .1, .3)))), (36, back(GLIDE))], 36)


def rise():
    look = P(HANG, hr=(24, -6, -6), aL=(1, -.1, .25), aR=(1, -.15, .5), fL=(.18, .22, .34), fR=(.2, -.06, .34))
    k = [(92, SLAM), (95, SQUASH), (99, P(SQUASH, hip=(0, -.03, -.63))), (105, KICK), (110, KICK), (117, back(TUCK, .34)), (125, back(TUCK, .82)), (134, back(HANG)), (152, back(look)), (166, back(HANG)), (182, back(DROP)),
         (190, back(P(CROUCH, hip=(0, -.02, -.34)))), (194, back(CROUCH)), (200, back(CROUCH)), (212, back(SURF))]
    return frames(k, 120)


def surf():
    b = P(SURF, hip=(.03, .02, -.31), hr=(18, 3, -50), sp=(10, -5, -6), hd=(-12, 2, 52), aL=(1, .36, -.04), aR=(1, -.26, -.22), wL=12, bR=15); c = P(SURF, hip=(-.03, -.04, -.23), hr=(13, -3, -42), aL=(1, .22, -.28), aR=(1, -.12, .02), wR=6)
    return frames([(0, SURF), (22, b), (45, SURF), (67, c), (90, SURF)], 90, True)


def bite(wind, cut, lean): return lambda: frames([(0, SURF), (5, wind), (10, cut), (18, P(cut, hip=(lean, .02, -.46))), (32, SURF)], 32)


def toss():
    fly = P(HANG, hr=(-14, 0, -20), sp=(-24, 0, 0), hd=(22, 0, 14), aL=(.8, .1, 1), aR=(.85, -.2, .9), bL=8, bR=10, fL=(.10, .06, .14), fR=(.14, -.34, .22), rL=(48, 0), rR=(58, 8))
    return frames([(0, SURF), (4, P(CROUCH, hip=(0, -.04, -.5))), (10, P(KICK, hr=(8, 0, -20))), (20, fly), (32, P(fly, hr=(4, 0, -26), sp=(-8, 0, -4), aL=(1, .1, .55), aR=(1, -.3, .5))), (44, READY), (52, READY)], 52)


CLIPS = [('Skyfang_HuntGlide', glide, True), ('Skyfang_HuntDive', dive, False), ('Skyfang_HuntVault', vault, False), ('Skyfang_HuntRise', rise, False), ('Skyfang_HuntSurf', surf, True),
         ('Skyfang_HuntBiteL', bite(WIND_L, CUT_L, .12), False), ('Skyfang_HuntBiteR', bite(WIND_R, CUT_R, -.12), False), ('Skyfang_HuntToss', toss, False)]
