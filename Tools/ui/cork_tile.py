"""告示板软木面贴图（11-26 用户：板子贴图有点丑）：可无缝平铺的细颗粒软木，1024²，游戏里每 0.25 m 重复一次（约 4 px/mm）。
真软木板 = 压在一起的软木碎粒：每一粒是一小块颜色略不同的面（浅黄褐 ~ 赭褐），粒与粒之间是暗一点的缝；偶尔有深色的树皮碎屑和浅色的大粒。
做法：周期性 Voronoi（KD 树开 boxsize，四边自动接上）——
  1) 约 2.2 万个种子点 → 平均粒径约 7 px ≈ 1.7 mm；每粒一个颜色系数（亮度 / 偏红偏黄各自随机）；
  2) 缝：最近两点的距离差小 → 压暗（软边，像粒子边缘有点凹）；
  3) 每粒内部加一点细噪声（软木本身的孔），再叠一层低频的大片明暗（压制时密度不匀）；
  4) 1% 的粒子是深色碎屑，2% 是浅色大粒。
用法：python3 Tools/ui/cork_tile.py → Assets/_AbyssAngler/Art/Generated/cork_board.png"""
import os
import numpy as np
from PIL import Image
from scipy.spatial import cKDTree

S = 1024
rng = np.random.default_rng(1126)
N = 22000
P = rng.random((N, 2)) * S
tree = cKDTree(P, boxsize=S)
yy, xx = np.mgrid[0:S, 0:S].astype(np.float32) + 0.5
d, idx = tree.query(np.stack([xx.ravel(), yy.ravel()], 1), k=2)
d = d.reshape(S, S, 2); idx = idx[:, 0].reshape(S, S)

# 每粒的颜色
lum = rng.normal(1.0, 0.07, N).clip(0.8, 1.2)
warm = rng.normal(0.0, 0.05, N)
kind = rng.random(N)
lum[kind < 0.01] *= 0.55                                           # 深色碎屑（树皮）
lum[(kind > 0.01) & (kind < 0.03)] *= 1.12                          # 浅色大粒
base = np.array([0.74, 0.585, 0.43], np.float32)   # 暖光下别发橙
col = base[None] * lum[:, None]
col[:, 0] *= 1 + warm; col[:, 2] *= 1 - warm * 1.5
img = col[idx]

# 缝
gap = (d[..., 1] - d[..., 0])
seam = np.clip(gap / 3.6, 0, 1) ** 0.6
dome = 1 - 0.16 * (d[..., 0] / (d[..., 0] + d[..., 1] + 1e-6)) ** 2      # 每粒中间略鼓、边上略暗（圆粒，不是平的多边形）
img *= (0.84 + 0.16 * seam)[..., None] * dome[..., None]
k = np.array([1, 2, 1], np.float32) / 4                              # 轻微模糊（周期边界），去掉多边形的硬边
for ax in (0, 1): img = sum(w * np.roll(img, sh, ax) for w, sh in zip(k, (-1, 0, 1)))


def pnoise(f, seed):
    """周期性值噪声（f 个格子正好铺满一张图，四边接得上）"""
    r = np.random.default_rng(seed).random((f, f)).astype(np.float32)
    u = xx / S * f; v = yy / S * f
    i0 = np.floor(u).astype(int) % f; j0 = np.floor(v).astype(int) % f; i1 = (i0 + 1) % f; j1 = (j0 + 1) % f
    fu = u - np.floor(u); fv = v - np.floor(v); fu = fu * fu * (3 - 2 * fu); fv = fv * fv * (3 - 2 * fv)
    a = r[j0, i0] * (1 - fu) + r[j0, i1] * fu; b = r[j1, i0] * (1 - fu) + r[j1, i1] * fu
    return a * (1 - fv) + b * fv


img *= (0.94 + 0.12 * pnoise(256, 3))[..., None]                     # 粒内的小孔
img *= (0.93 + 0.14 * pnoise(6, 4) * 0.6 + 0.14 * pnoise(14, 5) * 0.4)[..., None]   # 大片明暗
out = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Assets', '_AbyssAngler', 'Art', 'Generated', 'cork_board.png')
Image.fromarray((img.clip(0, 1) * 255).astype(np.uint8)).save(out)
print('cork', os.path.abspath(out), img.mean((0, 1)).round(3))
