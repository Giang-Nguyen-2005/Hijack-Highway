"""Street Thief's own landings (ThiefRun.fbx): Hijack (palm slap) and GrappleLand (off the rope), on his own rig. The shared clips reach him through the avatar of
GameplayMotions.fbx, which turned his left foot about 80 degrees; here both feet stand from the touch to the ride on the spots and at the angles of his Riding pose.
python thief_land.py <Thief.fbx> <GameplayMotions.fbx> <Out.fbx or -> [picture folder] [colour.png]"""
import bpy, sys, math, os
from mathutils import Vector as V, Quaternion as Q, Matrix as M
T, G, out = sys.argv[1:4]; pics = sys.argv[4] if len(sys.argv) > 4 else None
P = 'mixamorig:'; S2 = ('Left', 'Right')
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; sc.render.fps = 30
bpy.ops.import_scene.fbx(filepath=T); arm = [o for o in sc.objects if o.type == 'ARMATURE'][0]; body = [o for o in sc.objects if o.type == 'MESH'][0]; own = {a.name.split('|')[-1]: a for a in bpy.data.actions}
have = set(bpy.data.actions); objs = set(sc.objects)
bpy.ops.import_scene.fbx(filepath=G); src = [o for o in sc.objects if o not in objs][0]; shared = {a.name.split('|')[-1]: a for a in bpy.data.actions if a not in have}
W = arm.matrix_world.copy(); R = {b.name: W @ b.matrix_local for b in arm.data.bones}; names = [b.name for b in arm.pose.bones]


def use(o, a):
    o.animation_data_create(); o.animation_data.action = a
    if a is not None and getattr(a, 'slots', None): o.animation_data.action_slot = a.slots[0]


def sample(o, a, f):
    use(o, a); sc.frame_set(int(f), subframe=f - int(f)); return {n: (o.pose.bones[n].location.copy(), o.pose.bones[n].matrix_basis.to_quaternion()) for n in names}


ride = sample(arm, own['RidingState'], 1); hijack = [sample(src, shared['Hijack_Grab'], f) for f in range(1, 30)]; rope = [sample(src, shared['Grapple_Land'], f) for f in range(1, 9)]
use(arm, None); use(src, None); pb = arm.pose.bones
for b in pb: b.rotation_mode = 'QUATERNION'


def put(p):
    for n, (l, q) in p.items(): pb[n].location = l; pb[n].rotation_quaternion = q; pb[n].scale = (1, 1, 1)
    bpy.context.view_layer.update()


def read(): return {n: (pb[n].location.copy(), pb[n].rotation_quaternion.copy()) for n in names}
def at(n): return W @ pb[P + n].matrix
def yaw(s): q = at(s + 'Foot').to_quaternion() @ R[P + s + 'Foot'].to_quaternion().inverted(); d = q @ V((0, -1, 0)); return math.atan2(d.x, -d.y)


put(ride); SPOT = {s: at(s + 'Foot').translation.copy() for s in S2}; FOOT = {s: at(s + 'Foot').to_quaternion() for s in S2}; TOE = {s: at(s + 'ToeBase').to_quaternion() for s in S2}; YAW = {s: yaw(s) for s in S2}
mix = lambda a, b, w: {n: (a[n][0].lerp(b[n][0], w), a[n][1].slerp(b[n][1], w)) for n in names}


def aim(n, q):                                                        # world rotation for one bone, its head stays
    m = pb[P + n].matrix.copy(); pb[P + n].matrix = W.inverted() @ (M.Translation(W @ m.translation) @ q.to_matrix().to_4x4()); bpy.context.view_layer.update()


def leg(s, goal, foot, toe):
    h, k, f = (at(s + n).translation.copy() for n in ('UpLeg', 'Leg', 'Foot')); la, lb = (k - h).length, (f - k).length
    v = goal - h; d = min(v.length, (la + lb) * .998); v = v.normalized(); y = YAW[s] * .8
    out_ = V((math.sin(y), -math.cos(y), .15)); out_ = (out_ - v * out_.dot(v)).normalized()                                     # the knee goes over the toes
    c = (la * la + d * d - lb * lb) / (2 * la * d); knee = h + v * (la * c) + out_ * (la * math.sqrt(max(0, 1 - c * c)))
    def swing(n, a, b, front):                                         # bone from a to b with its front (rest -Y) towards the bend
        r = R[P + s + n]; child = {'UpLeg': 'Leg', 'Leg': 'Foot'}[n]; ra = (R[P + s + child].translation - r.translation).normalized(); rf = V((0, -1, 0)); rf = (rf - ra * rf.dot(ra)).normalized()
        ta = (b - a).normalized(); tf = (front - ta * front.dot(ta)).normalized(); A = M((ra, rf, ra.cross(rf))).transposed(); B = M((ta, tf, ta.cross(tf))).transposed(); aim(s + n, (B @ A.inverted()).to_quaternion() @ r.to_quaternion())
    swing('UpLeg', h, knee, out_); swing('Leg', knee, h + v * d, out_); aim(s + 'Foot', foot); aim(s + 'ToeBase', toe)


def ease(x): x = max(0., min(1., x)); return x * x * (3 - 2 * x)
def grade(q, s, w, pitch): return Q((0, 0, 1), YAW[s]) @ Q((1, 0, 0), pitch) @ R[P + s + q].to_quaternion() if w is None else None


CL = {}
fr = []                                                                # palm slap: the body as it was, the feet nailed to the ride
for i, p in enumerate(hijack):
    w = ease((i - 20) / 8); put(mix(p, ride, w))
    for s in S2: leg(s, SPOT[s], FOOT[s], TOE[s])
    fr.append(read())
CL['Thief_Hijack'] = fr
fr = []; full = rope[:5]                                               # off the rope: touch on frame 2, sink on 4, up into the ride
for i in range(11):
    p = full[i] if i < 5 else mix(full[4], ride, ease((i - 4) / 6)); put(p); drop = (.17, .08, 0)[i] if i < 3 else 0.
    for s in S2:
        far = V((0, -.05 if s == 'Left' else .10, 0)) * (drop / .17); tip = Q((1, 0, 0), math.radians(18) * drop / .17)
        leg(s, SPOT[s] + far + V((0, 0, drop)), tip @ FOOT[s], tip @ TOE[s])
    fr.append(read())
CL['Thief_GrappleLand'] = fr


def bake(name, frames):
    a = bpy.data.actions.new(name); use(arm, None); arm.animation_data.action = a; last = {}
    for i, p in enumerate(frames):
        for n, (l, q) in p.items():
            q = q.copy()
            if n in last and last[n].dot(q) < 0: q.negate()
            last[n] = q; pb[n].location = l; pb[n].rotation_quaternion = q; pb[n].keyframe_insert('rotation_quaternion', frame=i)
            if n.endswith('Hips'): pb[n].keyframe_insert('location', frame=i)
    return a


made = [bake(k, v) for k, v in CL.items()]
for a in made:
    use(arm, a); worst = 0
    for i in range(int(a.frame_range[1]) + 1):
        sc.frame_set(i); t = f'{a.name} {i:2d}'
        for s in S2:
            h, k, f = (at(s + n).translation for n in ('UpLeg', 'Leg', 'Foot')); t += f' | {s[0]} yaw {math.degrees(yaw(s)):.0f} at {f.x:.2f},{f.y:.2f},{f.z:.2f} knee {math.degrees((k - h).angle(f - k)):.0f}'
        if i % 3 == 0 or 'Grapple' in a.name: print(t, '| hips %.2f' % at('Hips').translation.z)
if pics:
    os.makedirs(pics, exist_ok=True); m = bpy.data.materials.new('p'); m.use_nodes = True; nt = m.node_tree; b = [x for x in nt.nodes if x.type == 'BSDF_PRINCIPLED'][0]; t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(sys.argv[5]); nt.links.new(t.outputs[0], b.inputs[0]); body.data.materials.clear(); body.data.materials.append(m)
    w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.5, .6, .75, 1); s = bpy.data.objects.new('s', bpy.data.lights.new('s', 'SUN')); s.data.energy = 3; s.rotation_euler = (.6, .35, .4); sc.collection.objects.link(s)
    bpy.ops.mesh.primitive_plane_add(size=1.8); g = bpy.context.object; gm = bpy.data.materials.new('g'); gm.use_nodes = True; gm.node_tree.nodes['Principled BSDF'].inputs[0].default_value = (.05, .3, .12, 1); g.data.materials.append(gm)
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; sc.render.engine = 'CYCLES'; sc.cycles.samples = 5; sc.cycles.use_denoising = True; sc.render.resolution_x = sc.render.resolution_y = 230; sc.view_settings.view_transform = 'Standard'; c = V((0, 0, .7))
    for a, F in zip(made, ((0, 6, 14, 20, 28), (0, 2, 4, 6, 10))):
        use(arm, a)
        for f in F:
            sc.frame_set(f)
            for v, (az, el) in dict(back=(180, 35), front=(20, 12)).items():
                A, E = math.radians(az), math.radians(el); p = c + V((math.sin(A) * math.cos(E), -math.cos(A) * math.cos(E), math.sin(E))) * 4.2; cam.location = p; cam.rotation_euler = (c - p).to_track_quat('-Z', 'Y').to_euler(); sc.render.filepath = f'{pics}/{a.name}_{v}_{f:02d}.png'; bpy.ops.render.render(write_still=True)
if out != '-':
    use(arm, None)
    for b in pb: b.matrix_basis.identity()
    for a in list(bpy.data.actions):
        if a not in made: bpy.data.actions.remove(a)
    for a in made:
        t = arm.animation_data.nla_tracks.new(); t.name = a.name; s = t.strips.new(a.name, 0, a); s.extrapolation = 'NOTHING'
        if getattr(a, 'slots', None): s.action_slot = a.slots[0]
    for o in bpy.context.view_layer.objects: o.select_set(o == arm)
    bpy.context.view_layer.objects.active = arm; sc.frame_start = 0; sc.frame_end = 28
    bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={'ARMATURE'}, add_leaf_bones=False, axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL', use_armature_deform_only=False,
                             bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=True, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.)
    print('EXPORTED', out)
