# -*- coding: utf-8 -*-
"""写守护部署脚本（UTF-8 BOM，供 PowerShell 5.1 正确解析中文路径）。"""
import io, os

P = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\_tools\deploy_watchdog_20261113.ps1"

SCRIPT = r"""# ZZZ_XinMod_UL · 一次性守护部署（2026-11-13）
# 背景：游戏当时正在运行（主菜单刷贩卖机每帧空引用），三个修复产物无法覆盖，
#       按铁律 1c 先暂存 .dll.new，由本脚本在 7DaysToDie.exe 退出后自动备份→覆盖→删 .new→写日志。
# 同时清掉 UndeadLegacy\XmlCache\XUi\windows.xml（本次给 4 个容器窗口补了 btnSnNetTag 节点）。
$ErrorActionPreference = 'Continue'

$game = 'E:\Steam\steamapps\common\7 Days To Die'
$mod  = Join-Path $game 'Mods\ZZZ_XinMod_UL'
$bk   = 'D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\deploy_20261113'
New-Item -ItemType Directory -Force -Path $bk | Out-Null
$log  = Join-Path $bk 'deploy_watchdog.log'

function L([string]$m) {
    $line = (Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + '  ' + $m
    Add-Content -LiteralPath $log -Value $line -Encoding UTF8
}

L 'watchdog started; waiting for 7DaysToDie.exe to exit'
$waited = 0
while ($true) {
    $p = Get-Process -Name '7DaysToDie' -ErrorAction SilentlyContinue
    if ($null -eq $p) { break }
    Start-Sleep -Seconds 5
    $waited += 5
}
L ('game exited (waited ' + $waited + 's); deploying')

$items = @(
    @{ src = '03-004_XinVendingMachine.dll.new'; dst = '03-004_XinVendingMachine.dll' },
    @{ src = '01-001_XinStorageNet.dll.new';     dst = '01-001_XinStorageNet.dll' },
    @{ src = '05-006_XinAcidGrowth.dll.new';     dst = '05-006_XinAcidGrowth.dll' }
)

foreach ($it in $items) {
    $n = Join-Path $mod $it.src
    $d = Join-Path $mod $it.dst
    if (-not (Test-Path -LiteralPath $n)) { L ('MISSING staged file: ' + $it.src); continue }
    if (Test-Path -LiteralPath $d) {
        $b = Join-Path $bk ($it.dst + '.bak_' + (Get-Date -Format 'yyyyMMdd_HHmmss'))
        Copy-Item -LiteralPath $d -Destination $b -Force
        L ('backup old -> ' + $b)
    }
    Copy-Item -LiteralPath $n -Destination $d -Force
    Remove-Item -LiteralPath $n -Force
    $len = (Get-Item -LiteralPath $d).Length
    L ('deployed ' + $it.dst + ' (' + $len + ' bytes)')
}

$cache = 'C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\XmlCache\XUi\windows.xml'
if (Test-Path -LiteralPath $cache) {
    $cb = Join-Path $bk 'XmlCache_XUi_windows.xml.bak'
    Copy-Item -LiteralPath $cache -Destination $cb -Force
    Remove-Item -LiteralPath $cache -Force
    L ('deleted XmlCache XUi\windows.xml (backup -> ' + $cb + ')')
} else {
    L 'XmlCache XUi\windows.xml not present (nothing to delete)'
}

L 'watchdog done'
"""

os.makedirs(os.path.dirname(P), exist_ok=True)
data = SCRIPT.replace("\n", "\r\n").encode("utf-8")
with open(P, "wb") as f:
    f.write(b"\xef\xbb\xbf")
    f.write(data)
print("WROTE", P, len(data) + 3)
