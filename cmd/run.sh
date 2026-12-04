#!/bin/bash
# usage: bash cmd/run.sh '["arena puppet","wait 4","shot a"]'
# 需要 Unity 编辑器开着本工程(任何路径都行, 不再绑定 C:/QingyunUnity, 也不抢窗口焦点)。
# 流程: cmd/refresh.flag 让编辑器刷新并重新编译 → 等 Game dll 比源码新 → 写 cmd/shot.json → 等 cmd/done.flag。截图在 cmd/out/*.png。
cd "$(dirname "$0")/.."
rm -f cmd/done.flag cmd/out/*.png
DLL=UnityProject/Library/ScriptAssemblies/Qingyun.Game.dll
stale() { find UnityProject/Assets/_Qingyun -name "*.cs" -newer $DLL 2>/dev/null | head -1; }
newest=$(stale)
if [ -n "$newest" ] || [ ! -f $DLL ]; then
  touch cmd/refresh.flag
  for i in $(seq 1 80); do
    sleep 3; newest=$(stale)
    [ -f $DLL ] && [ -z "$newest" ] && [ ! -f cmd/refresh.flag ] && break
    [ $((i % 20)) -eq 0 ] && touch cmd/refresh.flag
  done
fi
if [ -n "$newest" ]; then
  echo "COMPILE STALE: $newest"
  grep -h "error CS" cmd/out/editor.log UnityProject/Logs/Editor.log "$LOCALAPPDATA/Unity/Editor/Editor.log" 2>/dev/null | sort -u | tail -8
  exit 1
fi
sleep 3
echo "$1" > cmd/shot.json
for i in $(seq 1 100); do sleep 3; [ -f cmd/done.flag ] && break; done
cat cmd/done.flag 2>/dev/null || echo "TIMEOUT"
echo; ls cmd/out | grep -i png
