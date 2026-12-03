$ErrorActionPreference = 'Stop'
$game    = 'E:\Steam\steamapps\common\7 Days To Die'
$managed = Join-Path $game '7DaysToDie_Data\Managed'
$bepCore = Join-Path $game 'BepInEx\core'
$csc     = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$srcRoot = Join-Path $game 'Mods\ZZZ_XinMod_UL\Source'
$outDir  = Join-Path $game 'Mods\ZZZ_XinMod_UL\plugins'
$ulDll   = Join-Path $game 'Mods\UndeadLegacy\UndeadLegacy.dll'

function Ref([string]$n) { return ('-r:' + (Join-Path $managed $n)) }

$commonRefs = @(
  (Ref 'mscorlib.dll'), (Ref 'netstandard.dll'), (Ref 'System.dll'), (Ref 'System.Core.dll'),
  (Ref 'System.Xml.dll'), (Ref 'Assembly-CSharp.dll'), (Ref 'LogLibrary.dll'),
  (Ref 'UnityEngine.dll'), (Ref 'UnityEngine.CoreModule.dll'),
  ('-r:' + (Join-Path $bepCore 'BepInEx.dll')), ('-r:' + (Join-Path $bepCore '0Harmony.dll'))
)

$nguiRefs = @(
  (Ref 'NGUI.dll'), (Ref 'Assembly-CSharp-firstpass.dll'),
  (Ref 'UnityEngine.IMGUIModule.dll'), (Ref 'UnityEngine.InputLegacyModule.dll'),
  (Ref 'InControl.dll')
)

function Compile([string]$name, [string]$subdir, [string[]]$srcFiles, [string[]]$refs) {
  $srcs = @()
  foreach ($f in $srcFiles) { $srcs += (Join-Path $srcRoot "$subdir\src\$f") }
  $out = Join-Path $outDir "$name.dll"
  Write-Host ("== Compiling $name.dll ...")
  & $csc -target:library -out:$out -nostdlib -noconfig -optimize+ -nologo -codepage:65001 $refs $srcs
  if ($LASTEXITCODE -ne 0) { throw "$name compile failed (exit $LASTEXITCODE)" }
  Write-Host ("  OK: $out (" + (Get-Item $out).Length + " bytes)")
}

# 1. BlockRegen
Compile 'BlockRegen' '建筑自愈' @('BlockRegenConfig.cs','RegenScheduler.cs','Plugin.cs','BlockRegenRuntime.cs','BlockRegenPatches.cs','BlockRegenScanner.cs') $commonRefs

# 2. StackGestures
Compile 'StackGestures' '快捷手势' @('StackGesturesConfig.cs','StackGestureLogic.cs','Plugin.cs','StackGesturesPatches.cs','ScrollBarGate.cs') ($commonRefs + $nguiRefs)

# 3. TurretTuner
Compile 'TurretTuner' '炮台优化' @('TurretTunerConfig.cs','Plugin.cs','Patches.cs','Patches.Targets.cs') $commonRefs

# 4. AutoFuel（额外 MemoryPack + System.Xml.Linq + UndeadLegacy）
Compile 'AutoFuel' '自动续火' @('AutoFuelConfig.cs','AutoFuelForgePatches.cs','AutoFuelLightPatches.cs','AutoFuelLogic.cs','AutoFuelPatches.cs','AutoSupply.cs','FuelSlots.cs','Plugin.cs') ($commonRefs + $nguiRefs + @((Ref 'MemoryPack.dll'), (Ref 'System.Xml.Linq.dll'), ('-r:' + $ulDll)))

Write-Host 'All 4 plugins compiled.'