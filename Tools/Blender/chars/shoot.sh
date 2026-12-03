#!/bin/bash
# usage: shoot.sh '<json steps>' prefix   -- waits for cmd/.lock, runs AutoShot, copies cmd/out/*.png to cmd/mine/<prefix>_*.png
cd /c/QingyunUnity
for i in $(seq 1 400); do mkdir cmd/.lock 2>/dev/null && break; sleep 5; done
timeout 330 bash cmd/run.sh "$1" > cmd/mine_run.txt 2>&1
mkdir -p cmd/mine; for f in cmd/out/*.png; do [ -f "$f" ] && cp "$f" "cmd/mine/$2_$(basename $f)"; done
rmdir cmd/.lock
cat cmd/mine_run.txt; grep "error CS" UnityProject/Logs/Editor.log | sort -u | tail -5
