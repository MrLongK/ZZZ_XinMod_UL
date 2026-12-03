# ============================================================================
# 04-003_EmptyReloadQoL.dll 一次性部署看门狗
# 用途：游戏运行中 DLL 被独占，新产物落成 .dll.new；本脚本等 7DaysToDie 退出后
#       自动 备份旧 DLL → 覆盖 → 删 .new → 写 deploy_emptyreload.log。
# 启动：powershell -NoProfile -ExecutionPolicy Bypass -File autodeploy_emptyreloadqol.ps1
# ============================================================================

$GAME = 'E:\Steam\steamapps\common\7 Days To Die'
$mod  = Join-Path $GAME 'Mods\ZZZ_XinMod_UL'
$new  = Join-Path $mod '04-003_EmptyReloadQoL.dll.new'
$dst  = Join-Path $mod '04-003_EmptyReloadQoL.dll'
$log  = Join-Path $mod 'deploy_emptyreload.log'

function Write-Log([string]$m) {
    Add-Content -Path $log -Value ((Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + '  ' + $m) -Encoding UTF8
}

Write-Log 'watcher started, waiting for 7DaysToDie exit'
while (Get-Process -Name 7DaysToDie -ErrorAction SilentlyContinue) { Start-Sleep -Seconds 10 }
Start-Sleep -Seconds 3

if (-not (Test-Path $new)) { Write-Log 'ABORT: 04-003_EmptyReloadQoL.dll.new not found'; exit }

$stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
try {
    if (Test-Path $dst) {
        $bakDir = Join-Path $mod '_backup\dll'
        New-Item -ItemType Directory -Path $bakDir -Force | Out-Null
        Copy-Item $dst (Join-Path $bakDir ("04-003_EmptyReloadQoL.dll.bak_" + $stamp)) -Force
        Write-Log ('backup old -> ' + $bakDir + '\04-003_EmptyReloadQoL.dll.bak_' + $stamp)
    }
    Copy-Item $new $dst -Force
    if ((Test-Path $dst) -and ((Get-Item $dst).Length -eq (Get-Item $new).Length)) {
        Remove-Item $new -Force
        Write-Log ('deployed 04-003_EmptyReloadQoL.dll (' + (Get-Item $dst).Length + ' bytes)')
    } else {
        Write-Log 'FAIL: deployed size mismatch'
    }
} catch {
    Write-Log ('FAIL ' + $_.Exception.Message)
}
Write-Log 'watcher done'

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
