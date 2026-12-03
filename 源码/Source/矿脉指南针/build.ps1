# build.ps1 - 编译 XinCompass.dll（矿脉指南针）并部署到 mod 根目录
# 说明：源码目录含中文，csc 按 ANSI 解释命令行路径会乱码，所以先复制到 ASCII 临时目录再编译。
# 产物：Mods\ZZZ_XinMod_UL\06-020_XinCompass.dll（引擎只扫 mod 根目录，不递归）

$ErrorActionPreference = "Stop"

$srcDir   = $PSScriptRoot
$modDir   = "E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
$gameDir  = "E:\Steam\steamapps\common\7 Days To Die"
$managed  = Join-Path $gameDir "7DaysToDie_Data\Managed"
$harmony  = Join-Path $gameDir "Mods\0_TFP_Harmony\0Harmony.dll"
$csc      = "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"
$stage    = "C:\Users\Administrator\AppData\Local\Temp\xin_compass_build"

$outName  = "06-020_XinCompass.dll"
$asmName  = "XinCompass"
$finalDll = Join-Path $modDir $outName

foreach ($p in @($csc, $managed, $harmony)) {
    if (-not (Test-Path $p)) { throw "missing: $p" }
}

# ---- 1. stage ----
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Path $stage -Force | Out-Null
foreach ($f in (Get-ChildItem -Path $srcDir -Filter *.cs -File)) {
    Copy-Item $f.FullName (Join-Path $stage $f.Name) -Force
}
Write-Host ("staged " + (Get-ChildItem -Path $stage -Filter *.cs).Count + " source files -> " + $stage)

# ---- 2. references ----
$refs = @(
    "mscorlib.dll",
    "System.dll",
    "System.Core.dll",
    "netstandard.dll",
    "UnityEngine.dll",
    "UnityEngine.CoreModule.dll",
    "UnityEngine.IMGUIModule.dll",
    "UnityEngine.InputLegacyModule.dll",
    "UnityEngine.TextRenderingModule.dll",
    "UnityEngine.AnimationModule.dll",
    "UnityEngine.TerrainModule.dll",
    "UnityEngine.AssetBundleModule.dll",
    "Unity.Addressables.dll",
    "Assembly-CSharp.dll",
    "LogLibrary.dll",
    "InControl.dll",
    "NGUI.dll"
)
$refArgs = @()
foreach ($r in $refs) {
    $full = Join-Path $managed $r
    if (-not (Test-Path $full)) { throw "missing reference: $full" }
    $refArgs += "/reference:$full"
}
$refArgs += "/reference:$harmony"

# ---- 3. compile ----
$stageDll = Join-Path $stage ($asmName + ".dll")
$srcArgs = @()
foreach ($s in (Get-ChildItem -Path $stage -Filter *.cs -File)) { $srcArgs += $s.FullName }

$cscArgs = @(
    "/noconfig", "/nostdlib", "/nologo", "/target:library",
    "/langversion:latest", "/codepage:65001",
    "/out:$stageDll"
) + $refArgs + $srcArgs

& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "csc failed with exit code $LASTEXITCODE" }
Write-Host ("built: " + (Get-Item $stageDll).Length + " bytes")

# ---- 4. deploy ----
if (Test-Path $finalDll) {
    $backupDir = Join-Path $modDir "_backup\dll"
    if (-not (Test-Path $backupDir)) { New-Item -ItemType Directory -Path $backupDir -Force | Out-Null }
    $stamp = Get-Date -Format "yyyyMMdd_HHmmss"
    Copy-Item $finalDll (Join-Path $backupDir ("XinCompass.bak_" + $stamp)) -Force
}

$running = Get-Process 7DaysToDie -ErrorAction SilentlyContinue
if ($running) {
    Copy-Item $stageDll ($finalDll + ".new") -Force
    Write-Host ("game is running (pid " + $running.Id + "); staged as .new -> " + $finalDll + ".new")
} else {
    Copy-Item $stageDll $finalDll -Force
    Write-Host ("deployed -> " + $finalDll)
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
