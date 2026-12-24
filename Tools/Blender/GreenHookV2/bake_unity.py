import bpy, struct, json, shutil
from pathlib import Path
src=Path(__file__).resolve().parent
dst=src.parents[2]/'Assets/Resources/Grapple/V2'
dst.mkdir(exist_ok=True)
scene=bpy.context.scene
# Bake flat faces in Unity metres. Discard the layout translation of each preview root.
for key,info in json.loads((src/'models.json').read_text()).items():
    # Skyline owns street geometry now. Do not reimport P05's archived V2 props.
    if key in ('Downtown', 'Industrial', 'Neon', 'Socket'):
        continue
    objects=[bpy.data.objects[n] for n in info['nodes']]
    origin=objects[0].location.copy()
    frames=[1,6,7,8,9,10,14,15,16,17,18] if key=='Talons' else [1]
    with (dst/(key+'.bytes')).open('wb') as out:
        for frame in frames:
            scene.frame_set(frame)
            points=[];indices=[]
            for o in objects:
                mesh=o.data
                mesh.calc_loop_triangles()
                colors=mesh.color_attributes['Color'].data
                offset=len(points)
                for loop in mesh.loops:
                    v=o.matrix_world @ mesh.vertices[loop.vertex_index].co - origin
                    rgb=[round(255*c) for c in colors[loop.index].color_srgb[:3]]
                    points.append((v.x,v.z,v.y,*rgb))
                for tri in mesh.loop_triangles:
                    indices.extend(offset+i for i in tri.loops)
            assert len(indices)==info['tris']*3
            if frame==1:
                out.write(struct.pack('<iii',len(frames),len(points),len(indices)))
                out.write(struct.pack('<%dH'%len(indices),*indices))
                for p in points:out.write(struct.pack('<3B',*p[3:]))
            for p in points:out.write(struct.pack('<3f',*p[:3]))
for name in ('Perfect','Lock','Helix'):
    shutil.copyfile(src/(name+'.png'),dst/(name+'.png'))

