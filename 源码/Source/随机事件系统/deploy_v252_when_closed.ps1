# 等游戏退出后部署 XinRandomEvents v2.5.2（游戏运行中 BepInEx\plugins 的 dll 被文件锁占用）
$GAME = "E:\Steam\steamapps\common\7 Days To Die"
$SRC  = "$GAME\Mods\ZZZ_XinMod_UL\plugins\06-010_XinRandomEvents.dll"
$DST  = "$GAME\BepInEx\plugins\06-010_XinRandomEvents.dll"
$NEW  = "$DST.new"
$LOG  = "D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\_deploy_events_20261114.log"

Copy-Item -LiteralPath $SRC -Destination $NEW -Force
"$(Get-Date -Format o) 暂存 .new（v2.5.2），等待游戏退出" | Out-File -Append -Encoding UTF8 $LOG

while (Get-Process -Name "7DaysToDie" -ErrorAction SilentlyContinue) { Start-Sleep -Seconds 5 }

Start-Sleep -Seconds 3
Copy-Item -LiteralPath $DST -Destination "$DST.bak_20261114_1250" -Force -ErrorAction SilentlyContinue
Copy-Item -LiteralPath $NEW -Destination $DST -Force
Remove-Item -LiteralPath $NEW -Force -ErrorAction SilentlyContinue
"$(Get-Date -Format o) 已部署：06-010_XinRandomEvents.dll -> v2.5.2（旧件 .bak_20261114_1250）" | Out-File -Append -Encoding UTF8 $LOG
