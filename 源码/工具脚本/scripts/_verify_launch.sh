#!/bin/bash
EXE="E:/Steam/steamapps/common/7 Days To Die/7DaysToDie.exe"
LOG="D:/我的资料/Agent工作区/七日杀MOD制作工作区/backups/randomevents_20261112/_verify_210.txt"
rm -f "$LOG"
"$EXE" -force-d3d11 -nogs -noeac -logfile "$LOG" >/dev/null 2>&1 &
GAMEPID=$!
echo "started pid=$GAMEPID"
for i in $(seq 1 40); do
  sleep 5
  if [ -f "$LOG" ] && grep -q "XinRandomEvents" "$LOG" 2>/dev/null; then
    echo "HIT at iteration $i"
    break
  fi
done
sleep 3
taskkill //F //IM 7DaysToDie.exe >/dev/null 2>&1 && echo "killed"
sleep 2
echo "=== XinRandomEvents lines ==="
grep -a "XinRandomEvents" "$LOG" 2>/dev/null | head -12
echo "=== Loading lines (tail) ==="
grep -a "Loading \[" "$LOG" 2>/dev/null | tail -12
echo "=== warnings / ignoring ==="
grep -ai "Warning\|ignoring\|ERROR" "$LOG" 2>/dev/null | grep -i "xin|quest|buff|random" | head -15
echo "=== log file ==="
ls -la "$LOG" 2>/dev/null
