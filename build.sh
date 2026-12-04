#!/usr/bin/env bash
# Compiles and builds the Windows player, then (with "test") runs the automated test.
cd "$(dirname "$0")" || exit 1
ROOT="$(pwd -W 2>/dev/null || pwd)"
UNITY="${UNITY:-/c/Program Files/Unity/Hub/Editor/2022.3.62f1/Editor/Unity.exe}"
mkdir -p Logs
"$UNITY" -batchmode -quit -projectPath "$ROOT" -executeMethod BuzzKill.EditorTools.Setup.Build -logFile "$ROOT/Logs/build.log"
code=$?
echo "BUILD EXIT $code"
grep -E "error CS|BUZZKILL BUILD|Exception" Logs/build.log | sort -u | head -20
[ $code -eq 0 ] || exit $code

if [ "$1" = "test" ]; then
    rm -rf Logs/testsave
    Build/BuzzKill.exe -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile "$ROOT/Logs/player.log" \
        -bktest "$ROOT/docs/screenshots/02-game" -bksave "$ROOT/Logs/testsave"
    echo "TEST EXIT $?"
    cat docs/screenshots/02-game/test-report.txt
fi
