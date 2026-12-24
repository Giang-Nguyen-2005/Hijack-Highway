"""blender -b -P film.py -- <skin> <out dir>   stand, long jump, landing, stand, quick dive, landing: two views side by side"""
import sys, os
HERE = os.path.dirname(os.path.abspath(__file__)).replace('\\', '/'); skin, out, part, parts = (sys.argv[sys.argv.index('--') + 1:] + ['0', '1'])[:4]
exec(open(HERE + '/lib.py').read()); C = "C:/Users/Giang/UnityLearn/HIJACK HIGHWAY/Assets/Art/Characters/"
FILES = dict(skyfang=('Skyfang/Skyfang.fbx', 'Skyfang/Skyfang_Color.png'), ember=('Ember/Ember.fbx', 'Ember/Color_Baked.png'), kitsune=('Kitsune/Kitsune.fbx', 'Kitsune/Color_Baked.png'))
load(C + FILES[skin][0], C + FILES[skin][1]); exec(open(f'{HERE}/{skin}.py').read()); exec(open(HERE + '/stage.py').read())
os.makedirs(out, exist_ok=True); clip = {n.split('_')[1]: f() for n, f, lp in CLIPS}; ride = clip['Riding']; N = len(ride) - 1
JUMP = [curve(list(enumerate(clip['Jumping'])), min(60, i * 60 / 44), False) for i in range(45)]; DIVE = clip['AirDive']; LAND = clip['Hijack']
seq, pos = [], []; y = 0.; roofs = [(0, 0.)]


def add(poses, ease_in, path):
    old = seq[-1] if seq else None
    for i, p in enumerate(poses):
        u = min(1, (i + 1) / ease_in) if old and ease_in else 1; u = u * u * (3 - 2 * u); seq.append(blend(old, p, u)); pos.append(path(i))


def stand(n, start=0): global y; Y = y; add([ride[(start + i) % N] for i in range(n)], 5 if seq else 0, lambda i: V((0, Y, 0)))


def hop(poses, dist, high):
    global y; Y = y; n = len(poses); add(poses, 2, lambda i: V((0, Y - dist * (i + 1) / n, high * 4 * ((i + 1) / n) * (1 - (i + 1) / n)))); y -= dist; roofs.append((len(seq), y)); add(LAND, 1, lambda i: V((0, y, 0)))


stand(100); hop(JUMP, 6.5, 1.5); stand(60); hop(DIVE[:12], 4.5, .5); stand(N - 60 if N < 130 else 80, 0)
a = bake('film', seq, loose=LOOSE, travel=pos); stage(540, 760); ob = bpy.data.objects.new('mover', None); sc.collection.objects.link(ob); arm.parent = ob; body.parent = arm if body.parent is None else body.parent
base = roof.location.copy(); roof.scale[1] = 3.6
for k, (f, yy) in enumerate(roofs[1:]): o = roof.copy(); o.data = roof.data.copy(); o.location = base + V((0, yy, 0)); sc.collection.objects.link(o); o.data.materials[0] = roof.data.materials[0].copy(); next(n for n in o.data.materials[0].node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Base Color'].default_value = [(.50, .08, .05, 1), (.55, .32, .04, 1)][k % 2]
print('FRAMES', len(seq)); camy = 0
for i in range(int(part), len(seq), int(parts)):
    sc.frame_set(i); ob.location = pos[i]; at = V((0, pos[i].y, pos[i].z * .6))
    for v in ('game', 'front'): view(v, at, 4.9); sc.render.filepath = f'{out}/{v}_{i:04d}.png'; bpy.ops.render.render(write_still=True)
