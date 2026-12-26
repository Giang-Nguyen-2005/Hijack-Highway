"""Comic pictures of the cars of the garage: flat paint, one hard shadow, an ink line around the shape.

blender -b --python Tools/Blender/car_icons.py [-- 16 17 ...]       (run from the project folder; numbers draw only those cars)
writes Tools/UI/Cars/<n>.png, which Tools/UI/shouts.py packs into Assets/Resources/UI/Cars.png.
"""
import math
import os
import sys

import bpy
from mathutils import Vector

ROOT = os.getcwd().replace('\\', '/')
CARS = ROOT + '/Assets/Art/Models/Vehicles/'
OUT = ROOT + '/Tools/UI/Cars/'
W, H = 640, 440
ONLY = [int(a) for a in sys.argv[sys.argv.index('--') + 1:]] if '--' in sys.argv else []
# The order of CarHunt.Cars. The cars after the taxi start at 16, behind the closing events (CarHunt.Picture).
LIST = [('Rgsdev_LowPoly/Police Sedan/Police Sedan.fbx', {'body black': '2B356B'}),
        ('Rgsdev_LowPoly/Ambulance/Ambulance.fbx', {}),
        ('Rgsdev_LowPoly/Monster Truck/Monster Truck.fbx', {}),
        ('Rgsdev_LowPoly/Firetruck/Firetruck.fbx', {}),
        ('Rgsdev_LowPoly/Sports/Sports.fbx', {}),
        ('Rgsdev_LowPoly/Limousine/Limousine.fbx', {}),
        ('Awb_MobileCars/Models/Military Vehicle_3.fbx', {}),
        ('Rgsdev_LowPoly/Taxi/Taxi.fbx', {}),
        ('Rgsdev_LowPoly/Muscle/Muscle.fbx', {}),
        ('Rgsdev_LowPoly/Roadster/Roadster.fbx', {'body black': '2B356B'}),
        ('Rgsdev_LowPoly/Muscle 2/Muscle 2.fbx', {'body grey': 'C3D0E6'}),
        ('Rgsdev_LowPoly/Truck with trailer/Truck with trailer.fbx', {}),
        ('MapCars/Ramen Truck.fbx', {}),
        ('MapCars/Snowcat.fbx', {}),
        ('MapCars/Dune Buggy.fbx', {})]
PAINT = {'body beige': 'FFE9B4', 'body dark green': '1E8A4C', 'body dark purple': '8A3A34', 'body dark blue': '2C4AA8',
         'body light yellow': 'FFE234', 'body black': '39457A', 'body blue': '2A6FB0', 'body light blue': '2FB2E8', 'body white': 'FFF1D8',
         'body red': 'E8332C', 'body grey': 'A9B3C6', 'body dark grey': '5C6684', 'body yellow': 'FFC42E',
         'body dark yellow': 'E59A1E', 'windows': '2A6FB0', 'headlights': 'FFF3C4', 'rear lights': 'FF5A3C',
         'wheels': 'D9E3EE', 'tires': '171B30', 'flashers siren red': 'FF3B30', 'flashers siren blue': '2F8BFF',
         'siren red': 'FF3B30', 'siren blue': '2F8BFF'}


def linear(code):
    out = []
    for i in (0, 2, 4):
        v = int(code[i:i + 2], 16) / 255
        out.append(((v + .055) / 1.055) ** 2.4 if v > .04 else v / 12.92)
    return (*out, 1)


def toon(mat, colour=None, picture=None, shade=.62, cut=.18):
    mat.use_nodes = True
    tree = mat.node_tree
    tree.nodes.clear()
    new, link = tree.nodes.new, tree.links.new
    out, glow = new('ShaderNodeOutputMaterial'), new('ShaderNodeEmission')
    lit, value, ramp = new('ShaderNodeBsdfDiffuse'), new('ShaderNodeShaderToRGB'), new('ShaderNodeValToRGB')
    mix = new('ShaderNodeMix')
    mix.data_type, mix.blend_type = 'RGBA', 'MULTIPLY'
    mix.inputs[0].default_value = 1
    ramp.color_ramp.interpolation = 'CONSTANT'
    ramp.color_ramp.elements[0].color = (shade * .86, shade * .92, shade * 1.12, 1)
    ramp.color_ramp.elements[1].position = cut
    lit.inputs[0].default_value = (1, 1, 1, 1)
    link(lit.outputs[0], value.inputs[0])
    link(value.outputs[0], ramp.inputs[0])
    link(ramp.outputs[0], mix.inputs[7])
    if picture:
        node = new('ShaderNodeTexImage')
        node.image = picture
        link(node.outputs[0], mix.inputs[6])
    else:
        mix.inputs[6].default_value = colour
    link(mix.outputs[2], glow.inputs[0])
    link(glow.outputs[0], out.inputs[0])


bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = 'BLENDER_EEVEE_NEXT'
scene.view_settings.view_transform = 'Standard'
scene.render.film_transparent = True
scene.render.resolution_x, scene.render.resolution_y = W, H
scene.eevee.taa_render_samples = 32
sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN'))
scene.collection.objects.link(sun)
sun.data.energy = 3.2
sun.data.use_shadow = False       # the ink shell would throw its shadow over the whole car
sun.rotation_euler = Vector((.55, .75, -.75)).to_track_quat('-Z', 'Y').to_euler()
eye = bpy.data.objects.new('eye', bpy.data.cameras.new('eye'))
scene.collection.objects.link(eye)
scene.camera = eye
FOV = math.radians(24)
eye.data.sensor_fit = 'HORIZONTAL'
eye.data.angle = 2 * math.atan(math.tan(FOV / 2) * W / H)
PITCH = math.radians(16)
eye.rotation_euler = (math.pi / 2 - PITCH, 0, 0)

ink = bpy.data.materials.new('ink')
ink.use_nodes = True
ink.node_tree.nodes.clear()
end, dark = ink.node_tree.nodes.new('ShaderNodeOutputMaterial'), ink.node_tree.nodes.new('ShaderNodeEmission')
dark.inputs[0].default_value = linear('0A1225')
ink.node_tree.links.new(dark.outputs[0], end.inputs[0])
ink.use_backface_culling = True

for index, (path, own) in enumerate(LIST):
    index += 8 if index > 7 else 0
    if ONLY and index not in ONLY:
        continue
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=CARS + path)
    fresh = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in fresh if o.type == 'MESH']
    root = bpy.data.objects.new('root', None)
    scene.collection.objects.link(root)
    for o in fresh:
        if o.parent is None:
            o.parent = root
    root.rotation_euler[2] = math.radians(-38)
    bpy.context.view_layer.update()
    paints = {m for o in meshes for m in o.data.materials if m}
    print('CAR', index, path, sorted(m.name for m in paints))
    for m in paints:
        name = m.name.split('.')[0].lower().replace('_', ' ').replace('rgs ', '')
        art = next((n.image for n in m.node_tree.nodes if n.type == 'TEX_IMAGE' and n.image), None) if m.use_nodes else None
        if name in PAINT:
            toon(m, linear({**PAINT, **own}[name]))
        else:
            if art is None or not art.has_data:
                found = [f for d, _, fs in os.walk(CARS + path.split('/')[0]) for f in [os.path.join(d, x) for x in fs]
                         if f.lower().endswith(('.png', '.tga', '.jpg')) and 'olor' in os.path.basename(f)]
                print('   picture', found[:3])
                art = bpy.data.images.load(found[0]) if found else None
            toon(m, linear('7E8C54'), art)
    corners = [o.matrix_world @ v.co for o in meshes for v in o.data.vertices]
    middle = sum(corners, Vector()) / len(corners)
    back = eye.rotation_euler.to_matrix()
    right, up, away = back @ Vector((1, 0, 0)), back @ Vector((0, 1, 0)), back @ Vector((0, 0, -1))
    for _ in range(3):
        us = [(p - middle).dot(right) for p in corners]
        vs = [(p - middle).dot(up) for p in corners]
        middle += right * (max(us) + min(us)) / 2 + up * (max(vs) + min(vs)) / 2
    half = max((max(us) - min(us)) / 2 / (W / H), (max(vs) - min(vs)) / 2)
    near = max((middle - p).dot(away) for p in corners)
    eye.location = middle - away * (half / math.tan(FOV / 2) / .9 + near * .6)
    for o in meshes:
        o.data.materials.append(ink)
        m = o.modifiers.new('ink', 'SOLIDIFY')
        m.thickness = half * .042 / abs(o.matrix_world.to_scale()[0])
        m.offset, m.use_flip_normals, m.use_rim, m.use_quality_normals = 1, True, False, True
        m.material_offset = len(o.data.materials) - 1
    scene.render.filepath = OUT + str(index) + '.png'
    bpy.ops.render.render(write_still=True)
    for o in fresh + [root]:
        bpy.data.objects.remove(o)

# ---------------------------------------------------------------- the closing events of the maps
if ONLY:
    sys.exit()
import struct


def block(name, colour, make, at, turn=(0, 0, 0), **shape):
    make(location=at, rotation=turn, **shape)
    o = bpy.context.object
    o.name = name
    m = bpy.data.materials.new(name)
    toon(m, linear(colour))
    o.data.materials.append(m)
    return o


def shoot(index, meshes, yaw, pitch=16, line=.042):
    """Frames the pieces and draws them with an ink line."""
    root = bpy.data.objects.new('root', None)
    scene.collection.objects.link(root)
    for o in meshes:
        world = o.matrix_world.copy()
        o.parent = root
        o.matrix_world = world
    root.rotation_euler[2] = math.radians(yaw)
    eye.rotation_euler = (math.pi / 2 - math.radians(pitch), 0, 0)
    bpy.context.view_layer.update()
    corners = [o.matrix_world @ v.co for o in meshes for v in o.data.vertices]
    middle = sum(corners, Vector()) / len(corners)
    back = eye.rotation_euler.to_matrix()
    right, up, away = back @ Vector((1, 0, 0)), back @ Vector((0, 1, 0)), back @ Vector((0, 0, -1))
    us, vs = [(p - middle).dot(right) for p in corners], [(p - middle).dot(up) for p in corners]
    middle += right * (max(us) + min(us)) / 2 + up * (max(vs) + min(vs)) / 2
    half = max((max(us) - min(us)) / 2 / (W / H), (max(vs) - min(vs)) / 2)
    near = max((middle - p).dot(away) for p in corners)
    eye.location = middle - away * (half / math.tan(FOV / 2) / .9 + near * .6)
    for o in meshes:
        o.data.materials.append(ink)
        m = o.modifiers.new('ink', 'SOLIDIFY')
        m.thickness = half * line / abs(o.matrix_world.to_scale()[0])
        m.offset, m.use_flip_normals, m.use_rim, m.use_quality_normals = 1, True, False, True
        m.material_offset = len(o.data.materials) - 1
    scene.render.filepath = OUT + str(index) + '.png'
    bpy.ops.render.render(write_still=True)
    for o in meshes + [root]:
        bpy.data.objects.remove(o)


def tractor(tint):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=CARS + 'Rgsdev_LowPoly/Truck/Truck.fbx')
    meshes = [o for o in bpy.data.objects if o not in before and o.type == 'MESH']
    for m in {m for o in meshes for m in o.data.materials if m}:
        name = m.name.split('.')[0].lower()
        toon(m, linear({**PAINT, 'body dark green': tint}[name]))
    return meshes


cube, tube, cone, ball = (bpy.ops.mesh.primitive_cube_add, bpy.ops.mesh.primitive_cylinder_add,
                          bpy.ops.mesh.primitive_cone_add, bpy.ops.mesh.primitive_uv_sphere_add)
bpy.context.view_layer.update()

# 8: the firework truck. The load stands on the bed behind the cab, which looks along -Y.
probe = tractor('D62830')
bpy.context.view_layer.update()
ys = [(o.matrix_world @ v.co).y for o in probe if 'wheel rear' in o.name for v in o.data.vertices]
bed = sum(ys) / len(ys)
FEST = ['FFC42E', '2FD0E8', 'F0418F', 'FF6A3C', '7BE06A', 'FFC42E']
load = [block('rack', '8C1C2C', cube, (0, bed, 1.3), size=1, scale=(3.1, 3, .7))]
for k in range(6):
    x, y = (k % 3 - 1) * 1, bed + (-.7 if k < 3 else .7)
    load.append(block('body%d' % k, FEST[k], tube, (x, y, 2.3), radius=.4, depth=1.6, vertices=12))
    load.append(block('band%d' % k, 'FFF4DC', tube, (x, y, 2.3), radius=.42, depth=.28, vertices=12))
    load.append(block('tip%d' % k, FEST[(k + 2) % 5], cone, (x, y, 3.5), radius1=.56, depth=.95, vertices=12))
shoot(8, probe + load, -38)

# 9: the snow truck.
probe = tractor('2C84E2')
load = [block('box', 'E9F6FF', cube, (0, bed, 1.25), size=1, scale=(3.1, 3, .6))]
for k, (x, y, z) in enumerate([(-.8, -.7, 2.15), (.8, -.7, 2.15), (-.8, .75, 2.15), (.8, .75, 2.15), (0, 0, 3.05)]):
    load.append(block('snow%d' % k, 'FFFFFF', ball, (x, bed + y, z), radius=.82, segments=10, ring_count=6))
nose = min((o.matrix_world @ v.co).y for o in probe for v in o.data.vertices)
nose = nose if bed > 0 else max((o.matrix_world @ v.co).y for o in probe for v in o.data.vertices)
load.append(block('plough', 'FFC42E', cube, (0, nose + (-.3 if bed > 0 else .3), .8), size=1, scale=(3.9, .3, 1.2)))
shoot(9, probe + load, -38)

# 11: the helicopter of the police, from the same file as in the game (Unity axes: Y up).
raw = open(ROOT + '/Assets/Resources/VFX/AirPatrol.bytes', 'rb').read()
at, parts = 0, []
for part in range(3):
    ox, oy, oz, count = struct.unpack_from('<fffi', raw, at)
    at += 16
    verts, paints = [], []
    for _ in range(count):
        x, y, z, r, g, b, a = struct.unpack_from('<fffBBBB', raw, at)
        at += 16
        verts.append((x, z, y))
        paints.append('%02X%02X%02X' % (r, g, b))
    if part:
        ox, oy, oz = ox + parts[0][1][0], oy + parts[0][1][2], oz + parts[0][1][1]
    mesh = bpy.data.meshes.new('part%d' % part)
    mesh.from_pydata(verts, [], [(i, i + 1, i + 2) for i in range(0, count, 3)])
    for c in sorted(set(paints)):
        m = bpy.data.materials.new('air' + c)
        toon(m, linear(c))
        mesh.materials.append(m)
    order = sorted(set(paints))
    for i, p in enumerate(mesh.polygons):
        p.material_index = order.index(paints[i * 3])
    o = bpy.data.objects.new('part%d' % part, mesh)
    scene.collection.objects.link(o)
    o.location = (ox, oz, oy)
    bpy.context.view_layer.objects.active = o
    parts.append((o, (ox, oz, oy)))
    print('AIR', part, count, (ox, oy, oz), order[:12])
bpy.context.view_layer.update()
for o, _ in parts:
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.remove_doubles(threshold=.0005)
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    o.select_set(False)
shoot(11, [o for o, _ in parts], 142, 14, .03)
