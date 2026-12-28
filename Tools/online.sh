#!/bin/zsh
# Six separate copies of the development build play one match over sockets on this computer. On the way one guest and then
# the host are killed without warning and started again. Usage: Tools/online.sh [folder for screenshots]
# Build first: Tools/unity.sh run Hexoria.Editor.HexoriaBuild.MacDevelopment
set -u
ROOT="${0:A:h:h}"; OUT="$ROOT/Build/Reports/online"; SHOTS="${1:-$OUT}"; N=6
APP=("$ROOT"/Build/Dev/Hexoria.app/Contents/MacOS/*(N)); (( $#APP )) || { echo "Build the game first."; exit 1 }
mkdir -p "$OUT" "$SHOTS"; rm -f "${OUT:?}"/*.log(N)
RUN="run$$"; typeset -A PID
start() { # index role; the first two copies have a window, the others none, so the computer stays usable
  local i=$1 args pid
  if (( i < 2 )); then args=(-screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -hexoriaShots "$SHOTS")
  else args=(-batchmode -nographics); fi
  "$APP[1]" $args -hexoriaOnline $2 -hexoriaPlayers $N -hexoriaProfile "copy$i-$RUN" -logFile "$OUT/$i-$2.log" >/dev/null 2>&1 &
  pid=$!; PID[$i]=$pid
}
turn() { local t=$(grep -h "ONLINE turn" "$OUT"/3-*.log 2>/dev/null | tail -1 | awk '{print $NF}'); echo ${t:-0} }
until_turn() { local end=$((SECONDS+90)); until (( $(turn) >= $1 )); do (( SECONDS < end )) || { echo "stuck before turn $1"; return 1 }; sleep 0.3; done }
finish() { for p in $PID; do kill $p 2>/dev/null; done; wait 2>/dev/null; }
trap finish EXIT

start 0 host; for i in 1 2 3 4 5; do start $i join; done
until_turn 20 || exit 1
echo "turn $(turn): killing guest 2";  kill -9 $PID[2] || exit 1; sleep 1; start 2 return
until_turn $(( $(turn) + 14 )) || exit 1
echo "turn $(turn): killing the host"; kill -9 $PID[0] || exit 1; sleep 3; start 0 resume
until_turn $(( $(turn) + 6 )) || exit 1
echo "turn $(turn): the match goes on"
END=$((SECONDS+240)); for p in $PID; do while kill -0 $p 2>/dev/null; do (( SECONDS < END )) || { echo "timeout"; exit 1 }; sleep 0.5; done; done
grep -h "ONLINE finished" "$OUT"/*.log
COUNT=$(grep -h "ONLINE finished" "$OUT"/*.log | wc -l); SAME=$(grep -h "ONLINE finished" "$OUT"/*.log | sed 's/, seat.*//' | sort -u | wc -l)
SEATS=$(grep -h "ONLINE finished" "$OUT"/*.log | sed 's/.*seat //' | sort -u | wc -l)
ERRORS=$(grep -hE "^[A-Za-z]*Exception|impossible" "$OUT"/*.log | sort | uniq -c); [[ -n $ERRORS ]] && echo "$ERRORS"
if (( COUNT == N && SAME == 1 && SEATS == N )) && [[ -z $ERRORS ]]; then echo "OK: $N copies agree"
else echo "FAILED: $COUNT finished, $SAME results, $SEATS seats"; exit 1; fi
