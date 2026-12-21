# Rebake Ember_LowPoly's colour from the smooth Ember_Mesh (run ember_lowpoly.py and ember_regrade.py first).
# The decimated mesh kept the Meshy UVs, so big triangles stretched across colour borders (smudges) and many
# faces sampled the same texels. This gives Ember_LowPoly a fresh non-overlapping UV (Smart UV Project, as the
# first UV layer so Unity reads it as UV0) and bakes the regraded colour onto it as Color_Baked.png.
# The old UVMap is kept as the second layer and Color_LowPoly.png is not touched.
import bpy, os

DIR = r"C:\Users\Giang\UnityLearn\HIJACK HIGHWAY\Assets\Art\Characters\Ember"
SIZE = 4096                # Unity can import it at 2048 (Max Size) and still be sharper than a 2048 bake
ISLAND_MARGIN = 0.004      # ~16 px between islands at 4096
BAKE_MARGIN = 16           # px of edge padding (dilation) so mipmaps in Unity do not pull in the background
EXTRUSION, RAY = 0.03, 0.08

L = bpy.data.objects['Ember_LowPoly']
S = bpy.data.objects['Ember_Mesh']
ARM = bpy.data.objects['Ember_Armature']


def new_uv():
    me = L.data
    if 'UV_Bake' in me.uv_layers:
        me.uv_layers.remove(me.uv_layers['UV_Bake'])
    old = me.uv_layers[0]
    old.name = 'UVMap_Meshy'
    bake = me.uv_layers.new(name='UV_Bake')
    # Move UV_Bake to slot 0: rebuild the Meshy copy after it.
    data = [d.uv.copy() for d in old.data]
    me.uv_layers.remove(old)
    keep = me.uv_layers.new(name='UVMap_Meshy')
    for d, uv in zip(keep.data, data):
        d.uv = uv
    me.uv_layers.active = me.uv_layers['UV_Bake']
    me.uv_layers['UV_Bake'].active_render = True
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    L.hide_set(False)
    bpy.context.view_layer.objects.active = L
    L.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=1.4, island_margin=ISLAND_MARGIN, area_weight=0.0,
                             correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.pack_islands(rotate=True, rotate_method='ANY', scale=True, margin_method='FRACTION',
                            margin=ISLAND_MARGIN, shape_method='CONCAVE')
    bpy.ops.object.mode_set(mode='OBJECT')
    return [u.name for u in me.uv_layers]


def uv_overlap_report(res=512):
    """Rasterise UV triangles coarsely; count cells hit by more than one face."""
    import numpy as np
    me = L.data
    uv = me.uv_layers['UV_Bake'].data
    grid = np.zeros((res, res), dtype=np.int32)
    out = 0
    for p in me.polygons:
        pts = [uv[i].uv for i in p.loop_indices]
        xs = [q.x for q in pts]; ys = [q.y for q in pts]
        if min(xs) < 0 or max(xs) > 1 or min(ys) < 0 or max(ys) > 1:
            out += 1
        cx = sum(xs) / len(xs); cy = sum(ys) / len(ys)
        grid[min(res - 1, int(cy * res)), min(res - 1, int(cx * res))] += 1
    used = (grid > 0).sum()
    return dict(faces=len(me.polygons), outside_0_1=out, centre_cells=int(used), coverage_hint=round(used / res / res, 3))


def _targets(img):
    """An active, selected image node with img in every material of the low-poly mesh (lens too)."""
    nodes = []
    for slot in L.material_slots:
        nt = slot.material.node_tree
        t = nt.nodes.get('EM_BakeTarget') or nt.nodes.new('ShaderNodeTexImage')
        t.name = 'EM_BakeTarget'; t.image = img; t.location = (-700, -300)
        for n in nt.nodes:
            n.select = False
        t.select = True; nt.nodes.active = t
        nodes.append((nt, t))
    return nodes


def _image(name, fill=None):
    img = bpy.data.images.get(name) or bpy.data.images.new(name, SIZE, SIZE, alpha=False)
    if tuple(img.size) != (SIZE, SIZE):
        img.scale(SIZE, SIZE)
    if fill is not None:
        import numpy as np
        img.pixels.foreach_set(np.tile(np.array(fill, dtype=np.float32), SIZE * SIZE))
    img.filepath_raw = os.path.join(DIR, name + '.png'); img.file_format = 'PNG'
    return img


def _run_bake(img, kind, selected, extrusion=EXTRUSION, ray=RAY, margin=BAKE_MARGIN):
    sc = bpy.context.scene
    saved = dict(engine=sc.render.engine, pose=ARM.data.pose_position, hideS=S.hide_get(), hrS=S.hide_render, hrL=L.hide_render)
    nodes = _targets(img)
    try:
        sc.render.engine = 'CYCLES'
        sc.cycles.samples = 16
        ARM.data.pose_position = 'REST'
        L.hide_render = False
        if selected:
            S.hide_set(False); S.hide_render = False
        for o in bpy.context.view_layer.objects:
            o.select_set(False)
        if selected:
            S.select_set(True)
        L.select_set(True)
        bpy.context.view_layer.objects.active = L
        bk = sc.render.bake
        bk.use_selected_to_active = selected; bk.use_cage = False
        bk.cage_extrusion = extrusion; bk.max_ray_distance = ray
        bk.margin = margin; bk.margin_type = 'EXTEND'
        bk.use_pass_direct = False; bk.use_pass_indirect = False; bk.use_pass_color = True
        bk.target = 'IMAGE_TEXTURES'
        bpy.ops.object.bake(type=kind)
    finally:
        for nt, t in nodes:
            nt.nodes.remove(t)
        sc.render.engine = saved['engine']
        ARM.data.pose_position = saved['pose']
        S.hide_set(saved['hideS']); S.hide_render = saved['hrS']; L.hide_render = saved['hrL']
    return img


def bake(name='Color_Baked', extrusion=EXTRUSION, ray=RAY, fill=None, margin=BAKE_MARGIN, save=True):
    """Project the smooth mesh's regraded colour onto UV_Bake (selected-to-active)."""
    smat = S.material_slots[0].material
    stex = next(n for n in smat.node_tree.nodes if n.type == 'TEX_IMAGE')
    sold = stex.image
    # Source shows the regraded colours (Color_LowPoly.png shares Ember_Mesh's Meshy UV layout).
    stex.image = bpy.data.images.load(os.path.join(DIR, 'Color_LowPoly.png'), check_existing=True)
    img = _image(name, fill)
    try:
        _run_bake(img, 'DIFFUSE', True, extrusion, ray, margin)
    finally:
        stex.image = sold
    if save:
        img.save()
    return img


def bake_self(name='EM_SelfTransfer'):
    """Copy Color_LowPoly from the low-poly mesh's own Meshy UVs onto UV_Bake (no projection, so no
    wrong-layer hits, but the old stretching where faces cross colour borders)."""
    src = bpy.data.images.load(os.path.join(DIR, 'Color_LowPoly.png'), check_existing=True)
    img = _image(name)
    temp = []
    for slot in L.material_slots:
        nt = slot.material.node_tree
        out = next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL')
        old = out.inputs['Surface'].links[0].from_socket if out.inputs['Surface'].is_linked else None
        uvn = nt.nodes.new('ShaderNodeUVMap'); uvn.uv_map = 'UVMap_Meshy'
        tx = nt.nodes.new('ShaderNodeTexImage'); tx.image = src
        em = nt.nodes.new('ShaderNodeEmission')
        nt.links.new(uvn.outputs['UV'], tx.inputs['Vector'])
        nt.links.new(tx.outputs['Color'], em.inputs['Color'])
        nt.links.new(em.outputs['Emission'], out.inputs['Surface'])
        temp.append((nt, out, old, (uvn, tx, em)))
    try:
        _run_bake(img, 'EMIT', False)
    finally:
        for nt, out, old, ns in temp:
            for n in ns:
                nt.nodes.remove(n)
            if old:
                nt.links.new(old, out.inputs['Surface'])
    return img


def bake_hybrid(name='Color_Baked', extrusion=0.012, ray=0.03):
    """Short-range projection (stops rays at the wrong layer, e.g. skin under a hair lock); texels the
    short rays miss fall back to the self-transfer copy."""
    import numpy as np
    selfimg = bake_self()
    proj = bake(name, extrusion, ray, margin=0, save=False)     # Cycles writes black where a ray misses
    a = np.array(proj.pixels[:], dtype=np.float32).reshape(-1, 4)
    b = np.array(selfimg.pixels[:], dtype=np.float32).reshape(-1, 4)
    miss = a[:, :3].sum(1) < 0.004                              # misses and the space between islands
    a[miss] = b[miss]
    proj.pixels.foreach_set(a.ravel())
    proj.update(); proj.save()
    return int(miss.sum()), a.shape[0]


def use_baked(name='Color_Baked'):
    """Point the low-poly material's base colour at the baked image (UV_Bake), drop the temp node."""
    nt = L.material_slots[0].material.node_tree
    tmp = nt.nodes.get('EM_BakeTarget')
    if tmp:
        nt.nodes.remove(tmp)
    tex = next(n for n in nt.nodes if n.type == 'TEX_IMAGE')
    tex.image = bpy.data.images[name]
    tex.image.reload()


# ---------- head clean-up after bake_hybrid ----------
# The decimated head still showed smudges: eyelashes and eye whites streaked (several thin layers in the
# eye area), and hair/strap borders smeared because merged faces straddle both colours. The face area was
# protected from decimation (ember_lowpoly.py LP_Protect), so its own Meshy UVs are exact there: copy it
# from Color_LowPoly. Everywhere else on the head, give each face one flat colour (the dominant cluster
# of what the bake put inside it), so colour borders follow the facets.
FACE_BOX = dict(z=(1.40, 1.60), y_max=-0.03, x_abs=0.11)
HEAD_Z = 1.36
DILATE = 10


def _face_id_map():
    import numpy as np
    me = L.data
    uv = me.uv_layers['UV_Bake'].data
    me.calc_loop_triangles()
    ids = np.full((SIZE, SIZE), -1, dtype=np.int32)
    for t in me.loop_triangles:
        P = np.array([uv[i].uv[:] for i in t.loops]) * SIZE
        x0, y0 = np.clip(np.floor(P.min(0)).astype(int), 0, SIZE)
        x1, y1 = np.clip(np.ceil(P.max(0)).astype(int) + 1, 0, SIZE)
        if x1 <= x0 or y1 <= y0:
            continue
        xs, ys = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
        a, b, c = P
        d = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(d) < 1e-12:
            continue
        l1 = ((b[1] - c[1]) * (xs - c[0]) + (c[0] - b[0]) * (ys - c[1])) / d
        l2 = ((c[1] - a[1]) * (xs - c[0]) + (a[0] - c[0]) * (ys - c[1])) / d
        m = (l1 >= -1e-4) & (l2 >= -1e-4) & (1 - l1 - l2 >= -1e-4)
        ids[y0:y1, x0:x1][m] = t.polygon_index
    inside = ids >= 0
    for _ in range(DILATE):                       # grow each island into its gutter
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            sh = np.roll(ids, (dy, dx), axis=(0, 1))
            fill = (ids < 0) & (sh >= 0)
            ids[fill] = sh[fill]
    return ids, inside


def _kmeans(x, k=6, it=12):
    import numpy as np
    rng = np.random.default_rng(1)
    c = x[rng.choice(len(x), k, replace=False)]
    for _ in range(it):
        lab = ((x[:, None, :] - c[None]) ** 2).sum(2).argmin(1)
        for j in range(k):
            if (lab == j).any():
                c[j] = x[lab == j].mean(0)
    return c


def fix_head(name='Color_Baked'):
    import numpy as np
    me = L.data
    lens = {i for i, m in enumerate(me.materials) if m and m.name == 'Ember_Lens'}
    face, flat = set(), set()
    for p in me.polygons:
        c = p.center
        if p.material_index in lens:
            continue
        if FACE_BOX['z'][0] < c.z < FACE_BOX['z'][1] and c.y < FACE_BOX['y_max'] and abs(c.x) < FACE_BOX['x_abs']:
            face.add(p.index)
        elif c.z > HEAD_Z:
            flat.add(p.index)
    img = bpy.data.images[name]
    px = np.array(img.pixels[:], dtype=np.float32).reshape(SIZE, SIZE, 4)
    selfimg = bake_self()
    sp = np.array(selfimg.pixels[:], dtype=np.float32).reshape(SIZE, SIZE, 4)
    ids, inside = _face_id_map()
    fm = np.isin(ids, list(face))
    px[fm] = sp[fm]
    flat_mask = np.isin(ids, list(flat))
    pal = _kmeans(px[flat_mask & inside][::7, :3].copy())
    flat_ids = ids[flat_mask]
    cols = px[flat_mask][:, :3]
    lab = ((cols[:, None, :] - pal[None]) ** 2).sum(2).argmin(1)
    ins = inside[flat_mask]
    out = cols.copy()
    order = np.argsort(flat_ids, kind='stable')
    fid_s = flat_ids[order]; lab_s = lab[order]; col_s = cols[order]; ins_s = ins[order]
    starts = np.flatnonzero(np.r_[True, fid_s[1:] != fid_s[:-1]])
    ends = np.r_[starts[1:], len(fid_s)]
    res = np.empty_like(col_s)
    for s, e in zip(starts, ends):
        li = lab_s[s:e][ins_s[s:e]] if ins_s[s:e].any() else lab_s[s:e]
        win = np.bincount(li, minlength=len(pal)).argmax()
        sel = (lab_s[s:e] == win) & ins_s[s:e]
        res[s:e] = col_s[s:e][sel].mean(0) if sel.any() else pal[win]
    out[order] = res
    tmp = px[flat_mask]; tmp[:, :3] = out; px[flat_mask] = tmp
    img.pixels.foreach_set(px.ravel())
    img.update(); img.save()
    bpy.data.images.remove(selfimg)
    return len(face), len(flat)
