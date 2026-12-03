# ============================================================================
# 04-010_XinEnchVuln.dll build script  (ASCII only: PS 5.1 reads BOM-less .ps1 as ANSI)
# usage: powershell -ExecutionPolicy Bypass -File build_xinenchvuln.ps1
# ============================================================================
$ErrorActionPreference = 'Stop'

$gameRoot = "E:\Steam\steamapps\common\7 Days To Die"
$managed  = "$gameRoot\7DaysToDie_Data\Managed"
$harmony  = "$gameRoot\Mods\0_TFP_Harmony\0Harmony.dll"
$csc      = "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"
$srcDir   = $PSScriptRoot
$outDir   = Join-Path $gameRoot 'Mods\ZZZ_XinMod_UL'
$out      = Join-Path $outDir '04-010_XinEnchVuln.dll'

$stage = "C:\Users\Administrator\AppData\Local\Temp\zzz_xinenchvuln_build"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Path $stage -Force | Out-Null

$src  = Join-Path $stage 'XinEnchVuln.cs'
Copy-Item (Join-Path $srcDir 'XinEnchVuln.cs') $src -Force
$asmOut = Join-Path $stage 'XinEnchVuln.dll'

if (-not (Test-Path $src))     { throw "source not found: $src" }
if (-not (Test-Path $csc))     { throw "csc not found: $csc" }
if (-not (Test-Path $harmony)) { throw "harmony not found: $harmony" }

$running = Get-Process 7DaysToDie -ErrorAction SilentlyContinue
if ($running) { $out = "$out.new"; Write-Output "WARN: game running; output -> .dll.new" }

Write-Output "csc : $csc"
Write-Output "src : $src"
Write-Output "out : $out"

& $csc /noconfig /nostdlib /target:library /codepage:65001 /optimize `
    "/out:$asmOut" `
    "/reference:$managed\mscorlib.dll" `
    "/reference:$managed\System.dll" `
    "/reference:$managed\System.Core.dll" `
    "/reference:$managed\netstandard.dll" `
    "/reference:$managed\UnityEngine.dll" `
    "/reference:$managed\UnityEngine.CoreModule.dll" `
    "/reference:$harmony" `
    "/reference:$managed\Assembly-CSharp.dll" `
    "/reference:$managed\LogLibrary.dll" `
    $src

if ($LASTEXITCODE -ne 0) { throw "COMPILE FAILED (exit $LASTEXITCODE)" }

Copy-Item $asmOut $out -Force
Write-Output ("OK -> " + $out + "  " + (Get-Item $out).Length + " bytes")
