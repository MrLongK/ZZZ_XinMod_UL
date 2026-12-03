$ErrorActionPreference = "Stop"
$path = "E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\Localization.txt"
$enc = New-Object System.Text.UTF8Encoding($false)

# 40 个条目：key | english | schinese（用 | 分隔，内容不含 |）
$entries = @(
  "ammoXin9mmShock|9mm Shock Round|9mm 电击弹",
  "ammoXin9mmAcid|9mm Acid Round|9mm 酸蚀弹",
  "ammoXin9mmIncendiary|9mm Incendiary Round|9mm 燃烧弹",
  "ammoXin9mmVelocity|9mm High Velocity Round|9mm 高速弹",
  "ammoXin10mmShock|10mm Shock Round|10mm 电击弹",
  "ammoXin10mmAcid|10mm Acid Round|10mm 酸蚀弹",
  "ammoXin44Shock|.44 Shock Round|.44 电击弹",
  "ammoXin44Acid|.44 Acid Round|.44 酸蚀弹",
  "ammoXin762Shock|7.62mm Shock Round|7.62mm 电击弹",
  "ammoXin762Acid|7.62mm Acid Round|7.62mm 酸蚀弹",
  "ammoXin762Tungsten|7.62mm Tungsten Core Round|7.62mm 钨芯重弹",
  "ammoXin12GaugeShock|12 Gauge Shock Shell|12号 电击弹",
  "ammoXin12GaugeAcid|12 Gauge Acid Shell|12号 酸蚀弹",
  "ammoXin12GaugeSlugIncendiary|12 Gauge Incendiary Slug|12号 独头爆燃弹",
  "ammoXin12GaugeSlugImpulse|12 Gauge Impulse Slug|12号 独头冲量弹",
  "ammoXinBoltShock|Shock Bolt|电击弩箭",
  "ammoXinArrowAcid|Acid Arrow|酸蚀箭",
  "ammoXin9mmSonic|9mm Sonic Round|9mm 声波震荡弹",
  "ammoXin762Purifier|7.62mm Purifier Round|7.62mm 净化弹",
  "ammoXin50CalJudgement|.50 Judgement Round|末日审判复合弹",
  "ammoXin9mmShockDesc|Electric damage over time and stun on hit.|命中施加电击，持续电击伤害并造成短暂硬直。\n电击持续 4 秒，每秒 6 点伤害。\n硬直 2 秒，打断目标行动。",
  "ammoXin9mmAcidDesc|Poison based on target max health.|命中施加酸蚀中毒，按目标血量百分比持续掉血。\n对高血量目标收益最大。\n适合对付重甲与巨型单位。",
  "ammoXin9mmIncendiaryDesc|Ignites the target on hit.|命中点燃目标，造成持续燃烧伤害。\n燃烧持续 16 秒。\n适合对付成群的普通敌人。",
  "ammoXin9mmVelocityDesc|Higher projectile speed and range.|提高弹速与有效射程。\n弹速 +40%，射程 +30%。\n基础伤害略低，适合远距离。",
  "ammoXin10mmShockDesc|Electric DoT and stun on hit.|命中施加电击与硬直。\n电击持续 4 秒，每秒 6 点。\n硬直 2 秒。",
  "ammoXin10mmAcidDesc|Poison based on target max health.|命中施加酸蚀中毒。\n按目标血量百分比持续掉血。\n适合高血量目标。",
  "ammoXin44ShockDesc|Electric DoT and stun on hit.|命中施加电击与硬直。\n电击持续 4 秒，每秒 6 点。\n硬直 2 秒。",
  "ammoXin44AcidDesc|Poison based on target max health.|命中施加酸蚀中毒。\n按目标血量百分比持续掉血。\n适合高血量目标。",
  "ammoXin762ShockDesc|Electric DoT and stun on hit.|命中施加电击与硬直。\n电击持续 4 秒，每秒 6 点。\n硬直 2 秒。",
  "ammoXin762AcidDesc|Poison based on target max health.|命中施加酸蚀中毒。\n按目标血量百分比持续掉血。\n适合高血量目标。",
  "ammoXin762TungstenDesc|Small explosion with knockback. Does not damage blocks.|命中产生小范围爆炸，不破坏方块。\n附带击退与失衡效果。\n适合压制与清场。",
  "ammoXin12GaugeShockDesc|Each pellet applies shock. Multiple hits refresh duration.|8 发弹丸各自独立施加电击。\n密集命中可刷新电击时长。\n适合近距离爆发。",
  "ammoXin12GaugeAcidDesc|Each pellet applies poison. Multiple hits refresh duration.|8 发弹丸各自独立施加酸蚀。\n密集命中可刷新中毒时长。\n适合近距离持续消耗。",
  "ammoXin12GaugeSlugIncendiaryDesc|Ignites and causes a small explosion. Does not damage blocks.|独头命中点燃目标并产生微爆炸。\n不破坏方块。\n适合单体高伤与燃烧控制。",
  "ammoXin12GaugeSlugImpulseDesc|Medium explosion with strong knockback. Does not damage blocks. Range 40.|独头命中产生中范围爆炸与强力击退。\n不破坏方块，射程 40。\n适合把敌人打出掩体。",
  "ammoXinBoltShockDesc|Applies shock and stun on hit.|弩箭命中施加电击与硬直。\n电击持续 4 秒。\n适合无声击晕。",
  "ammoXinArrowAcidDesc|Applies poison on hit.|箭矢命中施加酸蚀中毒。\n按目标血量百分比持续掉血。\n适合持续消耗大型目标。",
  "ammoXin9mmSonicDesc|Large shockwave knockback. Does not damage blocks.|命中产生大范围冲击波，群体击退。\n不破坏方块。\n适合把成群的敌人推开。",
  "ammoXin762PurifierDesc|High damage with enhanced poison. Best vs corrupted and radiated.|高伤弹头配合强化酸蚀。\n对腐化与辐射类高血量目标收益最大。\n适合精英与 Boss。",
  "ammoXin50CalJudgementDesc|Electric and fire DoT plus explosion. Does not damage blocks.|电击与燃烧双重持续伤害叠加爆炸。\n不破坏方块。\n适合对最强敌人的最终手段。"
)

# 拼接 19 列 CSV 行
$sb = New-Object System.Text.StringBuilder
foreach ($e in $entries) {
  $parts = $e -split '\|'
  $key = $parts[0]; $eng = $parts[1]; $sch = $parts[2]
  [void]$sb.AppendLine("$key,items,Item,,,$eng,,,,,,,,,,,,$sch,")
}

# 追加到文件末尾
$content = [System.IO.File]::ReadAllText($path, $enc)
$content = $content.TrimEnd() + "`r`n" + $sb.ToString()
[System.IO.File]::WriteAllText($path, $content, $enc)

Write-Host ("✓ 已追加 " + $entries.Count + " 行到 Localization.txt")
