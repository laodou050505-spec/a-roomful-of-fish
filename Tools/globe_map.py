"""地球仪贴图：Natural Earth 1:50m 陆地（公有领域，https://www.naturalearthdata.com/about/terms-of-use/）
栅格化成等距圆柱投影 2048×1024，再画成和鱼同一套的哑光水粉：海洋碧色、陆地米白、棕色海岸描线，无烤进去的明暗。
    python3 -E Tools/globe_map.py <ne_50m_land.shp> <输出 png>"""
import struct, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

shp, out = sys.argv[1], sys.argv[2]
W, H = 2048, 1024
data = open(shp, 'rb').read()
mask = Image.new('L', (W, H), 0); dr = ImageDraw.Draw(mask)
pos = 100; npoly = 0
while pos < len(data):
    _, clen = struct.unpack('>ii', data[pos:pos + 8]); rec = data[pos + 8:pos + 8 + clen * 2]; pos += 8 + clen * 2
    if struct.unpack('<i', rec[:4])[0] != 5: continue
    nparts, npts = struct.unpack('<ii', rec[36:44])
    parts = list(struct.unpack('<%di' % nparts, rec[44:44 + 4 * nparts])) + [npts]
    pts = np.frombuffer(rec[44 + 4 * nparts:44 + 4 * nparts + 16 * npts], '<f8').reshape(-1, 2)
    for a, b in zip(parts, parts[1:]):
        ring = pts[a:b]; xy = [((x + 180) / 360 * W, (90 - y) / 180 * H) for x, y in ring]
        if len(xy) >= 3: dr.polygon(xy, fill=255); npoly += 1   # 50m 陆地层的湖泊不在这一层，环全是外环
m = np.asarray(mask.filter(ImageFilter.GaussianBlur(0.8)), np.float32) / 255
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32); u, v = xx / W, yy / H


def pn(fx, fy, seed):
    g = np.random.default_rng(seed).random((fy + 1, fx)); x = u * fx; y = v * fy
    x0 = np.floor(x).astype(int); y0 = np.clip(np.floor(y).astype(int), 0, fy - 1); tx = x - x0; ty = y - y0
    tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty); x0 %= fx; x1 = (x0 + 1) % fx
    a = g[y0, x0] * (1 - tx) + g[y0, x1] * tx; b = g[y0 + 1, x0] * (1 - tx) + g[y0 + 1, x1] * tx
    return (a * (1 - ty) + b * ty) * 2 - 1


ocean = np.array([0.40, 0.70, 0.66])[None, None] * (1 + 0.05 * pn(12, 6, 1) + 0.025 * pn(64, 32, 2))[..., None]
shelf = np.asarray(mask.filter(ImageFilter.GaussianBlur(10)), np.float32) / 255     # 近岸浅一点（水粉里常见的晕开）
ocean = ocean + np.array([0.12, 0.10, 0.06])[None, None] * np.clip(shelf * 1.6, 0, 1)[..., None]
land = np.array([0.94, 0.89, 0.73])[None, None] * (1 + 0.04 * pn(16, 8, 3) + 0.03 * pn(80, 40, 4))[..., None]
edge = np.asarray(mask.filter(ImageFilter.MaxFilter(3)), np.float32) / 255 - np.asarray(mask.filter(ImageFilter.MinFilter(3)), np.float32) / 255
img = ocean * (1 - m[..., None]) + land * m[..., None]
img = img * (1 - 0.55 * edge[..., None]) + np.array([0.45, 0.32, 0.2])[None, None] * 0.55 * edge[..., None]
# 两极附近淡一点（球面上会被挤得很小，留白更干净）
img = np.clip(img, 0, 1)
Image.fromarray((img * 255).astype(np.uint8)).save(out)
print('GLOBE polys', npoly, 'land%', round(float(m.mean()) * 100, 1))
