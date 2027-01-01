#!/bin/zsh
# Headless Unity helper. Usage:
#   Tools/unity.sh compile | test-edit | test-play | run <Namespace.Class.Method> [extra args]
#   Tools/unity.sh verify     every test at once: edit mode and three parts of play mode, each on its own copy-on-write clone
# Close the project in the Unity Editor first: only one process can hold the project lock. "verify" is the exception,
# because it works on clones (instant and nearly free on APFS).
set -u
ROOT="${0:A:h:h}"
PROJECT="${HEXORIA_PROJECT:-$ROOT/Hexoria}"
VERSION=$(sed -n 's/^m_EditorVersion: //p' "$PROJECT/ProjectSettings/ProjectVersion.txt")
UNITY="${UNITY:-/Applications/Unity/Hub/Editor/$VERSION/Unity.app/Contents/MacOS/Unity}"
OUT="$ROOT/Build/Reports"; mkdir -p "$OUT"
CMD="${1:?command missing}"; shift
REPORT="${HEXORIA_REPORT:-$CMD}"   # lets parallel runs of one command keep separate reports
LOG="$OUT/$REPORT.log"
if [[ $CMD == verify ]]; then
  CLONES="$ROOT/Build/Clones"; mkdir -p "$CLONES"
  rm -f "$CLONES/ready"
  copy() { rm -rf "$CLONES/$2"; cp -Rc "$1" "$CLONES/$2" && rm -f "$CLONES/$2/Temp/UnityLockfile"; }
  copy "$PROJECT" edit || exit 1
  touch "$CLONES/ready"   # from here on the project itself is free for other work
  # One copy imports what changed and the others start from that. Four imports at once take longer, and one has gone wrong.
  HEXORIA_PROJECT="$CLONES/edit" HEXORIA_REPORT=import "$0" compile || exit 1
  for T in play-board play-online play-rest; do copy "$CLONES/edit" $T || exit 1; done
  HEXORIA_PROJECT="$CLONES/edit" "$0" test-edit & A=$!
  # The last part is "everything else", so new play-mode tests always run in one of them.
  HEXORIA_PROJECT="$CLONES/play-board" HEXORIA_REPORT=test-play-board HEXORIA_TEST_ARGS="-testFilter BoardSceneTests" "$0" test-play & B=$!
  HEXORIA_PROJECT="$CLONES/play-rest" HEXORIA_REPORT=test-play-rest HEXORIA_TEST_ARGS="-testFilter !(BoardSceneTests|OnlineSceneTests|PhoneSceneTests)" "$0" test-play & C=$!
  HEXORIA_PROJECT="$CLONES/play-online" HEXORIA_REPORT=test-play-online HEXORIA_TEST_ARGS="-testFilter (OnlineSceneTests|PhoneSceneTests)" "$0" test-play & D=$!
  wait $A; RA=$?; wait $B; RB=$?; wait $C; RC=$?; wait $D; RD=$?
  exit $(( RA || RB || RC || RD ))
fi
case "$CMD" in
  compile)   "$UNITY" -batchmode -nographics -quit -projectPath "$PROJECT" -logFile "$LOG" ;;
  test-edit|test-play)
    PLATFORM=$([[ $CMD == test-edit ]] && echo EditMode || echo PlayMode)
    XML="$OUT/$REPORT.xml"; rm -f "$XML"
    # Without the flag each copy compiles the network packages with Burst in the background. The tests end before it does,
    # so they never used the result, but the editor waits minutes for it before it closes.
    "$UNITY" -batchmode --burst-disable-compilation -projectPath "$PROJECT" -runTests -testPlatform $PLATFORM ${=HEXORIA_TEST_ARGS:-} -testResults "$XML" -logFile "$LOG" ;;
  run)       METHOD="${1:?method missing}"; shift
             "$UNITY" -batchmode -quit -projectPath "$PROJECT" -executeMethod "$METHOD" -logFile "$LOG" "$@" ;;
  *) echo "Unknown command: $CMD"; exit 2 ;;
esac
STATUS=$?
grep -q "^Shader error" "$LOG" && STATUS=1   # Unity itself carries on with a pink material
grep -E "error CS[0-9]{4}|^Shader error|^\[Hexoria\]|Exception:" "$LOG" | sort -u | head -40
if [[ $CMD == test-* && -f "$XML" ]]; then
  python3 -I - "$XML" <<'PY'
import sys, xml.etree.ElementTree as E
r = E.parse(sys.argv[1]).getroot()
print("tests: total %s, passed %s, failed %s, skipped %s" % tuple(r.get(k) for k in ("total", "passed", "failed", "skipped")))
for c in r.iter("test-case"):
    if c.get("result") == "Failed":
        print("FAILED", c.get("fullname"), "\n   ", (c.findtext("failure/message") or "").strip()[:600])
PY
fi
echo "exit $STATUS (log: $LOG)"
exit $STATUS
