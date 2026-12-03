# -*- coding: utf-8 -*-
"""写出 06-004 v1.2.0 的一次性部署脚本到纯 ASCII 路径（UTF-8 BOM），供计划任务调用。"""
import io, os

P = r"C:\Temp\xin_deploy\deploy_once_004.ps1"

SCRIPT = r"""# ZZZ_XinMod_UL one-shot deploy: 06-004 XinQuestCooldown v1.2.0
# Game was running when the dll was built, so it is staged as .dll.new.
# This script waits (triggered per minute) until 7DaysToDie.exe is gone,
# then backs up the old dll, swaps in the .new, writes a log, and deletes its own task.
$ErrorActionPreference = 'Continue'

$modDir = 'E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL'
$bkDir  = 'D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\questcooldown_20261113'
New-Item -ItemType Directory -Force -Path $bkDir | Out-Null
$log = Join-Path $bkDir 'deploy_once.log'

function L([string]$m) {
    Add-Content -LiteralPath $log -Value ((Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + '  ' + $m) -Encoding UTF8
}

if (Get-Process -Name '7DaysToDie' -ErrorAction SilentlyContinue) { exit 0 }

L 'game exited; deploying 06-004 v1.2.0'

$stemNew = Join-Path $modDir '06-004_XinQuestCooldown.dll.new'
$stemDst = Join-Path $modDir '06-004_XinQuestCooldown.dll'
if (Test-Path -LiteralPath $stemNew) {
    if (Test-Path -LiteralPath $stemDst) {
        $b = Join-Path $bkDir ('06-004_XinQuestCooldown.dll.bak_' + (Get-Date -Format 'yyyyMMdd_HHmmss'))
        Copy-Item -LiteralPath $stemDst -Destination $b -Force
        L ('backup old -> ' + $b)
    }
    Copy-Item -LiteralPath $stemNew -Destination $stemDst -Force
    Remove-Item -LiteralPath $stemNew -Force
    L ('deployed ' + $stemDst + ' (' + (Get-Item -LiteralPath $stemDst).Length + ' bytes)')
} else {
    L 'no .dll.new present (nothing to deploy)'
}

$cfgNew = Join-Path $modDir 'QuestCooldown.cfg.new'
$cfgDst = Join-Path $modDir 'QuestCooldown.cfg'
if (Test-Path -LiteralPath $cfgNew) {
    if (Test-Path -LiteralPath $cfgDst) {
        Copy-Item -LiteralPath $cfgDst -Destination (Join-Path $bkDir ('QuestCooldown.cfg.bak_' + (Get-Date -Format 'yyyyMMdd_HHmmss'))) -Force
    }
    Copy-Item -LiteralPath $cfgNew -Destination $cfgDst -Force
    Remove-Item -LiteralPath $cfgNew -Force
    L 'deployed cfg'
} else {
    L 'no .cfg.new present (cfg already written in place)'
}

L 'done; deleting scheduled task'
schtasks /delete /tn '7DTD_XinFix_004_20261113' /f | Out-Null
"""

os.makedirs(os.path.dirname(P), exist_ok=True)
data = SCRIPT.replace("\n", "\r\n").encode("utf-8")
with open(P, "wb") as f:
    f.write(b"\xef\xbb\xbf")
    f.write(data)
print("WROTE", P, len(data) + 3, "bytes")
