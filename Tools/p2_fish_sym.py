"""鱼的左右对称修正（Blender 里运行，收尾之后、出 LOD 之前）：
  Blender -b -P Tools/p2_fish_sym.py -- <repaired.glb> <输出.glb> [nomirror]
P2 的鱼：身长沿 Y、头朝 −Y、参考图看到的是 +X 那一侧（贴图清楚），另一侧是 AI 补的（糊、缺花纹）。
  1. 绕 Z 转正：找让左右镜像误差最小的角度（±65°）和左右平移
  2. 沿对称面切开，保留 +X 半边，镜像成整条 → 两侧贴图都清楚、严格对称
  3. 审计：开放边 / 非流形边必须为 0，且镜像后的外形和原来差得不多（外形误差打印出来给人看）
输出一行 SYM {...}"""
import bpy, bmesh, sys, json, math
import numpy as np
from mathutils import Matrix, Vector
argv = sys.argv[sys.argv.index('--') + 1:]
src, dst = argv[0], argv[1]; NOMIRROR = 'nomirror' in argv
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=src)
o = [x for x in bpy.context.scene.objects if x.type == 'MESH'][0]
bpy.context.view_layer.objects.active = o; o.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
RAY = 'ray' in argv
bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=max(o.dimensions) * 1e-6)
if RAY:   # 蝠鲼：参考图正上方 → P2 出的模型立着（身长沿 Z）；转成身长沿 Y、背朝 +X，和普通鱼一致
    bm.transform(Matrix.Rotation(math.radians(-90), 4, 'X') @ Matrix.Rotation(math.radians(90), 4, 'Y'))
P = np.array([tuple(v.co) for v in bm.verts]); c0 = P.mean(0)
Q = (P - c0)[np.random.default_rng(1).choice(len(P), min(1800, len(P)), replace=False)]


def asym(a, dx):
    c, s = math.cos(a), math.sin(a); X = Q[:, 0] * c - Q[:, 1] * s - dx; Y = Q[:, 0] * s + Q[:, 1] * c
    A = np.stack([X, Y, Q[:, 2]], 1); B = A[::6] * [-1, 1, 1]
    return float(np.mean([np.min(((A - b) ** 2).sum(1)) for b in B]))


rng_ = range(-12, 13, 3) if RAY else range(-65, 66, 4)
best = min(((asym(math.radians(d), 0), math.radians(d)) for d in rng_))
a0 = best[1]; dx = 0.0
for st, sh in ((2.0, 0.02), (0.7, 0.008), (0.25, 0.003)):
    cand = [(asym(a0 + math.radians(st * i), dx + sh * j), a0 + math.radians(st * i), dx + sh * j) for i in range(-2, 3) for j in range(-2, 3)]
    err, a0, dx = min(cand)
bm.transform(Matrix.Translation(Vector((-dx, 0, 0))) @ Matrix.Rotation(a0, 4, 'Z') @ Matrix.Translation(Vector(-c0)))
# 尾巴 / 鳍往一侧弯的：沿身长分段求左右中线，平滑后整体移回 x=0（不拉直的话镜像会变成两片尾巴）
P1 = np.array([tuple(v.co) for v in bm.verts]); yb = np.linspace(P1[:, 1].min(), P1[:, 1].max(), 41); mid = []
for i_ in range(40):
    q_ = P1[(P1[:, 1] >= yb[i_]) & (P1[:, 1] <= yb[i_ + 1])]; mid.append(np.median(q_[:, 0]) * 0.5 + (np.percentile(q_[:, 0], 3) + np.percentile(q_[:, 0], 97)) * 0.25 if len(q_) > 8 else np.nan)
mid = np.array(mid); ok_ = ~np.isnan(mid); mid = np.interp(np.arange(40), np.where(ok_)[0], mid[ok_]); pad_ = np.pad(mid, 4, mode='edge'); mid = np.convolve(pad_, np.ones(9) / 9, 'valid'); yc_ = (yb[:-1] + yb[1:]) / 2
if 'nobend' not in argv:
    for v in bm.verts: v.co.x -= float(np.interp(v.co.y, yc_, mid))
print('BEND max', round(float(np.abs(mid).max()), 4))
before = np.array([tuple(v.co) for v in bm.verts])
def mirror(bm0, off):
    """切开 → 镜像 → 焊缝；返回 (bm, 开放边, 非流形边)"""
    bm = bm0.copy(); bm.transform(Matrix.Translation(Vector((-off, 0, 0))))
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=1e-7, plane_co=(0, 0, 0), plane_no=(1, 0, 0), clear_inner=True)
    for v in bm.verts:
        if abs(v.co.x) < 1e-6: v.co.x = 0
    # 整个落在切面上的面：切口上的薄片，去掉
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if all(v.co.x == 0 for v in f.verts)], context='FACES')
    dup = bmesh.ops.duplicate(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:])['geom']
    for v in [x for x in dup if isinstance(x, bmesh.types.BMVert)]: v.co.x = -v.co.x
    bmesh.ops.reverse_faces(bm, faces=[x for x in dup if isinstance(x, bmesh.types.BMFace)])
    bmesh.ops.remove_doubles(bm, verts=[v for v in bm.verts if abs(v.co.x) < 1e-6], dist=2e-6)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bmesh.ops.dissolve_degenerate(bm, dist=1e-6, edges=bm.edges)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    return bm, sum(1 for e_ in bm.edges if e_.is_boundary), sum(1 for e_ in bm.edges if len(e_.link_faces) > 2)


if not NOMIRROR:
    best = None
    for off in (0, 4e-4, -4e-4, 9e-4, -9e-4, 1.5e-3, -1.5e-3, 2.3e-3, -2.3e-3, 3.1e-3, -3.1e-3):
        b2, bd2, nm2 = mirror(bm, off)
        if best is None or bd2 + nm2 < best[1] + best[2]: best = (b2, bd2, nm2, off)
        if bd2 + nm2 == 0: break
    bm = best[0]; print('CUT off', best[3], best[1:3])
bmesh.ops.triangulate(bm, faces=bm.faces)
# 丢掉很小的孤岛（切面碎屑）
bm.verts.index_update()
left = set(bm.faces); comps = []
while left:
    st = [left.pop()]; grp = list(st)
    while st:
        f = st.pop()
        for e in f.edges:
            for g in e.link_faces:
                if g in left: left.remove(g); st.append(g); grp.append(g)
    comps.append(grp)
comps.sort(key=len, reverse=True)
small = [f for g in comps[1:] if len(g) < max(60, len(comps[0]) * 0.02) for f in g]
if small: bmesh.ops.delete(bm, geom=small, context='FACES')
bd = sum(1 for e in bm.edges if e.is_boundary); nm = sum(1 for e in bm.edges if len(e.link_faces) > 2)
after = np.array([tuple(v.co) for v in bm.verts])
def far(A, B): return float(np.max([np.min(((B - p) ** 2).sum(1)) for p in A[::25]])) ** 0.5
rep = {'yaw': round(math.degrees(a0), 1), 'dx': round(dx, 4), 'asym_mm': round(math.sqrt(err) * 1000, 1), 'faces': len(bm.faces), 'boundary': bd, 'nonmanifold': nm, 'comps': [len(g) for g in comps[:5]], 'shape_diff': round(far(before, after), 3) if not NOMIRROR else 0}
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bm.to_mesh(o.data); o.data.update()
for pl in o.data.polygons: pl.use_smooth = True
if o.data.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
RIDGE = next((float(a[6:]) for a in argv if a.startswith('ridge=')), 0)
if RIDGE > 0:
    # 背脊发白（P2 正上方没参考，补成一道白条）：背上 |x| < RIDGE 的贴图换成同一 y 位置、|x|≈1.3·RIDGE 处的颜色，边上过渡
    uvl = bm.loops.layers.uv.active
    img = next(n.image for m in o.data.materials for n in m.node_tree.nodes if n.type == 'TEX_IMAGE' and n.image)
    W_, H_ = img.size; PX = np.array(img.pixels[:], dtype=np.float32).reshape(H_, W_, 4); OUT = PX.copy()
    bm.normal_update()
    smp = [(v.co.y, PX[min(H_ - 1, max(0, int(v.link_loops[0][uvl].uv.y * H_))), min(W_ - 1, max(0, int(v.link_loops[0][uvl].uv.x * W_))), :3]) for v in bm.verts if RIDGE * 1.1 < abs(v.co.x) < RIDGE * 1.7 and v.normal.z > 0.2]
    sy = np.array([a for a, _ in smp]); sc_ = np.array([c for _, c in smp])
    def col_at(y):
        d = np.abs(sy - y); k = np.argsort(d)[:8]; w = np.exp(-(d[k] / 0.03) ** 2) + 1e-4; return np.median(sc_[k], 0) * 0.6 + (sc_[k] * w[:, None]).sum(0) / w.sum() * 0.4
    n_ = 0
    for f in bm.faces:
        if f.normal.z < 0.25 or min(abs(v.co.x) for v in f.verts) > RIDGE * 1.25: continue
        uv = [l[uvl].uv for l in f.loops]; co = [l.vert.co for l in f.loops]
        x0, x1 = int(min(u.x for u in uv) * W_) - 1, int(max(u.x for u in uv) * W_) + 2; y0, y1 = int(min(u.y for u in uv) * H_) - 1, int(max(u.y for u in uv) * H_) + 2
        A = np.array([[uv[1].x - uv[0].x, uv[2].x - uv[0].x], [uv[1].y - uv[0].y, uv[2].y - uv[0].y]])
        if abs(np.linalg.det(A)) < 1e-12: continue
        Ai = np.linalg.inv(A); g0 = col_at(sum(c.y for c in co) / 3)
        for yy in range(max(0, y0), min(H_, y1)):
            for xx in range(max(0, x0), min(W_, x1)):
                b_ = Ai @ np.array([(xx + .5) / W_ - uv[0].x, (yy + .5) / H_ - uv[0].y])
                if b_[0] < -0.08 or b_[1] < -0.08 or b_.sum() > 1.08: continue
                px_ = co[0].x + (co[1].x - co[0].x) * b_[0] + (co[2].x - co[0].x) * b_[1]
                w = min(1, max(0, (RIDGE * 1.25 - abs(px_)) / (RIDGE * 0.4)))
                if w > 0: OUT[yy, xx, :3] = PX[yy, xx, :3] * (1 - w) + g0 * w; n_ += 1
    img.pixels = OUT.reshape(-1).tolist(); print('RIDGE texels', n_)
print('SYM', json.dumps(rep))
if bd or nm: sys.exit('FAIL')
bpy.ops.export_scene.gltf(filepath=dst, export_format='GLB')
