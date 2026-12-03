# build_axe.ps1 - build 10-001_XinAxeSemiAuto.dll (BepInEx plugin) and deploy to both
#   <mod>\plugins\10-001_XinAxeSemiAuto.dll   (mod-side mirror, same convention as other 0x-0xx plugins)
#   <game>\BepInEx\plugins\10-001_XinAxeSemiAuto.dll  (the real load location)
# Keep this file PURE ASCII: PS5.1 reads a BOM-less .ps1 as ANSI and Chinese comments corrupt the parser.
$ErrorActionPreference = "Stop"

$CSC  = "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"
$GAME = "E:\Steam\steamapps\common\7 Days To Die"
$MGD  = "$GAME\7DaysToDie_Data\Managed"
$SRC  = $PSScriptRoot
$NAME = "10-001_XinAxeSemiAuto.dll"
$OUT  = "$GAME\Mods\ZZZ_XinMod_UL\plugins\$NAME"
$DEPLOY = "$GAME\BepInEx\plugins\$NAME"
$BAKDIR = "$GAME\Mods\ZZZ_XinMod_UL\_backup\dll"
$STAGE = "C:\Users\Administrator\AppData\Local\Temp\zzz_axesemiauto_build"
$ASMOUT = "$STAGE\XinAxeSemiAuto.dll"

foreach ($p in @($CSC, $MGD, "$GAME\BepInEx\core\BepInEx.dll", "$GAME\BepInEx\core\0Harmony.dll")) {
    if (-not (Test-Path $p)) { throw "missing: $p" }
}

if (Test-Path $STAGE) { Remove-Item $STAGE -Recurse -Force }
New-Item -ItemType Directory -Force -Path (Split-Path $OUT), (Split-Path $DEPLOY), $STAGE, $BAKDIR | Out-Null

$refs = @(
    "mscorlib.dll","System.dll","System.Core.dll","netstandard.dll",
    "Assembly-CSharp.dll","UnityEngine.dll","UnityEngine.CoreModule.dll","LogLibrary.dll","InControl.dll"
) | ForEach-Object { "-r:$MGD\$_" }
$refs += "-r:$GAME\BepInEx\core\BepInEx.dll"
$refs += "-r:$GAME\BepInEx\core\0Harmony.dll"

$srcs = @("$SRC\XinAxeSemiAuto.cs")
$args = @("-nologo","-target:library","-platform:anycpu","-langversion:latest","-nostdlib","-noconfig","-optimize+","-codepage:65001","-out:$ASMOUT") + $refs + $srcs

& $CSC @args
if ($LASTEXITCODE -ne 0) { Write-Host "compile failed, exit $LASTEXITCODE"; exit 1 }
Write-Host ("built: " + (Get-Item $ASMOUT).Length + " bytes")

$stamp = Get-Date -Format "yyyyMMdd_HHmmss"
if (Test-Path $OUT)    { Copy-Item $OUT    (Join-Path $BAKDIR ($NAME + ".bak_" + $stamp)) -Force; Write-Host "backup -> _backup\dll\$NAME.bak_$stamp" }
if (Test-Path $DEPLOY) { Copy-Item $DEPLOY (Join-Path $BAKDIR ($NAME + ".bepinex.bak_" + $stamp)) -Force }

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
