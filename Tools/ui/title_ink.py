"""封面标题墨迹图集：中文三个单字（zh_chars_c.png）+ 英文字标拆成三段（en_wordmark_a.png：A ROOMFUL / OF / FISH），
抠成透明底（alpha = 墨的浓淡，干笔飞白自然透），拼成 2048² RGBA + json（每段的 UV 和宽高比）。
    python3 Tools/ui/title_ink.py ArtSource/UI/gen Assets/_AbyssAngler/Resources/UI/title_ink"""
import json, sys
import numpy as np
from PIL import Image
from scipy import ndimage
src, out = sys.argv[1], sys.argv[2]
SUMI = (0.11, 0.08, 0.07)

def ink_alpha(path, crop=None):
    g = np.asarray(Image.open(path).convert('L'), np.float32) / 255
    if crop: g = g[crop[1]:crop[3], crop[0]:crop[2]]
    paper = np.percentile(g, 90)                     # 纸色（照片里的纸不是纯白）
    return np.clip((paper - 0.06 - g) / 0.5, 0, 1)

def split_cols(a, n):
    """按竖直方向的空白把墨迹切成 n 段（取最宽的 n−1 条空隙）"""
    col = (a > 0.4).sum(0) > 2; xs = np.where(col)[0]
    gaps = []; start = None
    for x in range(xs.min(), xs.max() + 1):
        if not col[x]:
            if start is None: start = x
        elif start is not None: gaps.append((x - start, start, x)); start = None
    cuts = sorted(sorted(gaps, reverse=True)[:n - 1], key=lambda t: t[1])
    edges = [xs.min()] + [c for g in cuts for c in (g[1], g[2])] + [xs.max() + 1]
    return [(edges[2 * i], edges[2 * i + 1]) for i in range(n)]

def tight(a, x0, x1, pad=24):
    sub = a[:, x0:x1]; ys = np.where((sub > 0.4).sum(1) > 1)[0]; y0, y1 = ys.min(), ys.max() + 1
    return a[max(0, y0 - pad):y1 + pad, max(0, x0 - pad):x1 + pad]

pieces = []
a = ink_alpha(f'{src}/zh_chars_c.png')
for k, (x0, x1) in enumerate(split_cols(a, 3)): pieces.append((f'zh_{k}', tight(a, x0, x1)))
# 英文：原图是钉在木桌上的一张纸 → 先只取纸面，再分上下两行，第二行再切 OF / FISH
e = Image.open(f'{src}/en_wordmark_a.png'); W, H = e.size
a = ink_alpha(f'{src}/en_wordmark_a.png', (int(W * 0.085), int(H * 0.12), int(W * 0.91), int(H * 0.86)))   # 只取纸面中间（四角是压纸的木块、四边有纸边阴影）
strong = a > 0.5; lab, nl = ndimage.label(strong); sizes = ndimage.sum(np.ones_like(a), lab, range(1, nl + 1))
keep = np.isin(lab, 1 + np.where(sizes >= 1500)[0])                                            # 只认成片的浓墨笔画（纸纹浅灰块、零碎墨点都不算）
a = a * ndimage.binary_dilation(keep, iterations=6)                                            # 笔画四周留 6 px，干笔飞白的毛边还在
rows = (a > 0.4).sum(1) > 2; ys = np.where(rows)[0]
mid = ys.min() + np.argmax([not rows[y] and rows[y - 1] for y in range(ys.min(), ys.max())])   # 第一行墨迹结束的位置
l1, l2 = a[:mid + 10], a[mid + 10:]
(x0, x1), = split_cols(l1, 1); pieces.append(('en_0', tight(l1, x0, x1)))
for k, (x0, x1) in enumerate(split_cols(l2, 2)): pieces.append((f'en_{k + 1}', tight(l2, x0, x1)))
# 拼图集：两列，每段缩到格子里
S = 2048; cw, ch = S // 2, S // 3; atlas = np.zeros((S, S, 4), np.float32); atlas[..., :3] = SUMI; meta = []
for i, (name, al) in enumerate(pieces):
    h, w = al.shape; sc = min((cw - 16) / w, (ch - 16) / h)
    r = np.asarray(Image.fromarray((al * 255).astype(np.uint8)).resize((max(1, int(w * sc)), max(1, int(h * sc))), Image.LANCZOS), np.float32) / 255
    cx, cy = (i % 2) * cw + 8, (i // 2) * ch + 8
    atlas[cy:cy + r.shape[0], cx:cx + r.shape[1], 3] = r
    meta.append(dict(name=name, uv=[cx / S, 1 - (cy + r.shape[0]) / S, (cx + r.shape[1]) / S, 1 - cy / S], aspect=round(r.shape[1] / r.shape[0], 4)))
Image.fromarray((atlas * 255).astype(np.uint8)).save(out + '.png'); json.dump(meta, open(out + '.json', 'w'), indent=1)
[print(m['name'], m['aspect']) for m in meta]
