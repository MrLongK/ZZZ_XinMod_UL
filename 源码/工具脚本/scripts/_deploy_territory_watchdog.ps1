# 临时部署 watchdog：等游戏退出后，把根目录 + plugins\ 的 *.dll.new 换到正式位置
# 用法: powershell -NoProfile -ExecutionPolicy Bypass -File _deploy_territory_watchdog.ps1
$ErrorActionPreference = 'SilentlyContinue'
$mod = 'E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL'
$log = Join-Path $mod 'deploy_watchdog.log'

function W([string]$m) {
    "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  $m" | Out-File -FilePath $log -Append -Encoding UTF8
}

W "territory-deploy watcher started"

while ($true) {
    $p = Get-Process -Name '7DaysToDie' -ErrorAction SilentlyContinue
    if ($p) { Start-Sleep -Seconds 5; continue }

    Start-Sleep -Seconds 3

    $pending = @()
    $pending += @(Get-ChildItem -Path $mod -Filter '*.dll.new' -File)
    $pluginDir = Join-Path $mod 'plugins'
    if (Test-Path $pluginDir) {
        $pending += @(Get-ChildItem -Path $pluginDir -Filter '*.dll.new' -File)
    }

    if ($pending.Count -eq 0) { W "no pending .dll.new, watcher exits"; break }

    foreach ($n in $pending) {
        $target = $n.FullName -replace '\.new$', ''
        try {
            if (Test-Path $target) {
                $bak = "$target.bak_$(Get-Date -Format 'yyyyMMdd_HHmmss')"
                Move-Item -LiteralPath $target -Destination $bak -Force
                W "backup old -> $bak"
            }
            Move-Item -LiteralPath $n.FullName -Destination $target -Force
            W "deployed $($n.Name) -> $target ($($n.Length) bytes)"
        }
        catch {
            W "FAILED $($n.Name): $_"
        }
    }
    break
}

W "territory-deploy watcher done"
