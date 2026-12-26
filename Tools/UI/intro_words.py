# The three sound words of the opening, in the print style of the title: LuckiestGuy letters that grow and lean, one ink
# contour, a flat shade on the lower half.   python Tools/UI/intro_words.py Assets/Resources/UI/IntroWords.png [preview.png]
import sys, numpy as np, cv2
from PIL import Image, ImageDraw, ImageFont
S=3
INK=(27,31,69); GOLD=(255,200,32); AMBER=(245,150,30); RED=(240,80,58); DEEP=(190,42,48); CREAM=(255,240,212); FOLD=(232,206,170); BLUE=(74,170,240); NAVY=(38,96,190)
FONT='Assets/Art/UI/Luckiest_Guy/LuckiestGuy-Regular.ttf'     # run from the project folder
W,H=1024,512
def letters(text,box,face,shade,sizes,lean=-8,arc=0,ink=13,spikes=0,seed=1,pair=None):
    x0,y0,w,h=[v*S for v in box]; layer=np.zeros((H*S,W*S),np.uint8); alt=layer.copy(); x=0; parts=[]
    for i,ch in enumerate(text):
        f=ImageFont.truetype(FONT,int(sizes[i]*S)); l,t,r,b=f.getbbox(ch); parts.append((f,ch,l,t,r,b))
    total=sum((p[4]-p[2])*.97 for p in parts); k=min(1,(w-60*S)/total); x=x0+(w-total*k)/2
    for i,(f,ch,l,t,r,b) in enumerate(parts):
        f=ImageFont.truetype(FONT,int(sizes[i]*S*k)); l,t,r,b=f.getbbox(ch)
        g=Image.new('L',(r-l+80*S,b-t+80*S),0); ImageDraw.Draw(g).text((40*S-l,40*S-t),ch,font=f,fill=255)
        g=g.rotate(lean*-.35+((i%2)*2-1)*2.4,resample=Image.BICUBIC); g=np.asarray(g)
        cy=y0+h/2+arc*S*((i/(max(1,len(text)-1))-.5)**2*4-.5)+(i%2*2-1)*4*S
        px,py=int(x-40*S),int(cy-(b-t)/2-40*S); hh,ww=g.shape
        ys,xs=max(0,py),max(0,px); ye,xe=min(H*S,py+hh),min(W*S,px+ww)
        tgt=alt if pair and i%2 else layer
        tgt[ys:ye,xs:xe]=np.maximum(tgt[ys:ye,xs:xe],g[ys-py:ye-py,xs-px:xe-px]); x+=(r-l)*.97
    sh=np.float32([[1,-.12,.12*(y0+h/2)],[0,1,0]])
    layer=cv2.warpAffine(layer,sh,(W*S,H*S)); alt=cv2.warpAffine(alt,sh,(W*S,H*S)); both=np.maximum(layer,alt)
    out=np.zeros((H*S,W*S,4),np.uint8)
    def disc(r): return cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*int(r*S)+1,)*2)
    base=cv2.dilate(both,disc(ink)); base=np.maximum(base,np.roll(np.roll(base,int(9*S),0),int(5*S),1))
    if spikes:
        rng=np.random.default_rng(seed); ys,xs=np.nonzero(base); cx,cy=(xs.min()+xs.max())/2,(ys.min()+ys.max())/2; a,b=(xs.max()-xs.min())/2,(ys.max()-ys.min())/2
        pts=[]
        for j in range(spikes*2):
            t=2*np.pi*j/(spikes*2); r=(1.13+.10*rng.random()) if j%2==0 else (.93+.05*rng.random())
            pts.append((cx+a*r*np.cos(t)*1.03,cy+b*r*np.sin(t)*1.18))
        star=np.zeros_like(base); cv2.fillPoly(star,[np.int32(pts)],255); base_star=cv2.dilate(star,disc(6))
        out[base_star>127]=(*INK,255); out[star>127]=(*CREAM,255)
    out[base>127]=(*INK,255)
    for m,(c,d) in ((layer,(face,shade)),(alt,pair or (face,shade))):
        on=m>127
        if not on.any(): continue
        ys=np.nonzero(on.any(1))[0]; mid=ys.min()+(ys.max()-ys.min())*.60
        yy=np.arange(H*S)[:,None]; xx=np.arange(W*S)[None,:]; low=on&(yy>mid+9*S*np.sin(xx/(23*S)))
        out[on]=(*c,255); out[low]=(*d,255)
        hi=on&~(cv2.erode(np.roll(np.roll(m,int(5*S),0),int(4*S),1),disc(1))>127)&(yy<mid-6*S); out[hi]=(255,250,232,255)
    return out
def over(a,b):
    al=b[...,3:4]/255.; a[...,:3]=a[...,:3]*(1-al)+b[...,:3]*al; a[...,3]=np.maximum(a[...,3],b[...,3]); return a
if __name__=='__main__':
    sheet=np.zeros((H*S,W*S,4),np.float32)
    over(sheet,letters('RIIIING!',(8,8,560,200),GOLD,AMBER,[150,128,120,126,136,148,160,176],arc=-14))
    over(sheet,letters('WEE-OO!',(8,220,600,200),RED,DEEP,[172,150,150,110,158,176,176],arc=12,pair=(BLUE,NAVY)))
    over(sheet,letters('HOP!',(620,60,396,300),CREAM,GOLD,[178,170,170,190],arc=-20,ink=14))
    rgb=sheet[...,:3]; m=(sheet[...,3]>0).astype(np.uint8)
    # empty pixels keep the ink colour, so filtering finds no light rim
    small=cv2.resize(np.dstack([rgb*m[...,None],m*255.]),(W,H),interpolation=cv2.INTER_AREA)
    al=small[...,3]; col=small[...,:3]/np.maximum(al/255.,1e-3)[...,None]; col=np.where((al>0)[...,None],col,np.array(INK,np.float32))
    out=np.dstack([np.clip(col,0,255),al]).astype(np.uint8)
    Image.fromarray(out).save(sys.argv[1],optimize=True)
    ys,xs=np.nonzero(al>8)
    for n,(x,y,w,h) in {'Ring':(0,0,610,214),'Siren':(0,214,622,212),'Hop':(610,20,414,380)}.items():
        s=al[y:y+h,x:x+w]>8; yy,xx=np.nonzero(s); print(n,(x+xx.min()-1,y+yy.min()-1,xx.max()-xx.min()+3,yy.max()-yy.min()+3),'top-left px')
    if len(sys.argv)>2:
        bg=Image.new('RGBA',(W,H),(110,140,170,255)); bg.alpha_composite(Image.fromarray(out)); bg.convert('RGB').save(sys.argv[2],quality=90)
