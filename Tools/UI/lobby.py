# The tiles and the map names of the lobby, laid out in HTML and photographed with a transparent ground by headless Chrome.
#   python Tools/UI/lobby.py      (from the project folder)      -> Assets/Resources/UI/Lobby.png, 1660 x 260, 2.5 pixels a point
#   row of tiles: SKINS, GARAGE, MAP, REWARDS, 110 x 98 points each; then the marks: star, empty star, coin, gear, tick, pin (44 x 44)
import os, subprocess, sys, tempfile, base64
from PIL import Image
import numpy as np
W, H, Z = 664, 104, 2.5
FONT = 'Assets/Resources/HighwayUI/BarlowCondensed-ExtraBoldItalic.ttf'
data = lambda p: 'data:' + ('font/ttf' if p.endswith('ttf') else 'image/png') + ';base64,' + base64.b64encode(open(p, 'rb').read()).decode()
INK = '#141a31'
CSS = '''@font-face{font-family:BC;src:url(%s)}*{box-sizing:border-box;margin:0}html,body{background:transparent;overflow:hidden}
body{width:%dpx;height:%dpx;position:relative;font-family:BC;color:#fff;text-transform:uppercase}.a{position:absolute}
.st{-webkit-text-stroke:8px %s;paint-order:stroke fill}.st4{-webkit-text-stroke:4.5px %s;paint-order:stroke fill}''' % (data(FONT), W, H, INK, INK)

def tile(i, name, light, dark, w, dy):
    head = 'bottom:23px' if i == 0 else 'bottom:%dpx' % (24 - dy)
    return f'''<div class="a" style="left:{i*110+8}px;top:20px;width:94px;height:74px"><div class="a" style="inset:0;background:linear-gradient({light} 62%,{dark} 62%);border:3.5px solid {INK};outline:2.5px solid #fff1d8;transform:skewX(-5deg);overflow:hidden"><div class="a" style="inset:0;background-image:radial-gradient(rgba(20,26,49,.2) 26%,transparent 28%);background-size:7px 7px;-webkit-mask:linear-gradient(100deg,transparent 45%,#000)"></div></div>
<div class="a" style="left:50%;width:{w}px;margin-left:-{w/2}px;{head}"><img src="{data('Tools/UI/Lobby/i_'+name.lower()+'.png')}" style="width:100%;display:block"></div>
<div class="a st4" style="left:-8px;right:-8px;bottom:1px;text-align:center;font-size:22px;line-height:1.1;letter-spacing:.3px">{name}</div></div>'''

STAR = 'M0-15L4.5-5.3L15-4.4L7.1 2.6L9.5 13.1L0 7.5L-9.5 13.1L-7.1 2.6L-15-4.4L-4.5-5.3Z'
def mark(k, svg): return f'<svg class="a" style="left:{440+k*44 if k < 5 else 440+(k-5)*44}px;top:{2 if k < 5 else 48}px" width="44" height="44" viewBox="-22 -22 44 44">{svg}</svg>'
marks = [f'<path d="{STAR}" fill="#ffd23c" stroke="{INK}" stroke-width="5" stroke-linejoin="round" paint-order="stroke"/><path d="M-9-3L-3-3.6L0-10L1.6-6" fill="none" stroke="#fff3c0" stroke-width="2"/>',
         f'<path d="{STAR}" fill="#56608a" stroke="{INK}" stroke-width="5" stroke-linejoin="round" paint-order="stroke"/>',
         f'<circle r="16" fill="#ffc42e" stroke="{INK}" stroke-width="4"/><circle r="10.5" fill="#ffe07a"/><path d="M2-8L-5.5 1.5H0L-2.5 8L5.5-1.5H0Z" fill="#d98412"/>',
         f'<path d="M-14 0L-5 9L14-10" fill="none" stroke="{INK}" stroke-width="13" stroke-linejoin="round" stroke-linecap="round"/><path d="M-14 0L-5 9L14-10" fill="none" stroke="#5ee06a" stroke-width="6.5" stroke-linejoin="round" stroke-linecap="round"/>',
         f'<path d="M0 18C-4 9-12 4-12-5A12 12 0 0 1 12-5C12 4 4 9 0 18Z" fill="#e8332c" stroke="{INK}" stroke-width="4" stroke-linejoin="round"/><circle cy="-5" r="4.6" fill="#fff1d8"/>',
         f'<rect x="-13" y="-3" width="26" height="19" rx="3" fill="#fff1d8" stroke="{INK}" stroke-width="4"/><path d="M-7-4V-9A7 7 0 0 1 7-9V-4" fill="none" stroke="{INK}" stroke-width="10"/><path d="M-7-3V-9A7 7 0 0 1 7-9V-3" fill="none" stroke="#fff1d8" stroke-width="4"/><circle cy="5" r="3" fill="{INK}"/>']
body = tile(0, 'Skins', '#38c6a8', '#1f8f78', 98, 0) + tile(1, 'Garage', '#ffc42e', '#e6951a', 92, 2) + tile(2, 'Map', '#46b8f5', '#2482c8', 90, 4) + tile(3, 'Rewards', '#ff7a4a', '#d44e2a', 86, 3)
body += ''.join(mark(k, m) for k, m in enumerate(marks))
with tempfile.TemporaryDirectory() as d:
    open(d + '/l.html', 'w', encoding='utf8').write(f'<!DOCTYPE html><meta charset=utf-8><style>{CSS}</style><body>{body}</body>')
    subprocess.run(['C:/Program Files/Google/Chrome/Application/chrome.exe', '--headless=new', '--user-data-dir=' + d + '/chrome', f'--force-device-scale-factor={Z}',
        f'--window-size={W},{H+90}', '--hide-scrollbars', '--default-background-color=00000000', '--screenshot=' + d + '/l.png', 'file:///' + d.replace('\\', '/') + '/l.html'], timeout=50, capture_output=True)
    im = Image.open(d + '/l.png').convert('RGBA').crop((0, 0, int(W*Z), int(H*Z)))
a = np.asarray(im).copy(); a[a[..., 3] == 0, :3] = (20, 26, 49)            # filtering finds no light rim
Image.fromarray(a).save('Assets/Resources/UI/Lobby.png', optimize=True); print(im.size)
