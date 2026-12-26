"""The stance of a rider in the lobby, authored on the rider's own skeleton with the solver of run_moves/lib.py.
blender -b --factory-startup -P lobby_idle.py -- <graffiti|scout|rabbit> <Out.fbx>            writes the clips, armature only, 30 frames a second
blender -b --factory-startup -P lobby_idle.py -- <graffiti|scout|rabbit> <dir> clip:frame,...  draws single frames from the front and the side
Graffiti Kid and the Street Thief have no finger bones and an open hand, so their hands stay where they are not seen."""
import sys
T = 'C:/Users/Giang/UnityLearn/HIJACK HIGHWAY/'
LIB = open(T + 'Tools/Blender/run_moves/lib.py').read()
exec(LIB)
C = T + 'Assets/Art/Characters/'
MESHY = 'Thief/Meshy_AI_Masked_Street_Scout_20261211_animated_mixamo_All_animation'
RIGS = dict(graffiti=('StreetDive/StreetDive.fbx', 'StreetDive/Color.png'), scout=(MESHY + '.fbx', MESHY + '.png'), rabbit=('Rabbit/Rabbit_Runner_Animated.fbx', 'Rabbit/Color.png'))
OWN = {'Hips': 'Hips', 'Spine02': 'Spine', 'Spine01': 'Spine1', 'Spine': 'Spine2', 'neck': 'Neck', 'Head': 'Head'}
NAMES = {}                                                       # name in the solver: name in the file


def rename():
    a = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    if any(b.name.startswith(MM) for b in a.data.bones): return
    for b in list(a.data.bones):
        m = OWN.get(b.name) or (b.name if b.name.startswith(('Left', 'Right')) and '_' not in b.name else None)
        if m: NAMES[MM + m] = b.name; b.name = 'tmp:' + m
    for b in a.data.bones:
        if b.name.startswith('tmp:'): b.name = MM + b.name[4:]


exec(LIB[LIB.index('def load('):LIB.index('D0 = dict')].replace('import_scene.fbx(filepath=fbx)', 'import_scene.fbx(filepath=fbx); rename()'))
who, out = sys.argv[sys.argv.index('--') + 1:][:2]
pick = (sys.argv[sys.argv.index('--') + 1:] + [''])[2]
load(C + RIGS[who][0], C + RIGS[who][1])


def reach(p, k, point, bone='Spine'):
    """Turns arm k so that its wrist sits at a point of the resting body, which moves along with one bone."""
    s, sg = ('Left', 1) if k == 'L' else ('Right', -1)
    G = solve(p); at = G[MM + bone] @ R[MM + bone].inverted() @ V(point)
    H = G[MM + s + 'Arm'].translation; chest = G[MM + 'Spine2'].to_quaternion() @ R[MM + 'Spine2'].to_quaternion().inverted()
    v = at - H; d = chest.inverted() @ v; p['a' + k] = (d.x * sg, -d.y, d.z)
    ur, fr, hr = (R[MM + s + n].translation for n in ('Arm', 'ForeArm', 'Hand')); la, lb = (fr - ur).length, (hr - fr).length
    c = (v.length_squared - la * la - lb * lb) / (2 * la * lb); p['b' + k] = math.degrees(math.acos(max(-1, min(1, c))))


def breath(p, u, loops, deep=1.):
    s = math.sin(2 * math.pi * loops * u); a, b, c = p['sp']; p['sp'] = (a - 1.3 * s * deep, b, c); p['sh'] += 1.6 * s * deep
    a, b, c = p['hd']; p['hd'] = (a + .9 * s * deep, b, c)


# Where the wrists stay: in the pocket of the hoodie, on the hips, in the pockets of the jacket.
TITLE, HANDS, ARMS = dict(
    graffiti=('Graffiti', dict(L=(.122, -.116, .903), R=(-.122, -.116, .903)), dict(eL=(1, -.55, -.2), eR=(1, -.55, -.2), wL=28, wR=28)),
    scout=('Thief', dict(L=(.215, -.03, .955), R=(-.215, -.03, .955)), dict(eL=(1, -.6, 0), eR=(1, -.6, 0))),
    rabbit=('Rabbit', dict(L=(.135, -.012, .905), R=(-.135, -.012, .905)), dict(eL=(1, -.6, -.2), eR=(1, -.6, -.2), wL=30, wR=30, cL=8, cR=8)))[who]
LOOSE = {'RabbitEar': (160., 9., 0., 22)}

# The weight rests on one leg and changes over now and then; the head goes last.
right = P(hip=(-.055, .0, -.02), hr=(2, -4.5, -6), sp=(3, 7, 4), hd=(2, -3, 3), fL=(.30, .09, 0), rL=(0, 15), fR=(.17, -.03, 0), rR=(0, 9), **ARMS)
left = P(right, hip=(.045, .02, -.02), hr=(2, 4, 3), sp=(3, -6, -3), hd=(2, 3, -4))
CLIPS = dict(
    LobbyIdle=(9.0, True, [(0, right), (2.2, P(right, hd=(3, -5, 24), sp=(3, 7, 9))), (3.4, P(right, hd=(2, -4, 20), sp=(3, 6, 8))),
        (5.0, left), (6.4, P(left, hd=(4, 4, -22), sp=(3, -6, -8))), (7.4, P(left, hd=(3, 4, -16), sp=(3, -5, -6))), (9.0, right)], 3),
    # A siren somewhere: he ducks a little, looks over one shoulder, then the other, and shrugs it off.
    LobbyLook=(4.6, False, [(0, right), (.35, P(right, hip=(-.04, 0, -.05), sp=(9, 3, 10), hd=(8, 0, 30), sh=5)), (.75, P(right, hip=(-.05, 0, -.045), sp=(8, 4, 22), hd=(4, -4, 52), sh=6)),
        (1.45, P(right, hip=(-.05, 0, -.045), sp=(8, 4, 24), hd=(3, -4, 56), sh=6)), (1.95, P(right, hip=(-.02, .01, -.055), sp=(10, 0, -4), hd=(9, 2, -20), sh=5)),
        (2.3, P(left, hip=(.02, .01, -.045), sp=(8, -3, -20), hd=(4, 4, -50), sh=6)), (2.95, P(left, hip=(.02, .01, -.045), sp=(8, -3, -21), hd=(3, 4, -53), sh=6)),
        (3.45, P(right, hip=(-.03, 0, -.02), sp=(0, 4, 0), hd=(-5, -3, 2), sh=15)), (3.8, P(right, sp=(0, 6, 3), hd=(-6, -5, 3), sh=13)), (4.6, right)], 1),
    # Music: the head leads, the knees follow, eight beats at 100 a minute.
    LobbyNod=(4.8, False, [(0, right)] + [(.6 * b + d, P(right if b < 4 else left, hip=(-.055 if b < 4 else .045, 0, z), hd=(h, -3 if b < 4 else 3, 5 if b < 4 else -5), sp=(s, 6 if b < 4 else -5, 3 if b < 4 else -3), sh=e))
        for b in range(8) for d, z, h, s, e in ((.22, -.05, 13, 6, 0), (.5, -.018, -4, 1, 4))][:-1] + [(4.8, right)], 1))


def clip(name):
    seconds, loop, keys, breaths = CLIPS[name]; n = int(round(seconds * 30))
    def layer(p, u):
        breath(p, u, breaths)
        for k in HANDS: reach(p, k, HANDS[k])
    return bake(TITLE + '_' + name, frames(keys, n, loop, layer), loop=loop, loose=LOOSE)


made = {n: clip(n) for n in CLIPS}
if pick:
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'; shade = sc.display.shading; shade.light = 'STUDIO'; shade.color_type = 'TEXTURE'; shade.show_object_outline = True; shade.show_cavity = False
    sc.render.resolution_x, sc.render.resolution_y = 420, 700; sc.view_settings.view_transform = 'Standard'
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'; cam.data.ortho_scale = 1.9; cam.data.sensor_fit = 'VERTICAL'; centre = V((0, 0, .85))
    for it in pick.split(','):
        n, f = it.split(':'); a = next(v for k, v in made.items() if k.endswith(n)); arm.animation_data.action = a
        if getattr(a, 'slots', None): arm.animation_data.action_slot = a.slots[0]
        sc.frame_set(int(f))
        for v, az in (('front', -13), ('side', -75)):
            q = rad(az); cam.location = centre + V((math.sin(q), -math.cos(q), .3)) * 6; cam.rotation_euler = (centre - cam.location).to_track_quat('-Z', 'Y').to_euler()
            sc.render.filepath = f'{out}/{n}_{int(f):03d}_{v}.png'; bpy.ops.render.render(write_still=True)
else:
    ad = arm.animation_data; ad.action = None
    for b in pb: b.matrix_basis.identity()
    for a in made.values():
        for fc in a.fcurves:
            if fc.data_path.startswith('pose.bones["'):
                n = fc.data_path.split('"')[1]
                if n in NAMES: fc.data_path = fc.data_path.replace(n, NAMES[n], 1)
    for m, n in NAMES.items(): arm.data.bones[m].name = 'tmp:' + n
    for b in arm.data.bones:
        if b.name.startswith('tmp:'): b.name = b.name[4:]
    for a in made.values():
        t = ad.nla_tracks.new(); t.name = a.name; s = t.strips.new(a.name, 0, a); s.extrapolation = 'NOTHING'
        if getattr(a, 'slots', None): s.action_slot = a.slots[0]
        print('CLIP', a.name, a.frame_range[:])
    for o in bpy.context.view_layer.objects: o.select_set(o == arm)
    bpy.context.view_layer.objects.active = arm; bpy.context.scene.render.fps = 30; bpy.context.scene.frame_start = 0; bpy.context.scene.frame_end = 300
    bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={'ARMATURE'}, add_leaf_bones=False, axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL', use_armature_deform_only=False,
                             bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=True, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.)
    print('EXPORTED', out)
