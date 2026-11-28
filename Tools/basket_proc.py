"""鱼篓（敞口竹编鱼篓）程序建模：Blender -b -P Tools/basket_proc.py -- <输出.glb>
按真实构造做，不用简单几何体拼：
- 竖向经条（stake）32 根，顺着鼓腹轮廓从底板边一直立到口沿里；
- 横向纬条（weaver）一圈一圈，在经条处内外交替起伏（一压一挑，相邻两圈相位相反），起伏量大于两者厚度之和，所以互不穿插；
- 竹圈口沿（圆管 + 竹节）、颈部双股麻绳（两股螺旋互绞）、编织底板。
每根竹篾都是独立闭合实体（0 开放边 0 非流形）。贴图程序生成 1024²：竹篾横截面明暗 + 深色描边 + 纤维纹 + 竹节，
朝里的面取暗色区域（假 AO：篓子里面背光）。贴图沿篾条方向按整数次重复，近看不糊。"""
import bpy, bmesh, math, sys
import numpy as np

bpy.ops.wm.read_factory_settings(use_empty=True)

OUT = sys.argv[sys.argv.index('--') + 1]
H, R = 0.24, 0.17            # 与 layout 一致：鱼篓高 0.24 m、半径 0.17 m（摆放时 Fit 还会按高度缩放）
SN, NECK, RIM_S = 0.86, 0.58, 0.95
Z0 = 0.006                   # 底板厚度留在地面以上
N_STAKE, M_ROW = 32, 15
WS, TS, TW = 0.0085, 0.0022, 0.0018     # 经条宽 / 经条厚 / 纬条厚
A_WAVE = 0.0028              # 纬条在经条处的内外起伏（经条边缘处 cos≈0.8：0.8A - TW/2 > TS/2，不穿插）
RIM_R = 0.011
STRAND_R, ROPE_OFF = 0.0032, 0.0028


def prof(s):
    u = min(max(s / SN, 0.0), 1.0)
    return R * (NECK + (1 - NECK) * math.sin(math.pi * u) ** 0.8) if s < SN else R * NECK


# 轮廓按弧长参数化（纬条等距排在弧长上，圆底处才不会被拉宽）
SS = np.linspace(0.0, RIM_S, 4001)
PR = np.array([prof(s) for s in SS]); PZ = SS * H + Z0
SEG = np.hypot(np.diff(PR), np.diff(PZ)); ARC = np.concatenate([[0.0], np.cumsum(SEG)])
L_BODY = float(np.interp(SN, SS, ARC)); L_ALL = float(ARC[-1])


def at(a):
    """弧长 a 处：(r, z, nr, nz)，n 为轮廓平面内朝外的法线"""
    r = float(np.interp(a, ARC, PR)); z = float(np.interp(a, ARC, PZ))
    e = 0.0015
    dr = float(np.interp(a + e, ARC, PR) - np.interp(a - e, ARC, PR)); dz = float(np.interp(a + e, ARC, PZ) - np.interp(a - e, ARC, PZ))
    l = math.hypot(dr, dz) or 1.0
    return r, z, dz / l, -dr / l


VS, FS, UVS = [], [], []     # 顶点 / 面（顶点索引）/ 每个面的角 UV


def V(p):
    VS.append(tuple(p)); return len(VS) - 1


PAD = 8 / 1024                 # 每个贴图区域四周留 8 px：mip 缩小时不渗进隔壁区域（否则口沿上会出一条接缝线）


def rect(x0, y0, x1, y1):
    return lambda u, v: (x0 + PAD + (x1 - x0 - 2 * PAD) * u, y0 + PAD + (y1 - y0 - 2 * PAD) * v)


RG = {'WO': rect(0, 0, 0.5, 0.25), 'WI': rect(0, 0.25, 0.5, 0.5), 'SO': rect(0.5, 0, 1, 0.25), 'SI': rect(0.5, 0.25, 1, 0.5),
                        'RIM': rect(0, 0.5, 1, 0.75), 'ROPE': rect(0, 0.75, 0.5, 1), 'BASE': rect(0.5, 0.75, 1, 1)}


def tile_u(i, n, rep):
    """沿路径第 i 段的 (u0, u1)：整数次重复，段界正好落在 tile 边界上"""
    a, b = i * rep / n, (i + 1) * rep / n
    f = math.floor(a + 1e-9)
    return a - f, min(b - f, 1.0)


def strip(sections, closed, outer, inner, rep):
    """4 角截面（[里下, 外下, 外上, 里上] 顺序）沿路径连成实体；侧面：0 下边 1 外面 2 上边 3 里面"""
    ids = [[V(p) for p in sec] for sec in sections]
    n = len(ids); segs = n if closed else n - 1
    for i in range(segs):
        A, B = ids[i], ids[(i + 1) % n]
        u0, u1 = tile_u(i, segs, rep)
        for k in range(4):
            k2 = (k + 1) % 4
            if k == 1: m, v0, v1 = RG[outer], 0.0, 1.0
            elif k == 3: m, v0, v1 = RG[inner], 1.0, 0.0
            elif k == 0: m, v0, v1 = RG[outer], 0.0, 0.05
            else: m, v0, v1 = RG[outer], 0.95, 1.0
            FS.append((A[k], B[k], B[k2], A[k2])); UVS.append((m(u0, v0), m(u1, v0), m(u1, v1), m(u0, v1)))
    if not closed:
        for sec in (ids[0], ids[-1]):
            m = RG[outer]; FS.append(tuple(sec)); UVS.append((m(0.1, 0.0), m(0.1, 0.05), m(0.2, 0.05), m(0.2, 0.0)))


def tube(path, radius_fn, sides, region, rep, frame):
    """闭合圆管（环形路径，截面也闭合）：口沿、麻绳"""
    n = len(path); ids = []
    for i, c in enumerate(path):
        t1, t2 = frame(i)
        ids.append([V(c + radius_fn(i) * (math.cos(2 * math.pi * k / sides) * t1 + math.sin(2 * math.pi * k / sides) * t2)) for k in range(sides)])
    m = RG[region]
    for i in range(n):
        A, B = ids[i], ids[(i + 1) % n]; u0, u1 = tile_u(i, n, rep)
        for k in range(sides):
            k2 = (k + 1) % sides
            FS.append((A[k], B[k], B[k2], A[k2])); UVS.append((m(u0, k / sides), m(u1, k / sides), m(u1, (k + 1) / sides), m(u0, (k + 1) / sides)))


# ── 纬条 ──
K_W = 160
a_start = 0.008; pitch = (L_BODY - a_start - 0.004) / M_ROW; band = pitch * 0.8
top_weave_z = 0.0
for j in range(M_ROW):
    a1 = a_start + j * pitch; a2 = a1 + band
    (r1, z1, nr1, nz1), (r2, z2, nr2, nz2) = at(a1), at(a2)
    secs = []
    for k in range(K_W):
        th = 2 * math.pi * k / K_W; d = np.array([math.cos(th), math.sin(th), 0.0])
        o = A_WAVE * math.cos(N_STAKE / 2 * th + j * math.pi)
        def P(r, z, nr, nz, off): return (r + nr * off) * d + np.array([0, 0, z + nz * off])
        secs.append([P(r1, z1, nr1, nz1, o - TW / 2), P(r1, z1, nr1, nz1, o + TW / 2), P(r2, z2, nr2, nz2, o + TW / 2), P(r2, z2, nr2, nz2, o - TW / 2)])
    strip(secs, True, 'WO', 'WI', 16)
    top_weave_z = max(top_weave_z, z2 + abs(nz2) * (A_WAVE + TW))

# ── 经条（从底板边立到口沿里）──
rim_cz = RIM_S * H + Z0 + RIM_R * 0.5
a_top = L_ALL + (rim_cz - (RIM_S * H + Z0))   # 颈部是竖直的：再往上伸进口沿竹圈中心
for i in range(N_STAKE):
    th = 2 * math.pi * i / N_STAKE; d = np.array([math.cos(th), math.sin(th), 0.0]); t = np.array([-math.sin(th), math.cos(th), 0.0])
    secs = []
    for a in np.linspace(0.0, a_top, 40):
        if a <= L_ALL: r, z, nr, nz = at(a)
        else: r, z, nr, nz = R * NECK, RIM_S * H + Z0 + (a - L_ALL), 1.0, 0.0
        c = r * d + np.array([0, 0, z]); n = nr * d + np.array([0, 0, nz])
        secs.append([c - t * WS / 2 - n * TS / 2, c - t * WS / 2 + n * TS / 2, c + t * WS / 2 + n * TS / 2, c + t * WS / 2 - n * TS / 2])
    strip(secs, False, 'SO', 'SI', 4)

# ── 口沿竹圈 ──
K_R = 128; rim_major = R * NECK + 0.0015
path = [np.array([rim_major * math.cos(2 * math.pi * i / K_R), rim_major * math.sin(2 * math.pi * i / K_R), rim_cz]) for i in range(K_R)]
tube(path, lambda i: RIM_R, 14, 'RIM', 16,
                    lambda i: (np.array([math.cos(2 * math.pi * i / K_R), math.sin(2 * math.pi * i / K_R), 0.0]), np.array([0.0, 0.0, 1.0])))

# ── 颈部双股麻绳：两股绕绳心互绞 ──
rope_tot = ROPE_OFF + STRAND_R
z_lo = top_weave_z + rope_tot + 0.0008; z_hi = rim_cz - RIM_R - rope_tot - 0.0004
rope_z = (z_lo + z_hi) / 2 if z_lo <= z_hi else z_hi
rope_major = R * NECK + TS / 2 + rope_tot + 0.0006
K_P, TWISTS = 448, 28           # 绞距约 22 mm（太密时螺旋角太陡，绳股看着像扭扁带）
for s_i in range(2):
    path, fr = [], []
    for i in range(K_P):
        th = 2 * math.pi * i / K_P; d = np.array([math.cos(th), math.sin(th), 0.0]); up = np.array([0.0, 0.0, 1.0])
        ph = TWISTS * th + s_i * math.pi
        path.append(np.array([0, 0, rope_z]) + rope_major * d + ROPE_OFF * (math.cos(ph) * d + math.sin(ph) * up))
    for i in range(K_P):                      # 标架：按螺旋线真实切线正交化，截面才是圆的
        tg = path[(i + 1) % K_P] - path[i - 1]; tg = tg / np.linalg.norm(tg)
        c = path[i] - (np.array([0, 0, rope_z]) + rope_major * np.array([math.cos(2 * math.pi * i / K_P), math.sin(2 * math.pi * i / K_P), 0.0]))
        n1 = c - tg * np.dot(c, tg); n1 = n1 / np.linalg.norm(n1); n2 = np.cross(tg, n1)
        fr.append((n1, n2))
    tube(path, lambda i: STRAND_R, 8, 'ROPE', TWISTS, lambda i, fr=fr: fr[i])

# ── 编织底板（经条落在它的边上）──
K_B = 96; rb = prof(0.0); zb0, zb1 = Z0 - 0.002, Z0 + 0.002
m = RG['BASE']
ct, cb = V((0, 0, zb1)), V((0, 0, zb0))
top = [V((rb * math.cos(2 * math.pi * i / K_B), rb * math.sin(2 * math.pi * i / K_B), zb1)) for i in range(K_B)]
bot = [V((rb * math.cos(2 * math.pi * i / K_B), rb * math.sin(2 * math.pi * i / K_B), zb0)) for i in range(K_B)]
def puv(i): th = 2 * math.pi * i / K_B; return m(0.5 + 0.5 * math.cos(th), 0.5 + 0.5 * math.sin(th))
for i in range(K_B):
    i2 = (i + 1) % K_B
    FS.append((ct, top[i], top[i2])); UVS.append((m(0.5, 0.5), puv(i), puv(i2)))
    FS.append((cb, bot[i2], bot[i])); UVS.append((m(0.5, 0.5), puv(i2), puv(i)))
    FS.append((bot[i], bot[i2], top[i2], top[i])); UVS.append((m(0.02, 0.02), m(0.04, 0.02), m(0.04, 0.04), m(0.02, 0.04)))

print('BASKET rope_z', round(rope_z, 4), 'z_lo', round(z_lo, 4), 'z_hi', round(z_hi, 4), 'verts', len(VS), 'faces', len(FS))

# ── 贴图（1024²，行 = v，从下往上，正好对应 Blender 像素顺序）──
S = 1024
img = np.zeros((S, S, 3), np.float32)
yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
def sm(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def bamboo(x0, y0, w, h, base, edge, rep_noise, fiber_dir='x', seed=0):
    r = np.random.default_rng(seed)
    p = PAD * S
    Y, X = yy[y0:y0 + h, x0:x0 + w] - y0, xx[y0:y0 + h, x0:x0 + w] - x0
    t = np.clip((Y + 0.5 - p) / (h - 2 * p), 0, 1)
    e = sm(0.0, 0.09, t) * sm(0.0, 0.09, 1 - t)
    col = np.array(edge)[None, None] * (1 - e[..., None]) + np.array(base)[None, None] * e[..., None]
    col = col * (0.93 + 0.1 * np.sin(np.pi * t))[..., None]                     # 篾面微微鼓起
    fib = np.repeat(np.convolve(r.normal(0, 1, h), np.ones(2) / 2, 'same')[:, None], w, 1) * 0.05
    u = (X - p) / (w - 2 * p)
    low = sum(0.03 * np.sin(2 * np.pi * (f * u + r.random())) for f in (1, 2, 3))   # 整数频率：tile 首尾相接
    mott = sum(0.015 * np.sin(2 * np.pi * (f * u + r.random() + 0.2 * np.sin(2 * np.pi * (g * t)))) for f, g in ((5, 1), (9, 2), (14, 1)))
    # 纤维：每一行（横截面上的位置）一条，沿篾条方向时断时续 —— 只沿长度方向变化，不出格子纹
    kf = r.integers(2, 7, h).astype(np.float32)[:, None]; pf = r.random(h).astype(np.float32)[:, None]
    grain = r.normal(0, 0.035, h).astype(np.float32)[:, None] * (0.5 + 0.5 * np.sin(2 * np.pi * (kf * u + pf)))
    col = col * (1 + fib + low + mott + grain)[..., None]
    img[y0:y0 + h, x0:x0 + w] = col
BASE_C, EDGE_C = (0.80, 0.57, 0.31), (0.47, 0.27, 0.13)
bamboo(0, 0, 512, 256, BASE_C, EDGE_C, 1, seed=1)
bamboo(0, 256, 512, 256, tuple(c * 0.62 for c in BASE_C), tuple(c * 0.62 for c in EDGE_C), 1, seed=2)
bamboo(512, 0, 512, 256, (0.74, 0.52, 0.28), EDGE_C, 1, seed=3)
bamboo(512, 256, 512, 256, (0.46, 0.32, 0.17), (0.30, 0.18, 0.09), 1, seed=4)
# 口沿：竹皮色 + 每 tile 一个竹节（深线 + 旁边一条亮棱）
bamboo(0, 512, 1024, 256, (0.84, 0.63, 0.36), (0.80, 0.59, 0.33), 1, seed=5)
X = xx[512:768] / 1024.0
node = np.exp(-((X - 0.5) * 1024 / 3.0) ** 2); ridge = np.exp(-((X - 0.5) * 1024 / 3.0 - 2.2) ** 2)   # 竹节在 tile 正中，离边远
img[512:768] *= (1 - 0.45 * node + 0.12 * ridge)[..., None]
# 麻绳：纤维斜纹
Y, X = (yy[768:1024, 0:512] - 768 - PAD * S) / (256 - 2 * PAD * S), (xx[768:1024, 0:512] - PAD * S) / (512 - 2 * PAD * S)
tw = 0.5 + 0.5 * np.sin(2 * np.pi * (X * 3 + Y * 2))     # 绳股纤维斜纹：u、v 都是整数周期，绕一圈首尾相接
img[768:1024, 0:512] = np.array((0.47, 0.33, 0.21))[None, None] * (0.78 + 0.3 * tw)[..., None]
# 底板：同心编织 + 放射经条（在篓子里面，偏暗）
Y, X = (yy[768:1024, 512:1024] - 768) / 256 - 0.5, (xx[768:1024, 512:1024] - 512) / 512 - 0.5
rho, ang = np.hypot(X, Y) * 2, np.arctan2(Y, X)
ring = np.floor(rho * 10); spoke = np.floor((ang / (2 * np.pi) + 0.5) * 32)
over = ((ring + spoke) % 2) * 2 - 1
ft = np.abs(((rho * 10) % 1) - 0.5) * 2
img[768:1024, 512:1024] = np.array((0.52, 0.36, 0.19))[None, None] * (0.85 + 0.12 * over - 0.25 * ft ** 6)[..., None]
img = np.clip(img, 0, 1)

im = bpy.data.images.new('basket_albedo', S, S, alpha=False)
rgba = np.concatenate([img, np.ones((S, S, 1), np.float32)], -1)
im.pixels.foreach_set(rgba.ravel()); im.pack()

# ── 网格 ──
me = bpy.data.meshes.new('ab_basket')
bm = bmesh.new()
bv = [bm.verts.new(p) for p in VS]
uvl = bm.loops.layers.uv.new('UVMap')
for f, uv in zip(FS, UVS):
    face = bm.faces.new([bv[i] for i in f])
    for lp, c in zip(face.loops, uv): lp[uvl].uv = c
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bnd = sum(1 for e in bm.edges if e.is_boundary); nm = sum(1 for e in bm.edges if not e.is_manifold)
bm.to_mesh(me); bm.free()
o = bpy.data.objects.new('ab_basket', me); bpy.context.scene.collection.objects.link(o)
mat = bpy.data.materials.new('M_basket'); mat.use_nodes = True
tn = mat.node_tree.nodes.new('ShaderNodeTexImage'); tn.image = im
mat.node_tree.links.new(tn.outputs['Color'], mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'])
me.materials.append(mat)
for p in me.polygons: p.use_smooth = True
bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
bpy.ops.export_scene.gltf(filepath=OUT, export_format='GLB', use_selection=True)
print('BASKET boundary', bnd, 'nonmanifold', nm, 'tris', sum(len(f) - 2 for f in FS))
