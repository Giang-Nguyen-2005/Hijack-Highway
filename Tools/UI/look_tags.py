"""Render the Skin Shop picker's individual tags into one RGBA atlas, top row first."""
from pathlib import Path
from PIL import Image, ImageFilter
import tempfile, subprocess
ink='141a31'
cream='fff1d8'
red='ef393c'
gold='ffca29'
blue='268adc'
def p(d,c=ink,w=0):
    return f'<path d="{d}" fill="#{c}" stroke="#{ink}" stroke-width="{w}" stroke-linejoin="round"/>'
def circle(x,y,r,c,w=0):
    return f'<circle cx="{x}" cy="{y}" r="{r}" fill="#{c}" stroke="#{ink}" stroke-width="{w}"/>'
def pair(layer):
    return layer+f'<g transform="translate(100 0) scale(-1 1)">{layer}</g>'
def tilt(angle,layer):
    return f'<g transform="rotate({angle} 50 50)">{layer}</g>'
# Graffiti Kid's spray can
can=p('M26 36L34 23H64L74 35V85Q50 94 26 85Z','18ddd1',5)+p('M27 39H73V53L28 76Z','a038b9')+p('M54 51L72 42V79H31Z','217abf')+p('M27 35H73L63 24H35Z',cream,3)+p('M38 23V11H58V23Z',red,4)+p('M30 79H71V86H30Z',cream,2)+p('M56 40L33 61H47L41 76L66 51H52Z',gold,3)+p('M63 16L85 7L80 15L91 22L64 20','ff4479')
# Thief's watch cap and scarf
thief=p('M14 51Q10 11 48 10Q87 8 85 51L76 72L50 92L23 74Z',ink,3)+p('M19 36Q25 11 60 15L40 20L32 33Z','536283')+p('M12 36L86 31L89 45L13 51Z','35466a',4)+p('M19 52L81 47L76 62L50 74L24 65Z','ffbd80')+p('M22 51L45 57L43 61L31 59ZM57 56L78 47L68 58L58 61')+p('M20 61L51 57L81 61L70 79L48 92L25 76Z',red,4)+p('M29 67L66 64L43 70L57 71L45 79Z','ad1934')+p('M24 38L32 37L30 46H23',gold)
chicken=p('M31 34C8 29 18 9 38 18C38 1 57 4 57 19C74 5 86 22 67 35Z',red,4)+p('M10 73L17 57Q13 30 49 27Q87 27 83 59L91 74L78 73L81 84L56 80L44 80L20 86L22 73Z',cream,5)+p('M21 59Q17 30 50 31Q79 29 79 59L49 51Z',gold)+pair(p('M21 47L45 54L39 64L30 63Z'))+circle(50,81,11,red,4)+p('M32 69L49 56L68 68L51 79Z','ff9922',4)+p('M40 67L50 60L58 66Z',gold)
rabbit=pair(p('M30 55Q-2 8 23 8Q37 6 45 52Z',cream,5)+p('M23 17L38 50L31 45Z','fa6581'))+p('M12 70L26 46L72 44L87 67L75 82L50 92L25 83Z',cream,5)+p('M15 58L81 50L85 66L16 72Z','c62045',3)+pair(p('M23 56L43 61L40 68L29 66Z'))+p('M43 74H57L50 82Z')+p('M59 27L82 10L90 24L69 42Z','e32f4b',4)
# Pixel Rogue's asymmetric silver ponytail and pixel visor
rogue=p('M50 32Q72 1 88 18L93 43L81 36L86 54L66 42Z','bbc4e1',4)+circle(63,30,10,'ff7a20',4)+p('M9 63Q4 22 44 21Q80 19 85 67L63 88H30Z','e4e4fa',4)+p('M13 59L37 27L26 53L52 40L36 63Z','94a0cf')+p('M9 54H87V70H79V79H57V70H41V79H19V69H9Z',ink,4)+p('M17 58H40V65H32V72H24V65H17ZM58 58H81V65H73V72H65V65H58Z','24efe1')+p('M25 58H33V65H25ZM65 58H73V65H65Z',cream)
ember=pair(p('M28 31L30 13L46 10L50 26L55 27V75L29 84L18 74L6 68L8 43Z','c34c24',4))+circle(50,50,35,gold,4)+p('M12 55L4 26L37 40L62 10V44L91 26L87 57Z','ff6c25',4)+pair(circle(30,56,21,'f68a24',4)+circle(30,56,14,'344566',4)+p('M18 57L28 44L36 46L23 62Z',cream))+p('M37 80L50 74L64 80L50 92Z',red,4)
fox=p('M9 12L37 32L50 27L63 32L91 12L84 57L90 64L68 74L50 92L32 74L10 64L16 57Z',cream,5)+pair(p('M16 24L34 36L22 45ZM14 59L33 64L23 67Z',red)+p('M18 43L44 54L40 61L27 57Z')+p('M24 48L37 55L31 55Z',gold))+p('M50 32L57 42L50 56L43 42Z',red)+p('M40 71L50 67L60 71L50 80Z')
shark=p('M6 68Q17 43 37 35L29 8Q55 11 67 33Q89 38 93 58L83 78L47 90L20 80Z',blue,5)+p('M13 67L44 51L86 51L75 77L44 85Z',cream)+p('M38 48L74 39L63 53L46 54Z')+p('M50 47L64 44L58 49Z','54fbff')+p('M22 67L33 74L43 64L52 71L62 60L73 66L81 55Q73 87 35 80Z')+p('M25 49L42 39L48 24L54 36Z','68deff')
parts=[tilt(12,can),tilt(-6,thief),tilt(-7,chicken),tilt(7,rabbit),tilt(-6,rogue),tilt(6,ember),tilt(-6,fox),tilt(-9,shark)]
html='<style>*{margin:0}svg{position:absolute}</style>'
for i,a in enumerate(parts):
    html+=f'<svg xmlns="http://www.w3.org/2000/svg" width="384" height="384" style="left:{384*(i%4)}px;top:{384*(i//4)}px" viewBox="-6 -6 112 112">{a}</svg>'
with tempfile.TemporaryDirectory() as tmp:
    page=Path(tmp)/'tags.html'
    page.write_text(html,encoding='utf8')
    subprocess.run(['C:/Program Files/Google/Chrome/Application/chrome.exe','--headless=new','--user-data-dir='+tmp+'/chrome','--window-size=1536,900','--force-device-scale-factor=1','--hide-scrollbars','--default-background-color=00000000','--screenshot='+tmp+'/tags.png',page.as_uri()],capture_output=True,timeout=50,check=True)
    im=Image.open(tmp+'/tags.png').convert('RGBA').crop((0,0,1536,768))
    edge=Image.new('RGBA',im.size,'#'+cream)
    edge.putalpha(im.getchannel('A').filter(ImageFilter.MaxFilter(17)))
    Image.alpha_composite(edge,im).resize((512,256),Image.Resampling.LANCZOS).save('Assets/Resources/UI/LookTags.png')

