# TraderStageProgressBoost 编译脚本（原生 IModApi 插件，落模组根目录）
# 用法：powershell -ExecutionPolicy Bypass -File build.ps1
# 注意：csc 按系统 ANSI 代码页解析命令行路径，源码目录含中文会乱码
#       ⇒ 先把源码 stage 到 ASCII 临时目录再编译（本工作区已验证的做法）。

$ErrorActionPreference = "Stop"
$CSC  = "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"
$GAME = "E:\Steam\steamapps\common\7 Days to Die"
$MGD  = "$GAME\7DaysToDie_Data\Managed"
$SRC  = $PSScriptRoot
$STAGE = "C:\Users\Administrator\AppData\Local\Temp\zzz_traderboost_build"

# 铁律 1i：模组路径必须硬编码，不能用 Split-Path 反推（源码已不在模组内）
$MODDIR = "$GAME\Mods\ZZZ_XinMod_UL"
$OUT  = "$MODDIR\03-007_TraderStageProgressBoost.dll"

if (-not (Test-Path $CSC)) { Write-Host "csc not found: $CSC"; exit 1 }
if (Test-Path $STAGE) { Remove-Item $STAGE -Recurse -Force }
New-Item -ItemType Directory -Force -Path $STAGE | Out-Null
Copy-Item -LiteralPath "$SRC\TraderStageProgressBoost.cs" -Destination "$STAGE\TraderStageProgressBoost.cs" -Force

# Assembly-CSharp 提供 IModApi / Mod / Log / EntityPlayer / GameUtils / GameManager / World
$refs = @(
    "mscorlib.dll","System.dll","System.Core.dll","netstandard.dll",
    "Assembly-CSharp.dll","UnityEngine.dll","UnityEngine.CoreModule.dll","LogLibrary.dll"
) | ForEach-Object { "-r:$MGD\$_" }
# Harmony 必须在 Mods\0_TFP_Harmony 里取（Managed 下没有 0Harmony.dll）
$refs += "-r:$GAME\Mods\0_TFP_Harmony\0Harmony.dll"

$args = @(
    "-nologo","-target:library","-platform:anycpu","-langversion:latest",
    "-nostdlib","-noconfig","-optimize+","-codepage:65001",
    "-out:$STAGE\TraderStageProgressBoost.dll"
) + $refs + @("$STAGE\TraderStageProgressBoost.cs")

& $CSC @args
if ($LASTEXITCODE -eq 0) {
    # 游戏运行中时目标 DLL 可能被占用：先落 .new，退出后再覆盖（返工由 autodeploy 处理）
    try {
        Copy-Item -LiteralPath "$STAGE\TraderStageProgressBoost.dll" -Destination $OUT -Force
        Write-Host "OK: $OUT" -ForegroundColor Green
    } catch {
        Copy-Item -LiteralPath "$STAGE\TraderStageProgressBoost.dll" -Destination "$OUT.new" -Force
        Write-Host "游戏占用中，已落 $OUT.new（退出游戏后改名覆盖）" -ForegroundColor Yellow
    }
} else {
    Write-Host "FAILED: $LASTEXITCODE" -ForegroundColor Red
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
