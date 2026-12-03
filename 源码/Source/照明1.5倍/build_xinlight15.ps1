# XinLight15 build script - must stay pure ASCII: PS 5.1 decodes BOM-less files as ANSI/GBK.
# The non-ASCII workspace path lives only in the C# sources (copied verbatim).
param([switch]$NoDeploy)

$ErrorActionPreference = 'Stop'

$Game = 'E:\Steam\steamapps\common\7 Days To Die'
$Managed = Join-Path $Game '7DaysToDie_Data\Managed'
$Core = Join-Path $Game 'BepInEx\core'
$Compiler = 'C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe'
$ModRoot = $PSScriptRoot

$SrcDir = Join-Path $PSScriptRoot 'src'
$Sources = @(
  (Join-Path $SrcDir 'Light15Plugin.cs'),
  (Join-Path $SrcDir 'Light15Patches.cs')
)
foreach ($s in $Sources) { if (!(Test-Path $s)) { throw "source not found: $s" } }
if (!(Test-Path $Compiler)) { throw "csc not found: $Compiler" }

if (Get-Process -Name '7DaysToDie' -ErrorAction SilentlyContinue) {
  Write-Host 'WARN: 7DaysToDie.exe is running - deployed DLL takes effect only after restart.'
}

$Stage = Join-Path $PSScriptRoot '_tmp\xin_light15_build'
if (!(Test-Path $Stage)) { New-Item -ItemType Directory -Path $Stage -Force | Out-Null }
foreach ($s in $Sources) { Copy-Item -LiteralPath $s -Destination $Stage -Force }
$Out = Join-Path $Stage 'XinLight15.dll'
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
) + $refArgs + $Sources

Write-Host '--- csc ---'
& $Compiler $cscArgs
if ($LASTEXITCODE -ne 0) { throw "compile failed, exit code $LASTEXITCODE" }
if (!(Test-Path $Out)) { throw "no output dll" }

$size = (Get-Item -LiteralPath $Out).Length
Write-Host ("BUILD OK: {0} ({1} bytes)" -f $Out, $size)
if ($NoDeploy) { Write-Host 'NoDeploy set - skipping deployment.'; exit 0 }

$Targets = @(
  (Join-Path $Game 'BepInEx\plugins\XinLight15.dll'),
  (Join-Path $Game 'Mods\ZZZ_XinMod_UL\plugins\XinLight15.dll')
)
foreach ($t in $Targets) {
  $dir = Split-Path -Parent $t
  if (!(Test-Path $dir)) { Write-Host ("WARN: target dir missing, skipped: " + $dir); continue }
  Copy-Item -LiteralPath $Out -Destination $t -Force
  $h = (Get-FileHash -LiteralPath $t -Algorithm SHA256).Hash
  Write-Host ("DEPLOYED: {0} ({1} bytes) SHA256={2}" -f $t, (Get-Item -LiteralPath $t).Length, $h)
}

$ah = (Get-FileHash -LiteralPath $Targets[0] -Algorithm SHA256).Hash
$bh = (Get-FileHash -LiteralPath $Targets[1] -Algorithm SHA256).Hash
if ($ah -eq $bh) { Write-Host "HASH OK: both deployments identical" } else { Write-Host ("HASH MISMATCH: " + $ah + " vs " + $bh); exit 1 }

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
