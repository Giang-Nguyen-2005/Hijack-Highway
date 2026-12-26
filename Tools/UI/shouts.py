# The big announcements of a run, in the print style of the cut-in strips.   python Tools/UI/shouts.py [preview.jpg]   (from the project folder)
#   Resources/UI/Places.png   3 x 3 pictures of 424 x 320: the eight maps in theme order, then the cash truck. Also used by the map screen.
#   Resources/UI/Titles.png   2 x 8 name plates of 512 x 170 for the strips; plate 8 is the first, 0 to 7 are the map names of map_names.py
#   Resources/UI/Cars.png     4 x 6 stickers of 320 x 220: the first eight cars of CarHunt.Cars, then the firework truck, the snow truck,
#                             a free place, the helicopter and the other thief, from 16 on the cars of the maps (Tools/Blender/car_icons.py draws them)
#   Resources/UI/Words.png    burst words, warning sign, arrow and the plate behind a coach line; rectangles are printed for CoachView
# The pictures in Tools/UI/Places are shots of the game's own streets and a toon render of Resources/EventTrucks/DollarVault.
import sys, os, numpy as np, cv2
from PIL import Image, ImageDraw, ImageFont, ImageEnhance
sys.path.insert(0, os.path.dirname(__file__))
import intro_words as iw
S=3; INK=(13,16,34); CREAM=(255,241,216); GOLD=(255,204,38); RED=(240,66,52)
FONT='Assets/Resources/HighwayUI/BarlowCondensed-ExtraBoldItalic.ttf'
def poly(d,p,c): d.polygon([(x*S,y*S) for x,y in p],fill=c)
def down(i,w,h):                                  # colour of empty pixels stays ink, so filtering finds no light rim
    a=np.asarray(i.convert('RGBA'),np.float32); al=a[...,3:]/255; f=lambda v:cv2.resize(v,(w,h),interpolation=cv2.INTER_AREA)
    A=f(al); A=A[...,None] if A.ndim==2 else A; C=f(a[...,:3]*al)/np.maximum(A,1e-3); C=np.where(A>0,C,np.array(INK,np.float32))
    return Image.fromarray(np.dstack([C.clip(0,255),A*255]).round().astype(np.uint8))

# ---- pictures
PW,PH=424,320
def place(k):
    i=Image.new('RGBA',(PW*S,PH*S)); d=ImageDraw.Draw(i); sl=26
    def frame(m): return [(sl+m*1.05,8+m),(PW-6-m*.95,8+m),(PW-sl-m*1.05,PH-8-m),(6+m*.95,PH-8-m)]
    poly(d,[(x+5,y+6) for x,y in frame(0)],INK); poly(d,frame(0),INK); poly(d,frame(5),CREAM); poly(d,frame(12),INK)
    im=Image.open(f'Tools/UI/Places/{k}.jpg').convert('RGB'); im=ImageEnhance.Contrast(ImageEnhance.Color(im).enhance(1.2)).enhance(1.08)
    im=im.resize((PW*S,int(PW*S*im.height/im.width)),Image.LANCZOS); im=im.crop((0,0,PW*S,PH*S)) if im.height>=PH*S else im.resize((PW*S,PH*S))
    m=Image.new('L',i.size); poly(ImageDraw.Draw(m),frame(16),255); i.paste(im,(0,0),m); return down(i,PW,PH)
def truck():
    t=Image.open('Tools/UI/Places/truck.png').convert('RGBA'); t=t.crop(t.getbbox()); k=min((PW-8)/t.width,(PH-8)/t.height)
    t=down(t,int(t.width*k),int(t.height*k)); i=Image.new('RGBA',(PW,PH),(*INK,0)); i.paste(t,((PW-t.width)//2,(PH-t.height)//2)); return i
places=Image.new('RGBA',(PW*3,PH*3),(*INK,0))
for k in range(8): places.paste(place(k),(k%3*PW,k//3*PH))
places.paste(truck(),(2*PW,2*PH))

# ---- cars, as stickers with a cream border, so that a dark car also stands out and a black tint gives its silhouette
CW,CH=320,220
def car(k):
    c=Image.open(f'Tools/UI/Cars/{k}.png').convert('RGBA'); c=c.crop(c.getbbox()); z=min((CW*2-44)/c.width,(CH*2-44)/c.height)
    c=c.resize((int(c.width*z),int(c.height*z)),Image.LANCZOS); big=Image.new('RGBA',(CW*2,CH*2)); big.paste(c,(CW-c.width//2,CH-c.height//2))
    a=np.asarray(big.split()[3]); ring=lambda r: cv2.GaussianBlur(cv2.dilate(a,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*r+1,2*r+1))),(5,5),0)
    o=Image.new('RGBA',big.size,(*INK,0)); o.paste(Image.new('RGBA',big.size,(*INK,255)),(0,0),Image.fromarray(ring(19)))
    o.paste(Image.new('RGBA',big.size,(*CREAM,255)),(0,0),Image.fromarray(ring(13))); o.alpha_composite(big); return down(o,CW,CH)
cars=Image.new('RGBA',(CW*4,CH*6),(*INK,0))
for k in range(24):
    if os.path.exists(f'Tools/UI/Cars/{k}.png'): cars.paste(car(k),(k%4*CW,k//4*CH))

# ---- name plates
TW,TH=512,170
def title(text,sub,tint,seed):
    rng=np.random.default_rng(seed); i=Image.new('RGBA',(TW*S,TH*S)); d=ImageDraw.Draw(i)
    top=[(0,26),(34,14),(TW-46,2),(TW-62,40),(TW-4,58),(TW-54,82),(TW-34,118),(28,130),(4,122),(24,84)]
    poly(d,top,INK); d.line([(34*S,15*S),((TW-48)*S,3*S)],fill=CREAM,width=2*S)
    size=[108*S*(1+.075*(1 if j%2 else -1)*(rng.random()*.5+.5)) for j in range(len(text))]; gl=[]
    for ch,z in zip(text,size): f=ImageFont.truetype(FONT,int(z)); gl.append((ch,f,f.getlength(ch)*(.62 if ch==' ' else 1)))
    room=(TW-140)*S; k=min(1,room/sum(g[2] for g in gl)); hk=max(k,.72)                 # long names get narrower before they get lower
    m=Image.new('L',(int(sum(g[2] for g in gl))+80*S,150*S)); md=ImageDraw.Draw(m); x=30*S
    for ch,f,w in gl:
        l,t,r,b=f.getbbox('H'); md.text((x,75*S-(t+b)/2+(rng.random()-.5)*5*S),ch,font=f,fill=255); x+=w
    m=m.transform(m.size,Image.AFFINE,(1,-.14,.14*75*S,0,1,0),Image.BICUBIC).resize((int(m.width*k),int(m.height*hk)),Image.LANCZOS)
    m=m.rotate(1.3,resample=Image.BICUBIC); a=np.asarray(m)>110; h,w=a.shape; ys=np.nonzero(a.any(1))[0]; y0,y1=ys[0],ys[-1]; yy,xx=np.mgrid[:h,:w]
    v=(yy-y0-(w/2-xx)*.023)/(y1-y0); p=6*S
    dots=np.hypot((xx+(yy//p%2)*p/2)%p-p/2,yy%p-p/2)<p*.62*np.clip((v-.36)/.34,0,1)                                  # cream melts into gold in dots
    col=np.where((dots|(v>.7))[...,None],np.array(GOLD),np.array(CREAM)); col[(np.abs(v-.40)<.012)|(np.abs(v-.47)<.008)]=INK
    g=Image.fromarray(np.dstack([col,a*255]).astype(np.uint8),'RGBA'); i.alpha_composite(g,(int((TW/2-8)*S-w/2),int(68*S-h/2)))
    f=ImageFont.truetype(FONT,31*S); full='//  '+sub+'  //'; w=f.getlength(full)/S; x=54
    q=[(x+12,124),(x+w+44,117),(x+w+32,160),(x,166)]; poly(d,[(a+(-4 if a<x+40 else 5),b+(-4 if b<140 else 4)) for a,b in q],INK); poly(d,q,tint)
    t=Image.new('RGBA',i.size); ImageDraw.Draw(t).text((x*S+22*S,141*S),full,font=f,fill=CREAM,anchor='lm',stroke_width=4*S,stroke_fill=INK)
    i.alpha_composite(t.rotate(1,resample=Image.BICUBIC,center=(x*S,141*S))); return down(i,TW,TH)
BLUE,GREEN,PURPLE,TEAL=(38,120,250),(30,150,108),(130,66,226),(24,160,196)
plates=[('CASH TRUCK','JUMP ON IT',GREEN),('CASH STOLEN','NICE HEIST',GREEN),('NEW CAR','IT IS YOURS',PURPLE),
    ('SUPERCARS','STEAL ONE',RED),('POLICE BLOCK','FIND THE GAP',BLUE),('GUNSHIP','LEAD IT TO THE POLICE',RED),('RIVAL THIEF','CATCH UP WITH HIM',PURPLE),
    ('FIREWORK TRUCK','JUMP ON IT',PURPLE),('SNOW TRUCK','JUMP ON IT',TEAL),('ARMY TRUCK','JUMP ON IT',RED),
    ('STOLEN!','NICE HEIST',GREEN),('GOT THROUGH','NICE DRIVING',GREEN),('GUNSHIP GONE','NICE TRICK',GREEN),('RACE WON','HE IS OUT',GREEN)]
titles=Image.new('RGBA',(TW*2,TH*8),(*INK,0))
for k,(t,s,c) in enumerate(plates): titles.paste(title(t,s,c,k+11),(k%2*TW,k//2*TH))

# ---- words, sign, arrow, plate
W,H=1024,512; iw.W,iw.H=W,H; sheet=np.zeros((H*S,W*S,4),np.float32)
G,A,R,D=iw.GOLD,iw.AMBER,iw.RED,iw.DEEP
iw.over(sheet,iw.letters('JUMP!',(30,30,400,170),G,A,[128,118,122,128,146],arc=-10,ink=10,spikes=17,seed=4))
iw.over(sheet,iw.letters('TAP!',(478,30,300,170),G,A,[128,122,122,146],arc=-10,ink=10,spikes=15,seed=8))
iw.over(sheet,iw.letters('GOT AWAY!',(10,262,520,120),R,D,[112,104,104,50,104,104,104,108,124],arc=10,ink=11))
i=Image.new('RGBA',(W*S,H*S)); d=ImageDraw.Draw(i)
def blob(c,p,r): d.line([(x*S,y*S) for x,y in p+p[:2]],fill=c,width=int(2*r*S),joint='curve'); poly(d,p,c)
tri=[(908,34),(988,170),(828,170)]; blob(INK,tri,18); blob(CREAM,tri,10); blob((240,50,44),tri,3)
poly(d,[(896,64),(920,64),(914,122),(902,122)],CREAM); d.ellipse([896*S,130*S,920*S,154*S],fill=CREAM)
arr=[(884,250),(936,250),(936,318),(976,318),(910,392),(844,318),(884,318)]; blob(INK,arr,12); poly(d,arr,GOLD); poly(d,[(910,392),(844,318),(884,318),(884,250),(896,250),(896,330),(872,330)],(245,158,30))
x,y,w,h=10,410,360,92; k=16                                                             # nine-slice: only the middle stretches
q=[(x+k+6,y+6),(x+w-6,y+6),(x+w-k-6,y+h-10),(x+6,y+h-10)]; blob(INK,[(a+4,b+5) for a,b in q],6); blob(INK,q,6); poly(d,q,GOLD)
poly(d,[(x+k+9,y+8),(x+w-8,y+8),(x+w-10,y+16),(x+k+7,y+16)],(255,232,140))
iw.over(sheet,np.asarray(i,np.float32)); words=down(Image.fromarray(sheet.clip(0,255).astype(np.uint8)),W,H)
al=np.asarray(words)[...,3]>8
for n,(x,y,w,h) in {'Jump':(0,0,450,250),'Tap':(450,0,350,250),'Lost':(0,250,560,150),'Warn':(800,0,224,200),'Down':(820,230,204,190),'Plate':(0,402,400,110)}.items():
    yy,xx=np.nonzero(al[y:y+h,x:x+w]); a,b=x+xx.min()-1,y+yy.min()-1; ww,hh=xx.max()-xx.min()+3,yy.max()-yy.min()+3
    print('Cut("%s", %d, %d, %d, %d);'%(n,max(0,a),max(0,H-b-hh),ww,hh))
for n,im in (('Places',places),('Titles',titles),('Cars',cars),('Words',words)): im.save(f'Assets/Resources/UI/{n}.png',optimize=True)
if len(sys.argv)>1:
    p=Image.new('RGBA',(1300,3000),(96,112,142,255)); p.alpha_composite(cars,(0,2060)); p.alpha_composite(titles,(0,0)); p.convert('RGB').save(sys.argv[1],quality=88)
