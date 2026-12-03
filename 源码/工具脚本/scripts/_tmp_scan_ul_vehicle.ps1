$ErrorActionPreference = 'Stop'
$g = 'E:\Steam\steamapps\common\7 Days To Die'
$f = Join-Path $g 'Mods\UndeadLegacy\Config\vehicles.xml'
$lines = Get-Content -LiteralPath $f -Encoding UTF8
$cur = '?'
$out = New-Object System.Collections.ArrayList
$reSet = [regex]"<set xpath=""/vehicles/vehicle\[@name='([^']+)'\]"""
$reVeh = [regex]'<vehicle name="([^"]+)"'
$reProp = [regex]'name="(steerAngleMax|steerRate|steerCenteringRate|tiltAngleMax|tiltThreshold|tiltDampening|tiltDampenThreshold|tiltUpForce|upAngleMax|upForce|airDrag_velScale_angVelScale)"\s+value="([^"]*)"'
for ($i = 0; $i -lt $lines.Count; $i++) {
  $l = $lines[$i]
  $m = $reSet.Match($l)
  if ($m.Success) { $cur = $m.Groups[1].Value; continue }
  $m = $reVeh.Match($l)
  if ($m.Success) { $cur = $m.Groups[1].Value; continue }
  $m = $reProp.Match($l)
  if ($m.Success) { [void]$out.Add(('{0,-26} {1,-26} {2}' -f $cur, $m.Groups[1].Value, $m.Groups[2].Value)) }
}
Write-Output ('count=' + $out.Count)
$out -join "`r`n"
