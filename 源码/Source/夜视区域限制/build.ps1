# XinScopeNV 编译脚本（BepInEx 插件）
# 用法：powershell -ExecutionPolicy Bypass -File build.ps1
# 注意：csc 按系统 ANSI 代码页解析命令行路径，源码目录含中文会乱码 ⇒ 先 stage 到 ASCII 临时目录再编译。

$ErrorActionPreference = "Stop"
$CSC  = "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"
$GAME = "E:\Steam\steamapps\common\7 Days To Die"
$MGD  = "$GAME\7DaysToDie_Data\Managed"
$SRC  = $PSScriptRoot
$STAGE = "C:\Users\Administrator\AppData\Local\Temp\zzz_scopenv_build"
$OUT  = "$GAME\Mods\ZZZ_XinMod_UL\plugins\04-009_XinScopeNV.dll"
$DEPLOY = "$GAME\BepInEx\plugins\04-009_XinScopeNV.dll"

if (-not (Test-Path $CSC)) { Write-Host "csc not found: $CSC"; exit 1 }
if (Test-Path $STAGE) { Remove-Item $STAGE -Recurse -Force }
New-Item -ItemType Directory -Force -Path $STAGE, (Split-Path $OUT), (Split-Path $DEPLOY) | Out-Null
Copy-Item -LiteralPath "$SRC\ScopeNightVision.cs" -Destination "$STAGE\ScopeNightVision.cs" -Force

$refs = @(
    "mscorlib.dll","System.dll","System.Core.dll","netstandard.dll",
    "Assembly-CSharp.dll","UnityEngine.dll","UnityEngine.CoreModule.dll","UnityEngine.IMGUIModule.dll","UnityEngine.ImageConversionModule.dll","UnityEngine.AssetBundleModule.dll","UnityEngine.PhysicsModule.dll"
) | ForEach-Object { "-r:$MGD\$_" }
$refs += "-r:$GAME\BepInEx\core\BepInEx.dll"

$args = @("-nologo","-target:library","-platform:anycpu","-langversion:latest","-nostdlib","-noconfig","-optimize+","-codepage:65001","-out:$STAGE\XinScopeNV.dll") + $refs + @("$STAGE\ScopeNightVision.cs")

& $CSC @args
if ($LASTEXITCODE -eq 0) {
    Copy-Item -LiteralPath "$STAGE\XinScopeNV.dll" -Destination $OUT -Force
    Copy-Item -LiteralPath "$STAGE\XinScopeNV.dll" -Destination $DEPLOY -Force
    Write-Host "OK: $OUT -> $DEPLOY" -ForegroundColor Green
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
