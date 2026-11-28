#!/bin/bash
# 鱼的收尾（白模已批准）：修复 → 对称 → 侧面投影 → LOD → 近拍。用法：Tools/fish_v2.sh 名称（不带 ab_fish_）...
cd "$(dirname "$0")/.."; B=/Applications/Blender.app/Contents/MacOS/Blender
for n in "$@"; do d=ArtSource/ModelsP2/ab_fish_$n
  [ -f $d/repaired.glb ] || python3 -I Tools/p2_finalize.py ab_fish_$n | tail -1
  case $n in kiteray|nightray) RAY=ray;; *) RAY=;; esac
  [ -f $d/sym.glb ] || $B -b -P Tools/p2_fish_sym.py -- $d/repaired.glb $d/sym.glb 2>&1 | grep -E "SYM|FAIL|Error" | sed "s/^/$n /"
  BELLY=; [ -f ArtSource/Refs/ab_fish_$n/belly.png ] && BELLY=belly=ArtSource/Refs/ab_fish_$n/belly.png   # 11-28 鳐：俯视参考图，肚皮那面用 belly.png（不然上下两面都画眼睛）
  $B -b -P Tools/p2_fish_project.py -- $d/sym.glb ArtSource/Refs/ab_fish_$n/image.png $d/proj.glb $d/final/albedo.png $BELLY 2>&1 | grep -E "PROJ|Error|line " | sed "s/^/$n /"
  SRC=$d/proj.glb; if [ -n "$RAY" ]; then $B -b -P Tools/ray_flat.py -- $d/proj.glb $d/proj_flat.glb 2>&1 | grep RAYROT | sed "s/^/$n /"; SRC=$d/proj_flat.glb; fi   # 鳐：转平（头朝前、背朝上）
  $B -b -P Tools/p2_lods.py -- $SRC $d/final 0 2>&1 | grep LODS | python3 -c "
import sys,json
for l in sys.stdin: L=json.loads(l.strip()[5:]); print('$n', {k:(v['faces'],v['boundary'],v['nonmanifold']) for k,v in L['lods'].items()}, L['texture'])"
done
$B -b -P Tools/fish_close.py -- /tmp/abyss-logs/close $(for n in "$@"; do echo ArtSource/ModelsP2/ab_fish_$n/final; done) > /dev/null 2>&1
python3 - "$@" <<'PY'
import sys
from PIL import Image, ImageDraw
ns = sys.argv[1:]; im = Image.new('RGB', (1800, 470 * len(ns)))
for r, n in enumerate(ns):
    for j, k in enumerate((0, 2, 3)): im.paste(Image.open(f'/tmp/abyss-logs/close/ab_fish_{n}_{k}.png').convert('RGB').resize((600, 467)), (j * 600, r * 470))
    ImageDraw.Draw(im).text((6, r * 470 + 4), n, fill='yellow')
im.save('/tmp/abyss-logs/close_v2.png')
PY
