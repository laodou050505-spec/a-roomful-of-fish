"""金色青海波镂空纸带贴图（封面那条绕着标题转的纸带）：2048×256 RGBA，沿 u 首尾无缝。
青海波 = 一排排叠压的同心半圆；每个圆从外往里一圈实、一圈空（剪纸镂空），最外圈实；上下各一条实边。
金纸：底色蜂蜜金，纹线压深一点，纸面带一点纤维噪声（不是电镀金属）。
    python3 Tools/ui/seigaiha.py Assets/_AbyssAngler/Resources/UI/seigaiha.png"""
import sys
import numpy as np
from PIL import Image
W, H = 2048, 256
R = 66.0                       # 半圆半径（px）；一个周期宽 2R → 2048 / 104 ≈ 19.7，取整数个周期
n = round(W / (2 * R)); R = W / (2 * n)
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
owner_d = np.full((H, W), 1e9, np.float32); depth = np.full((H, W), -1, np.int32)
rows = int(H / (R * 0.5)) + 3
# 从上往下画：下面一排盖住上面一排（青海波的叠法）
for j in range(-1, rows):
    cy = j * R * 0.5
    off = R if j % 2 else 0
    for i in range(-1, n + 1):
        cx = i * 2 * R + off
        for dx in (-W, 0, W):                      # 首尾无缝：左右各补一份
            d = np.hypot(xx - (cx + dx), yy - cy)
            inside = (d < R) & (yy <= cy + 0.5)    # 上半圆：扇形朝上拱，下一排盖住上一排的下沿（青海波）
            owner_d = np.where(inside, d, owner_d); depth = np.where(inside, j, depth)
ring = (owner_d / R) * 4.0                          # 一个圆 4 圈
k = np.floor(ring).astype(int); fr = ring - k
solid = ~((k >= 1) & (k <= 3) & (fr < 0.34)) | (owner_d > 1e8)   # 缝宽到能在 1 m 外看出来（太细会被 mip 糊掉）   # 每圈之间只剪一道细缝（剪纸），圆心那块和最外圈都是实的
edge = (yy < H * 0.07) | (yy > H * 0.93)
a = np.where(solid | edge, 1.0, 0.0).astype(np.float32)
# 空圈的边稍软一点（剪刀口），实圈靠近空圈处压深当纹线
line = np.exp(-((fr - 0.95) / 0.06) ** 2) * (~edge) * (k == 3)   # 每个扇形最外一圈的外沿压一道深线（扇与扇的分界）
rng = np.random.default_rng(3)
fib = np.asarray(Image.fromarray((rng.random((H // 4, W // 4)) * 255).astype(np.uint8)).resize((W, H), Image.BICUBIC), np.float32) / 255 - 0.5
gold = np.array([0.88, 0.70, 0.34])[None, None] * (1 + 0.06 * fib)[..., None]
gold = gold * (1 - 0.45 * line)[..., None]
gold = np.where(edge[..., None], gold * 0.93, gold)
out = np.concatenate([np.clip(gold, 0, 1), a[..., None]], -1)
Image.fromarray((out * 255).astype(np.uint8)).save(sys.argv[1]); print('periods', n, 'R', round(R, 2), 'open', round(1 - a.mean(), 3))
