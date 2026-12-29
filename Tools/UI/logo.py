"""The wordmark: cuts logo_source.png (flat letters, by hand) into the moving parts of Masthead.cs, draws the J as a hook,
adds the plum shadow, and prints the cells and boxes for the tables in Masthead.cs. Also writes the still wordmark into Lettering.png.
python logo.py <folder with Lettering.png>   (numpy, opencv-python, scipy, shapely)"""
import os,sys,json
import numpy as np,cv2
HERE,OUT=os.path.dirname(os.path.abspath(__file__)),sys.argv[1]
from scipy import ndimage
P=120
H2=lambda s:np.array([int(s[i:i+2],16) for i in(5,3,1)],np.float32)
Yy,Yd,C,Cd,INK,PL,RED,RD=map(H2,('#FFC60A','#F39A06','#FFF1D6','#E9CFA6','#071233','#6A1D4E','#E5352B','#A81D2B'))
im=cv2.copyMakeBorder(cv2.imread(os.path.join(HERE,'logo_source.png'),-1),P,P,P,P,cv2.BORDER_CONSTANT,value=(0,0,0,0))
al=im[...,3]/255.;r=im[...,2].astype(float);b=im[...,0].astype(float)
cov=(np.clip((r-6)/238,0,1)*al).astype(np.float32)
lab,n=ndimage.label(cov>.25);sz=ndimage.sum(np.ones_like(lab),lab,range(1,n+1))
isc=ndimage.mean(b,lab,range(1,n+1))
# nearest component decides which word every partly covered pixel belongs to
_,ix=ndimage.distance_transform_edt(lab==0,return_indices=True);nl=lab[ix[0],ix[1]]
cream=np.concatenate([[False],np.array(isc)>120])[nl]
ys,xs=np.mgrid[:im.shape[0],:im.shape[1]]
eye=(cream&(ys>P+240)&(ys<P+330)&(xs>P+1040)&(xs<P+1310))
yel=np.where(~cream,cov,0).astype(np.float32);crm=np.where(cream&~eye,cov,0).astype(np.float32);ew=np.where(eye,cov,0).astype(np.float32)
def dil(m,r):
    d=cv2.distanceTransform((m<.5).astype(np.uint8),cv2.DIST_L2,5);return np.clip(r+.5-d,0,1)
def ext(a,n=28,k=.5):
    o=a.copy()
    for i in range(1,n+1):o=np.maximum(o,np.roll(a,(i,int(i*k)),(0,1)))
    return o
def shade(cv,f,d,dy=-11,dx=-7):
    s=np.minimum(cv,np.roll(cv,(dy,dx),(0,1)));k=(s/np.maximum(cv,1e-3))[...,None];return d*(1-k)+f*k
# eye sockets: convex hull of white plus pupil
sock=np.zeros_like(yel)
EY=[]
for x0,x1 in((1040,1180),(1195,1310)):
    m=((ew>.5)&(xs>P+x0)&(xs<P+x1)).astype(np.uint8);pts=cv2.findNonZero(m);h=cv2.convexHull(pts)
    t=np.zeros((im.shape[0]*2,im.shape[1]*2),np.uint8);cv2.fillPoly(t,[h*2+0],255);sock=np.maximum(sock,cv2.resize(t,(im.shape[1],im.shape[0]),interpolation=cv2.INTER_AREA)/255.);EY.append(cv2.boundingRect(h))
maskfill=np.zeros_like(yel) # ink inside the mask comes from the outline
hjf=np.maximum(yel,sock)
inkJ=dil(hjf,37);inkW=dil(crm,37)
inkAll=al.astype(np.float32)
dy=ndimage.distance_transform_edt(hjf<.5);dc=ndimage.distance_transform_edt(crm<.5)
inkJ=np.maximum(inkJ,al*(dy<dc)).astype(np.float32);inkW=np.maximum(inkW,al*(dc<=dy)).astype(np.float32)
PUP_R=((P+1128,P+290),(P+1278,P+269.5));PUP_L=((P+1075,P+278.5),(P+1229,P+282.5))
def eyes(look,open_=1.,shape=None):
    """look 0=left 1=right(original); returns white coverage and pupil coverage"""
    w=sock.copy();pu=np.zeros_like(yel)
    for a,b2 in zip(PUP_L,PUP_R):
        t=np.zeros(yel.shape,np.uint8);x=a[0]+(b2[0]-a[0])*look;y=a[1]+(b2[1]-a[1])*look
        cv2.circle(t,(int(x*16),int(y*16)),int(14.8*16),255,-1,cv2.LINE_AA,4);pu=np.maximum(pu,t/255.)
    if open_<1:
        for (x,y,ww,hh) in EY:
            c=int(y+hh*(1-open_)*.98);w[y-3:c,x-3:x+ww+3]=0
    return w.astype(np.float32),np.minimum(pu,w).astype(np.float32)
from shapely.geometry import *
from shapely.ops import unary_union
from shapely import affinity as AF
def ras(g,s=4):
    t=np.zeros(yel.shape,np.uint8)
    for p in (g.geoms if hasattr(g,'geoms') else [g]):
        cv2.fillPoly(t,[np.round(np.array(r.coords)*16).astype(np.int32) for r in [p.exterior,*p.interiors]],255,cv2.LINE_AA,4)
    return (t/255.).astype(np.float32)
# J drawn as a grappling hook in the logo's own proportions
sh=Polygon([(896,120),(984,112),(990,310),(894,310)])
c=(838,306);ring=Point(c).buffer(152,64).difference(Point(828,296).buffer(66,64)).intersection(box(600,300,1000,600))
barb=Polygon([(688,316),(764,316),(780,250),(732,172),(652,286),(688,298)])
eye=Point(938,96).buffer(60,48).difference(Point(938,96).buffer(25,48))
g=unary_union([sh,ring,barb]).buffer(9).buffer(-18).buffer(9).difference(Point(938,96).buffer(25)).union(eye)
g=AF.translate(g,P,P);body=ras(g)
noJ=np.where(nl==lab[P+300,P+930],0,yel)
near=ndimage.distance_transform_edt(body<.5)
k=np.maximum(dil(np.maximum(noJ,sock),37),dil(body,34));k=np.maximum(k,inkW)
holes=ndimage.binary_fill_holes(k>.5)&~(k>.5);l2,n2=ndimage.label(holes)
for q in range(1,n2+1):
    if (l2==q).sum()<9000:k[l2==q]=1
noJ=noJ*(1-dil(body,13))
hk=dict(body=body,ink=k,y=noJ)
k=np.maximum(hk['ink'],ras(AF.translate(Polygon([(770,205),(900,205),(900,340),(770,340)]).buffer(14),P,P)));kJ=np.maximum(dil(np.maximum(noJ,sock),37),dil(body,34));kJ=np.maximum(kJ,k*(dy<dc))
kW=np.maximum(inkW*(k>.02),0);miss=np.clip(k-np.maximum(kJ,kW),0,1);kW=np.maximum(kW,miss*(dc<=dy));kJ=np.maximum(kJ,miss*(dy<dc))
l3,n3=ndimage.label(kJ>.02);z3=ndimage.sum(np.ones_like(l3),l3,range(1,n3+1));kJ=np.where(l3==1+int(np.argmax(z3)),kJ,0).astype(np.float32);l3,n3=ndimage.label(kW>.02);z3=ndimage.sum(np.ones_like(l3),l3,range(1,n3+1));kW=np.where(l3==1+int(np.argmax(z3)),kW,0).astype(np.float32)
F=.48;h0,w0=yel.shape
def comp(layers):
    o=np.zeros((h0,w0,3),np.float32);A=np.zeros((h0,w0),np.float32)
    for c,a in layers:
        a3=a[...,None].astype(np.float32);o=o*(1-a3)+c*a3;A=A*(1-a)+a
    return o.astype(np.float32),A.astype(np.float32)
flat=np.ones_like(yel)
parts={}
parts['WayBack']=comp([(PL,ext(kW)),(INK,kW)])
parts['JackBack']=comp([(PL,ext(kJ)),(INK,kJ)])
parts['Way']=comp([(shade(crm,C,Cd),crm)])
parts['Jack']=comp([(shade(noJ,Yy,Yd),noJ)])
parts['Hook']=comp([(shade(body,RED,RD),body)])
fi=dil(body,30);fi=np.where(ras(Point(938+P,96+P).buffer(26))>.5,1,fi)
parts['Claw']=comp([(INK,fi),(shade(body,RED,RD),body)])
for n,(x0,x1) in zip(('EyeL','EyeR'),((1040,1180),(1195,1310))):
    m=np.where((xs>P+x0)&(xs<P+x1),sock,0);parts[n]=comp([(shade(m,C,Cd,-5,-3),m)])
t=np.zeros(yel.shape,np.uint8);cv2.circle(t,(400*16,400*16),int(14.8*16),255,-1,cv2.LINE_AA,4);parts['Pupil']=comp([(INK,t/255.)])
sheet=np.zeros((1024,2048,4),np.float32);X=Yp=4;row=0;T={}
order=['JackBack','Jack','WayBack','Way','Hook','Claw','EyeL','EyeR','Pupil']
for n in order:
    o,a=parts[n];yy,xx=np.where(a>.004);x0,x1,y0,y1=xx.min()-2,xx.max()+3,yy.min()-2,yy.max()+3
    w=int(np.ceil((x1-x0)*F));h=int(np.ceil((y1-y0)*F))
    x1=x0+w/F;y1=y0+h/F
    M=np.float32([[F,0,-x0*F+.0],[0,F,-y0*F]])
    big=np.dstack([o,a])[y0:int(np.ceil(y1)),x0:int(np.ceil(x1))]
    s=cv2.resize(big,(w,h),interpolation=cv2.INTER_AREA)
    if X+w+4>2048:X=4;Yp+=row+4;row=0
    sheet[Yp:Yp+h,X:X+w]=s;T[n]=dict(cut=[X,Yp,w,h],box=[float(x0-P),float(y0-P),float(w/F),float(h/F)]);X+=w+4;row=max(row,h)
Yp+=row+6
# rope: 2040 px strip
rp=np.zeros((30*4,2040*4,4),np.float32);rp[2*4:28*4]=[*INK,1];rp[8*4:22*4]=[*C,1]
q=np.zeros(rp.shape[:2],np.uint8)
for i in range(-1,2040//17+2):cv2.line(q,((i*17+5)*4,21*4),((i*17+13)*4,9*4),255,12,cv2.LINE_AA)
q=(q/255.*((np.arange(120)>=32)&(np.arange(120)<88))[:,None])[...,None];rp=rp*(1-q)+np.array([91,154,201,1],np.float32)*q
rp=cv2.resize(rp,(2040,30),interpolation=cv2.INTER_AREA);sheet[Yp:Yp+30,4:2044]=rp;T['Rope']=dict(cut=[4,Yp,2040,30],box=[0,0,2040,30])
sheet=sheet[:(Yp+30+4+3)//4*4];print(sheet.shape,json.dumps(T))
a=sheet[...,3:];rgb=sheet[...,:3]/np.maximum(a,1e-3)
# bleed colour under transparent edges
u=np.dstack([rgb,a*255]).clip(0,255).astype(np.uint8);m=(a[...,0]<.02).astype(np.uint8)
_,lb=cv2.distanceTransformWithLabels(m,cv2.DIST_L2,3,labelType=cv2.DIST_LABEL_PIXEL)
yx=np.argwhere(m==0);lut=np.zeros((lb.max()+1,3),np.uint8);lut[lb[m==0]]=u[m==0][:,:3];u[...,:3]=np.where(m[...,None]>0,lut[lb],u[...,:3])
cv2.imwrite(os.path.join(OUT,'Masthead.png'),u)
# static logo for the shared lettering sheet
o,al2=comp([(PL,ext(k)),(INK,k),(shade(crm,C,Cd),crm),(shade(noJ,Yy,Yd),noJ),(shade(body,RED,RD),body)])
s,p=eyes(1.);
for c,a2 in((shade(s,C,Cd,-5,-3),s),(INK,p)):o=o*(1-a2[...,None])+c*a2[...,None]
o=np.dstack([o,al2]);yy,xx=np.where(al2>.01);o=o[yy.min():yy.max()+1,xx.min():xx.max()+1]
s=cv2.resize(o,(1000,round(o.shape[0]*1000/o.shape[1])),interpolation=cv2.INTER_AREA);cell=np.zeros((666,1008,4),np.float32);t=(666-s.shape[0])//2;cell[t:t+s.shape[0],4:1004]=s
a=cell[...,3:];rgb=np.where(a>.01,cell[...,:3]/np.maximum(a,.01),INK)
f=os.path.join(OUT,'Lettering.png');page=cv2.imread(f,-1);top=page.shape[0]-822-666   # the cell HijackHighway of the sheet
page[top:top+666,8:1016]=np.dstack([rgb,a*255]).clip(0,255).astype(np.uint8);cv2.imwrite(f,page)
