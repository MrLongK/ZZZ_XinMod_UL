# Build 06-012_XinSleeperPreload.dll (pre-generate sleepers right after a quest POI rebuild).
# Keep this script PURE ASCII: Windows PowerShell reads a BOM-less .ps1 as ANSI,
# so any non-ASCII text (even in comments) can corrupt quoting and break parsing.
#
# key constraint: csc interprets command-line paths with the system ANSI code page,
# so a Chinese source directory would be mangled. Sources and output are staged
# into an English temp directory, then PowerShell moves the result back.
#
# 2026-11-13: assembly identity must stay the BARE name "XinSleeperPreload".
# csc derives assembly identity from the /out file name, so the staging output is
# always the bare name; only the DEPLOY path may carry a numbered prefix or ".new".
$ErrorActionPreference = "Stop"

$srcDir    = $PSScriptRoot
$modDir    = "E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
$gameRoot  = "E:\Steam\steamapps\common\7 Days To Die"
$managed   = Join-Path $gameRoot "7DaysToDie_Data\Managed"
$harmony   = Join-Path $gameRoot "Mods\0_TFP_Harmony\0Harmony.dll"
$csc       = "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"
# Hard-coded ASCII temp path: $env:TEMP can be empty in some hosts, which makes
# Join-Path return null and later Remove-Item fail with "missing path operand".
$stageDir  = "C:\Users\Administrator\AppData\Local\Temp\zzz_sleeperpreload_build"

$finalDll  = Join-Path $modDir "06-012_XinSleeperPreload.dll"
$stageDll  = Join-Path $stageDir "XinSleeperPreload.dll"

if (-not (Test-Path $csc)) { Write-Host "csc.exe not found: $csc"; exit 1 }

# 1) stage sources into an English temp directory
if (Test-Path $stageDir) { Remove-Item $stageDir -Recurse -Force }
New-Item -ItemType Directory -Path $stageDir -Force | Out-Null

$sources = @("XinSleeperPreload.cs")
foreach ($s in $sources) {
    $p = Join-Path $srcDir $s
    if (-not (Test-Path $p)) { Write-Host "missing $p"; exit 1 }
    Copy-Item $p (Join-Path $stageDir $s) -Force
    Write-Host "staged $s"
}

# 2) compile (all paths ASCII, sources read as UTF-8)
$refs = @(
    "$managed\mscorlib.dll",
    "$managed\netstandard.dll",
    "$managed\System.dll",
    "$managed\System.Core.dll",
    "$managed\UnityEngine.dll",
    "$managed\UnityEngine.CoreModule.dll",
    "$managed\UnityEngine.IMGUIModule.dll",
    "$managed\UnityEngine.TextRenderingModule.dll",
    "$managed\Assembly-CSharp.dll",
    "$managed\LogLibrary.dll",
    $harmony
)

$a = New-Object System.Collections.Generic.List[string]
$a.Add("/noconfig"); $a.Add("/nostdlib"); $a.Add("/nologo")
$a.Add("/target:library"); $a.Add("/langversion:latest"); $a.Add("/out:$stageDll")
$a.Add("/codepage:65001")
foreach ($r in $refs) { if (Test-Path $r) { $a.Add("/reference:$r") } else { Write-Host "warning: missing reference $r" } }
foreach ($s in $sources) { $a.Add((Join-Path $stageDir $s)) }

& $csc $a.ToArray()
if ($LASTEXITCODE -ne 0) { Write-Host "compile failed, exit code $LASTEXITCODE"; exit 1 }
if (-not (Test-Path $stageDll)) { Write-Host "no output dll"; exit 1 }

$len = (Get-Item $stageDll).Length
Write-Host ("built: " + $len + " bytes; assembly XinSleeperPreload")

# 3) deploy (game running -> .dll.new + watchdog after exit)
if (Get-Process 7DaysToDie -ErrorAction SilentlyContinue) {
    $numberedDll = Join-Path $stageDir "06-012_XinSleeperPreload.dll"
    Copy-Item $stageDll $numberedDll -Force
    Copy-Item $numberedDll ($finalDll + ".new") -Force
    Write-Host "build ok (game running, staged) -> $finalDll.new"
} else {
    $numberedDll = Join-Path $stageDir "06-012_XinSleeperPreload.dll"
    Copy-Item $stageDll $numberedDll -Force
    Copy-Item $numberedDll $finalDll -Force
    Write-Host "build ok -> $finalDll"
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
