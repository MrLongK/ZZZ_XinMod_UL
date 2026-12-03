$ErrorActionPreference = 'Stop'
$g = 'E:\Steam\steamapps\common\7 Days To Die'
$van = Join-Path $g 'Data\Config\vehicles.xml'
$ul  = Join-Path $g 'Mods\UndeadLegacy\Config\vehicles.xml'
$mod = Join-Path $g 'Mods\ZZZ_载具优化_UL\Config\vehicles.xml'
$mi  = Join-Path $g 'Mods\ZZZ_载具优化_UL\ModInfo.xml'

$q = [char]39
$rb = [char]93

Write-Output '=== 1. XML 是否合法 ==='
foreach ($f in @($van, $ul, $mod, $mi)) {
  try { [xml]$null = Get-Content -LiteralPath $f -Encoding UTF8; Write-Output ("OK   " + $f) }
  catch { Write-Output ("FAIL " + $f + " :: " + $_.Exception.Message) }
}

Write-Output ''
Write-Output '=== 2. 注释里是否出现连续 -- （P29 红线） ==='
$raw = Get-Content -LiteralPath $mod -Raw -Encoding UTF8
$reComment = New-Object System.Text.RegularExpressions.Regex('<!--(.*?)-->', [System.Text.RegularExpressions.RegexOptions]::Singleline)
$bad = 0
foreach ($m in $reComment.Matches($raw)) {
  if ($m.Groups[1].Value.Contains('--')) { $bad++; Write-Output ('  BAD: ' + $m.Groups[1].Value.Trim()) }
}
Write-Output ("  注释块数=" + $reComment.Matches($raw).Count + "  含连续--的=" + $bad)

Write-Output ''
Write-Output '=== 3. 建立"有效定义"属性表（原版块 / UL 替换块 / UL 追加块） ==='
[xml]$vx = Get-Content -LiteralPath $van -Encoding UTF8
$eff = @{}
foreach ($v in $vx.vehicles.vehicle) {
  $n = $v.GetAttribute('name'); $eff[$n] = @{}
  foreach ($p in $v.SelectNodes('./property')) { $pn = $p.GetAttribute('name'); if ($pn) { $eff[$n][$pn] = $p.GetAttribute('value') } }
}
[xml]$ux = Get-Content -LiteralPath $ul -Encoding UTF8
foreach ($node in $ux.Subquake.ChildNodes) {
  if ($node.NodeType -ne 'Element') { continue }
  $tag = $node.LocalName
  $names = @()
  $xp = $node.GetAttribute('xpath')
  if ($xp) {
    $i = $xp.IndexOf([string]$q)
    if ($i -ge 0) { $rest = $xp.Substring($i + 1); $j = $rest.IndexOf([string]$q); if ($j -gt 0) { $names += $rest.Substring(0, $j) } }
  }
  if ($tag -eq 'append') { foreach ($v in $node.ChildNodes) { if ($v.NodeType -eq 'Element' -and $v.LocalName -eq 'vehicle') { $names += $v.GetAttribute('name') } } }
  foreach ($n in $names) {
    if ($tag -eq 'set') { $eff[$n] = @{} }   # 整节点替换 → 先清空
    if (-not $eff.ContainsKey($n)) { $eff[$n] = @{} }
    if ($tag -eq 'setattribute') { continue }
    foreach ($p in $node.SelectNodes('.//property')) {
      $pn = $p.GetAttribute('name')
      if ($pn -and -not $eff[$n].ContainsKey($pn)) { $eff[$n][$pn] = $p.GetAttribute('value') }
    }
  }
}

Write-Output ''
Write-Output '=== 4. 逐条核对模组补丁的 xpath 能否命中（含"补丁后最终值"） ==='
[xml]$mx = Get-Content -LiteralPath $mod -Encoding UTF8
$total = 0; $miss = 0; $changed = @{}
foreach ($sa in $mx.configs.setattribute) {
  $target = $sa.GetAttribute('xpath')
  $newVal = $sa.InnerText.Trim()
  $total++
  $mi2 = [regex]::Match($target, "/vehicle\[@name='([^']+)'\]/property\[@name='([^']+)'\]")
  if (-not $mi2.Success) { Write-Output ('  UNPARSED: ' + $target); $miss++; continue }
  $vn = $mi2.Groups[1].Value; $pn = $mi2.Groups[2].Value
  if (-not $eff.ContainsKey($vn)) { Write-Output ("  NO-VEHICLE {0,-24} {1} -> {2}" -f $vn, $pn, $newVal); $miss++; continue }
  if (-not $eff[$vn].ContainsKey($pn)) { Write-Output ("  NO-PROP    {0,-24} {1} -> {2}" -f $vn, $pn, $newVal); $miss++; continue }
  $old = $eff[$vn][$pn]
  if ($old -ne $newVal) { $changed["$vn/$pn"] = "$old -> $newVal" }
}
Write-Output ("  补丁总数=" + $total + "  失配=" + $miss)
Write-Output ''
Write-Output '=== 5. 本次新增的防摇摆改动（生效前后对照） ==='
$keys = @('tiltDampenThreshold','tiltDampening','tiltThreshold','tiltUpForce')
foreach ($k in ($changed.Keys | Sort-Object)) { if ($k -match 'tilt') { Write-Output ("  {0,-52} {1}" -f $k, $changed[$k]) } }
