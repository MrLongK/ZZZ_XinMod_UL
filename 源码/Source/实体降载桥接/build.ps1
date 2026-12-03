# build.ps1 - compile EntityLodBridge (BepInEx plugin) and deploy to both plugin roots.
# ASCII only on purpose (no BOM needed). Sources are compiled with -codepage:65001.
# Output: 10-002_EntityLodBridge.dll in <game>\BepInEx\plugins (real load path)
#      and <game>\Mods\ZZZ_XinMod_UL\plugins (mod tree parity copy).
$ErrorActionPreference = "Stop"

$GAME  = "E:\Steam\steamapps\common\7 Days to Die"
$MOD   = Join-Path $GAME "Mods\ZZZ_XinMod_UL"
$MGD   = Join-Path $GAME "7DaysToDie_Data\Managed"
$CSC   = "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"
$SRC   = $PSScriptRoot
$STAGE = "C:\Users\Administrator\AppData\Local\Temp\entitylod_bridge_build"

$OUT_NAME = "10-002_EntityLodBridge.dll"
$ASMOUT   = Join-Path $STAGE "EntityLodBridge.dll"
$DEST_BEP = Join-Path $GAME "BepInEx\plugins\$OUT_NAME"
$DEST_MOD = Join-Path $MOD "plugins\$OUT_NAME"
$BAK_DIR  = Join-Path $MOD "_backup\dll"

foreach ($p in @($CSC, $MGD, (Join-Path $GAME "BepInEx\core\BepInEx.dll"), (Join-Path $MGD "Assembly-CSharp.dll"))) {
    if (-not (Test-Path $p)) { throw "missing: $p" }
}

# ---- 1. compile ----
if (Test-Path $STAGE) { Remove-Item $STAGE -Recurse -Force }
New-Item -ItemType Directory -Path $STAGE -Force | Out-Null

$refArgs = @("mscorlib.dll","System.dll","System.Core.dll","netstandard.dll",
             "Assembly-CSharp.dll","UnityEngine.dll","UnityEngine.CoreModule.dll","LogLibrary.dll") |
           ForEach-Object { "-r:$MGD\$_" }
$refArgs += "-r:$GAME\BepInEx\core\BepInEx.dll"

$cscArgs = @("-nologo","-target:library","-platform:anycpu","-langversion:latest",
             "-nostdlib","-noconfig","-optimize+","-codepage:65001","-out:$ASMOUT") +
           $refArgs + @((Join-Path $SRC "EntityLodBridge.cs"))

& $CSC @cscArgs
if ($LASTEXITCODE -ne 0) { throw "csc failed with exit code $LASTEXITCODE" }
$built = Get-Item $ASMOUT
Write-Host ("built: " + $built.Length + " bytes")
Write-Host ("build md5: " + (Get-FileHash $ASMOUT -Algorithm MD5).Hash)

# ---- 2. deploy (backup old copies into _backup\dll first) ----
$running = Get-Process 7DaysToDie -ErrorAction SilentlyContinue
$stamp = Get-Date -Format "yyyyMMdd_HHmmss"
foreach ($dest in @($DEST_BEP, $DEST_MOD)) {
    New-Item -ItemType Directory -Path (Split-Path $dest) -Force | Out-Null
    if (Test-Path $dest) {
        New-Item -ItemType Directory -Path $BAK_DIR -Force | Out-Null
        $tag = if ($dest -like "*BepInEx*") { ".bep" } else { ".mod" }
        $bak = Join-Path $BAK_DIR ((Split-Path $dest -Leaf) + $tag + ".bak_" + $stamp)
        Copy-Item -LiteralPath $dest -Destination $bak -Force
        Write-Host ("backup -> " + $bak)
    } else {
        Write-Host ("no previous file at " + $dest + " (nothing to back up)")
    }
    if ($running) {
        Copy-Item -LiteralPath $ASMOUT -Destination ($dest + ".new") -Force
        Write-Host ("game running (pid " + $running.Id + "); staged -> " + $dest + ".new")
    } else {
        Copy-Item -LiteralPath $ASMOUT -Destination $dest -Force
        Write-Host ("deployed -> " + $dest)
    }
}

# ---- 3. verify ----
foreach ($dest in @($DEST_BEP, $DEST_MOD)) {
    $f = Get-Item $dest -ErrorAction SilentlyContinue
    if ($f) { Write-Host ("check " + $dest + " | " + $f.Length + " B | " + (Get-FileHash $dest -Algorithm MD5).Hash) }
  elseif (Test-Path ($dest + ".new")) {
        $f = Get-Item ($dest + ".new")
        Write-Host ("check " + ($dest + ".new") + " | " + $f.Length + " B | " + (Get-FileHash ($dest + ".new") -Algorithm MD5).Hash)
    }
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
