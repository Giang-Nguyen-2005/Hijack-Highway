"""Writes Skyfang Striker for Unity: the skin (mesh, 26 face shapes, 54 bones) and one timeline with both menu clips (entrance 0-276, waiting loop 276-1476, 60 per second).
The clip file carries a one-triangle stand-in called Character with the same shape names, so the face curves come along without a second copy of her.
blender -b v3/pose/full2.blend -P u_export.py -- <Skyfang.fbx> <SkyfangShop.fbx>"""
import bpy, sys
SKIN, SHOP = sys.argv[sys.argv.index('--') + 1:][:2]
arm, body = bpy.data.objects['Skyfang_Armature'], bpy.data.objects['Character']; sc = bpy.context.scene; sc.render.fps = 60; keys = body.data.shape_keys
KW = dict(use_selection=True, add_leaf_bones=False, axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL', use_armature_deform_only=False)


def pick(*obs):
    for o in bpy.context.view_layer.objects: o.select_set(o in obs)
    bpy.context.view_layer.objects.active = arm


arm.hide_set(False); body.hide_set(False)
for d in (arm, keys): d.animation_data.action = None; [d.animation_data.nla_tracks.remove(t) for t in list(d.animation_data.nla_tracks)]
for b in arm.pose.bones: b.matrix_basis.identity()
for k in keys.key_blocks: k.value = 0
bpy.context.view_layer.update(); pick(arm, body)
bpy.ops.export_scene.fbx(filepath=SKIN, object_types={'ARMATURE', 'MESH'}, use_mesh_modifiers=False, mesh_smooth_type='OFF', bake_anim=False, **KW)

names = [k.name for k in keys.key_blocks]; me = bpy.data.meshes.new('FaceCurves'); me.from_pydata([(0, 0, 0), (.001, 0, 0), (0, .001, 0)], [], [(0, 1, 2)]); body.name = 'Skin'; face = bpy.data.objects.new('Character', me); sc.collection.objects.link(face); face.parent = arm
g = face.vertex_groups.new(name='mixamorig:Hips'); g.add([0, 1, 2], 1, 'REPLACE'); face.modifiers.new('Armature', 'ARMATURE').object = arm
for n in names:
    k = face.shape_key_add(name=n, from_mix=False)
    if n != 'Basis': k.data[0].co.z += .001
fk = me.shape_keys
for d, sfx in ((arm, ''), (fk, '_Face')):
    ad = d.animation_data or d.animation_data_create()
    for n, at in (('Skyfang_SelectIntro', 0), ('Skyfang_SelectIdle', 276)):
        t = ad.nla_tracks.new(); a = bpy.data.actions[n + sfx]; s = t.strips.new(n, at, a); s.extrapolation = 'NOTHING' if at else 'HOLD_FORWARD'; s.blend_type = 'REPLACE'
        if getattr(a, 'slots', None): s.action_slot = a.slots[0]
        print('STRIP', d.name, n, s.frame_start, s.frame_end)
sc.frame_start, sc.frame_end = 0, 1476; pick(arm, face)
for f in (0, 100, 276, 300, 400, 1476): sc.frame_set(f); print('CHECK', f, tuple(round(x, 3) for x in arm.pose.bones['mixamorig:Hips'].head), round(fk.key_blocks['Smile_L'].value, 3), round(fk.key_blocks['Blink_L'].value, 3))
bpy.ops.export_scene.fbx(filepath=SHOP, object_types={'ARMATURE', 'MESH'}, use_mesh_modifiers=False, bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0., **KW)
print('EXPORTED')
