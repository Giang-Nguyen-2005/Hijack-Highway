import numpy as np,json,math
from PIL import Image,ImageFont,ImageDraw
from pathlib import Path
D=Path(__file__).resolve().parent
cat=json.loads((D/'manifest.json').read_text())
models={}
for name in cat:
 models[name]=[(np.array(o['v']),np.array([t[:3] for t in o['t']]),np.array([t[3] for t in o['t']]),np.array(o['poses'])) for o in json.loads((D/(name+'.json')).read_text())]
def render(name,w,h,frame=29,angle=.36):
 drone=name=='Courier'
 e=.37 if drone else .19
 a=angle;co=math.cos;si=math.sin
 R=np.array([[co(a),si(a),0],[si(e)*si(a),-si(e)*co(a),-co(e)],[co(e)*si(a),-co(e)*co(a),si(e)]])
 def points(v,p):return (v@p[:3,:3].T+p[:3,3])@R.T
 allpts=np.concatenate([points(v,p[f]) for v,t,c,p in models[name] for f in ([10,29,49] if drone else [0,29])])
 mid=(allpts.max(0)+allpts.min(0))/2
 scale=.90*min(w/np.ptp(allpts[:,0]),h/np.ptp(allpts[:,1]))
 canvas=np.zeros((h,w,4),np.uint8);zbuf=np.full((h,w),-1e5)
 for v,t,c,poses in models[name]:
  q=(points(v,poses[frame])-mid)*scale+[w/2,h/2,0]
  tri=q[t];ab=tri[:,1]-tri[:,0];ac=tri[:,2]-tri[:,0];n=np.cross(ab,ac)
  n/=np.maximum(1e-7,np.linalg.norm(n,axis=1)[:,None]);n*=np.sign(n[:,2:3])
  color=np.clip(c*(.68+.42*np.maximum(0,n@[-.41,-.66,.64]))[:,None],0,255).astype(np.uint8)
  for (p,u,vv),b,d,col in zip(tri,ab,ac,color):
   den=b[0]*d[1]-b[1]*d[0]
   if abs(den)<.001:continue
   x0=max(0,int(min(p[0],u[0],vv[0])));x1=min(w,1+int(max(p[0],u[0],vv[0])))
   y0=max(0,int(min(p[1],u[1],vv[1])));y1=min(h,1+int(max(p[1],u[1],vv[1])))
   if x0>=x1 or y0>=y1:continue
   y,x=np.ogrid[y0:y1,x0:x1];x=x-p[0];y=y-p[1]
   l=(x*d[1]-y*d[0])/den;k=(y*b[0]-x*b[1])/den
   z=p[2]+l*b[2]+k*d[2];buf=zbuf[y0:y1,x0:x1]
   mask=(l>=-1e-6)&(k>=-1e-6)&(l+k<=1.000001)&(z>buf)
   buf[mask]=z[mask];canvas[y0:y1,x0:x1][mask]=[*col,255]
 return Image.fromarray(canvas)
def label(im,xy,txt,size,col='#132940'):
 ImageDraw.Draw(im).text(xy,txt,font=ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf',size),fill=col)
names=list(cat)
im=Image.new('RGB',(1440,1370),'#101B31')
label(im,(48,32),'GREEN HOOK   /   SKYLINE',48,'#B3FC62')
label(im,(1085,53),'G6 + G7     /     01',26,'#F7EFD9')
for i,name in enumerate(names):
 x=36+i%3*460;y=120+i//3*426
 if i==4:x=496
 if i==5:x=36;y=975
 w,h=(1368,360) if i==5 else (908,401) if i==4 else (448,401)
 ImageDraw.Draw(im).rounded_rectangle((x,y,x+w,y+h),18,['#FFCE8A','#B2E8E1','#F9DFAD','#ACACE6','#C7D9ED','#B6E0FF'][i])
 label(im,(x+21,y+17),name.upper(),24);label(im,(x+w-135,y+21),str(cat[name]['tris'])+' TRIS',19)
 if i==5:
  for j,(fr,angle) in enumerate([(8,.55),(29,-.35),(48,2.56)]):
   obj=render(name,880,540,fr,angle).resize((440,270),1);im.paste(obj,(x+6+j*450,y+52),obj)
   label(im,(x+24+j*450,y+315),['01    APPROACH','02    LOAD','03    REBOUND'][j],18)
 else:
  obj=render(name,(w-20)*2,670).resize((w-20,335),1);im.paste(obj,(x+10,y+53),obj)
im.save(D/'Overview.png');im.resize((864,822),1).save(D/'Review.png')
def anim(drone):
 frames=[];cache={}
 for f in range(60):
  if drone:
   im=Image.new('RGB',(520,330),'#B6E0FF')
   obj=render('Courier',780,495,f,.43).resize(im.size,1);im.paste(obj,(0,0),obj)
  else:
   im=Image.new('RGB',(780,440),'#C3D7EB')
   for i,name in enumerate(names[:5]):
    w=260 if i<4 else 520
    key=(name,tuple(o[3][f].tobytes() for o in models[name]))
    if key not in cache:cache[key]=render(name,w,220,f)
    obj=cache[key];im.paste(obj,(i%3*260,i//3*220),obj)
  frames.append(im)
 frames[0].save(D/('Drone.gif' if drone else 'Anchors.gif'),save_all=True,append_images=frames[1:],duration=[30,30,40]*20,loop=0,disposal=2)
if not (D/'Drone.gif').exists():anim(True)
anim(False)
