"""blender -b -P stills.py -- <skin> <out dir> <clip:frame,...>   three views of single poses"""
import sys, os
HERE = os.path.dirname(os.path.abspath(__file__)).replace('\\', '/'); skin, out, pick = sys.argv[sys.argv.index('--') + 1:][:3]
exec(open(HERE + '/lib.py').read()); C = "C:/Users/Giang/UnityLearn/HIJACK HIGHWAY/Assets/Art/Characters/"
FILES = dict(skyfang=('Skyfang/Skyfang.fbx', 'Skyfang/Skyfang_Color.png'), ember=('Ember/Ember.fbx', 'Ember/Color_Baked.png'), kitsune=('Kitsune/Kitsune.fbx', 'Kitsune/Color_Baked.png'))
load(C + FILES[skin][0], C + FILES[skin][1]); exec(open(f'{HERE}/{skin}.py').read()); exec(open(HERE + '/stage.py').read())
os.makedirs(out, exist_ok=True); acts = {n: bake(n, f(), loop=lp, loose=LOOSE) for n, f, lp in CLIPS}; stage(400, 480)
for it in pick.split(','):
    n, f = it.split(':'); a = next(v for k, v in acts.items() if k.endswith(n)); arm.animation_data.action = a
    if getattr(a, 'slots', None): arm.animation_data.action_slot = a.slots[0]
    sc.frame_set(int(f)); roof.hide_render = n in ('Jumping', 'AirDive', 'Falling')
    for v in ('game', 'front', 'side'): view(v); sc.render.filepath = f'{out}/{n}_{int(f):03d}_{v}.png'; bpy.ops.render.render(write_still=True)
