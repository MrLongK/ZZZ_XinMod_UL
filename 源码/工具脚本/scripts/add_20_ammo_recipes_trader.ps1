# Add recipes (workbench) + trader stock for 20 new ammo types
# Pure ASCII script - no BOM needed
$ErrorActionPreference = "Stop"
$mod = "E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config"

# ---- 1. Recipe data: name -> (craft_time, ingredients[][name,count]) ----
$recipes = @(
  @{ n="ammoXin9mmShock";              t=2; ing=@(@("resourceBulletTip",1),@("resourceGunPowder",1),@("resourceBulletCasing",1),@("resourceElectricParts",1)) },
  @{ n="ammoXin9mmAcid";               t=2; ing=@(@("resourceBulletTip",1),@("resourceGunPowder",1),@("resourceBulletCasing",1),@("resourceAcid",1)) },
  @{ n="ammoXin9mmIncendiary";         t=2; ing=@(@("resourceBulletTip",1),@("resourceGunPowder",1),@("resourceBulletCasing",1),@("resourceCoal",1)) },
  @{ n="ammoXin9mmVelocity";           t=2; ing=@(@("resourceBulletTip",1),@("resourceGunPowder",2),@("resourceBulletCasing",1),@("resourceSpring",1)) },
  @{ n="ammoXin10mmShock";             t=2; ing=@(@("resourceBulletTip",1),@("resourceGunPowder",1),@("resourceBulletCasing",1),@("resourceElectricParts",1)) },
  @{ n="ammoXin10mmAcid";              t=2; ing=@(@("resourceBulletTip",1),@("resourceGunPowder",1),@("resourceBulletCasing",1),@("resourceAcid",1)) },
  @{ n="ammoXin44Shock";               t=2; ing=@(@("resourceBulletTip",1),@("resourceGunPowder",2),@("resourceBulletCasing",1),@("resourceElectricParts",1)) },
  @{ n="ammoXin44Acid";                t=2; ing=@(@("resourceBulletTip",1),@("resourceGunPowder",2),@("resourceBulletCasing",1),@("resourceAcid",1)) },
  @{ n="ammoXin762Shock";              t=2; ing=@(@("resourceBulletTip",1),@("resourceGunPowder",3),@("resourceBulletCasing",1),@("resourceElectricParts",1)) },
  @{ n="ammoXin762Acid";               t=2; ing=@(@("resourceBulletTip",1),@("resourceGunPowder",3),@("resourceBulletCasing",1),@("resourceAcid",1)) },
  @{ n="ammoXin762Tungsten";           t=3; ing=@(@("resourceBulletTip",2),@("resourceGunPowder",4),@("resourceBulletCasing",1),@("resourceDuctTape",1)) },
  @{ n="ammoXin12GaugeShock";          t=2; ing=@(@("resourceBuckshot",1),@("resourceGunPowder",4),@("resourcePaper",1),@("resourceElectricParts",1)) },
  @{ n="ammoXin12GaugeAcid";           t=2; ing=@(@("resourceBuckshot",1),@("resourceGunPowder",4),@("resourcePaper",1),@("resourceAcid",1)) },
  @{ n="ammoXin12GaugeSlugIncendiary"; t=3; ing=@(@("resourceBuckshot",1),@("resourceGunPowder",4),@("resourcePaper",1),@("resourceCoal",1),@("resourceOilShale",1)) },
  @{ n="ammoXin12GaugeSlugImpulse";    t=3; ing=@(@("resourceBuckshot",1),@("resourceGunPowder",5),@("resourcePaper",1),@("resourceDuctTape",1)) },
  @{ n="ammoXinBoltShock";             t=2; ing=@(@("resourceArrowHeadSteelAP",1),@("resourceElectricParts",1)) },
  @{ n="ammoXinArrowAcid";             t=2; ing=@(@("resourceArrowHeadSteelAP",1),@("resourceAcid",1)) },
  @{ n="ammoXin9mmSonic";              t=3; ing=@(@("resourceBulletTip",1),@("resourceGunPowder",2),@("resourceBulletCasing",1),@("resourceDuctTape",1)) },
  @{ n="ammoXin762Purifier";           t=3; ing=@(@("resourceBulletTip",1),@("resourceGunPowder",3),@("resourceBulletCasing",1),@("resourceAcid",2)) },
  @{ n="ammoXin50CalJudgement";        t=3; ing=@(@("resourceBulletTip",1),@("resourceGunPowder",4),@("resourceBulletCasing",1),@("resourceElectricParts",1),@("resourceCoal",1),@("resourceDuctTape",1)) }
)

# ---- 2. Trader item data: group -> items (name, stage, count, prob) ----
$traderGroups = @(
  @{ g="group9mm"; items=@(
    @("ammoXin9mmShock","ammoT1","40,150",".4"),
    @("ammoXin9mmAcid","ammoT1","40,150",".4"),
    @("ammoXin9mmIncendiary","ammoT1","40,150",".4"),
    @("ammoXin9mmVelocity","ammoT2","40,150",".2"),
    @("ammoXin9mmSonic","ammoT3","30,100",".1")
  )},
  @{ g="group10mm"; items=@(
    @("ammoXin10mmShock","ammoT1","50,200",".4"),
    @("ammoXin10mmAcid","ammoT1","50,200",".4")
  )},
  @{ g="group44Magnum"; items=@(
    @("ammoXin44Shock","ammoT1","15,60",".4"),
    @("ammoXin44Acid","ammoT1","15,60",".4")
  )},
  @{ g="group762mm"; items=@(
    @("ammoXin762Shock","ammoT1","20,100",".4"),
    @("ammoXin762Acid","ammoT1","20,100",".4"),
    @("ammoXin762Tungsten","ammoT2","15,80",".2"),
    @("ammoXin762Purifier","ammoT3","15,80",".1")
  )},
  @{ g="groupShotgunShells"; items=@(
    @("ammoXin12GaugeShock","ammoT1","15,100",".4"),
    @("ammoXin12GaugeAcid","ammoT1","15,100",".4"),
    @("ammoXin12GaugeSlugIncendiary","ammoT2","6,25",".2"),
    @("ammoXin12GaugeSlugImpulse","ammoT3","6,25",".1")
  )},
  @{ g="groupPrimitive"; items=@(
    @("ammoXinBoltShock","ammoT1","20,60",".4"),
    @("ammoXinArrowAcid","ammoT1","20,60",".4")
  )},
  @{ g="group50Cal"; items=@(
    @("ammoXin50CalJudgement","ammoT3","12,48",".1")
  )}
)

# ---- Build recipe XML block ----
$sb = New-Object System.Text.StringBuilder
[void]$sb.AppendLine("`t<append xpath=`"/recipes`">")
foreach ($r in $recipes) {
  [void]$sb.AppendLine("`t`t<recipe name=`"$($r.n)`" count=`"1`" craft_area=`"ulmStationBallistics_1`" craft_time=`"$($r.t)`" craft_exp_gain=`"0`" tags=`"workbenchCrafting`">")
  foreach ($ing in $r.ing) {
    [void]$sb.AppendLine("`t`t`t<ingredient name=`"$($ing[0])`" count=`"$($ing[1])`"/>")
  }
  [void]$sb.AppendLine("`t`t</recipe>")
}
[void]$sb.AppendLine("`t</append>")
$recipeBlock = $sb.ToString()

# ---- Build trader XML blocks ----
$sb2 = New-Object System.Text.StringBuilder
foreach ($grp in $traderGroups) {
  [void]$sb2.AppendLine("`t<append xpath=`"/traders/trader_item_groups/trader_item_group[@name='$($grp.g)']`">")
  foreach ($it in $grp.items) {
    $name = $it[0]; $stage = $it[1]; $cnt = $it[2]; $prob = $it[3]
    [void]$sb2.AppendLine("`t`t<item name=`"$name`" stage=`"$stage`" count=`"$cnt`" prob=`"$prob`"/>")
  }
  [void]$sb2.AppendLine("`t</append>")
}
$traderBlock = $sb2.ToString()

# ---- Inject into recipes.xml (before </configs>) ----
$rp = Join-Path $mod "recipes.xml"
$rc = [System.IO.File]::ReadAllText($rp)
if ($rc -notmatch 'ammoXin9mmShock') {
  $rc = $rc.TrimEnd() + "`r`n" + $recipeBlock + "`r`n</configs>`r`n"
  [System.IO.File]::WriteAllText($rp, $rc, (New-Object System.Text.UTF8Encoding($false)))
  Write-Host "recipes.xml: injected 20 recipes"
} else {
  Write-Host "recipes.xml: ammoXin9mmShock already present, skip"
}

# ---- Inject into traders.xml (before </configs>) ----
$tp = Join-Path $mod "traders.xml"
$tc = [System.IO.File]::ReadAllText($tp)
if ($tc -notmatch 'ammoXin9mmShock') {
  $tc = $tc.TrimEnd() + "`r`n" + $traderBlock + "`r`n</configs>`r`n"
  [System.IO.File]::WriteAllText($tp, $tc, (New-Object System.Text.UTF8Encoding($false)))
  Write-Host "traders.xml: injected 20 trader items"
} else {
  Write-Host "traders.xml: ammoXin9mmShock already present, skip"
}

# ---- Verify ----
$rv = Get-Content $rp -Encoding UTF8
$tv = Get-Content $tp -Encoding UTF8
$recipeCount = ($rv | Select-String '<recipe name="ammoXin' | Measure-Object).Count
$traderCount = ($tv | Select-String '<item name="ammoXin' | Measure-Object).Count
Write-Host ("recipes.xml recipe count (ammoXin): " + $recipeCount)
Write-Host ("traders.xml item count (ammoXin): " + $traderCount)

# XML validity check
try {
  $d1 = New-Object System.Xml.XmlDocument; $d1.Load($rp)
  $d2 = New-Object System.Xml.XmlDocument; $d2.Load($tp)
  Write-Host "XML valid: recipes.xml = $($d1.DocumentElement.Name), traders.xml = $($d2.DocumentElement.Name)"
} catch {
  Write-Host ("XML INVALID: " + $_.Exception.Message)
}
