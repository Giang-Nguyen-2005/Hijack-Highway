"""Tests the painted cut-in strips and writes preview.png. See BRIEF.md."""
import os, struct
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
ART = os.path.join(HERE, '../../../Assets/Resources/HighwayUI/CutinsV3')
IDS = ['08_cash_truck', '09_supercars', '10_police_block', '11_gunship', '12_rival_thief', '13_firework_truck', '14_snow_truck', '15_army_truck']
NEED, EXTRA = ['Background', 'Subject', 'Title', 'TitleWon'], ['Foreground', 'Accent']
SIZE = (1024, 344)

done, faults = [], 0
for k in IDS:
    art = {}
    for layer in NEED + EXTRA:
        path = f'{ART}/{k}_{layer}.png'
        if not os.path.exists(path): continue
        im = Image.open(path)
        say = []
        if im.size != SIZE: say.append(f'is {im.size[0]} x {im.size[1]}, must be 1024 x 344')
        if im.mode != 'RGBA' or im.getchannel('A').getextrema()[0] > 0: say.append('has no transparent background')
        if os.path.getsize(path) > 450 * 1024: say.append(f'has {os.path.getsize(path) // 1024} KB, at most 450')
        im = im.convert('RGBA')
        box = im.getchannel('A').point(lambda a: 255 if a > 40 else 0).getbbox()
        if not box: say.append('is empty')
        elif layer.startswith('Title') and im.size == SIZE and (box[2] > 640 or box[1] < 45 or box[3] > 325): say.append(f'reaches {box}, must stay in x 0-620, y 60-315')
        for s in say: print(f'{k}_{layer}.png {s}')
        faults += len(say)
        art[layer] = im
    if not art: print(k, 'not drawn yet'); continue
    gone = [n for n in NEED if n not in art]
    if gone: print(k, 'is not used by the game yet, missing:', ', '.join(gone)); faults += 1
    motion = f'{ART}/{k}_Motion.bytes'
    if os.path.exists(motion):
        b = open(motion, 'rb').read()
        if len(b) < 8 or len(b) != 8 + struct.unpack('<i', b[4:8])[0] * 80: print(f'{k}_Motion.bytes has the wrong length'); faults += 1
    done.append((k, art))

if done:
    sheet = Image.new('RGB', (2100, 390 * len(done)), (120, 150, 170))
    pen = ImageDraw.Draw(sheet)
    for row, (k, art) in enumerate(done):
        for col, title in enumerate(('Title', 'TitleWon')):
            strip = Image.new('RGBA', SIZE)
            for layer in ('Background', 'Subject', 'Foreground', 'Accent', title):
                if layer in art and art[layer].size == SIZE: strip.alpha_composite(art[layer])
            x, y = 13 + col * 1050, row * 390 + 34
            sheet.paste(strip, (x, y), strip)
            pen.text((x, y - 24), f'{k} {title}', fill=(16, 20, 40))
            if col: pen.rectangle((x + 620, y + 180, x + 930, y + 310), outline=(255, 255, 255))
    sheet.save(os.path.join(HERE, 'preview.png'))
    print('preview.png written,', len(done), 'strips')
print('faults:', faults)
