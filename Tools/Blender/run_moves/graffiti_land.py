"""Graffiti Kid's landing (StreetDiveRun.fbx). The body is the shared palm-slap Hijack_Grab as his own avatar plays it; read on his rig it turned
the left foot 97 degrees sideways and wrung the shin. Here both feet stand from the touch to the ride on the spots and at the angles of his Riding pose,
and the legs bend like hinges between them.
blender -b --factory-startup -P graffiti_land.py -- <poses.json> <Out.fbx or -> [picture folder]      poses.json: world matrices per bone, dumped by Unity"""
import sys, os, json, bpy, math
HERE = os.path.dirname(os.path.abspath(__file__)).replace('\\', '/'); args = sys.argv[sys.argv.index('--') + 1:]; src, out = args[:2]; pics = (args + [None])[2]
exec(open(HERE + '/lib.py').read().replace("'mixamorig:'", "''")); C = "C:/Users/Giang/UnityLearn/HIJACK HIGHWAY/Assets/Art/Characters/StreetDive/"
load(C + 'StreetDive.fbx', C + 'Color.png'); data = json.load(open(src))
AX = M(((-1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))                      # Unity (right, up, forward) to this file (left is +X, front is -Y)
mat = lambda m: M((m[0:4], m[4:8], m[8:12], (0, 0, 0, 1))); rest_u = {n: mat(m) for n, m in data['rest'].items()}
size = R['Head'].translation.z / rest_u['Head'].translation.y; print('SIZE', size)


def read(fr):
    G = {}
    for n, m in fr.items():
        if n not in R: continue
        x = AX @ mat(m) @ rest_u[n].inverted() @ AX.inverted(); G[n] = M.Translation(V((x @ (R[n].translation / size)) * size)) @ (x.to_quaternion() @ R[n].to_quaternion()).to_matrix().to_4x4()
    return G


turn = lambda G, n: G[n].to_quaternion() @ R[n].to_quaternion().inverted()
def yaw(G, s): d = turn(G, s + 'Foot') @ V((0, -1, 0)); return math.atan2(d.x, -d.y)      # to his left
ride = read(data['Riding'][0]); SIDES = ('Left', 'Right'); SPOT = {s: V((*ride[s + 'Foot'].translation.xy, R[s + 'Foot'].translation.z)) for s in SIDES}; YAW = {s: yaw(ride, s) for s in SIDES}
print('RIDE', {s: (round(math.degrees(YAW[s])), [round(x, 2) for x in SPOT[s]]) for s in SIDES})


def stand(G):
    G = {n: m.copy() for n, m in G.items()}; mid = sum((G[s + 'Foot'].translation for s in SIDES), V()) / 2; go = sum(SPOT.values(), V()) / 2 - mid
    low = min(G[s + 'Foot'].translation.z for s in SIDES); go.z = R['LeftFoot'].translation.z - low
    for m in G.values(): m.translation += go
    for s in SIDES:
        rest = lambda n: R[n]; h, k, f = (G[s + n].translation.copy() for n in ('UpLeg', 'Leg', 'Foot')); ur, kr, ar = (R[s + n].translation for n in ('UpLeg', 'Leg', 'Foot'))
        def put(n, q, pos): G[n] = M.Translation(pos) @ (q @ R[n].to_quaternion()).to_matrix().to_4x4()
        la, lb = (kr - ur).length, (ar - kr).length; v = SPOT[s] - h; dist = min(v.length, (la + lb) * .995); d = (f - h).normalized(); bend = (k - h) - d * (k - h).dot(d)
        limb(put, rest, s, ('UpLeg', 'Leg'), h, v.normalized(), dist, la, lb, bend.normalized() if bend.length > .02 else V((math.sin(YAW[s]), -math.cos(YAW[s]), 0)), V((0, -1, 0)))
        q = Q((0, 0, 1), YAW[s]); put(s + 'Foot', q, h + v.normalized() * dist); put(s + 'ToeBase', q, h + v.normalized() * dist + q @ (R[s + 'ToeBase'].translation - ar))
    for n in list(G):                                                                            # pockets and laces ride on the bone that carries them
        b = pb[n]
        if n.startswith('GK_') or n.endswith('_end'): G[n] = G[b.parent.name] @ R[b.parent.name].inverted() @ R[n]
    return G


old = dict(Graffiti_Hijack=[read(f) for f in data['Hijack']], Graffiti_GrappleLand=[read(f) for f in data['GrappleLand']]); new = {k: [stand(g) for g in v] for k, v in old.items()}
for k in old:
    for i in range(0, len(old[k]), 4):
        for w, S in (('old', old), ('new', new)):
            g = S[k][i]; print('F', k, i, w, *(f"{s[0]} yaw {math.degrees(yaw(g, s)):.0f} at {[round(x, 2) for x in g[s + 'Foot'].translation]}" for s in SIDES), 'hips', round(g['Hips'].translation.z, 2), 'tilt', round(math.degrees((turn(g, 'LeftFoot') @ V((0, 0, 1))).angle(V((0, 0, 1))))))
KEEP = [('StreetDive_Hijack', new['Graffiti_Hijack']), ('StreetDive_GrappleLand', new['Graffiti_GrappleLand'])]
if pics:
    os.makedirs(pics, exist_ok=True); exec(open(HERE + '/stage.py').read()); stage(300, 360)
    S = {f'{w}_{k[9:]}': bake(w + k, [dict(G=g) for g in v]) for w, T in (('old', old), ('new', new)) for k, v in T.items()}
    for k, a in S.items():
        arm.animation_data.action = a
        if getattr(a, 'slots', None): arm.animation_data.action_slot = a.slots[0]
        for f in ((0, 4, 14, 20, 28) if 'Hijack' in k else (0, 2, 4, 6, 8)):
            sc.frame_set(f); at = V((*((pb['LeftFoot'].head + pb['RightFoot'].head) / 2)[:], )); at = arm.matrix_world @ at; at.z = 0
            for v in ('game', 'front'): view(v, at, 3.4); roof.location.x, roof.location.y = at.x, at.y; sc.render.filepath = f'{pics}/{k}_{v}_{f:02d}.png'; bpy.ops.render.render(write_still=True)
if out != '-':
    ad = arm.animation_data_create(); made = [bake(n, [dict(G=g) for g in v]) for n, v in KEEP]; ad.action = None
    for b in pb: b.matrix_basis.identity()
    for a in made:
        t = ad.nla_tracks.new(); t.name = a.name; s = t.strips.new(a.name, 0, a); s.extrapolation = 'NOTHING'
        if getattr(a, 'slots', None): s.action_slot = a.slots[0]
    for o in bpy.context.view_layer.objects: o.select_set(o == arm)
    bpy.context.view_layer.objects.active = arm; bpy.context.scene.render.fps = 30; bpy.context.scene.frame_start = 0; bpy.context.scene.frame_end = 40
    bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={'ARMATURE'}, add_leaf_bones=False, axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL', use_armature_deform_only=False,
                             bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=True, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.)
    print('EXPORTED', out)
