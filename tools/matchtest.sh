#!/bin/bash
# Several copies of the built game play a round with each other on this PC, over the real connection.
# Usage: tools/matchtest.sh local | online | restart | noshare | together       Pictures and logs: tools/out/match-<name>
# Nothing leaves this PC (-localonly), and no real shots or settings are touched.
cd "$(dirname "$0")/.."; T=${1:-online}; O="$PWD/tools/out/match-$T"; rm -rf "$O"; mkdir -p "$O"; P=$((9300 + RANDOM % 300)); n=0
start() { # name, role, extra arguments
  local d="$O/$1" r=$2; shift 2; mkdir -p "$d/set" "$d/data" "$d/keep" "$d/cap"; n=$((n + 1)); [ -n "$UI" ] && echo "{\"uiSize\":$UI}" > "$d/set/options.json"; local w; w="$(cygpath -m "$d")"
  "Build/Home Range.exe" -capture "$w/cap" -match $r -data "$w/data" -keep "$w/keep" -settings "$w/set/options.json" -shotport $((P + 1000 + n * 5)) -golfport $((P + 1001 + n * 5)) -webport $((P + 1002 + n * 5)) -agentport $((P + 1003 + n * 5)) -phone $((P + 1004 + n * 5)) -findport $((P + 900)) -localonly 1 -port $P -screen-width ${W:-1280} -screen-height ${H:-720} -screen-fullscreen 0 -logFile "$w/run$n.log" "$@" >/dev/null 2>&1 &
  LAST=$!
}
if [ $T = local ]; then start one local; wait; else
  C="$O/host/set/courses/secret-links"; mkdir -p "$C"; cp -r Assets/StreamingAssets/Courses/woodward-oaks/. "$C/"; find "$C" -name '*.meta' -delete; sed -i 's/"name": *"[^"]*"/"name": "Secret Links"/' "$C/course.json"; X=""; [ $T = noshare ] && X="-share 0 -together 1 -elsewhere tools/out/match-$T/host/set/courses/secret-links"; [ $T = together ] && X="-together 1"
  R=""; if [ $T = noshare ]; then python tools/fake_router.py $((P + 901)) "$O/router.txt" & F=$!; sleep 1; R="-router http://127.0.0.1:$((P + 901))/desc.xml"; fi
  [ $T = restart ] && R="-restart 1"
  start host host $X $R; HOST=$LAST; start guest guest $X; G=$LAST; start pair pair $X
  if [ $T = restart ]; then for i in $(seq 200); do grep -aq "^\[cards\]" "$O/guest/run2.log" 2>/dev/null && break; sleep 1; done; kill $G; sleep 2; start guest guest -again 1; fi; wait $HOST $LAST; sleep 2; [ -n "$F" ] && kill $F && cat "$O/router.txt"
fi
grep -ahE "\[match\] (ok|FAIL)|\[fit\] FAIL|Exception" "$O"/*/run*.log | grep -a FAIL\\\|Exception; for f in "$O"/*/run*.log; do echo "$f: $(grep -ac '\[match\] ok' "$f") ok, $(grep -acE 'FAIL|Exception' "$f") failed, $(grep -ac '\[match\] done' "$f") finished"; done; grep -a "^\[cards\]" "$O"/*/run*.log | sed 's/.*match-//'
python - "$O" <<'P'
# The nth look at the sky must be the same in every copy of the game that saw the whole round
import sys, glob, re
a = [re.findall(r'^\[sky\] began ([\d.]+) clock ([\d.]+) wind ([\d.]+)', open(f, encoding='utf8', errors='ignore').read(), re.M) for f in sorted(glob.glob(sys.argv[1] + '/*/run*.log'))]
a = [x for x in a if x]; n = min(map(len, a), default=0); gap = max((max(float(x[i][0]) for x in a) - min(float(x[i][0]) for x in a) for i in range(n)), default=0); wind = all(len({x[i][2] for x in a}) == 1 for i in range(n))
print(f"[sky] {len(a)} games, {n} looks, at most {gap:.1f} s apart, same wind: {wind}", "ok" if gap < 1.5 and wind else "FAIL")
P
