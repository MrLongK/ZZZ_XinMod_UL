# XinRandomEvents one-shot deploy waiter (ASCII only, no angle brackets)
$ErrorActionPreference = "Stop"
$Game = "E:\Steam\steamapps\common\7 Days To Die"
$Targets = @(
  (Join-Path $Game "Mods\ZZZ_XinMod_UL\plugins\06-010_XinRandomEvents.dll"),
  (Join-Path $Game "BepInEx\plugins\06-010_XinRandomEvents.dll")
)
$Root = Split-Path (Split-Path $PSScriptRoot)
$LogDir = Join-Path $Root "backups\logs"
New-Item -ItemType Directory -Force -Path $LogDir | Out-Null
$Log = Join-Path $LogDir ("deploy_random_events_" + (Get-Date -Format "yyyyMMdd_HHmmss") + ".log")
function Say($m) { $line = (Get-Date -Format "yyyy-MM-dd HH:mm:ss") + " " + $m; Add-Content -LiteralPath $Log -Value $line; Write-Host $line }

Say "waiting for 7DaysToDie.exe to exit (max 8h)"
$deadline = (Get-Date).AddHours(8)
while ((Get-Process -Name 7DaysToDie -ErrorAction SilentlyContinue) -and (Get-Date) -lt $deadline) { Start-Sleep -Seconds 5 }
if (Get-Process -Name 7DaysToDie -ErrorAction SilentlyContinue) { Say "TIMEOUT: game still running, .new kept"; exit 0 }

foreach ($t in $Targets) {
  $new = $t + ".new"
  if (-not (Test-Path -LiteralPath $new)) { Say ("skip (no .new): " + $t); continue }
  if (Test-Path -LiteralPath $t) {
    $bak = $t + ".bak_" + (Get-Date -Format "yyyyMMdd_HHmmss")
    Copy-Item -LiteralPath $t -Destination $bak -Force
    Say ("backup: " + $bak)
  }
  Copy-Item -LiteralPath $new -Destination $t -Force
  Remove-Item -LiteralPath $new -Force
  Say ("deployed: " + $t + " (" + (Get-Item $t).Length + " B)")
}
Say "done. Restart the game; the log should show the XinRandomEvents loaded line with version 2.1.0."
