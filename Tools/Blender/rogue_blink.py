# Closed-eye texture for Pixel Rogue's blink (FaceBlink.cs swaps it in for ~0.1 s).
# The eyes are painted on the atlas and the face is split over many UV islands, so every face texel is
# mapped back to its 3D point, the open eye is painted over with skin, and a closed-lid line is drawn
# in 3D space. Texels a hair-bang triangle shares are left alone. The painted eye relief is flattened in
# the normal map (both states use it).
#
# 1. In Blender (rest pose, after rogue_rig.py), run export_face_tris() below to write face_tris.npz.
# 2. python -I rogue_blink.py Color.png face_tris.npz Color_Blink.png [Normal_in.png Normal_out.png]
#    (needs numpy, Pillow and scipy)

BLENDER_EXPORT = r"""
import bpy, numpy as np
def export_face_tris(path, mesh='Rogue_Mesh', arm='Rogue_Armature'):
    a=bpy.data.objects[arm]; a.data.pose_position='REST'; bpy.context.view_layer.update()
    ob=bpy.data.objects[mesh]
    gi={g.index for g in ob.vertex_groups if g.name.startswith('Rogue')}
    hairw=np.array([sum(g.weight for g in v.groups if g.group in gi) for v in ob.data.vertices])
    eo=ob.evaluated_get(bpy.context.evaluated_depsgraph_get()); me=eo.to_mesh(); me.calc_loop_triangles()
    mw=ob.matrix_world; uvl=me.uv_layers.active.data; P=[]; U=[]; Hw=[]
    for t in me.loop_triangles:
        vs=[mw@me.vertices[v].co for v in t.vertices]; c=(vs[0]+vs[1]+vs[2])/3
        if 1.29<c.z<1.45 and abs(c.x)<0.1 and c.y<0.02:
            P.append([list(v) for v in vs]); U.append([list(uvl[l].uv) for l in t.loops])
            Hw.append(max(hairw[v] for v in t.vertices))
    np.savez(path,P=np.array(P),U=np.array(U),Hw=np.array(Hw)); eo.to_mesh_clear(); a.data.pose_position='POSE'
"""

import numpy as np, sys
from PIL import Image
SRC=sys.argv[1]
d=np.load(sys.argv[2]); P,U=d['P'],d['U']
im=Image.open(SRC); mode=im.mode
src=np.array(im.convert('RGBA')).astype(float); H,W=src.shape[:2]
X=np.full((H,W),np.nan); Y=X.copy(); Z=X.copy(); T=np.full((H,W),-1)
for ti,(p,u) in enumerate(zip(P,U)):
    uv=u*[W,H]; uv[:,1]=H-uv[:,1]
    x0,y0=np.floor(uv.min(0)).astype(int); x1,y1=np.ceil(uv.max(0)).astype(int)
    gx,gy=np.meshgrid(np.arange(x0,x1+1)+.5,np.arange(y0,y1+1)+.5)
    a,b,c=uv
    den=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
    if abs(den)<1e-12: continue
    l1=((b[1]-c[1])*(gx-c[0])+(c[0]-b[0])*(gy-c[1]))/den
    l2=((c[1]-a[1])*(gx-c[0])+(a[0]-c[0])*(gy-c[1]))/den
    l3=1-l1-l2
    m=(l1>=-0.03)&(l2>=-0.03)&(l3>=-0.03)
    yy=(gy[m]-.5).astype(int); xx=(gx[m]-.5).astype(int)
    ok=(yy>=0)&(yy<H)&(xx>=0)&(xx<W)
    for arr,k in ((X,0),(Y,1),(Z,2)):
        arr[yy[ok],xx[ok]]=(l1*p[0][k]+l2*p[1][k]+l3*p[2][k])[m][ok]
    T[yy[ok],xx[ok]]=ti
has=~np.isnan(X)
# keep only the skin surface (hair strands sit in front of it): back-most surface per 1 mm cell
cx=np.where(has,np.floor(X/0.001),0).astype(int); cz=np.where(has,np.floor(Z/0.001),0).astype(int)
back={}
for x,z,y in zip(cx[has],cz[has],Y[has]):
    k=(x,z); back[k]=min(back.get(k,9),y)
by=np.full((H,W),np.nan); 
idx=np.where(has)
by[idx]=[back[(a,b)] for a,b in zip(cx[idx],cz[idx])]
face=has&(Y<-0.02)
col=src[...,:3]
hairish=(col[...,2]>col[...,0]+6)&(col[...,0]>110)&(col[...,0]<225)
# a triangle is hair when most of its texels are hair coloured
hair_tri=np.zeros(len(P),bool)
tt=T[has]; hh=hairish[has]
tot=np.bincount(tt,minlength=len(P)); hc=np.bincount(tt,weights=hh,minlength=len(P))
hair_tri=np.zeros(len(P),bool)   # bangs only (bone weighted and in front of the skin); colour tests caught eye triangles
# bang triangles: weighted to a hair bone AND floating in front of the skin
skin_y={}
for ti,(p,h) in enumerate(zip(P,d['Hw'])):
    if h>0.3 or hair_tri[ti]: continue
    for v in p:
        k=(int(np.floor(v[0]/0.004)),int(np.floor(v[2]/0.004))); skin_y[k]=min(skin_y.get(k,9),v[1])
for ti,(p,h) in enumerate(zip(P,d['Hw'])):
    if h<=0.3: continue
    c=p.mean(0); k=(int(np.floor(c[0]/0.004)),int(np.floor(c[2]/0.004)))
    near=[skin_y[(k[0]+i,k[1]+j)] for i in (-1,0,1) for j in (-1,0,1) if (k[0]+i,k[1]+j) in skin_y]
    if near and c[1]<min(near)-0.003: hair_tri[ti]=True
print('hair tris',hair_tri.sum())
face=face&~hair_tri[np.where(T>=0,T,0)]
# texels that a hair triangle also samples (shared UV space) must stay untouched
protect=np.zeros((H,W),bool)
for ti in np.where(hair_tri)[0]:
    uv=U[ti]*[W,H]; uv[:,1]=H-uv[:,1]
    x0,y0=np.floor(uv.min(0)).astype(int); x1,y1=np.ceil(uv.max(0)).astype(int)
    gx,gy=np.meshgrid(np.arange(x0,x1+1)+.5,np.arange(y0,y1+1)+.5)
    a,b,c=uv
    den=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
    if abs(den)<1e-12: continue
    l1=((b[1]-c[1])*(gx-c[0])+(c[0]-b[0])*(gy-c[1]))/den
    l2=((c[1]-a[1])*(gx-c[0])+(a[0]-c[0])*(gy-c[1]))/den
    l3=1-l1-l2
    m=(l1>=-0.01)&(l2>=-0.01)&(l3>=-0.01)
    yy=(gy[m]-.5).astype(int); xx=(gx[m]-.5).astype(int)
    ok=(yy>=0)&(yy<H)&(xx>=0)&(xx<W)
    protect[yy[ok],xx[ok]]=True
print('protected face texels',(face&protect).sum(),'in eye zone',(face&protect&(Z>1.36)&(Z<1.40)).sum())
face=face&~protect
box=face&(Z>1.336)&((Z<1.392)|((Z<1.397)&(np.abs(X)>0.08)))&(np.abs(X)>0.006)&(np.abs(X)<0.096)&~hairish
below=face&(Z>1.326)&(Z<1.336)&(np.abs(X)>0.02)&(np.abs(X)<0.07)
skin=np.median(col[below&~hairish],0); print('skin',skin, below.sum())
dist=np.linalg.norm(col-skin,axis=-1)
eye=box&(dist>55)
print('eye texels',eye.sum())
out=src.copy()
lash=np.array([52,40,62.])
for s in (-1,1):
    e=eye&(np.sign(X)==s)
    xs=X[e]; zs=Z[e]
    # per 1 mm column: top and bottom of the eye shape
    bins=np.floor(xs/0.001).astype(int)
    cols={}
    for b,z in zip(bins,zs):
        lo,hi=cols.get(b,(9,-9)); cols[b]=(min(lo,z),max(hi,z))
    bx=np.array(sorted(cols)); keep=[b for b in bx if cols[b][1]-cols[b][0]>0.004]
    bx=np.array(keep); lo=np.array([cols[b][0] for b in bx]); hi=np.array([cols[b][1] for b in bx])
    xc=(bx+.5)*0.001
    zl=lo+0.30*(hi-lo)
    co=np.polyfit(xc,zl,2)
    xa,xb=xc.min(),xc.max()
    print('eye',s,round(xa,4),round(xb,4),np.round(co,3))
    reg=box&(np.sign(X)==s)&(X>=xa-0.0025)&(X<=xb+0.0025)
    # fill the open eye with skin, a touch darker under the closed lid
    zline=np.polyval(co,X)
    # everything inside the eye outline (plus 1 mm) becomes skin, so no ghost of the open eye remains
    lo_x=np.interp(X,xc,lo,left=np.nan,right=np.nan); hi_x=np.interp(X,xc,hi,left=np.nan,right=np.nan)
    fill=reg&(((Z>lo_x-0.001)&(Z<hi_x+0.001))|(dist>40))
    shade=np.clip(1-np.abs(Z-zline)/0.01,0,1)
    out[fill,:3]=(skin*(1-0.10*shade[fill,None]))
    # lid line: thick in the middle, tapering to the corners; outer corner flicks up
    t=np.clip((X-xa)/(xb-xa),0,1) if s>0 else np.clip((xb-X)/(xb-xa),0,1)   # 0 inner -> 1 outer
    thick=0.0011+0.0012*np.sin(np.pi*np.clip(t,0,1))**0.7
    flick=np.where(t>0.85,(t-0.85)/0.15*0.004,0)
    band=reg&(np.abs(Z-(zline+flick))<thick/2)&(X>=xa)&(X<=xb)
    out[band,:3]=lash
    # soft edge
    edge=reg&(np.abs(Z-(zline+flick))<thick/2+0.0005)&~band&(X>=xa)&(X<=xb)
    out[edge,:3]=0.5*out[edge,:3]+0.5*lash
white=box&(col.min(-1)>215)&~protect&(np.abs(out[...,:3]-src[...,:3]).sum(-1)<1)   # leftovers only, never over the lid line
out[white,:3]=skin
Image.fromarray(out.astype(np.uint8),'RGBA').convert(mode).save(sys.argv[3])
# flatten the painted eye relief in the normal map under every texel we changed (both states share it)
if len(sys.argv)>5:
    from scipy.ndimage import binary_dilation
    nim=Image.open(sys.argv[4]); nmode=nim.mode; nrm=np.array(nim.convert('RGB')).astype(float)
    changed=np.abs(out[...,:3]-src[...,:3]).sum(-1)>0
    eyezone=binary_dilation(changed|(eye&~protect),iterations=3)&face&~protect
    print('normal flat texels',eyezone.sum(), 'face normal median',np.median(nrm[face&~eyezone],0))
    nrm[eyezone]=[128,128,255]
    Image.fromarray(nrm.astype(np.uint8),'RGB').convert(nmode).save(sys.argv[5])
np.savez('blink_dbg.npz',eye=eye,face=face)
