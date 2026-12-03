$ErrorActionPreference = 'Stop'
$g = 'E:\Steam\steamapps\common\7 Days To Die'
$ul = Join-Path $g 'Mods\UndeadLegacy\Config\vehicles.xml'
$van = Join-Path $g 'Data\Config\vehicles.xml'

$q = [char]39
$rb = [char]93

$targets = @('vehicleBicycle','vehicleMinibike','vehicleMotorcycle',
             'ulmVehicleBicycle1','ulmVehicleMinibikeOld','ulmVehicleMotorcycle01',
             'ulmVehicleMotorcycle03','ulmVehicleDirtBike01','ulmVehicleGokart01','ulmVehicleQuadBike01')
$props = @('steerAngleMax','steerRate','steerCenteringRate','tiltAngleMax','tiltThreshold',
           'tiltDampening','tiltDampenThreshold','tiltUpForce','upAngleMax','upForce',
           'airDrag_velScale_angVelScale','velocityMax_turbo','motorTorque_turbo')

function Get-NameFromXpath([string]$xpath) {
  $i = $xpath.IndexOf([string]$q)
  if ($i -lt 0) { return $null }
  $rest = $xpath.Substring($i + 1)
  $j = $rest.IndexOf([string]$q)
  if ($j -lt 0) { return $null }
  return $rest.Substring(0, $j)
}

# 收集 UL 补丁文件中每台载具被哪些 patch 节点操作过，以及全量替换块里的属性
[xml]$ulx = Get-Content -LiteralPath $ul -Encoding UTF8
$byName = @{}
foreach ($node in $ulx.Subquake.ChildNodes) {
  if ($node.NodeType -ne 'Element') { continue }
  $tag = $node.LocalName
  $names = @()
  $xp = $node.GetAttribute('xpath')
  if ($xp) { $n = Get-NameFromXpath $xp; if ($n) { $names += $n } }
  if ($tag -eq 'append') {
    foreach ($v in $node.ChildNodes) { if ($v.NodeType -eq 'Element' -and $v.LocalName -eq 'vehicle') { $names += $v.GetAttribute('name') } }
  } elseif ($tag -eq 'vehicle') { $names += $node.GetAttribute('name') }
  foreach ($n in $names) {
    if (-not $byName.ContainsKey($n)) { $byName[$n] = New-Object System.Collections.ArrayList }
    $rec = [pscustomobject]@{ tag = $tag; xpath = $xp; node = $node }
    [void]$byName[$n].Add($rec)
  }
}

Write-Output '=== UL patch ops per target vehicle ==='
foreach ($t in $targets) {
  if (-not $byName.ContainsKey($t)) { Write-Output ("{0,-24} NOT-TOUCHED-BY-UL" -f $t); continue }
  $ops = ($byName[$t] | ForEach-Object { $_.tag }) -join ','
  $hasFullReplace = @($byName[$t] | Where-Object { $_.tag -eq 'set' -and -not $_.node.GetAttribute('attribute') }).Count -gt 0
  Write-Output ("{0,-24} ops=[{1}] fullReplaceSet={2}" -f $t, $ops, $hasFullReplace)
}

Write-Output ''
Write-Output '=== property presence in UL definition/blocks ==='
foreach ($t in $targets) {
  if (-not $byName.ContainsKey($t)) { continue }
  $present = @{}
  foreach ($rec in $byName[$t]) {
    foreach ($p in $rec.node.SelectNodes('.//property')) {
      $pn = $p.GetAttribute('name'); if ($pn) { $present[$pn] = $p.GetAttribute('value') }
    }
  }
  $missing = @(); foreach ($p in $props) { if (-not $present.ContainsKey($p)) { $missing += $p } }
  $vals = @()
  foreach ($p in @('steerRate','steerAngleMax','tiltAngleMax','tiltThreshold','tiltDampening','tiltDampenThreshold','tiltUpForce')) {
    $v = if ($present.ContainsKey($p)) { $present[$p] } else { '<absent>' }
    $vals += ($p + '=' + $v)
  }
  Write-Output ("{0,-24} {{{1}}}" -f $t, ($vals -join '  '))
  if ($missing.Count) { Write-Output ("{0,-24} MISSING: {1}" -f '', ($missing -join ',')) }
}

Write-Output ''
Write-Output '=== vanilla definition ==='
[xml]$vx = Get-Content -LiteralPath $van -Encoding UTF8
foreach ($v in $vx.vehicles.vehicle) { Write-Output ("{0,-24} alt={1}" -f $v.GetAttribute('name'), $v.GetAttribute('alt')) }
