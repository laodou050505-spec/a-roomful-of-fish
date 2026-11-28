#!/bin/bash
# 串行生图：补图 → 素模 → 道具
cd "$(dirname "$0")/.."
for q in queue_v2c queue_clay_b queue_props; do python3 -I Tools/gen_images.py ArtSource/Refs/$q.json >> /tmp/abyss-logs/gen_$q.log 2>&1; done
echo done >> /tmp/abyss-logs/gen_queue_props.log
