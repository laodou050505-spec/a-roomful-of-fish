#!/bin/bash
# 自动投料：参考图到了就开 P2（只推进到“等待审批”）；最多同时 3 个本工程 P2 进程（只数 ab_ 开头的，别的窗口的 P2 不算）。白模审批由我看过审计图后 approve / reject。
cd "$(dirname "$0")/.."
B=/Applications/Blender.app/Contents/MacOS/Blender
while true; do
  left=0
  for n in $(python3 -c "import json;print(' '.join(json.load(open('ArtSource/specs.json'))))"); do
    [ -d "ArtSource/ModelsP2/$n" ] && continue
    left=$((left+1))
    [ -f "ArtSource/Refs/$n/image.png" ] && [ -f "ArtSource/Refs/$n/ok" ] || continue
    case $n in ab_fish_*) [ -f "ArtSource/Refs/$n/clay.png" ] || continue;; esac   # 鱼一律按素模图定形   # 参考图由我看过（touch ok）才投料
    while [ "$(pgrep -f 'p2_pipeline.py -- run ab_' | wc -l)" -ge 3 ]; do sleep 20; done
    mkdir -p "ArtSource/ModelsP2/$n"
    nohup $B -b -P Tools/p2_pipeline.py -- run "$n" > "/tmp/abyss-logs/p2_$n.log" 2>&1 &
    echo "$(date +%T) 开始 $n"
    sleep 5
  done
  [ $left -eq 0 ] && break
  sleep 60
done
echo "全部投料完毕"
