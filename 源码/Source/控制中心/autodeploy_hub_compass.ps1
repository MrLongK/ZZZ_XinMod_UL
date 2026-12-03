# autodeploy_hub_compass.ps1 -- swap the staged .new DLLs in after 7DaysToDie exits.
# Started by the Hub/Compass build when the game is already running (MEMORY rule 1c).
# Pairs: 02-001_Hub.dll  /  06-020_XinCompass.dll
# Log: C:\Temp\deploy_hub_compass.log
$ErrorActionPreference = "Continue"

$modDir = "E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
$log    = "C:\Temp\deploy_hub_compass.log"
$pairs  = @(
    @{ Name = "02-001_Hub.dll";         Version = "2.7.1" },
    @{ Name = "06-020_XinCompass.dll";  Version = "1.4.0" }
)

function Write-Log([string]$msg) {
    $line = ("[{0}] {1}" -f (Get-Date -Format "yyyy-MM-dd HH:mm:ss"), $msg)
    Add-Content -Path $log -Value $line -Encoding UTF8
}

Write-Log "watchdog started; waiting for 7DaysToDie to exit"

foreach ($p in $pairs) {
    $staged = (Join-Path $modDir $p.Name) + ".new"
    if (-not (Test-Path $staged)) { Write-Log ("NOTE: no staged file for " + $p.Name) }
}

$deadline = (Get-Date).AddHours(12)
while (Get-Process 7DaysToDie -ErrorAction SilentlyContinue) {
    if ((Get-Date) -gt $deadline) { Write-Log "ABORT: timeout after 12h, staged files left in place"; exit 1 }
    Start-Sleep -Seconds 10
}

Write-Log "game exited; swapping staged dlls"

$bakDir = Join-Path $modDir "_backup"
if (-not (Test-Path $bakDir)) { New-Item -ItemType Directory -Path $bakDir -Force | Out-Null }

foreach ($p in $pairs) {
    $target = Join-Path $modDir $p.Name
    $staged = $target + ".new"
    if (-not (Test-Path $staged)) { continue }
    try {
        if (Test-Path $target) {
            $stamp = Get-Date -Format "yyyyMMdd_HHmmss"
            Copy-Item $target (Join-Path $bakDir ($p.Name + ".bak_" + $stamp)) -Force
            Write-Log ("backup -> _backup\" + $p.Name + ".bak_" + $stamp)
        }
        Copy-Item $staged $target -Force
        Remove-Item $staged -Force
        $h = (Get-FileHash $target -Algorithm SHA256).Hash
        Write-Log ("DEPLOYED " + $p.Name + " expect v" + $p.Version + " : " + (Get-Item $target).Length + " bytes, sha256=" + $h)
    } catch {
        Write-Log ("FAILED " + $p.Name + " : " + $_.Exception.Message)
    }
}
Write-Log "watchdog done"

# ==== GitHub auto-sync hook (5.1 safe, ASCII only) ====
try {
    $syncScript = $null
    $probe = $PSScriptRoot
    while ($probe -and -not $syncScript) {
        $direct = Join-Path $probe 'sync_to_github.ps1'
        if (Test-Path -LiteralPath $direct) { $syncScript = $direct } else {
            $hit = Get-ChildItem -LiteralPath $probe -Directory -ErrorAction SilentlyContinue |
                ForEach-Object { Join-Path $_.FullName 'sync_to_github.ps1' } |
                Where-Object { Test-Path -LiteralPath $_ } |
                Select-Object -First 1
            if ($hit) { $syncScript = $hit }
        }
        $probe = [System.IO.Path]::GetDirectoryName($probe)
    }
    if ($syncScript) { & $syncScript -Quiet }
} catch { Write-Warning ('github sync skipped: ' + $_.Exception.Message) }
