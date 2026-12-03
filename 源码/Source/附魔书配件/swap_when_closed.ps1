# wait for 7 Days To Die exit, then swap staged .new over the live dll (ASCII only)
$dir = 'E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL'
$live = Join-Path $dir '04-010_XinEnchVuln.dll'
$staged = "$live.new"
while (Get-Process 7DaysToDie -ErrorAction SilentlyContinue) { Start-Sleep -Seconds 5 }
if (Test-Path $staged) { Move-Item $staged $live -Force; Write-Output ('swapped -> ' + $live) } else { Write-Output 'no staged file' }