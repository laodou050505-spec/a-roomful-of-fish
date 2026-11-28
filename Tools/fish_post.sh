#!/bin/bash
# 鱼的收尾：p2_finalize 通过之后 → 对称修正 → 重出 LOD → 四向渲染。用法：Tools/fish_post.sh 名称...
cd "$(dirname "$0")/.."; B=/Applications/Blender.app/Contents/MacOS/Blender
for n in "$@"; do
  d=ArtSource/ModelsP2/$n; rm -f $d/sym.glb
  $B -b -P Tools/p2_fish_sym.py -- $d/repaired.glb $d/sym.glb $([ -f $d/ridge ] && cat $d/ridge) 2>&1 | grep -E "SYM|FAIL|Error" | sed "s/^/$n /"
  [ -f $d/sym.glb ] && $B -b -P Tools/p2_lods.py -- $d/sym.glb $d/final 0 2>&1 | grep -E "LODS" | python3 -c "
import sys,json
for l in sys.stdin:
  L=json.loads(l.strip()[5:]); print('$n', {k:(v['faces'],v['boundary'],v['nonmanifold']) for k,v in L['lods'].items()}, L['texture'])"
done
$B -b -P Tools/fbx_views.py -- /tmp/abyss-logs/fv $(for n in "$@"; do echo ArtSource/ModelsP2/$n/final; done) > /dev/null 2>&1
python3 - "$@" <<'PY'
import sys
from PIL import Image
ns=sys.argv[1:]; im=Image.new('RGB',(1600,400*len(ns)))
for r,n in enumerate(ns):
    for k in range(4): im.paste(Image.open(f'/tmp/abyss-logs/fv_{n}_{k}.png').convert('RGB'),(k*400,r*400))
im.save('/tmp/abyss-logs/fv.png')
PY
