import bpy as b, math as m, json
from mathutils import Vector as V, Matrix
from pathlib import Path
D=Path(__file__).resolve().parent
b.ops.wm.read_factory_settings(use_empty=True)
sc=b.context.scene
sc.render.fps=30
sc.frame_start=1;sc.frame_end=61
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

def ring(x,y,z,r,inner,c,n=8):
 for i in range(n):
  a=i*m.tau/n;b1=(i+1)*m.tau/n
  for t,k in [(a,r),(b1,r),(b1,inner),(a,inner)]:verts.append(V((x+k*m.cos(t),y+k*m.sin(t),z)))
  faces.append(list(range(len(verts)-4,len(verts))));colors.append(c)
def mount(z=0):
 disc(0,z,.24,-.18,1.28,0,6)
 disc(0,z,-.18,-.26,1.09,5,6)
 disc(0,z,-.26,-.32,.87,1,6,.94,9)
 disc(0,z,-.32,-.36,.46,4,6)
def node(name,parent=None,at=(0,0,0)):
 o=finish(name);o.parent=parent;o.location=at;return o
def move(o,keys,prop='location'):
 for f,v in keys:
  setattr(o,prop,v);o.keyframe_insert(data_path=prop,frame=f)
def end(name,root,anchor):
 sc.frame_set(1)
 b.ops.object.select_all(action='DESELECT')
 for o in parts:o.select_set(True)
 b.context.view_layer.objects.active=root
 b.ops.export_scene.fbx(filepath=str(D/(name+'.fbx')),use_selection=True,bake_anim=True,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=False,bake_anim_simplify_factor=0,colors_type='SRGB',use_triangles=True,add_leaf_bones=False)
 data=[]
 for o in parts:
  mesh=o.data;mesh.calc_loop_triangles()
  fs=[[*tri.vertices, list(bytes(round(v*255) for v in mesh.color_attributes['Color'].data[tri.loops[0]].color_srgb[:3]))] for tri in mesh.loop_triangles]
  data.append(dict(name=o.name,v=[list(v.co) for v in mesh.vertices],t=fs,poses=[]))
 for f in range(1,62):
  sc.frame_set(f)
  for o,item in zip(parts,data):item['poses'].append([[round(v,6) for v in row] for row in o.matrix_world])
 catalog[name]=dict(tris=sum(len(i['t']) for i in data),nodes=len(parts),anchor=anchor.name)
 (D/(name+'.json')).write_text(json.dumps(data,separators=(',',':')))
 for o in parts:o.hide_render=True
 sc.frame_set(31);root.location.x+=len(catalog)*23 if name!='Courier' else 0
 parts.clear()
def carriage(name,root,x,z,travel=1.5):
 mount();box(0,.6,.27,.53,3);box(0,.87,.82,.29,0,.66);box(0,.88,.54,.09,7,.69)
 a=node(name+'_Lock',root)
 move(a,[(1,(x-travel,0,z)),(6,(x-travel,0,z)),(17,(x+.08,0,z)),(21,(x,0,z)),(45,(x,0,z)),(59,(x-travel,0,z)),(61,(x-travel,0,z))])
 end(name,root,a)
# Rooftop delivery brand: illuminated winged carton, cantilever and wall fasteners
box(0,0,.42,4.9,1,.8)
for z in [-2.1,1.9]:box(0,z,.78,.59,2,1.06);disc(.04,z,-.54,-.63,.31,5,6)
bar(.12,-1.9,2.4,-.16,.32,2)
box(2.93,0,6.2,.34,0,.55);box(4.6,.04,2.85,.09,5,.57)
box(2.64,1.76,5.3,3.04,0,.5);box(2.64,1.76,5.02,2.76,6,.55)
for i in range(3):
 bar(.62+i*.22,2.26-.45*i,1.84,2.26-.45*i,.23,4,.1,-.3)
for a,d,c in [((2.25,2.13),(3.27,2.64),5),((3.27,2.64),(4.26,2.13),5),((2.25,2.13),(3.27,1.61),4),((3.27,1.61),(4.26,2.13),4),((2.25,2.13),(2.25,1.23),4),((3.27,1.61),(3.27,.71),4),((4.26,2.13),(4.26,1.23),4),((2.25,1.23),(3.27,.71),4),((3.27,.71),(4.26,1.23),4)]:bar(*a,*d,.15,c,.11,-.32)
carriage('Downtown',node('ParcelSign'),5.58,-.88,2.15)
# Marine davit
box(0,.25,.75,.5,0,1.2);box(0,.65,.62,.32,6,.86)
bar(0,.77,.89,4.55,.53,8,.66);bar(.89,4.55,5.65,5.63,.41,4,.53)
bar(.64,3.19,3.81,5.19,.25,8)
bar(.86,4.66,.54,6.42,.2,1);bar(.54,6.42,5.38,5.63,.065,0)
disc(.76,4.47,-.48,.42,1.14,0);disc(.76,4.47,-.54,-.47,.92,6);disc(.76,4.47,-.56,-.54,.41,4,6)
disc(5.47,5.55,.43,-.4,.86,1);disc(5.47,5.55,-.41,-.48,.56,5,6)
root=node('MarinaDavit')
for x in [5.24,5.69]:box(x,-1,.07,2,0)
ropes=node('Hoist',root,(0,0,5.5))
move(ropes,[(1,(1,1,.18)),(17,(1,1,1.15)),(22,(1,1,1.08)),(44,(1,1,1.08)),(61,(1,1,.18))],'scale')
mount();box(0,.64,.55,.36,6)
a=node('Coast_Lock',root)
move(a,[(1,(5.47,0,4.53)),(17,(5.47,0,2.58)),(22,(5.47,0,2.72)),(44,(5.47,0,2.72)),(61,(5.47,0,4.53))])
end('Coast',root,a)
# container handling crane
box(0,1.8,1.23,3.6,1,1.2);box(0,3.36,1.84,.53,6,1.44)
box(-1,4.21,2.87,1.4,2,1.14);box(-1.4,4.32,1.51,.67,9,1.17)
for z in [3.65,4.84]:box(3.04,z,8.3,.25,5,.61)
for i in range(8):bar(i*.87,3.68+i%2*1.13,(i+1)*.87,4.81-i%2*1.13,.19,6,.4)
bar(-1,4.9,.28,6.32,.22,5);bar(.28,6.32,1.45,4.9,.22,5);bar(.28,6.32,6.78,4.91,.07,1)
box(.28,6.46,.26,.29,6)
for i in range(4):bar(-.6+i*.39,1.42,-.27+i*.39,1.96,.19,5,.03,-.61)
carriage('Industrial',node('RailCrane'),6.55,2.8,3.85)
# neon rooftop blade
box(0,1,.51,5.32,1);box(2.89,.1,6.04,.38,10,.54);box(2.8,.09,5.8,.1,9,.58)
bar(.12,-1.41,2.38,.1,.26,11)
disc(2.62,2.38,.4,-.32,4.47,0,10)
disc(2.62,2.38,-.32,-.39,4.18,10,10)
disc(2.62,2.38,-.39,-.41,3.84,1,10)
for i in range(3):
 bar(4.45,.81+i*.46,5.5+i*.18,1.18+i*.46,.19,11,.29)
for pts,c in [([(3.52,4),(1.54,2.12),(2.84,2.12)],9),([(2.65,2.67),(3.8,2.67),(1.91,.75)],11)]:
 solid([(x,-.45,z) for x,z in pts],[(x,-.61 if c==9 else -.55,z) for x,z in pts],c)
carriage('Neon',node('FluxBillboard'),5.38,-.78,1.75)
# overhead highway gantry, hung from bridge
for z in [0,1.19]:box(0,z,17.6,.23,2,.5)
for i in range(12):bar(-8.7+i*1.45,1.18*(i%2),-7.25+i*1.45,1.18*(1-i%2),.17,3)
for s in [-1,1]:
 box(s*8.49,.43,.55,2.1,0,.8)
 box(s*4.75,.73,5.84,2.65,4,.23,-.38);box(s*4.75,.73,5.58,2.39,8,.27,-.39)
 for i in [-1,1]:bar(s*4.75,.15,s*4.75+i*.92,1.02,.34,4,.08,-.57)
 box(s*4.75,.96,.32,1.46,4,.08,-.57)
carriage('Highway',node('BridgeRail'),0,-.91,1.32)

# Quad lift: clipped armour, undercarriage and four exposed propellers
def shell(z,h,x,y,c,r=1):
 a=[(-.7,-1),(.7,-1),(1,-.62),(1,.62),(.7,1),(-.7,1),(-1,.62),(-1,-.62)]
 solid([(u*x,v*y,z) for u,v in a],[(u*x*r,v*y*r,z+h) for u,v in a],c)
shell(-.45,.43,.91,.74,0,1.23);shell(-.02,.54,1.16,.95,5,.84);shell(.52,.14,.76,.64,2,.84)
box(0,.18,1.53,.32,1,.16,-.93)
for i in [-1,1]:
 bar(.16*i,.15,.55*i,.22,.105,9,.04,-1.02)
 bar(.48*i,-.27,.86*i,-.99,.15,2,.43)
 box(.86*i,-1,.21,.15,0,1.46)
 box(.86*i,-.99,.22,.14,6,.23,-.62)
for x in [-1,1]:
 for y in [-1,1]:
  a=V((x*.82,y*.5,.19));d=V((x*1.81,y*1.26,.37))
  # rectangular arms orthogonal to the diagonal
  u=(d-a).normalized();v=u.cross(V((0,0,1))).normalized()*.21;w=v.cross(u).normalized()*.16
  solid([a+j*v+k*w for j,k in [(-1,-1),(1,-1),(1,1),(-1,1)]],[d+j*v+k*w for j,k in [(-1,-1),(1,-1),(1,1),(-1,1)]],1)
  beam(d-V((0,0,.32)),d+V((0,0,.23)),.72,.72,5,6,.93)
  beam(d+V((0,0,.22)),d+V((0,0,.35)),.52,.52,0,6)
  box(d.x,.19,.31,.12,4,.06,d.y-.32)
root=node('Courier')
move(root,[(1,(-2.3,0,1.4)),(13,(0,0,.13)),(19,(0,0,.23)),(25,(0,0,.16)),(30,(0,0,-.4)),(38,(0,0,.05)),(44,(0,0,0)),(50,(0,0,.61)),(55,(0,0,.45)),(61,(1.1,0,1.1))])
move(root,[(1,(.1,.24,0)),(14,(0,-.09,0)),(20,(0,0,0)),(30,(.1,.09,0)),(40,(0,0,0)),(52,(-.1,-.1,0)),(61,(0,.15,0))],'rotation_euler')
for x in [-1,1]:
 for y in [-1,1]:
  box(0,0,1.86,.069,0,.2)
  for s in [-1,1]:
   i=len(verts);verts.extend([(.75*s,-.1,.036),(.93*s,-.1,.036),(.93*s,.1,.036),(.75*s,.1,.036)])
   faces.append([i,i+1,i+2,i+3] if s>0 else [i+3,i+2,i+1,i]);colors.append(4)
  beam((0,0,0),(0,0,.13),.3,.3,3,4,.69)
  o=node('Rotor',root,(x*1.81,y*1.26,.76))
  move(o,[(f,(0,0,((x+y)*.34+x*y*(f-1)*.79))) for f in range(1,62)],'rotation_euler')
mount()
a=node('Courier_Lock',root,(0,0,-.85))
for state,c in enumerate([6,7]):
 box(0,0,.86,.125,c,.13)
 o=node('Status',root,(0,-.935,-.16))
 move(o,[(f,(k,k,k)) for f,k in [(1,1-state+.001),(12,1-state+.001),(13,state+.001),(61,state+.001)]],'scale')
end('Courier',root,a)
(D/'manifest.json').write_text(json.dumps(catalog,indent=2))
sc.frame_set(30)
for o in sc.objects:o.hide_render=False
b.context.preferences.filepaths.save_version=0
b.ops.wm.save_as_mainfile(filepath=str(D/'Skyline.blend'))
print(catalog)

