# deploy_vending_only.ps1 -- scoped swap watcher for 3_XinVendingMachine.dll only.
# Waits for 7DaysToDie to exit, then swaps MOD\3_XinVendingMachine.dll.new over the live dll.
# Touches exactly one file name; every other *.dll.new in the mod folder is left alone.
param(
    [string]$ModDir = 'E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL',
    [string]$TargetName = '3_XinVendingMachine.dll',
    [int]$PollSeconds = 5
)

$ErrorActionPreference = 'Stop'
$live = Join-Path $ModDir $TargetName
$staged = Join-Path $ModDir ($TargetName + '.new')
$backupDir = Join-Path (Join-Path $ModDir '_backup') 'dll'
$logPath = Join-Path $ModDir 'deploy_vending.log'

function Write-Log([string]$text) {
    $line = '[' + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + '] ' + $text
    for ($i = 0; $i -lt 10; $i++) {
        try {
            [IO.File]::AppendAllText($logPath, $line + [Environment]::NewLine, [Text.Encoding]::UTF8)
            return
        } catch {
            Start-Sleep -Milliseconds 250
        }
    }
}

Write-Log ('watcher started pid=' + $PID + ' target=' + $TargetName)
Write-Log ('live=' + $live + ' staged=' + $staged)

$swapped = $false
while (-not $swapped) {
    $proc = @(Get-Process -Name '7DaysToDie' -ErrorAction SilentlyContinue)
    if ($proc.Count -gt 0) {
        Start-Sleep -Seconds $PollSeconds
        continue
    }
    Write-Log '7DaysToDie not running; sleeping 3s before swap'
    Start-Sleep -Seconds 3
    $proc = @(Get-Process -Name '7DaysToDie' -ErrorAction SilentlyContinue)
    if ($proc.Count -gt 0) {
        Write-Log '7DaysToDie restarted; resume polling'
        continue
    }
    if (-not [IO.File]::Exists($staged)) {
        Write-Log 'staged file missing; nothing to do, watcher exits'
        break
    }
    try {
        if (-not [IO.Directory]::Exists($backupDir)) {
            [IO.Directory]::CreateDirectory($backupDir) | Out-Null
        }
        if ([IO.File]::Exists($live)) {
            $stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
            $bak = Join-Path $backupDir ($TargetName + '.bak_' + $stamp)
            [IO.File]::Copy($live, $bak, $true)
            Write-Log ('backup written: ' + $bak + ' (' + (Get-Item -LiteralPath $bak).Length + ' bytes)')
        }
        if ([IO.File]::Exists($live)) {
            [IO.File]::Delete($live)
        }
        [IO.File]::Move($staged, $live)
        Write-Log ('replaced: ' + $live + ' (' + (Get-Item -LiteralPath $live).Length + ' bytes)')
        $swapped = $true
    } catch {
        Write-Log ('swap failed: ' + $_.Exception.Message + '; retry in 5s')
        Start-Sleep -Seconds 5
    }
}

Write-Log 'watcher stopped'
