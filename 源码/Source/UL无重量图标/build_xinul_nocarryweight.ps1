# XinULNoCarryWeightIcon build script (ASCII only on purpose: PS 5.1 reads BOM-less files as ANSI/GBK)
param([switch]$NoDeploy)

$ErrorActionPreference = 'Stop'

$Game = 'E:\Steam\steamapps\common\7 Days To Die'
$Managed = Join-Path $Game '7DaysToDie_Data\Managed'
$Core = Join-Path $Game 'BepInEx\core'
$Compiler = 'C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe'

$ModRoot = 'D:\我的资料\Agent工作区\七日杀MOD制作工作区'
$Src = Join-Path $PSScriptRoot 'ULNoCarryWeightIcon.cs'
if (!(Test-Path $Src)) { throw "source not found: $Src" }
if (!(Test-Path $Compiler)) { throw "csc not found: $Compiler" }

if (Get-Process -Name '7DaysToDie' -ErrorAction SilentlyContinue) {
  Write-Host 'WARN: 7DaysToDie.exe is running - deployed DLL takes effect only after restart.'
}

# Stage under the mod workspace, never in %TEMP% or outside the workspace.
# ASCII path is required because csc resolves ANSI paths poorly.
$Stage = Join-Path $ModRoot '_tmp\xin_ul_nocarryweight_build'
if (!(Test-Path $Stage)) { New-Item -ItemType Directory -Path $Stage -Force | Out-Null }
$StagedSrc = Join-Path $Stage 'ULNoCarryWeightIcon.cs'
Copy-Item -LiteralPath $Src -Destination $StagedSrc -Force
$Out = Join-Path $Stage 'XinULNoCarryWeightIcon.dll'
if (Test-Path $Out) { Remove-Item -LiteralPath $Out -Force }

$refs = @(
  (Join-Path $Managed 'netstandard.dll'),
  (Join-Path $Managed 'UnityEngine.dll'),
  (Join-Path $Managed 'UnityEngine.CoreModule.dll'),
  (Join-Path $Managed 'Assembly-CSharp.dll'),
  (Join-Path $Managed 'LogLibrary.dll'),
  (Join-Path $Core 'BepInEx.dll'),
  (Join-Path $Core '0Harmony.dll')
)
$refArgs = @()
foreach ($r in $refs) {
  if (!(Test-Path $r)) { throw "missing reference: $r" }
  $refArgs += ('-r:' + $r)
}

$cscArgs = @(
  '-target:library',
  ('-out:' + $Out),
  '-langversion:latest',
  '-optimize+',
  '-codepage:65001',
  '-preferreduilang:en-US',
  '-nowarn:0618,0169,0649,0414,0162,0219'
) + $refArgs + @($StagedSrc)

Write-Host '--- csc ---'
Write-Host ($Compiler + ' ' + ($cscArgs -join ' '))
& $Compiler $cscArgs
if ($LASTEXITCODE -ne 0) { throw "compile failed, exit code $LASTEXITCODE" }
if (!(Test-Path $Out)) { throw "no output dll" }

$size = (Get-Item -LiteralPath $Out).Length
Write-Host ("BUILD OK: {0} ({1} bytes)" -f $Out, $size)
if ($NoDeploy) { Write-Host 'NoDeploy set - skipping deployment.'; exit 0 }

# Real deployment targets: game BepInEx/plugins and UL mod plugins (no workspace mirror).
# A missing target dir is reported and skipped so the script still exits 0.
$Targets = @(
  (Join-Path $Game 'BepInEx\plugins\XinULNoCarryWeightIcon.dll'),
  (Join-Path $Game 'Mods\ZZZ_XinMod_UL\plugins\XinULNoCarryWeightIcon.dll')
)
foreach ($t in $Targets) {
  $dir = Split-Path -Parent $t
  if (!(Test-Path $dir)) { Write-Host ("WARN: target dir missing, skipped: " + $dir); continue }
  Copy-Item -LiteralPath $Out -Destination $t -Force
  $h = (Get-FileHash -LiteralPath $t -Algorithm SHA256).Hash
  Write-Host ("DEPLOYED: {0} ({1} bytes) SHA256={2}" -f $t, (Get-Item -LiteralPath $t).Length, $h)
}

$a = (Get-FileHash -LiteralPath $Targets[0] -Algorithm SHA256).Hash
$b = (Get-FileHash -LiteralPath $Targets[1] -Algorithm SHA256).Hash
if ($a -ne $b) { throw "deployed copies differ: $a vs $b" }
Write-Host "BOTH COPIES IDENTICAL: $a"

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
