#!/bin/bash
# Pictures of water, windows, greens, sand and leaves in tools/out/shine/<name>. Usage: tools/shine.sh name exe course quality [spots|ultra...] [extra arguments]
cd "$(dirname "$0")/.."; N="$1"; X="$2"; K="$3"; Q="$4"; shift 4; mkdir -p "tools/out/shine/$N"; O="$(cygpath -w "$PWD/tools/out/shine/$N")"
C="$(cygpath -w "$PWD/Assets/StreamingAssets/Courses/${K#own-}")"
case "$K" in
  own-granite-lake) S="lodgeN,-85,-365,45,0,2,5;lodgeE,-85,-365,45,90,2,5;lodgeS,-85,-365,45,180,2,5;lodgeW,-85,-365,45,270,2,5;lake,-32,229,300,-45,1.7,3;tee2,301,-192,370,70,1.7,2;green,-212,-259,14,0,1.6,0;turf,-212,-259,4,30,.5,0";;
  own-woodward-oaks) S="club,0,-498,30,180,1.8,4;clubclose,8,-498,9,200,1.7,2.5;water,300,112,46,-20,1.5,.6;green,225,165,17,-40,1.5,.3;turf,225,165,3,-40,.5,.02;crown,326.25,29.8,15,-130,1.7,5;leaf,326.25,29.8,6,-130,1.7,4";;
  own-coast-to-coast) S="club,-500,-112,40,90,2,5;club2,-500,-112,40,270,2,5;hole3,646,118,226,176,2,1;green,646,118,14,176,1.6,0";;
  *) S="$SPOTS";;
esac
timeout 300 "$X" -capture "$O" -course "$C" -looks spots -quality "$Q" -spots "${SPOTS:-$S}" -settings "$O\\options.json" -agentport 3977 -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -logFile "$O\\log.txt" "$@" >/dev/null
grep -aE "\[look\]|\[mirror\]|\[glass\]|FAIL|Exception|rror" "$O/log.txt" | grep -v "^\s" | sort | uniq -c | head -60
