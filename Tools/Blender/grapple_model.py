"""Blender 4.4 -b -P Tools/Blender/grapple_model.py"""
import bpy, math
from pathlib import Path
from mathutils import Vector, Matrix
ROOT=Path(__file__).resolve().parents[2]
DOC=ROOT/'Tools/Blender/Grapple'
OUT=ROOT/'Assets/Art/Props/Grapple/GrappleHook.fbx'
G='8CFF4D'; D='172539'; B='344961'; S='859BB0'; W='D5EDFA'; H='429E39'
def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    DOC.mkdir(parents=True,exist_ok=True)
def material():
    m=bpy.data.materials.new('GreenHook_Color')
    m.use_nodes=True
    tree=m.node_tree
    v=tree.nodes.new('ShaderNodeVertexColor');v.layer_name='Color'
    tree.links.new(v.outputs[0],tree.nodes.get('Principled BSDF').inputs['Base Color'])
    return m
def start():
    global verts,faces,colors
    verts=[];faces=[];colors=[]
def solid(rings,c,cap=None):
    i=len(verts);n=len(rings[0])
    for ring in rings:verts.extend(ring)
    faces.append(tuple(reversed(range(i,i+n))));colors.append(c)
    for j in range(len(rings)-1):
        for a in range(n):
            b=(a+1)%n
            faces.append((i+a,i+b,i+b+n,i+a+n));colors.append(c)
        i+=n
    faces.append(tuple(range(i,i+n)));colors.append(cap or c)
def barrel(y,z,r,length,c,n=8,cap=None):
    solid([[(r*math.cos(a*math.tau/n),-t,z+r*math.sin(a*math.tau/n)) for a in range(n)] for t in (y,y+length)],c,cap)
def plate(points,width,c,angle=0,x=0):
    # points (forward, height), extruded across wrist
    rot=Matrix.Rotation(angle,3,'Y')
    solid([[tuple(rot@Vector((u,-y,z))) for y,z in points] for u in (x-width/2,x+width/2)],c)
def finish(name,limit):
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(verts,[],faces);mesh.update()
    obj=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(obj)
    mesh.materials.append(mat)
    color=mesh.color_attributes.new(name='Color',type='BYTE_COLOR',domain='CORNER')
    for face,c in zip(mesh.polygons,colors):
        for k in face.loop_indices:color.data[k].color_srgb=(*[v/255 for v in bytes.fromhex(c)],1)
    obj.select_set(True);bpy.context.view_layer.objects.active=obj
    bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.normals_make_consistent(inside=False);bpy.ops.object.mode_set(mode='OBJECT')
    obj.select_set(False)
    tris=len(mesh.loop_triangles);assert tris<limit
    print(name,tris,tuple(round(v,3) for v in obj.dimensions))
    return obj
def build():
    global mat
    mat=material()
    start()
    for t in (-.079,.002):
        # two open-centred octagonal straps
        for j in range(8):
            a=j*math.pi/4
            plate([(t,-.042),(t+.035,-.042),(t+.035,-.034),(t,-.034)],.034,D,a)
    plate([(-.108,.043),(-.075,.029),(.083,.029),(.104,.058),(.075,.09),(-.075,.09),(-.108,.072)],.098,B)
    plate([(-.097,.083),(-.071,.096),(.057,.096),(.076,.083)],.065,G)
    for side in (-1,1):
        for t in (-.078,-.032,.014):
            plate([(t,.079),(t+.025,.079),(t+.044,.045),(t+.019,.045)],.006,G,x=.05*side)
    barrel(.065,.062,.042,.035,D)
    barrel(.1,.062,.037,.018,G)
    barrel(.118,.062,.032,.024,S,cap=D)
    barrel(.1421,.062,.019,.001,G,8,cap=D)
    launcher=finish('Grapple_Launcher',600)
    start()
    barrel(0,0,.025,.045,S);barrel(.045,0,.036,.024,G)
    barrel(.069,0,.026,.177,B)
    barrel(.172,0,.034,.028,G)
    barrel(.238,0,.05,.044,D)
    for a in (0,math.tau/3,2*math.tau/3):
        plate([(.245,.021),(.28,.03),(.258,.097),(.204,.132),(.123,.125),(.084,.089),(.159,.098),(.196,.092),(.225,.072)],.039,S,a)
        plate([(.241,.043),(.253,.052),(.241,.087),(.199,.112),(.135,.112),(.164,.103),(.195,.101),(.232,.08)],.041,G,a)
    solid([[(r*math.cos(a*math.pi/4),-y,r*math.sin(a*math.pi/4)) for a in range(8)] for y,r in [(.282,.05),(.3,.049),(.35,.003)]],G)
    hook=finish('Grapple_Hook',400)
    start()
    # upright J silhouette, counterclockwise profile in billboard plane
    shape=[(-.08,.34),(.08,.34),(.08,-.17),(.13,-.27),(.24,-.29),(.32,-.22),(.32,-.15),(.22,-.15),(.44,.12),(.48,-.22),(.4,-.39),(.26,-.47),(.09,-.46),(-.05,-.34),(-.08,-.22)]
    for k,y,c in [(1.11,0,D),(1,-.036,G),(1,.036,G)]:
        solid([[((x-.18)*k,t,z*k) for x,z in shape] for t in (y-.018,y+.018)],c)
    for r,y,c in [(.177,.061,D),(.147,.065,G),(.072,.067,D)]:
        solid([[(-.18+r*math.cos(a*math.pi/5),t,.32+r*math.sin(a*math.pi/5)) for a in range(10)] for t in (-y,y)],c)
    marker=finish('Grapple_Marker',300)
    return launcher,hook,marker
def studio(center,direction,scale,w,h):
    sc=bpy.context.scene
    cam=bpy.data.objects.new('Preview',bpy.data.cameras.new('Ortho'));sc.collection.objects.link(cam);sc.camera=cam
    cam.location=Vector(center)+Vector(direction);cam.rotation_euler=(-Vector(direction)).to_track_quat('-Z','Y').to_euler()
    cam.data.type='ORTHO';cam.data.ortho_scale=scale
    sc.world=bpy.data.worlds.new('Studio');sc.world.color=(.42,.47,.56)
    for angle,power in [((.55,-.5,-.4),2.4),((-.8,.5,1),1.1)]:
        light=bpy.data.objects.new('Sky',bpy.data.lights.new('Sun','SUN'));sc.collection.objects.link(light)
        light.rotation_euler=angle;light.data.energy=power
    sc.render.engine='CYCLES';sc.cycles.samples=4;sc.cycles.max_bounces=1
    sc.render.resolution_x=w;sc.render.resolution_y=h;sc.render.resolution_percentage=100
    sc.render.film_transparent=True;sc.render.image_settings.color_mode='RGBA'
    sc.view_settings.view_transform='Standard'
    return sc
if __name__=='__main__':
    reset();OUT.parent.mkdir(parents=True,exist_ok=True)
    a,b,c=build()
    bpy.ops.export_scene.fbx(filepath=str(OUT),object_types={'MESH'},bake_anim=False,bake_space_transform=True,colors_type='SRGB',use_triangles=True)
    a.scale=(4,)*3;a.location.x=-1.3;a.rotation_euler.z=1
    b.scale=(3.25,)*3;b.location=(-.45,0,-.25);b.rotation_euler=(0,.55,1.1)
    c.location.x=1.24
    sc=studio((0,0,.06),(0,-6,2.4),3.82,1260,510)
    sc.render.filepath=str(DOC/'Models.png');bpy.ops.render.render(write_still=True)

