"""The three road skills: spring, wings, hook. Low-poly solids with baked comic light and an ink hull.
Each comes twice: as a small token for the rider's shoulder and as real cargo in the bed of a pickup truck.

blender -b -P Tools/Blender/skill_pickups.py -- <out folder> [preview] [trucks]
Writes SkillPickups.bytes (read by SkillIcon.cs). "preview" adds pictures of the tokens on a comic burst (the ones of the
HUD), "trucks" a picture of the three loaded trucks as the game camera sees them.
"""
import bpy, bmesh, math, struct, sys
from pathlib import Path
from mathutils import Vector, Matrix
ARGS=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else ['.']
OUT=Path(ARGS[0]).resolve(); OUT.mkdir(parents=True,exist_ok=True)
INK='141A31'; RED='F0452F'; CREAM='FFF0CF'; GOLD='FFC02A'; TEAL='27A88E'; LIME='86E23E'; STEEL='DCE7EE'; SKY='2FB9F2'; ROPE='F2CF93'; NAVY='26345E'
LIGHT=Vector((-.45,-.62,.64)).normalized()          # over the driver's left shoulder

def rgb(h): return Vector([int(h[i:i+2],16)/255 for i in (0,2,4)])
TONES={RED:('FF7C4E','B8232B'),CREAM:('FFFFFF','D3B892'),GOLD:('FFE27A','D98412'),TEAL:('5CD6BC','15705F'),LIME:('C4F76B','3FA02F'),
       STEEL:('FFFFFF','93A6BC'),SKY:('8BE1FF','1676C4'),ROPE:('FFEBC2','B98A4E'),NAVY:('46599B','161F42')}
def shade(h,n):
    """Three steps of a print: lit, plain, shadow."""
    if h not in TONES: return rgb(h)
    d=n.dot(LIGHT)
    return rgb(TONES[h][0] if d>.80 else h if d>.10 else TONES[h][1])

class Token:
    """Closed parts. Every part gets its own hull, so an ink line also runs where two parts meet."""
    def __init__(s): s.tris=[]; s.count=0
    def part(s,bm,paint,ink=.075,flat=None):
        bmesh.ops.recalc_face_normals(bm,faces=bm.faces); bm.normal_update()
        bmesh.ops.triangulate(bm,faces=bm.faces); bm.normal_update()
        for f in bm.faces:
            h=paint(f) if callable(paint) else paint
            c=rgb(h) if flat else shade(h,f.normal)
            s.tris.append(([v.co.copy() for v in f.verts],c))
        if ink:
            for v in bm.verts:       # push along the mean face direction, evenly thick at corners
                n=v.normal; k=min((max(.35,n.dot(f.normal)) for f in v.link_faces),default=1)
                v.tag=False; v.co=v.co+n*min(ink/k,ink*1.9)
            for f in bm.faces: s.tris.append(([v.co.copy() for v in reversed(f.verts)],rgb(INK)))
        bm.free()

def lathe(profile,n=14,phase=0):
    bm=bmesh.new(); rings=[]
    for r,z in profile:
        rings.append([bm.verts.new((0,0,z))] if r<1e-4 else [bm.verts.new((r*math.cos(phase+i*math.tau/n),r*math.sin(phase+i*math.tau/n),z)) for i in range(n)])
    for a,b in zip(rings,rings[1:]):
        for i in range(n):
            j=(i+1)%n
            if len(a)==1: bm.faces.new((a[0],b[i],b[j]))
            elif len(b)==1: bm.faces.new((a[i],b[0],a[j]))
            else: bm.faces.new((a[i],b[i],b[j],a[j]))
    return bm

def sweep(points,radii,n=8,flatten=1,closed=False):
    """A tube along points. radii per point; flatten squeezes it in depth."""
    bm=bmesh.new(); rings=[]; m=len(points); up=Vector((0,1,0))
    for i,p in enumerate(points):
        a=points[(i-1)%m] if closed or i else p; b=points[(i+1)%m] if closed or i<m-1 else p
        t=(b-a).normalized(); side=up-t*up.dot(t)
        if side.length<1e-3: side=Vector((1,0,0))
        side.normalize(); w=t.cross(side); r=radii[i] if hasattr(radii,'__len__') else radii
        rings.append([bm.verts.new(p+(side*math.cos(k)*flatten+w*math.sin(k))*r) for k in [math.tau*(q+.5)/n for q in range(n)]])
    for a,b in list(zip(rings,rings[1:]))+([(rings[-1],rings[0])] if closed else []):
        for i in range(n): bm.faces.new((a[i],a[(i+1)%n],b[(i+1)%n],b[i]))
    if not closed: bm.faces.new(rings[0]); bm.faces.new(rings[-1])
    return bm

def slab(outline,y0,y1,bevel=.05,bend=None):
    """A thick plate cut from an outline in the x-z plane, edges broken, optionally bent in depth."""
    bm=bmesh.new(); a=[bm.verts.new((x,y0,z)) for x,z in outline]; b=[bm.verts.new((x,y1,z)) for x,z in outline]; n=len(a)
    bm.faces.new(a); bm.faces.new(b)
    for i in range(n): bm.faces.new((a[i],a[(i+1)%n],b[(i+1)%n],b[i]))
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces)
    if bevel: bmesh.ops.bevel(bm,geom=[e for e in bm.edges if abs(e.verts[0].co.y-e.verts[1].co.y)<1e-5],offset=bevel,segments=1,profile=.5,affect='EDGES')
    if bend:
        for v in bm.verts: v.co.y+=bend(v.co.x,v.co.z)
    return bm

def spring():
    t=Token(); n=16; ph=math.pi/n
    # push plate: rim, a printed cream ring, a dished red middle
    t.part(lathe([(0,1.02),(.62,1.04),(.70,1.16),(.90,1.16),(1.04,1.04),(1.10,.88),(1.10,.70),(.98,.56),(0,.56)],n,ph),RED,.08)
    t.part(lathe([(.70,1.12),(.70,1.185),(.90,1.185),(.90,1.12)],n,ph),CREAM,0)
    t.part(lathe([(0,.6),(.30,.6),(.30,-.7),(0,-.7)],8),INK,0,True)
    m=int(2.75*14)+1
    t.part(sweep([Vector((.62*math.cos(a),.62*math.sin(a),.66-1.34*i/(m-1))) for i in range(m) for a in [math.pi*.35+i*math.tau/14]],.14,8),CREAM,.05)
    t.part(lathe([(0,-.56),(.80,-.56),(1.16,-.74),(1.24,-.84),(1.24,-1.14),(1.14,-1.24),(0,-1.24)],6),RED,.08)
    # hazard stripes and two rivets on the face toward the driver
    y=-1.24*math.cos(math.pi/6)
    for k in range(4):
        x=-.50+.27*k; t.part(slab([(x,-1.12),(x+.13,-1.12),(x+.25,-.86),(x+.12,-.86)],y-.02,y+.03,0),GOLD if k%2==0 else GOLD,0,True)
    return t

def blade(root,tip,wide,curl):
    """One pointed feather. curl > 0 bows it upward."""
    root=Vector((root[0],0,root[1])); tip=Vector((tip[0],0,tip[1])); ax=tip-root; nx=Vector((-ax.z,0,ax.x)).normalized(); top=[];low=[]
    for u in (0,.25,.5,.72,.88):
        bow=curl*4*u*(1-u); half=wide*(.55+.9*u-.95*u**3); p=root+ax*u+nx*bow; top.append(p+nx*half*.45); low.append(p-nx*half)
    return [(p.x,p.z) for p in low+[tip]+top[::-1]]

def wings():
    t=Token()
    flap=lambda x,z: -.22*max(0,abs(x)-.55)**1.4          # tips come toward the driver
    for side in (-1,1):
        m=lambda o: [(side*x,z) for x,z in (o if side>0 else o[::-1])]
        for k,(r,p,w,c) in enumerate([((.30,-.16),(1.10,-.56),.19,.04),((.32,.02),(1.52,-.10),.22,.07),((.34,.20),(1.80,.44),.24,.09),((.36,.36),(1.86,1.10),.26,.11)]):
            y=.30-.07*k; t.part(slab(m(blade(r,p,w,c)),y-.09,y+.09,.03,flap),SKY,.075)
        # cream shoulder over the feather roots
        o=[(.22,-.32),(.50,-.24),(.72,-.04),(.90,.22),(1.08,.56),(1.16,.90),(.96,.90),(.70,.76),(.46,.58),(.22,.50)]
        t.part(slab(m(o),-.12,.06,.05,flap),CREAM,.075)
    # the red helmet of the lobby's wingsuit rider
    bm=bmesh.new(); bmesh.ops.create_uvsphere(bm,u_segments=14,v_segments=9,radius=.64)
    for v in bm.verts: v.co=Vector((v.co.x,v.co.y*1.02-.10,v.co.z*1.04+.04))
    t.part(bm,RED,.08)
    vis=[Vector((.69*math.sin(a),-.10-.74*math.cos(a),0)) for a in [math.radians(d) for d in range(-72,73,24)]]
    bm=bmesh.new(); rows=[]
    for z,k in ((-.22,.95),(-.14,1.0),(.16,1.0),(.25,.95)): rows.append([bm.verts.new((p.x*k,p.y*k,z)) for p in vis])
    back=[[bm.verts.new((v.co.x*.8,v.co.y*.8,v.co.z)) for v in r] for r in rows]
    n=len(vis)
    for g in (rows,back):
        for a,b in zip(g,g[1:]):
            for i in range(n-1): bm.faces.new((a[i],a[i+1],b[i+1],b[i]))
    for i in range(n-1): bm.faces.new((rows[0][i],rows[0][i+1],back[0][i+1],back[0][i])); bm.faces.new((rows[-1][i],rows[-1][i+1],back[-1][i+1],back[-1][i]))
    for j in range(3):
        for i in (0,n-1): bm.faces.new((rows[j][i],rows[j+1][i],back[j+1][i],back[j][i]))
    t.part(bm,NAVY,.06)
    t.part(slab([(-.40,-.10),(-.27,-.12),(-.16,.13),(-.31,.13)],-.86,-.80,0),CREAM,0,True)       # glint
    t.part(sweep([Vector((0,-.10-.67*math.cos(a),.04+.69*math.sin(a))) for a in [math.radians(d) for d in range(26,157,18)]],[.11]*8,4),CREAM,0)
    return t

def hook():
    t=Token()
    path=[Vector((-.34,0,.62)),Vector((-.34,0,.2)),Vector((-.35,0,-.18))]; rad=[.17,.19,.22]
    cx,cz,R=.20,-.42,.56
    for i in range(1,10):
        a=math.pi+i*math.pi/9*1.02; path.append(Vector((cx+R*math.cos(a),0,cz+R*1.05*math.sin(a)))); rad.append([.25,.28,.30,.30,.29,.27,.24,.21,.18][i-1])
    path+= [Vector((.80,0,-.12)),Vector((.70,0,.22))]; rad+=[.13,.02]
    t.part(sweep(path,rad,8,.9),LIME,.08)
    t.part(slab([(.72,-.16),(.38,.02),(.62,-.42)],-.09,.09,.03),LIME,.07)                          # barb
    t.part(shifted(lathe([(0,.86),(.25,.86),(.31,.80),(.31,.62),(.25,.56),(0,.56)],8,math.pi/8),(-.34,0,0)),STEEL,.08)
    t.part(sweep([Vector((-.34+.27*math.cos(a),0,1.06+.27*math.sin(a))) for a in [i*math.tau/12 for i in range(12)]],.095,6,1,True),STEEL,.08)
    for k in range(3):                                   # rope: three turns and a loose end
        z=.40-.17*k; t.part(sweep([Vector((-.34+.27*math.cos(a),.27*math.sin(a),z+.05*math.sin(a))) for a in [i*math.tau/10 for i in range(10)]],.10,6,1,True),ROPE,.055)
    tail=[Vector((-.50,-.14,.05)),Vector((-.74,-.18,-.10)),Vector((-.90,-.16,-.36)),Vector((-.86,-.14,-.66)),Vector((-.98,-.12,-.92)),Vector((-1.16,-.1,-1.06))]
    t.part(sweep(tail,[.09,.10,.10,.10,.10,.12],6),ROPE,.055)
    return t

def shifted(bm,v):
    for q in bm.verts: q.co+=Vector(v)
    return bm

def star(n,R,r,turn=0,jag=0):
    return [((R*(1-jag*(i%4==2)) if i%2==0 else r)*math.sin(turn+i*math.pi/n)*1.0,(R*(1-jag*(i%4==2)) if i%2==0 else r)*math.cos(turn+i*math.pi/n)) for i in range(2*n)]
def halo(col):
    """Comic burst behind the pickup: ink, colour, paper. Drawn flat, turned to the camera by the game."""
    t=Token()
    def plate(o,y,c):
        bm=bmesh.new(); m=bm.verts.new((0,y,0)); v=[bm.verts.new((x,y,z)) for x,z in o]
        for i in range(len(v)): bm.faces.new((m,v[i],v[(i+1)%len(v)]))
        bm.normal_update()
        for f in bm.faces:
            p=[q.co.copy() for q in f.verts]
            if f.normal.y>0: p.reverse()
            t.tris.append((p,rgb(c)))
        bm.free()
    plate(star(12,1.92,1.42,0,.09),.06,INK); plate(star(12,1.76,1.33,0,.09),.03,col); plate(star(12,1.40,1.08,0,.09),0,CREAM)
    return t

# ---- cargo, in metres of the truck: x right, y forward, z up. The bed runs from y -1.8 to -.5, its floor lies at .82.
FLOOR=.82; MID=-1.15
def moved(tok,m):
    tok.tris=[([m@q for q in p],c) for p,c in tok.tris]; return tok
def box(x0,x1,y0,y1,z0,z1):
    bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1)
    for v in bm.verts: v.co=Vector(((x0+x1)/2+v.co.x*(x1-x0),(y0+y1)/2+v.co.y*(y1-y0),(z0+z1)/2+v.co.z*(z1-z0)))
    return bm
def beam(t,a,b,half,stripes):
    """A square beam with slanted black stripes, like a crane."""
    a=Vector(a); b=Vector(b); ax=(b-a).normalized(); side=Vector((-ax.z,0,ax.x)); n=(b-a).length
    def slabat(u0,u1,skew,depth,grow):
        bm=bmesh.new(); o=[a+ax*u0-side*grow,a+ax*u1-side*grow,a+ax*(u1+skew)+side*grow,a+ax*(u0+skew)+side*grow]
        lo=[bm.verts.new(q+Vector((0,-depth,0))) for q in o]; hi=[bm.verts.new(q+Vector((0,depth,0))) for q in o]
        bm.faces.new(lo); bm.faces.new(hi)
        for i in range(4): bm.faces.new((lo[i],lo[(i+1)%4],hi[(i+1)%4],hi[i]))
        return bm
    t.part(slabat(0,n,0,half,half),GOLD,.06)
    for k in range(stripes):
        u=n*(k+.45)/stripes; t.part(slabat(u,u+.17,.14,half+.012,half+.006),INK,0,True)

def cargo_spring():
    """A coil higher than the cab. The game squeezes it, so it hops while the truck drives."""
    fix=Token(); n=8
    fix.part(shifted(lathe([(0,0),(.60,0),(.60,.14),(.50,.22),(0,.22)],n,math.pi/n),(0,MID,FLOOR)),RED,.05)
    mv=Token(); turns=3; m=turns*12+1; top=1.78
    mv.part(sweep([Vector((.46*math.cos(a),.46*math.sin(a),.06+(top-.06)*i/(m-1))) for i in range(m) for a in [-math.pi*.5+i*math.tau/12]],.115,6),CREAM,.05)
    z=top-.02; n=14
    mv.part(lathe([(0,z),(.56,z),(.68,z+.08),(.68,z+.20),(.60,z+.30),(0,z+.30)],n),RED,.055)
    mv.part(lathe([(.32,z+.29),(.32,z+.325),(.49,z+.325),(.49,z+.29)],n),CREAM,0)
    return fix,mv,(0,MID,FLOOR+.2)

def cargo_wings():
    """A jet pack strapped into the bed with a blue wing on either side. The mesh is the right wing."""
    fix=Token(); lean=Matrix.Rotation(math.radians(-24),4,'X')
    for x in (-.30,.30):
        fix.part(shifted(lathe([(0,0),(.20,0),(.26,.10),(.18,.22),(.29,.34),(.29,1.12),(.20,1.34),(0,1.42)],10),(x,0,0)),RED,.055)
        fix.part(shifted(lathe([(.30,.62),(.315,.62),(.315,.82),(.30,.82)],10),(x,0,0)),CREAM,0)
    fix.part(box(-.62,.62,-.12,.16,.50,.72),NAVY,.045)
    moved(fix,Matrix.Translation((0,MID,FLOOR+.08))@lean)
    mv=Token(); k=.92; flap=lambda x,z: -.16*max(0,x-.4)**1.4
    for i,(r,p,w,c) in enumerate([((.02,-.30),(.92,-.62),.20,.04),((.04,-.10),(1.42,-.16),.24,.07),((.06,.10),(1.72,.40),.26,.09),((.08,.28),(1.74,1.10),.28,.11)]):
        y=.24-.07*i; mv.part(slab([(x*k,z*k) for x,z in blade(r,p,w,c)],y-.07,y+.07,.03,flap),SKY,.06)
    o=[(-.10,-.44),(.30,-.36),(.52,-.12),(.72,.18),(.92,.56),(1.00,.92),(.80,.92),(.52,.76),(.22,.56),(-.10,.42)]
    mv.part(slab([(x*k,z*k) for x,z in o],-.14,.02,.05,flap),CREAM,.06)
    moved(mv,lean)
    return fix,mv,(.46,MID+.30,FLOOR+.90)

def cargo_hook():
    """A small crane. The hook swings on its rope behind the cab."""
    fix=Token(); x=-.58
    fix.part(shifted(lathe([(0,0),(.42,0),(.42,.20),(.30,.28),(0,.28)],8,math.pi/8),(x+.1,MID,FLOOR)),STEEL,.05)
    beam(fix,(x,MID,FLOOR+.2),(x,MID,3.18),.14,4); beam(fix,(x-.14,MID,3.18),(.72,MID,3.18),.14,3); beam(fix,(x,MID,2.58),(x+.62,MID,3.12),.08,0)
    mv=Token(); k=.92
    mv.part(sweep([Vector((0,0,.0)),Vector((0,0,-.62))],.055,6),ROPE,.04)
    mv.part(lathe([(0,-.50),(.17,-.50),(.23,-.58),(.23,-.80),(.17,-.88),(0,-.88)],8,math.pi/8),STEEL,.05)
    path=[Vector((0,0,-.84)),Vector((0,0,-1.10))]; rad=[.15,.17]; cx,cz,R=.36*k,-1.30,.40*k
    for i in range(0,10):
        a=math.pi+i*math.pi/9*1.04; path.append(Vector((cx+R*math.cos(a)*1.05,0,cz+R*1.1*math.sin(a)))); rad.append([.19,.21,.23,.24,.24,.23,.21,.19,.16,.13][i])
    path.append(Vector((cx+R*.86,0,cz+.36))); rad.append(.02)
    mv.part(sweep(path,rad,8,.85),LIME,.06)
    return fix,mv,(.22,MID,3.06)

SETS=[('Bounce',spring,GOLD,cargo_spring),('Wings',wings,SKY,cargo_wings),('Hook',hook,'3FBF5B',cargo_hook)]
def write(path):
    """Per skill: token, still cargo, moving cargo, and the point the last one moves about (3 floats).
    Per mesh: vertex count, index count, vertices (3 floats and 4 colour bytes), 16 bit indices. Unity: y up, z away, clockwise front."""
    with open(path,'wb') as f:
        for name,make,col,cargo in SETS:
            fix,mv,at=cargo()
            for tok in (make(),fix,mv):
                seen={}; ix=[]
                for p,c in tok.tris:
                    k=bytes(max(0,min(255,round(v*255))) for v in c)+b'\xff'
                    for q in reversed(p): ix.append(seen.setdefault(struct.pack('<3f',round(q.x,4),round(q.z,4),round(q.y,4))+k,len(seen)))
                f.write(struct.pack('<ii',len(seen),len(ix))+b''.join(seen)+struct.pack(f'<{len(ix)}H',*ix))
                print(name,len(tok.tris),'tris',len(seen),'vertices')
            f.write(struct.pack('<3f',at[0],at[2],at[1]))

def mesh(name,tok):
    me=bpy.data.meshes.new(name); v=[q for p,_ in tok.tris for q in p]; me.from_pydata(v,[],[(i,i+1,i+2) for i in range(0,len(v),3)])
    a=me.color_attributes.new(name='C',type='FLOAT_COLOR',domain='CORNER')
    for i,(p,c) in enumerate(tok.tris):
        for k in range(3): a.data[i*3+k].color_srgb=(*c,1)
    ob=bpy.data.objects.new(name,me); bpy.context.collection.objects.link(ob); me.materials.append(paint()); return ob
def paint():
    m=bpy.data.materials.get('Paint')
    if m: return m
    m=bpy.data.materials.new('Paint'); m.use_nodes=True; nt=m.node_tree; nt.nodes.clear()
    c=nt.nodes.new('ShaderNodeVertexColor'); c.layer_name='C'; e=nt.nodes.new('ShaderNodeEmission'); g=nt.nodes.new('ShaderNodeNewGeometry')
    tr=nt.nodes.new('ShaderNodeBsdfTransparent'); mx=nt.nodes.new('ShaderNodeMixShader'); o=nt.nodes.new('ShaderNodeOutputMaterial')
    L=nt.links.new; L(c.outputs[0],e.inputs[0]); L(g.outputs['Backfacing'],mx.inputs[0]); L(e.outputs[0],mx.inputs[1]); L(tr.outputs[0],mx.inputs[2]); L(mx.outputs[0],o.inputs[0]); return m

def preview():
    sc=bpy.context.scene; sc.render.engine='CYCLES'; sc.cycles.samples=24; sc.cycles.max_bounces=12; sc.cycles.transparent_max_bounces=16
    sc.render.film_transparent=True; sc.render.image_settings.color_mode='RGBA'; sc.view_settings.view_transform='Standard'
    cam=bpy.data.objects.new('Cam',bpy.data.cameras.new('Cam')); sc.collection.objects.link(cam); sc.camera=cam
    cam.data.type='ORTHO'; cam.data.ortho_scale=4; cam.location=(0,-10,0); cam.rotation_euler=(math.pi/2,0,0)
    sc.render.resolution_x=sc.render.resolution_y=512
    for name,make,col,_ in SETS:
        h=mesh(name+'Halo',halo(col)); h.location.y=1.1; o=mesh(name,make())
        for tag,yaw,tilt,back in (('a',0,.0,True),('b',26,18,True),('c',-26,18,True),('solo',16,12,True)):
            h.hide_render=not back; o.rotation_euler=(math.radians(tilt),0,math.radians(yaw)); sc.render.filepath=str(OUT/f'{name}_{tag}.png'); bpy.ops.render.render(write_still=True)
        bpy.data.objects.remove(h); bpy.data.objects.remove(o)

VIOLET=(.235,.075,.62,1)
def trucks():
    """The three loaded trucks from behind and above, near and small, on the grey of the road."""
    root=Path(__file__).resolve().parents[2] if (Path(__file__).resolve().parents[2]/'Assets').exists() else Path.cwd()
    sc=bpy.context.scene; sc.render.engine='CYCLES'; sc.cycles.samples=16; sc.cycles.transparent_max_bounces=24; sc.view_settings.view_transform='Standard'
    sc.world=bpy.data.worlds.new('W'); sc.world.use_nodes=True; sc.world.node_tree.nodes['Background'].inputs[0].default_value=(.62,.68,.8,1)
    sun=bpy.data.objects.new('Sun',bpy.data.lights.new('Sun','SUN')); sun.data.energy=2.2; sun.rotation_euler=(.6,-.35,0); sc.collection.objects.link(sun)
    bpy.ops.mesh.primitive_plane_add(size=200); road=bpy.data.materials.new('Road'); road.use_nodes=True
    next(n for n in road.node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'].default_value=(.055,.085,.14,1); bpy.context.object.data.materials.append(road)
    for i,(name,_,_,cargo) in enumerate(SETS):
        old=set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=str(root/'Assets/Art/Models/Vehicles/Rgsdev_LowPoly/Pickup/Pickup.fbx'))
        hold=bpy.data.objects.new('Truck'+name,None); sc.collection.objects.link(hold)
        for o in set(bpy.data.objects)-old-{hold}:
            if o.parent is None: o.parent=hold
            if o.type=='MESH':
                for m in o.data.materials:
                    if m.name.startswith('body dark green') and m.node_tree: next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'].default_value=VIOLET
        hold.scale=[.7818]*3; hold.rotation_euler=(0,0,math.pi); at=Vector((i*4.6-4.6,0,0)); hold.location=at
        fix,mv,piv=cargo(); mesh(name+'F',fix).location=at; o=mesh(name+'M',mv); o.location=at+Vector(piv)
        if name=='Wings': q=mesh(name+'L',mv); q.scale.x=-1; q.location=at+Vector((-piv[0],piv[1],piv[2]))
    cam=bpy.data.objects.new('Cam',bpy.data.cameras.new('Cam')); sc.collection.objects.link(cam); sc.camera=cam; cam.data.angle=math.radians(26)
    pitch=math.radians(36); sc.render.resolution_x=1500; sc.render.resolution_y=620
    for tag,far in (('near',34),('far',150)):
        cam.location=Vector((0,-far*math.cos(pitch),1.2+far*math.sin(pitch))); cam.rotation_euler=(math.pi/2-pitch,0,0); sc.render.filepath=str(OUT/f'trucks_{tag}.png'); bpy.ops.render.render(write_still=True)

if __name__=='__main__':
    bpy.ops.wm.read_factory_settings(use_empty=True)
    write(OUT/'SkillPickups.bytes')
    if 'preview' in ARGS: preview()
    if 'trucks' in ARGS: trucks()
