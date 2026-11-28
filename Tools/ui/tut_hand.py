# 示范手（和纸剪影）：生图原件 → 抠蓝底 → 两帧同比例、按“捏合点”对齐 → Resources/UI/tut_hand.png（左 = 张开、右 = 捏住，各 512²）
# 用法：python3 Tools/ui/tut_hand.py <原件.png> <输出.png>
import sys
import numpy as np
from PIL import Image
src, out = sys.argv[1], sys.argv[2]
im = np.asarray(Image.open(src).convert('RGB')).astype(np.float32) / 255
H, W, _ = im.shape
bg = np.clip((im[..., 2] - im[..., 0] - 0.08) / 0.1, 0, 1)          # 蓝底：B 明显大于 R；纸偏暖、墨是黑的，都不算
alpha = 1 - bg
k = 1376 / 1000.0 * 1.0                                                # 原图 2752 宽，预览 2000 宽 → ×1.376
pins = [(300 * 1.376, 430 * 1.376), (1166 * 1.376, 396 * 1.376)]   # 两帧的捏合点（原图像素）：张开 = 拇指和食指尖之间，捏住 = 两指尖相碰处
S = 1300                                                               # 每帧裁的正方形边长（原图像素），两帧同比例
PX, PY = 0.30, 0.38                                                    # 捏合点放在帧里的位置（左起 / 上起比例）
frames = []
rgba = np.dstack([im, alpha])
for (px, py) in pins:
    x0, y0 = int(px - PX * S), int(py - PY * S)
    f = np.zeros((S, S, 4), np.float32)
    sx0, sy0, sx1, sy1 = max(0, x0), max(0, y0), min(W, x0 + S), min(H, y0 + S)
    f[sy0 - y0:sy1 - y0, sx0 - x0:sx1 - x0] = rgba[sy0:sy1, sx0:sx1]
    # 只留和捏合点连通的那只手（裁到另一只手的边就去掉）
    from scipy import ndimage
    lab, n = ndimage.label(f[..., 3] > 0.5)
    keep = lab[int(PY * S), int(PX * S)]
    if keep == 0:   # 捏合点可能落在空隙里：取最大连通块
        sizes = ndimage.sum(np.ones_like(lab), lab, range(1, n + 1)); keep = int(np.argmax(sizes)) + 1
    mask = ndimage.binary_dilation(lab == keep, iterations=3)
    f[..., 3] *= mask
    frames.append(Image.fromarray((np.clip(f, 0, 1) * 255).astype(np.uint8), 'RGBA').resize((512, 512), Image.LANCZOS))
atlas = Image.new('RGBA', (1024, 512), (0, 0, 0, 0))
atlas.paste(frames[0], (0, 0)); atlas.paste(frames[1], (512, 0))
# 透明处的颜色填成纸色，免得 mipmap 把蓝边 / 黑边渗进来
a = np.asarray(atlas).astype(np.float32); m = a[..., 3:4] / 255
a[..., :3] = a[..., :3] * m + np.array([244, 235, 221]) * (1 - m)
Image.fromarray(a.astype(np.uint8), 'RGBA').save(out)
print('ok', out, 'pivot uv', PX, 1 - PY)
