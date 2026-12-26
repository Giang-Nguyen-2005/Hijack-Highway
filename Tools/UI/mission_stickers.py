"""ART01. From the project root: python Tools/UI/mission_stickers.py. Preview only."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageChops
import base64, subprocess, tempfile, io
out=Path('Docs/ART01')
out.mkdir(parents=True,exist_ok=True)
ink='141a31'
iv='fff1d8'
red='fa412c'
gold='ffc42e'
teal='30cbb2'
def p(d,c=ink,w=0):
    return f'<path d="{d}" fill="#{c}" stroke="#{ink}" stroke-width="{w}" stroke-linejoin="round"/>'
def group(t,b):
    return f'<g transform="{t}">{b}</g>'
def car(i,x,y,w,flip=False):
    im=Image.open(f'Tools/UI/Cars/{i}.png').convert('RGBA')
    im=im.crop(im.getbbox())
    if flip: im=im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    b=io.BytesIO()
    im.save(b,format='PNG')
    return f'<image x="{x}" y="{y}" width="{w}" height="{w*im.height/im.width}" href="data:image/png;base64,{base64.b64encode(b.getvalue()).decode()}"/>'
def flash(x,y,s=1):
    return group(f'translate({x} {y}) scale({s})',p('M-2 -18L3 -4L14 -3L4 2L3 15L-2 4L-14 3L-4 -2Z',gold,2)+p('M0 -8L2 -1L6 -1L1 1L0 6L-1 1L-6 1L-1 -1',iv))
# A masked thief with the striped sweater and red scarf of the lobby.
head=p('M-15 0Q-18 -17 -3 -19Q12 -22 15 -6L17 -2L15 8L10 16L1 19L-12 13Z',ink,2)+p('M-13 -6Q-12 -18 3 -17L-5 -14L-7 -8Z','435578')+p('M-12 -2L14 -6L14 5L-6 8Z','ffb57b')+p('M-8 0L3 2L0 5L-5 4M7 1L14 -4L12 2L8 4')+p('M-13 4L-6 6L9 3L14 6L9 14L1 17L-10 12Z',red)+p('M-10 9L4 10L12 7L2 16','ad202f')
scarf=p('M-8 7Q-21 19 -39 5L-33 14L-45 16Q-21 26 -7 14Z',red,2.5)
body=p('M-10 12L9 11L14 36L-13 37L-17 23Z',ink,3)+p('M-11 16L8 15L10 21L-13 22ZM-13 27L11 26L12 32L-12 34Z',gold)
road=p('M9 104Q7 72 51 59Q88 47 71 25L59 14L78 15Q123 43 83 69Q53 89 73 111L9 111Z','374967',4)+p('M13 98Q12 73 54 61Q96 48 72 22Q102 46 62 63Q25 76 24 99ZM64 103Q49 86 81 67Q106 52 96 33Q109 54 82 70Q55 89 71 104Z',iv)+p('M32 104L36 89L46 88L45 104ZM42 79L55 70L62 71L49 80ZM69 63L79 56L83 56L75 63ZM86 48L87 40L90 42L89 48Z',gold)+p('M8 104L73 104L73 111L8 111Z')+group('rotate(-12 33 41)',p('M28 43H36V70L28 76Z','97adbe',3)+p('M5 23L47 20L63 35L46 53H5Z',gold,3.5)+p('M7 47L46 46L59 34L46 50H7','f68d21')+p('M13 31H36V26L51 36L36 46V40H13Z')+p('M8 26L44 23L36 27H8',iv))+p('M48 10L57 19L51 19ZM57 4L63 14L58 12Z')
jump=p('M-12 32L-30 42L-34 31L-45 32L-40 53L-31 57L-6 47L9 56L27 40L18 33L8 41L5 30Z',ink,3)+p('M-29 46L-11 35L-4 37L-15 45L-10 41L-27 51M4 42L10 47L19 38L11 52','475a7d')+p('M-46 35L-44 23L-29 22L-30 33ZM18 36L23 28L37 35L34 43L25 43Z',iv,3)+p('M-41 26H-31V30H-41ZM24 31L32 35L29 38L22 35Z',red)
arms=p('M-9 14L-27 20L-40 3L-48 10L-33 31L-9 27ZM7 15L29 24L36 15L45 22L33 36L8 25Z',ink,3)+p('M-24 21L-17 19L-16 26L-22 28ZM15 20L22 23L20 28L13 25Z',gold)+p('M-49 12L-53 3L-44 -3L-37 4L-41 10ZM34 17L37 9L48 11L49 20L44 23Z','ffb57b',3)
hijack=p('M8 71L30 56L24 66ZM14 82L39 65L30 77ZM95 46L115 54L98 54',teal,1.6)+car(7,28,57,83)+group('translate(59 25) rotate(-9) scale(.86)',jump+arms+body+scarf+head)
dodge=group('rotate(-17 42 42)',car(0,9,14,65))+group('rotate(15 76 80)',car(4,43,54,70,True))+p('M7 101L34 72L28 88ZM8 84L25 72L13 86ZM113 10L87 38L93 22ZM113 28L97 40L109 26Z',teal,2)+p('M22 109L55 57L39 62L80 14L62 48L79 43Z',gold,3)+p('M46 76L61 52L51 55L67 34L58 53L72 49',iv)
perfect=p('M9 102L23 85L83 78L111 89L106 106L12 109Z',gold,3)+p('M18 104L28 91L78 86L94 100Z','347aac',2)+p('M35 94L52 91L38 102H26','8dd9e9')+p('M51 98L40 83L12 83L30 72L8 52L38 63L49 36L60 61L94 45L84 68L113 62L90 80L104 91L64 84Z',gold,3)+p('M50 91L45 77L27 76L41 72L27 61L58 69L91 59L76 74L96 72L75 80L57 79',iv)+group('rotate(-12 55 56)',p('M33 14L63 12L57 41L31 46Z',ink,3)+p('M38 17L54 15L44 27L49 26L34 39Z','44577b')+p('M28 32L55 33L63 51Q99 49 96 72L24 73L22 54Z',red,4)+p('M25 50L40 55L65 51L45 65H26Z','b12134')+p('M21 64L53 66L80 62L92 64L97 61L97 74L70 78L22 76Z',iv,3)+p('M27 37L53 38L54 43L26 42ZM51 48H64L66 52H53ZM58 55H71V59H59ZM75 55Q90 54 91 62H74Z',iv))+flash(90,27,.86)
flight=p('M10 65Q66 92 102 37Q82 100 10 65Z',teal,2)+p('M13 77Q50 97 82 83Q53 103 13 77Z','318bd0',2)+p('M11 54L29 47L37 51ZM18 62L41 54L43 59Z')
legs=p('M-10 31L-18 53L-32 65L-22 75L-3 62L1 53L13 73L29 69L15 57L12 33Z',ink,3)+p('M-8 36L-14 52L-24 62L-15 58L-3 44ZM6 42L17 62L9 56Z','42587d')+p('M-34 61L-24 67L-24 77L-42 76L-41 70ZM15 64L27 61L34 72L25 78Z',iv,3)
wings=flight+group('translate(78 44) rotate(63) scale(.78)',legs+p('M-6 15L-23 17L-43 2L-50 12L-30 32L-7 28ZM7 17L28 16L36 -9L48 -6L40 28L13 32Z',ink,3)+p('M-45 4L-48 -5L-60 0L-57 12L-48 14ZM36 -5L34 -16L46 -20L51 -9L47 -4Z','ffb57b',3)+p('M-34 13L-26 19L-31 26L-39 19ZM31 7L41 10L39 17L29 14Z',gold)+body+group('rotate(34)',scarf)+group('rotate(-65)',head))+flash(30,29,.75)+flash(94,91,.66)
smash=p('M47 106L35 89L12 88L22 76L7 58L23 60L12 29L41 46L50 11L62 41L88 22L78 50L112 45L93 68L108 82L79 84L80 106Z',red,3)+p('M21 74L37 71L25 46L43 55L50 30L59 55L76 43L69 64L101 54L85 76L57 93Z',gold)+p('M35 69L48 61L51 45L60 64L77 56L64 84Z',iv)+group('rotate(-16 70 80)',car(4,42,65,66))+p('M44 72L32 67L36 83L29 88L42 93L31 100L54 103L59 95L45 90L50 86Z',red,2.6)+p('M35 86L45 82L46 87L40 90Z',iv)
wheel='<ellipse rx="17" ry="21" fill="#141a31"/><ellipse cx="5" rx="14" ry="20" fill="#40516e" stroke="#141a31" stroke-width="3"/><ellipse cx="6" rx="9" ry="14" fill="#ccd8e4" stroke="#141a31" stroke-width="3"/><ellipse cx="6" rx="4" ry="6" fill="#141a31"/>'
smash+=group('translate(88 30) rotate(34)',wheel)+p('M103 9L113 7L108 18ZM18 13L31 19L26 27ZM8 99L22 94L18 105Z',teal,2)
chain=group('translate(7 1) scale(.89)',p('M13 66C7 29 44 7 83 20L88 8L109 39L71 45L77 33C49 21 21 36 13 66Z',teal,3)+p('M21 38Q45 7 86 26L89 20L101 34L90 27L87 31Q52 14 21 38',iv))+car(7,4,66,60)+car(17,54,43,62,True)+p('M44 61L52 43L58 54ZM30 60L33 49L41 57Z',gold,2)+flash(79,93,.8)
names=['Road','Hijack','Dodge','Perfect','Wings','Smash','Chain']
art=[road,hijack,dodge,perfect,wings,smash,chain]
html='<style>*{margin:0}svg{display:block;position:absolute}</style>'
for i,a in enumerate(art):
    html+=f'<svg xmlns="http://www.w3.org/2000/svg" width="480" height="480" style="left:{i%4*480}px;top:{i//4*480}px" viewBox="-12 -12 144 144">{a}</svg>'
with tempfile.TemporaryDirectory() as d:
    root=Path(d)
    page=root/'art.html'
    page.write_text(html,encoding='utf8')
    subprocess.run(['C:/Program Files/Google/Chrome/Application/chrome.exe','--headless=new','--user-data-dir='+d+'/chrome','--window-size=1920,1100','--force-device-scale-factor=1','--hide-scrollbars','--default-background-color=00000000','--screenshot='+d+'/art.png',page.as_uri()],capture_output=True,timeout=50,check=True)
    sheet=Image.open(root/'art.png').convert('RGBA')
    for i,name in enumerate(names):
        x,y=i%4*480,i//4*480
        im=sheet.crop((x,y,x+480,y+480))
        a=im.getchannel('A')
        border=Image.new('RGBA',im.size,'#'+iv)
        border.putalpha(a.filter(ImageFilter.MaxFilter(19)))
        result=Image.alpha_composite(border,im)
        assert result.getbbox()[1]>0 and result.getbbox()[0]>0, name
        sticker=result.crop(result.getbbox())
        sticker.thumbnail((230,230),Image.Resampling.LANCZOS)
        png=Image.new('RGBA',(256,256))
        png.alpha_composite(sticker,((256-sticker.width)//2,(256-sticker.height)//2))
        png.save(out/(name+'.png'))
def preview():
    bg=Image.new('RGB',(920,626),'#111a31')
    draw=ImageDraw.Draw(bg)
    def label(x,y,txt,size,col=iv,anchor='lm'):
        f=ImageFont.truetype('Assets/Resources/HighwayUI/BarlowCondensed-ExtraBoldItalic.ttf',size)
        draw.text((x,y),txt,font=f,anchor=anchor,fill='#'+col)
    def paste(pic,x,y,s):
        im=Image.open(pic).convert('RGBA')
        im.thumbnail((s,s),Image.Resampling.LANCZOS)
        bg.paste(im,(x-im.width//2,y-im.height//2),im)
    label(28,36,'HIJACK HIGHWAY',34,gold)
    label(893,35,'ART 01    /    MISSION STICKERS',22,iv,'rm')
    draw.polygon([(20,76),(904,62),(897,482),(16,488)],'#f7e9cb')
    labels=['DISTANCE','HIJACK','NEAR MISS','PERFECT','AIR TIME','SMASH','CHAIN']
    for i,name in enumerate(names):
        x,y=130+i%4*220,163+i//4*208
        paste(out/(name+'.png'),x,y,166)
        label(x,y+90,labels[i],24,ink,'mm')
        paste(out/(name+'.png'),108+i*117,535,48)
        paste(out/(name+'.png'),108+i*117,593,40)
    label(20,535,'48',20,gold)
    label(20,593,'40',20,gold)
    draw.rectangle((696,309,863,451),'#e9d5af')
    paste('Tools/UI/Cars/7.png',766,352,104)
    paste('Tools/UI/Cars/4.png',804,395,96)
    label(780,463,'GARAGE REF.',17,ink,'mm')
    bg.save(out/'preview.png')
preview()

