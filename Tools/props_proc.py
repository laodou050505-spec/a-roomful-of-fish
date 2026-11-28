"""道具程序建模（按真实构造，不用 P2，也不用简单几何体拼）：
    Blender -b -P Tools/props_proc.py -- <名字> <输出目录>
名字：ab_jar_<饵>（玻璃瓶 + 软木塞 + 瓶里堆着的饵）、ab_bait_<饵>（手里拿的那一颗）、ab_coinjar（宽口玻璃罐 + 颈部麻绳）、
      ab_coin（方孔钱：外郭 / 内郭 / 钱肉三级高度）、ab_spool（线轴：木轴 + 线身 + 最外一层真实螺旋绕线）、ab_lamp（夜灯：带竹骨褶的纸灯笼 + 上下木圈 + 提梁）。
饵：dough 面团 / shrimp 虾 / glow 萤石 / sweet 香饵 / thunder 雷饵 / moon 月光饵。
玻璃（材质槽 1）在 Unity 里用 AA/Glass；其余（槽 0）共用一张 1024² 程序贴图（4×4 格，每格一种材料，沿路径方向整数次重复，首尾无缝）。
瓶里的饵逐个“落下”：从上往下一点点降，碰到瓶底或碰到已放好的饵（BVH 三角面求交）就停，所以互不穿插、也不碰瓶壁。
输出 <输出目录>/<名字>.glb 和 emis.png（自发光遮罩：萤石 / 雷饵 / 月光饵所在的格子）。"""
import bpy, bmesh, math, sys, zlib, os
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index('--') + 1:]
NAME, OUT = argv[0], argv[1]
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
RNG = np.random.default_rng(zlib.crc32(NAME.encode()))

TILE = {'cork': 0, 'moon': 1, 'glow': 2, 'thunder': 3, 'shrimp': 4, 'sweet': 5, 'dough': 6, 'wood': 7,
                                'thread': 8, 'paper': 9, 'wood_dark': 10, 'wire': 11, 'rope': 12, 'coin': 13, 'eye': 14, 'glass': 15, 'dial': 15,   # 玻璃面不采样贴图，第 15 格画秤的表盘
        'float': 16, 'antenna': 17, 'brass': 18, 'leaf': 19, 'bamboo': 20, 'stone': 21, 'lantern_red': 22, 'fire': 23,
        'leather': 24, 'page': 25, 'pageedge': 26, 'wood_dark_v': 27, 'hinoki': 28, 'enamel': 29, 'iron': 30, 'silk': 31}   # wood_dark_v：顺纹沿 v（车削件的 v 沿轮廓 = 顺着柱子）
GX, GY = 8, 4                 # 图集 8×4 格（2048×1024），每格 256²
PADF = 6 / 256


GLOBE_UV = {'map': lambda u, v: (u, 0.5 + 0.5 * v), 'brass': lambda u, v: (0.02 + 0.46 * u, 0.02 + 0.46 * v), 'gwood': lambda u, v: (0.52 + 0.46 * u, 0.02 + 0.46 * v)}


def tuv(t, u, v):
    if isinstance(t, str): return GLOBE_UV[t](u, v)          # 地球仪专用贴图：上半张是等距圆柱地图，下半张左铜右木
    tx, ty = t % GX, t // GX
    return ((tx + PADF + (1 - 2 * PADF) * u) / GX, (ty + PADF + (1 - 2 * PADF) * v) / GY)


def tile_u(i, n, rep):
    a, b = i * rep / n, (i + 1) * rep / n
    f = math.floor(a + 1e-9)
    return a - f, min(b - f, 1.0)


class Mesh:
    def __init__(s): s.V, s.F, s.UV, s.MAT = [], [], [], []
    def v(s, p): s.V.append(np.asarray(p, float)); return len(s.V) - 1
    def f(s, ids, uvs, mat=0): s.F.append(tuple(ids)); s.UV.append(tuple(uvs)); s.MAT.append(mat)
    def add(s, o, R=np.eye(3), t=(0, 0, 0)):
        base = len(s.V)
        for p in o.V: s.V.append(R @ p + np.asarray(t, float))
        for f, uv, m in zip(o.F, o.UV, o.MAT): s.F.append(tuple(i + base for i in f)); s.UV.append(uv); s.MAT.append(m)
    def arr(s): return np.array(s.V)


def lathe(m, prof, seg, tile, mat=0, closed=False, rep=1):
    """轮廓 (r, z) 绕 z 轴旋转。开放轮廓首尾 r=0 处收成一个极点（三角扇），闭合轮廓（环形截面）首尾相连。"""
    L = [0.0]
    for a, b in zip(prof, prof[1:] + ([prof[0]] if closed else [])): L.append(L[-1] + math.hypot(b[0] - a[0], b[1] - a[1]))
    tot = L[-1] or 1.0
    rings = []
    for (r, z) in prof:
        if r < 1e-7 and not closed: rings.append(m.v((0, 0, z)))
        else: rings.append([m.v((r * math.cos(2 * math.pi * k / seg), r * math.sin(2 * math.pi * k / seg), z)) for k in range(seg)])
    n = len(prof)
    for i in range(n if closed else n - 1):
        A, B = rings[i], rings[(i + 1) % n]; v0, v1 = L[i] / tot, L[i + 1] / tot
        for k in range(seg):
            k2 = (k + 1) % seg; u0, u1 = tile_u(k, seg, rep)
            if isinstance(A, int) and isinstance(B, int): continue
            if isinstance(A, int): m.f((A, B[k], B[k2]), (tuv(tile, (u0 + u1) / 2, v0), tuv(tile, u0, v1), tuv(tile, u1, v1)), mat)
            elif isinstance(B, int): m.f((A[k], B, A[k2]), (tuv(tile, u0, v0), tuv(tile, (u0 + u1) / 2, v1), tuv(tile, u1, v0)), mat)
            else: m.f((A[k], B[k], B[k2], A[k2]), (tuv(tile, u0, v0), tuv(tile, u0, v1), tuv(tile, u1, v1), tuv(tile, u1, v0)), mat)
    return m


def tube(m, pts, radii, sides, tile, closed=False, rep=1, flat=1.0, mat=0, frames=None, up=(0, 0, 1)):
    """沿折线放样的圆管（flat < 1 = 扁）。开放的管两端用三角扇封口。frames 不给就用平行移动标架。"""
    pts = [np.asarray(p, float) for p in pts]; n = len(pts)
    if frames is None:
        frames = []; prev = None
        for i in range(n):
            tg = (pts[(i + 1) % n] - pts[i - 1]) if closed else (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)])
            tg = tg / (np.linalg.norm(tg) or 1)
            if prev is None:
                a = np.asarray(up, float); a = a - tg * np.dot(a, tg)
                if np.linalg.norm(a) < 1e-6: a = np.array([1.0, 0, 0]) - tg * tg[0]
            else: a = prev - tg * np.dot(prev, tg)
            a = a / np.linalg.norm(a); prev = a
            frames.append((a, np.cross(tg, a)))
    rings = []
    for i, p in enumerate(pts):
        a, b = frames[i]; r = radii(i) if callable(radii) else radii
        rings.append([m.v(p + r * (math.cos(2 * math.pi * k / sides) * a * flat + math.sin(2 * math.pi * k / sides) * b)) for k in range(sides)])
    segs = n if closed else n - 1
    for i in range(segs):
        A, B = rings[i], rings[(i + 1) % n]; u0, u1 = tile_u(i, segs, rep)
        for k in range(sides):
            k2 = (k + 1) % sides
            m.f((A[k], B[k], B[k2], A[k2]), (tuv(tile, u0, k / sides), tuv(tile, u1, k / sides), tuv(tile, u1, (k + 1) / sides), tuv(tile, u0, (k + 1) / sides)), mat)
    if not closed:
        for R, p in ((rings[0], pts[0]), (rings[-1], pts[-1])):
            c = m.v(p)
            for k in range(sides): m.f((c, R[(k + 1) % sides], R[k]), (tuv(tile, 0.5, 0.5), tuv(tile, 0.5, 0.55), tuv(tile, 0.55, 0.5)), mat)
    return m


def rot(ax, ang):
    ax = np.asarray(ax, float); ax = ax / np.linalg.norm(ax); c, s = math.cos(ang), math.sin(ang); x, y, z = ax
    return np.array([[c + x * x * (1 - c), x * y * (1 - c) - z * s, x * z * (1 - c) + y * s],
                                                                    [y * x * (1 - c) + z * s, c + y * y * (1 - c), y * z * (1 - c) - x * s],
                                                                    [z * x * (1 - c) - y * s, z * y * (1 - c) + x * s, c + z * z * (1 - c)]])


def rand_rot():
    q = RNG.normal(size=4); q /= np.linalg.norm(q); w, x, y, z = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def lumpy(m, r, tile, amp, seed, seg=24, rings=14, squash=1.0):
    """表面带起伏的小球（面团 / 香饵）：先放样成球，再沿径向按三维正弦噪声推拉（同一位置的点用同一个噪声值，接缝不裂）"""
    prof = [(r * math.sin(math.pi * i / rings), -r * math.cos(math.pi * i / rings) * squash) for i in range(rings + 1)]
    prof[0] = (0.0, prof[0][1]); prof[-1] = (0.0, prof[-1][1])
    b = len(m.V); lathe(m, prof, seg, tile)
    r2 = np.random.default_rng(seed); K = r2.normal(size=(5, 3)) * 2.2 / r; P = r2.random(5) * 6.28
    for i in range(b, len(m.V)):
        p = m.V[i]; l = np.linalg.norm(p)
        if l < 1e-9: continue
        d = sum(math.sin(float(np.dot(K[j], p)) + P[j]) for j in range(5)) / 5
        m.V[i] = p * (1 + amp * d)
    return m


# ── 饵（单颗）──
def bait_piece(kind, size):
    m = Mesh()
    if kind == 'moon':                              # 月牙：两头尖、中间鼓的弯管，稍扁
        n = 36; rc = size * 0.36; rmax = size * 0.16
        pts = [(rc * math.cos(math.radians(-125 + 250 * i / (n - 1))), rc * math.sin(math.radians(-125 + 250 * i / (n - 1))), 0) for i in range(n)]
        tube(m, pts, lambda i: rmax * (math.sin(math.pi * i / (n - 1)) ** 0.75) + rmax * 0.04, 12, TILE['moon'], flat=0.85)
    elif kind == 'glow':                            # 萤石：几根六棱柱从一块母岩里长出来（柱根埋在母岩里）
        lumpy(m, size * 0.2, TILE['glow'], 0.12, 3, seg=16, rings=8, squash=0.6)
        for j in range(5):
            w = size * RNG.uniform(0.09, 0.14); h = size * RNG.uniform(0.4, 0.75)
            c = Mesh(); lathe(c, [(0.0, -w * 0.8), (w, -w * 0.4), (w, h), (0.0, h + w * 1.3)], 6, TILE['glow'])
            R = rot((math.cos(j * 1.3), math.sin(j * 1.3), 0), RNG.uniform(0.0, 0.6) if j else 0.05) @ rot((0, 0, 1), RNG.uniform(0, 1))
            m.add(c, R, (0, 0, size * 0.02))
    elif kind == 'thunder':                         # 雷饵：闪电形晶片，四周倒角（中间一圈最宽，正反两面内收）
        P = np.array([(-0.12, 0.5), (0.26, 0.5), (0.06, 0.1), (0.3, 0.1), (-0.22, -0.5), (-0.04, -0.04), (-0.3, -0.04)]) * size
        cen = P.mean(0); t = size * 0.09
        def ring(scale, z): return [m.v((cen[0] + (x - cen[0]) * scale, cen[1] + (y - cen[1]) * scale, z)) for x, y in P]
        mid, top, bot = ring(1.0, 0), ring(0.84, t), ring(0.84, -t)
        def puv(i): x, y = (P[i] - P.min(0)) / (P.max(0) - P.min(0)); return tuv(TILE['thunder'], x, y)
        k = len(P)
        for i in range(k):
            j = (i + 1) % k
            m.f((mid[i], mid[j], top[j], top[i]), (puv(i), puv(j), puv(j), puv(i))); m.f((bot[i], bot[j], mid[j], mid[i]), (puv(i), puv(j), puv(j), puv(i)))
        m.f(tuple(top), tuple(puv(i) for i in range(k))); m.f(tuple(reversed(bot)), tuple(puv(i) for i in reversed(range(k))))
    elif kind == 'shrimp':                          # 虾：弯成 C 形的分节身子（头粗尾细、略扁）+ 尾扇两片 + 两根触须 + 一对眼 + 腹足
        n = 40; rc = size * 0.3
        ang = [math.radians(40 + 210 * i / (n - 1)) for i in range(n)]
        pts = [(rc * math.cos(a), rc * math.sin(a), 0) for a in ang]
        def rad(i):
            t = i / (n - 1); r = size * 0.13 * (1 - 0.72 * t ** 1.3)
            return r * math.sqrt(min(1.0, t / 0.08 + 0.12))
        tube(m, pts, rad, 12, TILE['shrimp'], flat=0.82)
        tail = np.array(pts[-1]); tg = tail - np.array(pts[-2]); tg /= np.linalg.norm(tg)
        for sgn in (-1, 1):
            d = rot((0, 0, 1), sgn * 0.45) @ tg; q = 14
            leaf = [tail - tg * size * 0.02 + d * size * (0.015 + 0.24 * s / (q - 1)) for s in range(q)]   # 两片起点也错开
            tube(m, leaf, lambda i: size * 0.075 * math.sin(math.pi * (i + 0.5) / q) ** 0.6, 8, TILE['shrimp'], flat=0.25)
        head = np.array(pts[0]); hd = head - np.array(pts[1]); hd /= np.linalg.norm(hd); side = np.array([0, 0, 1.0])
        for sgn in (-1, 1):
            q = 18; ant = []
            for s in range(q):
                a = s / (q - 1)
                ant.append(head + hd * size * 0.35 * math.sin(a * 2.2) + (np.array([0, 0, 0]) - head) / np.linalg.norm(head) * size * 0.5 * a * a + side * sgn * size * (0.03 + 0.12 * a))   # 起点左右错开：两根触须的起点重合会被焊成非流形
            tube(m, ant, size * 0.009, 5, TILE['eye'])
            e = Mesh(); lumpy(e, size * 0.035, TILE['eye'], 0.0, 1, seg=10, rings=6)
            m.add(e, np.eye(3), head - hd * size * 0.06 + side * sgn * size * 0.065 + (head / np.linalg.norm(head)) * size * 0.03)
        for j in range(5):                         # 腹足：从 C 形内侧伸出的小短须
            i = 8 + j * 4; p = np.array(pts[i]); inward = -p / np.linalg.norm(p)
            for sgn in (-1, 1):
                leg = [p + inward * rad(i) * 0.6 + side * sgn * rad(i) * 0.3, p + inward * (rad(i) + size * 0.1) + side * sgn * rad(i) * 0.45]
                tube(m, leg, size * 0.012, 5, TILE['shrimp'])
    elif kind == 'sweet':
        lumpy(m, size * 0.5, TILE['sweet'], 0.06, int(RNG.integers(1 << 30)), seg=20, rings=12, squash=0.9)
    else:                                           # dough 面团：捏过的不规则团子
        lumpy(m, size * 0.5, TILE['dough'], 0.13, int(RNG.integers(1 << 30)), seg=28, rings=16, squash=0.85)
    return m


# ── 玻璃瓶（壁厚 1.5 mm，外壁上去、口沿卷边、内壁下来，闭合实体）──
JAR_OUT = [(0.0, 0.0), (0.024, 0.0), (0.0275, 0.003), (0.029, 0.01), (0.029, 0.056), (0.026, 0.064), (0.0215, 0.068), (0.0215, 0.071),
                                            (0.0245, 0.0718), (0.0245, 0.0772), (0.0235, 0.078)]
JAR_IN = [(0.02, 0.078), (0.02, 0.0685), (0.0245, 0.0635), (0.0275, 0.056), (0.0275, 0.0105), (0.026, 0.0045), (0.022, 0.003), (0.0, 0.003)]
CORK = [(0.0, 0.0695), (0.0186, 0.0695), (0.0192, 0.0701), (0.0199, 0.0779), (0.0208, 0.0785), (0.0212, 0.086), (0.0205, 0.087), (0.0, 0.087)]


def settle(m, pieces, r_lim, floor, top):
    """逐个落下：每颗试若干个位置和朝向，从上往下以 0.4 mm 步长降，碰底或碰到已放的饵就停，取停得最低的那次"""
    placed = []; pile_top = floor
    for pc, cnt in pieces:
        for _ in range(cnt):
            best = None
            for _try in range(14):
                R = rand_rot(); P = (R @ pc.arr().T).T
                rad = np.hypot(P[:, 0], P[:, 1]).max()
                if rad > r_lim * 0.9: continue
                ang = RNG.uniform(0, 6.283); off = max(0.0, r_lim - rad) * math.sqrt(RNG.uniform(0, 1))   # 按面积均匀：铺满到瓶壁，不往中间堆
                xy = np.array([math.cos(ang) * off, math.sin(ang) * off])
                if np.hypot(P[:, 0] + xy[0], P[:, 1] + xy[1]).max() > r_lim: continue
                hgt = P[:, 2].max() - P[:, 2].min()
                if pile_top + 0.001 + hgt > top: continue
                z = pile_top + 0.001 - P[:, 2].min(); last = None
                pr = np.linalg.norm(P - P.mean(0), axis=1).max(); pc0 = P.mean(0)
                while True:
                    if z + P[:, 2].min() < floor: break
                    Q = P + np.array([xy[0], xy[1], z]); cen = pc0 + np.array([xy[0], xy[1], z])
                    near = [o for o in placed if np.linalg.norm(o[1] - cen) < o[2] + pr + 1e-4]
                    bv = BVHTree.FromPolygons([Vector(q) for q in Q], [f for f in pc.F])
                    if any(bv.overlap(o[0]) for o in near): break
                    last = (z, Q, bv, cen, pr); z -= 0.0004
                if last and (best is None or last[0] < best[0]): best = last + (R, xy)
            if best is None: continue
            z, Q, bv, cen, pr, R, xy = best
            placed.append((bv, cen, pr)); m.add(pc, R, (xy[0], xy[1], z)); pile_top = max(pile_top, Q[:, 2].max())
    return len(placed)


def bbox(m, lo, hi, tile, bevel=0.0015, segs=1, taper=None):
    """倒角木块：先建方盒、倒角，再按每个面的朝向投影 UV（u 沿木块最长的方向 = 顺木纹）"""
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    lo, hi = np.asarray(lo, float) + 5e-5, np.asarray(hi, float) - 5e-5   # 四周各收 0.05 mm：对接的木块角点不重合，焊点时不会粘成非流形
    sz = hi - lo; c = (lo + hi) / 2
    for v in bm.verts: v.co = Vector(tuple(np.asarray(v.co) * sz + c))
    bv = min(bevel, sz.min() * 0.3)
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bv, segments=segs, affect='EDGES', profile=0.5)
    if taper is not None:                          # 上小下大：顶面按 (tx, ty) 缩，中间按高度线性过渡
        for v in bm.verts:
            k = (v.co.z - lo[2]) / sz[2]
            v.co.x = c[0] + (v.co.x - c[0]) * (1 + (taper[0] - 1) * k); v.co.y = c[1] + (v.co.y - c[1]) * (1 + (taper[1] - 1) * k)
    long = int(np.argmax(sz)); base = len(m.V)
    idx = {v: m.v(tuple(v.co)) for v in bm.verts}
    for f in bm.faces:
        n = np.abs(np.asarray(f.normal)); ax = [a for a in range(3) if a != int(np.argmax(n))]
        ua = long if long in ax else ax[0]; va = [a for a in ax if a != ua][0]
        uv = [tuv(tile, float((l.vert.co[ua] - lo[ua]) / max(sz[ua], 1e-6)), float((l.vert.co[va] - lo[va]) / max(sz[va], 1e-6))) for l in f.loops]
        m.f(tuple(idx[l.vert] for l in f.loops), tuple(uv))
    bm.free()


# ── 第二批（11-25）：直接按 Unity 局部坐标建（x 朝前 / y 朝上 / z 朝右），最后统一换算：Blender (x, y, z) = (Unity z, −Unity x, Unity y) ──
UNITY_SPACE = ('ab_shishi_frame', 'ab_shishi_tube', 'ab_rodstand', 'ab_lantern', 'ab_toro', 'ab_baitbox', 'ab_stool', 'ab_book', 'ab_ema', 'ab_tack')
LAYOUT = None


def layout():
    global LAYOUT
    if LAYOUT is None:
        import json
        LAYOUT = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', '_AbyssAngler', 'Resources', 'layout.json')))
    return LAYOUT


def LV(a): return np.array([a[0], a[1], -a[2]], float)          # layout.json 是原型坐标（z 取反 = Unity）


def ytube(m, a, b, r, sides, tile, **kw):
    """Unity 坐标里两点之间的直圆管（y 朝上）"""
    a, b = np.asarray(a, float), np.asarray(b, float)
    return tube(m, [a, b], r, sides, TILE[tile], up=(1, 0, 0) if abs((b - a)[0]) < 0.9 * np.linalg.norm(b - a) else (0, 1, 0), **kw)


def bamboo(m, a, b, r, spacing=0.11, tile='bamboo', sides=12, taper=1.0):
    """竹竿：两端是竹节（封口），中间每隔 spacing 一个竹节（外鼓一圈 + 贴图里的深色节线，二者位置对齐）"""
    a, b = np.asarray(a, float), np.asarray(b, float); L = np.linalg.norm(b - a)
    n = max(1, int(round(L / spacing))); K = n * 10 + 1
    pts = [a + (b - a) * i / (K - 1) for i in range(K)]
    def rad(i):
        t = i / (K - 1); f = (t * n) % 1.0; d = min(f, 1 - f)
        return r * (1 - (1 - taper) * t) * (1 + 0.09 * math.exp(-(d / 0.035) ** 2))
    tube(m, pts, rad, sides, TILE[tile], rep=n, up=(1, 0, 0) if abs((b - a)[0]) < 0.9 * L else (0, 1, 0))


def rock(m, c, radii, seed, tile='stone', ground=True):
    """石头：带起伏的扁球，按半径各向缩放；ground=True 时整体抬到底面正好贴地（y = 0）"""
    g = Mesh(); lumpy(g, 1.0, TILE[tile], 0.12, seed, seg=24, rings=12)
    P = g.arr() * np.array([radii[0], radii[2], radii[1]])          # lumpy 的“高”在 z（Unity y 方向后面统一换算前先按 Unity 摆：x, z→y）
    P = P[:, [0, 2, 1]]                                             # → Unity (x, y, z)
    if ground: P[:, 1] -= P[:, 1].min()
    g.V = [p + np.array([c[0], 0 if ground else c[1], c[2]]) for p in P]
    m.add(g)


def hollow(m, x0, x1_top, x1_bot, r, wall, tile, inner_from, cut_tile='bamboo'):
    """沿 +x 的空心竹筒：x0 端封死（竹节），前端斜切（顶边 x1_top、底边 x1_bot）开口；壁厚 wall；内腔从 inner_from 开始（节隔板）"""
    S_, N_ = 16, 18; ri = r - wall
    def xe(th, rr): return x1_bot + (x1_top - x1_bot) * (0.5 + 0.5 * math.sin(th))   # 越靠上切得越短 → 口朝斜上
    def ring(t, rr, xstart):
        return [m.v((xstart + (xe(2 * math.pi * k / S_, rr) - xstart) * t, rr * math.sin(2 * math.pi * k / S_), rr * math.cos(2 * math.pi * k / S_))) for k in range(S_)]
    O = [ring(i / (N_ - 1), r, x0) for i in range(N_)]
    I = [ring(1 - i / (N_ - 1), ri, inner_from) for i in range(N_)]
    T = TILE[tile]
    def quads(A, B, u0, u1):
        for k in range(S_):
            k2 = (k + 1) % S_; m.f((A[k], B[k], B[k2], A[k2]), (tuv(T, u0, k / S_), tuv(T, u1, k / S_), tuv(T, u1, (k + 1) / S_), tuv(T, u0, (k + 1) / S_)))
    for i in range(N_ - 1): quads(O[i], O[i + 1], i / (N_ - 1), (i + 1) / (N_ - 1))
    quads(O[-1], I[0], 0.98, 1.0)                                    # 切口一圈（竹壁断面）
    for i in range(N_ - 1): quads(I[i], I[i + 1], 0.2, 0.3)
    for R_, x in ((O[0], x0), (I[-1], inner_from)):
        c = m.v((x, 0, 0))
        for k in range(S_): m.f((c, R_[(k + 1) % S_], R_[k]), (tuv(T, 0.5, 0.5),) * 3)


def build_unity(m):
    L = layout()
    if NAME == 'ab_shishi_frame':                  # 鹿威し支架（局部 +x 朝池心）：垫石 + 两根竹桩 + 木轴 + 受击石 + 引水竹桩 + 引水竹管
        rock(m, (0, 0, 0), (0.05, 0.02, 0.085), 61)
        top = 0.02
        for z in (-0.045, 0.045): bamboo(m, (0, top - 0.006, z), (0, 0.285, z), 0.012, 0.1)
        ytube(m, (0, 0.255, -0.064), (0, 0.255, 0.064), 0.0042, 10, 'wood_dark')
        rock(m, (-0.085, 0, 0), (0.066, 0.092, 0.058), 62)   # 竹筒静止（+14°）时尾端底面约 0.214 m，石顶最高约 0.206              # 竹筒尾端磕上去的石头（“咚”）
        rock(m, (-0.1, 0, 0.13), (0.04, 0.025, 0.04), 63)
        bamboo(m, (-0.1, 0.015, 0.13), (-0.1, 0.6, 0.13), 0.017, 0.12)
        g = Mesh(); hollow(g, 0.0, 0.41, 0.41, 0.0095, 0.0018, 'bamboo', 0.02)
        d = np.array([0.325, 0.5, 0.0]) - np.array([-0.1, 0.54, 0.13]); Lg = np.linalg.norm(d); d /= Lg   # 出水口在竹筒开口正上方（11-26 用户：水往哪流？）
        zx = np.cross(d, np.array([0, 1.0, 0])); zx /= np.linalg.norm(zx); yx = np.cross(zx, d)
        R = np.stack([d, yx, zx], 1)
        g.V = [p * np.array([Lg / 0.41, 1, 1]) for p in g.V]
        m.add(g, R, (-0.1, 0.54, 0.13))
    elif NAME == 'ab_shishi_tube':                 # 鹿威し竹筒（原点 = 转轴）：尾端封节、前端斜切开口朝上，空心能盛水
        hollow(m, -0.08, 0.305, 0.36, 0.022, 0.003, 'bamboo', 0.004)   # 加长 7 cm：筒口伸到池面上方，倒水落进池子
        for x in (-0.035, 0.15):
            K = 48; rr = 0.0222
            pts = [(x, rr * math.sin(2 * math.pi * i / K), rr * math.cos(2 * math.pi * i / K)) for i in range(K)]
            fr = [(np.array([0, math.sin(2 * math.pi * i / K), math.cos(2 * math.pi * i / K)]), np.array([1.0, 0, 0])) for i in range(K)]
            tube(m, pts, 0.0016, 6, TILE['bamboo'], closed=True, rep=4, frames=fr, flat=0.6)
    elif NAME == 'ab_rodstand':                    # 竿架（原点 = layout holder.base）：一块长卧石 + 前叉竹桩（竿从叉口里过）+ 后托竹桩（竿尾架在后叉上）+ 竹竿
        base = LV(L['holder']['base']); tip = LV(L['holder']['tip']) - base
        h = np.array([tip[0], 0, tip[2]]); hd = h / np.linalg.norm(h); side = np.cross(hd, [0, 1.0, 0])
        fork_h = 0.03 * hd; butt_h = -0.13 * hd
        rr = 0.0085
        L_h = np.linalg.norm(h); slope = (tip[1] - 0.43) / (L_h - 0.03)
        def rod_y(p): return 0.43 + (np.dot(p, hd) - 0.03) * slope            # 竿子中心线：叉口处 0.43，竿梢 = layout 里的 tip
        butt = butt_h - 0.04 * hd; butt = butt + np.array([0, rod_y(butt), 0])
        rock(m, (-0.05 * hd[0], 0, -0.05 * hd[2]), (0.2, 0.06, 0.09), 64)
        def forked(c, r):
            y0 = rod_y(c) - rr - 0.0004                                    # 竿子底面
            off = rr + r * 0.62 + 0.0015                                   # 叉齿中心离竿轴：竿半径 + 叉齿半径 + 1.5 mm，全程不碰竿
            bamboo(m, (c[0], 0.03, c[2]), (c[0], y0 - 0.022, c[2]), r, 0.1)
            for sg in (-1, 1):
                a = np.array([c[0], y0 - 0.03, c[2]]) + side * sg * off; b = a + side * sg * 0.006 + np.array([0, 0.055, 0])
                bamboo(m, a, b, r * 0.62, 0.2, sides=8)
            ytube(m, np.array([c[0], y0 - r * 0.62, c[2]]) - side * off, np.array([c[0], y0 - r * 0.62, c[2]]) + side * off, r * 0.6, 8, 'rope')   # 绑叉的麻绳：两头扎在叉齿里，顶面托住竿子
        forked(fork_h, 0.012)
        forked(butt_h + 0.02 * hd, 0.010)
        bamboo(m, butt, tip, rr, 0.16, taper=0.45)
    elif NAME == 'ab_lantern':                     # 屋台红纸灯笼（原点 = 灯笼中心）：纸身（壁厚 1.5 mm）+ 15 道竹骨 + 黑漆上下圈 + 底板 + 吊绳挂进屋顶
        zs = [-0.09 + 0.18 * i / 60 for i in range(61)]
        def rz(z): return max(0.033, 0.075 * math.sqrt(max(0.0, 1 - (z / 0.1) ** 2)))
        out = [(rz(z), z) for z in zs]; inn = [(rz(z) - 0.0015, z) for z in reversed(zs)]
        g = Mesh(); lathe(g, out + inn, 48, TILE['lantern_red'], closed=True); g.V = [np.array([p[0], p[2], p[1]]) for p in g.V]; m.add(g)
        for j in range(1, 16):
            z = -0.09 + 0.18 * j / 16; rb = 0.0007; rc = rz(z) + rb + 0.0001; K = 72
            pts = [(rc * math.cos(2 * math.pi * i / K), z, rc * math.sin(2 * math.pi * i / K)) for i in range(K)]
            fr = [(np.array([math.cos(2 * math.pi * i / K), 0, math.sin(2 * math.pi * i / K)]), np.array([0, 1.0, 0])) for i in range(K)]
            tube(m, pts, rb, 5, TILE['wood_dark'], closed=True, rep=6, frames=fr)
        for prof, cl in (([(0.0, -0.105), (0.042, -0.105), (0.042, -0.0902), (0.0, -0.0902)], False), ([(0.028, 0.0902), (0.042, 0.0902), (0.042, 0.105), (0.028, 0.105)], True)):
            g = Mesh(); lathe(g, prof, 40, TILE['wood_dark'], closed=cl); g.V = [np.array([p[0], p[2], p[1]]) for p in g.V]; m.add(g)
        q = 24; pts = [(0.03 * math.cos(math.pi * i / (q - 1)), 0.103 + 0.022 * math.sin(math.pi * i / (q - 1)), 0.0) for i in range(q)]
        tube(m, pts, 0.0012, 6, TILE['wire'], up=(0, 0, 1))
        ytube(m, (0, 0.124, 0), (0, 0.2008, 0), 0.0018, 6, 'rope')   # 屋檐底面在 +0.2（斜屋面）：吊绳插进去 0.8 mm，真挂住又不算穿模
    elif NAME == 'ab_toro':                        # 石灯笼（春日式六角）：基础 / 竿 / 中台 / 火袋（六根角柱 + 上下框 + 内嵌发光纸）/ 笠（六角、檐角上翘）/ 宝珠
        def hexlathe(prof, tile, seg=6, lift=0.0, rmax=1.0, closed=False):
            g = Mesh(); lathe(g, prof, seg, TILE[tile], closed=closed)
            if seg > 6:
                for i, p in enumerate(g.V):
                    r = math.hypot(p[0], p[1])
                    if r < 1e-9: continue
                    th = math.atan2(p[1], p[0]); ph = ((math.degrees(th) - 30) % 60) - 30; k = math.cos(math.radians(30)) / math.cos(math.radians(ph))
                    c = (abs(ph) / 30) ** 3
                    g.V[i] = np.array([p[0] * k, p[1] * k, p[2] + lift * c * (r / rmax) ** 3])
            g.V = [np.array([p[0], p[2], p[1]]) for p in g.V]; m.add(g)
        hexlathe([(0.0, 0.0), (0.105, 0.0), (0.105, 0.032), (0.092, 0.046), (0.06, 0.058), (0.0, 0.058)], 'stone')
        g = Mesh(); lathe(g, [(0.0, 0.056), (0.042, 0.056), (0.042, 0.062), (0.037, 0.072), (0.034, 0.33), (0.04, 0.343), (0.04, 0.355), (0.0, 0.355)], 28, TILE['stone']); g.V = [np.array([p[0], p[2], p[1]]) for p in g.V]; m.add(g)
        hexlathe([(0.0, 0.353), (0.05, 0.353), (0.085, 0.368), (0.096, 0.392), (0.096, 0.41), (0.0, 0.41)], 'stone')
        hexlathe([(0.046, 0.41), (0.076, 0.41), (0.076, 0.425), (0.046, 0.425)], 'stone', closed=True)
        hexlathe([(0.046, 0.505), (0.076, 0.505), (0.076, 0.52), (0.046, 0.52)], 'stone', closed=True)
        for k in range(6):
            a = math.radians(60 * k); c = np.array([0.061 * math.cos(a), 0, 0.061 * math.sin(a)])
            g = Mesh(); lathe(g, [(0.0, 0.425), (0.012, 0.425), (0.012, 0.505), (0.0, 0.505)], 4, TILE['stone'])
            g.V = [np.array([p[0], p[2], p[1]]) for p in g.V]; m.add(g, rot((0, 1, 0), -a + math.pi / 4), c)
        hexlathe([(0.0, 0.43), (0.038, 0.43), (0.038, 0.5), (0.0, 0.5)], 'fire')
        hexlathe([(0.0, 0.52), (0.118, 0.52), (0.142, 0.527), (0.144, 0.534), (0.12, 0.545), (0.07, 0.575), (0.035, 0.598), (0.022, 0.604), (0.0, 0.604)], 'stone', seg=36, lift=0.014, rmax=0.144)
        g = Mesh(); lathe(g, [(0.0, 0.602), (0.03, 0.602), (0.032, 0.611), (0.024, 0.617), (0.02, 0.62), (0.028, 0.635), (0.03, 0.65), (0.022, 0.668), (0.008, 0.684), (0.0, 0.69)], 24, TILE['stone']); g.V = [np.array([p[0], p[2], p[1]]) for p in g.V]; m.add(g)
    elif NAME == 'ab_baitbox':                     # 饵盒（原点 = 饵盒正下方地面）：车木底座 + 立柱 + 托板 + 木盒（底板 / 四壁对接 / 5 片隔板，隔板落在格子中线上）
        bb = L['baitBox']; cy = bb['c'][1]; w, d, hh = bb['w'], bb['d'], bb['h']
        y0, yb, yt = cy - hh / 2 - 0.006, cy - hh / 2 + 0.006, cy + hh / 2
        g = Mesh(); lathe(g, [(0.0, 0.0), (0.085, 0.0), (0.086, 0.012), (0.07, 0.022), (0.03, 0.028), (0.0, 0.028)], 40, TILE['wood_dark']); g.V = [np.array([p[0], p[2], p[1]]) for p in g.V]; m.add(g)
        g = Mesh(); lathe(g, [(0.0, 0.026), (0.023, 0.026), (0.021, 0.06), (0.019, y0 - 0.03), (0.024, y0 - 0.02), (0.0, y0 - 0.02)], 20, TILE['wood_dark_v']); g.V = [np.array([p[0], p[2], p[1]]) for p in g.V]; m.add(g)
        def ub(lo, hi, tile, bv=0.0015): bbox(m, lo, hi, TILE[tile], bv)   # 这里已经是 Unity 坐标，最后统一换算
        ub((-0.06, y0 - 0.0201, -0.05), (0.06, y0, 0.05), 'wood_dark')
        ub((-w / 2, y0, -d / 2), (w / 2, yb, d / 2), 'wood')
        for sg in (-1, 1):
            ub((-w / 2, yb, sg * d / 2 - (0.012 if sg > 0 else 0)), (w / 2, yt, sg * d / 2 + (0.012 if sg < 0 else 0)), 'wood')
            ub((sg * w / 2 - (0.008 if sg > 0 else 0), yb, -d / 2 + 0.012), (sg * w / 2 + (0.008 if sg < 0 else 0), yt, d / 2 - 0.012), 'wood')   # 端墙 8 mm：最外格的饵（宽 27 mm）离墙还有 2 mm
        for k in range(5):
            x = -w / 2 + 0.024 + (k + 0.5) * (w - 0.048) / 5
            ub((x - 0.0025, yb, -d / 2 + 0.012), (x + 0.0025, yt - 0.014, d / 2 - 0.012), 'wood', 0.0008)
    elif NAME == 'ab_stool':                       # 鱼篓凳（原点 = 凳子正下方地面）：车木圆凳面 + 三条外撇的腿（榫进凳面）+ 三根横撑（两端插进腿里）
        k = L['basket']; stand = k['c'][1] - k['h']; R0 = k['r'] * 0.95
        g = Mesh(); lathe(g, [(0.0, stand - 0.03), (R0 - 0.006, stand - 0.03), (R0, stand - 0.024), (R0, stand - 0.006), (R0 - 0.006, stand - 0.0002), (0.0, stand - 0.0002)], 48, TILE['wood_dark']); g.V = [np.array([p[0], p[2], p[1]]) for p in g.V]; m.add(g)
        legs = []
        for i in range(3):
            a = 2 * math.pi * i / 3 + 0.3; d = np.array([math.cos(a), 0, math.sin(a)])
            top = d * R0 * 0.62 + np.array([0, stand - 0.02, 0]); bot = d * R0 * 0.85
            legs.append((top, bot)); ytube(m, bot, top, 0.013, 12, 'wood_dark')
        for i in range(3):
            (t0, b0), (t1, b1) = legs[i], legs[(i + 1) % 3]
            p0 = b0 + (t0 - b0) * 0.35; p1 = b1 + (t1 - b1) * 0.35; dd = (p1 - p0) / np.linalg.norm(p1 - p0)
            ytube(m, p0 + dd * 0.004, p1 - dd * 0.004, 0.007, 10, 'wood_dark')
    elif NAME == 'ab_book':                        # 图鉴书（摊开；原点 = 书的局部原点）：一整张封面（含书脊）+ 左右两叠书页（顶面中间平、靠书脊下沉、外沿微卷）
        ub_ = lambda lo, hi, tile, bv=0.001: bbox(m, lo, hi, TILE[tile], bv)
        ub_((-0.137, -0.0125, -0.066), (0.137, -0.0095, 0.066), 'leather', 0.0012)
        for sg in (-1, 1):
            xs = np.linspace(0.0025, 0.128, 30)
            def top_y(x):
                yv = 0.008
                if x < 0.012: yv -= 0.005 * (1 - x / 0.012) ** 2
                if x > 0.122: yv -= 0.002 * ((x - 0.122) / 0.006) ** 2
                return yv
            prof = [(sg * x, top_y(x)) for x in xs] + [(sg * 0.128, -0.0095), (sg * 0.0025, -0.0095)]
            if sg < 0: prof = list(reversed(prof))
            n = len(prof); zf, zb = -0.061, 0.061
            F = [m.v((x, y, zf)) for x, y in prof]; Bk = [m.v((x, y, zb)) for x, y in prof]
            for i in range(n):
                j = (i + 1) % n; top = i < 29
                T = TILE['page'] if top else TILE['pageedge']
                m.f((F[i], F[j], Bk[j], Bk[i]), (tuv(T, abs(prof[i][0]) / 0.13, 0.0), tuv(T, abs(prof[j][0]) / 0.13, 0.0), tuv(T, abs(prof[j][0]) / 0.13, 1.0), tuv(T, abs(prof[i][0]) / 0.13, 1.0)))
            T = TILE['pageedge']
            m.f(tuple(F), tuple(tuv(T, 0.5, (y + 0.0095) / 0.018) for x, y in prof)); m.f(tuple(reversed(Bk)), tuple(tuv(T, 0.5, (y + 0.0095) / 0.018) for x, y in reversed(prof)))


def slab(m, outline, z0, z1, bevel, tile, uvbox):
    """把 xy 平面上的多边形（逆时针）挤成 z0..z1 的板，所有边倒角；UV 按 uvbox=(x0, y0, x1, y1) 平面投影（正面看是整张贴图）"""
    bm = bmesh.new()
    vs = [bm.verts.new((x, y, z0)) for x, y in outline]
    f = bm.faces.new(vs)
    r = bmesh.ops.extrude_face_region(bm, geom=[f])
    top = [e for e in r['geom'] if isinstance(e, bmesh.types.BMVert)]
    bmesh.ops.translate(bm, verts=top, vec=(0, 0, z1 - z0))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=2, affect='EDGES', profile=0.5)
    base = len(m.V); idx = {}
    for v in bm.verts: idx[v] = m.v(tuple(v.co))
    x0, y0, x1, y1 = uvbox
    for fc in bm.faces:
        m.f(tuple(idx[l.vert] for l in fc.loops), tuple(tuv(tile, (l.vert.co.x - x0) / (x1 - x0), (l.vert.co.y - y0) / (y1 - y0)) for l in fc.loops))
    bm.free()


def rivet(m, p, n, r=0.0019, tile='iron'):
    """圆头铆钉：底面埋进板里 0.4 mm，圆顶朝 n"""
    g = Mesh(); lathe(g, [(0.0, -0.0004), (r, -0.0004), (r * 0.95, 0.0003), (r * 0.6, 0.0011), (0.0, 0.0013)], 12, TILE[tile])
    n = np.asarray(n, float); n = n / np.linalg.norm(n); ax = np.cross([0.0, 0.0, 1.0], n); sn = np.linalg.norm(ax)
    R = np.eye(3) if (sn < 1e-9 and n[2] > 0) else (rot((1, 0, 0), math.pi) if sn < 1e-9 else rot(ax, math.atan2(sn, n[2])))
    m.add(g, R, p)


def build():
    m = Mesh(); kind = NAME
    if NAME.startswith('ab_bait_'):
        k = NAME[8:]; m.add(bait_piece(k, {'moon': 0.02, 'glow': 0.024, 'thunder': 0.026, 'shrimp': 0.026, 'sweet': 0.018, 'dough': 0.024}[k]))
    elif NAME.startswith('ab_jar_'):
        k = NAME[7:]
        lathe(m, JAR_OUT + JAR_IN, 48, TILE['glass'], mat=1)
        lathe(m, CORK, 40, TILE['cork'])
        size, cnt = {'moon': (0.013, 26), 'glow': (0.018, 8), 'thunder': (0.016, 16), 'shrimp': (0.017, 14), 'sweet': (0.0085, 90)}[k]   # 约半瓶
        pieces = [(bait_piece(k, size * RNG.uniform(0.85, 1.1)), 1) for _ in range(cnt)]
        got = settle(m, pieces, 0.0262, 0.0038, 0.05)
        print('PROPS settled', got, '/', cnt)
    elif NAME == 'ab_coinjar':
        out = [(0.0, 0.0), (0.056, 0.0), (0.061, 0.005), (0.062, 0.015), (0.062, 0.13), (0.059, 0.142), (0.055, 0.146), (0.055, 0.15),
                                    (0.0585, 0.152), (0.0585, 0.158), (0.057, 0.16)]
        inn = [(0.0525, 0.16), (0.0525, 0.1465), (0.0575, 0.1415), (0.0605, 0.13), (0.0605, 0.016), (0.059, 0.0065), (0.054, 0.003), (0.0, 0.003)]
        lathe(m, out + inn, 64, TILE['glass'], mat=1)
        K = 160; rr = 0.0032; rmaj = 0.055 + rr + 0.0003; zc = 0.1475 + 0.0005
        pts = [(rmaj * math.cos(2 * math.pi * i / K), rmaj * math.sin(2 * math.pi * i / K), zc) for i in range(K)]
        fr = [(np.array([math.cos(2 * math.pi * i / K), math.sin(2 * math.pi * i / K), 0.0]), np.array([0, 0, 1.0])) for i in range(K)]
        tube(m, pts, rr, 8, TILE['rope'], closed=True, rep=20, frames=fr)
    elif NAME == 'ab_coin':                         # 方孔钱：从方孔到外圆按比例 s 插值，内郭 / 钱肉 / 外郭三级高度
        K = 64; R0, HS = 0.017, 0.0046
        circ = [np.array([R0 * math.cos(2 * math.pi * k / K + math.pi / 4), R0 * math.sin(2 * math.pi * k / K + math.pi / 4)]) for k in range(K)]
        sq = []
        for k in range(K):
            a = 2 * math.pi * k / K + math.pi / 4; c, s = math.cos(a), math.sin(a); f = HS / max(abs(c), abs(s)); sq.append(np.array([c * f, s * f]))
        S_ = [0.0, 0.1, 0.14, 0.86, 0.9, 1.0]; Hh = [0.0011, 0.0011, 0.00075, 0.00075, 0.0011, 0.0011]
        def P(k, i, sgn): xy = sq[k] * (1 - S_[i]) + circ[k] * S_[i]; return (xy[0], xy[1], sgn * Hh[i])
        top = [[m.v(P(k, i, 1)) for k in range(K)] for i in range(6)]; bot = [[m.v(P(k, i, -1)) for k in range(K)] for i in range(6)]
        def cuv(k, i): xy = sq[k] * (1 - S_[i]) + circ[k] * S_[i]; return tuv(TILE['coin'], 0.5 + xy[0] / (2 * R0), 0.5 + xy[1] / (2 * R0))
        for k in range(K):
            k2 = (k + 1) % K
            for i in range(5):
                m.f((top[i][k], top[i + 1][k], top[i + 1][k2], top[i][k2]), (cuv(k, i), cuv(k, i + 1), cuv(k2, i + 1), cuv(k2, i)))
                m.f((bot[i][k2], bot[i + 1][k2], bot[i + 1][k], bot[i][k]), (cuv(k2, i), cuv(k2, i + 1), cuv(k, i + 1), cuv(k, i)))
            for i in (0, 5):
                m.f((bot[i][k], top[i][k], top[i][k2], bot[i][k2]), (cuv(k, i), cuv(k, i), cuv(k2, i), cuv(k2, i)))
    elif NAME == 'ab_spool':                        # 线轴：一整块车出来的木轴（两片轴盘 + 轴芯 + 中孔）+ 线身 + 最外层螺旋线
        wood = [(0.004, 0.0), (0.0275, 0.0), (0.028, 0.0006), (0.028, 0.0054), (0.0275, 0.006), (0.009, 0.006), (0.009, 0.054), (0.0275, 0.054),
                                        (0.028, 0.0546), (0.028, 0.0594), (0.0275, 0.06), (0.004, 0.06)]
        lathe(m, wood, 48, TILE['wood'], closed=True)
        rt = 0.0205; lathe(m, [(0.0092, 0.0063), (rt, 0.0063), (rt, 0.0537), (0.0092, 0.0537)], 48, TILE['thread'], mat=1, closed=True, rep=4)   # 槽 1 = 线（按档位染色）
        rr, pitch = 0.0015, 0.0031; z0, z1 = 0.0063 + rr + 0.0002, 0.0537 - rr - 0.0002; turns = (z1 - z0) / pitch; K = int(turns * 40)
        pts = [((rt + rr + 0.0001) * math.cos(2 * math.pi * turns * i / K), (rt + rr + 0.0001) * math.sin(2 * math.pi * turns * i / K), z0 + (z1 - z0) * i / K) for i in range(K + 1)]
        tube(m, pts, rr, 8, TILE['thread'], rep=int(turns * 4), mat=1)
    elif NAME == 'ab_lamp':                         # 夜灯：提灯（纸面随竹骨起褶、壁厚 1.2 mm）+ 底座木圈带底板 + 顶木圈 + 铁丝提梁
        zb, zt, n = 0.02, 0.16, 90
        def rr(z):
            t = (z - zb) / (zt - zb); return 0.055 * (0.62 + 0.38 * math.sin(math.pi * t))
        zs = [zb + (zt - zb) * i / n for i in range(n + 1)]
        outer = [(rr(z), z) for z in zs]; inner = [(rr(z) - 0.0012, z) for z in reversed(zs)]
        lathe(m, outer + inner, 64, TILE['paper'], closed=True)
        for j in range(1, 13):                   # 竹骨：13 道细竹圈贴在纸外（离纸面 0.1 mm，不穿插）
            z = zb + (zt - zb) * j / 13; rb = 0.0008; rc = rr(z) + rb + 0.0001; K = 96
            pts = [(rc * math.cos(2 * math.pi * i / K), rc * math.sin(2 * math.pi * i / K), z) for i in range(K)]
            fr = [(np.array([math.cos(2 * math.pi * i / K), math.sin(2 * math.pi * i / K), 0.0]), np.array([0, 0, 1.0])) for i in range(K)]
            tube(m, pts, rb, 6, TILE['wood'], closed=True, rep=8, frames=fr)
        lathe(m, [(0.0, 0.013), (0.0062, 0.013), (0.0062, 0.041), (0.0055, 0.0435), (0.0, 0.0435)], 24, TILE['dough'])   # 蜡烛立在底板上
        tube(m, [(0, 0, 0.0425), (0, 0, 0.0475), (0.0006, 0, 0.049)], 0.0005, 5, TILE['eye'])
        m.V = [p - np.array([0, 0, 0.010]) for p in m.V]   # 底面落到 z = 0（程序道具导入后保留建模原点）                          # 烛芯（下端埋进蜡里）
        lathe(m, [(0.0, 0.010), (0.0365, 0.010), (0.0365, 0.0198), (0.029, 0.0198), (0.029, 0.013), (0.0, 0.013)], 48, TILE['wood_dark'])
        lathe(m, [(0.029, 0.1602), (0.0365, 0.1602), (0.0365, 0.170), (0.029, 0.170)], 48, TILE['wood_dark'], closed=True)
        q = 40; pts = [(0.033 * math.cos(math.pi * i / (q - 1)), 0.0, 0.166 + 0.036 * math.sin(math.pi * i / (q - 1))) for i in range(q)]
        tube(m, pts, 0.0012, 6, TILE['wire'], up=(0, 1, 0))
    elif NAME == 'ab_board':                        # 告示板（面朝 Blender −Y = 游戏里朝玩家）：软木板 + 四根对接木框 + 立柱贴住木框背面 + 十字地脚 + 压顶板
        ob = layout()['orderBoard']; W, Hh, ZC = ob['w'], ob['h'], ob['c'][1]   # 尺寸取自 layout.json；软木正面在 −Y 0.01（便签贴在 0.016）
        zt = ZC + Hh / 2 + 0.024
        bbox(m, (-W / 2, -0.01, ZC - Hh / 2), (W / 2, 0.01, ZC + Hh / 2), TILE['cork'], 0.001)
        for fi in range(len(m.F)):                                                                     # 软木正面单独一个材质槽：细颗粒软木贴图按 0.25 m 平铺（11-26 用户：板子贴图丑——图集一格拉满 0.7 m 太糊）
            P_ = [m.V[i] for i in m.F[fi]]; n_ = np.cross(P_[1] - P_[0], P_[2] - P_[0]); ln = np.linalg.norm(n_)
            if ln > 0 and abs(n_[1]) / ln > 0.999 and max(p[1] for p in P_) < -0.0095:
                m.MAT[fi] = 1; m.UV[fi] = tuple((float(p[0] / 0.25), float(p[2] / 0.25)) for p in P_)
        for sgn in (-1, 1):
            bbox(m, (-W / 2 - 0.024, -0.017, ZC + sgn * (Hh / 2 + 0.012) - 0.012), (W / 2 + 0.024, 0.013, ZC + sgn * (Hh / 2 + 0.012) + 0.012), TILE['wood'])
            bbox(m, (sgn * (W / 2 + 0.012) - 0.012, -0.017, ZC - Hh / 2), (sgn * (W / 2 + 0.012) + 0.012, 0.013, ZC + Hh / 2), TILE['wood'])
        bbox(m, (-0.015, 0.013, 0.03), (0.015, 0.043, zt), TILE['wood_dark'])                          # 立柱：站在地脚上、顶到压顶板
        bbox(m, (-0.18, 0.003, 0.0), (0.18, 0.053, 0.03), TILE['wood_dark'])                           # 地脚横档（沿板宽）
        bbox(m, (-0.025, -0.055, 0.0), (0.025, 0.003, 0.03), TILE['wood_dark'])                         # 地脚纵档前半（和横档对接）
        bbox(m, (-0.025, 0.053, 0.0), (0.025, 0.105, 0.03), TILE['wood_dark'])                          # 地脚纵档后半
        bbox(m, (-W / 2 - 0.05, -0.04, zt), (W / 2 + 0.05, 0.06, zt + 0.016), TILE['wood_dark'], 0.003)  # 压顶板
    elif NAME == 'ab_scale':                        # 日式老上皿秤（表盘朝 −Y = 游戏里朝玩家）：四只橡胶脚 + 搪瓷外壳（上窄下宽、圆角、正面竖直）+ 表盘鼓包 + 表盘 / 铜表圈 / 微鼓玻璃 + 立柱 + 十字托架 + 卷边秤盘；指针在游戏里另放、会转
        for sx in (-1, 1):
            for sy in (-1, 1):
                g = Mesh(); lathe(g, [(0.0, 0.0), (0.0055, 0.0), (0.0066, 0.0015), (0.0064, 0.0068), (0.0, 0.0068)], 16, TILE['wire']); m.add(g, np.eye(3), (sx * 0.036, sy * 0.029, 0))   # 脚顶埋进壳底 0.8 mm
        bbox(m, (-0.052, -0.039, 0.006), (0.052, 0.042, 0.09), TILE['enamel'], 0.013, 5, taper=(0.8, 1.0))
        Rf = rot((1, 0, 0), math.pi / 2); DZ = 0.0475                         # 车削轴 z → −Y（朝前）
        for prof, tile, mat, closed in (([(0.0, 0.033), (0.0306, 0.033), (0.0306, 0.0404), (0.0, 0.0404)], 'enamel', 0, False),   # 表盘鼓包：从壳里鼓出来托住表圈
                                ([(0.0, 0.0425), (0.02585, 0.0425), (0.02585, 0.0405), (0.0, 0.0405)], 'dial', 0, False),
                                ([(0.026, 0.0405), (0.030, 0.0405), (0.030, 0.0455), (0.029, 0.047), (0.026, 0.047)], 'brass', 0, True),
                                ([(0.0, 0.0472), (0.012, 0.0469), (0.02595, 0.0461), (0.02595, 0.0452), (0.0, 0.0452)], 'glass', 1, False)):
            g = Mesh(); lathe(g, prof, 48, TILE[tile], mat=mat, closed=closed); m.add(g, Rf, (0, 0, DZ))
        lathe(m, [(0.0, 0.088), (0.0065, 0.088), (0.0065, 0.091), (0.0045, 0.093), (0.0045, 0.1085), (0.0, 0.1085)], 24, TILE['brass'])
        for j in range(4):                            # 十字托架：四根铜条从立柱伸到盘底，梢头顶进盘底 0.5 mm
            d = np.array([math.cos(j * math.pi / 2 + math.pi / 4), math.sin(j * math.pi / 2 + math.pi / 4), 0.0])
            tube(m, [d * 0.003 + np.array([0, 0, 0.1035]), d * 0.02 + np.array([0, 0, 0.1064]), d * 0.038 + np.array([0, 0, 0.1082])], 0.0016, 8, TILE['brass'])
        lathe(m, [(0.0, 0.108), (0.044, 0.1095), (0.057, 0.117), (0.062, 0.1245), (0.0612, 0.1258), (0.0598, 0.125), (0.0555, 0.1185), (0.0435, 0.1115), (0.0, 0.110)], 64, TILE['brass'])
    elif NAME == 'ab_crate':                        # 订单箱（杉木投函箱，正面朝 −Y = 游戏里朝玩家；原点 = 箱底中心）：两根垫木 + 四壁各两块拼板 + 底板 + 带投入口的框盖 + 铁包角与铆钉 + 正面铜搭扣、吊环和小铜锁 + 两侧麻绳提手
        W, D, H0, H1, TW = 0.075, 0.065, 0.012, 0.112, 0.01     # 半宽 / 半深 / 壁底 / 壁顶 / 板厚
        for sx in (-1, 1): bbox(m, (sx * 0.05 - 0.009, -D + 0.004, 0.0), (sx * 0.05 + 0.009, D - 0.004, H0), TILE['wood_dark'], 0.002)
        for z0, z1 in ((H0, 0.062), (0.062, H1)):
            bbox(m, (-W, -D, z0), (W, -D + TW, z1), TILE['wood'], 0.0012)
            bbox(m, (-W, D - TW, z0), (W, D, z1), TILE['wood'], 0.0012)
            for sx in (-1, 1): bbox(m, (min(sx * W, sx * (W - TW)), -D + TW, z0), (max(sx * W, sx * (W - TW)), D - TW, z1), TILE['wood'], 0.0012)   # 侧壁夹在前后壁之间
        bbox(m, (-W + TW, -D + TW, H0), (W - TW, D - TW, H0 + 0.008), TILE['wood_dark'], 0.001)
        Z1, LX, LY, OX, OY0, OY1 = H1 + 0.012, W + 0.004, D + 0.004, 0.045, -0.032, 0.022   # 盖：四周出檐 4 mm，中间投入口 9 × 5.4 cm
        bbox(m, (-LX, -LY, H1), (LX, OY0, Z1), TILE['wood_dark'], 0.002)
        bbox(m, (-LX, OY1, H1), (LX, LY, Z1), TILE['wood_dark'], 0.002)
        for sx in (-1, 1): bbox(m, (min(sx * LX, sx * OX), OY0, H1), (max(sx * LX, sx * OX), OY1, Z1), TILE['wood_dark'], 0.002)
        PT, PA = 0.0012, 0.022                        # 包角铁片厚 / 每边长
        for sx in (-1, 1):
            for sy in (-1, 1):
                for z0 in (H0 + 0.003, H1 - 0.023):
                    z1 = z0 + 0.02; zc = (z0 + z1) / 2
                    bbox(m, (min(sx * (W - PA), sx * (W + PT)), min(sy * D, sy * (D + PT)), z0), (max(sx * (W - PA), sx * (W + PT)), max(sy * D, sy * (D + PT)), z1), TILE['iron'], 0.0004)   # 正 / 背面那片（包住转角）
                    bbox(m, (min(sx * W, sx * (W + PT)), min(sy * (D - PA), sy * D), z0), (max(sx * W, sx * (W + PT)), max(sy * (D - PA), sy * D), z1), TILE['iron'], 0.0004)
                    rivet(m, (sx * (W - PA / 2), sy * (D + PT), zc), (0, sy, 0)); rivet(m, (sx * (W + PT), sy * (D - PA / 2), zc), (sx, 0, 0))
        HY = -D - PT                                  # 搭扣片正面
        bbox(m, (-0.011, HY, 0.084), (0.011, -D, 0.106), TILE['brass'], 0.0004)
        rivet(m, (-0.0065, HY, 0.1005), (0, -1, 0), tile='brass'); rivet(m, (0.0065, HY, 0.1005), (0, -1, 0), tile='brass')
        ER, EZ, RR = 0.005, 0.094, 0.0075; YR = HY - 0.0021
        tube(m, [(0.0, HY + 0.0008 - ER * math.sin(math.pi * i / 16), EZ + ER * math.cos(math.pi * i / 16)) for i in range(17)], 0.001, 8, TILE['brass'])   # 搭扣眼：半圆，两头扎进搭扣片
        tube(m, [(RR * math.sin(2 * math.pi * i / 32), YR, EZ - RR + RR * math.cos(2 * math.pi * i / 32)) for i in range(32)], 0.0011, 8, TILE['brass'], closed=True, up=(0, 1, 0))   # 锁梁（圆环）穿过搭扣眼
        bbox(m, (-0.0075, YR - 0.003, 0.066), (0.0075, YR + 0.003, 0.0815), TILE['brass'], 0.0018)   # 小铜锁，锁梁下半截藏在锁身里；背面离箱壁 0.3 mm
        bbox(m, (-0.0009, YR - 0.0033, 0.07), (0.0009, YR - 0.0028, 0.0755), TILE['iron'], 0.0002)   # 锁眼
        for sx in (-1, 1):                            # 麻绳提手：从侧壁的孔里穿出来，往下垂一点再穿回去
            pts = [(sx * (W - 0.004), -0.028, 0.088)]
            for i in range(17):
                t = i / 16; pts.append((sx * (W + 0.0035 + 0.0075 * math.sin(math.pi * t)), -0.028 + 0.056 * t, 0.088 - 0.014 * math.sin(math.pi * t)))
            pts.append((sx * (W - 0.004), 0.028, 0.088))
            tube(m, pts, 0.0028, 10, TILE['rope'], rep=3)
    elif NAME in ('ab_float', 'ab_float_lucky'):    # 玉浮漂：水滴形漂身（下白上红）+ 插进漂身的天线（荧光尖）+ 底部系线的铁丝环；漂身中心在原点
        lathe(m, [(0.0, -0.017), (0.004, -0.0165), (0.010, -0.012), (0.0145, -0.004), (0.0152, 0.002), (0.0135, 0.009), (0.009, 0.014), (0.003, 0.0166), (0.0, 0.017)], 32, TILE['float'])
        lathe(m, [(0.0, 0.012), (0.0016, 0.012), (0.0014, 0.05), (0.0012, 0.058), (0.0, 0.0595)], 12, TILE['antenna'])
        K = 24; pts = [(0.0025 * math.sin(2 * math.pi * i / K), 0.0, -0.0192 - 0.0025 * math.cos(2 * math.pi * i / K)) for i in range(K)]
        tube(m, pts, 0.00045, 6, TILE['wire'], closed=True, up=(0, 1, 0))
        if NAME == 'ab_float_lucky':                # 好运浮漂：天线顶上一棵四叶草（四片心形小叶 + 一点叶柄），叶片根部插在天线尖里
            for j in range(4):
                lf = Mesh(); lumpy(lf, 0.005, TILE['leaf'], 0.05, 50 + j, seg=14, rings=8, squash=0.22)
                Rj = rot((0, 0, 1), j * math.pi / 2) @ rot((1, 0, 0), 0.25)
                m.add(lf, Rj @ np.diag([1.0, 1.25, 1.0]), Rj @ np.array([0, 0.0055, 0]) + np.array([0, 0, 0.0605]))
    elif NAME == 'ab_teru':                         # 晴天娃娃（原点 = 吊绳顶端，娃娃往 −Z 垂下；脸朝 −Y = 游戏里朝玩家）：棉布包的头 + 脖子扎一圈红绳 + 下摆是有厚度的布（自然褶、越往下越大）+ 墨点眼睛和弯弯的嘴 + 吊绳
        HZ, HR = -0.085, 0.022                    # 头心高度 / 头半径
        lathe(m, [(0.0, HZ - HR * 0.92)] + [(HR * math.sin(math.pi * i / 14) * (1.0 + 0.04 * math.sin(math.pi * i / 7)), HZ - HR * math.cos(math.pi * i / 14) * (0.92 if i < 7 else 1.0)) for i in range(1, 14)] + [(0.0, HZ + HR)], 28, TILE['page'])
        # 下摆：外层从脖子一路张开到裙边（褶的幅度越往下越大），裙边一圈 1.2 mm 厚的边，再贴着外层内侧回到脖子 → 闭合的薄布壳
        SEG, RINGS, z0, z1, r0, r1, TH = 40, 12, HZ - HR * 0.80, HZ - HR * 0.80 - 0.05, HR * 0.62, 0.034, 0.0012
        def ring(i, inner):
            s_ = i / RINGS; z = z0 + (z1 - z0) * s_; rb = r0 + (r1 - r0) * (s_ ** 0.75); a_ = 0.16 * (s_ ** 1.4)
            pts = []
            for k in range(SEG):
                th_ = 2 * math.pi * k / SEG; rr = rb * (1 + a_ * math.sin(7 * th_ + 0.4) + 0.4 * a_ * math.sin(11 * th_ + 1.3)) - (TH if inner else 0)
                pts.append(m.v((rr * math.cos(th_), rr * math.sin(th_), z + (0.003 * (s_ ** 2) * math.sin(5 * th_) if True else 0))))
            return pts
        outer = [ring(i, False) for i in range(RINGS + 1)]; inner = [ring(i, True) for i in range(RINGS + 1)]
        for i in range(RINGS):
            for k in range(SEG):
                k2 = (k + 1) % SEG; u0, u1 = tile_u(k, SEG, 2); v0, v1 = i / RINGS, (i + 1) / RINGS
                m.f((outer[i][k], outer[i][k2], outer[i + 1][k2], outer[i + 1][k]), (tuv(TILE['page'], u0, v0), tuv(TILE['page'], u1, v0), tuv(TILE['page'], u1, v1), tuv(TILE['page'], u0, v1)))
                m.f((inner[i][k], inner[i + 1][k], inner[i + 1][k2], inner[i][k2]), (tuv(TILE['page'], u0, v0), tuv(TILE['page'], u0, v1), tuv(TILE['page'], u1, v1), tuv(TILE['page'], u1, v0)))
        for k in range(SEG):                       # 裙边（外 ↔ 内）和领口（外 ↔ 内）各一圈窄边，把壳封起来
            k2 = (k + 1) % SEG; uu = tuv(TILE['page'], 0.5, 0.5)
            m.f((outer[RINGS][k], outer[RINGS][k2], inner[RINGS][k2], inner[RINGS][k]), (uu, uu, uu, uu))
            m.f((outer[0][k], inner[0][k], inner[0][k2], outer[0][k2]), (uu, uu, uu, uu))
        # 脖子上的红绳：一圈闭合的圆管压在领口上（领口藏在绳圈里，不露缝）
        K = 36; zt = z0 - 0.0005; rt = r0 + 0.0016
        tube(m, [(rt * math.cos(2 * math.pi * i / K), rt * math.sin(2 * math.pi * i / K), zt) for i in range(K)], 0.0024, 8, TILE['silk'], closed=True)
        bow = Mesh(); lumpy(bow, 0.0042, TILE['silk'], 0.08, 71, seg=12, rings=8, squash=0.55); m.add(bow, rot((0, 0, 1), 0.0), np.array([0.0, -(rt + 0.0035), zt]))   # 前面一个小结
        # 脸（朝 −Y）：两颗墨点眼 + 弯弯的嘴（细管弧线），都嵌进头面 0.4 mm
        for sx in (-1, 1):
            e = Mesh(); lumpy(e, 0.0022, TILE['iron'], 0.02, 80 + sx, seg=12, rings=8, squash=0.45)
            d = np.array([sx * 0.33, -0.92, 0.2]); d = d / np.linalg.norm(d); Re = rot((1, 0, 0), -math.pi / 2)
            m.add(e, Re, np.array([0, 0, HZ]) + d * (HR - 0.0004))
        arc = []
        for i in range(9):
            a_ = -0.5 + i / 8.0; d = np.array([0.28 * a_ * 2.2, -0.96, -0.05 - 0.12 * (1 - (2 * a_) ** 2)]); d = d / np.linalg.norm(d); arc.append(tuple(np.array([0, 0, HZ]) + d * (HR + 0.0002)))
        tube(m, arc, 0.0007, 6, TILE['iron'])
        # 吊绳：从头顶扎进头里 2 mm，往上到原点
        tube(m, [(0.0, 0.0, HZ + HR - 0.002), (0.0, 0.0, HZ + HR + 0.02), (0.0, 0.0, 0.0)], 0.0008, 6, TILE['rope'])
    elif NAME == 'ab_needle':                       # 秤的指针：冲压钢片（尖头 + 尾部配重），正面朝 −Y，转轴在原点上方 5 mm 的轴帽中心
        P = np.array([(0.0, 0.037), (0.0016, 0.006), (0.0024, 0.0), (0.0016, -0.006), (0.0, -0.0075), (-0.0016, -0.006), (-0.0024, 0.0), (-0.0016, 0.006)])
        t = 0.0006; k = len(P); hz = 0.0075        # 尾端正好落在 z = 0：导入后原点 = 尾端，轴心在原点上方 7.5 mm
        top = [m.v((x, -t, y + hz)) for x, y in P]; bot = [m.v((x, t, y + hz)) for x, y in P]
        uvp = lambda i: tuv(TILE['wire'], 0.5 + P[i][0] * 10, 0.2 + P[i][1] * 10)
        m.f(tuple(top), tuple(uvp(i) for i in range(k))); m.f(tuple(reversed(bot)), tuple(uvp(i) for i in reversed(range(k))))
        for i in range(k):
            j = (i + 1) % k; m.f((top[i], bot[i], bot[j], top[j]), (uvp(i), uvp(i), uvp(j), uvp(j)))
        cap = Mesh(); lathe(cap, [(0.0, -0.0012), (0.0032, -0.0012), (0.0035, -0.0007), (0.0035, 0.0), (0.0, 0.0)], 20, TILE['brass'])
        m.add(cap, rot((1, 0, 0), -math.pi / 2), (0, -t, hz))        # 轴帽压在钢片正面
    elif NAME in UNITY_SPACE and NAME not in ('ab_ema', 'ab_tack'):   # 这两件的建模代码在下面，只借用最后的坐标换算
        build_unity(m)
    elif NAME == 'ab_ema':                         # 绘马（鱼名牌）：五边形屋顶形桧木板，1.2 cm 厚、倒角；按 Unity 坐标建：原点 = 板中心，正面朝 −z
        W, H, Hs = 0.24, 0.17, 0.125                  # 宽 / 总高 / 两侧竖边高（往上是屋顶两坡）
        ol = [(-W / 2, -H / 2), (W / 2, -H / 2), (W / 2, -H / 2 + Hs), (0.0, H / 2), (-W / 2, -H / 2 + Hs)]
        slab(m, ol, -0.006, 0.006, 0.0018, TILE['hinoki'], (-W / 2, -H / 2, W / 2, H / 2))
    elif NAME == 'ab_tack':                        # 黄铜图钉（Unity 坐标）：圆顶钉帽朝 −z（对着人）、钉身朝 +z 扎进纸和板；原点 = 钉帽底面中心
        lathe(m, [(0.0, 0.006), (0.0006, 0.006), (0.0006, 0.0), (0.0048, 0.0), (0.0052, -0.0008), (0.0046, -0.0024), (0.003, -0.0036), (0.0, -0.004)], 24, TILE['brass'])
    elif NAME in ('ab_globe', 'ab_globe_ball'):     # 地球仪（整台按 0.8 缩）：车削木底座 + 车削铜立柱 + 铜子午半环（扁带）+ 两根轴销；球单独一个模型（原点 = 球心），游戏里只转球
        C = np.array([0, 0, 0.125]); R0, Rr = 0.05, 0.056
        T = rot((1, 0, 0), -math.radians(23.4)); a = T @ np.array([0, 0, 1.0]); w = T @ np.array([0, 1.0, 0]); nrm = np.array([1.0, 0, 0])
        if NAME == 'ab_globe_ball':
            q = 48; lathe(m, [(R0 * math.cos(math.pi * (i / q - 0.5)), R0 * math.sin(math.pi * (i / q - 0.5))) for i in range(q + 1)], 96, 'map')
            m.V = [T @ p for p in m.V]
        else:
            lathe(m, [(0.0, 0.0), (0.048, 0.0), (0.049, 0.0015), (0.049, 0.006), (0.0465, 0.008), (0.0465, 0.0105), (0.043, 0.0135), (0.034, 0.0165), (0.022, 0.0185), (0.0165, 0.021), (0.0145, 0.025), (0.0, 0.025)], 64, 'gwood')
            lathe(m, [(0.0, 0.024), (0.0085, 0.024), (0.009, 0.0265), (0.0065, 0.0295), (0.0038, 0.031), (0.0038, 0.048), (0.0058, 0.0505), (0.0058, 0.0535), (0.0038, 0.056), (0.0038, C[2] - Rr + 0.0005), (0.0, C[2] - Rr + 0.0005)], 24, 'brass')
            K = 72; pts, fr = [], []
            for i in range(K + 1):
                t = math.pi * i / K; d = math.cos(t) * a + math.sin(t) * w
                pts.append(C + Rr * d); fr.append((nrm, d))   # 扁带的宽面在环所在平面里（真子午环是一圈扁铜环，正面能看到）
            tube(m, pts, 0.0028, 12, 'brass', frames=fr, flat=0.3)
            for sgn in (1, -1):                        # 轴销：从半环端头穿出，内端停在球面外 0.4 mm（球能转）
                pin = Mesh(); lathe(pin, [(0.0, R0 + 0.0004), (0.0014, R0 + 0.0004), (0.0014, Rr + 0.0022), (0.0022, Rr + 0.0026), (0.0018, Rr + 0.0036), (0.0, Rr + 0.0036)], 16, 'brass')
                m.add(pin, T if sgn > 0 else T @ rot((1, 0, 0), math.pi), C)
        m.V = [np.asarray(p) * 0.8 for p in m.V]
    return m


# ── 贴图 ──
SW, SH = 256 * GX, 256 * GY
img = np.zeros((SH, SW, 3), np.float32); emis = np.zeros((SH, SW), np.float32)


def pnoise(U, Vv, fx, fy, seed):
    """沿 u 方向周期的值噪声（fx 整数），双线性插值"""
    g = np.random.default_rng(seed).random((fy + 1, fx))
    x = U * fx; y = Vv * fy; x0 = np.floor(x).astype(int); y0 = np.clip(np.floor(y).astype(int), 0, fy - 1); tx = x - x0; ty = y - y0
    x0 %= fx; x1 = (x0 + 1) % fx; y1 = y0 + 1
    tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty)
    a = g[y0, x0] * (1 - tx) + g[y0, x1] * tx; b = g[y1, x0] * (1 - tx) + g[y1, x1] * tx
    return (a * (1 - ty) + b * ty) * 2 - 1


def paint(t, fn, glow=0.0):
    tx, ty = t % GX, t // GX; p = PADF * 256
    yy, xx = np.mgrid[0:256, 0:256].astype(np.float32)
    U = np.clip((xx + 0.5 - p) / (256 - 2 * p), 0, 1); Vv = np.clip((yy + 0.5 - p) / (256 - 2 * p), 0, 1)
    img[ty * 256:(ty + 1) * 256, tx * 256:(tx + 1) * 256] = np.clip(fn(U, Vv), 0, 1)
    emis[ty * 256:(ty + 1) * 256, tx * 256:(tx + 1) * 256] = glow


def C(*c): return np.array(c, np.float32)[None, None]
def mul(c, k): return c * k[..., None]


paint(TILE['cork'], lambda U, V: mul(C(0.72, 0.53, 0.34), 1 + 0.1 * pnoise(U, V, 12, 12, 1) - 0.32 * (pnoise(U, V, 60, 60, 2) > 0.62) - 0.15 * (pnoise(U, V, 90, 90, 3) > 0.7)))
paint(TILE['moon'], lambda U, V: C(0.85, 0.85, 0.96) * (1 + 0.04 * pnoise(U, V, 8, 8, 4))[..., None] + (pnoise(U, V, 3, 3, 5)[..., None] * C(0.05, -0.03, 0.04)), glow=0.55)
paint(TILE['glow'], lambda U, V: mul(C(0.40, 0.86, 0.76), 0.78 + 0.32 * V + 0.06 * pnoise(U, V, 6, 24, 6)), glow=1.0)
paint(TILE['thunder'], lambda U, V: C(0.48, 0.66, 1.0) * (1 + 0.05 * pnoise(U, V, 10, 10, 7))[..., None] + C(0.2, 0.15, 0.0) * np.exp(-((U - 0.5) ** 2 + (V - 0.5) ** 2) * 9)[..., None], glow=1.0)
paint(TILE['shrimp'], lambda U, V: mul(C(0.94, 0.55, 0.44), (1 - 0.22 * np.exp(-((U * 9 % 1) - 0.5) ** 2 / 0.004)) * (0.92 + 0.12 * np.abs(np.sin(np.pi * V))) * (1 + 0.05 * pnoise(U, V, 20, 8, 8))) + C(0.05, 0.04, 0.03) * (pnoise(U, V, 40, 30, 9) > 0.55)[..., None])
paint(TILE['sweet'], lambda U, V: mul(C(0.90, 0.64, 0.27), 1 + 0.07 * pnoise(U, V, 10, 10, 10) - 0.3 * (pnoise(U, V, 50, 40, 11) > 0.66)))
paint(TILE['dough'], lambda U, V: mul(C(0.95, 0.90, 0.78), 1 + 0.05 * pnoise(U, V, 8, 8, 12) + 0.05 * (pnoise(U, V, 70, 60, 13) > 0.6) - 0.06 * (pnoise(U, V, 40, 40, 14) > 0.65)))
paint(TILE['wood'], lambda U, V: mul(C(0.72, 0.50, 0.29), 1 + 0.09 * np.sin(2 * np.pi * (V * 14 + 0.35 * pnoise(U, V, 6, 6, 15))) + 0.04 * pnoise(U, V, 30, 60, 16)))
paint(TILE['thread'], lambda U, V: mul(C(0.95, 0.93, 0.88), 1 + 0.04 * np.sin(2 * np.pi * (U * 6 + V * 12)) + 0.03 * pnoise(U, V, 24, 24, 17)))
paint(TILE['paper'], lambda U, V: mul(C(0.97, 0.92, 0.80), 1 + 0.035 * pnoise(U, V, 40, 6, 18) + 0.025 * pnoise(U, V, 7, 50, 19)))
paint(TILE['wood_dark'], lambda U, V: mul(C(0.32, 0.20, 0.12), 1 + 0.12 * np.sin(2 * np.pi * (V * 10 + 0.3 * pnoise(U, V, 5, 5, 20))) + 0.05 * pnoise(U, V, 30, 30, 21)))
paint(TILE['wire'], lambda U, V: mul(C(0.33, 0.31, 0.29), 1 + 0.08 * pnoise(U, V, 12, 4, 22)))
paint(TILE['rope'], lambda U, V: mul(C(0.56, 0.42, 0.28), 0.82 + 0.26 * (0.5 + 0.5 * np.sin(2 * np.pi * (U * 3 + V * 2)))))
paint(TILE['coin'], lambda U, V: C(0.74, 0.55, 0.28) * (1 + 0.06 * pnoise(U, V, 10, 10, 23))[..., None] + C(-0.05, 0.01, 0.01) * np.clip(pnoise(U, V, 7, 7, 24) - 0.4, 0, 1)[..., None])
paint(TILE['eye'], lambda U, V: mul(C(0.08, 0.07, 0.07), 1 + 0.1 * pnoise(U, V, 4, 4, 25)))
def _dial(U, V):                                   # 表盘：U = 角度、V = 半径方向（盘面占 V 0~0.48）；24 道短刻度 + 4 道长刻度 + 一圈细线
    c = C(0.96, 0.94, 0.87) * np.ones_like(U)[..., None]
    fr = np.abs(((U * 24) % 1) - 0.5); tick = (fr > 0.44) & (V > 0.40) & (V < 0.465)
    fr4 = np.abs(((U * 4) % 1) - 0.5); big = (fr4 > 0.488) & (V > 0.33) & (V < 0.465)
    ring = np.abs(V - 0.472) < 0.004
    return c * (1 - 0.75 * (tick | big | ring))[..., None]
paint(TILE['dial'], _dial)
def _float(U, V):                                  # 漂身：下白上红，腰上一道细黑线（V = 从底到顶）
    c = np.where((V > 0.5)[..., None], C(0.84, 0.2, 0.13), C(0.96, 0.94, 0.88)) * (1 + 0.03 * pnoise(U, V, 8, 8, 40))[..., None]
    return c * (1 - 0.8 * (np.abs(V - 0.5) < 0.012))[..., None]
paint(TILE['float'], _float)
paint(TILE['antenna'], lambda U, V: np.where((V > 0.8)[..., None], C(1.0, 0.62, 0.12), C(0.62, 0.14, 0.1)) * np.ones_like(U)[..., None], glow=0.0)
paint(TILE['brass'], lambda U, V: mul(C(0.82, 0.63, 0.31), 1 + 0.03 * pnoise(U, V, 4, 4, 41) + 0.04 * (0.5 + 0.5 * np.sin(2 * np.pi * (U * 3 + 0.2 * pnoise(U, V, 3, 3, 42))))))   # 只留大块明暗 + 拉丝般的长条（高频噪点在大面上像海绵）
def _bamboo(U, V):                                 # 干竹：顺纹细丝 + tile 两端（u = 0 / 1）是竹节：一道深线 + 旁边一道亮棱
    d = np.minimum(U, 1 - U)
    c = C(0.80, 0.69, 0.41) * (1 + 0.05 * pnoise(U, V, 3, 40, 44) + 0.03 * pnoise(U, V, 8, 120, 45))[..., None]
    return c * (1 - 0.38 * np.exp(-(d / 0.018) ** 2) + 0.08 * np.exp(-((d - 0.05) / 0.02) ** 2))[..., None]
paint(TILE['bamboo'], _bamboo)
paint(TILE['stone'], lambda U, V: mul(C(0.64, 0.64, 0.6), 1 + 0.07 * pnoise(U, V, 6, 6, 46) + 0.05 * pnoise(U, V, 40, 40, 47) - 0.12 * (pnoise(U, V, 90, 90, 48) > 0.62) + 0.08 * (pnoise(U, V, 70, 70, 49) > 0.66)))
paint(TILE['lantern_red'], lambda U, V: mul(C(0.80, 0.17, 0.10), 1 + 0.04 * pnoise(U, V, 30, 6, 50) + 0.03 * pnoise(U, V, 6, 40, 51)), glow=1.0)
paint(TILE['fire'], lambda U, V: mul(C(1.0, 0.86, 0.6), 1 + 0.04 * pnoise(U, V, 20, 20, 52)), glow=1.0)
paint(TILE['wood_dark_v'], lambda U, V: mul(C(0.32, 0.20, 0.12), 1 + 0.1 * np.sin(2 * np.pi * (U * 9 + 0.25 * pnoise(U, V, 3, 4, 57))) + 0.05 * pnoise(U, V, 30, 8, 58)))
paint(TILE['hinoki'], lambda U, V: mul(C(0.90, 0.78, 0.58), 1 + 0.018 * np.sin(2 * np.pi * (V * 34 + 0.9 * pnoise(U, V, 2, 6, 59))) + 0.012 * np.sin(2 * np.pi * (V * 71 + 0.5 * pnoise(U, V, 3, 9, 61))) + 0.025 * pnoise(U, V, 4, 60, 60) - 0.05 * np.exp(-((np.minimum(np.minimum(U, 1 - U), np.minimum(V, 1 - V))) / 0.03) ** 2)))   # 桧木：浅黄、顺纹细（板面横向的年轮条）、四周略深
paint(TILE['leather'], lambda U, V: mul(C(0.46, 0.23, 0.15), 1 + 0.06 * pnoise(U, V, 8, 8, 53) + 0.05 * pnoise(U, V, 70, 70, 54)))
paint(TILE['page'], lambda U, V: mul(C(0.96, 0.93, 0.85), 1 + 0.02 * pnoise(U, V, 30, 30, 55)))
paint(TILE['pageedge'], lambda U, V: mul(C(0.93, 0.89, 0.8), 1 - 0.08 * (0.5 + 0.5 * np.sin(2 * np.pi * V * 40)) + 0.02 * pnoise(U, V, 10, 10, 56)))
paint(TILE['leaf'], lambda U, V: mul(C(0.36, 0.66, 0.34), 1 + 0.06 * pnoise(U, V, 10, 10, 43) - 0.18 * (np.abs(U - 0.5) < 0.02)))
paint(TILE['enamel'], lambda U, V: mul(C(0.70, 0.84, 0.78), 1 + 0.02 * pnoise(U, V, 5, 5, 62) + 0.015 * pnoise(U, V, 30, 30, 63)))   # 薄荷绿搪瓷
paint(TILE['iron'], lambda U, V: mul(C(0.22, 0.2, 0.19), 1 + 0.1 * pnoise(U, V, 8, 8, 64) + 0.08 * (pnoise(U, V, 50, 50, 65) > 0.55)) + C(0.07, 0.025, 0.0) * np.clip(pnoise(U, V, 4, 4, 66) - 0.2, 0, 1)[..., None])   # 黑铁 + 一点锈
paint(TILE['silk'], lambda U, V: mul(C(0.74, 0.17, 0.12), 0.85 + 0.2 * (0.5 + 0.5 * np.sin(2 * np.pi * U * 40))))

S2 = 2048
if NAME in ('ab_globe', 'ab_globe_ball'):
    gi = bpy.data.images.load(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'ArtSource', 'Globe', 'globe_map.png'))
    gm = np.array(gi.pixels[:], np.float32).reshape(gi.size[1], gi.size[0], 4)[..., :3]     # 行 0 = 图的最下一行（南）
    img = np.zeros((S2, S2, 3), np.float32); img[S2 // 2:, :] = gm
    yy, xx = np.mgrid[0:S2 // 2, 0:S2 // 2].astype(np.float32); U, Vv = xx / (S2 // 2), yy / (S2 // 2)
    img[:S2 // 2, :S2 // 2] = np.clip(np.array([0.80, 0.62, 0.30])[None, None] * (1 + 0.06 * pnoise(U, Vv, 14, 14, 30) + 0.03 * pnoise(U, Vv, 70, 70, 31))[..., None], 0, 1)
    img[:S2 // 2, S2 // 2:] = np.clip(np.array([0.55, 0.36, 0.2])[None, None] * (1 + 0.05 * np.sin(2 * np.pi * (Vv * 6 + 0.5 * pnoise(U, Vv, 5, 5, 32))) + 0.05 * pnoise(U, Vv, 40, 40, 33))[..., None], 0, 1)
    emis = np.zeros((S2, S2), np.float32)
m = build()
if NAME in UNITY_SPACE: m.V = [np.array([p[2], -p[0], p[1]]) for p in m.V]   # Unity (x, y, z) → Blender (z, −x, y)
me = bpy.data.meshes.new(NAME); bm = bmesh.new()
bv = [bm.verts.new(tuple(p)) for p in m.V]; uvl = bm.loops.layers.uv.new('UVMap')
for f, uv, mt in zip(m.F, m.UV, m.MAT):
    try: face = bm.faces.new([bv[i] for i in f])
    except ValueError: continue
    face.material_index = mt
    for lp, c in zip(face.loops, uv): lp[uvl].uv = c
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bnd = sum(1 for e in bm.edges if e.is_boundary); nm = sum(1 for e in bm.edges if not e.is_manifold)
bm.to_mesh(me); bm.free()
o = bpy.data.objects.new(NAME, me); bpy.context.scene.collection.objects.link(o)
IH, IW = img.shape[:2]
im = bpy.data.images.new('props_albedo', IW, IH, alpha=False)
im.pixels.foreach_set(np.concatenate([img, np.ones((IH, IW, 1), np.float32)], -1).ravel()); im.pack()
mb = bpy.data.materials.new('M_body'); mb.use_nodes = True
tn = mb.node_tree.nodes.new('ShaderNodeTexImage'); tn.image = im
mb.node_tree.links.new(tn.outputs['Color'], mb.node_tree.nodes['Principled BSDF'].inputs['Base Color'])
me.materials.append(mb)
if any(mt == 1 for mt in m.MAT): mg = bpy.data.materials.new('M_slot1'); me.materials.append(mg)   # 槽 1：玻璃（饵瓶 / 罐 / 秤面）或可染色的线（线轴）
for p in me.polygons: p.use_smooth = True
bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, NAME + '.glb'), export_format='GLB', use_selection=True)
ei = bpy.data.images.new('emis', IW, IH, alpha=False)
ei.pixels.foreach_set(np.repeat(emis[..., None], 4, -1).ravel()); ei.filepath_raw = os.path.join(OUT, 'emis.png'); ei.file_format = 'PNG'; ei.save()
print('PROPS', NAME, 'boundary', bnd, 'nonmanifold', nm, 'tris', sum(len(f) - 2 for f in m.F), 'size', np.round(m.arr().max(0) - m.arr().min(0), 4).tolist())
