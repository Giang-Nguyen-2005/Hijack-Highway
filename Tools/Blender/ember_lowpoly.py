"""Ember Gearheart, faceted low-poly look (run after ember_rig.py, in Blender via MCP).

Copies Ember_Mesh to Ember_LowPoly, collapses it to 35% of its faces while the face and eyes
(front of the head) are kept dense, drops the custom normals and shades every face flat.
Vertex groups and UVs survive the collapse, so the rig and the texture stay as they are.
"""
import bpy

SRC = bpy.data.objects['Ember_Mesh']
old = bpy.data.objects.get('Ember_LowPoly')
if old:
    bpy.data.objects.remove(old)
lp = SRC.copy()
lp.data = SRC.data.copy()
lp.name = lp.data.name = 'Ember_LowPoly'
for c in SRC.users_collection:
    c.objects.link(lp)

keep = lp.vertex_groups.new(name='LP_Protect')
keep.add([v.index for v in lp.data.vertices
          if 1.40 < v.co.z < 1.60 and v.co.y < -0.03 and abs(v.co.x) < 0.11], 1.0, 'REPLACE')
dec = lp.modifiers.new('LP_Decimate', 'DECIMATE')
dec.decimate_type = 'COLLAPSE'
dec.ratio = 0.35
dec.vertex_group = keep.name
dec.invert_vertex_group = True
dec.vertex_group_factor = 8
lp.modifiers.move(lp.modifiers.find(dec.name), 0)        # before the Armature modifier

bpy.context.view_layer.objects.active = lp
for o in bpy.context.view_layer.objects:
    o.select_set(o == lp)
bpy.ops.object.modifier_apply(modifier=dec.name)
lp.vertex_groups.remove(lp.vertex_groups['LP_Protect'])   # look it up again: applying the modifier invalidates the old reference
if lp.data.has_custom_normals:
    bpy.ops.mesh.customdata_custom_splitnormals_clear()
for p in lp.data.polygons:
    p.use_smooth = False

# merged vertices can gather more than 4 bones: keep Unity's 4 and renormalise
bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
SRC.hide_set(True)
SRC.hide_render = True
print('ember_lowpoly:', len(lp.data.vertices), 'verts', sum(len(p.vertices) - 2 for p in lp.data.polygons), 'tris')
