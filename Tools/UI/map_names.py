# The eight map names as hand-built letterings, one look per map.   python Tools/UI/map_names.py [preview.jpg]   (from the project folder)
#   Resources/UI/MapNames.png   2 x 4 cells of 640 x 300 in theme order. Used by the lobby, the MAP page and the strip of a new map.
# Letters are set as a mask, bent into a shape between two curves, then get face, bevel, depth and ink line; the ornament sits behind them.
import sys, math, numpy as np, cv2
from PIL import Image, ImageDraw, ImageFont
W,H,S=640,300,3; w,h=W*S,H*S
INK=(13,16,34); CREAM=(255,243,220); WHITE=(255,255,255)
LUCKY='Assets/Art/UI/Luckiest_Guy/LuckiestGuy-Regular.ttf'; BARLOW='Assets/Resources/HighwayUI/BarlowCondensed-ExtraBoldItalic.ttf'
Y,X=np.mgrid[:h,:w].astype(np.float32); X/=S; Y/=S
hexa=lambda c: tuple(int(c[i:i+2],16) for i in (1,3,5))
def ell(r): r=max(1,int(round(r*S))); return cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*r+1,2*r+1))
grow=lambda m,r: cv2.dilate(m,ell(r)); thin=lambda m,r: cv2.erode(m,ell(r)); soft=lambda m,r: cv2.GaussianBlur(m,(0,0),r*S)
def move(m,x,y): return cv2.warpAffine(m,np.float32([[1,0,x*S],[0,1,y*S]]),(w,h))

def line(text,font,x0,x1,top,bot,slant=0.,jitter=0.,gap=0.,seed=1):
    """Text between the curves top(t) and bot(t), t from -1 to 1. Returns the mask and v, 0 at the top of the letters and 1 at their foot."""
    rng=np.random.default_rng(seed); f=ImageFont.truetype(font,420); tall=f.getbbox('H'); x=60.; bits=[]
    for k,c in enumerate(text): bits.append((c,x,rng.uniform(-1,1)*jitter)); x+=f.getlength(c)+gap*420
    m=Image.new('L',(int(x)+60,520))
    for c,a,j in bits:
        one=Image.new('L',m.size); ImageDraw.Draw(one).text((a,50-tall[1]),c,font=f,fill=255)
        if j: one=one.rotate(j*5,resample=Image.BICUBIC,center=(a+f.getlength(c)/2,50+(tall[3]-tall[1])/2))
        m=Image.fromarray(np.maximum(np.asarray(m),np.asarray(one)))
    a=np.asarray(m); cols=np.nonzero(a.max(0)>40)[0]; l,r=cols[0],cols[-1]+1; high=tall[3]-tall[1]
    t=(X-x0+(Y-150)*slant)/(x1-x0); tt=np.clip(t*2-1,-1,1); up,low=top(tt),bot(tt); v=(Y-up)/(low-up)
    g=cv2.remap(a,(l+t*(r-l)).astype(np.float32),(50+v*high).astype(np.float32),cv2.INTER_LINEAR,borderValue=0)
    return np.where((v>-.12)&(v<1.12),g,0).astype(np.uint8),v

class Art:
    def __init__(s): s.c=np.zeros((h,w,3),np.float32); s.a=np.zeros((h,w),np.float32)
    def lay(s,mask,color):                       # color: one colour or a picture
        m=mask.astype(np.float32)/255; col=np.asarray(color,np.float32); col=np.broadcast_to(col,(h,w,3)) if col.ndim==1 else col
        out=m+s.a*(1-m); s.c=np.where(out[...,None]>0,(col*m[...,None]+s.c*(s.a*(1-m))[...,None])/np.maximum(out,1e-4)[...,None],0); s.a=out
    def solid(s): return (s.a*255).astype(np.uint8)
def shape(draw):
    i=Image.new('L',(w,h)); draw(ImageDraw.Draw(i)); return np.asarray(i)
def poly(*sets):
    def d(p):
        for q in sets: p.polygon([(x*S,y*S) for x,y in q],fill=255)
    return shape(d)
disc=lambda x,y,r: np.where(np.hypot(X-x,Y-y)<=r,255,0).astype(np.uint8)
def ramp(v,*stops):
    p=[a for a,_ in stops]; c=np.array([hexa(b) for _,b in stops],np.float32); return np.dstack([np.interp(v,p,c[:,k]) for k in range(3)])
def inked(art,mask,color,r=4): art.lay(grow(mask,r),INK); art.lay(mask,color)

def letters(art,mask,face,depth,dx,dy,edge=3.5,rim=6.5,shine=.55):
    """Depth towards dx, dy in units, an ink line between face and depth and a thicker one around it all."""
    body=mask.copy(); n=int(max(abs(dx),abs(dy))*S/2)
    for k in range(1,n+1): body=np.maximum(body,move(mask,dx*k/n,dy*k/n))
    body=grow(body,edge); art.lay(grow(body,rim),INK); art.lay(body,depth)
    side=np.clip((Y-150)/300+.5,0,1)[...,None]; art.lay(body,np.asarray(depth,np.float32)*(1.12-.3*side))
    art.lay(grow(mask,edge*.9),INK); art.lay(mask,face)
    light=np.minimum(mask,255-move(mask,1.2,4.)); art.lay((light*shine).astype(np.uint8),WHITE)
arch=lambda mid,end: (lambda t: end+(mid-end)*(1-t*t))      # y at the middle and at both ends

def downtown():
    a=Art(); rays=[[(320+math.cos(t)*k,150+math.sin(t)*k) for t,k in ((q-.09,0),(q-.085,300),(q+.085,300),(q+.09,0))] for q in np.arange(16)*math.pi/8]
    sun=np.minimum(poly(*rays),np.where((((X-320)/286)**2+((Y-138)/134)**2)<1,255,0).astype(np.uint8)); core=disc(320,122,92)
    blocks=[(70,96,66),(128,60,52),(176,92,44),(420,92,44),(460,52,58),(514,88,62)]
    city=poly(*[[(x,y),(x+b,y),(x+b,250),(x,250)] for x,y,b in blocks]); a.lay(grow(np.maximum(sun,core),5),INK); a.lay(sun,hexa('#ff9d2e')); inked(a,core,hexa('#ffd447'),4)
    inked(a,city,ramp((Y-50)/200,(0,'#3f9cff'),(1,'#1d55c8')),4)
    win=[[(x+10+c*17,y+14+r*20),(x+19+c*17,y+14+r*20),(x+19+c*17,y+25+r*20),(x+10+c*17,y+25+r*20)] for x,y,b in blocks for c in range(int((b-12)//17)) for r in range(3)]; a.lay(poly(*win),hexa('#bfe6ff'))
    m,v=line('DOWNTOWN',LUCKY,34,606,arch(158,176),arch(268,254),jitter=.5,gap=.012,seed=4); letters(a,m,ramp(v,(0,'#ffe45c'),(.5,'#ffc21f'),(.52,'#ffad14'),(1,'#ff7a12')),hexa('#1f4fc0'),0,13)
    m,v=line('SUNNY',LUCKY,150,490,arch(34,58),arch(146,160),jitter=.7,gap=.012,seed=7); letters(a,m,ramp(v,(0,'#ffffff'),(.5,'#fff6d2'),(.52,'#ffe88a'),(1,'#ffd23c')),hexa('#1f4fc0'),0,11); return a

def palm(x,y,k,flip):
    q=lambda p: [(x+a*k*flip,y+b*k) for a,b in p]; out=[q([(-5,120),(8,120),(9,60),(20,4),(12,0),(-2,56)])]
    for ang,l in ((-168,64),(-128,54),(-78,50),(-34,60),(8,66),(44,50)):
        c,s=math.cos(math.radians(ang)),math.sin(math.radians(ang)); pts=[]
        for t in np.linspace(0,1,9): r=t*l; dro=26*t*t; wide=11*math.sin(math.pi*min(1,t*.92+.08)); pts.append((r*c-s*wide,r*s+c*wide+dro))
        for t in np.linspace(1,0,9): r=t*l; dro=26*t*t; wide=8*math.sin(math.pi*min(1,t*.92+.08)); pts.append((r*c+s*wide,r*s-c*wide+dro))
        out.append(q([(16+a,2+b) for a,b in pts]))
    return poly(*out)
def beach():
    a=Art(); sun=disc(320,140,128); bars=np.zeros_like(sun)
    for k,t in enumerate((104,128,150,170,188)): bars[(Y>t)&(Y<t+5+2.2*k)]=255
    a.lay(grow(sun,5),INK); a.lay(sun,ramp((Y-12)/200,(0,'#ffe45c'),(.45,'#ff9a3c'),(1,'#ff4f7b'))); a.lay(np.minimum(sun,bars),hexa('#8a2fa0'))
    inked(a,palm(74,88,1.05,1),hexa('#18a08c'),4); inked(a,palm(566,88,1.05,-1),hexa('#18a08c'),4)
    m,v=line('BEACH',LUCKY,112,528,arch(146,154),arch(252,248),jitter=.5,gap=.015,seed=3); letters(a,m,ramp(v,(0,'#ffb03a'),(.45,'#ff6f4d'),(1,'#f4327f')),hexa('#6a2396'),0,12)
    m,v=line('SUNSET',LUCKY,132,508,arch(34,62),arch(134,146),jitter=.6,gap=.012,seed=5); letters(a,m,ramp(v,(0,'#ffffff'),(.4,'#fff0b0'),(1,'#ffb52e')),hexa('#6a2396'),0,11)
    crest=250+7*np.sin(X/15.)+3*np.sin(X/6.5+1); inside=(X>58)&(X<582); round_=np.clip((np.minimum(X-58,582-X))/26,0,1); low=288-10*(1-round_)
    sea=np.where(inside&(Y>crest)&(Y<low),255,0).astype(np.uint8); a.lay(grow(sea,5),INK); a.lay(sea,ramp((Y-245)/45,(0,'#4fe0e0'),(1,'#1585c4')))
    a.lay(np.where(inside&(Y>crest)&(Y<crest+6)&(Y<low),255,0).astype(np.uint8),WHITE); a.lay(np.where((sea>0)&(np.abs(Y-crest-20)<1.8)&(np.sin(X/21.)>.1),255,0).astype(np.uint8),hexa('#bff6f2')); return a

def neon():
    a=Art(); board=poly([(58,34),(596,18),(582,276),(44,286)]); a.lay(grow(board,7),INK); a.lay(board,ramp((Y-20)/260,(0,'#2b1a62'),(1,'#141034')))
    grid=((np.abs((X+Y*.06)%34-17)<.8)|(np.abs((Y+X*.03)%26-13)<.8)); a.lay(np.where(grid&(thin(board,8)>0),120,0).astype(np.uint8),hexa('#4a35a0'))
    def tube(ring,color,r=3.2):
        for blur,k in ((15,.9),(7,.9)): a.lay(np.minimum((soft(grow(ring,r),blur)*k),255).astype(np.uint8),color)
        a.lay(grow(ring,r),color); a.lay(soft(grow(ring,r*.32),.5),WHITE)
    edge=lambda m: cv2.morphologyEx(m,cv2.MORPH_GRADIENT,np.ones((3,3),np.uint8))
    pink,cyan,gold=hexa('#ff3fa8'),hexa('#27e6ff'),hexa('#ffd23c')
    fr=edge(thin(board,13)); fr[(X>250)&(X<420)&(Y>150)]=0; fr[(X>470)&(Y<90)]=0; tube(fr,gold,2.1)
    m1,v=line('NEON',BARLOW,96,520,arch(50,56),arch(158,162),gap=.05); m2,v2=line('CITY',BARLOW,176,560,arch(172,176),arch(266,264),gap=.06)
    for m,c,d in ((m1,pink,'#7a1767'),(m2,cyan,'#0f4f86')):
        a.lay(move(grow(m,3),0,6),(10,8,28)); a.lay(m,ramp(v if m is m1 else v2,(0,d),(1,'#1d1450'))); tube(edge(m),c)
    bolt=[(548,40),(518,92),(540,92),(526,136),(572,78),(549,78),(566,40)]; tube(edge(poly(bolt)),gold,2.6); return a

def overdrive():
    a=Art(); flag=np.zeros((h,w),np.uint8); wave=30+10*np.sin((X-380)/38); fl=(X>372)&(X<618)&(Y>wave)&(Y<wave+132); flag[fl]=255
    a.lay(grow(flag,5),INK); a.lay(flag,CREAM); a.lay(np.where(fl&((((X-372)//27)+((Y-wave)//26.4))%2==0),255,0).astype(np.uint8),hexa('#1b2038'))
    for y,x0,x1,t,c in ((66,18,240,9,'#ffcf2e'),(92,4,200,12,'#ff7a1f'),(121,30,190,8,'#ffcf2e'),(246,6,300,10,'#ff7a1f'),(270,40,420,8,'#ffcf2e')):
        inked(a,poly([(x0,y+t/2),(x0+40,y-t/2),(x1,y-t/2),(x1,y+t/2)]),hexa(c),4)
    fire=lambda v: ramp(v,(0,'#fff3a0'),(.3,'#ffd21f'),(.62,'#ff8a14'),(1,'#f0281e'))
    m,v=line('FEVER',BARLOW,212,600,lambda t:156-10*t,lambda t:270-14*t,slant=.16,gap=.02); cut=(np.abs(v-.56)<.035)&(X<430-90*v); face=fire(v); letters(a,m,face,hexa('#7c1030'),-9,10); a.lay(np.where(cut,m,0).astype(np.uint8),INK)
    m,v=line('OVERDRIVE',BARLOW,44,584,lambda t:46-14*t,lambda t:152-12*t,slant=.16,gap=.012); cut=(np.abs(v-.56)<.035)&(X<330-90*v); letters(a,m,ramp(v,(0,'#ffffff'),(.48,'#ffe9e0'),(.5,'#ff5a3c'),(1,'#c9142c')),hexa('#5a0c34'),-9,10); a.lay(np.where(cut,m,0).astype(np.uint8),INK); return a

def port():
    a=Art(); wire=poly([(318,0),(324,0),(324,30),(318,30)],[(316,26),(328,30),(570,84),(566,90),(320,38),(76,90),(72,84)]); a.lay(grow(wire,4),INK); a.lay(wire,hexa('#ffb21f'))
    hook=np.maximum(disc(321,24,17),0); inked(a,hook,hexa('#ffb21f'),4); a.lay(disc(321,24,7),INK)
    box=poly([(34,84),(606,84),(606,272),(34,272)]); a.lay(grow(box,7),INK); rib=((X-34)%22)/22; shade=np.where(rib<.45,1.,np.where(rib<.55,.72,.86))[...,None]
    a.lay(box,ramp((Y-84)/188,(0,'#18a8b4'),(1,'#0f7796'))*shade)
    for y0,y1 in ((84,98),(256,272)):
        band=np.where((box>0)&(Y>=y0)&(Y<=y1),255,0).astype(np.uint8); a.lay(band,hexa('#ffc21f')); a.lay(np.where((band>0)&(((X+Y)//15)%2==0),255,0).astype(np.uint8),INK)
    for x in (34,588):
        for y in (84,254): inked(a,poly([(x,y),(x+18,y),(x+18,y+18),(x,y+18)]),hexa('#ff7a2a'),2)
    def stencil(m,x0,x1,n):                      # the bridges of a cut-out letter
        for k in range(n): m[np.abs(X-(x0+(k+.5)*(x1-x0)/n))<1.9]=0
        return m
    m,v=line('INDUSTRIAL',LUCKY,62,578,arch(108,108),arch(166,166),gap=.03); letters(a,m,ramp(v,(0,'#ffffff'),(1,'#ffe7b8')),hexa('#0b3f5c'),4,6,2.6,2.6)
    m,v=line('PORT',LUCKY,150,490,arch(178,178),arch(272,272),gap=.05); m=stencil(m,150,490,4); letters(a,m,ramp(v,(0,'#ffd84a'),(.5,'#ffb01e'),(.52,'#ff981a'),(1,'#ff6a1c')),hexa('#7a2a12'),4,9,3.2,6); return a

def flower(a,x,y,r,turn=0,c='#ffb6d2'):
    pet=np.zeros((h,w),np.uint8)
    for k in range(5): t=turn+k*2*math.pi/5; pet=np.maximum(pet,disc(x+math.cos(t)*r*.62,y+math.sin(t)*r*.62,r*.52))
    a.lay(grow(pet,3),INK); a.lay(pet,hexa(c)); a.lay(disc(x,y,r*.34),hexa('#ff5c93')); a.lay(disc(x,y,r*.14),hexa('#fff2a8'))
def blossom():
    a=Art(); inked(a,disc(320,142,132),ramp((Y-10)/260,(0,'#ff5a50'),(1,'#d81f45')),6)
    br=[[(4,64),(60,58),(150,30),(230,22),(232,30),(154,42),(66,74),(6,78)],[(96,48),(120,14),(128,16),(110,50)],[(636,214),(560,232),(470,262),(400,276),(402,284),(476,274),(566,246),(636,230)],[(548,238),(560,272),(552,276),(536,244)]]
    b=poly(*br); inked(a,b,hexa('#7a4632'),4)
    for x,y,r,t in ((22,60,21,0),(124,18,19,.4),(66,46,17,.9),(182,30,18,.2),(236,26,14,.7),(618,218,21,.3),(560,266,18,.1),(500,268,16,.8),(588,238,15,.5)): flower(a,x,y,r,t)
    m,v=line('STREET',LUCKY,104,536,arch(160,160),arch(262,250),jitter=.5,gap=.015,seed=2); letters(a,m,ramp(v,(0,'#ffd3e4'),(.5,'#ff9cc4'),(.52,'#ff86b6'),(1,'#f7559a')),hexa('#6b1d5e'),0,12)
    m,v=line('BLOSSOM',LUCKY,72,568,arch(42,62),arch(148,152),jitter=.6,gap=.012,seed=9); letters(a,m,ramp(v,(0,'#ffffff'),(.55,'#fff0f5'),(1,'#ffc3da')),hexa('#6b1d5e'),0,11)
    for x,y,t in ((92,196,.3),(66,238,1.2),(566,120,2.),(590,164,.8),(300,284,.2),(48,140,2.4)):
        c,s=math.cos(t),math.sin(t); inked(a,poly([(x+c*p-s*q,y+s*p+c*q) for p,q in ((-10,0),(-3,-6),(9,-4),(6,0),(9,4),(-3,6))]),hexa('#ffb6d2'),2.5)
    return a

def snow():
    a=Art(); peaks=[[(30,262),(150,84),(262,262)],[(170,262),(322,14),(476,262)],[(382,262),(494,78),(612,262)]]
    for k in (0,2,1):
        p=poly(peaks[k]); inked(a,p,ramp((Y-20)/240,(0,'#5b8fe0'),(1,'#2b4fa6')),6); (x0,_),(xm,ym),(x1,_)=peaks[k]
        a.lay(np.where((p>0)&(X>xm+(Y-ym)*.12),70,0).astype(np.uint8),INK); a.lay(np.where((p>0)&(Y<ym+58+13*np.abs(((X-xm)/19+.5)%2-1)),255,0).astype(np.uint8),hexa('#f4fbff'))
        a.lay(np.where((p>0)&(X>xm+(Y-ym)*.12)&(Y<ym+58+13*np.abs(((X-xm)/19+.5)%2-1)),255,0).astype(np.uint8),hexa('#bcd9f5'))
    def cap(m,seed,deep):
        up=m.copy(); lim=deep+3.2*np.sin(X/7.3+seed)+2.2*np.sin(X/3.9+seed*2)
        top=np.zeros((h,w),bool)
        for k in range(1,int((deep+6)*S)): top|=(m>128)&(np.roll(m,k,0)<128)&(k/S<lim)
        c=grow((top*255).astype(np.uint8),1.6); c=np.maximum(c,move(c,0,-3.5)); a.lay(grow(c,2.4),INK); a.lay(c,hexa('#ffffff')); a.lay(np.minimum(c,255-move(c,0,-3.2)),hexa('#b9dcf7'))
    m,v=line('PASS',LUCKY,142,498,arch(158,162),arch(268,262),jitter=.5,gap=.03,seed=3); letters(a,m,ramp(v,(0,'#a8f0ff'),(.45,'#49c0f5'),(1,'#1f73d8')),hexa('#17307c'),0,12); cap(m,2.,13)
    m,v=line('SNOW',LUCKY,122,518,arch(38,56),arch(144,150),jitter=.6,gap=.02,seed=6); letters(a,m,ramp(v,(0,'#e8fbff'),(.5,'#a5e4ff'),(1,'#5cb8f2')),hexa('#17307c'),0,11); cap(m,.6,14)
    for x,y,r in ((70,60,6),(98,120,4),(46,170,5),(560,48,5),(590,112,6),(548,170,4),(230,30,4),(420,26,5)): inked(a,disc(x,y,r),WHITE,2.5)
    return a

def canyon():
    a=Art(); mesa=[[(20,262),(44,120),(66,112),(70,74),(168,66),(178,110),(204,116),(226,262)],[(410,262),(436,132),(456,124),(462,56),(566,64),(572,122),(598,130),(622,262)],[(214,262),(248,92),(276,84),(374,84),(396,96),(428,262)]]
    strata=lambda c1,c2,c3: np.where(((Y+5*np.sin(X/37.))%34<9)[...,None],np.array(hexa(c3),np.float32),np.where(((Y+5*np.sin(X/37.))%68<34)[...,None],np.array(hexa(c1),np.float32),np.array(hexa(c2),np.float32)))
    inked(a,poly(mesa[2]),strata('#c8562f','#b64527','#e9a25c'),6)
    for k in (0,1): inked(a,poly(mesa[k]),strata('#e2703a','#cf5830','#ffc27a'),6)
    def cactus(x,y,k): return np.maximum.reduce([shape(lambda d,q=q: d.line([(px*S,py*S) for px,py in q],fill=255,width=int(15*k*S),joint='curve')) for q in ([(x,y),(x,y-86*k)],[(x,y-30*k),(x-26*k,y-34*k),(x-26*k,y-62*k)],[(x,y-20*k),(x+25*k,y-26*k),(x+25*k,y-48*k)])]+[disc(px,py,7.5*k) for px,py in ((x,y-86*k),(x-26*k,y-62*k),(x+25*k,y-48*k),(x-26*k,y-34*k),(x+25*k,y-26*k))])
    def rock(m,v,c1,c2,c3,seed):
        band=(v+.045*np.sin(X/24.+seed)+.02*np.sin(X/7.+seed)); f=ramp(band,(0,c1),(.3,c1),(.31,c2),(.42,c2),(.43,c1),(.62,c3),(.63,c2),(.7,c2),(.71,c3),(1,c3)); return f
    m,v=line('CANYON',LUCKY,62,578,arch(156,160),arch(266,258),jitter=.7,gap=.012,seed=8); letters(a,m,rock(m,v,'#ffb545','#ffe0a0','#ee5a24',1.),hexa('#6e1526'),0,13)
    m,v=line('RED',LUCKY,196,444,arch(38,50),arch(146,150),jitter=.7,gap=.03,seed=5); letters(a,m,rock(m,v,'#ff6a4a','#ffb08a','#cf1f2c',2.),hexa('#6e1526'),0,11)
    inked(a,cactus(46,268,.78),ramp((Y-190)/90,(0,'#4fbf5a'),(1,'#1f8a4c')),4); inked(a,cactus(600,276,.6),ramp((Y-210)/70,(0,'#4fbf5a'),(1,'#1f8a4c')),4); return a

def small(a):                                    # colour of empty pixels stays ink, so filtering finds no light rim
    f=lambda q: cv2.resize(q,(W,H),interpolation=cv2.INTER_AREA); A=f(a.a); C=f(a.c*a.a[...,None])/np.maximum(A,1e-3)[...,None]
    return Image.fromarray(np.dstack([np.where(A[...,None]>.004,C,np.array(INK)).clip(0,255),A*255]).round().astype(np.uint8))
if __name__=='__main__':
    from concurrent.futures import ThreadPoolExecutor
    with ThreadPoolExecutor(4) as pool: cells=[x.result() for x in [pool.submit(lambda f=f: small(f())) for f in (downtown,beach,neon,overdrive,port,blossom,snow,canyon)]]
    sheet=Image.new('RGBA',(W*2,H*4),(*INK,0))
    for k,c in enumerate(cells): sheet.paste(c,(k%2*W,k//2*H))
    sheet.save('Assets/Resources/UI/MapNames.png',optimize=True)
    if len(sys.argv)>1: p=Image.new('RGBA',sheet.size,(126,170,196,255)); p.alpha_composite(sheet); p.convert('RGB').save(sys.argv[1],quality=90)
