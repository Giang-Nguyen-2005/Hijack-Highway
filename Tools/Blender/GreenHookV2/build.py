import bpy as b, math as m, json
from mathutils import Vector as V, Matrix
from pathlib import Path
D=Path(__file__).resolve().parent
b.ops.wm.read_factory_settings(use_empty=True)
sc=b.context.scene
sc.render.fps=30
sc.frame_start=1;sc.frame_end=19
palette=['111A32','243656','436181','8BAAD0','E7F6F3','FFB627','EE5528','8CFF4D','1FBC87','4AFBFF','8852DA','FF4185']
mat=b.data.materials.new('Transit_Ink');mat.use_nodes=True
nt=mat.node_tree
vc=nt.nodes.new('ShaderNodeVertexColor');vc.layer_name='Color'
nt.links.new(vc.outputs[0],nt.nodes.get('Principled BSDF').inputs['Base Color'])
verts=[];faces=[];colors=[];parts=[];catalog={}
def solid(a,d,c,cap=None):
 n=len(a);i=len(verts);verts.extend(a);verts.extend(d)
 faces.append(list(range(i+n-1,i-1,-1)));colors.append(c)
 for j in range(n):
  k=(j+1)%n;faces.append([i+j,i+k,i+k+n,i+j+n]);colors.append(c)
 faces.append(list(range(i+n,i+2*n)));colors.append(c if cap is None else cap)
def beam(a,d,w,h,c,n=4,r=1,cap=None):
 a=V(a);d=V(d);z=(d-a).normalized();x=V((0,1,0)) if abs(z.y)<.99 else V((1,0,0));y=z.cross(x)
 p=[(x*w*m.cos(t)+y*h*m.sin(t))*(.70710678 if n==4 else .5) for t in [(i+.5)*m.tau/n for i in range(n)]]
 solid([a+q for q in p],[d+q*r for q in p],c,cap)
def box(x,z,w,h,c,depth=.44,y=0):beam((x,y,z-h/2),(x,y,z+h/2),depth,w,c)
def bar(x,z,u,v,w,c,depth=.36,y=0):beam((x,y,z),(u,y,v),depth,w,c)
def disc(x,z,y,end,w,c,n=8,r=1,cap=None):beam((x,y,z),(x,end,z),w,w,c,n,r,cap)
def finish(name):
 me=b.data.meshes.new(name);me.from_pydata(verts,[],faces);me.update();me.materials.append(mat)
 col=me.color_attributes.new(name='Color',type='BYTE_COLOR',domain='CORNER');uv=me.uv_layers.new()
 for f,c in zip(me.polygons,colors):
  for i in f.loop_indices:
   col.data[i].color_srgb=(*[v/255 for v in bytes.fromhex(palette[c])],1)
   uv.data[i].uv=(((c%4)+.5)/4,1-((c//4)+.5)/4)
 o=b.data.objects.new(name,me);sc.collection.objects.link(o);parts.append(o)
 verts.clear();faces.clear();colors.clear();return o
def export(name):
 b.ops.object.select_all(action='DESELECT')
 for o in parts:o.select_set(True)
 tris=sum(sum(len(f.vertices)-2 for f in o.data.polygons) for o in parts)
 catalog[name]=dict(tris=tris,nodes=[o.name for o in parts])
 anim=name=='Talons'
 b.ops.export_scene.fbx(filepath=str(D/(name+'.fbx')),use_selection=True,bake_anim=anim,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=False,bake_anim_simplify_factor=0,bake_space_transform=not anim,colors_type='SRGB',use_triangles=True,add_leaf_bones=False)
 for o in parts:o.hide_render=True
 parts.clear()
for style,name in enumerate(['Downtown','Industrial','Neon']):
 accent=[5,6,9][style]
 box(0,.11,.92,.22,0,.88);box(0,.75,.69,1.1,1,.66);box(0,1.32,.74,.16,accent,.69)
 beam((0,0,1.4),(0,0,13.7),.45,.45,2 if style==0 else 1,4,.72)
 for z in [2,10.4,13.5]:box(0,z,.5,.21,0,.52)
 if style==0:
  for a,d in zip([(0,13.5),(.18,14.65),(.82,15.43),(1.66,15.8)],[(.18,14.65),(.82,15.43),(1.66,15.8),(3.5,15.8)]):bar(*a,*d,.39,1,.47)
  bar(0,12.6,1.66,15.7,.12,3,.18)
  box(.94,12.47,1.84,.12,1);box(.96,11.32,1.38,2.19,8,.18)
  for z in [11,11.56]:
   for s in [-1,1]:bar(.96,z+.23,.96+s*.45,z-.1,.16,4,.22)
  box(2.58,16.05,1.6,.14,3,.54)
 elif style==1:
  box(0,14.86,.41,2.8,6)
  for z in [14.85,15.86]:box(1.67,z,3.8,.23,1)
  for i in range(5):bar(.67*i,14.9+i%2*.9,.67*(i+1),15.8-i%2*.9,.15,5)
  bar(0,12.14,2.5,14.8,.26,6);box(0,16.3,.58,.16,0);box(0,16.52,.37,.3,6)
  box(0,7,.56,1.95,5,.54)
  for z in [6.45,7,7.55]:bar(-.28,z-.15,.28,z+.15,.2,0,.58)
  disc(0,14.86,-.23,-.36,.59,3,6)
 else:
  bar(0,13.4,1.76,15.94,.52,10,.51);box(2.53,15.94,2.1,.5,1,.52)
  bar(.03,13.42,1.78,15.94,.13,9,.55);box(2.53,15.94,2,.12,9,.56)
  box(-.39,13.23,.36,5.56,0);box(-.39,13.43,.18,4.85,11,.48)
  bar(-.1,11.83,1.32,13.92,.21,10);bar(1.32,13.92,1.32,15.36,.19,11)
  for i in range(4):box(0,10.9+i*.51,.51,.2,9,.54)
  box(0,6.65,.12,5.78,9,.48)
 box(3.12,15.54,.34,.75,0);box(3.12,15.77,.77,.27,accent,.64)
 box(2.17,15.52,.93,.16,4 if style!=2 else 9,.54)
 finish(name);export(name)
disc(0,0,.32,-.17,1.48,0,6,.93)
disc(0,0,-.17,-.25,1.23,3,6,.93)
disc(0,0,-.25,-.29,1.04,1,6)
disc(0,0,-.29,-.34,.76,8,8,.86,9)
disc(0,0,-.34,-.36,.39,4,6)
for i in range(6):
 t=i*m.tau/6;x=m.cos(t);z=m.sin(t)
 bar(.51*x,.51*z,.71*x,.71*z,.21,5 if i%2==0 else 0,.19,-.23)
finish('Grapple_Socket');export('Socket')
for a,d,w,c in [(0,.05,.073,1),(.05,.082,.1,7),(.082,.19,.085,2),(.18,.24,.134,0),(.235,.26,.119,7),(.26,.35,.089,3)]:
 disc(0,0,a,d,w,c,8,.13 if d==.35 else 1)
root=finish('Grapple_Hook')
for i in range(3):
 bar(.038,0,.149,0,.041,3,.054)
 bar(.142,0,.151,0,.037,7,.101,-.063)
 beam((.15,-.109,0),(.094,-.148,0),.05,.042,4,4,.14)
 o=finish('Jaw_'+str(i));o.parent=root;t=i*m.tau/3
 o.location=(0,.215,0);o.rotation_mode='QUATERNION'
 for f,angle in [(1,-15),(5,-15),(8,9),(10,0),(13,0),(18,-15),(19,-15)]:
  o.rotation_quaternion=(Matrix.Rotation(t,4,'Y')@Matrix.Rotation(m.radians(angle),4,'Z')).to_quaternion()
  o.keyframe_insert(data_path='rotation_quaternion',frame=f)
sc.frame_set(1);export('Talons')
for y in [-.073,.032]:
 disc(0,0,y,y+.034,.134,0,8);box(.069,.006,.019,.044,3,.029,y+.016)
box(0,.062,.117,.049,1,.202);box(0,.094,.102,.029,2,.168)
disc(0,.09,.05,.113,.093,0);disc(0,.09,.113,.13,.083,7);disc(0,.09,.13,.143,.066,2,8,.9,0)
for s in [-1,1]:
 box(.058*s,.079,.022,.049,8,.133);box(.058*s,.09,.025,.012,7,.115)
 for y in [-.047,-.023,.001]:box(s*.069,.072,.008,.022,0,.01,y)
for y in [-.049,-.019,.011]:box(0,.11,.062,.008,7,.015,y)
finish('Grapple_Launcher');export('Launcher')
(D/'models.json').write_text(json.dumps(catalog,indent=2))
for o in sc.objects:o.hide_render=False
for i,name in enumerate(catalog):
 for node in catalog[name]['nodes']:
  o=b.data.objects[node]
  if not o.parent:o.location.x=i*6
sc.frame_set(10);b.context.preferences.filepaths.save_version=0
b.ops.wm.save_as_mainfile(filepath=str(D/'GreenHook.blend'))
sc.render.engine='CYCLES';sc.cycles.samples=5;sc.cycles.max_bounces=1
sc.render.film_transparent=True;sc.view_settings.view_transform='Standard'
sc.world=b.data.worlds.new('Sky');sc.world.color=(.58,.62,.72)
cam=b.data.objects.new('Cam',b.data.cameras.new('Lens'));sc.collection.objects.link(cam);sc.camera=cam;cam.data.type='ORTHO'
for a,power in [((.45,-.65,-.3),2.1),((1.8,.35,3),1.2)]:
 l=b.data.objects.new('Key',b.data.lights.new('Sun','SUN'));sc.collection.objects.link(l);l.rotation_euler=a;l.data.energy=power
for i,name in enumerate(catalog):

 for group in catalog:
  for node in catalog[group]['nodes']:b.data.objects[node].hide_render=group!=name
 if i<3:
  sock=b.data.objects['Grapple_Socket'];sock.hide_render=False;sock.location=(i*6+3.12,0,15)
 
 if i==3:sock.location=(18,0,0)
 center=V((i*6,0,0))+V(([(1.46,0,8.2)]*3+[(0,0,0),(0,.17,0),(0,0,.042)])[i])
 direction=V((.32,-1,.12) if i<4 else ((1,1.65,.48) if i==4 else (1,.64,.74)))
 cam.location=center+direction*26;cam.rotation_euler=(-direction).to_track_quat('-Z','Y').to_euler()
 cam.data.ortho_scale=[18,18,18,1.98,.495,.34][i]
 sc.render.resolution_percentage=100;sc.render.resolution_x=330 if i<3 else 480;sc.render.resolution_y=1050 if i<3 else 480
 sc.render.filepath=str(D/(name+'.png'));b.ops.render.render(write_still=True)

for ob in sc.objects:
 if ob.type=="MESH":ob.hide_render=ob.name not in catalog["Talons"]["nodes"]
cam.data.ortho_scale=.495;direction=V((1,1.65,.48));cam.location=V((24,.17,0))+direction*26;cam.rotation_euler=(-direction).to_track_quat("-Z","Y").to_euler()
sc.render.resolution_percentage=55;sc.cycles.samples=2
for j in [1,6,7,8,9,10,14,15,16,17]:
 sc.frame_set(j);sc.render.filepath=str(D/('pose%d.png'%j));b.ops.render.render(write_still=True)

