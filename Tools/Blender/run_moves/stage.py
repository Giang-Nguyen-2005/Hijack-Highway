def stage(w, h):
    global sc, cam, roof
    sc = bpy.context.scene; sc.render.resolution_x, sc.render.resolution_y = w, h; sc.render.fps = 30
    for e in ('BLENDER_EEVEE_NEXT', 'BLENDER_EEVEE'):
        try: sc.render.engine = e; break
        except TypeError: pass
    sc.eevee.taa_render_samples = 16; sc.view_settings.view_transform = 'Standard'
    wd = bpy.data.worlds.new('w'); sc.world = wd; wd.use_nodes = True; bg = next(n for n in wd.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (.45, .62, .80, 1); bg.inputs[1].default_value = .9
    s = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN')); sc.collection.objects.link(s); s.data.energy = 2.6; s.rotation_euler = (.7, .25, .5)
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 50
    bpy.ops.mesh.primitive_cube_add(size=1); roof = bpy.context.object; roof.scale = (1.7, 3.2, .5); z = min((body.matrix_world @ v.co).z for v in body.data.vertices); roof.location = (0, 0, z - .25)
    m = bpy.data.materials.new('roof'); m.use_nodes = True; next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Base Color'].default_value = (.05, .16, .42, 1); roof.data.materials.append(m)


def view(v, at=None, d=4.6):
    c = (at or V((0, 0, 0))) + V((0, 0, .85 * (L / .7)))
    az, el = dict(game=(180, 20), front=(28, 8), side=(-90, 5))[v]; az, el = rad(az), rad(el)
    p = c + V((math.sin(az) * math.cos(el), -math.cos(az) * math.cos(el), math.sin(el))) * d; cam.location = p; cam.rotation_euler = (c - p).to_track_quat('-Z', 'Y').to_euler()
