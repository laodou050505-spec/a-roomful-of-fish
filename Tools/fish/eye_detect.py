# 每条鱼参考图里找眼睛（11-27：p2_fish_project 里“最暗的一团”在雷纹鱼上认错了）→ ArtSource/Refs/ab_fish_<n>/eye.json {x, y, r}（参考图像素，y 从上往下）
# 做法：前景掩码 → 鱼身左右范围 → 只在头部（前 38%）找圆：HoughCircles（眼眶一圈），按“圆心暗 + 一圈对比强”打分；同时出一张核对图 /tmp/aa_flip/eyes.png
import cv2, numpy as np, json, sys, os
from PIL import Image, ImageDraw
root = os.path.expanduser('~/Documents/ChatGPT/AbyssAngler/ArtSource/Refs')
names = sys.argv[1:] or sorted(d[8:] for d in os.listdir(root) if d.startswith('ab_fish_') and os.path.exists(f'{root}/{d}/image.png'))
tiles = []
for n in names:
    p = f'{root}/ab_fish_{n}/image.png'; img = cv2.imread(p); g = cv2.cvtColor(img, cv2.COLOR_BGR2GRAY); H, W = g.shape
    bg = np.median(np.concatenate([img[:20].reshape(-1, 3), img[-20:].reshape(-1, 3)]), 0)
    fg = (np.abs(img.astype(int) - bg).max(2) > 28).astype(np.uint8); fg = cv2.morphologyEx(fg, cv2.MORPH_OPEN, np.ones((9, 9), np.uint8))
    cols = np.where(fg.sum(0) > H * 0.02)[0]; x0, x1 = cols.min(), cols.max(); L = x1 - x0
    head = slice(x0, int(x0 + 0.38 * L))
    gb = cv2.GaussianBlur(g, (5, 5), 1.2)
    cand = []
    for p2 in (30, 24, 18):
        cs = cv2.HoughCircles(gb[:, head], cv2.HOUGH_GRADIENT, dp=1.2, minDist=20, param1=90, param2=p2, minRadius=int(L * 0.008), maxRadius=int(L * 0.05))
        if cs is not None:
            for cx, cy, r in cs[0]:
                cx += x0; X, Y = np.meshgrid(np.arange(W), np.arange(H)); d = np.hypot(X - cx, Y - cy)
                inner = g[d < r * 0.45]; ring = g[(d > r * 0.8) & (d < r * 1.2)]; out = g[(d > r * 1.5) & (d < r * 2.2)]
                if len(inner) == 0 or len(ring) == 0 or fg[int(cy), int(cx)] == 0: continue
                score = (ring.mean() - inner.mean()) + 0.5 * abs(out.mean() - ring.mean()) - 0.15 * inner.std()   # 瞳孔暗、外圈有对比
                cand.append((score, float(cx), float(cy), float(r)))
        if cand: break
    best = max(cand) if cand else None
    if best: json.dump({'x': best[1], 'y': best[2], 'r': best[3]}, open(f'{root}/ab_fish_{n}/eye.json', 'w'))
    t = Image.open(p).convert('RGB'); dr = ImageDraw.Draw(t)
    if best: _, cx, cy, r = best; dr.ellipse([cx - r, cy - r, cx + r, cy + r], outline=(255, 0, 0), width=6); dr.ellipse([cx - r * 5, cy - r * 5, cx + r * 5, cy + r * 5], outline=(0, 160, 255), width=3)
    dr.text((20, 20), n + ('' if best else '  没找到'), fill=(255, 0, 0)); tiles.append(t.resize((506, 340)))
    print(n, [round(v, 1) for v in best[1:]] if best else None)
cols_ = 4; sheet = Image.new('RGB', (506 * cols_, 340 * ((len(tiles) + cols_ - 1) // cols_)), 'white')
for i, t in enumerate(tiles): sheet.paste(t, ((i % cols_) * 506, (i // cols_) * 340))
sheet.save('/tmp/aa_flip/eyes.png')
