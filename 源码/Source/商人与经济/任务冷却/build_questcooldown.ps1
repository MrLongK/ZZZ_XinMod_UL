# ============================================================================
#  build_questcooldown.ps1 -- 编译「商人任务冷却器」（原生 mod DLL）
#
#  程序集标识 = csc -out 的文件名 XinQuestCooldown；部署文件名带编号前缀
#  06-004_XinQuestCooldown.dll，改名前后的元数据不变（跨 DLL 反射按程序集名找）。
#
#  用法：
#    powershell -NoProfile -ExecutionPolicy Bypass -File build_questcooldown.ps1
#    powershell ... -File build_questcooldown.ps1 -noDeploy      # 只编译
#
#  游戏在跑时 DLL 被 CLR 锁死 -> 落成 06-004_XinQuestCooldown.dll.new 并起看门狗，
#  等游戏退出后自动换件（SPEC 铁律 1c：完成判据是日志版本号，不是文件替换）。
#
#  坑位（本机实测）：
#   * 引用必须同时含 netstandard.dll 与 UnityEngine.CoreModule.dll，缺任一个都报 CS0012；
#   * csc 在中文路径上有静默失败前科 -> 先输出到 ASCII 暂存目录，再复制进模组根。
# ============================================================================
param([switch]$noDeploy)

$ErrorActionPreference = "Stop"

$srcDir   = $PSScriptRoot
$gameRoot = "E:\Steam\steamapps\common\7 Days To Die"
$modDir   = Join-Path $gameRoot "Mods\ZZZ_XinMod_UL"
$managed  = Join-Path $gameRoot "7DaysToDie_Data\Managed"
$harmony  = Join-Path $gameRoot "Mods\0_TFP_Harmony\0Harmony.dll"
$csc      = "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"

if (-not (Test-Path (Join-Path $modDir "ModInfo.xml"))) {
    throw "mod root not resolved correctly (no ModInfo.xml): $modDir"
}

$src = Join-Path $srcDir "QuestCooldown.cs"
$out = Join-Path $modDir "06-004_XinQuestCooldown.dll"

# 编译到 ASCII 临时目录，避免中文路径（csc/ILSpy 在中文路径上有静默失败前科）
$stageDir = "C:\Temp\zzz_qcd_build"
if (-not (Test-Path $stageDir)) { New-Item -ItemType Directory -Path $stageDir -Force | Out-Null }
$stageOut = Join-Path $stageDir "XinQuestCooldown.dll"

Write-Host "=== build_questcooldown.ps1 ==="
Write-Host "src    : $src"
Write-Host "out    : $out"

# 必须引 netstandard.dll（否则 UnityEngine.CoreModule 触发 CS0012）
# 本 DLL 只依赖 Assembly-CSharp + Harmony + Unity 基础库，不引 Newtonsoft
$refs = @(
    "$managed\mscorlib.dll",
    "$managed\netstandard.dll",
    "$managed\System.dll",
    "$managed\System.Core.dll",
    "$managed\UnityEngine.dll",
    "$managed\UnityEngine.CoreModule.dll",
    "$managed\Assembly-CSharp.dll",
    "$managed\LogLibrary.dll",
    $harmony
)

$argsList = New-Object System.Collections.Generic.List[string]
$argsList.Add("/noconfig")
$argsList.Add("/nostdlib")
$argsList.Add("/nologo")
$argsList.Add("/target:library")
$argsList.Add("/langversion:latest")
$argsList.Add("/codepage:65001")
$argsList.Add("/out:$stageOut")
foreach ($r in $refs) {
    if (-not (Test-Path $r)) { throw "missing reference: $r" }
    $argsList.Add("/reference:$r")
}
$argsList.Add($src)

& $csc $argsList.ToArray()
if ($LASTEXITCODE -ne 0) { throw "csc failed with exit code $LASTEXITCODE" }
if (-not (Test-Path $stageOut)) { throw "no output dll at $stageOut" }
Write-Host "built: $((Get-Item $stageOut).Length) bytes"

if ($noDeploy) {
    Write-Host "skip deploy (-noDeploy); staged at $stageOut"
    return
}

# backup previous build (keep the newest 5 backups OF THIS PLUGIN)
# Delivery discipline: mirror every backup to <workspace>\backups\build_bak\ so the script's own
# rotation can never delete the only rollback copy.

$wsRoot = $PSScriptRoot
while ($wsRoot -and -not (Test-Path (Join-Path $wsRoot "Source"))) { $wsRoot = Split-Path -Parent $wsRoot }
$wsBakDir = if ($wsRoot) { Join-Path $wsRoot "backups\build_bak" } else { $null }
if ($wsBakDir -and -not (Test-Path $wsBakDir)) { New-Item -ItemType Directory -Path $wsBakDir -Force | Out-Null }
if (Test-Path $out) {
    $stamp = Get-Date -Format "yyyyMMdd_HHmmss"
    $bakDir = Join-Path $modDir "_backup"
    if (-not (Test-Path $bakDir)) { New-Item -ItemType Directory -Path $bakDir -Force | Out-Null }
    $bakPath = Join-Path $bakDir ("06-004_XinQuestCooldown.dll.bak_$stamp")
    Copy-Item $out $bakPath -Force
    if ($wsBakDir) { Copy-Item $bakPath (Join-Path $wsBakDir ("XinQuestCooldown.bak_$stamp")) -Force }
    # Filter by THIS plugin's file name (never "*.bak_*") and sort LastWriteTime -Descending,
    # so a neighbour backup cannot push a fresh one out. No -Recurse: _backup\dll\ holds rollback copies.
    $oldBackups = Get-ChildItem $bakDir -Filter "06-004_XinQuestCooldown.dll.bak_*" -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -Skip 5
    if ($oldBackups) {
        foreach ($bak in $oldBackups) {
            Write-Host "prune: $($bak.Name)"
            Remove-Item $bak.FullName -Force -ErrorAction SilentlyContinue
        }
    }
}

if (Get-Process 7DaysToDie -ErrorAction SilentlyContinue) {
    $newDll = $out + ".new"
    Copy-Item $stageOut $newDll -Force
    Write-Host "game is running -> wrote $newDll"
    $watchdog = Join-Path $srcDir "autodeploy_questcooldown.ps1"
    if (Test-Path $watchdog) {
        Start-Process -FilePath "powershell.exe" -ArgumentList @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $watchdog) -WindowStyle Hidden
        Write-Host "watchdog started (autodeploy_questcooldown.ps1); dll will be swapped after the game exits"
    } else {
        Write-Host "WARNING: watchdog not found, swap manually after the game exits: $newDll"
    }
} else {
    Copy-Item $stageOut $out -Force
    Write-Host "deployed -> $out"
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
