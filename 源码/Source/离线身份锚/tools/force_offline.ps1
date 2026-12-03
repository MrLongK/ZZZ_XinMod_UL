<#
  force_offline.ps1 -- 7 Days to Die 强制离线（禁用 EOS 跨平台）

  作用：把游戏根目录 platform.cfg 的 crossplatform 改成 None，
        并把 serverplatforms 精简成 Steam,LAN（去掉依赖 EOS 的 XBL/PSN）。
  背景：platform.cfg 属于游戏本体文件，游戏更新可能覆盖，覆盖后用本脚本一键恢复。

  Usage:
    powershell -NoProfile -ExecutionPolicy Bypass -File force_offline.ps1            # 应用
    powershell -NoProfile -ExecutionPolicy Bypass -File force_offline.ps1 -Restore   # 还原
    powershell -NoProfile -ExecutionPolicy Bypass -File force_offline.ps1 -Show      # 只看当前

  ASCII-only on purpose (PowerShell 5.1 reads BOM-less .ps1 as ANSI).
#>
param(
    [string]$GameDir = "E:\Steam\steamapps\common\7 Days To Die",
    [string]$Backup = "D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\platform_20261110\platform.cfg.bak_before_offline",
    [switch]$Restore,
    [switch]$Show
)

$ErrorActionPreference = "Stop"
$cfg = Join-Path $GameDir "platform.cfg"
if (-not (Test-Path $cfg)) { throw "platform.cfg not found: $cfg" }

function Write-Status {
    Write-Host "---- platform.cfg ----"
    Get-Content $cfg -Encoding UTF8 | ForEach-Object { Write-Host $_ }
    Write-Host "----------------------"
}

if ($Show) { Write-Status; exit 0 }

if ($Restore) {
    if (-not (Test-Path $Backup)) { throw "Backup not found: $Backup" }
    Copy-Item $Backup $cfg -Force
    Write-Host "Restored from backup."
    Write-Status
    exit 0
}

# backup once (never overwrite an existing pre-change backup)
$backupDir = Split-Path -Parent $Backup
if (-not (Test-Path $backupDir)) { New-Item -ItemType Directory -Force -Path $backupDir | Out-Null }
if (-not (Test-Path $Backup)) { Copy-Item $cfg $Backup -Force; Write-Host "Backup written: $Backup" }

$text = Get-Content $cfg -Encoding UTF8
$lines = @()
foreach ($line in $text) {
    if ($line -match '^\s*crossplatform\s*=') { $lines += 'crossplatform=None'; continue }
    if ($line -match '^\s*serverplatforms\s*=') { $lines += 'serverplatforms=Steam,LAN,'; continue }
    $lines += $line
}
Set-Content -Path $cfg -Value $lines -Encoding UTF8
Write-Host "Applied offline platform config."
Write-Status
Write-Host ""
Write-Host "Reminder: the identity anchor plugin (BepInEx\plugins\ZZZ_离线身份锚) must stay"
Write-Host "installed, otherwise the local player id falls back to Steam_<id> and the"
Write-Host "existing EOS_<puid>.ttp save data is no longer picked up."
