# ============================================================================
#  autodeploy_lootpickup.ps1 -- 等游戏退出后把 06-002_XinLootPickup.dll.new 换成正式件
#
#  由 build_lootpickup.ps1 在「游戏正在运行」时自动拉起（隐藏窗口）。
#  轮询 7DaysToDie 进程 -> 退出后：备份旧件 -> 覆盖 -> 删 .new -> 写日志。
#  日志：C:\Temp\deploy_lootpickup.log
# ============================================================================
$ErrorActionPreference = "Continue"

$modDir = "E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
$target = Join-Path $modDir "06-002_XinLootPickup.dll"
$staged = $target + ".new"
$log    = "C:\Temp\deploy_lootpickup.log"

function Write-Log([string]$msg) {
    $line = ("[{0}] {1}" -f (Get-Date -Format "yyyy-MM-dd HH:mm:ss"), $msg)
    Add-Content -Path $log -Value $line -Encoding UTF8
}

Write-Log "watchdog started; waiting for 7DaysToDie to exit"

if (-not (Test-Path $staged)) {
    Write-Log "ABORT: staged file not found: $staged"
    exit 1
}

$deadline = (Get-Date).AddHours(12)
while (Get-Process 7DaysToDie -ErrorAction SilentlyContinue) {
    if ((Get-Date) -gt $deadline) {
        Write-Log "ABORT: timeout after 12h, staged file left at $staged"
        exit 1
    }
    Start-Sleep -Seconds 10
}

Write-Log "game exited; swapping in new dll"

try {
    if (Test-Path $target) {
        $bakDir = Join-Path $modDir "_backup"
        if (-not (Test-Path $bakDir)) { New-Item -ItemType Directory -Path $bakDir -Force | Out-Null }
        $stamp = Get-Date -Format "yyyyMMdd_HHmmss"
        Copy-Item $target (Join-Path $bakDir ("06-002_XinLootPickup.dll.bak_$stamp")) -Force
        Write-Log "backup -> _backup\06-002_XinLootPickup.dll.bak_$stamp"
    }
    Copy-Item $staged $target -Force
    Remove-Item $staged -Force
    $h = (Get-FileHash $target -Algorithm SHA256).Hash
    Write-Log ("DEPLOYED: {0} bytes, sha256={1}" -f (Get-Item $target).Length, $h)
} catch {
    Write-Log ("FAILED: " + $_.Exception.Message)
    exit 1
}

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
