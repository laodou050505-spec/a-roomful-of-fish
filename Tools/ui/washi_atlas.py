"""和纸图集：从生图原件（黑底上摆着几块和纸）抠出每一块，拼成一张 2048² RGBA 图集 + 每块的 UV 矩形和毛边宽度（九宫格用）。
    python3 Tools/ui/washi_atlas.py ArtSource/UI/gen/washi_sheets.png Assets/_AbyssAngler/Resources/UI/washi
输出 washi.png（RGBA，毛边处 alpha 渐变）和 washi.json：[{name, uv:[x0,y0,x1,y1]（Unity UV，原点左下）, aspect, border:[l,b,r,t]（占该块宽 / 高的比例）}]"""
import json, sys, os
import numpy as np
from PIL import Image, ImageFilter
from scipy import ndimage

src, out = sys.argv[1], sys.argv[2]; os.makedirs(os.path.dirname(out), exist_ok=True)
im = np.asarray(Image.open(src).convert('RGB'), np.float32) / 255
lum = im.mean(-1)
alpha = np.clip((lum - 0.16) / 0.22, 0, 1)                      # 黑底 → 0，纸 → 1，毛边的纤维是半透明
solid = ndimage.binary_opening(alpha > 0.5, iterations=2)
lab, n = ndimage.label(solid)
pieces = []
for i, sl in enumerate(ndimage.find_objects(lab), 1):
    h, w = sl[0].stop - sl[0].start, sl[1].stop - sl[1].start
    if h * w < 20000: continue
    pad = 10; y0, y1 = max(0, sl[0].start - pad), min(im.shape[0], sl[0].stop + pad); x0, x1 = max(0, sl[1].start - pad), min(im.shape[1], sl[1].stop + pad)
    own = ndimage.binary_dilation(lab[y0:y1, x0:x1] == i, iterations=pad)
    a = alpha[y0:y1, x0:x1] * own
    rgb = im[y0:y1, x0:x1] / np.maximum(a[..., None], 0.35)       # 去掉黑底的预乘：半透明边不发灰
    rgb = np.clip(rgb, 0, 1)
    # 毛边宽度：从外往里，alpha 稳定到 0.98 以上的位置（每边取 90% 分位）
    full = a > 0.98
    def edge(arr): idx = [np.argmax(r) if r.any() else len(r) for r in arr]; return int(np.percentile(idx, 90))
    bl, br = edge(full), edge(full[:, ::-1]); bt, bb = edge(full.T), edge(full.T[:, ::-1])
    pieces.append(dict(rgb=rgb, a=a, w=x1 - x0, h=y1 - y0, cx=(x0 + x1) / 2, border=(bl + 4, bb + 4, br + 4, bt + 4)))
pieces.sort(key=lambda p: p['cx'])
# 命名：按形状
for p in pieces: p['aspect'] = p['w'] / p['h']
names = []
for p in pieces:
    if p['aspect'] < 0.4: k = 'strip'
    elif p['w'] * p['h'] < 140000: k = 'scrap'
    elif p['aspect'] > 0.85 and p['aspect'] < 1.2 and p['w'] < 1000: k = 'square'
    else: k = 'sheet'
    names.append(k)
cnt = {}
for p, k in zip(pieces, names): cnt[k] = cnt.get(k, 0) + 1; p['name'] = f"{k}{cnt[k]}"
# 打包：简单的货架法（按高排序，一行一行放），整体缩放到 2048² 放得下
S = 2048
def pack(scale):
    x = y = rowh = 0; pos = []
    for p in sorted(pieces, key=lambda p: -p['h']):
        w, h = int(p['w'] * scale) + 8, int(p['h'] * scale) + 8
        if x + w > S: x, y, rowh = 0, y + rowh, 0
        if y + h > S: return None
        pos.append((p, x, y, w - 8, h - 8)); x += w; rowh = max(rowh, h)
    return pos
scale = 1.0
while (pos := pack(scale)) is None: scale *= 0.95
atlas = np.zeros((S, S, 4), np.float32); meta = []
for p, x, y, w, h in pos:
    rgba = np.concatenate([p['rgb'], p['a'][..., None]], -1)
    r = np.asarray(Image.fromarray((rgba * 255).astype(np.uint8), 'RGBA').resize((w, h), Image.LANCZOS), np.float32) / 255
    atlas[y:y + h, x:x + w] = r
    l, b, rr, t = p['border']
    meta.append(dict(name=p['name'], uv=[x / S, 1 - (y + h) / S, (x + w) / S, 1 - y / S], aspect=round(p['w'] / p['h'], 4),
                     border=[round(l / p['w'], 4), round(b / p['h'], 4), round(rr / p['w'], 4), round(t / p['h'], 4)]))
# 透明处的颜色向外扩一圈（mip 时边缘不发黑）
rgb = atlas[..., :3]; a = atlas[..., 3]
known = a > 0.05; fill = rgb.copy()
for _ in range(12):
    acc = np.zeros_like(fill); c = np.zeros(a.shape, np.float32)
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            k = np.roll(np.roll(known, dy, 0), dx, 1); v = np.roll(np.roll(fill, dy, 0), dx, 1); acc += v * k[..., None]; c += k
    grow = ~known & (c > 0); fill[grow] = acc[grow] / c[grow][:, None]; known |= grow
atlas[..., :3] = fill
Image.fromarray((np.clip(atlas, 0, 1) * 255).astype(np.uint8), 'RGBA').save(out + '.png')
json.dump(meta, open(out + '.json', 'w'), ensure_ascii=False, indent=1)
print('scale', round(scale, 3)); [print(m['name'], m['aspect'], m['border']) for m in meta]
