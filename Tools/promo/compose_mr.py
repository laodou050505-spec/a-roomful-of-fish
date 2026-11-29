#!/usr/bin/env python3
"""《鱼满堂》商店截图合成：游戏层（Unity 导出的 RGBA 眼部图）按头显的预乘公式叠到写实房间上：out = A.rgb + 房间 × (1 − A.a)。
用法：compose_mr.py <name_game.png> <写实房间.png> <输出.jpg> [--grade day|dusk|night]
游戏层原像素不动，只给房间调色（让房间的光和游戏里的时段一致）。"""
import sys, numpy as np
from PIL import Image
g, roomp, out = sys.argv[1:4]
grade = sys.argv[sys.argv.index('--grade') + 1] if '--grade' in sys.argv else 'day'
A = np.asarray(Image.open(g).convert('RGBA')).astype(np.float64) / 255
W, H = A.shape[1], A.shape[0]
R = Image.open(roomp).convert('RGB'); s = max(W / R.width, H / R.height)
R = R.resize((round(R.width * s), round(R.height * s)), Image.LANCZOS); l, t = (R.width - W) // 2, (R.height - H) // 2
B = np.asarray(R.crop((l, t, l + W, t + H))).astype(np.float64) / 255
if grade == 'dusk': B = B * np.array([1.0, 0.85, 0.72]) * 0.7
elif grade == 'night': lum = B.mean(-1, keepdims=True); B = (B * 0.5 + lum * 0.5) * np.array([0.6, 0.66, 0.92]) * 0.45
o = A[..., :3] + B * (1 - A[..., 3:4])
Image.fromarray((np.clip(o, 0, 1) * 255 + 0.5).astype(np.uint8)).save(out, quality=93)
print('ok', out)
