"""Build the reward stickers using the Lobby SVG pipeline. Run from project root."""
import subprocess, tempfile
from pathlib import Path
from PIL import Image, ImageFilter
out=Path('Assets/Resources/Rewards')
navy='141a31'
paper='fff1d8'
red='ed3a31'
sun='ffcb2a'
def path(d,c=navy,w=0):
    return f'<path d="{d}" fill="#{c}" stroke="#{navy}" stroke-width="{w}" stroke-linejoin="round"/>'
def disc(x,y,r,c,w=0):
    return f'<circle cx="{x}" cy="{y}" r="{r}" fill="#{c}" stroke="#{navy}" stroke-width="{w}"/>'
def group(t,s):
    return f'<g transform="{t}">{s}</g>'
def mirror(s):
    return s+group('translate(120 0) scale(-1 1)',s)
def star(x,y,r,c,w=2):
    return group(f'translate({x} {y}) scale({r/20})',path('M0 -20L6 -7L21 -5L10 5L13 20L0 13L-13 20L-10 5L-21 -5L-6 -7Z',c,w))
def sparkle(x,y,k=1):
    return group(f'translate({x} {y}) scale({k})',path('M0 -18L4 -4L14 0L4 4L0 18L-4 4L-14 0L-4 -4Z',paper,2))
def bolt(x,y,s,c):
    return group(f'translate({x} {y}) scale({s})',path('M6 -25L-17 4H-4L-9 26L18 -6H5L11 -25Z',c))
# Raised lightning coin matches the wallet glyph in Lobby.png.
coin=disc(55,64,44,'dc7b19',5)
for angle in (12,32,52,72):
    coin+=group(f'rotate({angle} 55 64)',path('M53 91H56V107H53Z'))
coin+=disc(62,56,44,sun,4)+path('M22 48Q37 9 76 18L80 26L39 69L24 62Z','fff084')+disc(62,56,32,'e78a0b',2)+disc(64,59,29,'ffdc49')+bolt(61,56,1.05,navy)+sparkle(96,23,.9)
medals=[]
for i,(base,lit,shade) in enumerate([('e78743','ffce86','953f29'),('afc9df','f0fcff','5078a4'),('ffc229','fff590','d57316')]):
    b=mirror(path('M20 10H46L70 45L46 60Z',red if i!=1 else '2882db',4)+path('M28 13H34L55 48L50 52Z',paper))
    b+=path('M49 32H71L80 48H40Z',shade,3)
    if i==1:
        b+=mirror(path('M45 54L5 36L11 56L18 59L16 66L24 70L23 77L48 90Z',base,4)+path('M11 43L34 53L31 60L15 53Z',lit)+path('M14 55L38 62L37 66ZM20 68L36 71L37 76Z'))
    if i==2:
        b+=mirror(path('M55 99Q20 103 11 76L22 79L13 60L22 61L24 44L42 72Z',sun,3)+path('M24 56L28 77L21 68ZM22 83L36 88L33 92Z',lit))
    b+=disc(60,73,35,shade,4)+disc(60,68,35,base,4)+path('M29 65Q36 35 68 37L46 67L34 79Z',lit)+disc(60,68,25,shade,2)+disc(61,70,22,base)
    if i==0:
        b+=disc(60,68,21,navy)+disc(60,68,15,lit)+path('M41 63L59 66L79 61V69L65 73L64 87H56L55 73L41 69Z')+disc(60,69,4,base)
    elif i==1:
        b+=mirror(path('M60 49L39 62V71L60 59ZM60 65L43 75L48 82L60 75Z'))
    else:
        b+=star(60,68,20,lit,3)+path('M36 35L27 13L48 23L60 5L72 23L93 13L84 35Z',sun,3)+path('M35 20L49 27L60 9V29H39Z',lit)+disc(60,27,4,red,2)
    medals.append(b+sparkle(87,47,.68))
def case(opened,frame=None):
    # Getaway strongbox. Draw projected faces separately so the hinge never slides.
    f=(11 if opened else 0) if frame is None else frame
    # Screen-space positions of the front lip and upper bevel relative to the hinge.
    x,y,dx,dy=[(9,61,0,-22),(9,60,0,-22),(9,55,2,-22),(10,46,4,-21),
               (13,34,7,-18),(18,22,9,-13),(25,14,10,-7),(31,10,8,-2),
               (33,10,8,1),(32,10,8,-1),(29,11,8,-3),(30,11,8,-2)][f]
    w=73
    def poly(points,col,edge=0):
        return path('M'+'L'.join(f'{a:g} {b:g}' for a,b in points)+'Z',col,edge)
    def panel(a,b,col,edge=0,l=0,r=w):
        return poly([(u+k,v+.11*k) for (u,v),k in [(a,l),(a,r),(b,r),(b,l)]],col,edge)
    def mix(a,b,t):
        return tuple(i+(j-i)*t for i,j in zip(a,b))
    steel='839ab4'
    light='d8e9ec'
    shade='971f32'
    orange='ff6241'
    front=(9,61)
    back=(32,45)
    lip=(x,y)
    top=(x+dx,y+dy)
    rear=(32+dx,45+dy)
    right=lambda a:(a[0]+w,a[1]+8)
    b=panel(front,back,navy,4)
    # Red enamel lid, double ivory racing stripe, wraparound metal corner guards.
    if f<=5:
        b+=panel(rear,top,orange,3.6)
        for l,r,c in [(0,10,light),(24,38,paper),(42,46,paper),(63,73,light)]:
            b+=panel(rear,top,c,0,l,r)
        b+=panel(mix(top,rear,.12),top,'ffad76',0,10,63)
    b+=poly([right(lip),right(top),right(rear),right(back)],shade,3.5)
    b+=poly([right(lip),right(top),right(mix(top,rear,.32)),right(mix(lip,back,.32))],steel,2)
    if f!=8:
        b+=panel(top,lip,red,3)
        b+=panel(top,mix(top,lip,.26),orange)
        for l,r,c in [(0,10,steel),(24,38,paper),(42,46,paper),(63,73,steel)]:
            b+=panel(top,lip,c,0,l,r)
        if f<6:
            b+=panel(mix(top,lip,.14),mix(top,lip,.27),paper,0,0,13)
            b+=panel(mix(top,lip,.14),mix(top,lip,.27),paper,0,62,73)
        b+=panel(top,(top[0],top[1]+1),navy,1.5)
    if f>=4:
        b+=panel(lip,back,'bb2932',3.4)
        b+=panel(mix(lip,back,.15),mix(lip,back,.91),navy,1.5,6,67)
        b+=panel(mix(lip,back,.24),mix(lip,back,.75),'384361',0,10,63)
        b+=panel(mix(lip,back,.12),mix(lip,back,.17),orange,0,5,68)
    b+=panel(lip,(x,y+2),navy,1.6)
    # Staggered springs of banknotes and gold behind the front wall.
    if f>=4:
        travel=[0,0,0,0,3,12,20,24,25,22,21,22][f]
        def roll(cx,cy,angle):
            return group(f'translate({cx} {cy}) rotate({angle})',
                path('M-12 -15H12V16H-12Z','17ac85',2.4)+
                path('M-9 -12H9V12H-9Z','85efae')+disc(0,-5,5,'179e76')+
                path('M-12 0H12V7H-12Z','ffe7ae',1.5))
        def cash(cx,cy,size):
            return group(f'translate({cx} {cy}) scale({size})',
                disc(0,0,12,'eb8718',2.8)+disc(-1,-2,10,sun)+disc(-1,-2,7,'ffed88')+bolt(-1,-2,.31,'dd780c'))
        loot=roll(47,67-travel*1.33,-23)+roll(66,65-travel*1.12,12)
        loot+=cash(29,68-travel,1)+cash(86,69-travel,1)+cash(53,74-travel,1.16)+cash(72,78-travel,.89)
        b+=loot
    # Side and front stay rigid. Charcoal belt, corner armour and inset lock.
    b+=path('M82 69L105 53L105 86L99 93L82 105Z',shade,4)
    b+=path('M86 73L102 62V80L87 93Z','c82928')
    b+=path('M82 69L106 52V60L82 77Z',navy,2)
    b+=path('M82 93L105 78V87L100 93L82 105Z',steel,2.8)
    b+=path('M90 77L100 70V75L90 82Z',navy,1)
    base=path('M0 0H73V36H6L0 30Z',red,4)
    base+=path('M3 10H70V14H3ZM16 16L30 16L16 30Z',orange)
    base+=path('M2 27H71V34H6Z',shade)
    base+=path('M0 0H73V8H0Z',navy,2)
    base+=path('M3 10H12V32H7L3 28ZM61 8H70V34H61Z',steel,2)
    base+=path('M0 25H17V36H6L0 30ZM56 25H73V36H56Z',light,2.6)
    base+=path('M2 29H15V34H7ZM58 29H71V34H58Z',steel)
    for k in [8,65]:
        base+=disc(k,30,1.7,navy)
        base+=path(f'M{k-6} -4h12v17h-12Z',light,2.7)+path(f'M{k-4} 2h8v8h-8Z',steel)
    base+=path('M21 -5L27 -11H46L52 -5V19L46 25H27L21 19Z','d57916',3.5)
    base+=path('M23 -5L28 -9H45L50 -4V14L45 20H28L23 15Z',sun)
    base+=path('M24 -4L29 -8H43L26 10H24Z','fff096')
    base+=disc(36,3,6,navy)+path('M34 3L31 15H41L38 3Z')
    b+=group('matrix(1 .11 0 1 9 61)',base)
    if f>=6:
        b+=sparkle(17,30,[.35,.62,.78,.74,.68,.66][f-6])
        if f>=8: b+=sparkle(99,30,[.35,.55,.76,.61][f-8])
    return group('translate(2.4 2.4) scale(.96)',b)
icons=dict(zip(['Bronze','Silver','Gold','Chest','Open','Coin','Spark'],medals+[case(False),case(True),coin,sparkle(60,60,2.8)]))
# python Tools/UI/reward_stickers.py --motion exports the opening take and both matching icons.
import sys
motion='--motion' in sys.argv
if motion:
    icons={i:case(i>=4,i) for i in range(12)}
    atlas=Image.new('RGBA',(768,576))
html='<style>*{margin:0}svg{position:absolute}</style>'
for i,svg in enumerate(icons.values()):
    html+=f'<svg xmlns="http://www.w3.org/2000/svg" width="480" height="480" style="left:{i%4*480}px;top:{i//4*480}px" viewBox="0 0 120 120">{svg}</svg>'
with tempfile.TemporaryDirectory() as tmp:
    page=Path(tmp)/'sheet.html'
    page.write_text(html,encoding='utf8')
    subprocess.run(['C:/Program Files/Google/Chrome/Application/chrome.exe','--headless=new','--user-data-dir='+tmp+'/chrome','--window-size=1920,1580','--force-device-scale-factor=1','--hide-scrollbars','--default-background-color=00000000','--screenshot='+tmp+'/art.png',page.as_uri()],capture_output=True,timeout=50,check=True)
    sheet=Image.open(tmp+'/art.png').convert('RGBA')
    for i,name in enumerate(icons):
        x,y=i%4*480,i//4*480
        im=sheet.crop((x,y,x+480,y+480))
        border=Image.new('RGBA',im.size,'#'+paper)
        border.putalpha(im.getchannel('A').filter(ImageFilter.MaxFilter(17)))
        result=Image.alpha_composite(border,im)
        if motion:
            if name in (0,11):
                result.resize((256,256),Image.Resampling.LANCZOS).save(out/("Chest.png" if name==0 else "Open.png"))
            atlas.paste(result.resize((192,192),Image.Resampling.LANCZOS),(name%4*192,name//4*192))
            continue
        size=128 if name in ('Coin','Spark') else 256
        result.resize((size,size),Image.Resampling.LANCZOS).save(out/(name+'.png'))


if motion: atlas.save(out/'CaseFlip.png')
