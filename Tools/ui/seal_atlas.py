"""朱印图集：从生图原件（白纸上六个空心朱印）抠出每一个，alpha = 红度（印泥浓的地方实、斑驳处透），拼成 1024² RGBA + json。
    python3 Tools/ui/seal_atlas.py ArtSource/UI/gen/seals.png Assets/_AbyssAngler/Resources/UI/seals
命名按位置：ring1 粗圆、ring2 细圆、square1、square2、oval、dot（实心小圆）"""
import json, sys
import numpy as np
from PIL import Image
from scipy import ndimage
src, out = sys.argv[1], sys.argv[2]
im = np.asarray(Image.open(src).convert('RGB'), np.float32) / 255
red = np.clip((im[..., 0] - np.maximum(im[..., 1], im[..., 2]) - 0.08) / 0.5, 0, 1)      # 白纸 0，印泥 1
mask = ndimage.binary_closing(red > 0.15, iterations=6)
lab, n = ndimage.label(ndimage.binary_dilation(mask, iterations=12))
objs = [(sl, i) for i, sl in enumerate(ndimage.find_objects(lab), 1) if (sl[0].stop - sl[0].start) * (sl[1].stop - sl[1].start) > 20000]
objs.sort(key=lambda o: (round(o[0][0].start / 400), o[0][1].start))   # 先行后列
names = ['ring1', 'ring2', 'square1', 'square2', 'oval', 'dot']
S = 1024; cell = S // 3; atlas = np.zeros((S, S, 4), np.float32); meta = []
for k, (sl, i) in enumerate(objs[:6]):
    a = red[sl] * (lab[sl] == i); rgb = np.zeros(a.shape + (3,), np.float32); rgb[...] = (0.80, 0.16, 0.10)
    rgba = np.concatenate([rgb, a[..., None]], -1); h, w = a.shape; sc = (cell - 12) / max(h, w)
    r = np.asarray(Image.fromarray((rgba * 255).astype(np.uint8)).resize((int(w * sc), int(h * sc)), Image.LANCZOS), np.float32) / 255
    cx, cy = (k % 3) * cell + (cell - r.shape[1]) // 2, (k // 3) * cell + (cell - r.shape[0]) // 2
    atlas[cy:cy + r.shape[0], cx:cx + r.shape[1]] = r
    meta.append(dict(name=names[k], uv=[cx / S, 1 - (cy + r.shape[0]) / S, (cx + r.shape[1]) / S, 1 - cy / S], aspect=round(r.shape[1] / r.shape[0], 4)))
atlas[..., :3] = (0.80, 0.16, 0.10)
Image.fromarray((atlas * 255).astype(np.uint8)).save(out + '.png'); json.dump(meta, open(out + '.json', 'w'), indent=1)
[print(m['name'], m['aspect']) for m in meta]
