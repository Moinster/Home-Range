#!/bin/bash
# Runs the built app's self-check and makes one contact sheet: tools/out/all.jpg
cd "$(dirname "$0")/.."; O="$(cygpath -w "$PWD/tools/out/cap")"
"Build/Home Range.exe" -capture "$O" -source ${SRC:-127.0.0.1:3000} -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -logFile Logs/run.log "$@" >/dev/null
grep -aE "\[capture\]|\[live\]|\[quality\]|Exception" Logs/run.log
python - <<'P'
from PIL import Image
W=Image.new('RGB',(1920,1620))
for i,n in enumerate(['1-tee','2-launch','3-flight','5-top','6-green','7-trees']): W.paste(Image.open(f'tools/out/cap/{n}.png').convert('RGB').resize((960,540),3),(i%2*960,i//2*540))
W.save('tools/out/all.jpg',quality=88)
P
