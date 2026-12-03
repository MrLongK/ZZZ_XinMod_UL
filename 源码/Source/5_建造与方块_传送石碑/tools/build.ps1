<#
  ULWaystone build script -- 7 Days to Die V2.6 / Undead Legacy 2.7

  Usage:
    powershell -ExecutionPolicy Bypass -File build.ps1
    powershell -ExecutionPolicy Bypass -File build.ps1 -Install

  Steps:
    1. static pre-check of every game API the DLL uses (ildump.exe / Mono.Cecil)
    2. compile src\WaystoneCore.cs + src\WaystoneMod.cs + src\WaystoneGui.cs
    3. compile + run tools\WaystoneTests.cs (offline unit tests, no game assemblies)
    4. -Install: copy the whole mod folder into <game>\Mods

  NOTE: ASCII-only on purpose (Windows PowerShell 5.1 reads a BOM-less .ps1 as
        ANSI). The Chinese folder name lives in install_folder.txt (UTF-8).
#>
param(
    [string]$GameDir = "E:\Steam\steamapps\common\7 Days To Die",
    [switch]$Install,
    [switch]$Deploy,
    [switch]$Standalone,
    [string]$soloFolder = ""
)

$ErrorActionPreference = "Stop"

# 2026-10-31 running guard: 7DTD loads mod DLLs via Assembly.Load(byte[]), so the file is
# NOT locked. Rebuilding while the game runs overwrites the file successfully while the
# running process keeps the old code - a fake deploy that looks like "the fix did nothing".
# Refuse loudly instead of producing that state.
# 2026-11-07: running-game guard removed (game running -> stage .new + watchdog).
$tools = Split-Path -Parent $MyInvocation.MyCommand.Path
$proj = Split-Path -Parent $tools
$core = Join-Path $proj "src\WaystoneCore.cs"
$mod_src = Join-Path $proj "src\WaystoneMod.cs"
$hub_src = Join-Path $proj "src\WaystoneHubApi.cs"
$gui_src = Join-Path $proj "src\WaystoneGui.cs"

$tests = Join-Path $tools "WaystoneTests.cs"
$ildump = Join-Path $tools "ildump.exe"
$nameFile = Join-Path $proj "install_folder.txt"

if (-not (Test-Path $nameFile)) { throw "install_folder.txt not found: $nameFile" }
$modFolderName = [System.IO.File]::ReadAllText($nameFile, [System.Text.Encoding]::UTF8).Trim()
if ([string]::IsNullOrEmpty($modFolderName)) { throw "install_folder.txt is empty" }
$modDir = Join-Path $proj $modFolderName

if ([string]::IsNullOrEmpty($GameDir)) { throw "GameDir is empty" }
if (-not (Test-Path (Join-Path $GameDir "7DaysToDie.exe"))) { throw "Game not found: $GameDir" }
$managed = Join-Path $GameDir "7DaysToDie_Data\Managed"
$csharp = Join-Path $managed "Assembly-CSharp.dll"

Write-Host "Game dir  : $GameDir"
Write-Host "Mod folder: $modDir"

# ---------------------------------------------------------------- pre-check
if (Test-Path $ildump) {
    Write-Host ""
    Write-Host "== static pre-check of the game APIs this mod uses =="
    $checks = @(
        @("Block", "GetActivationText"),
        @("Block", "HasBlockActivationCommands"),
        @("Block", "OnBlockActivated"),
        @("Block", "OnBlockRemoved"),
        @("Block", "Init"),
        @("Block", "GetBlockActivationCommands"),
        @("BlockActivationCommand", ".ctor"),
        @("MinEventActionBase", "Execute"),
        @("MinEventParams", "Self"),
        @("BlockValue", "get_Block"),
        @("BlockValue", "get_isair"),
        @("EntityPlayerLocal", "TeleportToPosition"),
        @("Entity", "world"),
        @("Entity", "position"),
        @("GameIO", "GetSaveGameDir"),
        @("Localization", "Get"),
        @("Audio.Manager", "PlayInsidePlayerHead"),
        @("Vector3i", "x"),
        @("EntityPlayerLocal", "get_playerInput"),
        @("PlayerActionsLocal", "Look"),
        @("PlayerActionsLocal", "Move"),
        @("PlayerActionSet", "set_Enabled", "InControl.dll"),
        @("OneAxisInputControl", "ClearInputState", "InControl.dll"),
        @("TwoAxisInputControl", "ClearInputState", "InControl.dll"),
        @("BlockActivationCommand", "activateTime"),
        @("Block", "IsTerrainDecoration"),
        @("BlockValue", "ToItemValue"),
        @("BlockValue", "Air"),
        @("ItemStack", ".ctor"),
        @("XUiM_PlayerInventory", "AddItem"),
        @("XUiM_PlayerInventory", "DropItem"),
        @("XUi", "PlayerInventory"),
        @("LocalPlayerUI", "GetUIForPlayer"),
        @("LocalPlayerUI", "get_xui"),
        @("WorldBase", "GetBlock"),
        @("WorldBase", "SetBlockRPC"),
        @("Log", "Out", "LogLibrary.dll"),
        @("Log", "Warning", "LogLibrary.dll")
    )
    foreach ($c in $checks) {
        $asm = $csharp
        if ($c.Count -ge 3) { $asm = Join-Path $managed $c[2] }
        $out = & $ildump $asm "sig" $c[0] $c[1] 2>&1 | Out-String
        $ok = ($out -match "METHOD|FIELD")
        Write-Host ("  {0,-46} {1}" -f ($c[0] + "." + $c[1]), ($(if ($ok) { "OK" } else { "MISSING" })))
        if (-not $ok) { throw ("API not found: " + $c[0] + "." + $c[1]) }
    }
}

if (-not $Deploy) {
    Write-Host "Stage-only build: no live DLL will be changed."
}
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) { $csc = "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe" }
if (-not (Test-Path $csc)) { throw "csc.exe (.NET Framework) not found" }

# the DLL runs inside the game's Mono runtime -> -nostdlib + game assemblies
$dllRefs = @(
    (Join-Path $managed "mscorlib.dll"),
    (Join-Path $managed "netstandard.dll"),
    (Join-Path $managed "System.dll"),
    (Join-Path $managed "System.Xml.dll"),
    (Join-Path $managed "System.Core.dll"),
    (Join-Path $managed "Assembly-CSharp.dll"),
    (Join-Path $managed "Assembly-CSharp-firstpass.dll"),
    (Join-Path $managed "UnityEngine.CoreModule.dll"),
    (Join-Path $managed "UnityEngine.IMGUIModule.dll"),
    (Join-Path $managed "UnityEngine.TextRenderingModule.dll"),
    (Join-Path $managed "UnityEngine.InputLegacyModule.dll"),
    (Join-Path $managed "UnityEngine.ImageConversionModule.dll"),
    (Join-Path $managed "System.Xml.Linq.dll"),
    (Join-Path $managed "InControl.dll"),
    # DynamicProperties (Block.Properties) is [MemoryPackable], so touching it at
    # all drags MemoryPack's interfaces into the compile (CS0012 without this).
    (Join-Path $managed "MemoryPack.dll"),
    (Join-Path $managed "LogLibrary.dll")
)
foreach ($r in $dllRefs) { if (-not (Test-Path $r)) { throw "Missing reference: $r" } }

if (-not (Test-Path $modDir)) { New-Item -ItemType Directory -Force -Path $modDir | Out-Null }
$dll = Join-Path $modDir "ULWaystone.dll"
# 编译输出用原名：程序集标识必须保持 ULWaystone；部署到整合包根目录时再复制成编号名
$deployDll = Join-Path $modDir "05-001_ULWaystone.dll"
# -Standalone: the same three sources compiled with -define:STANDALONE, written
# to the standalone mod folder (-soloFolder). That build drops the runtime switches,
# the IModApi init and the hub API and never touches the integrated mod folder
# or the game directory.
if ($Standalone) {
    if ([string]::IsNullOrEmpty($soloFolder)) { throw "soloFolder is empty" }
    if (-not (Test-Path -LiteralPath $soloFolder)) { throw "Standalone folder not found" }
    $dll = Join-Path $soloFolder "ULWaystone.dll"
}
if (Test-Path $dll) { Remove-Item $dll -Force }
$args1 = @("-target:library", "-out:$dll", "-nostdlib", "-noconfig", "-optimize+", "-nologo", "-codepage:65001")
if ($Standalone) { $args1 += "-define:STANDALONE" }
else { $args1 += "-define:HUBUI" }
foreach ($r in $dllRefs) { $args1 += "-r:$r" }
$args1 += $core
$args1 += $mod_src
$args1 += $gui_src
$args1 += $hub_src

Write-Host ""
Write-Host "Compiling ULWaystone.dll (assembly name: ULWaystone) ..."
& $csc @args1
if ($LASTEXITCODE -ne 0) { throw "Compile failed (exit $LASTEXITCODE)" }
# csc 会在本 PowerShell 进程里把刚写出的 $dll 钉住一个 user-mapped section，同一进程
# 再读这个文件就报 "The requested operation cannot be performed on a file with a user-mapped
# section open."（覆盖一个还不存在的目标反而不受影响，Start-Sleep 也无济于事）。所以
# $outDll 每次先删再写、staged .new 的源取 $outDll（上一轮构建的旧副本）。
Write-Host ("Compiled: {0} ({1} bytes)" -f $dll, (Get-Item $dll).Length)
if ($Standalone) {
    $outDll = $dll
    Write-Host ("Standalone product: {0} ({1} bytes)" -f $outDll, (Get-Item $outDll).Length)
}
else {
    $outSuffix = ".new"
    $outDll = $deployDll + $outSuffix
    if (Test-Path $outDll) { Remove-Item $outDll -Force }
    Copy-Item $dll $outDll
}
# ---------------------------------------------------------------- unit tests
# WaystoneCore.cs has no Unity / game dependency, so the tests compile and run on
# the plain desktop .NET Framework (no game assemblies at all).
# produced under the workspace _tmp (global rule: never write into the user profile)
$testDir = Join-Path (Join-Path $proj "_tmp") "waystone_tests"
$testExe = Join-Path $testDir "WaystoneTests.exe"
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $testExe) | Out-Null
if (Test-Path $testExe) { Remove-Item $testExe -Force }
$args2 = @("-target:exe", "-nologo", "-optimize+", "-codepage:65001", "-out:$testExe", "-r:System.Xml.dll")
$args2 += $core
$args2 += $tests
Write-Host ""
Write-Host "Compiling + running offline unit tests ..."
& $csc @args2
if ($LASTEXITCODE -ne 0) { throw "Test compile failed (exit $LASTEXITCODE)" }
& $testExe
$testExit = $LASTEXITCODE
if ($testExit -ne 0) { throw "Unit tests FAILED (exit $testExit)" }
if ($Standalone) {
    Write-Host ("Standalone -> {0} ({1} bytes)" -f $dll, (Get-Item $dll).Length)
    Write-Host "Done."
    return
}
# ---------------------------------------------------------------- stage
# Staging happens only after the unit tests pass: a staged .new from a build
# whose tests failed is exactly the file a later deploy session would pick up.
# 部署用编号名；程序集标识仍为 ULWaystone；staging 先删旧 .new 再复制（$dll 已是本轮 csc 的
# 直接产物，覆盖目标才命中 user-mapped section 锁，删掉再复制即成功）。
$stagedSuffix = ".new"
$stagedName = "05-001_ULWaystone.dll$stagedSuffix"
$integrationMod = $GameDir + "\Mods\ZZZ_XinMod_UL"
$stagedTo = $integrationMod + "\" + $stagedName
# staging 永远只写 .new；绝不写 05-001_ULWaystone.dll 本体（那是游戏当前加载的
# 在线件，替换它等于热替换 DLL，且运行中的游戏会 hold 住该文件）。
# staged .new 的源取 $outDll：$dll 是本轮 csc 刚写出的文件，同一进程内 Copy-Item 读它
# 会命中 user-mapped section 锁；$outDll 是上一段刚从 $dll 刷新出来的 .new。
if (Test-Path $integrationMod) {
    if (Test-Path $stagedTo) { Remove-Item $stagedTo -Force }
    Copy-Item $outDll $stagedTo
}
if ($Standalone) {
    Write-Host ("Standalone -> {0} ({1} bytes)" -f $outDll, (Get-Item $outDll).Length)
}
elseif (Test-Path $outDll) {
    Write-Host ("OK: {0} ({1} bytes)" -f $outDll, (Get-Item $outDll).Length)
    Write-Host ("Staged -> {0} ({1} bytes)" -f $stagedTo, (Get-Item $stagedTo).Length)
}

# ---------------------------------------------------------------- install
if ($Install) {
    $target = Join-Path $GameDir ("Mods\" + $modFolderName)
    if (Test-Path $target) { Remove-Item $target -Recurse -Force }
    Copy-Item $modDir $target -Recurse -Force
    Write-Host ""
    Write-Host "Installed to: $target"
}

Write-Host ""
Write-Host "Done."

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
