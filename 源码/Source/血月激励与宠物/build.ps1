# XinBloodMoonCareer 编译脚本
# 用法：powershell -ExecutionPolicy Bypass -File build.ps1
# 约定（2026-11-08 用户要求）：源码只在工作区，编译产物才移入模组 —— 本目录不放任何源码进 Mods。
# 产物：<模组>\plugins\XinBloodMoonCareer.dll，并同步到游戏 BepInEx\plugins\

$CSC = "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"
$GAME = "E:\Steam\steamapps\common\7 Days To Die"
$MGD = "$GAME\7DaysToDie_Data\Managed"
$SRC = $PSScriptRoot
$MODDIR = "$GAME\Mods\ZZZ_XinMod_UL"
$OUT = "$MODDIR\plugins\06-011_XinBloodMoonCareer.dll"
$DEPLOY = "$GAME\BepInEx\plugins\06-011_XinBloodMoonCareer.dll"
# 铁律：编译输出名必须保持裸名（程序集标识写在元数据里），部署阶段才改成两层编号名
$STAGE = "C:\Users\Administrator\AppData\Local\Temp\zzz_bmc_build"
$ASMOUT = "$STAGE\XinBloodMoonCareer.dll"
New-Item -ItemType Directory -Force -Path (Split-Path $OUT), (Split-Path $DEPLOY), $STAGE | Out-Null

$refs = @(
    "mscorlib.dll","System.dll","System.Core.dll","netstandard.dll",
    "Assembly-CSharp.dll","UnityEngine.dll","UnityEngine.CoreModule.dll",
    "UnityEngine.InputLegacyModule.dll","UnityEngine.PhysicsModule.dll",
    "Newtonsoft.Json.dll","LogLibrary.dll"
) | ForEach-Object { "-r:$MGD\$_" }
$refs += "-r:$GAME\BepInEx\core\BepInEx.dll"
$refs += "-r:$GAME\BepInEx\core\0Harmony.dll"

$srcs = @(
    "CareerCore.cs","CareerGrowth.cs","CareerRewards.cs","PetSystem.cs","DawnEvents.cs","CareerApi.cs","CareerTitles.cs"
) | ForEach-Object { "$SRC\$_" }

$args = @("-nologo","-target:library","-platform:anycpu","-langversion:latest","-nostdlib","-noconfig","-optimize+","-codepage:65001","-out:$ASMOUT") + $refs + $srcs

& $CSC @args
if ($LASTEXITCODE -eq 0) {
    # 旧件备份（2026-11-19 新增）：过滤本插件产物名 + 按时间倒序 + 保留最新 5 份 + 删前逐条打印；
    # 禁止 -Recurse（_backup\dll\ 下是必须留存的回滚件）。每份 .bak 同时镜像到工作区 backups\build_bak\。
    $wsRoot = $PSScriptRoot
    while ($wsRoot -and -not (Test-Path (Join-Path $wsRoot "Source"))) { $wsRoot = Split-Path -Parent $wsRoot }
    $wsBakDir = if ($wsRoot) { Join-Path $wsRoot "backups\build_bak" } else { $null }
    if ($wsBakDir -and -not (Test-Path $wsBakDir)) { New-Item -ItemType Directory -Path $wsBakDir -Force | Out-Null }
    $bakDir = "$GAME\Mods\ZZZ_XinMod_UL\_backup\dll"
    New-Item -ItemType Directory -Path $bakDir -Force | Out-Null
    $stamp = Get-Date -Format "yyyyMMdd_HHmmss"
    foreach ($dest in @($OUT, $DEPLOY)) {
        if (-not (Test-Path $dest)) { continue }
        $leaf = Split-Path $dest -Leaf
        $bakPath = Join-Path $bakDir ($leaf + ".bak_" + $stamp)
        Copy-Item -LiteralPath $dest -Destination $bakPath -Force
        Write-Host ("backup -> " + $bakPath)
        if ($wsBakDir) { Copy-Item -LiteralPath $bakPath -Destination (Join-Path $wsBakDir ($leaf + ".bak_" + $stamp)) -Force }
        $oldBackups = Get-ChildItem $bakDir -Filter ($leaf + ".bak_*") -ErrorAction SilentlyContinue |
            Sort-Object LastWriteTime -Descending | Select-Object -Skip 5
        if ($oldBackups) {
            foreach ($b in $oldBackups) {
                Write-Host "prune: $($b.Name)"
                Remove-Item $b.FullName -Force -ErrorAction SilentlyContinue
            }
        }
    }
    Copy-Item -LiteralPath $ASMOUT -Destination $OUT -Force
    Copy-Item -LiteralPath $ASMOUT -Destination $DEPLOY -Force
    Write-Host "编译并部署成功: $OUT -> $DEPLOY" -ForegroundColor Green
} else {
    Write-Host "编译失败，退出码 $LASTEXITCODE" -ForegroundColor Red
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
