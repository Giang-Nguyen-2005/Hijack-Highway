"""Blender 4.4 -b -P Tools/Blender/grapple_clips.py. Only replace Grapple_* stacks."""
import sys, tempfile, os, collections
from pathlib import Path
sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).parent))
import grapple_model as model
from io_scene_fbx import parse_fbx,encode_bin
root=model.ROOT
target=root/'Assets/Art/Characters/Gameplay/GameplayMotions.fbx'
source=next((root/'Assets/Art/Characters/Thief').glob('*All_animation.fbx'))
# Use just the project's established IK solver and Thief rest pose, never its exporter.
helper=Path(__file__).with_name('gameplay_clips.py')
sys.argv=['blender','--',str(source),'unused']
exec(compile(helper.read_text(encoding='utf-8-sig').split('# ---------- Wingsuit_Glide')[0],str(helper),'exec'))
sc.render.fps=60
# Solve in neutral space. Riding has one ankle 29 cm higher and both toes pointed.
reset()
ankles={s:S['ft'].head.copy() for s,S in SIDE.items()}
def key(lf,rf,left,right,weight=1,**kw):
    return P(piv=0,kL=1,kR=1,sL=.85,sR=1,twR=55,gL=1,gR=1,wL=left,wR=right,
             eL=(.65,.6,-.6),eR=(-.6,.45,-.65),pL=(.12,-1,0),pR=(-.08,-1,0),
             fL=tuple(Vector(lf)-ankles['L']),fR=tuple(Vector(rf)-ankles['R']),weight=weight,**kw)
stand=((.16,-.16,.112),(-.16,.07,.112))
aim=key(*stand,(.42,.18,1.03),(-.48,-.78,1.52),hip=(0,0,-.055),hipr=(0,0,6),
        sp=(6,-5,10),nk=(-12,4,-10),shR=12)
ride=dict(aim,weight=0)
hang=key((.15,-.23,.32),(-.16,.26,.29),(.47,.16,1.04),(-.34,-.44,1.95),
         hipr=(-14,-5,10),sp=(3,-5,-6),nk=(4,6,-5),shR=24,rL=(16,0,0),rR=(38,0,0))
tuck=key((.18,-.29,.45),(-.15,.29,.39),(.39,.23,1.12),(-.29,-.42,1.98),
         hipr=(-20,-4,14),sp=(8,-5,-3),nk=(5,5,-9),shR=26,rL=(24,0,0),rR=(46,0,0))
reach=key((.14,-.39,.265),(-.15,.09,.23),(.47,.03,.98),(-.38,-.54,1.88),
          hipr=(-9,-5,-4),sp=(-4,-6,4),nk=(7,7,0),shR=21,rL=(4,0,0),rR=(31,0,0))
brace=key(*stand,(.51,-.19,1.04),(-.46,-.4,1.12),hip=(0,0,-.075),sp=(10,0,3),nk=(-7,0,-3))
drop=key(*stand,(.45,.06,.76),(-.37,-.51,.69),hip=(0,0,-.218),hipr=(12,0,-5),sp=(15,0,6),nk=(-21,0,0))
specs=[
 ('Grapple_Fire',[(0,ride),(5,aim),(9,hang)],[0,3,5,9]),
 ('Grapple_Swing',[(0,hang),(10,tuck),(26,reach),(36,hang)],[0,10,20,26]),
 ('Grapple_Land',[(0,hang),(5,brace),(8,drop),(15,ride)],[0,5,8,15])]
def make_clip(name,keys):
    act=bpy.data.actions.new(name)
    arm.animation_data.action=act
    previous={}
    for frame in range(keys[-1][0]+1):
        q=sample(keys,frame)
        apply(q,'rest','plant')
        # Forearm pronation carries the launcher. Never force the wrist to face the camera.
        if q["weight"]==1:
            assert abs(B("RightHand").rotation_quaternion.w)>.99
        for bone in pb:
            loc,rot=RIDE[bone.name]
            value=rot.slerp(bone.rotation_quaternion,q['weight'])
            if bone.name in previous:value.make_compatible(previous[bone.name])
            previous[bone.name]=value.copy()
            bone.rotation_quaternion=value
            bone.keyframe_insert('rotation_quaternion',frame=frame+1)
            if bone==HIPS:
                bone.location=loc.lerp(bone.location,q['weight'])
                bone.keyframe_insert('location',frame=frame+1)
        vl.update()
        if name=='Grapple_Land' and 5<=frame<=8:
            for s,goal in zip(('L','R'),stand):
                assert (SIDE[s]['ft'].head-Vector(goal)).length<.003
    act.use_fake_user=True
    return act
made=[make_clip(n,k) for n,k,_ in specs]
arm.animation_data.action=None
for a in made:
    tr=arm.animation_data.nla_tracks.new()
    tr.name=a.name
    tr.strips.new(a.name,1,a).extrapolation='NOTHING'
    tr.mute=True
def preview():
    model.DOC.mkdir(exist_ok=True)
    meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
    cam=model.studio((0,0,1),(.85,-6,.65),8.1,1280,760).camera
    sc.cycles.samples=3;sc.cycles.use_denoising=True
    launcher,hook,marker=model.build()
    for prop in (launcher,hook,marker):prop.hide_render=True
    mount=Matrix.Translation((0,-.048,0))@Matrix(((0,0,1,0),(0,-1,0,0),(1,0,0,0),(0,0,0,1)))
    right=cam.rotation_euler.to_matrix()@Vector((1,0,0))
    for o in meshes:o.hide_render=True
    for a,(name,_,frames) in zip(made,specs):
        arm.animation_data.action=a
        copies=[]
        for j,f in enumerate(frames):
            sc.frame_set(1+f);vl.update()
            dep=bpy.context.evaluated_depsgraph_get()
            prop=bpy.data.objects.new("Wrist",launcher.data);sc.collection.objects.link(prop)
            prop.matrix_world=Matrix.Translation(right*(j-1.5)*2.1)@arm.matrix_world@B("RightHand").matrix@mount
            copies.append(prop)
            for o in meshes:
                mesh=bpy.data.meshes.new_from_object(o.evaluated_get(dep))
                obj=bpy.data.objects.new('Pose',mesh);sc.collection.objects.link(obj)
                obj.matrix_world=Matrix.Translation(right*(j-1.5)*2.1)@o.matrix_world
                copies.append(obj)
        up=cam.rotation_euler.to_matrix()@Vector((0,1,0))
        for index,obj in enumerate(list(copies)):

            side=obj.copy();sc.collection.objects.link(side)
            j=index//(len(meshes)+1)
            pivot=right*(j-1.5)*2.1
            side.matrix_world=Matrix.Translation(pivot-up*1.13)@Matrix.Rotation(1.62,4,"Z")@Matrix.Translation(-pivot)@obj.matrix_world
            obj.location+=up*1.13
            copies.append(side)
        sc.render.filepath=str(model.DOC/(name+'.png'))
        bpy.ops.render.render(write_still=True)
        for o in copies:bpy.data.objects.remove(o,do_unlink=True)
    arm.animation_data.action=None
    for o in meshes:o.hide_render=False
def node(parent,key):return next(i for i in parent.elems if i.id==key)
def encode(e):
    dest=encode_bin.FBXElem(e.id)
    methods=dict(zip('BCZYILFDRSildfbc','bool char int8 int16 int32 int64 float32 float64 bytes string int32_array int64_array float64_array float32_array bool_array byte_array'.split()))
    for t,v in zip(e.props_type,e.props):getattr(dest,'add_'+methods[chr(t)])(v)
    dest.elems.extend(encode(i) for i in e.elems)
    return dest
def merge(fresh,staged):
    old,version=parse_fbx.parse(str(target))
    new,v=parse_fbx.parse(str(fresh));assert v==version
    def objects(r):return node(r,b'Objects').elems
    def edges(r):return node(r,b'Connections').elems
    def takes(r):return node(r,b'Takes').elems
    def models(r):return {i.props[1]:i.props[0] for i in objects(r) if i.id==b'Model'}
    def stacks(r):return {i.props[1].split(b'\0')[0]:i for i in objects(r) if i.id==b'AnimationStack'}
    names={i[0].encode() for i in specs}
    assert set(stacks(new))==names,stacks(new).keys()
    removed={i.props[0] for n,i in stacks(old).items() if n in names}
    for _ in range(3):
        removed.update([c.props[1] for c in edges(old) if c.props[2] in removed])
    objects(old)[:]=[o for o in objects(old) if o.props[0] not in removed]
    edges(old)[:]=[c for c in edges(old) if not removed.intersection(c.props[1:3])]
    takes(old)[:]=[t for t in takes(old) if t.id!=b'Take' or t.props[0] not in names]
    preserved=objects(old).copy();links=edges(old).copy();existing=takes(old).copy()
    lookup=models(old)
    remap={k:lookup[n] for n,k in models(new).items()}
    ids=set();uid=max(i.props[0] for i in preserved)
    for o in objects(new):
        if not o.id.startswith(b'Animation'):continue
        uid+=1;ids.add(o.props[0]);remap[o.props[0]]=uid;o.props[0]=uid
        objects(old).append(o)
    for c in edges(new):
        if c.props[1] in ids:
            c.props[1:3]=[remap[k] for k in c.props[1:3]]
            edges(old).append(c)
    takes(old).extend(t for t in takes(new) if t.id==b'Take')
    counts=collections.Counter(o.id for o in objects(old))
    defs=node(old,b'Definitions');total=0
    for typ in defs.elems:
        if typ.id!=b'ObjectType':continue
        n=node(typ,b'Count')
        if typ.props[0].startswith(b'Animation'):n.props[0]=counts[typ.props[0]]
        total+=n.props[0]
    node(defs,b'Count').props[0]=total
    encode_bin.write(str(staged),encode(old),version)
    result,_=parse_fbx.parse(str(staged))
    assert objects(result)[:len(preserved)]==preserved
    assert edges(result)[:len(links)]==links and takes(result)[:len(existing)]==existing
    assert len(stacks(result))==len(stacks(old)) and names<=stacks(result).keys()
    for n,keys,_ in specs:
        t=next(i for i in takes(result) if i.props[0]==n.encode())
        a,b=node(t,b'LocalTime').props
        print('CHECK',n,(b-a)/46186158000)
        assert abs((b-a)/46186158000-keys[-1][0]/60)<1e-5
    print('CHECK preserved',len(preserved),len(links),list(stacks(result)))
preview()
for tr in arm.animation_data.nla_tracks:tr.mute=False
reset();sc.frame_start=1;sc.frame_set(0)
for o in bpy.context.scene.objects:o.select_set(o==arm)
with tempfile.TemporaryDirectory() as tmp:
    fresh=Path(tmp)/'takes.fbx';staged=Path(tmp)/'combined.fbx'
    bpy.ops.export_scene.fbx(filepath=str(fresh),use_selection=True,object_types={'ARMATURE'},add_leaf_bones=False,
        bake_anim=True,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=True,bake_anim_force_startend_keying=True,bake_anim_simplify_factor=0)
    merge(fresh,staged)
    os.replace(staged,target)




