"""Tricks through a ring of the Green Hook, for every skin but Kitsune (he has his own). The poses are shared in the body's terms and solved
on each skin's own skeleton, so nothing is retargeted. Frame CROSS is the moment the hips are in the middle of the ring.
blender -b --factory-startup -P ring.py -- <Look> <Out.fbx or -> [picture folder]"""
import sys, os
HERE = os.path.dirname(os.path.abspath(__file__)).replace('\\', '/'); args = sys.argv[sys.argv.index('--') + 1:]; look, out = args[:2]; pics = (args + [None])[2]
C = "C:/Users/Giang/UnityLearn/HIJACK HIGHWAY/Assets/Art/Characters/"; T = 'Thief/Meshy_AI_Masked_Street_Scout_20261211_animated_mixamo_All_animation'
FILES = dict(Thief=(T + '.fbx', T + '.png'), StreetDive=('StreetDive/StreetDive.fbx', 'StreetDive/Color.png'), Chicken=('Chicken/Chicken_Champion_Animated.fbx', 'Chicken/Color.png'),
             Rabbit=('Rabbit/Rabbit_Runner_Animated.fbx', 'Rabbit/Color.png'), Rogue=('Rogue/Pixel_Rogue.fbx', 'Rogue/Color.png'),
             Ember=('Ember/Ember.fbx', 'Ember/Color_Baked.png'), Skyfang=('Skyfang/Skyfang.fbx', 'Skyfang/Skyfang_Color.png'))
code = open(HERE + '/lib.py').read()
if look == 'StreetDive':                                            # his bones carry other names
    for a, b in (("'mixamorig:'", "''"), ("('Spine', 'Spine1', 'Spine2')", "('Spine02', 'Spine01', 'Spine')"), ("'Spine2'", "'Spine'"), ("('Neck', 'Head')", "('neck', 'Head')")):
        assert a in code, a; code = code.replace(a, b)
exec(code); load(C + FILES[look][0], C + FILES[look][1])
CROSS, LAST = 9, 20

# he lets go of the rope with his weight back and his knees up, and ends upright with the right hand up for the next one
COIL = P(hr=(14, 0, 0), sp=(16, 0, 0), hd=(-20, 0, 0), aL=(.55, -.5, -.6), aR=(.45, .1, .9), bL=40, bR=30, cL=45, cR=45, fL=(.13, .20, .42), fR=(.13, .02, .34), rL=(20, 6), rR=(30, 6), air=1.)
REACH = P(hr=(10, 0, 0), sp=(2, 0, 0), hd=(-14, 0, 0), aL=(.8, .1, -.45), aR=(.18, .45, 1), bL=34, bR=14, cL=30, cR=20, fL=(.12, .30, .36), fR=(.12, -.20, .10), rL=(14, 6), rR=(38, 6), sh=6, air=1.)
turned = lambda p, x=0, y=0, z=0, **k: P(p, hr=(p['hr'][0] + x, p['hr'][1] + y, p['hr'][2] + z), **k)

# head first, one long line from the fists to the toes
LINE = P(hr=(80, 0, 0), sp=(-8, 0, 0), hd=(-38, 0, 0), aL=(.16, .10, 1), aR=(.16, .10, 1), bL=5, bR=5, cL=60, cR=60, sh=16, fL=(.07, -.05, .01), fR=(.07, -.05, .01), rL=(62, 2), rR=(62, 2), air=1.)
def dart():
    bow = P(LINE, hr=(72, 0, 0), sp=(-18, 0, 0), fL=(.08, -.22, .03), fR=(.08, -.16, .02))
    return frames([(0, COIL), (5, P(LINE, hr=(60, 0, 0), sp=(6, 0, 0))), (9, LINE), (12, bow), (16, P(COIL, hr=(34, 0, 0), aL=(.8, .3, .2))), (20, REACH)], LAST)

# the same dive as a screw: one arm leads, the other lies on the hip
def twist():
    s = P(LINE, aL=(.22, -.12, -1), aR=(.06, .10, 1), bL=12, bR=4, hd=(-30, 0, 0), fL=(.05, -.05, .01), fR=(.05, .02, .05), rR=(56, 0))
    return frames([(0, COIL), (4, turned(s, x=-14, y=40)), (9, turned(s, y=185)), (14, turned(s, x=-16, y=325)), (17, turned(COIL, x=12, y=356, aL=(.9, .1, 0))), (20, turned(REACH, y=360))], LAST)

# a ball round the knees, thrown open on the far side
def ball():
    b = P(hr=(0, 0, 0), sp=(46, 0, 0), hd=(26, 0, 0), aL=(.18, .75, -.80), aR=(.18, .75, -.80), bL=62, bR=62, eL=(1, -.2, -.3), eR=(1, -.2, -.3), cL=55, cR=55, fL=(.09, .30, .72), fR=(.09, .30, .72), rL=(26, 4), rR=(26, 4), air=1.)
    o = P(hr=(0, 0, 0), sp=(-14, 0, 0), hd=(-6, 0, 0), aL=(1, .05, .45), aR=(1, .05, .45), bL=8, bR=8, cL=6, cR=6, fL=(.42, .02, .05), fR=(.42, .02, .05), rL=(40, 16), rR=(40, 16), air=1.)
    return frames([(0, COIL), (4, turned(b, x=70)), (9, turned(b, x=205)), (13, turned(b, x=318, sp=(24, 0, 0), hd=(4, 0, 0))), (16, turned(o, x=364)), (20, turned(REACH, x=360))], LAST)

# feet first: a flying side kick, right heel through the ring
def kick():
    k = P(hr=(-38, 20, 62), sp=(26, 0, -14), hd=(6, 0, -40), aL=(.8, -.35, .15), aR=(.5, -.6, .1), bL=50, bR=34, cL=70, cR=70, fL=(.10, .06, .60), fR=(.95, .42, .92), rL=(30, 6), rR=(-10, 10), air=1.)
    w = P(COIL, hr=(0, 6, 40), sp=(20, 0, 0), hd=(-6, 0, -30), fL=(.10, .24, .62), fR=(.14, .34, .70), aL=(.7, .5, .2), aR=(.4, .6, .2), bL=70, bR=70, cL=70, cR=70)
    return frames([(0, COIL), (4, w), (8, k), (11, P(k, hr=(-34, 22, 66), aL=(.9, -.3, .4))), (16, P(REACH, hr=(6, 0, 18), hd=(-10, 0, -14))), (20, REACH)], LAST)

# a slow back somersault laid out long, arms wide
def layout():
    a = P(hr=(0, 0, 0), sp=(-26, 0, 0), hd=(-18, 0, 0), aL=(1, -.15, .25), aR=(1, -.15, .25), bL=6, bR=6, cL=6, cR=6, fL=(.07, -.24, .04), fR=(.07, -.20, .03), rL=(58, 2), rR=(58, 2), air=1.)
    return frames([(0, COIL), (4, turned(a, x=-60, aL=(.6, .1, 1), aR=(.6, .1, 1))), (9, turned(a, x=-180)), (14, turned(a, x=-300)), (17, turned(COIL, x=-356, aL=(.9, .1, .1))), (20, turned(REACH, x=-360))], LAST)

# let go too early or too late: thrown sideways, arms and legs grabbing at the air
def slip():
    a = P(hr=(20, 26, 16), sp=(10, 12, 8), hd=(-14, -20, -10), aL=(.9, .2, .7), aR=(.9, -.4, -.2), bL=36, bR=44, cL=8, cR=8, fL=(.24, .30, .46), fR=(.22, -.30, .12), rL=(10, 14), rR=(36, 10), air=1.)
    b = P(a, hr=(34, -24, -14), sp=(8, -14, -8), hd=(-24, 18, 10), aL=(.9, -.5, -.1), aR=(.9, .3, .7), fL=(.22, -.28, .14), fR=(.26, .32, .48), rL=(36, 10), rR=(10, 14))
    c = P(a, hr=(22, 14, 8), sp=(6, 6, 4), aL=(.9, .4, .3), aR=(.8, .1, .6))
    return frames([(0, COIL), (5, a), (10, b), (15, c), (20, REACH)], LAST)

CLIPS = [('Dart', dart), ('Twist', twist), ('Ball', ball), ('Kick', kick), ('Layout', layout), ('Slip', slip)]
ad = arm.animation_data_create(); made = [bake(look + '_Ring' + n, f()) for n, f in CLIPS]
if pics:
    os.makedirs(pics, exist_ok=True); exec(open(HERE + '/stage.py').read()); stage(190, 210); roof.hide_render = True
    for a in made:
        ad.action = a
        if getattr(a, 'slots', None): ad.action_slot = a.slots[0]
        for f in (0, 3, 6, 9, 12, 15, 18, 20):
            sc.frame_set(f)
            for v in ('game', 'side'): view(v, None, 5.6 * L / .7); sc.render.filepath = f'{pics}/{look}_{a.name.split("Ring")[1]}_{v}_{f:02d}.png'; bpy.ops.render.render(write_still=True)
if out != '-':
    ad.action = None
    for b in pb: b.matrix_basis.identity()
    for a in made:
        t = ad.nla_tracks.new(); t.name = a.name; s = t.strips.new(a.name, 0, a); s.extrapolation = 'NOTHING'
        if getattr(a, 'slots', None): s.action_slot = a.slots[0]
    for o in bpy.context.view_layer.objects: o.select_set(o == arm)
    bpy.context.view_layer.objects.active = arm; bpy.context.scene.render.fps = 30; bpy.context.scene.frame_start = 0; bpy.context.scene.frame_end = LAST
    bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={'ARMATURE'}, add_leaf_bones=False, axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL', use_armature_deform_only=False,
                             bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=True, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=.02)
    print('EXPORTED', out)
