from PIL import Image, ImageDraw, ImageFont
from pathlib import Path
import math as m,json
D=Path(__file__).resolve().parent
palette=['111A32','243656','436181','8BAAD0','E7F6F3','FFB627','EE5528','8CFF4D','1FBC87','4AFBFF','8852DA','FF4185']
p=Image.new('RGB',(4,4))
for i,c in enumerate(palette):p.putpixel((i%4,i//4),tuple(bytes.fromhex(c)))
p.resize((256,256),0).save(D/'TransitPalette.png')
im=Image.new('RGB',(256,64))
for y in range(64):
 for x in range(256):
  u=x/256;v=y/64
  a=(8*u+3*v)%1;b=(8*u-3*v)%1
  c=palette[0]
  if .09<a<.63:c=palette[1 if a<.4 else 2]
  if .12<b<.45:c=palette[2 if b<.38 else 3]
  if .21<a<.48:c=palette[8 if a<.32 else 7]
  im.putpixel((x,y),tuple(bytes.fromhex(c)))
im.save(D/'Helix.png')
def effect(gold):
 frames=[]
 for f in range(16):
  im=Image.new('RGBA',(512,512));d=ImageDraw.Draw(im)
  def pt(a,r):return (256+r*m.cos(a),256+r*m.sin(a))
  def fan(a,r,w,h,c):
   d.polygon([pt(a-w,r),pt(a+w,r),pt(a+w,r+h),pt(a-w,r+h)],c)
  def arc(a,r,w,h,c):
   d.polygon([pt(a+w*i/16,r) for i in range(17)]+[pt(a+w*i/16,r+h) for i in reversed(range(17))],c)
  hot,mid,low=('#FFF9BC','#FFD332','#FF7026') if gold else ('#EFFFFF','#62FFF0','#00B784')
  if f<15:
   t=max(0,(f-3)/12);fade=(1-t)**1.55
   for i in range(6):
    a=i*m.pi/3+(1-t)**2*.52
    r=84+max(3-f,0)*31+42*t
    arc(a,r,.78*fade,25*fade,low)
    arc(a,r+7*fade,.72*fade,15*fade,hot if f==3 else mid)
    fan(a+.36,r-16*fade,.061*fade,27*fade,hot)
   if f>=3:
    for i in range(16 if gold else 10):
     a=i*m.tau/(16 if gold else 10)+.12+i%3*.062
     r=62+(145+i%3*10)*(1-(1-t)**3)
     h=(94 if gold else 62)*fade*(1-.16*(i%4))
     d.polygon([pt(a,r-25*fade),pt(a+.068*fade,r),pt(a,r+h),pt(a-.048*fade,r)],low)
     d.polygon([pt(a,r-21*fade),pt(a+.045*fade,r),pt(a,r+h*.92),pt(a-.035*fade,r)],hot if i%2 else mid)
    for i in range(3):
     arc(i*m.tau/3+.33+1.4*t,52+160*(1-(1-t)**2),1.68*fade,13*fade,hot)
    if gold:
     for i in range(7):
      a=i*2.4+.28;x,y=pt(a,87+116*t+i%3*7);k=24*max(0,m.sin((t-.06*(i%4))*m.pi))
      d.polygon([(x,y-k),(x+k*.18,y-k*.22),(x+k*.8,y),(x+k*.18,y+k*.22),(x,y+k),(x-k*.18,y+k*.22),(x-k*.8,y),(x-k*.18,y-k*.22)],hot)
  frames.append(im.resize((128,128),Image.Resampling.LANCZOS))
 sheet=Image.new('RGBA',(512,512))
 for i,im in enumerate(frames):sheet.paste(im,(i%4*128,i//4*128))
 sheet.save(D/('Perfect.png' if gold else 'Lock.png'))
 return frames
A=effect(False);B=effect(True)
def font(n):return ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf',n)
card=Image.new('RGB',(1400,1460),'#101C30');dr=ImageDraw.Draw(card)
def label(x,y,s,n=26,c='#E7F6F3'):dr.text((x,y),s,font=font(n),fill=c)
label(48,30,'GREEN HOOK   /   02',42,'#8CFF4D');label(1024,48,'HIJACK HIGHWAY     ART KIT',20)
data=json.loads((D/'models.json').read_text())
for i,name in enumerate(data):
 im=Image.open(D/(name+'.png')).convert('RGBA')
 if i<3:x=40+i*288;y=110;w=276;h=922
 else:x=912;y=110+(i-3)*311;w=446;h=300
 dr.rounded_rectangle((x,y,x+w,y+h),14,'#233954')
 label(x+16,y+13,name.upper(),22)
 label(x+16,y+42,str(data[name]['tris'])+' TRIS',15,'#81BDDB')
 im=im.crop(im.getbbox());im.thumbnail((w-25,h-86))
 card.paste(im,(x+(w-im.width)//2,y+68+(h-78-im.height)//2),im)
label(45,1065,'HELIX   /   256 x 64',18)
for i in range(5):card.paste(Image.open(D/'Helix.png'),(45+256*i,1100))
for j,frames in enumerate([A,B]):
 label(45,1210+j*128,['LOCK','PERFECT'][j],22,['#62FFF0','#FFD332'][j])
 for i,f in enumerate([0,2,3,4,5,7,9,11,13]):card.paste(frames[f],(185+130*i,1175+j*128),frames[f])
card.save(D/'Overview.png');card.resize((700,730)).save(D/'Small.png')
preview=[]
for i in range(20):
 im=Image.new('RGB',(520,260),'#101C30')
 if i<16:
  for x,F in [(0,A),(260,B)]:
   a=F[i].resize((256,256));im.paste(a,(x,2),a)
 preview.append(im)
preview[0].save(D/'FX.gif',save_all=True,append_images=preview[1:],duration=40,loop=0,disposal=2)
(D/'manifest.json').write_text(json.dumps(dict(models=data,units='m',socket=[3.12,15,0],hook=dict(fps=30,frames=[1,19],open=10),vfx=dict(files=['Lock.png','Perfect.png'],columns=4,rows=4,order='top-left row major',frameSize=128,fps=25,pivot=[.5,.5],impactFrame=3,loop=False)),indent=2))
poses=[]
for j in [1,6,7,8,9,10,14,15,16,17]:
 frame=Image.new('RGB',(264,264),'#233954')
 sprite=Image.open(D/('pose%d.png'%j)).convert('RGBA');frame.paste(sprite,(0,0),sprite);poses.append(frame)
poses[0].save(D/'Claws.gif',save_all=True,append_images=poses[1:],loop=0,duration=[420,60,60,60,60,420,60,60,60,60],disposal=2)

