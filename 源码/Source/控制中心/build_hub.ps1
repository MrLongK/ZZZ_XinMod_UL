# 2026-11-03：旧备份清理改为先收集再删除。
# 原来写成 `... | Remove-Item`，管道无输出时 Remove-Item 收到空 Path，
# 抛 "missing path operand"（-ErrorAction SilentlyContinue 挡不住参数绑定错误），
# 整个构建脚本因此失败。
# 2026-11-03 功能编号重命名：部署文件名带编号前缀，但**程序集标识必须保持原名**
# —— 其它 DLL 用 Type.GetType("<类型>, <程序集名>") 按程序集名反射调用，
# 程序集名一变，跨 DLL 通信会静默失效（找不到类型、无报错）。
# 故：csc 输出用原名，编译完再改名部署；程序集标识留在元数据里不受影响。
$ErrorActionPreference = "Stop"

# Build 02-001_Hub.dll (control center). Keep this script PURE ASCII:
# Windows PowerShell reads a BOM-less .ps1 as ANSI, so any non-ASCII text
# (even inside comments) can corrupt quoting and break the parser.
#
# key constraint: csc interprets command-line paths with the system ANSI code page,
# so Chinese directory names would be mangled. Therefore sources and output are
# staged into an English temp directory, then PowerShell (which handles Unicode
# paths natively) moves the result back into the mod root.

$srcDir    = $PSScriptRoot
$modDir    = "E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
$gameRoot  = "E:\Steam\steamapps\common\7 Days To Die"
$managed   = Join-Path $gameRoot "7DaysToDie_Data\Managed"
$harmony   = Join-Path $gameRoot "Mods\0_TFP_Harmony\0Harmony.dll"
$csc       = "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"
# 2026-11-03：用硬编码 ASCII 临时路径。$env:TEMP 在部分宿主环境下为空串，
# 会让 Join-Path 返回空值，后续文件删除报 "missing path operand"。
# 2026-11-25：暂存目录改回工作区内（生成文件落盘红线）。路径由 $PSScriptRoot 反推，
# 本盘 8.3 短名已禁用，得的是中文长路径；csc 用 Unicode 参数（见下方 BuildSources 调用），
# 中文暂存路径按本轮实测可用。
$workRoot  = Split-Path (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) -Parent
$stageDir  = Join-Path $workRoot "源码\_tmp\hub_build"

$finalDll  = Join-Path $modDir "02-001_Hub.dll"
$stageDll  = Join-Path $stageDir "Hub.dll"

if (-not (Test-Path $csc)) { Write-Host "csc.exe not found: $csc"; exit 1 }

# 1) stage sources into an English temp directory
if (Test-Path $stageDir) { Remove-Item $stageDir -Recurse -Force }
New-Item -ItemType Directory -Path $stageDir -Force | Out-Null

$hub = Join-Path $srcDir "Hub.cs"
if (-not (Test-Path $hub)) { Write-Host "missing $hub"; exit 1 }
Copy-Item $hub (Join-Path $stageDir "Hub.cs") -Force

# v1.8.0: self-drawn UI widget library, compiled into the same assembly
$uiSrc = Join-Path $srcDir "HubUi.cs"
if (-not (Test-Path $uiSrc)) { Write-Host "missing $uiSrc"; exit 1 }
Copy-Item $uiSrc (Join-Path $stageDir "HubUi.cs") -Force
Write-Host "staged HubUi.cs"

# v1.9.0: hotkey registry, shared by the hotkey tab and the ALT+K listener
$keysSrc = Join-Path $srcDir "HubKeys.cs"
if (-not (Test-Path $keysSrc)) { Write-Host "missing $keysSrc"; exit 1 }
Copy-Item $keysSrc (Join-Path $stageDir "HubKeys.cs") -Force
Write-Host "staged HubKeys.cs"

# v2.1.0: external feature-switch registry (other DLLs register their toggles here)
$swSrc = Join-Path $srcDir "HubSwitches.cs"
if (-not (Test-Path $swSrc)) { Write-Host "missing $swSrc"; exit 1 }
Copy-Item $swSrc (Join-Path $stageDir "HubSwitches.cs") -Force
Write-Host "staged HubSwitches.cs"

# v2.10.0 (2026-11-15): modal-ui registry + ingameMenu guard (ESC closes the panel only)
$modalSrc = Join-Path $srcDir "ModalUiRegistry.cs"
if (-not (Test-Path $modalSrc)) { Write-Host "missing $modalSrc"; exit 1 }
Copy-Item $modalSrc (Join-Path $stageDir "ModalUiRegistry.cs") -Force
Write-Host "staged ModalUiRegistry.cs"

# v2.3.0: reflection bridge to XinStorageNet.StorageNetApi (storage network tab)
$snSrc = Join-Path $srcDir "HubStorageNet.cs"
if (-not (Test-Path $snSrc)) { Write-Host "missing $snSrc"; exit 1 }
Copy-Item $snSrc (Join-Path $stageDir "HubStorageNet.cs") -Force
Write-Host "staged HubStorageNet.cs"

# perf tab (former ULPerfTuner) pure-logic sources: same assembly
$perfDir  = Join-Path $srcDir "perf"
$perfSrcs = @()
if (Test-Path $perfDir) {
    foreach ($pc in Get-ChildItem $perfDir -Filter *.cs) {
        Copy-Item $pc.FullName (Join-Path $stageDir $pc.Name) -Force
        $perfSrcs += (Join-Path $stageDir $pc.Name)
    }
}
Write-Host ("perf sources: " + $perfSrcs.Count)

# v2.9.5: audio tab pure-logic sources (9_audio_mix.cfg read-modify-write + subclass tables): same assembly
$audioDir  = Join-Path $srcDir "audio"
$audioSrcs = @()
if (Test-Path $audioDir) {
    foreach ($ac in Get-ChildItem $audioDir -Filter *.cs) {
        Copy-Item $ac.FullName (Join-Path $stageDir $ac.Name) -Force
        $audioSrcs += (Join-Path $stageDir $ac.Name)
    }
}
Write-Host ("audio sources: " + $audioSrcs.Count)

# v2.9.6: HubApi public entry + tab bridge (reflection layer for the two module providers)
$apiDir  = Join-Path $srcDir "hubapi"
$apiSrcs = @()
if (Test-Path $apiDir) {
    foreach ($ac in Get-ChildItem $apiDir -Filter *.cs) {
        Copy-Item $ac.FullName (Join-Path $stageDir $ac.Name) -Force
        $apiSrcs += (Join-Path $stageDir $ac.Name)
    }
}
Write-Host ("api sources: " + $apiSrcs.Count)

# v2.9.7: tab icons (program-generated alpha textures)
$uiDir  = Join-Path $srcDir "ui"
$uiSrcs = @()
if (Test-Path $uiDir) {
    foreach ($uc in Get-ChildItem $uiDir -Filter *.cs) {
        Copy-Item $uc.FullName (Join-Path $stageDir $uc.Name) -Force
        $uiSrcs += (Join-Path $stageDir $uc.Name)
    }
}
Write-Host ("ui sources: " + $uiSrcs.Count)

# already-built DLLs of other features in the same pack: reference them as assemblies.
# NEVER compile their sources in here, otherwise the same Harmony patches get registered
# twice (cleanup runs twice, duplicated log lines, particles played twice).
$deps = @(
    (Join-Path $modDir "02-004_CorpseCleanup.dll"),
    (Join-Path $modDir "02-005_EntityLod.dll")
)
$depRefs = @()
foreach ($d in $deps) {
    if (Test-Path $d) {
        $t = Join-Path $stageDir ([System.IO.Path]::GetFileName($d))
        Copy-Item $d $t -Force
        $depRefs += $t
    } else {
        Write-Host "warning: missing dependency assembly $d"
    }
}

# 2) back up the previous build into _backup (keep the newest 5)
if (Test-Path $finalDll) {
    $stamp = Get-Date -Format "yyyyMMdd_HHmmss"
    $bakDir = Join-Path $modDir "_backup"
    if (-not (Test-Path $bakDir)) { New-Item -ItemType Directory -Path $bakDir -Force | Out-Null }
    Copy-Item $finalDll (Join-Path $bakDir ((Split-Path -Leaf $finalDll) + ".bak_$stamp")) -Force
    # keep the newest 5 backups, prune the older ones. Names sort chronologically, so a
    # descending name sort puts the newest first and -Skip 5 leaves exactly the older tail.
    # No -Recurse: _backup\dll\ is a subdir holding rollback copies that must survive.
    $oldBackups = Get-ChildItem $bakDir -Filter "*.bak_*" -ErrorAction SilentlyContinue |
        Sort-Object -Property Name -Descending | Select-Object -Skip 5
    if ($oldBackups) {
        foreach ($bak in $oldBackups) {
            Write-Host "prune: $($bak.Name)"
            Remove-Item $bak.FullName -Force -ErrorAction SilentlyContinue
        }
    }
}

# 3) compile (all paths ASCII)
$refs = @(
    "$managed\mscorlib.dll",
    "$managed\netstandard.dll",
    "$managed\System.dll",
    "$managed\System.Core.dll",
    "$managed\UnityEngine.dll",
    "$managed\UnityEngine.CoreModule.dll",
    "$managed\UnityEngine.IMGUIModule.dll",
    "$managed\UnityEngine.AnimationModule.dll",
    "$managed\UnityEngine.TextRenderingModule.dll",
    "$managed\UnityEngine.TerrainModule.dll",
    "$managed\UnityEngine.InputLegacyModule.dll",
    "$managed\Assembly-CSharp.dll",
    "$managed\LogLibrary.dll",
    $harmony
)

$a = New-Object System.Collections.Generic.List[string]
$a.Add("/noconfig"); $a.Add("/nostdlib"); $a.Add("/nologo")
$a.Add("/target:library"); $a.Add("/langversion:latest"); $a.Add("/out:$stageDll")
# Chinese sources must be read as UTF-8: without a BOM csc defaults to the system
# ANSI code page, which produces mojibake or CS1009/CS1010.
$a.Add("/codepage:65001")
foreach ($r in $refs) { if (Test-Path $r) { $a.Add("/reference:$r") } }
$a.Add((Join-Path $stageDir "Hub.cs"))
$a.Add((Join-Path $stageDir "HubUi.cs"))
$a.Add((Join-Path $stageDir "HubKeys.cs"))
$a.Add((Join-Path $stageDir "HubSwitches.cs"))
$a.Add((Join-Path $stageDir "HubStorageNet.cs"))
$a.Add((Join-Path $stageDir "ModalUiRegistry.cs"))
foreach ($ps in $perfSrcs) { $a.Add($ps) }
foreach ($as in $audioSrcs) { $a.Add($as) }
foreach ($as in $apiSrcs) { $a.Add($as) }
foreach ($as in $uiSrcs) { $a.Add($as) }
foreach ($d in $depRefs) { $a.Add("/reference:$d") }

& $csc $a.ToArray()
if ($LASTEXITCODE -ne 0) { Write-Host "compile failed, exit code $LASTEXITCODE"; exit 1 }

# 4) move into the mod root (if the game is running, emit 02-001_Hub.dll.new and let the
# autodeploy watchdog swap it after exit; overwriting a locked DLL would fail)
if (Get-Process 7DaysToDie -ErrorAction SilentlyContinue) {
    # 部署用编号名；程序集标识保持 Hub（写在元数据里，不受磁盘改名影响）
    $numberedDll = Join-Path $stageDir "02-001_Hub.dll"
    Copy-Item $stageDll $numberedDll -Force
    Copy-Item $numberedDll ($finalDll + ".new") -Force
    Write-Host "build ok (game running, staged) -> $finalDll.new"
    Write-Host "manual: after the game exits, rename 02-001_Hub.dll.new to 02-001_Hub.dll (overwrite the live file)"
} else {
    $numberedDll = Join-Path $stageDir "02-001_Hub.dll"
    Copy-Item $stageDll $numberedDll -Force
    # 未获部署许可时只留 .new 与工作区副本，绝不覆盖线上 dll
    Copy-Item $numberedDll ($finalDll + ".new") -Force
    Write-Host "build ok (staged only, no deploy) -> $finalDll.new"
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
