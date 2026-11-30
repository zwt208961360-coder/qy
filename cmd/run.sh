#!/bin/bash
# usage: run.sh '["arena puppet","wait 4","shot a"]'
cd /c/QingyunUnity
rm -f cmd/done.flag cmd/out/*.png
powershell -NoProfile -ExecutionPolicy Bypass -File C:/QingyunUnity/cmd/focus.ps1 >/dev/null
DLL=UnityProject/Library/ScriptAssemblies/Qingyun.Game.dll
newest=$(find UnityProject/Assets/_Qingyun -name "*.cs" -newer $DLL | head -1)
for i in $(seq 1 60); do
  newest=$(find UnityProject/Assets/_Qingyun UnityProject/Packages/manifest.json -name "*.cs" -newer $DLL 2>/dev/null | head -1)
  [ -z "$newest" ] && break; sleep 3
  [ $((i % 5)) -eq 0 ] && powershell -NoProfile -ExecutionPolicy Bypass -File C:/QingyunUnity/cmd/focus.ps1 >/dev/null
done
[ -n "$newest" ] && echo "COMPILE STALE: $newest" && grep -n "error CS" UnityProject/Logs/Editor.log | tail -5
sleep 3
echo "$1" > cmd/shot.json
for i in $(seq 1 100); do sleep 3; [ -f cmd/done.flag ] && break; done
cat cmd/done.flag 2>/dev/null || echo "TIMEOUT"
ls cmd/out
