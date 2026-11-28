"""鳗类程序放样（Blender 里运行）：参考图轮廓 → 沿身长逐站放样截面 → 水密、左右对称、比例和画的完全一致。
  Blender -b -P Tools/fish_loft.py -- <image.png> <输出 sym.glb> [finFrom=0.42] [finPart=0.2] [width=0.46]
截面：身体是椭圆（宽 = width × 身高），finFrom 之后的上下两端各 finPart 收成薄鳍。头朝 −Y、x=0 对称、参考图看 +X 侧。"""
import bpy, bmesh, sys, os, math
import numpy as np
argv = sys.argv[sys.argv.index('--') + 1:]; ref, dst = argv[:2]; opt = dict(a.split('=') for a in argv[2:] if '=' in a)
FF, FP, WD = float(opt.get('finFrom', .42)), float(opt.get('finPart', .2)), float(opt.get('width', .46))
FT, FB, CLIP = float(opt.get('topFrom', FF)), float(opt.get('botFrom', FF)), opt.get('clipBot', '0') == '1'   # 11-28 雷鳗：背鳍 / 臀鳍起点不同；clipBot 剔除肚子下垂着的胸鳍、腹鳍（不当身体鼓包）
bpy.ops.wm.read_factory_settings(use_empty=True); img = bpy.data.images.load(os.path.abspath(ref)); W, H = img.size; I = np.array(img.pixels[:], dtype=np.float32).reshape(H, W, img.channels)[..., :3]
k = max(1, round(W / 1400)); I = I[:H // k * k, :W // k * k].reshape(H // k, k, W // k, k, 3).mean((1, 3)); H, W = I.shape[:2]
bg = np.median(np.concatenate([I[:15].reshape(-1, 3), I[-15:].reshape(-1, 3)]), 0); M = np.abs(I - bg).max(-1) > 0.06
ys, xs = np.where(M); x0, x1 = np.percentile(xs, 0.02), np.percentile(xs, 99.98)
NS, NR = 180, 36; st = np.linspace(x0 + 1, x1 - 1, NS); top = np.zeros(NS); bot = np.zeros(NS)
for i, c in enumerate(st):
    col = np.where(M[:, int(c)])[0]; 
    if len(col) == 0: top[i] = bot[i] = np.nan; continue
    # 取最长的一段（胡须、杂点不算）
    seg = np.split(col, np.where(np.diff(col) > 3)[0] + 1); s = max(seg, key=len); bot[i], top[i] = s[0], s[-1]
ok = ~np.isnan(top); top = np.interp(np.arange(NS), np.where(ok)[0], top[ok]); bot = np.interp(np.arange(NS), np.where(ok)[0], bot[ok])
if CLIP:
    hh = np.median(top - bot); med = np.array([np.median(bot[max(0, i - 22):i + 23]) for i in range(NS)]); bad = bot < med - float(opt.get('clipK', .12)) * hh
    bot = np.where(bad, med, bot); print('CLIP stations', int(bad.sum()))
sm = lambda a, n=3: np.convolve(np.pad(a, n, mode='edge'), np.ones(2 * n + 1) / (2 * n + 1), 'valid'); top, bot = sm(top), sm(bot)
L = x1 - x0; U = 1 / L; zc = ((top + bot) / 2).mean()
hgt = (top - bot) * U; body = hgt.copy(); f = np.linspace(0, 1, NS)
tail = np.clip((0.995 - f) / 0.03, 0, 1); ft = np.clip((f - FT) / 0.06, 0, 1) * tail * FP; fb = np.clip((f - FB) / 0.06, 0, 1) * tail * FP   # 上 / 下各自鳍占的比例
finw = (ft + fb) / 2
bodyh = hgt * (1 - ft - fb); bodyh = sm(bodyh, 6); width = WD * bodyh * np.interp(f, [0, .04, .15, .6, .9, 1], [.75, .95, 1, 1, .9, .5])
bm = bmesh.new(); rings = []
for i in range(NS):
    r = []; y = (f[i] - 0.5); c = ((top[i] + bot[i]) / 2 - zc) * U; h = hgt[i] / 2; w = max(width[i] / 2, 0.002)
    for j in range(NR):
        a = 2 * math.pi * j / NR; s = math.sin(a); lo, hi = -1 + 2 * fb[i], 1 - 2 * ft[i]; mid, half = (lo + hi) / 2, (hi - lo) / 2
        q = s                                                     # −1..1 竖直位置（−1 = 腹）
        wb = w * math.sqrt(max(0, 1 - ((q - mid) / half) ** 2)) if lo < q < hi else 0
        thin = 0.035 * w * math.sqrt(max(0, 1 - abs(q))) + 0.0005   # 背 / 臀鳍是薄片，不是厚台（11-24）
        r.append(bm.verts.new((math.copysign(max(wb, thin), math.cos(a)) if abs(math.cos(a)) > 1e-6 else 0, y, c + h * q)))
    rings.append(r)
for i in range(NS - 1):
    for j in range(NR): bm.faces.new((rings[i][j], rings[i + 1][j], rings[i + 1][(j + 1) % NR], rings[i][(j + 1) % NR]))
for ring, y in ((rings[0], -0.5 - 0.004), (rings[-1], 0.5 + 0.003)):
    c = bm.verts.new((0, y, sum(v.co.z for v in ring) / NR))
    for j in range(NR): bm.faces.new((ring[j], ring[(j + 1) % NR], c))
bmesh.ops.triangulate(bm, faces=bm.faces); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
# 截面点在竖直方向重新均匀：鳍和身体交界处加密由 NR 保证；轻微平滑
for _ in range(2): bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=0.25, use_axis_x=True, use_axis_y=False, use_axis_z=False)
bd = sum(1 for e in bm.edges if e.is_boundary); nm = sum(1 for e in bm.edges if len(e.link_faces) > 2)
me = bpy.data.meshes.new('fish'); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new('fish', me); bpy.context.scene.collection.objects.link(o)
for p in me.polygons: p.use_smooth = True
bpy.context.view_layer.objects.active = o; o.select_set(True); bpy.ops.export_scene.gltf(filepath=dst, export_format='GLB'); print('LOFT faces', len(me.polygons), 'boundary', bd, 'nonmanifold', nm, 'aspect', round(1 / hgt.max(), 2))
