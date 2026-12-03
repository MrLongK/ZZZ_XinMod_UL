# XinClaimTurret build script (ASCII only: PS 5.1 reads BOM-less scripts as ANSI/GBK)
param([switch]$NoDeploy)

$ErrorActionPreference = 'Stop'

$Game = 'E:\Steam\steamapps\common\7 Days To Die'
$Managed = Join-Path $Game '7DaysToDie_Data\Managed'
$Core = Join-Path $Game 'BepInEx\core'
$Compiler = 'C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe'

$ModRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$Src = Join-Path $PSScriptRoot 'XinClaimTurret.cs'
if (!(Test-Path $Src)) { throw "source not found: $Src" }
if (!(Test-Path $Compiler)) { throw "csc not found: $Compiler" }

if (Get-Process -Name '7DaysToDie' -ErrorAction SilentlyContinue) {
  Write-Host 'WARN: 7DaysToDie.exe is running - deployed DLL takes effect only after restart.'
}

$Stage = Join-Path $ModRoot '_tmp\xin_claim_turret_build'
if (!(Test-Path $Stage)) { New-Item -ItemType Directory -Path $Stage -Force | Out-Null }
$StagedSrc = Join-Path $Stage 'XinClaimTurret.cs'
Copy-Item -LiteralPath $Src -Destination $StagedSrc -Force
$Out = Join-Path $Stage 'XinClaimTurret.dll'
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
& $Compiler $cscArgs 2>&1 | Where-Object { $_ -match 'error|warning CS' } | Select-Object -First 20
if ($LASTEXITCODE -ne 0) { throw "compile failed, exit code $LASTEXITCODE" }
if (!(Test-Path $Out)) { throw "no output dll" }

Write-Host ("BUILD OK: {0} ({1} bytes)" -f $Out, (Get-Item -LiteralPath $Out).Length)
if ($NoDeploy) { Write-Host 'NoDeploy set - skipping deployment.'; exit 0 }

$Targets = @(
  (Join-Path $Game 'BepInEx\plugins\XinClaimTurret.dll'),
  (Join-Path $Game 'Mods\ZZZ_XinMod_UL\plugins\XinClaimTurret.dll')
)
foreach ($t in $Targets) {
  $dir = Split-Path -Parent $t
  if (!(Test-Path $dir)) { Write-Host ("WARN: target dir missing, skipped: " + $dir); continue }
  Copy-Item -LiteralPath $Out -Destination $t -Force
  Write-Host ("DEPLOYED: {0} ({1} bytes) SHA256={2}" -f $t, (Get-Item -LiteralPath $t).Length, (Get-FileHash -LiteralPath $t -Algorithm SHA256).Hash)
}

$a = (Get-FileHash -LiteralPath $Targets[0] -Algorithm SHA256).Hash
$b = (Get-FileHash -LiteralPath $Targets[1] -Algorithm SHA256).Hash
if ($a -eq $b) { Write-Host 'HASH OK: both deployments identical' } else { throw "hash mismatch: $a vs $b" }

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
