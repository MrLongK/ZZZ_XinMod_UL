# build_dotpercent.ps1 - build XinDotPercent.dll and deploy to BOTH load locations.
#   <game>\BepInEx\plugins\10-003_XinDotPercent.dll      (real load path)
#   <game>\Mods\ZZZ_XinMod_UL\plugins\10-003_XinDotPercent.dll  (mod-side mirror, same convention as other 0x-0xx plugins)
# Keep this file PURE ASCII: PS 5.1 reads a BOM-less .ps1 as ANSI and Chinese comments would corrupt the parser.
# Assembly identity rule: csc derives the assembly name from the /out file name, so we compile to the
# BARE name "XinDotPercent.dll" in the stage dir; only the deployed file carries the numeric prefix.
# XML calls this action as: action="MinEventActionXinDotPercent, XinDotPercent"
$ErrorActionPreference = "Stop"

$CSC  = "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"
$GAME = "E:\Steam\steamapps\common\7 Days To Die"
$MGD  = "$GAME\7DaysToDie_Data\Managed"
$SRC  = $PSScriptRoot
$NAME = "10-003_XinDotPercent.dll"
$OUT  = "$GAME\Mods\ZZZ_XinMod_UL\plugins\$NAME"
$DEPLOY = "$GAME\BepInEx\plugins\$NAME"
$BAKDIR = "$GAME\Mods\ZZZ_XinMod_UL\_backup\dll"
$STAGE = "C:\Users\Administrator\AppData\Local\Temp\zzz_dotpercent_build"
$ASMOUT = "$STAGE\XinDotPercent.dll"

foreach ($p in @($CSC, $MGD, "$GAME\BepInEx\core\BepInEx.dll", "$GAME\BepInEx\core\0Harmony.dll")) {
    if (-not (Test-Path $p)) { throw "missing: $p" }
}

if (Test-Path $STAGE) { Remove-Item $STAGE -Recurse -Force }
New-Item -ItemType Directory -Force -Path (Split-Path $OUT), (Split-Path $DEPLOY), $STAGE, $BAKDIR | Out-Null

$refs = @(
    "mscorlib.dll","System.dll","System.Core.dll","System.Xml.dll","System.Xml.Linq.dll","netstandard.dll",
    "Assembly-CSharp.dll","UnityEngine.dll","UnityEngine.CoreModule.dll","LogLibrary.dll","InControl.dll"
) | ForEach-Object { "-r:$MGD\$_" }
$refs += "-r:$GAME\BepInEx\core\BepInEx.dll"
$refs += "-r:$GAME\BepInEx\core\0Harmony.dll"

$args = @("-nologo","-target:library","-platform:anycpu","-langversion:latest","-nostdlib","-noconfig","-optimize+","-codepage:65001","-out:$ASMOUT") + $refs + @("$SRC\XinDotPercent.cs")

& $CSC @args
if ($LASTEXITCODE -ne 0) { Write-Host "compile failed, exit $LASTEXITCODE"; exit 1 }
Write-Host ("built: " + (Get-Item $ASMOUT).Length + " bytes")

$wsRoot = $PSScriptRoot
while ($wsRoot -and -not (Test-Path (Join-Path $wsRoot "Source"))) { $wsRoot = Split-Path -Parent $wsRoot }
$wsBakDir = if ($wsRoot) { Join-Path $wsRoot "backups\build_bak" } else { $null }
if ($wsBakDir -and -not (Test-Path $wsBakDir)) { New-Item -ItemType Directory -Path $wsBakDir -Force | Out-Null }

$stamp = Get-Date -Format "yyyyMMdd_HHmmss"
foreach ($dest in @($OUT, $DEPLOY)) {
    if (-not (Test-Path $dest)) { continue }
    $leaf = Split-Path $dest -Leaf
    $bakPath = Join-Path $BAKDIR ($leaf + ".bak_" + $stamp)
    Copy-Item -LiteralPath $dest -Destination $bakPath -Force
    Write-Host ("backup -> " + $bakPath)
    if ($wsBakDir) { Copy-Item -LiteralPath $bakPath -Destination (Join-Path $wsBakDir ($leaf + ".bak_" + $stamp)) -Force }
    $oldBackups = Get-ChildItem $BAKDIR -Filter ($leaf + ".bak_*") -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -Skip 5
    if ($oldBackups) {
        foreach ($b in $oldBackups) { Write-Host "prune: $($b.Name)"; Remove-Item $b.FullName -Force -ErrorAction SilentlyContinue }
    }
}

$running = Get-Process 7DaysToDie -ErrorAction SilentlyContinue
if ($running) {
    Copy-Item $ASMOUT ($OUT + ".new") -Force
    Copy-Item $ASMOUT ($DEPLOY + ".new") -Force
    Write-Host "game is running (pid $($running.Id)); staged as .new (both locations)"
} else {
    Copy-Item $ASMOUT $OUT -Force
    Copy-Item $ASMOUT $DEPLOY -Force
    Write-Host "deployed -> $OUT"
    Write-Host "deployed -> $DEPLOY"
}
Write-Host "=== done ==="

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
