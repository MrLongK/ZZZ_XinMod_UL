# 一次性看门狗：等 7DaysToDie.exe 退出后，把 6_XinQuestCooldown.dll.new 换成正式文件
# 用法：powershell -NoProfile -ExecutionPolicy Bypass -File swap_questcooldown_new.ps1
$ModDir = "E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
$dll    = Join-Path $ModDir "6_XinQuestCooldown.dll"
$new    = "$dll.new"
$log    = Join-Path $ModDir "QuestCooldown_swap.log"
function W($m) { Add-Content -Path $log -Value ("[{0}] {1}" -f (Get-Date -Format "s"), $m) }
W "watchdog started, waiting for 7DaysToDie.exe to exit"
while ($true) {
    $p = Get-Process 7DaysToDie -ErrorAction SilentlyContinue
    if (-not $p) { break }
    Start-Sleep -Seconds 2
}
if (-not (Test-Path $new)) { W "no .new file, nothing to do"; exit 0 }
for ($i = 0; $i -lt 30; $i++) {
    try {
        $bakDir = Join-Path $ModDir "_backup"
        if (-not (Test-Path $bakDir)) { New-Item -ItemType Directory -Path $bakDir | Out-Null }
        if (Test-Path $dll) { Copy-Item $dll (Join-Path $bakDir ("6_XinQuestCooldown.dll.bak_" + (Get-Date -Format "yyyyMMdd_HHmmss"))) -Force }
        Copy-Item $new $dll -Force
        Remove-Item $new -Force
        W "swapped OK -> v1.1.0 deployed"
        exit 0
    } catch {
        W ("swap attempt {0} failed: {1}" -f $i, $_.Exception.Message)
        Start-Sleep -Seconds 2
    }
}
W "gave up after 30 attempts, manual rename required"
exit 1