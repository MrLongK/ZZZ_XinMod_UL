$ErrorActionPreference = 'Stop'
$g = 'E:\Steam\steamapps\common\7 Days To Die'
$ul = Join-Path $g 'Mods\UndeadLegacy\Config\vehicles.xml'
$van = Join-Path $g 'Data\Config\vehicles.xml'

$targets = @('vehicleBicycle','vehicleMinibike','vehicleMotorcycle',
             'ulmVehicleBicycle1','ulmVehicleMinibikeOld','ulmVehicleMotorcycle01',
             'ulmVehicleMotorcycle03','ulmVehicleDirtBike01','ulmVehicleGokart01','ulmVehicleQuadBike01')
$props = @('steerAngleMax','steerRate','steerCenteringRate','tiltAngleMax','tiltThreshold',
           'tiltDampening','tiltDampenThreshold','tiltUpForce','upAngleMax','upForce',
           'airDrag_velScale_angVelScale','velocityMax_turbo','motorTorque_turbo')

$reBlockStart = [regex]"<set xpath=""/vehicles/vehicle\[@name='([^']+)'\]"\s*>"
$reAppendStart = [regex]'<vehicle name="([^"]+)"'
$reProp = [regex]'<property name="([^"]+)"\s+value="([^"]*)"'

foreach ($file in @($van, $ul)) {
  Write-Output ('===== ' + (Split-Path $file -Leaf) + ' @ ' + (Split-Path (Split-Path $file -Parent) -Leaf) + ' =====')
  $lines = Get-Content -LiteralPath $file -Encoding UTF8
  # 按块切分：块起点是 set-elements 或 vehicle 开始
  $cur = $null; $buf = New-Object System.Collections.ArrayList; $blocks = @{}
  foreach ($l in $lines) {
    $m = $reBlockStart.Match($l); if (-not $m.Success) { $m = $reAppendStart.Match($l) }
    if ($m.Success) {
      if ($cur) { if (-not $blocks.ContainsKey($cur)) { $blocks[$cur] = ($buf -join "`n") } }
      $cur = $m.Groups[1].Value; $buf.Clear() | Out-Null
      continue
    }
    if ($cur -and ($l -match '</set>' -or $l -match '</vehicle>')) {
      if (-not $blocks.ContainsKey($cur)) { $blocks[$cur] = ($buf -join "`n") }
      $cur = $null; $buf.Clear() | Out-Null
      continue
    }
    if ($cur) { [void]$buf.Add($l) }
  }
  if ($cur) { if (-not $blocks.ContainsKey($cur)) { $blocks[$cur] = ($buf -join "`n") } }

  foreach ($t in $targets) {
    if (-not $blocks.ContainsKey($t)) { Write-Output ("{0,-24} <NOT-DEFINED-IN-THIS-FILE>" -f $t); continue }
    $body = $blocks[$t]
    $have = @()
    foreach ($pm in $reProp.Matches($body)) { $have += $pm.Groups[1].Value }
    $missing = @()
    foreach ($p in $props) { if ($have -notcontains $p) { $missing += $p } }
    $line = '{0,-24} props={1,3}  missing={2}' -f $t, $have.Count, ($(if ($missing.Count) { $missing -join ',' } else { 'none' }))
    Write-Output $line
  }
}
