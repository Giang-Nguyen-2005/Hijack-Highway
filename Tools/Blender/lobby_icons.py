# Pictures of the lobby tiles.   blender -b --python Tools/Blender/lobby_icons.py -- icons      (from the project folder, writes Tools/UI/Lobby)
#                               ... -- truck 34 12 ../Places/truck.png    (the cash truck of Tools/UI/shouts.py)
import bpy,sys,math,os
from mathutils import Vector,Matrix
job=sys.argv[sys.argv.index('--')+1:]
A=os.getcwd().replace('\\','/')+'/Assets/'; OUT=os.getcwd().replace('\\','/')+'/Tools/UI/Lobby/'
INK=(.0075,.0103,.0307,1)
def lin(h): return tuple(((int(h[i:i+2],16)/255+.055)/1.055)**2.4 if int(h[i:i+2],16)>10 else int(h[i:i+2],16)/255/12.92 for i in(0,2,4))+(1,)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene; sc.render.engine='BLENDER_EEVEE_NEXT'; sc.view_settings.view_transform='Standard'; sc.render.film_transparent=True; sc.eevee.taa_render_samples=32
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[1].default_value=0
sun=bpy.data.objects.new('sun',bpy.data.lights.new('sun','SUN')); sc.collection.objects.link(sun); sun.data.energy=3.2; sun.data.use_shadow=True
def light(d): sun.rotation_euler=Vector(d).to_track_quat('-Z','Y').to_euler()
def imp(p):
    b=set(bpy.data.objects);bpy.ops.import_scene.fbx(filepath=A+p);return [o for o in bpy.data.objects if o not in b]
def toon(m,color=None,tex=None,shade=.62,cut=.18):
    m.use_nodes=True;t=m.node_tree;img=tex or next((n.image for n in t.nodes if n.type=='TEX_IMAGE' and n.image and 'normal' not in n.image.name and 'rough' not in n.image.name),None);t.nodes.clear();N=t.nodes.new
    o=N('ShaderNodeOutputMaterial');e=N('ShaderNodeEmission');d=N('ShaderNodeBsdfDiffuse');s=N('ShaderNodeShaderToRGB');r=N('ShaderNodeValToRGB');x=N('ShaderNodeMix');x.data_type='RGBA';x.blend_type='MULTIPLY';x.inputs[0].default_value=1
    r.color_ramp.interpolation='CONSTANT';r.color_ramp.elements[0].color=(shade*.86,shade*.92,shade*1.12,1);r.color_ramp.elements[1].position=cut;r.color_ramp.elements[1].color=(1,1,1,1)
    d.inputs[0].default_value=(1,1,1,1);L=t.links.new;L(d.outputs[0],s.inputs[0]);L(s.outputs[0],r.inputs[0]);L(r.outputs[0],x.inputs[7])
    if img: i=N('ShaderNodeTexImage');i.image=img;L(i.outputs[0],x.inputs[6])
    else: x.inputs[6].default_value=color
    L(x.outputs[2],e.inputs[0]);L(e.outputs[0],o.inputs[0]);m.use_backface_culling=False
ink=bpy.data.materials.new('ink');ink.use_nodes=True;ink.node_tree.nodes.clear();_o=ink.node_tree.nodes.new('ShaderNodeOutputMaterial');_e=ink.node_tree.nodes.new('ShaderNodeEmission');_e.inputs[0].default_value=INK;ink.node_tree.links.new(_e.outputs[0],_o.inputs[0]);ink.use_backface_culling=True;ink.use_backface_culling_shadow=True
def outline(o,t):
    o.data.materials.append(ink);n=len(o.data.materials)-1
    m=o.modifiers.new('ink','SOLIDIFY');m.thickness=t/abs(o.matrix_world.to_scale()[0]);m.offset=1;m.use_flip_normals=True;m.material_offset=n;m.use_rim=False;m.use_quality_normals=True
POL={'body black':'1C2140','body blue':'2A6FB0','body white':'FFF1D8','body red':'E8332C','windows':'2A6FB0','headlights':'FFF3C4','rear lights':'FF5A3C','wheels':'D9E3EE','tires':'171B30','siren red':'FF3B30','siren blue':'2F8CFF','lights blue':'2F8CFF','lights red':'FF3B30'}
CAR={'body red':'E8332C','body black':'1C2140','windows':'2A6FB0','headlights':'FFF3C4','rear lights':'FF5A3C','body white':'FFF1D8','wheels':'D9E3EE','tires':'171B30'}
def car(where,turn,line=.035):
    n=[o for o in imp('Art/Models/Vehicles/Rgsdev_LowPoly/Sports/Sports.fbx')]
    root=bpy.data.objects.new('car',None);sc.collection.objects.link(root)
    for o in n:
        if o.parent is None: o.parent=root
        if o.type=='MESH':
            for m in o.data.materials:
                if m: toon(m,lin(CAR.get(m.name.split('.')[0],'888888')))
    root.location=where;root.rotation_euler[2]=math.radians(turn);bpy.context.view_layer.update()
    for o in n:
        if o.type=='MESH': outline(o,line)
    return root
def thief(where,turn,act,frame,line=.016):
    n=imp('Art/Characters/Thief/Meshy_AI_Masked_Street_Scout_20261211_animated_mixamo_All_animation.fbx');arm=next(o for o in n if o.type=='ARMATURE');me=next(o for o in n if o.type=='MESH')
    if act.startswith('Shop') or act.startswith('Garage') or act=='Lobby_Look': extra=imp('Resources/Characters/ShopMotions.fbx')
    elif act: extra=imp('Resources/Characters/ScoutMenu.fbx')
    else: extra=[]
    a=next((x for x in bpy.data.actions if act and act in x.name),None)
    if a:
        arm.animation_data_create();arm.animation_data.action=a
        if hasattr(arm.animation_data,'action_slot') and a.slots: arm.animation_data.action_slot=a.slots[0]
    for o in extra: o.hide_render=True
    sc.frame_set(int(frame));root=bpy.data.objects.new('kid',None);sc.collection.objects.link(root);arm.parent=root;root.location=where;root.rotation_euler[2]=math.radians(turn);bpy.context.view_layer.update()
    for m in me.data.materials: toon(m,shade=.7,cut=.12)
    for p in me.data.polygons:p.use_smooth=True
    outline(me,line);return root,arm,me
cam=bpy.data.objects.new('cam',bpy.data.cameras.new('cam'));sc.collection.objects.link(cam);sc.camera=cam;cam.data.sensor_fit='VERTICAL'
def view(at,yaw,pitch,fov,W,H): cam.location=at;cam.rotation_euler=(math.radians(90-pitch),0,math.radians(-yaw));cam.data.angle_y=math.radians(fov);cam.data.angle=math.radians(fov);sc.render.resolution_x=W;sc.render.resolution_y=H
def save(n): sc.render.filepath=OUT+n;bpy.ops.render.render(write_still=True)
def mat(h): m=bpy.data.materials.new(h);toon(m,lin(h));return m
def solid(verts,faces,h,line=.05):
    me=bpy.data.meshes.new('s');me.from_pydata(verts,[],faces);me.materials.append(mat(h));o=bpy.data.objects.new('s',me);sc.collection.objects.link(o);bpy.context.view_layer.update();outline(o,line);return o
def boxy(lo,hi,h,line=.05):
    x0,y0,z0=lo;x1,y1,z1=hi
    return solid([(x0,y0,z0),(x1,y0,z0),(x1,y1,z0),(x0,y1,z0),(x0,y0,z1),(x1,y0,z1),(x1,y1,z1),(x0,y1,z1)],[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],h,line)
def frame_on(objs,yaw,pitch,fov,W,H,fill=.9):
    bpy.context.view_layer.update();pts=[]
    dg=bpy.context.evaluated_depsgraph_get()
    for o in objs:
        e=o.evaluated_get(dg);pts+=[e.matrix_world@v.co for v in e.data.vertices]
    c=sum(pts,Vector())/len(pts);d=Vector((math.sin(math.radians(yaw))*math.cos(math.radians(pitch)),math.cos(math.radians(yaw))*math.cos(math.radians(pitch)),-math.sin(math.radians(pitch))));view((0,0,0),yaw,pitch,fov,W,H);bpy.context.view_layer.update()
    R=cam.matrix_world.to_3x3();rt,up=R@Vector((1,0,0)),R@Vector((0,1,0))
    for k in range(3):
        us=[(p-c).dot(rt) for p in pts];vs=[(p-c).dot(up) for p in pts];c+=rt*(max(us)+min(us))/2+up*(max(vs)+min(vs))/2
    half=max((max(us)-min(us))/2/(W/H),(max(vs)-min(vs))/2);cam.location=c-d*(half/math.tan(math.radians(fov/2))/fill+ (max((p-c).dot(d) for p in pts)*.5))
if job[0]=='scene':
    # the camera of the street picture: x -2, height 1.5, 28 degrees to the left, 4 degrees up
    light((-.75,.55,-.75));fw=Vector((math.sin(math.radians(-28)),math.cos(math.radians(-28)),0));rt=Vector((fw.y,-fw.x,0));eye=Vector((-2,0,1.5))
    P=lambda d,s:tuple((eye*Vector((1,1,0)) if False else Vector((-2,0,0)))+fw*d+rt*s)
    cp=P(8.6,.75);tp=P(4.35,-.36);car(cp,float(job[3]));thief(tp,float(job[4]),job[1],job[2])
    def pool(c,a,b,t):
        k=math.radians(t);q=[(c[0]+a*math.cos(i*math.pi/16)*math.cos(k)-b*math.sin(i*math.pi/16)*math.sin(k),c[1]+a*math.cos(i*math.pi/16)*math.sin(k)+b*math.sin(i*math.pi/16)*math.cos(k),.012) for i in range(32)];solid(q,[tuple(range(32))],'26314F',.0001)
    pool(cp,1.62,3.15,float(job[3]));pool(tp,.44,.4,0)
    view(eye,-28,-4,62,828,1792);save(job[5])
elif job[0]=='icons':
    light((.55,.75,-.75))
    c=car((0,0,0),-38,.075);frame_on([o for o in c.children if o.type=='MESH'],0,16,24,420,300,.9);save('i_garage.png')
    bpy.data.objects['Sports'].parent.location=(500,0,0)
    pc=imp('Art/Models/Vehicles/Rgsdev_LowPoly/Police Sedan/Police Sedan.fbx');print('POLICE',sorted({m.name for o in pc if o.type=='MESH' for m in o.data.materials if m}))
    for o in pc:
        if o.type=='MESH':
            for m in o.data.materials: toon(m,lin(POL.get(m.name.split('.')[0],'FFF1D8')))
            outline(o,.075);o.rotation_euler[2]+=0
    pr=bpy.data.objects.new('pr',None);sc.collection.objects.link(pr)
    for o in pc:
        if o.parent is None:o.parent=pr
    pr.rotation_euler[2]=math.radians(-38);frame_on([o for o in pc if o.type=='MESH'],0,16,24,420,300,.9);save('i_police.png');pr.location=(550,0,0)
    r,arm,me=thief((0,0,0),14,'Shop_Idle',20,.022);h=arm.matrix_world@arm.pose.bones[next(b.name for b in arm.pose.bones if b.name.endswith('Head'))].head
    cam.data.angle=math.radians(20);view((h.x,h.y-2.6,h.z+.12),0,2,17.5,420,300);save('i_skins.png');r.location=(600,0,0)
    g=[boxy((-1,-.8,0),(1,.8,1.1),'2AA58B',.06),boxy((-1.12,-.92,1.1),(1.12,.92,1.5),'35C4A5',.06),boxy((-.2,-.84,0),(.2,.84,1.12),'FFC42E',.03),boxy((-.22,-.96,1.08),(.22,.96,1.54),'FFD65C',.03)]
    for s in(-1,1): g.append(solid([(0,-.2,1.52),(s*.85,-.24,2.2),(s*.95,-.2,1.62),(0,.2,1.52),(s*.85,.24,2.2),(s*.95,.2,1.62)],[(0,1,2)[::s],(5,4,3)[::s],(0,3,4,1)[::s],(1,4,5,2)[::s],(2,5,3,0)[::s]],'E8332C',.05))
    for o in g:o.rotation_euler[2]=math.radians(24)
    frame_on(g,0,18,24,420,300,.9);save('i_rewards.png')
    for o in g:o.location=(700,0,0)
    m=[];F=['FFF1D8','F2D9A8','FFF1D8'];X=[-1.5,-.5,.5,1.5];Y=[0,.42,0,.42]
    for i in range(3): m.append(solid([(X[i],Y[i],0),(X[i+1],Y[i+1],0),(X[i+1],Y[i+1],2),(X[i],Y[i],2),(X[i],Y[i]+.05,0),(X[i+1],Y[i+1]+.05,0),(X[i+1],Y[i+1]+.05,2),(X[i],Y[i]+.05,2)],[(0,1,2,3),(7,6,5,4),(4,5,1,0),(3,2,6,7),(0,3,7,4),(5,6,2,1)],F[i],.05))
    def on(x,z,l=.03):
        i=min(2,max(0,int(x+1.5)));t=x-X[i];return (x,Y[i]+(Y[i+1]-Y[i])*t-l,z)
    road=[(-1.35,.35),(-.95,.55),(-.5,.5),(-.1,.85),(.3,1.2),(.5,1.25),(.8,1.15),(1.1,1.4)]
    for a,b in zip(road,road[1:]):
        n=Vector((a[1]-b[1],b[0]-a[0])).normalized()*.085
        q=[on(a[0]-n.x,a[1]-n.y),on(b[0]-n.x,b[1]-n.y),on(b[0]+n.x,b[1]+n.y),on(a[0]+n.x,a[1]+n.y)];o=solid(q,[(0,1,2,3)],'2FB9F2',.001);m.append(o)
    pin=[];cx,cy,cz=on(1.08,1.42,.12)
    ring=[(cx+.36*math.cos(t*math.pi/6),cy,cz+.62+.36*math.sin(t*math.pi/6)) for t in range(-1,8)];pts=[(cx,cy,cz)]+ring
    fr=pts;bk=[(x,y+.22,z) for x,y,z in pts];n=len(pts);m.append(solid(fr+bk,[tuple(range(n)),tuple(range(2*n-1,n-1,-1))]+[((i+1)%n,i,i+n,(i+1)%n+n) for i in range(n)],'E8332C',.05))
    c8=[(cx+.15*math.cos(t*math.pi/4),cy-.03,cz+.64+.15*math.sin(t*math.pi/4)) for t in range(8)];m.append(solid(c8,[tuple(range(8))],'FFF1D8',.001))
    for o in m:o.rotation_euler[2]=math.radians(-10)
    frame_on(m,0,10,24,420,300,.9);save('i_map.png')
elif job[0]=='truck':
    light((.45,.75,-.8));b=set(bpy.data.objects);bpy.ops.wm.obj_import(filepath=A+'Resources/EventTrucks/DollarVault.obj');n=[o for o in bpy.data.objects if o not in b and o.type=='MESH']
    im=bpy.data.images.load(A+'Resources/EventTrucks/DollarVaultColor.png');root=bpy.data.objects.new('truck',None);sc.collection.objects.link(root)
    for o in n:
        o.parent=root;o.data.materials.clear();o.data.materials.append(bpy.data.materials.new('body'))
        for m in o.data.materials: toon(m,tex=im,shade=.72)
        bpy.context.view_layer.update();outline(o,.06)
    root.rotation_euler[2]=math.radians(float(job[1]));bpy.context.view_layer.update();frame_on(n,0,float(job[2]),24,860,640,.94);save(job[3])
