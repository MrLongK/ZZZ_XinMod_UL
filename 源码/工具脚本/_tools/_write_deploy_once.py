# -*- coding: utf-8 -*-
"""写一次性部署脚本（UTF-8 BOM），供计划任务 7DTD_XinFix_012_20261113 每分钟检查一次。"""
import io, os

P = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\_tools\deploy_once_sleeperpreload_20261113.ps1"

SCRIPT = r"""# ZZZ_XinMod_UL · 一次性部署（2026-11-13 / 06-012 v1.2.0）
# 游戏当时在运行（PID 23456），按铁律 1c：06-012 的 dll 暂存 .dll.new，
# 由计划任务每分钟检查一次，进程退出后自动 备份→覆盖→删 .new→写日志→自删任务。
$ErrorActionPreference = 'Continue'

$game = 'E:\Steam\steamapps\common\7 Days To Die'
$mod  = Join-Path $game 'Mods\ZZZ_XinMod_UL'
$bk   = 'D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\sleeperpreload_20261113'
New-Item -ItemType Directory -Force -Path $bk | Out-Null
$log  = Join-Path $bk 'deploy_once.log'

function L([string]$m) {
    Add-Content -LiteralPath $log -Value ((Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + '  ' + $m) -Encoding UTF8
}

# 游戏还在跑就先不碰文件，等下一次触发
if (Get-Process -Name '7DaysToDie' -ErrorAction SilentlyContinue) { exit 0 }

L 'game exited; deploying 06-012 v1.2.0'

$newDll = Join-Path $mod '06-012_XinSleeperPreload.dll.new'
$dstDll = Join-Path $mod '06-012_XinSleeperPreload.dll'
if (Test-Path -LiteralPath $newDll) {
    if (Test-Path -LiteralPath $dstDll) {
        $b = Join-Path $bk ('06-012_XinSleeperPreload.dll.bak_' + (Get-Date -Format 'yyyyMMdd_HHmmss'))
        Copy-Item -LiteralPath $dstDll -Destination $b -Force
        L ('backup old -> ' + $b)
    }
    Copy-Item -LiteralPath $newDll -Destination $dstDll -Force
    Remove-Item -LiteralPath $newDll -Force
    L ('deployed ' + $dstDll + ' (' + (Get-Item -LiteralPath $dstDll).Length + ' bytes)')
} else {
    L 'no .dll.new present (nothing to deploy)'
}

$newCfg = Join-Path $mod '6_sleeper_preload.cfg.new'
$dstCfg = Join-Path $mod '6_sleeper_preload.cfg'
if (Test-Path -LiteralPath $newCfg) {
    if (Test-Path -LiteralPath $dstCfg) {
        Copy-Item -LiteralPath $dstCfg -Destination (Join-Path $bk ('6_sleeper_preload.cfg.bak_' + (Get-Date -Format 'yyyyMMdd_HHmmss'))) -Force
    }
    Copy-Item -LiteralPath $newCfg -Destination $dstCfg -Force
    Remove-Item -LiteralPath $newCfg -Force
    L 'deployed cfg'
} else {
    L 'no .cfg.new present (cfg already written in place)'
}

L 'done; deleting scheduled task'
schtasks /delete /tn '7DTD_XinFix_012_20261113' /f | Out-Null
"""

data = SCRIPT.replace("\n", "\r\n").encode("utf-8")
os.makedirs(os.path.dirname(P), exist_ok=True)
with open(P, "wb") as f:
    f.write(b"\xef\xbb\xbf")
    f.write(data)
print("WROTE", P, len(data) + 3)
