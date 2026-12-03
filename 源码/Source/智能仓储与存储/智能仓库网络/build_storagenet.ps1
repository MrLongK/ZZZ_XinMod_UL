# build_storagenet.ps1 - build 01-001_XinStorageNet.dll (Smart Storage Network, v1.0.0)
# Author: Xinyu XinYu
# NOTE: keep this file pure ASCII. csc.exe interprets command-line paths with the
# system ANSI code page, so Chinese source paths garble. We copy sources to an
# ASCII temp staging dir first, compile there, then copy the DLL back with PowerShell.

$ErrorActionPreference = "Stop"

$srcDir   = $PSScriptRoot
# 2026-11-07: hard-code the mod root. The source tree now lives OUTSIDE the mod
# folder (workspace archive copy), so the old "..\..\.." guess deployed the DLL
# into the archive directory instead of the game mod. Same convention as
# build_hub.ps1 / build_bank.ps1.
$modDir   = "E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
$gameDir  = "E:\Steam\steamapps\common\7 Days To Die"
$managed  = Join-Path $gameDir "7DaysToDie_Data\Managed"
$harmony  = Join-Path $gameDir "Mods\0_TFP_Harmony\0Harmony.dll"
$csc      = "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"
# 2026-11-03：用硬编码 ASCII 临时路径。$env:TEMP 在部分宿主环境下为空串，
# 会让 Join-Path 返回空值，后续文件删除报 "missing path operand"。
$stage    = "C:\Users\Administrator\AppData\Local\Temp\zzz_storagenet_build"

# 部署文件名带功能编号前缀，但**程序集标识（assembly name）必须保持原名**：
# 其它 DLL 通过 Type.GetType("XinStorageNet.StorageNetApi, XinStorageNet") 按程序集名反射调用，
# 一旦程序集名变成 1_XinStorageNet，跨 DLL 通信会静默失效。
# 做法：csc 输出用原名，编译完再改名部署（文件名与程序集标识解耦）。
$outName     = "01-001_XinStorageNet.dll"
$asmName     = "XinStorageNet"
$finalDll    = Join-Path $modDir $outName

Write-Host "=== build_storagenet.ps1 ==="
Write-Host "modDir : $modDir"
Write-Host "stage  : $stage"

foreach ($p in @($csc, $managed, $harmony)) {
    if (-not (Test-Path $p)) { throw "missing: $p" }
}

# ---- 1. stage sources into an ASCII path ----
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Path $stage -Force | Out-Null

$sources = Get-ChildItem -Path $srcDir -Filter *.cs -File |
    Where-Object { $_.Name -notin @("ContainerLabelTests.cs", "ContainerLabelTestStubs.cs", "RegistryEntityIsolationTests.cs", "IdentityPatchInstallProbe.cs", "IdentityPatchProbeStubs.cs", "OfflineRouteTests.cs", "StrictMiscGateTests.cs", "StrictMiscGateTestStubs.cs") }
if ($sources.Count -eq 0) { throw "no .cs files in $srcDir" }
foreach ($s in $sources) {
    Copy-Item $s.FullName (Join-Path $stage $s.Name) -Force
    Write-Host ("  src: " + $s.Name)
}

# ---- 2. references ----
$refs = @(
    "mscorlib.dll",
    "netstandard.dll",
    "System.dll",
    "System.Core.dll",
    "System.Xml.dll",
    "UnityEngine.dll",
    "UnityEngine.CoreModule.dll",
    "UnityEngine.IMGUIModule.dll",
    "UnityEngine.InputLegacyModule.dll",
    "UnityEngine.TextRenderingModule.dll",
    "UnityEngine.AnimationModule.dll",
    "UnityEngine.TerrainModule.dll",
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
# 用原名输出，保证程序集标识仍是 XinStorageNet（见上方说明）
$stageDll = Join-Path $stage ($asmName + ".dll")
$srcArgs = @()
foreach ($s in (Get-ChildItem -Path $stage -Filter *.cs -File)) { $srcArgs += $s.FullName }

$cscArgs = @(
    "/noconfig", "/nostdlib", "/nologo", "/target:library",
    "/langversion:latest", "/codepage:65001",
    "/out:$stageDll"
) + $refArgs + $srcArgs

Write-Host "--- csc ---"
& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "csc failed with exit code $LASTEXITCODE" }
if (-not (Test-Path $stageDll)) { throw "no output dll" }

$len = (Get-Item $stageDll).Length
Write-Host ("built: " + $len + " bytes")

# ---- 4. backup old dll ----
if (Test-Path $finalDll) {
    $backupDir = Join-Path $modDir "_backup\dll"
    if (-not (Test-Path $backupDir)) { New-Item -ItemType Directory -Path $backupDir -Force | Out-Null }
    $stamp = Get-Date -Format "yyyyMMdd_HHmmss"
    Copy-Item $finalDll (Join-Path $backupDir ("XinStorageNet.bak_" + $stamp)) -Force
    # Preserve historical backups. Automatic deletion is intentionally disabled:
    # it is unnecessary for a build and can trigger the host's safe-delete guard.
}

# ---- 5. deploy (game running -> .dll.new + watchdog) ----
if ($args -contains "-noDeploy") {
    Write-Host "skip deploy (-noDeploy); staged dll at $stageDll"
    exit 0
}
$running = Get-Process 7DaysToDie -ErrorAction SilentlyContinue
if ($running) {
    $newPath = $finalDll + ".new"
    $deployDll = Join-Path $stage $outName
    Copy-Item $stageDll $deployDll -Force
    Copy-Item $deployDll $newPath -Force
    Write-Host "game is running (pid $($running.Id)); deployed as .new -> $newPath"
    if ($args -contains "-noWatchdog") {
        Write-Host "skip watchdog (-noWatchdog): caller already runs one"
        Write-Host "=== done ==="
        exit 0
    }
    $watchdog = Join-Path $modDir "Source\0_公共工具\autodeploy_watchdog.ps1"
    if (Test-Path $watchdog) {
        Write-Host "start watchdog: $watchdog"
        Start-Process -FilePath "powershell.exe" -ArgumentList @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", "`"$watchdog`"") -WindowStyle Hidden
    } else {
        Write-Host "WARN: watchdog not found, replace manually after game exits"
    }
} else {
    # 部署前把暂存的原名文件改成编号名（程序集标识仍留在元数据里，不受影响）
    $deployDll = Join-Path $stage $outName
    Copy-Item $stageDll $deployDll -Force
    Copy-Item $deployDll $finalDll -Force
    Write-Host "deployed -> $finalDll (assembly name: $asmName)"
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
