"""Run moves on a rig's own skeleton. Poses are written in the body's terms (out, forward, up; lengths in leg / arm lengths),
so nothing is retargeted: feet point where the pose says. Character faces -Y, her left is +X."""
import bpy, math, os
from mathutils import Vector as V, Quaternion as Q, Matrix as M, Euler
MM = 'mixamorig:'
rad = math.radians


def load(fbx, tex):
    global arm, body, pb, R, W, L, A, SEC
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=fbx)
    arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
    body = max([o for o in bpy.data.objects if o.type == 'MESH'], key=lambda o: len(o.data.vertices))
    if arm.animation_data: arm.animation_data_clear()
    for a in list(bpy.data.actions): bpy.data.actions.remove(a)
    pb = arm.pose.bones
    for b in pb: b.rotation_mode = 'QUATERNION'; b.matrix_basis.identity()
    bpy.context.view_layer.update(); W = arm.matrix_world.copy()
    R = {b.name: W @ b.bone.matrix_local for b in pb}
    h = lambda n: R[MM + n].translation
    L = (h('LeftUpLeg') - h('LeftLeg')).length + (h('LeftLeg') - h('LeftFoot')).length
    A = (h('LeftArm') - h('LeftForeArm')).length + (h('LeftForeArm') - h('LeftHand')).length
    m = bpy.data.materials.new('paint'); m.use_nodes = True; nt = m.node_tree; p = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(tex); nt.links.new(t.outputs[0], p.inputs['Base Color']); p.inputs['Roughness'].default_value = .8
    body.data.materials.clear(); body.data.materials.append(m)
    # loose parts: chains of bones that are not part of the human skeleton
    SEC = []


D0 = dict(hip=(0, 0, 0), hr=(0, 0, 0), sp=(0, 0, 0), hd=(0, 0, 0),           # hip: left, forward, up / rotations: lean forward, tilt to her left, turn to her left
          aL=(.45, 0, -1), aR=(.45, 0, -1), bL=18, bR=18, eL=(.5, -1, 0), eR=(.5, -1, 0),   # arm direction (out, forward, up) in chest space, elbow bend, where the elbow points
          tL=0, tR=0, wL=0, wR=0, cL=25, cR=25,                                              # forearm roll, wrist, finger curl
          fL=(.2, 0, 0), fR=(.2, 0, 0), rL=(0, 10), rR=(0, 10), air=0., sh=0)                # ankle (out, forward, up from flat), foot (toes down, toes out); air 1: legs hang from the hips


def P(base=None, **k):
    d = dict(D0); d.update(base or {}); d.update(k); return d


def flat(p): return [x for k in D0 for x in (p[k] if isinstance(p[k], tuple) else (p[k],))]


def unflat(v):
    o, i = {}, 0
    for k in D0:
        if isinstance(D0[k], tuple): n = len(D0[k]); o[k] = tuple(v[i:i + n]); i += n
        else: o[k] = v[i]; i += 1
    return o


def curve(keys, t, loop):
    """Smooth pass through the keys without stopping at each one (time-aware Catmull-Rom). A key with a third item 0 rests there."""
    T = [k[0] for k in keys]; X = [flat(k[1]) for k in keys]; n = len(keys); per = T[-1] - T[0]
    i = max(0, min(n - 2, next((j for j in range(n - 1) if t <= T[j + 1]), n - 2)))

    def tan(j):
        s = keys[j][2] if len(keys[j]) > 2 else 1.
        if loop and j in (0, n - 1): a, ta, b, tb = X[n - 2], T[n - 2] - per, X[1], T[1]
        elif j in (0, n - 1): return [0.] * len(X[0])
        else: a, ta, b, tb = X[j - 1], T[j - 1], X[j + 1], T[j + 1]
        x, tx = X[j], (T[0] if loop and j == n - 1 else T[j]); o = []
        for p, q, r in zip(a, x, b):
            s1, s2 = (q - p) / (tx - ta), (r - q) / (tb - tx)
            o.append(0. if s1 * s2 <= 0 else s * 2 * s1 * s2 / (s1 + s2))      # no overshoot past a key
        return o
    h = T[i + 1] - T[i]; u = (t - T[i]) / h; m0, m1 = tan(i), tan(i + 1)
    a, b, c, d = 2 * u**3 - 3 * u * u + 1, u**3 - 2 * u * u + u, -2 * u**3 + 3 * u * u, u**3 - u * u
    return unflat([a * p + b * h * v0 + c * q + d * h * v1 for p, q, v0, v1 in zip(X[i], X[i + 1], m0, m1)])


def E3(r): return Q((0, 0, 1), rad(r[2])) @ Q((0, 1, 0), rad(r[1])) @ Q((1, 0, 0), rad(r[0]))   # lean forward is +X for a body facing -Y


def solve(p):
    """World matrices of every human bone for one pose."""
    if "G" in p: return dict(p["G"])
    G = {}; rest = lambda n: R[MM + n]
    def put(n, q, pos): G[MM + n] = M.Translation(pos) @ (q @ rest(n).to_quaternion()).to_matrix().to_4x4()
    hp = rest('Hips').translation + V((p['hip'][0], -p['hip'][1], p['hip'][2])) * L; hq = E3(p['hr']); put('Hips', hq, hp)
    prev, pq, pp = 'Hips', hq, hp; s = [x / 3 for x in p['sp']]
    for n in ('Spine', 'Spine1', 'Spine2'):
        pos = pp + pq @ (rest(n).translation - rest(prev).translation); q = pq @ E3(s); put(n, q, pos); prev, pq, pp = n, q, pos
    cq, cp = pq, pp; h = [x / 2 for x in p['hd']]
    for n in ('Neck', 'Head'):
        pos = pp + pq @ (rest(n).translation - rest(prev).translation); q = pq @ E3(h); put(n, q, pos); prev, pq, pp = n, q, pos
    for s, sg in (('Left', 1), ('Right', -1)):
        k = s[0]; w = lambda v: V((v[0] * sg, -v[1], v[2]))
        # arm
        sr = rest(s + 'Shoulder').translation; spos = cp + cq @ (sr - rest('Spine2').translation); sq = cq @ Q((0, 1, 0), rad(-sg * p['sh'])); put(s + 'Shoulder', sq, spos)
        ur, fr, hr_ = (rest(s + n).translation for n in ('Arm', 'ForeArm', 'Hand')); H = spos + sq @ (ur - sr)
        la, lb = (fr - ur).length, (hr_ - fr).length; b = rad(max(3, p['b' + k])); dist = math.sqrt(la * la + lb * lb + 2 * la * lb * math.cos(b))
        d = (cq @ w(p['a' + k])).normalized(); limb(put, rest, s, ('Arm', 'ForeArm'), H, d, dist, la, lb, cq @ w(p['e' + k]), V((0, 1, 0)))
        fm = G[MM + s + 'ForeArm']; fq = fm.to_quaternion() @ rest(s + 'ForeArm').to_quaternion().inverted(); axis = fq @ (hr_ - fr).normalized()
        fq = Q(axis, rad(sg * p['t' + k])) @ fq; put(s + 'ForeArm', fq, fm.translation); HP = fm.translation + fq @ (hr_ - fr)
        i1, p1, m1 = (rest(s + 'Hand' + n).translation if MM + s + 'Hand' + n in R else None for n in ('Index1', 'Pinky1', 'Middle1'))
        if p1 is None: p1 = rest(s + 'HandRing1').translation if MM + s + 'HandRing1' in R else None
        side = (i1 - p1).normalized() if i1 is not None and p1 is not None else V((0, -1, 0)); hinge = side * -sg     # turning about it folds the fingers to the palm
        straight = (m1 - hr_).normalized().rotation_difference((hr_ - fr).normalized()) if m1 is not None else Q()
        q = fq @ Q().slerp(straight, .8) @ Q(hinge, rad(p['w' + k])); put(s + 'Hand', q, HP)
        for f in ('Thumb', 'Index', 'Middle', 'Ring', 'Pinky'):
            par, pqf, ppos = s + 'Hand', q, HP
            for j in '1234':
                n = s + 'Hand' + f + j
                if MM + n not in R: break
                pos = ppos + pqf @ (rest(n).translation - rest(par).translation); c = p['c' + k] * (.35 if f == 'Thumb' else 1) * (0 if j == '4' else 1)
                pqf = pqf @ Q(hinge, rad(c)); put(n, pqf, pos); par, ppos = n, pos
        # leg
        ur, kr, ar = (rest(s + n).translation for n in ('UpLeg', 'Leg', 'Foot')); H = hp + hq @ (ur - rest('Hips').translation); la, lb = (kr - ur).length, (ar - kr).length
        o, f, u = p['f' + k]; mid = rest('Hips').translation; fl = V((mid.x + sg * o * L, mid.y - f * L, ar.z + u * L))
        hang = hp + hq @ V((sg * o * L, -f * L, ar.z + u * L - mid.z)); T = fl.lerp(hang, p['air']); base = Q().slerp(hq, p['air']); pitch, yaw = p['r' + k]
        # her rest foot already points a little out: turn it from straight ahead
        fd = rest(s + 'ToeBase').translation - ar; y0 = math.atan2(fd.x * sg, -fd.y); ft = base @ Q((0, 0, 1), sg * (rad(yaw) - y0)); knee = base @ (Q((0, 0, 1), sg * rad(yaw * .85)) @ V((0, -1, 0)))
        v = T - H; dist = min(max(v.length, abs(la - lb) + .02), (la + lb) * .995); limb(put, rest, s, ('UpLeg', 'Leg'), H, v.normalized(), dist, la, lb, knee + V((0, 0, .25)) * (1 - p['air']), V((0, -1, 0)))
        F = H + v.normalized() * dist; ax = ft @ Q((0, 0, 1), sg * y0) @ V((1, 0, 0)); fq = Q(ax, rad(pitch)) @ ft; put(s + 'Foot', fq, F)
        tp = F + fq @ fd; tq = Q(ax, rad(-pitch * .45 if p['air'] < .5 and pitch > 0 else pitch * .15)) @ fq; put(s + 'ToeBase', tq, tp)
    return G


def limb(put, rest, s, names, H, d, dist, la, lb, pole, front):
    """Two bones that bend like a hinge: the upper bone rolls so that its own hinge faces the bend, the lower bone only folds."""
    a, b = names; ra, rb = rest(s + a).translation, rest(s + b).translation; end = rest(s + ('Hand' if a == 'Arm' else 'Foot')).translation
    pv = pole - d * pole.dot(d); pv = pv.normalized() if pv.length > 1e-4 else V((0, -1, 0)); c = (la * la + dist * dist - lb * lb) / (2 * la * dist); c = max(-1, min(1, c))
    K = H + d * la * c + pv * la * math.sqrt(1 - c * c); F = H + d * dist
    def frame(u, f): u = u.normalized(); f = (f - u * f.dot(u)).normalized(); return M((u, f, u.cross(f))).transposed()
    qa = (frame(K - H, pv) @ frame(rb - ra, front).transposed()).to_quaternion(); qb = (frame(F - K, pv) @ frame(end - rb, front).transposed()).to_quaternion(); put(s + a, qa, H); put(s + b, qb, K)


def bake(name, poses, fps=30, loop=False, wind=(0, 1.0, 0), loose=None, travel=None):
    """Poses (one per frame) to an action. Loose bones (hair, skirt, tails) trail behind with a small spring."""
    act = bpy.data.actions.new(name); act.use_fake_user = True; ad = arm.animation_data_create(); ad.action = act; n = len(poses); sols = [solve(p) for p in poses]
    order = [b for b in pb]; loose = loose or {}; tip = {}; vel = {}; warm = 45 if loop else 20; prevq = {}
    seq = ([(i % (n - 1), False) for i in range(-warm, 0)] if loop else [(0, False)] * warm) + [(i, True) for i in range(n)]
    for i, rec in seq:
        G = dict(sols[i])
        for b in order:
            if b.name in G: continue
            par = b.parent; base = G[par.name] @ R[par.name].inverted() @ R[b.name] if par else R[b.name].copy()
            key = next((k for k in loose if b.name.startswith(k)), None)
            if key:
                stiff, damp, w, lim = loose[key]; ln = b.bone.length; o = base.translation; ax = base.to_quaternion() @ V((0, 1, 0)); goal = o + ax * ln
                off = (travel[i] if travel else V((0, 0, 0))); cur = tip.get(b.name, goal + off) - off; ve = vel.get(b.name, V((0, 0, 0)))
                for _ in range(4):
                    ve = ve + ((goal - cur) * stiff + V(wind) * w * ln * 12 - ve * damp) / (fps * 4); cur = cur + ve / (fps * 4)
                    dv = (cur - o).normalized(); an = ax.angle(dv, 0)
                    if an > rad(lim): dv = ax.slerp(dv, rad(lim) / an); cur = o + dv * ln; ve *= .6
                    else: cur = o + dv * ln
                tip[b.name], vel[b.name] = cur + off, ve; q = ax.rotation_difference((cur - o).normalized()); base = M.Translation(o) @ (q @ base.to_quaternion()).to_matrix().to_4x4()
            G[b.name] = base
        if not rec: continue
        for b in order:
            par = b.parent; g = W.inverted() @ G[b.name]
            loc = (b.bone.matrix_local.inverted() @ g) if not par else ((par.bone.matrix_local.inverted() @ b.bone.matrix_local).inverted() @ (W.inverted() @ G[par.name]).inverted() @ g)
            q = loc.to_quaternion()
            if b.name in prevq and prevq[b.name].dot(q) < 0: q = -q
            prevq[b.name] = q; b.rotation_quaternion = q; b.keyframe_insert('rotation_quaternion', frame=i, group=b.name)
            if b.name == MM + 'Hips': b.location = loc.translation; b.keyframe_insert('location', frame=i, group=b.name)
    return act


def blend(a, b, u):
    """Between two poses; a pose may also be a set of world matrices taken from a finished clip."""
    if u >= 1: return b
    if 'G' not in a and 'G' not in b: return unflat([x + (y - x) * u for x, y in zip(flat(a), flat(b))])
    ga, gb, G = solve(a), solve(b), {}
    for bn in pb:
        n = bn.name
        if n not in ga or n not in gb: continue
        q = bn.parent.name if bn.parent and bn.parent.name in G else None
        la, lb = ((ga[q].inverted() @ ga[n], gb[q].inverted() @ gb[n]) if q else (ga[n], gb[n])); G[n] = (G[q] if q else M()) @ la.lerp(lb, u)
    return dict(G=G)


def taken(fbx, name, step):
    """World matrices of the human bones, every step-th frame of a take in another file."""
    old = set(bpy.data.objects); fps = bpy.context.scene.render.fps; bpy.context.scene.render.fps = 60; bpy.ops.import_scene.fbx(filepath=fbx); bpy.context.scene.render.fps = fps
    o = next(x for x in bpy.data.objects if x not in old and x.type == 'ARMATURE'); a = next(x for x in bpy.data.actions if x.name.split('|')[-1].split('.')[0] == name); o.animation_data.action = a
    if getattr(a, 'slots', None): o.animation_data.action_slot = a.slots[0]
    for t in o.animation_data.nla_tracks: t.mute = True
    out = []
    for f in range(int(a.frame_range[0]), int(a.frame_range[1]) + 1, step):
        bpy.context.scene.frame_set(f); out.append(dict(G={b.name: (o.matrix_world @ b.matrix).normalized() for b in o.pose.bones if b.name.startswith(MM) and b.name in R}))
    for x in [x for x in bpy.data.objects if x not in old]: bpy.data.objects.remove(x)
    return out


def frames(keys, n, loop=False, layer=None):
    out = []
    for i in range(n + 1):
        p = curve(keys, keys[0][0] + (keys[-1][0] - keys[0][0]) * i / n, loop)
        if layer: layer(p, i / n)
        out.append(p)
    return out
