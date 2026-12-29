"""Workshop and ride skill sticker originals. Run from the Unity project root."""
from pathlib import Path
from PIL import Image,ImageFilter
import tempfile,subprocess
I='10162c'; W='fff1cd'; R='ff4140'; D='a51e48'; Y='ffce26'; O='eb731b'; B='2985dc'; C='55ebfa'; M='57efad'; V='8541cc'; S='566587'
def p(d,c=I,w=0):
 return f'<path d="{d}" fill="#{c}" stroke="#{I}" stroke-width="{w}" stroke-linejoin="round"/>'
def o(x,y,r,c,w=0):
 return f'<circle cx="{x}" cy="{y}" r="{r}" fill="#{c}" stroke="#{I}" stroke-width="{w}"/>'
def g(t,a):return f'<g transform="{t}">{a}</g>'
def rot(a,v):return g(f'rotate({a} 50 50)',v)
def at(x,y,k,v):return g(f'translate({x} {y}) scale({k}) translate(-50 -50)',v)
def twin(a):return a+g('translate(100 0) scale(-1 1)',a)
spark=p('M50 5L61 38L94 49L61 60L50 94L39 60L6 49L39 38Z',Y,5)+p('M51 28L56 45L73 49L53 53Z',W)
coin=o(50,50,42,O,6)+o(47,46,36,Y,4)+p('M15 39Q20 14 53 14L43 21Q25 25 15 39',W)+p('M54 20L26 50H42L37 72L68 40H52Z',O,4)
bolt=p('M54 6L18 57H43L33 95L82 36H56L71 6Z',Y,6)+p('M56 10L28 52L49 38L62 10',W)
fuel=rot(-13,p('M16 33L28 28V14H52V28L68 32L84 45V85L78 91H19L13 83V40Z',R,6)+p('M18 44H80V81L73 87H19L38 71H67V48Z',D)+p('M50 29L64 13H83V41L71 32V24H68L62 34Z',C,5)+p('M25 13H55V24H25Z',S,5)+p('M21 65V42L29 37H49L28 47Z',W)+at(51,61,.63,bolt))
def magnet(body,shade):
 return rot(31,p('M12 15H39V57C39 75 61 75 61 57V15H88V57C88 107 12 107 12 57Z',body,6)+p('M17 60Q32 90 58 76Q77 67 76 43H84V59C83 98 22 99 17 60',shade)+twin(p('M12 13H39V36H12Z',W,5)+p('M29 16H36V33H27Z',S))+p('M19 42H26L21 63Z',W))
cash=rot(-14,p('M9 27H91V80H9Z',M,6)+p('M12 55H88V77H12Z','118778')+p('M11 56H89V62H11ZM11 68H89V72H11Z')+p('M21 40H78L86 50H14Z','208471')+p('M41 26H62V81H41Z',Y,4)+p('M45 57H59V77H45Z',O))+at(69,64,.66,coin)+at(20,19,.33,spark)
car=twin(p('M50 18H28L14 45L6 53V78H11V87H29V78H50',R,5)+p('M50 25H30L20 43H50',I)+p('M50 47H18L38 51L50 62V76H11V65L26 67L23 57L14 52Z',D)+p('M9 53L32 56L37 65L10 62Z',W,3))+p('M29 79L34 67H68L74 79ZM16 44L28 20H71L83 44Z')+p('M25 40L32 25H64L46 40Z',C)+p('M25 40L32 25H42Z',W)
spring=p('M33 55L42 66L27 74L54 82L37 91H74L65 82L78 72L59 68L72 56Z',Y,5)+p('M20 92L83 88L88 97H13Z')
shoe=p('M46 12L63 21L80 14L87 61L79 70H11Q4 49 28 44L42 36Z',R,5)+p('M18 51L31 48L43 55L65 39L83 35V58H17Z',D)+p('M10 60L82 55L87 64L79 72H9Z',W,4)+p('M26 43L39 37L51 51L42 57Z',C,3)+p('M40 29L59 35L55 41L37 35ZM45 20L62 25L60 31L42 26Z',W)+p('M14 54Q16 46 26 47L33 55Z',W)
glove=rot(23,p('M24 65L6 47Q4 35 15 37L28 46V16Q32 6 40 14L42 34V8Q50 0 56 10V32L60 15Q67 8 73 18L70 39L78 27Q89 22 89 35L80 63L69 76V91H27Z',Y,5)+p('M27 62Q58 66 81 39L76 60L64 74H31Z',O)+p('M25 68H73V89H25Z',O,5)+p('M33 72H61V80H33Z',W)+p('M30 22L35 14L37 36H31Z',W))
gauntlet=rot(26,p('M17 50L26 20L39 14L47 20L58 12L67 19L77 17L87 32L76 61L63 72V89H21L24 71L7 59V39L18 35L28 47Z',B,6)+p('M32 51L79 30L70 59L56 70H29Z',S)+p('M23 69H68V88H21Z',C,5)+at(51,44,.58,magnet(R,D)))
blast=p('M14 85L4 57L28 66L18 22L48 49L79 13L73 53L97 43L84 77L97 90L6 94Z',Y,5)+p('M22 82L14 70L43 77L55 49L68 73L86 65L75 86Z',W)
wing=twin(p('M50 37L32 17L6 31L20 38L9 68L34 58L43 91H50Z',R,5)+p('M19 61L27 37L44 51L39 56L31 51Z',C)+p('M9 29L31 19L38 26L24 25Z',W))+p('M36 36L49 27L64 36L54 89H45Z',S,4)+o(50,21,12,Y,5)
hook=rot(24,p('M42 23H58V64Q78 72 77 49L67 52L82 22L97 55L88 51Q90 76 66 83L50 94L33 83Q11 77 11 50L2 54L18 23L33 52L23 49Q24 72 42 64Z',M,5)+p('M16 63Q33 79 50 73L80 68L50 90Z','098977')+o(50,16,13,W,5)+o(50,16,5,I))
parts=[car,rot(-17,shoe)+at(20,21,.36,spark),fuel,magnet(V,'44217f')+at(61,12,.32,spark),cash,spring+at(50,37,.94,shoe),gauntlet,blast+at(48,39,.85,rot(-20,shoe)),glove+at(17,17,.32,spark),spring+at(50,37,.72,bolt),wing,hook]

siren=rot(12,p('M18 74L25 29Q50 6 75 29L83 74Z',R,6)+p('M54 69L61 28L73 34L78 69Z',B)+p('M32 34L48 25L36 59H27Z',W)+p('M10 66H90L94 84H6Z',S,6)+p('M12 72H62L21 79H12Z',C)+twin(p('M22 22L5 14L9 28ZM16 42L2 42L6 52Z',Y,3)))
tire=rot(23,p('M22 21Q37 5 69 12C110 20 97 101 48 91Q2 88 11 48Z',S,6)+o(60,51,35,I)+o(60,51,23,Y)+o(60,51,14,O,4)+o(60,51,6,W)+p('M12 43L28 54V64L11 52ZM17 30L33 39L30 48L13 38ZM27 18L42 26L36 33L21 24ZM13 61L27 72L33 84L18 74Z'))
nitro=rot(28,p('M15 65L23 26H35V10H65V26H77L84 65Z',S,6)+p('M27 29H73L76 49H19Z',B)+p('M27 29H44L35 48H23Z',C)+p('M15 53H84V65H15Z',W,5)+p('M24 66H76L63 88L59 76L48 97L40 79L33 85Z',C,4)+at(52,34,.46,bolt))
def shield(a,b):
 return p('M50 6Q67 18 90 16C90 58 81 79 50 95C19 79 10 58 10 16Q33 18 50 6Z',a,6)+p('M50 15L81 24Q80 68 50 85Z',b)+p('M18 22L46 17L25 29L24 51Z',W)
cross=p('M41 27H59V39H73V57H59V71H41V57H27V39H41Z',W,4)
armor=shield(S,'303658')+p('M23 32L50 23L77 32V46L50 38L23 46ZM27 51L50 44L73 51L68 64L50 58L32 64Z',Y,3)+o(50,72,5,W)
fare=at(32,34,.65,coin)+at(65,61,.8,coin)+at(81,17,.28,spark)
# Bottom row of Workshop: fever, fuel + shield, guard, shockwave.
fire=p('M48 3Q83 23 72 48L87 33Q104 76 63 94Q29 105 12 70Q5 52 29 28L28 50Q50 35 48 3Z',R,6)+p('M52 32Q74 57 61 65L77 57Q76 91 48 91Q23 87 26 61L39 70Z',Y)+p('M50 58L60 77L48 89L39 78Z',W)
guard=shield(M,'008780')+p('M21 44L32 34L46 47L68 22L80 32L46 69Z',W,4)
wave=blast+o(50,52,30,V,5)+o(50,52,18,'ff7ad9',4)+at(50,52,.5,spark)
parts += [fire,at(39,45,.83,fuel)+at(72,69,.61,guard),guard,wave]
parts += [fare,siren,blast+at(52,41,.86,tire),nitro,at(42,51,.89,fuel)+at(72,65,.56,o(50,50,42,'13b894',5)+cross),shield('ff6893',D)+cross+at(76,71,.51,coin),armor,magnet(Y,O)+at(55,19,.4,coin)+at(21,47,.33,spark)]
skills=['Taxi_RushFare','Police_SirenBoost','Monster_CrushBoost','Sports_HyperNitro','Fire_HydroCannon','Rescue_Pulse','Tank_CannonBlast','VIP_GoldMagnet']
html='<style>*{margin:0}svg{position:absolute}</style>'
for i,art in enumerate(parts):
 html+=f'<svg width="384" height="384" style="left:{384*(i%4)}px;top:{384*(i//4)}px" viewBox="-14 -14 128 128">{art}</svg>'
with tempfile.TemporaryDirectory() as tmp:
 page=Path(tmp)/'workshop.html'
 page.write_text(html,encoding='utf8')
 subprocess.run(['C:/Program Files/Google/Chrome/Application/chrome.exe','--headless=new','--user-data-dir='+tmp+'/chrome','--window-size=1536,2400','--force-device-scale-factor=1','--hide-scrollbars','--default-background-color=00000000','--screenshot='+tmp+'/tags.png',page.as_uri()],capture_output=True,timeout=50,check=True)
 im=Image.open(tmp+'/tags.png').convert('RGBA').crop((0,0,1536,2304))
 edge=Image.new('RGBA',im.size,'#'+W)
 edge.putalpha(im.getchannel('A').filter(ImageFilter.MaxFilter(17)))
 sheet=Image.alpha_composite(edge,im).resize((512,768),Image.Resampling.LANCZOS)
 sheet.save('Tools/UI/Workshop-preview.png')
 atlas=Image.new('RGBA',(512,512))
 atlas.paste(sheet.crop((0,0,512,512)))
 atlas.save('Assets/Resources/UI/Workshop.png')
 if "--atlas-only" in __import__("sys").argv: raise SystemExit(0)
 for i,name in enumerate(skills):
  x=i%4*128;y=512+i//4*128
  sheet.crop((x,y,x+128,y+128)).save('Assets/Resources/VFX/AutoSkills/'+name+'_Icon.png')

