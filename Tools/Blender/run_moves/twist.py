"""How far chest, hips, knees and feet are turned (degrees to her left of straight ahead) in each clip"""
import sys, os
HERE = os.path.dirname(os.path.abspath(__file__)).replace('\\', '/'); skin = sys.argv[-1]
exec(open(HERE + '/lib.py').read()); C = "C:/Users/Giang/UnityLearn/HIJACK HIGHWAY/Assets/Art/Characters/"
FILES = dict(skyfang=('Skyfang/Skyfang.fbx', 'Skyfang/Skyfang_Color.png'), ember=('Ember/Ember.fbx', 'Ember/Color_Baked.png'), kitsune=('Kitsune/Kitsune.fbx', 'Kitsune/Color_Baked.png'))
load(C + FILES[skin][0], C + FILES[skin][1]); exec(open(f'{HERE}/{skin}.py').read())
def yaw(G, n): d = G[MM + n].to_quaternion() @ R[MM + n].to_quaternion().inverted() @ V((0, -1, 0)); return math.degrees(math.atan2(d.x, -d.y))
def wr(a): return (a + 180) % 360 - 180
for n, f, lp in CLIPS:
    ps = f(); step = max(1, len(ps) // 8)
    for i in range(0, len(ps), step):
        G = solve(ps[i]); y = {k: yaw(G, k) for k in ('Hips', 'Spine2', 'Head', 'LeftFoot', 'RightFoot')}
        print('T', n, i, {k: round(v) for k, v in y.items()}, 'chest-hips', round(wr(y['Spine2'] - y['Hips'])), 'head-chest', round(wr(y['Head'] - y['Spine2'])), 'feet-hips', round(wr(y['LeftFoot'] - y['Hips'])), round(wr(y['RightFoot'] - y['Hips'])))
