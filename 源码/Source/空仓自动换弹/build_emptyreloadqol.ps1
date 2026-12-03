# ============================================================================
# 04-003_EmptyReloadQoL.dll 编译脚本（ZZZ_XinMod_UL · 空仓自动换弹 · 静默版）
# 用法：powershell -ExecutionPolicy Bypass -File build_emptyreloadqol.ps1
# 依赖：VS2022 BuildTools 的 Roslyn csc.exe（本机无 .NET SDK，dotnet build 必失败）
#
# 说明：
#   1) 源目录含中文，csc 在中文路径上会静默失败（只报 exit 1）→ 先拷到纯 ASCII 临时目录；
#   2) 程序集标识写死在元数据里，编译输出用原名 EmptyReloadQoL，部署时改名 04-003_EmptyReloadQoL.dll；
#   3) 游戏正在运行时不能覆盖 DLL（文件被独占）→ 自动改出 .dll.new，等看门狗在退出后替换。
# ============================================================================

$ErrorActionPreference = 'Stop'

$gameRoot = "E:\Steam\steamapps\common\7 Days To Die"
$managed  = "$gameRoot\7DaysToDie_Data\Managed"
$harmony  = "$gameRoot\Mods\0_TFP_Harmony\0Harmony.dll"
$csc      = "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"

$srcDir = $PSScriptRoot
$outDir = Join-Path $gameRoot 'Mods\ZZZ_XinMod_UL'
$out    = Join-Path $outDir '04-003_EmptyReloadQoL.dll'

$stageDir = "C:\Users\Administrator\AppData\Local\Temp\zzz_emptyreload_build"
if (Test-Path $stageDir) { Remove-Item $stageDir -Recurse -Force }
New-Item -ItemType Directory -Path $stageDir -Force | Out-Null
$srcName = 'EmptyReloadQoL.cs'
$src = Join-Path $stageDir $srcName
Copy-Item (Join-Path $srcDir $srcName) $src -Force

$asmOut = Join-Path $stageDir 'EmptyReloadQoL.dll'

if (-not (Test-Path $src))     { throw "source not found: $src" }
if (-not (Test-Path $csc))     { throw "csc not found: $csc" }
if (-not (Test-Path $harmony)) { throw "harmony not found: $harmony" }

$running = Get-Process 7DaysToDie -ErrorAction SilentlyContinue
if ($running) {
    $out = "$out.new"
    Write-Output "WARN: 7 Days To Die is running (PID $($running.Id)); output redirected to .dll.new"
}

Write-Output "csc : $csc"
Write-Output "src : $src"
Write-Output "out : $out"

& $csc /noconfig /nostdlib /target:library /codepage:65001 `
    "/out:$asmOut" `
    "/reference:$managed\mscorlib.dll" `
    "/reference:$managed\System.dll" `
    "/reference:$managed\System.Core.dll" `
    "/reference:$managed\netstandard.dll" `
    "/reference:$managed\UnityEngine.dll" `
    "/reference:$managed\UnityEngine.CoreModule.dll" `
    "/reference:$managed\UnityEngine.AnimationModule.dll" `
    "/reference:$harmony" `
    "/reference:$managed\Assembly-CSharp.dll" `
    "/reference:$managed\LogLibrary.dll" `
    $src

if ($LASTEXITCODE -ne 0) { throw "COMPILE FAILED (exit $LASTEXITCODE)" }
if (-not (Test-Path $asmOut)) { throw "output missing: $asmOut" }
Copy-Item $asmOut $out -Force

$f = Get-Item $out
Write-Output ("BUILD OK -> " + $f.FullName + "  (" + $f.Length + " bytes, " + $f.LastWriteTime + ")")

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
