"""鱼的贴图：把严格侧面的水粉参考图正交投影到对称模型上（Blender 里运行，p2_fish_sym 之后、p2_lods 之前）：
  Blender -b -P Tools/p2_fish_project.py -- <sym.glb> <参考图 image.png> <输出.glb> <输出 albedo.png>
鱼左右严格对称（x=0 是对称面，头朝 −Y，参考图鱼头朝左 = 看 +X 侧）。两侧共用同一张图，所以 2048 像素全给一侧，密度很高。
  1. 抠参考图的鱼（白底 → 前景掩码），背景用边缘颜色向外扩（轮廓对不准时不会露白边）
  2. 配准：先按包围盒对齐，再逐列（沿身长）把模型的上下轮廓对到图上的上下轮廓（平滑后），轮廓差不多严丝合缝
  3. 侧面看不见的面（被胸鳍 / 翼挡住的身体）：用“去掉鳍的补全图”（图集下半张）—— 不会在鳍底下再印一片鳍
  4. 顶点色：R = 薄度（1 = 鳍，0 = 身子；材质里做透光），G = 自发光（由 glow.json 指定的颜色范围，没有就 0）
输出一行 PROJ {...}（轮廓重合度 IoU 等）"""
import bpy, bmesh, sys, json, os, math
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
argv = sys.argv[sys.argv.index('--') + 1:]
src, ref, dst, alb = argv[:4]
BELLY = next((x.split('=', 1)[1] for x in argv[4:] if x.startswith('belly=')), None)   # 11-28 鳐：参考图是俯视图，左右两面投的是同一张 → 肚皮那面（x<0）也画了眼睛（用户：怎么四只眼）。给了肚皮图就让 x<0 的面全用它
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=src)
o = [x for x in bpy.context.scene.objects if x.type == 'MESH'][0]; bpy.context.view_layer.objects.active = o; o.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bmW = bmesh.new(); bmW.from_mesh(o.data); bmesh.ops.remove_doubles(bmW, verts=bmW.verts, dist=max(o.dimensions) * 1e-6); bmW.to_mesh(o.data); bmW.free()   # glTF 导入会在旧 UV 接缝拆点，先焊上
img = bpy.data.images.load(os.path.abspath(ref)); W, H = img.size
I = np.array(img.pixels[:], dtype=np.float32).reshape(H, W, img.channels)[..., :3]          # 行 0 = 图的下边
k0 = max(1, int(round(W / 2100)))
if k0 > 1: I = I[:H // k0 * k0, :W // k0 * k0].reshape(H // k0, k0, W // k0, k0, 3).mean((1, 3)); H, W = I.shape[:2]
# ── 前景掩码 ──
bg = np.median(np.concatenate([I[:20].reshape(-1, 3), I[-20:].reshape(-1, 3), I[:, :20].reshape(-1, 3), I[:, -20:].reshape(-1, 3)]), 0)
d = np.abs(I - bg).max(-1); fg = d > 0.045
def dil(m, n):
    for _ in range(n): m = m | np.roll(m, 1, 0) | np.roll(m, -1, 0) | np.roll(m, 1, 1) | np.roll(m, -1, 1)
    return m
def ero(m, n): return ~dil(~m, n)
# 填洞：从边界泛洪的才是背景（白肚皮不会被抠掉）
small = fg[::2, ::2]; small = dil(small, 3); back = np.zeros_like(small); back[0] = back[-1] = True; back[:, 0] = back[:, -1] = True; back &= ~small
for _ in range(4000):
    nb = (back | np.roll(back, 1, 0) | np.roll(back, -1, 0) | np.roll(back, 1, 1) | np.roll(back, -1, 1)) & ~small
    if (nb == back).all(): break
    back = nb
m = ~back; m = ero(m, 3); M = np.repeat(np.repeat(m, 2, 0), 2, 1)[:H, :W]
ys, xs = np.where(M); x0, x1, y0, y1 = xs.min(), xs.max(), ys.min(), ys.max()


def fill_out(img_, mask, n=0):
    """掩码外用金字塔（push-pull）填满：先逐级缩小求平均，再逐级放大回填 —— 轮廓外全是边缘颜色的平滑延伸"""
    def down(A, K):
        h, w = (A.shape[0] + 1) // 2, (A.shape[1] + 1) // 2; P = np.zeros((h * 2, w * 2, 3), np.float32); Q = np.zeros((h * 2, w * 2), np.float32); P[:A.shape[0], :A.shape[1]] = A * K[..., None]; Q[:K.shape[0], :K.shape[1]] = K
        s4 = P.reshape(h, 2, w, 2, 3).sum((1, 3)); k4 = Q.reshape(h, 2, w, 2).sum((1, 3)); return s4 / np.maximum(k4, 1e-6)[..., None], np.minimum(k4, 1)
    def rec(A, K):
        if min(A.shape[:2]) <= 2 or K.min() > 0.999: return A if K.min() > 0 else np.where(K[..., None] > 0, A, (A * K[..., None]).sum((0, 1)) / max(K.sum(), 1e-6))
        a2, k2 = down(A, K); f = rec(a2, k2); up = np.repeat(np.repeat(f, 2, 0), 2, 1)[:A.shape[0], :A.shape[1]]
        up = (up + np.roll(up, 1, 0) + np.roll(up, -1, 0) + np.roll(up, 1, 1) + np.roll(up, -1, 1)) / 5
        return A * K[..., None] + up * (1 - K[..., None])
    return rec(img_.astype(np.float32), mask.astype(np.float32))


INNER = ero(M, 3)                      # 边缘 3 像素是抗锯齿的白边，不用
# 参考图在鱼外沿画的一圈奶白描边（浅色鱼最明显）：轮廓内侧一条带里，比鱼身中位亮度亮得多的像素踢出取色范围，
# 后面 fill_out 会用更里面的颜色把它们补上（深色鱼没有这种像素，不受影响）
_band = INNER & ~ero(INNER, max(4, int(0.022 * (x1 - x0)))); _lum = I.mean(-1)
if _band.any():
    _mid = np.median(_lum[ero(INNER, max(5, int(0.03 * (x1 - x0))))]) if ero(INNER, max(5, int(0.03 * (x1 - x0)))).any() else np.median(_lum[INNER])
    _rim = _band & (_lum > _mid + 0.14) & (I.max(-1) - I.min(-1) < 0.14) & (np.abs(I - bg).max(-1) < 0.22)   # 必须还接近纸白：眼睛周围那圈浅环、白肚皮不算描边
    print('RIM texels', int(_rim.sum())); INNER = INNER & ~_rim
INNER[:, :int(x0 + 0.1 * (x1 - x0))] &= ~dil(d[:, :int(x0 + 0.1 * (x1 - x0))] < 0.06, 2)   # 嘴缝里露出来的纸白：剔掉，用旁边的颜色补
# ── 配准：模型侧面剪影 ↔ 参考图剪影，轮廓点薄板样条（整体平滑形变，不会把身体扯成波浪）──
me = o.data; V = np.array([v.co[:] for v in me.vertices]); ymin, ymax, zmin, zmax = V[:, 1].min(), V[:, 1].max(), V[:, 2].min(), V[:, 2].max()
me.calc_loop_triangles(); T = np.array([t.vertices[:] for t in me.loop_triangles])
GS = 420; gw = GS; gh = int(GS * (zmax - zmin) / (ymax - ymin)) + 2
def raster(pts):
    m_ = np.zeros((gh, gw), bool)
    for t in T:
        q = pts[t]; ax, bx = int(max(0, math.floor(q[:, 0].min()))), int(min(gw - 1, math.ceil(q[:, 0].max()))); ay, by = int(max(0, math.floor(q[:, 1].min()))), int(min(gh - 1, math.ceil(q[:, 1].max())))
        if bx < ax or by < ay: continue
        X, Y = np.meshgrid(np.arange(ax, bx + 1), np.arange(ay, by + 1)); den = (q[1, 1] - q[2, 1]) * (q[0, 0] - q[2, 0]) + (q[2, 0] - q[1, 0]) * (q[0, 1] - q[2, 1])
        if abs(den) < 1e-9: continue
        w0 = ((q[1, 1] - q[2, 1]) * (X - q[2, 0]) + (q[2, 0] - q[1, 0]) * (Y - q[2, 1])) / den; w1 = ((q[2, 1] - q[0, 1]) * (X - q[2, 0]) + (q[0, 0] - q[2, 0]) * (Y - q[2, 1])) / den
        m_[ay:by + 1, ax:bx + 1] |= (w0 >= -.01) & (w1 >= -.01) & (1 - w0 - w1 >= -.01)
    return m_
MP = np.stack([(V[:, 1] - ymin) / (ymax - ymin) * (gw - 1), (V[:, 2] - zmin) / (zmax - zmin) * (gh - 1)], 1)
mm = raster(MP)
def contour(mask):
    c = mask & ~ero(mask, 1) if mask.any() else mask; yy, xx = np.where(c); n = np.zeros((len(xx), 2))
    # 外法线：剪影模糊后的梯度
    f = mask.astype(np.float32)
    for _ in range(6): f = (f + np.roll(f, 1, 0) + np.roll(f, -1, 0) + np.roll(f, 1, 1) + np.roll(f, -1, 1)) / 5
    gy, gx = np.gradient(f); n = -np.stack([gx[yy, xx], gy[yy, xx]], 1); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-6)
    return np.stack([xx, yy], 1).astype(float), n
pad0 = np.zeros((mm.shape[0] + 4, mm.shape[1] + 4), bool); pad0[2:-2, 2:-2] = mm; mc, mn = contour(pad0); mc -= 2
k_ = max(1, int((x1 - x0) / 420)); Ms = M[::k_, ::k_]; Mp = np.zeros((Ms.shape[0] + 4, Ms.shape[1] + 4), bool); Mp[2:-2, 2:-2] = Ms; ic, in_ = contour(Mp); ic = (ic - 2) * k_
U = float(x1 - x0)                                   # 归一：都除以图上鱼长
sel = np.random.default_rng(2).permutation(len(mc))[:360]; A = mc[sel] / (gw - 1); A[:, 1] *= (gw - 1) / (gw - 1); An = mn[sel]
Bp = (ic - [x0, y0]) / U
# 初始：同比例，竖直按包围盒中心
A0 = np.stack([A[:, 0], A[:, 1] - A[:, 1].mean() + Bp[:, 1].mean()], 1); shift = np.array([0, Bp[:, 1].mean() - A[:, 1].mean()])
cur = A0.copy()
def tps_fit(P, Q, lam):
    n = len(P); d = np.linalg.norm(P[:, None] - P[None], axis=2); K = np.where(d > 0, d * d * np.log(d + 1e-12), 0) + lam * np.eye(n); G = np.hstack([np.ones((n, 1)), P])
    return np.linalg.solve(np.block([[K, G], [G.T, np.zeros((3, 3))]]), np.vstack([Q, np.zeros((3, 2))]))
def tps_eval(P, c, X):
    out_ = np.empty((len(X), 2))
    for i in range(0, len(X), 4000):
        x = X[i:i + 4000]; d = np.linalg.norm(x[:, None] - P[None], axis=2); out_[i:i + 4000] = np.hstack([np.where(d > 0, d * d * np.log(d + 1e-12), 0), np.ones((len(x), 1)), x]) @ c
    return out_
coef = None
for lam in (3.0, 3.0, 1.0, 1.0, 0.3, 0.3, 0.1, 0.1, 0.05, 0.05, 0.03, 0.03):
    d2 = ((cur[:, None] - Bp[None]) ** 2).sum(2) + 0.004 * (1 - An @ in_.T)          # 距离 + 法线要一致（鳍尖不会对到身体上）
    j = d2.argmin(1); tgt = Bp[j]; dist_ = np.linalg.norm(tgt - cur, axis=1); lim = max(0.012, np.percentile(dist_, 90)); w = np.minimum(1, lim / np.maximum(dist_, 1e-9))
    tgt = cur + (tgt - cur) * w[:, None]; coef = tps_fit(A0, tgt, lam); cur = tps_eval(A0, coef, A0)
def to_px(y, z):
    X = np.stack([(np.asarray(y) - ymin) / (ymax - ymin), (np.asarray(z) - zmin) / (zmax - zmin) * (gh - 1) / (gw - 1) + shift[1]], 1); q = tps_eval(A0, coef, X); return q[:, 0] * U + x0, q[:, 1] * U + y0
px_all = np.stack(to_px(V[:, 1], V[:, 2]), 1)
# 重合度：形变后的模型剪影 vs 参考图
gx_ = (px_all - [x0, y0]) / U * (gw - 1); hh = int((y1 - y0) / U * (gw - 1)) + 2; gh = max(gh, hh + 2); warped = raster(gx_)
ii, jj = np.meshgrid(np.arange(gw), np.arange(gh)); sx = np.clip((ii / (gw - 1) * U + x0).astype(int), 0, W - 1); sy = np.clip((jj / (gw - 1) * U + y0).astype(int), 0, H - 1); inside_ = jj / (gw - 1) * U + y0 < H; mi = M[sy, sx] & inside_
iou_i = (warped & mi).sum() / max(1, (warped | mi).sum())
# ── 眼睛：参考图头部（前 34%）里最深的一团 = 瞳孔；模型上这一圈的鼓包 / 凹坑抹平（否则斜看瞳孔会变形）──
lum = I.mean(-1); hx = int(x0 + 0.34 * (x1 - x0)); sub = INNER[:, x0:hx]; L_ = lum[:, x0:hx]; thr = np.percentile(L_[sub], 1.2)
dk = sub & (L_ <= thr + 0.03); lab = np.zeros(dk.shape, int); best = None; todo = list(zip(*np.where(dk))); cnt = 0; seen_ = np.zeros(dk.shape, bool)
for yy_, xx_ in todo:
    if seen_[yy_, xx_]: continue
    st_ = [(yy_, xx_)]; seen_[yy_, xx_] = True; g_ = []
    while st_:
        a_, b_ = st_.pop(); g_.append((a_, b_))
        for u_, v_ in ((a_ + 1, b_), (a_ - 1, b_), (a_, b_ + 1), (a_, b_ - 1)):
            if 0 <= u_ < dk.shape[0] and 0 <= v_ < dk.shape[1] and dk[u_, v_] and not seen_[u_, v_]: seen_[u_, v_] = True; st_.append((u_, v_))
    g_ = np.array(g_); sz = len(g_); ext = g_.max(0) - g_.min(0) + 1; fillr = sz / (ext[0] * ext[1]); asp = min(ext) / max(ext)
    sc_ = sz * (fillr > 0.45) * (asp > 0.55)
    if best is None or sc_ > best[0]: best = (sc_, g_[:, 1].mean() + x0, g_[:, 0].mean(), max(ext) / 2)
EYE = None
EYE_RING = 0
_ej = os.path.join(os.path.dirname(os.path.abspath(ref)), 'eye.json')   # 11-27：Tools/fish/eye_detect.py 用霍夫圆找的眼睛（人工核对过），比上面“最暗一团”可靠
if os.path.exists(_ej):
    _e = json.load(open(_ej)); _r = min(_e['r'] / k0, 0.035 * (x1 - x0)) * 0.45   # 眼眶半径 → 瞳孔半径
    best = (999, _e['x'] / k0, (img.size[1] - 1 - _e['y']) / k0, _r)            # json 的 y 从上往下，这里行 0 = 图的下边
    EYE_RING = min(_e['r'] / k0, 0.04 * (x1 - x0))   # 霍夫圆的半径（有时只圈到瞳孔 + 内圈）
if BELLY: best = None   # 鳐（俯视参考图）：眼睛就在投影位置上，不做侧视鱼那套“挪眼睛到眼窝”
if best and best[0] > 30:
    EYE = (best[1], best[2], best[3]); bmE = bmesh.new(); bmE.from_mesh(me); bmE.verts.ensure_lookup_table(); bmE.verts.index_update()
    Rp = EYE[2] * 3.2; dist2 = np.hypot(px_all[:, 0] - EYE[0], px_all[:, 1] - EYE[1]); zone = [v for v in bmE.verts if dist2[v.index] < Rp and abs(v.co.x) > 0.004 * (ymax - ymin)]
    for it in range(70):
        nw = {}
        for v in zone:
            w_ = min(1, (1 - dist2[v.index] / Rp) * 2.2) * 0.7; nw[v] = v.co.x + w_ * (sum(e.other_vert(v).co.x for e in v.link_edges) / len(v.link_edges) - v.co.x)
        for v, x_ in nw.items(): v.co.x = x_
    bmE.to_mesh(me); bmE.free(); me.update()
# ── 遮挡：侧面看不见的面 ──
bm = bmesh.new(); bm.from_mesh(me); bm.verts.index_update(); bm.normal_update(); bvh = BVHTree.FromBMesh(bm); bm.faces.ensure_lookup_table()
L = ymax - ymin
thin = {}
for v in bm.verts:
    n = v.normal
    h = bvh.ray_cast(v.co - n * L * 0.002, -n); t = h[3] if h[0] is not None else L
    thin[v] = float(np.clip((0.06 * L - t) / (0.035 * L), 0, 1))
for _ in range(3): thin = {v: (thin[v] * 2 + sum(thin[e.other_vert(v)] for e in v.link_edges)) / (2 + len(v.link_edges)) for v in bm.verts}
occl = []
for f in bm.faces:
    c = f.calc_center_median(); sd = 1 if c.x >= 0 else -1
    tf = sum(thin[v] for v in f.verts) / len(f.verts)
    if f.normal.x * sd < 0.2 and tf > 0.25: occl.append(False); continue           # 薄片朝里 / 侧边的面（翼内侧、鳍边）用正图；身体（背脊等）只要被翼挡住就用去鳍图
    h = bvh.ray_cast(c + Vector((sd * L * 0.004, 0, 0)), Vector((sd, 0, 0)))
    occl.append(h[0] is not None and h[3] > L * 0.008)
bm.faces.index_update()
def grow_filter(flags, minsize):
    flags = list(flags); seen = [False] * len(flags)
    for f in bm.faces:
        if not flags[f.index] or seen[f.index]: continue
        st = [f]; grp = []; seen[f.index] = True
        while st:
            x = st.pop(); grp.append(x)
            for e in x.edges:
                for g in e.link_faces:
                    if flags[g.index] and not seen[g.index]: seen[g.index] = True; st.append(g)
        if len(grp) < minsize or sum(g.calc_area() for g in grp) < 0.0012 * L * L:
            for g in grp: flags[g.index] = False
    return flags
occl = grow_filter(occl, 25)
if BELLY: occl = [f.calc_center_median().x < 0 for f in bm.faces]   # 鳐：朝下那一面全部取图集下半（换成肚皮图）
# 被挡区域在图上的位置 = 鳍的像素 → 补全图
Mf = np.zeros((H, W), bool)
for f, oc in zip(bm.faces, occl):
    if not oc or f.calc_center_median().x < 0: continue
    p = px_all[[v.index for v in f.verts]]; gx, gy = p[:, 0], p[:, 1]; a, b, c0, d0 = int(gx.min()) - 1, int(gx.max()) + 2, int(gy.min()) - 1, int(gy.max()) + 2
    Mf[max(0, c0):d0, max(0, a):b] = True
Mf = dil(Mf, 6)
full = fill_out(I, INNER, 0)           # 鱼身之外全部按边缘色向外延伸：鳍比画宽、对称后外扩的地方不会露出纸白
keep = INNER & ~Mf
noFin = fill_out(I, keep, 400) if Mf.any() else full
if BELLY:
    bimg = bpy.data.images.load(os.path.abspath(BELLY)); bI = np.array(bimg.pixels[:], dtype=np.float32).reshape(bimg.size[1], bimg.size[0], bimg.channels)[..., :3]
    assert bI.shape[:2] == I.shape[:2], '肚皮图要和参考图一样大'
    noFin = fill_out(bI, INNER, 0)

# ── 图集：上半 = 参考图，下半 = 去鳍补全图；裁到鱼的范围（留 5%）──
pad = int(0.05 * (x1 - x0)); cx0, cx1, cy0, cy1 = max(0, x0 - pad), min(W, x1 + pad), max(0, y0 - pad), min(H, y1 + pad); cw, ch = cx1 - cx0, cy1 - cy0
AW = 2048; AH = 2048 if ch / cw > 0.5 else 1024
def resize(A, w, h):
    yy = np.linspace(0, A.shape[0] - 1, h); xx = np.linspace(0, A.shape[1] - 1, w); yi, xi = np.floor(yy).astype(int), np.floor(xx).astype(int); fy, fx = (yy - yi)[:, None, None], (xx - xi)[None, :, None]
    y2, x2 = np.minimum(yi + 1, A.shape[0] - 1), np.minimum(xi + 1, A.shape[1] - 1); return (A[yi][:, xi] * (1 - fy) + A[y2][:, xi] * fy) * (1 - fx) + (A[yi][:, x2] * (1 - fy) + A[y2][:, x2] * fy) * fx
def boxdown(A, w, h):   # 缩小前先按倍数做盒式平均，避免锯齿
    k = max(1, int(min(A.shape[0] / h, A.shape[1] / w))); 
    if k > 1: hh, ww = A.shape[0] // k * k, A.shape[1] // k * k; A = A[:hh, :ww].reshape(hh // k, k, ww // k, k, 3).mean((1, 3))
    return resize(A, w, h)
half = AH // 2
atlas = np.ones((AH, AW, 4), np.float32); atlas[half:, :, :3] = boxdown(full[cy0:cy1, cx0:cx1], AW, half); atlas[:half, :, :3] = boxdown(noFin[cy0:cy1, cx0:cx1], AW, half)
# ── UV ──
uvl = bm.loops.layers.uv.verify(); col = bm.loops.layers.color.new('Col') if not bm.loops.layers.color.get('Col') else bm.loops.layers.color['Col']
# 背 / 腹（法线几乎垂直于投影方向）：投影点正好落在参考图轮廓那条抗锯齿边带上，会被拉成一条条纹 →
# 按“朝上朝下的程度”把取色点往鱼身内侧挪一点（挪到干净的背色 / 腹色上）。侧腹（法线朝 ±x）不动。
bm.normal_update()
mid_px = np.zeros(len(bm.verts)); inset = np.zeros(len(bm.verts))
for v in bm.verts:
    gx_, gy_ = px_all[v.index]
    i_ = np.clip((v.co.y - ymin) / (ymax - ymin) * (gw - 1), 0, gw - 1)
    t_, b_ = np.interp(i_, np.arange(gw), np.zeros(gw)), 0   # 占位（下面用参考图上下轮廓）
    mid_px[v.index] = gy_
    inset[v.index] = min(1.0, max(0.0, (0.40 - abs(v.normal.x)) / 0.40)) ** 1.5
# 参考图上该列的上下轮廓（像素），用来确定“往里”的方向和幅度
colTop = np.full(W, np.nan); colBot = np.full(W, np.nan)
for cx_ in range(int(x0), int(x1) + 1):
    cc = np.where(INNER[:, cx_])[0]
    if len(cc): colTop[cx_] = cc.max(); colBot[cx_] = cc.min()
okc = ~np.isnan(colTop)
colTop = np.interp(np.arange(W), np.where(okc)[0], colTop[okc]); colBot = np.interp(np.arange(W), np.where(okc)[0], colBot[okc])
for v in bm.verts:
    gx_, gy_ = px_all[v.index]
    cx_ = int(np.clip(gx_, 0, W - 1)); tp, bt = colTop[cx_], colBot[cx_]; hh = max(tp - bt, 1e-6)
    tgt = gy_ + (bt + hh * 0.30 - gy_ if gy_ < bt + hh * 0.5 else tp - hh * 0.30 - gy_)
    px_all[v.index, 1] = gy_ + (tgt - gy_) * inset[v.index] * 0.9
# 11-27 用户：鱼不能有三只眼 → 不朝侧面的面（背 / 腹 / 头顶，inset > 0）取色点落在眼睛一圈里的，往尾巴方向挪出去（真眼睛只长在侧面）
# 模型的“上”在参考图里是行号变大还是变小：拿最高的顶点看它落在参考图的哪一边
_top = max(bm.verts, key=lambda v: v.co.z); UPZ = px_all[_top.index, 1] > np.median(px_all[:, 1])
if EYE is not None:
    ex, ey, er = EYE; RR = max(er * 2.8, EYE_RING * 1.6)   # 刚好盖过眼眶那一圈（er = 瞳孔半径 ≈ 0.45 × 眼眶半径）；再大会顶出头顶轮廓
    for v in bm.verts:
        if abs(v.normal.x) > 0.72: continue   # 明显朝侧面的才是真眼睛所在（窄头鱼的头顶也有点斜，不能只看 inset）
        gx_, gy_ = px_all[v.index]; d_ = np.hypot(gx_ - ex, gy_ - ey)
        if d_ >= RR: continue
        cx_ = int(np.clip(gx_, 0, W - 1)); tp, bt = colTop[cx_], colBot[cx_]; dy_ = np.sqrt(max(RR * RR - (gx_ - ex) ** 2, 0)) + er * 0.4
        ny_ = ey + dy_ if (v.normal.z >= 0) == UPZ else ey - dy_                                   # 朝上的面往上挪到背色上、朝下的往下挪到腹色上（行 0 = 图的下边）
        mg_ = max(4.0, 0.08 * (tp - bt)); px_all[v.index, 1] = float(np.clip(ny_, bt + mg_, tp - mg_))   # 挪出界就在轮廓内侧 8% 处取（背色 / 腹色；太贴边会取到轮廓那条发白的抗锯齿边）
for f, oc in zip(bm.faces, occl):
    for l in f.loops:
        gx, gy = px_all[l.vert.index]; u, w = (gx - cx0) / cw, (gy - cy0) / ch
        l[uvl].uv = (float(np.clip(u, 0.001, 0.999)), float(np.clip(w, 0.004, 0.996) * 0.5 + (0 if oc else 0.5))); l[col] = (thin[l.vert], 0, 0, 1)
bm.to_mesh(me); bm.free()
out = bpy.data.images.new('albedo', AW, AH); out.pixels.foreach_set(atlas.reshape(-1)); out.filepath_raw = os.path.abspath(alb); out.file_format = 'PNG'; out.save(); out.pack()
mat = bpy.data.materials.new('fish'); mat.use_nodes = True; tn = mat.node_tree.nodes.new('ShaderNodeTexImage'); tn.image = out; mat.node_tree.links.new(tn.outputs['Color'], mat.node_tree.nodes['Principled BSDF'].inputs['Base Color']); me.materials.clear(); me.materials.append(mat)
bpy.ops.export_scene.gltf(filepath=dst, export_format='GLB', export_vertex_color='ACTIVE')
print('PROJ', json.dumps({'eye': [round(float(x), 1) for x in EYE] if EYE else None, 'iou': round(float(iou_i), 3), 'occl': int(sum(occl)), 'faces': len(occl), 'atlas': [AW, AH], 'px_per_len': int(AW * (x1 - x0) / cw)}))
