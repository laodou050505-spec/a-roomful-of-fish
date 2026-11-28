import os
"""白模审计速览：python3 Tools/p2_review.py 名称... → 打印数字 + 拼图 /tmp/abyss-logs/review.png（每件一张六视图，两列）"""
import json, sys
from PIL import Image, ImageDraw
P = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'ArtSource', 'ModelsP2') + '/'
ims = []
for n in sys.argv[1:]:
    a = json.load(open(f'{P}{n}/audit/{n}_audit.json'))
    print(f"{n:22s} 面{a['faces']} 岛{a['islands']} 洞{a['holes']} 边界{a['boundary_edges']} 非流形{a['nonmanifold_edges']} 自穿{a['self_intersections']} 悬浮{a['floating_islands']} 碎屑{a['debris']}")
    i = Image.open(f'{P}{n}/audit/{n}_views.png').convert('RGB').resize((1000, 667)); ImageDraw.Draw(i).text((8, 8), n, fill='yellow'); ims.append(i)
W = Image.new('RGB', (2000, 667 * ((len(ims) + 1) // 2)))
for k, i in enumerate(ims): W.paste(i, ((k % 2) * 1000, (k // 2) * 667))
W.save('/tmp/abyss-logs/review.png')
