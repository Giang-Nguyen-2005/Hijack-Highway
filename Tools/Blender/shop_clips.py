# Procedural Skin Shop clips keyed on the Thief (Mixamo) rig. Feet are IK-planted on every frame.
# usage: python -I make_shop.py -- <Thief.fbx> <out.fbx> [render_dir]
import bpy, sys, math
from mathutils import Vector, Quaternion, Matrix, Euler
args=sys.argv[sys.argv.index("--")+1:]
THIEF,OUT=args[0],args[1]; RENDER=args[2] if len(args)>2 else None
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=THIEF)
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
arm=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]
sc=bpy.context.scene; vl=bpy.context.view_layer; sc.render.fps=30
if arm.animation_data is None: arm.animation_data_create()
arm.animation_data.action=None
pb=arm.pose.bones
for b in pb: b.rotation_mode='QUATERNION'
def B(n): return pb['mixamorig:'+n]
HIPS,SP,SP1,SP2,NECK,HEAD=[B(n) for n in('Hips','Spine','Spine1','Spine2','Neck','Head')]
SIDE={}
for s,sg in (('L',1),('R',-1)):
    p='Left' if s=='L' else 'Right'
    SIDE[s]=dict(sg=sg,sh=B(p+'Shoulder'),ua=B(p+'Arm'),fa=B(p+'ForeArm'),hd=B(p+'Hand'),
        ul=B(p+'UpLeg'),ll=B(p+'Leg'),ft=B(p+'Foot'),toe=B(p+'ToeBase'))
def reset():
    for b in pb: b.location=(0,0,0); b.rotation_quaternion=(1,0,0,0); b.scale=(1,1,1)
    vl.update()
reset()
REST_FOOT={s:(SIDE[s]['ft'].head.copy(),SIDE[s]['ft'].matrix.to_quaternion()) for s in SIDE}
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

REST=dict(hip=(0,0,-.025),hipr=(0,0,0),sp=(2,0,0),nk=(0,0,0),shL=0,shR=0,
    hL=(.265,-.085,.905),hR=(-.275,-.065,.89),eL=(.55,.85,-.1),eR=(-.55,.85,-.1),wL=(0,0,0),wR=(0,0,0),twL=-12,twR=12,
    fL=(0,0,0),fR=(0,0,0),aL=(0,0,0),aR=(0,0,0))
def P(**kw):
    p=dict(REST); p.update(kw); return p
def mix(a,b,t):
    o={}
    for k in a:
        x,y=a[k],b[k]
        o[k]=tuple(u+(v-u)*t for u,v in zip(x,y)) if isinstance(x,tuple) else x+(y-x)*t
    return o
def ease(t): return t*t*t*(t*(6*t-15)+10)  # smootherstep
def sample(keys,f):
    for (f0,p0,*_),(f1,p1,*e) in zip(keys,keys[1:]):
        if f0<=f<=f1:
            t=(f-f0)/max(1e-6,f1-f0)
            t=ease(t) if not e else e[0](t)
            return mix(p0,p1,t)
    return keys[-1][1]

def apply(p):
    reset()
    # hips: rotate then translate
    rot_world(HIPS,E(p['hipr']))
    m=HIPS.matrix.copy(); m.translation+=Vector(p['hip']); HIPS.matrix=m; vl.update()
    for b in (SP,SP1,SP2): rot_world(b,E(tuple(v/3 for v in p['sp'])))
    for b in (NECK,HEAD): rot_world(b,E(tuple(v/2 for v in p['nk'])))
    torso=SP2.matrix@REST_SP2.inverted()
    for s,S in SIDE.items():
        # shoulder raise about the forward axis
        rot_world(S['sh'],Quaternion((0,1,0),math.radians(-S['sg']*p['sh'+s])))
        T=torso@Vector(p['h'+s]); pole=torso.to_quaternion()@Vector(p['e'+s])
        two_bone(S['ua'],S['fa'],S['hd'],T,pole)
        fa=S['fa']; axis=(S['hd'].head-fa.head).normalized()
        if p['tw'+s]: rot_world(fa,Quaternion(axis,math.radians(p['tw'+s])))
        if Vector(p['a'+s]).length>1e-3:
            hd=S['hd']; cur=(hd.tail-hd.head).normalized(); aim=(torso.to_quaternion()@Vector(p['a'+s])).normalized()
            rot_world(hd,cur.rotation_difference(aim))
        rot_world(S['hd'],E(p['w'+s]))
        # legs: planted feet, knees forward and slightly out
        fp,fq=REST_FOOT[s]; T=fp+Vector(p['f'+s])
        two_bone(S['ul'],S['ll'],S['ft'],T,Vector((S['sg']*.25,-1,0)))
        ft=S['ft']; ft.matrix=Matrix.Translation(ft.head.copy())@fq.to_matrix().to_4x4(); ft.scale=(1,1,1); vl.update()

def bake(name,keys,n,layer=None):
    act=bpy.data.actions.new(name); arm.animation_data.action=act
    for f in range(n):
        p=sample(keys,f)
        if layer: p=layer(p,f)
        apply(p)
        for b in pb:
            b.keyframe_insert('rotation_quaternion',frame=f+1)
            if b==HIPS: b.keyframe_insert('location',frame=f+1)
    act.use_fake_user=True; return act

def add(p,**d):
    q=dict(p)
    for k,v in d.items(): q[k]=tuple(a+b for a,b in zip(q[k],v)) if isinstance(v,tuple) else q[k]+v
    return q
TAU=2*math.pi
# ---------- Shop_Idle: 4 s loop, weight shift + breathing + glance
def idle_layer(p,f):
    w=math.sin(TAU*f/120); br=math.sin(TAU*f/60)
    q=add(p,hip=(.018*w,0,-.006*abs(w)+.003*br),hipr=(0,-3*w,2*w),sp=(1.2*br,0,-1.5*w),shL=1.5*br,shR=1.5*br,
          hL=(.004*w,-.012*w,.006*br),hR=(.004*w,.012*w,.006*br))
    return q
IDLE=P()
idle_keys=[(0,IDLE),(28,IDLE),(44,P(**{**IDLE,'nk':(4,0,14)})),(70,P(**{**IDLE,'nk':(4,0,14)})),(88,IDLE),(120,IDLE)]
# ---------- Shop_Equip: 2 s fist pump
# "ta-da": gather, then open both arms out and down with the palms to the camera, chest and chin up
GATHER=P(hip=(0,.01,-.05),sp=(6,0,0),nk=(4,0,0),hL=(.13,-.18,.92),hR=(-.13,-.18,.92),eL=(.7,.5,-.5),eR=(-.7,.5,-.5))
TADA=P(hip=(0,0,-.01),sp=(-8,0,0),nk=(-10,0,0),shL=4,shR=4,hL=(.49,-.17,.96),hR=(-.49,-.17,.96),
       eL=(.3,.6,-1),eR=(-.3,.6,-1),twL=-70,twR=70)
TADA2=P(**{**TADA,'hip':(0,0,-.035),'sp':(-5,0,0)})
equip_keys=[(0,P()),(8,GATHER),(17,TADA),(26,TADA2),(34,TADA),(46,TADA),(60,P())]
# ---------- Shop_Swap: 1.2 s hands-on-hips pose
# turn the body to show the outfit, head stays on the camera, then settle back with a small bounce
TURN=P(hip=(.015,0,-.03),hipr=(0,0,20),sp=(0,0,8),nk=(0,0,-14),hL=(.31,-.03,.87),hR=(-.31,-.06,.87))
swap_keys=[(0,P()),(12,TURN),(23,TURN),(34,P(hip=(0,0,-.04))),(40,P())]
# ---------- Shop_Shrug: 1.4 s
SHRUG=P(hip=(0,0,-.03),sp=(0,0,0),nk=(0,0,14),shL=16,shR=16,hL=(.30,-.26,1.0),hR=(-.30,-.26,1.0),
        eL=(.3,.4,-1),eR=(-.3,.4,-1),twL=-80,twR=80)
shrug_keys=[(0,P()),(12,SHRUG),(30,SHRUG),(42,P())]

# ---------- Lobby_Look: 2.6 s, hand over the eyes, scan left then right
def LOOK(side):
    return P(hip=(.012*side,0,-.03),hipr=(0,0,5*side),sp=(2,0,12*side),nk=(-3,-3*side,38*side))
look_keys=[(0,P()),(13,LOOK(1)),(30,LOOK(1)),(45,LOOK(-1)),(62,LOOK(-1)),(78,P())]
def look_layer(p,f):
    return add(p,nk=(0,0,3*math.sin(TAU*f/14))) if 13<=f<=62 else p
# ---------- Garage_Unlock: 2.4 s, startled lean back, then both arms up in a V with two pumps
WOW=P(hip=(0,.03,-.03),sp=(-8,0,0),nk=(-8,0,0),shL=6,shR=6,hL=(.30,-.20,1.12),hR=(-.30,-.20,1.12),
      eL=(.6,.3,-1),eR=(-.6,.3,-1),twL=-60,twR=60)
V=P(hip=(0,0,-.005),sp=(-10,0,0),nk=(-16,0,0),shL=12,shR=12,hL=(.42,-.10,1.78),hR=(-.42,-.10,1.78),eL=(1,.2,0),eR=(-1,.2,0))
Vd=P(**{**V,'hip':(0,0,-.045),'sp':(-4,0,0),'hL':(.40,-.12,1.62),'hR':(-.40,-.12,1.62)})
unlock_keys=[(0,P()),(8,WOW,lambda t:1-(1-t)**2),(14,WOW),(23,V),(30,Vd),(37,V),(44,Vd),(51,V),(58,V),(72,P())]
# ---------- Garage_Approve: 1.6 s, glance at the car on the right, two nods, right palm up toward it
NICE=P(hip=(-.01,0,-.03),hipr=(0,0,-6),sp=(2,0,-10),nk=(6,0,-26),hR=(-.42,-.24,1.02),eR=(-.4,.5,-1),twR=75)
NOD=P(**{**NICE,'nk':(16,0,-24)})
approve_keys=[(0,P()),(10,NICE),(15,NOD),(20,NICE),(25,NOD),(30,NICE),(36,NICE),(48,P())]
# ---------- Lobby_Toss: 3 s, the money bag hangs from the right hand. MenuPerformer releases it at 33 %
# of the clip and catches it at 65 %, so the hand is high in front at frames 30 and 58.
WIND=P(hip=(0,.01,-.06),hipr=(0,0,-8),sp=(10,0,-12),nk=(4,0,-6),hR=(-.30,.16,.86),eR=(-.6,.2,-.8),hL=(.30,-.10,.92))
THROW=P(hip=(0,-.01,-.005),hipr=(0,0,4),sp=(-10,0,6),nk=(-24,0,0),hR=(-.22,-.30,1.58),eR=(-1,.2,-.4),
        hL=(.32,-.06,.95),shR=8)
WATCH=P(hip=(0,0,-.02),sp=(-8,0,0),nk=(-34,0,0),hR=(-.20,-.34,1.20),hL=(.20,-.34,1.18),eL=(.8,.4,-.6),eR=(-.8,.4,-.6),twL=-40,twR=40)
CATCH=P(hip=(0,0,-.03),sp=(-4,0,0),nk=(-14,0,0),hR=(-.14,-.36,1.24),hL=(.14,-.36,1.20),eL=(.8,.4,-.6),eR=(-.8,.4,-.6),twL=-40,twR=40)
ABSORB=P(**{**CATCH,'hip':(0,0,-.07),'sp':(6,0,0),'nk':(0,0,0),'hR':(-.16,-.30,1.08),'hL':(.16,-.30,1.06)})
toss_keys=[(0,P()),(16,WIND),(30,THROW,lambda t:1-(1-t)**2),(42,WATCH),(58,CATCH),(64,ABSORB,lambda t:1-(1-t)**2),
           (74,P(hip=(0,0,-.04),hR=(-.29,-.10,.95))),(90,P())]
clips=[('Lobby_Toss',toss_keys,91,None),('Garage_Unlock',unlock_keys,73,None),('Garage_Approve',approve_keys,49,None),('Lobby_Look',look_keys,79,look_layer),('Shop_Idle',idle_keys,121,idle_layer),('Shop_Equip',equip_keys,61,None),('Shop_Swap',swap_keys,41,None),('Shop_Shrug',shrug_keys,43,None)]
made=[bake(n,k,c,l) for n,k,c,l in clips]
for a in made:
    tr=arm.animation_data.nla_tracks.new(); tr.name=a.name; st=tr.strips.new(a.name,1,a); st.extrapolation='NOTHING'
arm.animation_data.action=None
if RENDER:
    import os; os.makedirs(RENDER,exist_ok=True)
    cam=bpy.data.objects.new("cam",bpy.data.cameras.new("c")); sc.collection.objects.link(cam); sc.camera=cam
    cam.data.type='ORTHO'; cam.data.ortho_scale=2.1
    an=math.radians(14); cam.location=(math.sin(an)*6,-math.cos(an)*6,.85); cam.rotation_euler=(math.radians(90),0,an)
    l=bpy.data.objects.new("l",bpy.data.lights.new("l",'SUN')); sc.collection.objects.link(l); l.rotation_euler=(.6,.2,.3)
    w=bpy.data.worlds.new("w"); sc.world=w; w.color=(.5,.5,.55)
    sc.render.engine='CYCLES'; sc.cycles.samples=6; sc.render.resolution_x=int(os.environ.get('RX',140)); sc.render.resolution_y=int(os.environ.get('RY',190))
    for tr in arm.animation_data.nla_tracks: tr.mute=True
    for a in made:
        arm.animation_data.action=a; n=int(a.frame_range[1])
        frames=[int(x) for x in os.environ.get('FRAMES','').split(',') if x] or [1+round(i*(n-1)/6) for i in range(7)]
        only=os.environ.get('ONLY')
        if only and only not in a.name: continue
        for f in frames:
            for vi,ang in enumerate([14]+([float(v) for v in os.environ.get('VIEWS','').split(',') if v])):
                an=math.radians(ang); cam.location=(math.sin(an)*6,-math.cos(an)*6,.85); cam.rotation_euler=(math.radians(90),0,an)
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
