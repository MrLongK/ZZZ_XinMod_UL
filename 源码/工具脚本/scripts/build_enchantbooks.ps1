# Build script for xinEnchantBooks (near-melee enchant book system)
# Usage (PowerShell):
#   Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass -Force
#   & "<this file>"
# ASCII-only on purpose: a UTF-8-no-BOM .ps1 with Chinese literals gets mangled by PowerShell 5.
$ErrorActionPreference = "Stop"

$gameRoot = "E:\Steam\steamapps\common\7 Days To Die"
$modDir   = Join-Path $gameRoot "Mods\ZZZ_XinMod_UL"
$managed  = Join-Path $gameRoot "7DaysToDie_Data\Managed"
$harmony  = Join-Path $gameRoot "Mods\0_TFP_Harmony\0Harmony.dll"
$csc      = "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"

$srcDir = Join-Path $modDir "Source"
$src = @(Get-ChildItem -Path $srcDir -Recurse -Filter *.cs | ForEach-Object { $_.FullName })
if ($src.Count -eq 0) { throw "No .cs found under $srcDir" }

$out = Join-Path $modDir "XinEnchantBooks.dll"
if (Test-Path $out) {
    try { Remove-Item $out -Force } catch { throw "Cannot overwrite $out - close the game first (DLL is locked)." }
}

& $csc /noconfig /nostdlib /target:library "/out:$out" /codepage:65001 `
  "/reference:$managed\mscorlib.dll" "/reference:$managed\System.dll" `
  "/reference:$managed\System.Core.dll" "/reference:$managed\netstandard.dll" `
  "/reference:$managed\UnityEngine.CoreModule.dll" `
  "/reference:$harmony" "/reference:$managed\Assembly-CSharp.dll" `
  "/reference:$managed\LogLibrary.dll" $src

if ($LASTEXITCODE -ne 0) { throw "csc failed with exit code $LASTEXITCODE" }
Write-Host "OK -> $out"
Write-Host "Now restart the game and check output_log for: [XinEnch] 版本"
