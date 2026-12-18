# Procedural gameplay clips on the Thief (Mixamo) rig: wingsuit glide, rush flip, hijack roof grab,
# near-miss dodge and look-back (the last two are authored as deltas for an additive layer).
# usage: python -I make_game.py -- <Thief.fbx> <out.fbx> [render_dir]
import bpy, sys, math, os
from mathutils import Vector, Quaternion, Matrix, Euler
args=sys.argv[sys.argv.index("--")+1:]
THIEF,OUT=args[0],args[1]; RENDER=args[2] if len(args)>2 else None
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=THIEF)
arm=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]
sc=bpy.context.scene; vl=bpy.context.view_layer; sc.render.fps=30
pb=arm.pose.bones
for b in pb: b.rotation_mode='QUATERNION'
def B(n): return pb['mixamorig:'+n]
HIPS,SP,SP1,SP2,NECK,HEAD=[B(n) for n in('Hips','Spine','Spine1','Spine2','Neck','Head')]
SIDE={}
for s,sg in (('L',1),('R',-1)):
    p='Left' if s=='L' else 'Right'
    SIDE[s]=dict(sg=sg,sh=B(p+'Shoulder'),ua=B(p+'Arm'),fa=B(p+'ForeArm'),hd=B(p+'Hand'),
        ul=B(p+'UpLeg'),ll=B(p+'Leg'),ft=B(p+'Foot'),toe=B(p+'ToeBase'))
# capture the riding loop's first frame as a base pose
ride_act=[a for a in bpy.data.actions if a.name.endswith('RidingState') or a.name.endswith('|Riding')][0]
arm.animation_data.action=ride_act; sc.frame_set(1); vl.update()
RIDE={b.name:(b.location.copy(),b.rotation_quaternion.copy()) for b in pb}
arm.animation_data.action=None
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
def reset():
    for b in pb: b.location=(0,0,0); b.rotation_quaternion=(1,0,0,0); b.scale=(1,1,1)
    vl.update()
def set_base(base):
    reset()
    if base=='ride':
        for b in pb: b.location,b.rotation_quaternion=RIDE[b.name]
        vl.update()
reset()
REST_SP2=SP2.matrix.copy()
def rot_world(b,q,pivot=None):
    m=b.matrix.copy(); p=m.to_translation() if pivot is None else pivot
    b.matrix=Matrix.Translation(p)@q.normalized().to_matrix().to_4x4()@Matrix.Translation(-p)@m
    b.scale=(1,1,1); b.rotation_quaternion=b.rotation_quaternion.normalized(); vl.update()
def E(d): return Euler([math.radians(v) for v in d],'XYZ').to_quaternion()
def two_bone(up,lo,end,T,pole):
    H,K,A=up.head.copy(),lo.head.copy(),end.head.copy()
    la,lb=(K-H).length,(A-K).length
    d=T-H; dist=min(max(d.length,abs(la-lb)+1e-4),la+lb-1e-4); dn=d.normalized()
    pv=pole-dn*pole.dot(dn)
    if pv.length<1e-5: pv=(K-H)-dn*(K-H).dot(dn)
    pv.normalize()
    ca=(la*la+dist*dist-lb*lb)/(2*la*dist); sa=math.sqrt(max(0,1-ca*ca))
    K2=H+dn*la*ca+pv*la*sa; T2=H+dn*dist
    rot_world(up,(K-H).rotation_difference(K2-H))
    K,A=lo.head.copy(),end.head.copy()
    rot_world(lo,(A-K).rotation_difference(T2-K))

Z3=(0,0,0)
DEF=dict(hip=Z3,hipr=Z3,piv=.12,sp=Z3,nk=Z3,shL=0,shR=0,
    hL=Z3,hR=Z3,eL=Z3,eR=Z3,kL=0,kR=0,          # torso-space hand targets, elbow poles, weights
    wL=Z3,wR=Z3,gL=0,gR=0,                       # world hand targets and weights
    twL=0,twR=0,fL=Z3,fR=Z3,pL=Z3,pR=Z3,rL=Z3,rR=Z3,sL=0,sR=0,cL=0,cR=0)   # sX: straighten the wrist along the forearm (0..1)         # forearm twist, foot offsets, knee pole bias
def P(**kw):
    p=dict(DEF); p.update(kw); return p
def mix(a,b,t):
    o={}
    for k in a:
        x,y=a[k],b[k]
        o[k]=tuple(u+(v-u)*t for u,v in zip(x,y)) if isinstance(x,tuple) else x+(y-x)*t
    return o
def ease(t): return t*t*t*(t*(6*t-15)+10)
def lin(t): return t
def sample(keys,f):
    for (f0,p0,*_),(f1,p1,*e) in zip(keys,keys[1:]):
        if f0<=f<=f1:
            t=(f-f0)/max(1e-6,f1-f0)
            t=ease(t) if not e else e[0](t)
            return mix(p0,p1,t)
    return keys[-1][1]
def add(p,**d):
    q=dict(p)
    for k,v in d.items(): q[k]=tuple(a+b for a,b in zip(q[k],v)) if isinstance(v,tuple) else q[k]+v
    return q

def apply(p,base,feet):
    set_base(base)
    hm0=HIPS.matrix.copy()
    legs={}
    for s,S in SIDE.items():
        H,K,A=S['ul'].head.copy(),S['ll'].head.copy(),S['ft'].head.copy()
        legs[s]=(A,S['ft'].matrix.to_quaternion(),K-(H+A)/2,
                 hm0.inverted()@A,(hm0.inverted().to_quaternion()@S['ft'].matrix.to_quaternion()),
                 hm0.inverted().to_quaternion()@(K-(H+A)/2))
    piv=HIPS.head+Vector((0,0,p['piv']))
    rot_world(HIPS,E(p['hipr']),piv)
    m=HIPS.matrix.copy(); m.translation+=Vector(p['hip']); HIPS.matrix=m; vl.update()
    for b in (SP,SP1,SP2): rot_world(b,E(tuple(v/3 for v in p['sp'])))
    for b in (NECK,HEAD): rot_world(b,E(tuple(v/2 for v in p['nk'])))
    torso=SP2.matrix@REST_SP2.inverted()
    for s,S in SIDE.items():
        if p['sh'+s]: rot_world(S['sh'],Quaternion((0,1,0),math.radians(-S['sg']*p['sh'+s])))
        k,g=p['k'+s],p['g'+s]
        if k>1e-4 or g>1e-4:
            A=S['hd'].head.copy(); el=S['fa'].head-(S['ua'].head+A)/2
            T=A.lerp(torso@Vector(p['h'+s]),k).lerp(Vector(p['w'+s]),g)
            pole=el.lerp(torso.to_quaternion()@Vector(p['e'+s]),k) if Vector(p['e'+s]).length>0 else el
            two_bone(S['ua'],S['fa'],S['hd'],T,pole)
        if p['tw'+s]:
            fa=S['fa']; axis=(S['hd'].head-fa.head).normalized()
            rot_world(fa,Quaternion(axis,math.radians(p['tw'+s])))
        if p['s'+s]>1e-4:
            hd=S['hd']; fdir=(hd.head-S['fa'].head).normalized(); cur=(hd.tail-hd.head).normalized()
            rot_world(hd,Quaternion().slerp(cur.rotation_difference(fdir),min(1,p['s'+s])))
            side='Left' if s=='L' else 'Right'
            for b in pb:
                if b.name.startswith('mixamorig:'+side+'Hand') and b.name[-1].isdigit():
                    b.rotation_quaternion=b.rotation_quaternion.slerp(Quaternion(),min(1,p['s'+s])*.85)
                    c=p['c'+s]*(.45 if 'Thumb' in b.name else 1)
                    if c: b.rotation_quaternion=b.rotation_quaternion@Quaternion((1,0,0),math.radians(c))
            vl.update()
    hm=HIPS.matrix.copy()
    for s,S in SIDE.items():
        A,fq,kn,Al,fql,knl=legs[s]
        if feet=='plant':
            T=A+Vector(p['f'+s]); pole=kn+Vector(p['p'+s]); q=E(p['r'+s])@fq
        else:
            D=hm@hm0.inverted(); hq=D.to_quaternion()
            T=D@(A+Vector(p['f'+s])); pole=hq@(kn+Vector(p['p'+s])); q=hq@fq
        two_bone(S['ul'],S['ll'],S['ft'],T,pole)
        ft=S['ft']; ft.matrix=Matrix.Translation(ft.head.copy())@q.to_matrix().to_4x4(); ft.scale=(1,1,1); vl.update()

def bake(name,keys,n,base,feet,layer=None):
    act=bpy.data.actions.new(name)
    if arm.animation_data is None: arm.animation_data_create()
    arm.animation_data.action=act
    for f in range(n):
        p=sample(keys,f)
        if layer: p=layer(p,f)
        apply(p,base,feet)
        for b in pb:
            b.keyframe_insert('rotation_quaternion',frame=f+1)
            if b==HIPS: b.keyframe_insert('location',frame=f+1)
    act.use_fake_user=True; return act
TAU=2*math.pi

# ---------- Wingsuit_Glide: 2 s loop. Body pitched into the dive, arms spread as wings, legs together.
GLIDE=P(hipr=(52,0,0),piv=.15,sp=(-14,0,0),nk=(-46,0,0),shL=4,shR=4,
    hL=(.84,.26,1.20),hR=(-.84,.26,1.20),eL=(0,.2,1),eR=(0,.2,1),kL=1,kR=1,twL=8,twR=-8,
    fL=(-.02,.10,.06),fR=(.02,.10,.06),pL=(0,-.3,0),pR=(0,-.3,0))
def glide_layer(p,f):
    w=math.sin(TAU*f/60); v=math.sin(TAU*f/30)
    return add(p,hipr=(2*v,0,4*w),sp=(0,3*w,0),hL=(0,0,.035*v-.02*w),hR=(0,0,.035*v+.02*w),
               fL=(0,.03*w,0),fR=(0,-.03*w,0),nk=(1.5*v,0,0))
glide_keys=[(0,GLIDE),(60,GLIDE)]
# ---------- Rush_Flip: one tucked front flip from a crouch back to a crouch (state speed fits each hop)
CROUCH=P(hip=(0,0,-.16),hipr=(18,0,0),sp=(12,0,0),nk=(-16,0,0),hL=(.30,-.32,1.02),hR=(-.30,-.32,1.02),
    eL=(.6,.6,-.4),eR=(-.6,.6,-.4),kL=1,kR=1,fL=(.01,-.02,.20),fR=(-.01,-.02,.20),pL=(0,-.6,0),pR=(0,-.6,0))
REACH=P(hip=(0,0,0),hipr=(0,0,0),sp=(-12,0,0),nk=(-20,0,0),hL=(.26,-.20,1.62),hR=(-.26,-.20,1.62),
    eL=(.6,.3,-.3),eR=(-.6,.3,-.3),kL=1,kR=1,fL=(0,.08,0),fR=(0,.08,0),pL=(0,-.4,0),pR=(0,-.4,0))
TUCK=P(hip=(0,0,0),sp=(34,0,0),nk=(22,0,0),hL=(.17,-.40,.80),hR=(-.17,-.40,.80),eL=(.9,.3,-.2),eR=(-.9,.3,-.2),
    kL=1,kR=1,fL=(.04,-.30,.64),fR=(-.04,-.30,.64),pL=(.1,-1,0),pR=(-.1,-1,0))
OPEN=P(hip=(0,0,-.06),sp=(4,0,0),nk=(-10,0,0),hL=(.42,-.18,1.18),hR=(-.42,-.18,1.18),eL=(.6,.6,-.4),eR=(-.6,.6,-.4),
    kL=1,kR=1,fL=(.02,-.02,.10),fR=(-.02,-.02,.10),pL=(0,-.6,0),pR=(0,-.6,0))
flip_keys=[(0,CROUCH),(3,REACH),(6,TUCK),(10,TUCK),(13,OPEN),(15,CROUCH)]
def flip_layer(p,f):
    t=f/15; a=.35*t+.65*ease(t)
    return dict(p,hipr=(p['hipr'][0]+360*a,0,0))
# ---------- Hijack_Grab: slam onto the roof, right palm slaps it, left arm out, then rise into the ride stance
SLAM=P(hip=(0,-.04,-.30),hipr=(26,0,-6),piv=0,sp=(22,0,-8),nk=(-34,0,6),wR=(-.20,-.52,.10),gR=1,eR=(-1,.3,0),
    hL=(.66,-.02,1.16),eL=(.3,.4,.8),kL=.9,twR=-20,pL=(.3,-.4,0),pR=(-.3,-.4,0))
HOLD=add(SLAM,hip=(0,0,.03),hipr=(-3,0,0),nk=(-6,0,0))
RISE1=P(hip=(0,0,-.08),hipr=(6,0,0),piv=0,sp=(6,0,0),nk=(-10,0,0),hL=(.58,-.10,1.10),eL=(.3,.4,.8),kL=.4,
    wR=(-.36,-.40,.62),gR=.35)
grab_keys=[(0,P(hip=(0,0,-.05),hipr=(10,0,0),piv=0)),(4,SLAM,lambda t:1-(1-t)**3),(10,HOLD),(19,RISE1),(28,P(piv=0))]
CURL=float(os.environ.get('CURL',-60)); TWL=float(os.environ.get('TWL',50))
# Rabbit only: three-point hero landing: right knee and fist on the roof, left foot forward, left arm swept back.
KNEEL=P(hip=(0,.05,-.25),hipr=(16,0,-3),piv=0,sp=(14,0,-6),nk=(-30,0,4),
    fL=(-.04,-.24,0),pL=(.05,-1,0),fR=(.05,.34,.03),pR=(0,-1,-.2),rR=(-55,0,0),
    wR=(-.17,-.24,.06),gR=1,eR=(-.6,.6,0),twR=-10,hL=(.50,.30,1.08),eL=(.3,.6,.6),kL=1,sL=1,sR=.8,cL=CURL,cR=CURL,twL=TWL)
IMPACT=add(KNEEL,hip=(0,0,-.03),sp=(6,0,0),nk=(6,0,0))
MID=P(hip=(0,.03,-.17),hipr=(12,0,-2),piv=0,sp=(10,0,-3),nk=(-22,0,2),fL=(-.03,-.17,0),pL=(.05,-1,0),
    fR=(.04,.17,.09),pR=(0,-1,0),rR=(-22,0,0),hR=(-.45,-.16,1.0),kR=.35,
    hL=(.62,.14,1.16),kL=.45,sL=.5,sR=.4,cL=CURL*.5,cR=CURL*.5)
RISE=P(hip=(0,.01,-.09),hipr=(7,0,0),piv=0,sp=(4,0,0),nk=(-12,0,0),fL=(-.01,-.04,0),fR=(.01,.03,.01),
    pL=(0,-.6,0),pR=(0,-.6,0))
hero_keys=[(0,P(hip=(0,0,-.04),hipr=(8,0,0),piv=0)),(4,IMPACT,lambda t:1-(1-t)**3),(8,KNEEL),(14,KNEEL),
             (22,MID),(30,RISE),(38,P(piv=0))]
# ---------- Rogue_Hijack (rogue rig)
# Knees absorb the drop straight ahead, arms float out for balance, then rise. No hand on the roof.
RDROP=P(hip=(0,.03,-.19),hipr=(22,0,0),piv=0,sp=(14,0,0),nk=(-26,0,0),pL=(0,-1.2,0),pR=(0,-1.2,0),
    hL=(.50,-.22,1.02),hR=(-.50,-.22,1.02),eL=(.6,.4,-.3),eR=(-.6,.4,-.3),kL=.8,kR=.8,sL=1,sR=1)
RHOLD=add(RDROP,hip=(0,0,.03),hipr=(-4,0,0),nk=(-4,0,0))
RRISE=P(hip=(0,0,-.06),hipr=(6,0,0),piv=0,sp=(4,0,0),nk=(-8,0,0),pL=(0,-.8,0),pR=(0,-.8,0),kL=.2,kR=.2,
    hL=(.42,-.12,.98),hR=(-.42,-.12,.98),sL=.4,sR=.4)
rogue_land_keys=[(0,P(hip=(0,0,-.04),hipr=(8,0,0),piv=0)),(4,RDROP,lambda t:1-(1-t)**3),(9,RHOLD),(20,RRISE),(32,P(piv=0))]
# ---------- Rogue_Victory (rogue rig, shop): fists in, then punch at the camera with a fist pump overhead
CALM=P(hip=(0,0,-.025),sp=(2,0,0),hL=(.25,-.07,.90),hR=(-.25,-.07,.90),eL=(.55,.85,-.1),eR=(-.55,.85,-.1),kL=1,kR=1,
    twL=-12,twR=12,sL=1,sR=1)
GATH=add(CALM,hip=(0,.01,-.05),sp=(6,0,0),nk=(6,0,0),hL=(-.08,-.16,.10),hR=(.08,-.16,.10),eL=(.15,-.35,-.4),eR=(-.15,-.35,-.4),cL=-55,cR=-55)
POSE=add(CALM,hip=(-.02,0,-.01),hipr=(0,0,-8),sp=(-8,-4,-10),nk=(-6,5,6),shL=10,
    hR=(-.06,-.50,.50),eR=(-.6,.2,-.6),hL=(-.05,.05,.92),eL=(.9,.2,.3),twL=40,cL=-60,cR=-60)
PUMP=add(POSE,hL=(0,0,-.10),hip=(0,0,-.025),nk=(3,0,0))
victory_keys=[(0,CALM),(10,GATH),(18,POSE,lambda t:1-(1-t)**3),(24,PUMP),(30,POSE),(36,PUMP),(44,POSE),(62,CALM)]
# ---------- NearMiss_Dodge (additive delta): flinch away from a car on the right
DODGE=P(sp=(12,22,14),nk=(4,-6,-30),shR=14,shL=4,hR=(-.36,-.30,1.30),eR=(-.8,.3,-.6),kR=1,
    hL=(.50,-.06,1.02),eL=(.7,.6,-.2),kL=1,twR=30)
dodge_keys=[(0,P()),(5,DODGE,lambda t:1-(1-t)**3),(9,add(DODGE,sp=(-2,-3,-2))),(22,P())]
# ---------- LookBack (additive delta): look over the right shoulder
LOOK=P(sp=(-6,4,-56),nk=(-8,6,-64),shL=3)
def look_layer(p,f):
    s=math.sin(TAU*f/26)*min(1,f/10)*max(0,min(1,(44-f)/8))
    return add(p,nk=(2*s,0,4*s))
look_keys=[(0,P()),(10,LOOK,lambda t:1-(1-t)**3),(38,add(LOOK,sp=(0,0,4))),(54,P())]

clips=[('Wingsuit_Glide',glide_keys,61,'rest','air',glide_layer),
       ('Rush_Flip',flip_keys,16,'rest','air',flip_layer),
       ('Hijack_Grab',grab_keys,29,'ride','plant',None),
       ('Hijack_Hero',hero_keys,39,'ride','plant',None),
       ('Rogue_Hijack',rogue_land_keys,33,'ride','plant',None),
       ('Rogue_Victory',victory_keys,63,'rest','plant',None),
       ('NearMiss_Dodge',dodge_keys,23,'ride','plant',None),
       ('LookBack',look_keys,55,'ride','plant',look_layer)]
if os.environ.get('CLIPS'): clips=[c for c in clips if c[0] in os.environ['CLIPS'].split(',')]
made=[bake(n,k,c,b,ft,l) for n,k,c,b,ft,l in clips]
for a in made:
    tr=arm.animation_data.nla_tracks.new(); tr.name=a.name; st=tr.strips.new(a.name,1,a); st.extrapolation='NOTHING'
arm.animation_data.action=None
if RENDER:
    os.makedirs(RENDER,exist_ok=True)
    cam=bpy.data.objects.new("cam",bpy.data.cameras.new("c")); sc.collection.objects.link(cam); sc.camera=cam
    cam.data.type='ORTHO'; cam.data.ortho_scale=float(os.environ.get('OS',2.4))
    l=bpy.data.objects.new("l",bpy.data.lights.new("l",'SUN')); sc.collection.objects.link(l); l.rotation_euler=(.6,.2,.3)
    w=bpy.data.worlds.new("w"); sc.world=w; w.color=(.5,.5,.55)
    sc.render.engine='CYCLES'; sc.cycles.samples=6; sc.render.resolution_x=int(os.environ.get('RX',150)); sc.render.resolution_y=int(os.environ.get('RY',190))
    for tr in arm.animation_data.nla_tracks: tr.mute=True
    only=os.environ.get('ONLY')
    for a in made:
        if only and not any(o in a.name for o in only.split(',')): continue
        arm.animation_data.action=a; n=int(a.frame_range[1])
        frames=[int(x) for x in os.environ.get('FRAMES','').split(',') if x] or [1+round(i*(n-1)/5) for i in range(6)]
        for f in frames:
            for vi,ang in enumerate([float(v) for v in os.environ.get('VIEWS','20').split(',')]):
                el=math.radians(float(os.environ.get('EL',8)))
                an=math.radians(ang); d=6
                cam.location=(math.sin(an)*d*math.cos(el),-math.cos(an)*d*math.cos(el),.85+d*math.sin(el))
                cam.rotation_euler=(math.radians(90)-el,0,an)
                sc.frame_set(f); sc.render.filepath=f"{RENDER}/{a.name}_{f:03d}_{vi}.png"; bpy.ops.render.render(write_still=True)
    arm.animation_data.action=None
    for tr in arm.animation_data.nla_tracks: tr.mute=False
for o in list(bpy.data.objects):
    if o.type in('CAMERA','LIGHT'): bpy.data.objects.remove(o)
reset(); sc.frame_start=1; sc.frame_set(0)
for o in bpy.data.objects: o.select_set(o==arm)
bpy.ops.export_scene.fbx(filepath=OUT,use_selection=True,object_types={'ARMATURE'},add_leaf_bones=False,
    bake_anim=True,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=True,bake_anim_force_startend_keying=True,
    bake_anim_simplify_factor=0.0)
print("exported",[(a.name,a.frame_range[:]) for a in made])
