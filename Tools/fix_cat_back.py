"""修猫背后的两个洞（11-24）：P2 在背上刻了两个小三角，体素加厚后变成穿透外壳的洞，背面看像“两只眼 + 圆尾巴鼻子”的脸。
  Blender -b -P Tools/fix_cat_back.py -- <repaired.glb>
做法：
  1. 删掉背上一块椭圆区域（避开尾巴球）里外壳、内壳、洞壁的所有面 → 剩下外、内两圈边界
  2. 每圈补成面、细分几次；新顶点的 x（前后深度）用这一层周围顶点拟合的二次曲面 x = f(y, z) 求，补出来跟着背的弧度走
  3. 新面的 UV 全指到背上一块奶白色（从 (y,z)=(0,-0.2) 那点的贴图取）
  4. 审计：边界边 / 非流形边必须为 0；通过才覆盖保存（原文件备份成 repaired_orig.glb）
坐标：glb 导入后 +X = 猫的正面（铜钱那面），Z 朝上，模型归一到 ±0.5。"""
import bpy, bmesh, sys, os, shutil
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import numpy as np

SRC = sys.argv[sys.argv.index('--') + 1]
YC, YS, ZC, ZS = -0.035, 0.125, -0.285, 0.06       # 圆角方块：中心 / 半轴（覆盖两个洞和周围一圈褶皱，下沿离尾巴球顶 5 mm）

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=SRC)
o = [x for x in bpy.context.scene.objects if x.type == 'MESH'][0]
bm = bmesh.new(); bm.from_mesh(o.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)    # glTF 导入在 UV 接缝处拆点，先焊上
uvl = bm.loops.layers.uv.active


def ell(p): return abs((p.y - YC) / YS) ** 4 + abs((p.z - ZC) / ZS) ** 4


# 奶白色那点的 UV
bvh = BVHTree.FromBMesh(bm)
hit = bvh.ray_cast(Vector((-2, 0, -0.2)), Vector((1, 0, 0)))
bm.faces.ensure_lookup_table()
f0 = bm.faces[hit[2]]
CREAM = sum((l[uvl].uv for l in f0.loops), Vector((0, 0))) / len(f0.loops)
print('CREAM_UV', tuple(CREAM), 'at x', round(hit[0].x, 4))
print('BEFORE boundary', sum(1 for e in bm.edges if e.is_boundary), 'nonmanifold', sum(1 for e in bm.edges if not e.is_manifold))

# 1. 删面
kill = [f for f in bm.faces if all(v.co.x < 0 for v in f.verts) and sum(ell(v.co) < 1 for v in f.verts) >= 2 and all(v.co.z > -0.348 for v in f.verts)]
print('KILL', len(kill))
bmesh.ops.delete(bm, geom=kill, context='FACES')
bnd = [e for e in bm.edges if e.is_boundary]
loops = []; seen = set()
for e in bnd:
    if e in seen: continue
    st = [e]; grp = []
    while st:
        x = st.pop()
        if x in seen: continue
        seen.add(x); grp.append(x)
        for v in x.verts:
            for y in v.link_edges:
                if y.is_boundary and y not in seen: st.append(y)
    loops.append(grp)
print('LOOPS', [(len(g), round(sum(v.co.x for e in g for v in e.verts) / (2 * len(g)), 4)) for g in loops])
if len(loops) != 2: sys.exit('FAIL 应该正好剩外、内两圈')


from mathutils.geometry import delaunay_2d_cdt
img = next(n.image for m in o.data.materials for n in m.node_tree.nodes if n.type == 'TEX_IMAGE' and n.image)
TW, TH = img.size
PX = np.array(img.pixels[:], dtype=np.float32).reshape(TH, TW, 4)
# 贴图占用：所有 UV 三角形覆盖的像素；在空白处找一块 PS×PS 给补丁
occ = np.zeros((TH // 8, TW // 8), bool)
for fc in bm.faces:
    us = [l[uvl].uv for l in fc.loops]
    x0, x1 = min(u.x for u in us) * TW / 8, max(u.x for u in us) * TW / 8
    y0, y1 = min(u.y for u in us) * TH / 8, max(u.y for u in us) * TH / 8
    occ[max(0, int(y0)):int(y1) + 1, max(0, int(x0)):int(x1) + 1] = True
PS = 12   # 单位 8px = 96 px
spots = [(yy, xx) for yy in range(2, TH // 8 - PS - 2) for xx in range(2, TW // 8 - PS - 2) if not occ[yy - 1:yy + PS + 1, xx - 1:xx + PS + 1].any()]
print('SPOTS', len(spots))
if len(spots) < 2: sys.exit('FAIL 图集没有空位')
used = []


def rbf(P, V):
    """薄板样条：P (n,2) → V (n,k)"""
    n = len(P); d = np.linalg.norm(P[:, None] - P[None], axis=2)
    K = np.where(d > 1e-9, d * d * np.log(d + 1e-12), 0) + 1e-6 * np.eye(n)
    Q = np.hstack([np.ones((n, 1)), P]); A = np.block([[K, Q], [Q.T, np.zeros((3, 3))]])
    c = np.linalg.solve(A, np.vstack([V, np.zeros((3, V.shape[1]))]))
    def f(X):
        dd = np.linalg.norm(X[:, None] - P[None], axis=2)
        return np.hstack([np.where(dd > 1e-9, dd * dd * np.log(dd + 1e-12), 0), np.ones((len(X), 1)), X]) @ c
    return f


def tex(u): return PX[min(TH - 1, max(0, int(u.y * TH))), min(TW - 1, max(0, int(u.x * TW))), :3]


for g in loops:
    # 圈排成环
    ring = []; e0 = g[0]; v = e0.verts[0]; ge = set(g); prev = None
    while True:
        ring.append(v)
        nx = [e for e in v.link_edges if e in ge and e is not prev]
        prev = nx[0]; v = prev.other_vert(v)
        if v is ring[0]: break
    # 周围三环（圈 + 两圈外）的位置和颜色做样本（不含尾巴球：|x| 明显偏离的去掉）
    fr = set(ring); ext = set(ring)
    for _ in range(2):
        fr = {e.other_vert(q) for q in fr for e in q.link_edges} - ext; ext |= fr
    xm = float(np.median([q.co.x for q in ext]))
    S = [q for q in ext if abs(q.co.x - xm) < 0.02]
    Pyz = np.array([[q.co.y, q.co.z] for q in S])
    fx = rbf(Pyz, np.array([[q.co.x] for q in S]))
    fc = rbf(Pyz, np.array([tex(q.link_loops[0][uvl].uv) for q in S]))
    loop2 = [Vector((q.co.y, q.co.z)) for q in ring]
    # 约束 Delaunay：圈 + 圈内 8 mm 网格
    def inside(p):
        c = False
        for i in range(len(loop2)):
            a, b = loop2[i], loop2[i - 1]
            if (a.y > p.y) != (b.y > p.y) and p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x: c = not c
        return c
    pts = list(loop2); edges = [(i, (i + 1) % len(loop2)) for i in range(len(loop2))]
    y0, y1 = min(p.x for p in loop2), max(p.x for p in loop2); z0, z1 = min(p.y for p in loop2), max(p.y for p in loop2)
    ST = 0.022
    for i in range(int((y1 - y0) / ST) + 1):
        for j in range(int((z1 - z0) / ST) + 1):
            p = Vector((y0 + ST * (i + 0.5 * (j & 1)), z0 + ST * j))
            if inside(p) and min((p - q).length for q in loop2) > ST * 0.7: pts.append(p)
    vs2, _, fs2, ov, _, _ = delaunay_2d_cdt(pts, edges, [], 1, 1e-6)
    # 圈点必须原样保留
    X = np.array([[q.x, q.y] for q in vs2]); xs = fx(X)[:, 0]
    by, bz, py, pz = y0 - 0.004, z0 - 0.004, (y1 - y0) + 0.008, (z1 - z0) + 0.008
    sp = next(t for t in spots if all(abs(t[0] - u[0]) > PS + 2 or abs(t[1] - u[1]) > PS + 2 for u in used)); used.append(sp)
    # 贴图补丁
    n = PS * 8; gy = by + (np.arange(n) + .5) / n * py; gz = bz + (np.arange(n) + .5) / n * pz
    G = np.array([[a, b] for b in gz for a in gy]); col = np.clip(fc(G), 0, 1).reshape(n, n, 3)
    r0, c0 = sp[0] * 8, sp[1] * 8
    PX[r0:r0 + n, c0:c0 + n, :3] = col
    bmv = []; ringmap = {}
    for i, q in enumerate(vs2):
        near = min(range(len(loop2)), key=lambda k: (loop2[k] - q).length)
        if (loop2[near] - q).length < 1e-5: bmv.append(ring[near])
        else: bmv.append(bm.verts.new(Vector((xs[i], q.x, q.y))))
    nf = 0
    for tri in fs2:
        ct = sum((vs2[t] for t in tri), Vector((0, 0))) / 3
        if not inside(ct): continue
        fa = [bmv[t] for t in tri]
        if len(set(fa)) < 3: continue
        try: ff = bm.faces.new(fa)
        except ValueError: continue
        ff.smooth = True; nf += 1
        for l in ff.loops:
            p = l.vert.co
            l[uvl].uv = ((c0 + (p.y - by) / py * n) / TW, (r0 + (p.z - bz) / pz * n) / TH)
    print('FILLED', nf, 'ring', len(ring), 'spot', sp, 'xrange', round(xs.min(), 4), round(xs.max(), 4))
img.pixels = PX.reshape(-1).tolist()
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
nb = sum(1 for e in bm.edges if e.is_boundary); nm = sum(1 for e in bm.edges if not e.is_manifold)
deg = sum(1 for x in bm.faces if x.calc_area() < 1e-10)
print('AUDIT boundary', nb, 'nonmanifold', nm, 'degenerate', deg, 'faces', len(bm.faces))
if nb or nm: sys.exit('FAIL')
bv = BVHTree.FromBMesh(bm); gaps = []
for iy in range(13):
    for iz in range(9):
        yy, zz = YC - 0.11 + iy * 0.22 / 12, ZC - 0.05 + iz * 0.1 / 8
        h1 = bv.ray_cast(Vector((-2, yy, zz)), Vector((1, 0, 0)))
        h2 = bv.ray_cast(h1[0] + Vector((1e-4, 0, 0)), Vector((1, 0, 0)))
        gaps.append(h2[0].x - h1[0].x)
print('GAP min mm', round(min(gaps) * 1000, 2), 'max', round(max(gaps) * 1000, 2))
bm.to_mesh(o.data); o.data.update()
for pl in o.data.polygons: pl.use_smooth = True
if o.data.has_custom_normals: bpy.context.view_layer.objects.active = o; o.select_set(True); bpy.ops.mesh.customdata_custom_splitnormals_clear()
orig = os.path.join(os.path.dirname(os.path.abspath(SRC)), 'repaired_orig.glb')
if not os.path.exists(orig): shutil.copy(SRC, orig)
bpy.ops.export_scene.gltf(filepath=SRC, export_format='GLB')
print('SAVED')
