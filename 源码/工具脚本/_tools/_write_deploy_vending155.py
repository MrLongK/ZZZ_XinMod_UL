# -*- coding: utf-8 -*-
"""写出 03-004 v1.5.5 的一次性部署脚本到纯 ASCII 路径（UTF-8 BOM），供计划任务调用。"""
import io, os

P = r"C:\Temp\xin_deploy\deploy_once_vending155.ps1"

SCRIPT = r"""# ZZZ_XinMod_UL one-shot deploy: 03-004 XinVendingMachine v1.5.5 (bulk fulfill)
$ErrorActionPreference = 'Continue'

$modDir = 'E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL'
$bkDir  = 'D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\vending_20261113'
New-Item -ItemType Directory -Force -Path $bkDir | Out-Null
$log = Join-Path $bkDir 'deploy_once.log'

function L([string]$m) {
    Add-Content -LiteralPath $log -Value ((Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + '  ' + $m) -Encoding UTF8
}

if (Get-Process -Name '7DaysToDie' -ErrorAction SilentlyContinue) { exit 0 }

L 'game exited; deploying 03-004 v1.5.5'

$srcNew = Join-Path $modDir '03-004_XinVendingMachine.dll.new'
$srcDst = Join-Path $modDir '03-004_XinVendingMachine.dll'
if (Test-Path -LiteralPath $srcNew) {
    if (Test-Path -LiteralPath $srcDst) {
        $b = Join-Path $bkDir ('03-004_XinVendingMachine.dll.bak_' + (Get-Date -Format 'yyyyMMdd_HHmmss'))
        Copy-Item -LiteralPath $srcDst -Destination $b -Force
        L ('backup old -> ' + $b)
    }
    Copy-Item -LiteralPath $srcNew -Destination $srcDst -Force
    Remove-Item -LiteralPath $srcNew -Force
    L ('deployed ' + $srcDst + ' (' + (Get-Item -LiteralPath $srcDst).Length + ' bytes)')
} else {
    L 'no .dll.new present (nothing to deploy)'
}

L 'done; deleting scheduled task'
schtasks /delete /tn '7DTD_XinFix_Vending155_20261113' /f | Out-Null
"""

os.makedirs(os.path.dirname(P), exist_ok=True)
data = SCRIPT.replace("\n", "\r\n").encode("utf-8")
with open(P, "wb") as f:
    f.write(b"\xef\xbb\xbf")
    f.write(data)
print("WROTE", P, len(data) + 3, "bytes")
