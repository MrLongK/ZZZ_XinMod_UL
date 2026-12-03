# Build 02-006_XinAudioMix.dll (audio mix wiring plugin).
# Keep this script PURE ASCII: Windows PowerShell reads a BOM-less .ps1 as ANSI,
# so non-ASCII text (even in comments) can corrupt quoting and break the parser.
#
# csc interprets command-line paths with the system ANSI code page, so Chinese
# directory names get mangled. Sources are therefore staged into an English
# temp directory and the result is copied back by PowerShell (Unicode-safe).
#
# Assembly identity rule: csc's assembly name comes from the /out file name,
# so we build "XinAudioMix.dll" and only rename it to "02-006_XinAudioMix.dll"
# when copying into the mod root.

$ErrorActionPreference = "Stop"

$srcDir    = $PSScriptRoot
$modDir    = "E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
$gameRoot  = "E:\Steam\steamapps\common\7 Days To Die"
$managed   = Join-Path $gameRoot "7DaysToDie_Data\Managed"
$harmony   = Join-Path $gameRoot "Mods\0_TFP_Harmony\0Harmony.dll"
$csc       = "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"
$stageDir  = "C:\Users\Administrator\AppData\Local\Temp\zzz_audio_mix_build"

$finalDll  = Join-Path $modDir "02-006_XinAudioMix.dll"
$stageDll  = Join-Path $stageDir "XinAudioMix.dll"

if (-not (Test-Path $csc)) { Write-Host "csc.exe not found: $csc"; exit 1 }

if (Test-Path $stageDir) { Remove-Item $stageDir -Recurse -Force }
New-Item -ItemType Directory -Path $stageDir -Force | Out-Null

$src = Join-Path $srcDir "XinAudioMix.cs"
if (-not (Test-Path $src)) { Write-Host "missing $src"; exit 1 }
Copy-Item $src (Join-Path $stageDir "XinAudioMix.cs") -Force
Write-Host "staged XinAudioMix.cs"

# back up the previous build into _backup (keep the newest 5 OF THIS PLUGIN)
# Delivery discipline: every backup is mirrored to <workspace>\backups\build_bak\ so a
# script-side prune can never destroy the only rollback copy.
$wsRoot = $PSScriptRoot
while ($wsRoot -and -not (Test-Path (Join-Path $wsRoot "Source"))) { $wsRoot = Split-Path -Parent $wsRoot }
$wsBakDir = if ($wsRoot) { Join-Path $wsRoot "backups\build_bak" } else { $null }
if ($wsBakDir -and -not (Test-Path $wsBakDir)) { New-Item -ItemType Directory -Path $wsBakDir -Force | Out-Null }
if (Test-Path $finalDll) {
    $stamp = Get-Date -Format "yyyyMMdd_HHmmss"
    $bakDir = Join-Path $modDir "_backup"
    if (-not (Test-Path $bakDir)) { New-Item -ItemType Directory -Path $bakDir -Force | Out-Null }
    $bakPath = Join-Path $bakDir ("02-006_XinAudioMix.dll.bak_$stamp")
    Copy-Item $finalDll $bakPath -Force
    if ($wsBakDir) { Copy-Item $bakPath (Join-Path $wsBakDir ("XinAudioMix.bak_$stamp")) -Force }
    # Keep the newest 5 backups. Filter by THIS plugin's file name (never "*.bak_*"), and sort by
    # LastWriteTime -Descending (not by name): a neighbour DLL's backup can then never push a fresh
    # backup of ours out of the kept set. No -Recurse: _backup\dll\ holds rollback copies.
    $oldBackups = Get-ChildItem $bakDir -Filter "02-006_XinAudioMix.dll.bak_*" -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -Skip 5
    if ($oldBackups) {
        foreach ($bak in $oldBackups) {
            Write-Host "prune: $($bak.Name)"
            Remove-Item $bak.FullName -Force -ErrorAction SilentlyContinue
        }
    }
}

$refs = @(
    "$managed\mscorlib.dll",
    "$managed\netstandard.dll",
    "$managed\System.dll",
    "$managed\System.Core.dll",
    "$managed\UnityEngine.dll",
    "$managed\UnityEngine.CoreModule.dll",
    "$managed\UnityEngine.AudioModule.dll",
    "$managed\Assembly-CSharp.dll",
    "$managed\LogLibrary.dll",
    $harmony
)

$a = New-Object System.Collections.Generic.List[string]
$a.Add("/noconfig"); $a.Add("/nostdlib"); $a.Add("/nologo")
$a.Add("/target:library"); $a.Add("/langversion:latest"); $a.Add("/out:$stageDll")
# Chinese sources must be read as UTF-8: without a BOM csc defaults to the system
# ANSI code page, producing mojibake or CS1009/CS1010.
$a.Add("/codepage:65001")
foreach ($r in $refs) { if (Test-Path $r) { $a.Add("/reference:$r") } else { Write-Host "warning: missing reference $r" } }
$a.Add((Join-Path $stageDir "XinAudioMix.cs"))

& $csc $a.ToArray()
if ($LASTEXITCODE -ne 0) { Write-Host "compile failed, exit code $LASTEXITCODE"; exit 1 }

# deploy: if the game is running the DLL file is locked, so stage as .new instead
if (Get-Process 7DaysToDie -ErrorAction SilentlyContinue) {
    $numbered = Join-Path $stageDir "02-006_XinAudioMix.dll"
    Copy-Item $stageDll $numbered -Force
    Copy-Item $numbered ($finalDll + ".new") -Force
    Write-Host "build ok (game running, staged) -> $finalDll.new"
    Write-Host "run a watchdog to swap it after the game exits"
} else {
    $numbered = Join-Path $stageDir "02-006_XinAudioMix.dll"
    Copy-Item $stageDll $numbered -Force
    Copy-Item $numbered $finalDll -Force
    Write-Host "build ok -> $finalDll (assembly name: XinAudioMix)"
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
exit 0
