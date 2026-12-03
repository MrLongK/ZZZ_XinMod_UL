$file = "E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\Localization.txt"
$enc = New-Object System.Text.UTF8Encoding($false)

# key -> 新 schinese 文案（1/2/3 点，用 \n 分行，禁止 ASCII 逗号）
$map = [ordered]@{
  'modGunDoubleTapTriggerDesc'      = '1. 每次扣扳机射出 2 发子弹（间隔约 0.08 秒）、打完即停、松扳机再扣打下一组\n2. 武器操控 +5%、连射扩散 +5%、瞄准散布 +8%\n3. 仅限半自动枪械（手枪、转轮、狙击、半自动霰弹）；依赖 TriggerSemantics.dll 且需关闭 EAC'
  'modGunDragonBreathDesc'          = '1. 射速 +15%\n2. 后座四向 +12%、武器操控 -5%\n3. 仅限霰弹枪、占用枪口槽；点燃效果已移至龙息弹'
  'modGunXinHollowPointChamberDesc' = '1. 连射扩散 -25%\n2. 腰射散布 +6%\n3. 适配带枪管附件槽的枪械与炮塔'
  'modGunXinPolymerStockDesc'       = '1. 手持移速 +15%\n2. 后座四向 +10%、耐久 -20%\n3. 适配带枪托槽的枪械'
  'modGunXinHeavyPrecisionStockDesc'= '1. 瞄准散布 -15%、后座力 -15%\n2. 手持移速 -10%\n3. 适配带枪托槽的枪械'
  'modGunXinShotgunDrumDesc'        = '1. 弹容 +20 发\n2. 换弹时间 +50%\n3. 仅限未装其他弹匣类配件的霰弹枪'
  'modGunXinHeavySlugBarrelDesc'    = '1. 整枪耐久上限 +60%\n2. 腰射散布 +6%\n3. 适配带枪管附件槽的枪械与炮塔'
  'modGunXinExecutionerTriggerDesc' = '1. 腰射散布 -30%、垂直后座 -20%、左右偏摆 -25%、武器操控 +15%\n2. 瞄准散布 +10%、射速 -5%\n3. 命中施加处决标记：目标带标记或燃烧时、血量降至 30% 及以下一击处决（依赖 WeaponQoL.dll 且需关闭 EAC）'
  'modGunXinCompensatorDesc'        = '1. 垂直枪口上跳 -25%\n2. 左右偏摆 +10%、武器操控 -5%\n3. 适配带枪管附件槽的枪械与炮塔'
  'modGunXinAmmoSaverDesc'          = '1. 射击有 20% 概率不消耗弹药\n2. 换弹速度 -10%\n3. 适配弹匣供弹的枪械与炮塔'
  'modGunXinStormMagazineDesc'      = '1. 弹容量 +40%；连发时每发累积 1% 射速、最高 +20%、停火 1.5 秒归零\n2. 换弹速度 -20%、瞄准散布 +8%\n3. 仅限自动武器（冲锋枪、突击步枪、机枪、拉栓狙击）'
  'modGunXinBeltFeederDesc'         = '1. 弹容量 +50 发、射速 +10%\n2. 换弹速度 -30%、瞄准散布 +12%、武器操控 -10%\n3. 仅限弹链供弹的机枪与突击步枪'
  'modGunXinQuickDrawKitDesc'       = '1. 换弹速度 +15%、射速 +12%、腰射散布 -20%、武器操控 +10%\n2. 弹容量 -15%、瞄准散布 +18%\n3. 仅限手枪与转轮'
  'modGunXinBreachBarrelDesc'       = '1. 伤害衰减距离 +25%、弹丸散布 -8%\n2. 最大射程 -10%、射速 -10%、武器操控 -5%\n3. 仅限霰弹枪'
  'modGunXinMarksmanBarrelDesc'     = '1. 伤害衰减距离 +20%、开镜散布 -25%\n2. 腰射散布 +20%、射速 -10%、武器操控 -8%\n3. 仅限步枪与狙击枪'
  'modGunXinSkullScopeDesc'         = '1. 开镜散布 -30%\n2. 腰射散布 +30%、武器操控 -12%\n3. 顶部槽位瞄具、不提供伤害倍率'
  'modGunXinTorsoScopeDesc'         = '1. 开镜散布 -16%、武器操控 +5%\n2. 腰射散布 +15%\n3. 顶部槽位瞄具、不提供伤害倍率'
  'modGunXinLimbScopeDesc'          = '1. 开镜散布 -7%、腰射散布 -5%、武器操控 +10%\n2. 连射散布增长 +8%\n3. 顶部槽位瞄具、不提供伤害倍率'
  'modGunXinRipperGripDesc'         = '1. 垂直后座 -12%、水平后座 -10%、武器操控 +12%、腰射散布 -10%\n2. 瞄准散布 +10%\n3. 握把不改变弹头伤害'
  'modGunXinPiercerModuleDesc'      = '1. 腰射散布 -22%、跑动散布 -15%、走动散布 -12%\n2. 瞄准散布 +5%、武器操控 -3%\n3. 不提供穿甲'
  'ammoXin9mmSkullpiercerDesc'      = '1. 头部伤害 +100%\n2. 躯干、手臂、腿部伤害 -25%\n3. 落点即准星、适合瞄头'
  'ammoXin9mmHeartseekerDesc'       = '1. 躯干与手臂伤害 +60%\n2. 头部伤害 -15%\n3. 无法保证爆头时最稳的一档'
  'ammoXin9mmTendonShredderDesc'    = '1. 腿部伤害 +70%、断肢几率 +0.3\n2. 头部伤害 -20%\n3. 专打腿、把跑尸打成爬尸'
  'ammoXin762mmSkullpiercerDesc'    = '1. 头部伤害 +100%\n2. 躯干、手臂、腿部伤害 -25%\n3. 落点即准星、适合瞄头'
  'ammoXin762mmHeartseekerDesc'     = '1. 躯干与手臂伤害 +60%\n2. 头部伤害 -15%\n3. 命中后扩张、适合打身体'
  'ammoXin762mmTendonShredderDesc'  = '1. 腿部伤害 +70%、断肢几率 +0.3\n2. 头部伤害 -20%\n3. 命中即碎、专打腿'
  'ammoXin12GaugeDragonBreathDesc'  = '1. 每颗命中的弹丸点燃目标、持续燃烧 14 秒（6 颗弹丸、单丸 7 点伤害）\n2. 土质目标伤害 -50%、裸伤害远低于鹿弹\n3. 「命中点燃」现在归位于弹药'
}

$lines = [System.IO.File]::ReadAllLines($file, $enc)
$changed = 0
$newLines = New-Object System.Collections.Generic.List[string]
foreach ($line in $lines) {
  if ($line.Trim() -eq '') { $newLines.Add($line); continue }
  $key = $line.Split(',')[0]
  if ($map.Contains($key)) {
    $parts = $line.Split(',')
    while ($parts.Count -lt 19) { $parts += '' }
    $parts[17] = $map[$key]
    $newLines.Add(($parts -join ','))
    $changed++
  } else {
    $newLines.Add($line)
  }
}
[System.IO.File]::WriteAllLines($file, $newLines, $enc)
Write-Host ("已改写 " + $changed + " 个条目（预期 " + $map.Count + "）")
