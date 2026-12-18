import bpy, sys, math
from mathutils import Vector, Quaternion, Matrix
args=sys.argv[sys.argv.index("--")+1:]
SRC,OUT=args[0],args[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=SRC)
arm=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]
sc=bpy.context.scene; vl=bpy.context.view_layer
pb=arm.pose.bones
for b in pb: b.rotation_mode='QUATERNION'
def B(s): return [b for b in pb if b.name.endswith(s)][0]
def act(n): return [x for x in bpy.data.actions if '|'+n+'|' in x.name][0]
MW=arm.matrix_world; MWi=MW.inverted()
def sample(a,f):
    arm.animation_data.action=a; sc.frame_set(f)
    out={}
    for b in pb:
        l,r,s=b.matrix_basis.decompose(); out[b.name]=(l.copy(),r.copy())
    return out
def lerp_pose(p,q,w):
    return {k:(p[k][0].lerp(q[k][0],w), p[k][1].slerp(q[k][1],w) if p[k][1].dot(q[k][1])>=0 else p[k][1].slerp(-q[k][1],w)) for k in p}
def smooth(t): return t*t*(3-2*t)
idlePose=sample(act('Long_Breathe_and_Look_Around'),1)
# Ease into and out of the keyed Shop_Idle (the idle the menus now use), read from ShopMotions.fbx.
if len(args)>3:
    keep=set(bpy.data.objects); acts=set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=args[3])
    shop=[o for o in bpy.data.objects if o.type=='ARMATURE' and o not in keep][0]
    shop.animation_data.action=[a for a in bpy.data.actions if a not in acts and a.name.endswith('Shop_Idle')][0]
    sc.frame_set(1)
    for b in shop.pose.bones:
        if b.name in idlePose:
            l,r,_=b.matrix_basis.decompose()
            idlePose[b.name]=(l/100.0 if b.name.endswith('Hips') else idlePose[b.name][0], r.copy())
    for o in [o for o in bpy.data.objects if o not in keep]: bpy.data.objects.remove(o)
    for a in [a for a in bpy.data.actions if a not in acts]: bpy.data.actions.remove(a)
    print('eased to Shop_Idle')

LEGS=[(B('LeftUpLeg'),B(':LeftLeg'),B('LeftFoot')),(B('RightUpLeg'),B(':RightLeg'),B('RightFoot'))]
BALLS=[B('LeftToeBase'),B('RightToeBase')]

def foot_world(): return [MW@t.head for t in BALLS]
def ankle_world(): return [MW@f.head for _,_,f in LEGS]

def build(name, first, last, ease_in=12, ease_out=24):
    src=act(name)
    dance=[sample(src,f) for f in range(first,last+1)]
    seq=[lerp_pose(idlePose,dance[0],smooth((i+1)/(ease_in+1))) for i in range(ease_in)]
    seq+=dance
    tail=[sample(src,min(last+1+i,int(src.frame_range[1]))) for i in range(ease_out)]
    seq+=[lerp_pose(tail[i],idlePose,smooth((i+1)/ease_out)) for i in range(ease_out)]
    new=bpy.data.actions.new(name+"_Smooth"); arm.animation_data.action=new
    prev={}
    for i,pose in enumerate(seq):
        for b in pb:
            l,r=pose[b.name]
            if b.name in prev and prev[b.name].dot(r)<0: r=-r
            prev[b.name]=r
            b.location=l; b.rotation_quaternion=r
            b.keyframe_insert('rotation_quaternion',frame=i+1)
            if b.name.endswith('Hips') or i==0: b.keyframe_insert('location',frame=i+1)
    return new,len(seq),ease_in,ease_in+len(dance)

def slide_report(a,n,tag,d0,d1):
    arm.animation_data.action=a; P=[]; AN=[]
    for f in range(1,n+1):
        sc.frame_set(f); P.append(foot_world()); AN.append(ankle_world())
    floor=min(min(p[0].z,p[1].z) for p in P[d0:d1])
    tot=[0,0]
    for s in range(2):
        for f in range(d0+1,d1):
            if P[f][s].z<floor+.02 and P[f-1][s].z<floor+.02:
                tot[s]+=(P[f][s]-P[f-1][s]).xy.length
    print(f"  {tag}: planted-foot slide L={tot[0]*100:.1f}cm R={tot[1]*100:.1f}cm")
    return P,floor,AN

def lock_feet(a,n,d0,d1):
    P,floor,AN=slide_report(a,n,"before",d0,d1)
    targets=[[None]*n for _ in range(2)]
    acc=[[[Vector((0,0,0)),0.0] for _ in range(n)] for _ in range(2)]
    for s in range(2):
        def speed(f):
            f0,f1=max(0,f-1),min(n-1,f+1); return (P[f1][s]-P[f0][s]).xy.length/max(1,f1-f0)
        import statistics
        zs=[P[f][s].z-floor for f in range(d0,d1)]; sp=[speed(f) for f in range(d0,d1)]
        print('   foot',s,'z<2cm',sum(z<.02 for z in zs),'speed<1.5',sum(v<.015 for v in sp),'both',sum(z<.02 and v<.015 for z,v in zip(zs,sp)),'median sp',round(statistics.median(sp),4),'floor',round(floor,3))
        contact=[d0<=f<d1 and P[f][s].z<floor+.02 and speed(f)<.015 for f in range(n)]
        f=0
        while f<n:
            if not contact[f]: f+=1; continue
            g=f
            while g<n and contact[g]: g+=1
            if g-f>=3:
                anchor=sum((P[k][s].xy for k in range(f,g)),Vector((0,0)))/(g-f)
                if max((P[k][s].xy-anchor).length for k in range(f,g))>.08: f=g; continue
                for k in range(max(0,f-6),min(n,g+6)):
                    w=1.0 if f<=k<g else smooth(max(0.0,1-min(abs(k-f),abs(k-(g-1)))/7))
                    off=Vector((anchor.x-P[k][s].x,anchor.y-P[k][s].y,0))
                    acc[s][k][0]+=off*w; acc[s][k][1]+=w
            f=g
    for s_ in range(2):
        for k in range(n):
            wo,ws=acc[s_][k]
            if ws>1e-4: targets[s_][k]=(AN[k][s_]+wo/max(1.0,ws),min(1.0,ws))
    print('  locked frames',[sum(1 for t in targets[s] if t and t[1]>=1) for s in range(2)])
    err=0; lastPole=[Vector((0,0,1)),Vector((0,0,1))]
    for f in range(n):
        sc.frame_set(f+1)
        for s,(up,lo,ft) in enumerate(LEGS):
            if targets[s][f] is None: continue
            footW=(MW@ft.matrix).to_quaternion()
            T=MWi@targets[s][f][0]
            H,K,A=up.head.copy(),lo.head.copy(),ft.head.copy()
            la,lb=(K-H).length,(A-K).length
            d=T-H; dist=min(max(d.length,abs(la-lb)+1e-4),la+lb-1e-4); dn=d.normalized()
            dA=(A-H).normalized(); pole=(K-H)-dA*(K-H).dot(dA)
            if pole.length<.04*la: pole=lastPole[s]
            pole=pole-dn*pole.dot(dn); pole.normalize(); lastPole[s]=pole.copy()
            ca=(la*la+dist*dist-lb*lb)/(2*la*dist); sa=math.sqrt(max(0,1-ca*ca))
            K2=H+dn*la*ca+pole*la*sa; T2=H+dn*dist
            q=(K-H).rotation_difference(K2-H)
            m=up.matrix.copy(); r=q@m.to_quaternion()
            up.matrix=Matrix.Translation(H)@r.to_matrix().to_4x4(); vl.update()
            K,A=lo.head.copy(),ft.head.copy()
            q=(A-K).rotation_difference(T2-K)
            r=q@lo.matrix.to_quaternion()
            lo.matrix=Matrix.Translation(K)@r.to_matrix().to_4x4(); vl.update()
            fr=(MWi.to_quaternion()@footW)
            ft.matrix=Matrix.Translation(ft.head.copy())@fr.to_matrix().to_4x4(); vl.update()
            for b in (up,lo,ft): b.keyframe_insert('rotation_quaternion',frame=f+1)
            err=max(err,((MW@ft.head)-targets[s][f][0]).length)
    print('  max ik err',err)
    slide_report(a,n,"after ",d0,d1)

made=[]
for name,first,last in (("OMG_Groove",1,97),("Cardio_Dance",1,103)):
    print("==",name)
    a,n,d0,d1=build(name,first,last)
    lock_feet(a,n,d0,d1)
    a.use_fake_user=True; made.append(a)

# --- transfer onto the Thief rig (identity object, metres) so the FBX matches the runtime model
THIEF=args[2]
src_arm=arm
pos_src={}
for a in made:
    src_arm.animation_data.action=a; pos_src[a.name]=[]
    for f in (1,40,90):
        sc.frame_set(f); pos_src[a.name].append([(src_arm.matrix_world@b.head).copy() for b in src_arm.pose.bones if b.name.split(':')[-1] in ('Hips','LeftFoot','RightHand')])
src_arm.animation_data.action=None
old=set(bpy.data.objects); oldacts=set(bpy.data.actions)
bpy.ops.import_scene.fbx(filepath=THIEF)
for x in set(bpy.data.actions)-oldacts: bpy.data.actions.remove(x)
new=[o for o in bpy.data.objects if o not in old]
tarm=[o for o in new if o.type=='ARMATURE'][0]
for o in new:
    if o!=tarm: bpy.data.objects.remove(o)
for o in old:
    bpy.data.objects.remove(o)
if tarm.animation_data is None: tarm.animation_data_create()
tarm.animation_data.action=None
hipsname=[b.name for b in tarm.pose.bones if b.name.endswith('Hips')][0]
scale=None
outs=[]
for a in made:
    na=bpy.data.actions.new(a.name.replace('_Smooth','')+'_Smooth_T'); tarm.animation_data.action=na
    srcpb=None
    n=int(a.frame_range[1])
    # sample source values per frame from fcurves of the original action
    for b in tarm.pose.bones: b.rotation_mode='QUATERNION'
    outs.append((a,na,n))
# evaluate via fcurves directly
def fval(a,path,idx,f):
    for fc in a.fcurves if hasattr(a,'fcurves') and a.fcurves else []:
        pass
for a,na,n in outs:
    tarm.animation_data.action=na
    # re-create source rig values by reading channelbag fcurves
    curves={}
    import itertools
    fcs=[]
    if getattr(a,'fcurves',None): fcs=list(a.fcurves)
    else:
        for l in a.layers:
            for st in l.strips:
                for cb in st.channelbags: fcs+=list(cb.fcurves)
    for fc in fcs: curves[(fc.data_path,fc.array_index)]=fc
    for f in range(1,n+1):
        for b in tarm.pose.bones:
            q=[curves[(f'pose.bones["{b.name}"].rotation_quaternion',i)].evaluate(f) for i in range(4)]
            b.rotation_quaternion=q; b.keyframe_insert('rotation_quaternion',frame=f)
            if b.name==hipsname:
                l=Vector([curves[(f'pose.bones["{b.name}"].location',i)].evaluate(f) for i in range(3)])
                b.location=l*100.0; b.keyframe_insert('location',frame=f)
    na.use_fake_user=True
for a,na,n in outs:
    tarm.animation_data.action=na; err=0
    for k,f in enumerate((1,40,90)):
        sc.frame_set(f)
        p=[(tarm.matrix_world@b.head) for b in tarm.pose.bones if b.name.split(':')[-1] in ('Hips','LeftFoot','RightHand')]
        err=max(err,max((x-y).length for x,y in zip(p,pos_src[a.name][k])))
    print('transfer max world error',na.name,round(err,4))
names={na.name:a.name for a,na,n in outs}
for a in list(bpy.data.actions):
    if a not in [o[1] for o in outs]: bpy.data.actions.remove(a)
for a,na,n in outs: na.name=names[na.name]
for a,na,n in outs:
    tr=tarm.animation_data.nla_tracks.new(); tr.name=na.name; st=tr.strips.new(na.name,1,na); st.extrapolation='NOTHING'
tarm.animation_data.action=None
tarm.name='Armature'; tarm.data.name='Armature'
for b in tarm.pose.bones:
    b.location=(0,0,0); b.rotation_quaternion=(1,0,0,0); b.scale=(1,1,1)
sc.frame_start=1; sc.frame_set(0)
for o in bpy.data.objects: o.select_set(o==tarm)
bpy.ops.export_scene.fbx(filepath=OUT,use_selection=True,object_types={'ARMATURE'},add_leaf_bones=False,
    bake_anim=True,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=True,bake_anim_force_startend_keying=True,
    bake_anim_simplify_factor=0.0)
print("exported",OUT,[(na.name,na.frame_range[:]) for a,na,n in outs])
