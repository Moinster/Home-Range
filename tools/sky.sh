#!/bin/bash
# Pictures of the moving sky and the mist in tools/out/sky/<name>. Usage: tools/sky.sh name exe course quality hours [extra arguments]. SPOTS picks other spots.
cd "$(dirname "$0")/.."; N="$1"; X="$2"; K="$3"; Q="$4"; H="$5"; shift 5; mkdir -p "tools/out/sky/$N"; O="$(cygpath -w "$PWD/tools/out/sky/$N")"
C="$(cygpath -w "$PWD/Assets/StreamingAssets/Courses/${K#own-}")"
case "$K" in
  own-granite-lake) S="lake,-32,229,300,-45,1.7,3;tee2,301,-192,370,70,1.7,2;east,-32,229,200,80,1.7,4";;
  own-woodward-oaks) S="water,300,112,46,-20,1.5,.6;wood,326,30,60,80,1.7,5;west,326,30,60,280,1.7,5";;
  own-coast-to-coast) S="club,-500,-112,40,90,2,5;hole3,646,118,226,176,2,1;east,646,118,80,75,2,4";;
esac
timeout 280 "$X" -capture "$O" -course "$C" -looks sky -quality "$Q" -hours "$H" -spots "${SPOTS:-$S}" -settings "$O\\options.json" -agentport 3977 -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -logFile "$O\\log.txt" "$@" >/dev/null
grep -aE "\[look\]|\[water\]|FAIL|Exception|rror" "$O/log.txt" | grep -v "^\s" | sort | uniq -c | head -60
