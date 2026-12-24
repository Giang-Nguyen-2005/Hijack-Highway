"""blender -b --factory-startup -P export.py -- <skin> <Out.fbx> [pose file]   the skin's run clips, armature only, 30 frames a second unless the pose file sets FPS"""
import sys, os
HERE = os.path.dirname(os.path.abspath(__file__)).replace('\\', '/'); args = sys.argv[sys.argv.index('--') + 1:]; skin, out = args[:2]; poses, FPS = (args + [skin])[2], 30
exec(open(HERE + '/lib.py').read()); C = "C:/Users/Giang/UnityLearn/HIJACK HIGHWAY/Assets/Art/Characters/"
FILES = dict(skyfang=('Skyfang/Skyfang.fbx', 'Skyfang/Skyfang_Color.png'), ember=('Ember/Ember.fbx', 'Ember/Color_Baked.png'), kitsune=('Kitsune/Kitsune.fbx', 'Kitsune/Color_Baked.png'))
load(C + FILES[skin][0], C + FILES[skin][1]); exec(open(f'{HERE}/{poses}.py').read()); bpy.context.scene.render.fps = FPS
made = [bake(n, f(), fps=FPS, loop=lp, loose=LOOSE) for n, f, lp in CLIPS]
ad = arm.animation_data; ad.action = None
for b in pb: b.matrix_basis.identity()
for a in made:
    t = ad.nla_tracks.new(); t.name = a.name; s = t.strips.new(a.name, 0, a); s.extrapolation = 'NOTHING'
    if getattr(a, 'slots', None): s.action_slot = a.slots[0]
    print('CLIP', a.name, a.frame_range[:])
for o in bpy.context.view_layer.objects: o.select_set(o == arm)
bpy.context.view_layer.objects.active = arm; bpy.context.scene.frame_start = 0; bpy.context.scene.frame_end = 160
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={'ARMATURE'}, add_leaf_bones=False, axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL', use_armature_deform_only=False,
                         bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=True, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.)
print('EXPORTED', out)
