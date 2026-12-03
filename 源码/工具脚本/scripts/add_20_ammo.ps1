$ErrorActionPreference = "Stop"
$path = "E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\items.xml"
$enc = New-Object System.Text.UTF8Encoding($false)
$content = [System.IO.File]::ReadAllText($path, $enc)

# ============================================================
#  20 new ammo item definitions (elemental / explosive / special)
#  shock  = buffShocked (elec DoT) + buffInjuryStunned00 (stun)
#  acid   = ulmBuffPoisoned (UL poison)
#  burn   = buffBurningMolotov
#  blast  = triggered_effect Explode with block_damage=0
# ============================================================
$newItems = @'

    <!-- ══════════════════════════════════════════════════════════
         20 种元素/特殊弹药（2026-10-24 新增）
         电击=buffShocked(电DoT)+buffInjuryStunned00(硬直)
         酸蚀=ulmBuffPoisoned(UL中毒)  燃烧=buffBurningMolotov
         爆炸=triggered_effect Explode(block_damage=0 不毁方块)
         ══════════════════════════════════════════════════════════ -->

    <!-- #1 9mm 电击弹 -->
    <item name="ammoXin9mmShock">
      <property name="Extends" value="ammo9mmBulletBall"/>
      <property name="CustomIcon" value="ammo9mmBulletBall"/>
      <property name="CustomIconTint" value="FFDD00"/>
      <property name="DisplayType" value="ammoBullet"/>
      <property name="Tags" value="ammo,ammo9mm"/>
      <property name="DescriptionKey" value="ammoXin9mmShockDesc"/>
      <property name="EconomicValue" value="30"/>
      <property name="EconomicBundleSize" value="20"/>
      <property name="TraderStageTemplate" value="ammoTier2"/>
      <effect_group tiered="false">
        <passive_effect name="EntityDamage" operation="base_set" value="30"/>
        <passive_effect name="BlockDamage" operation="base_set" value="5"/>
      </effect_group>
      <effect_group tiered="false">
        <triggered_effect trigger="onSelfDamagedOther" action="AddBuff" target="other" buff="buffShocked"/>
        <triggered_effect trigger="onSelfDamagedOther" action="AddBuff" target="other" buff="buffInjuryStunned00"/>
      </effect_group>
    </item>

    <!-- #2 9mm 酸蚀弹 -->
    <item name="ammoXin9mmAcid">
      <property name="Extends" value="ammo9mmBulletBall"/>
      <property name="CustomIcon" value="ammo9mmBulletBall"/>
      <property name="CustomIconTint" value="33CC33"/>
      <property name="DisplayType" value="ammoBullet"/>
      <property name="Tags" value="ammo,ammo9mm"/>
      <property name="DescriptionKey" value="ammoXin9mmAcidDesc"/>
      <property name="EconomicValue" value="30"/>
      <property name="EconomicBundleSize" value="20"/>
      <property name="TraderStageTemplate" value="ammoTier2"/>
      <effect_group tiered="false">
        <passive_effect name="EntityDamage" operation="base_set" value="28"/>
        <passive_effect name="BlockDamage" operation="base_set" value="5"/>
      </effect_group>
      <effect_group tiered="false">
        <triggered_effect trigger="onSelfDamagedOther" action="AddBuff" target="other" buff="ulmBuffPoisoned"/>
      </effect_group>
    </item>

    <!-- #3 9mm 燃烧弹 -->
    <item name="ammoXin9mmIncendiary">
      <property name="Extends" value="ammo9mmBulletBall"/>
      <property name="CustomIcon" value="ammo9mmBulletBall"/>
      <property name="CustomIconTint" value="FF6600"/>
      <property name="DisplayType" value="ammoBullet"/>
      <property name="Tags" value="ammo,ammo9mm"/>
      <property name="DescriptionKey" value="ammoXin9mmIncendiaryDesc"/>
      <property name="EconomicValue" value="30"/>
      <property name="EconomicBundleSize" value="20"/>
      <property name="TraderStageTemplate" value="ammoTier2"/>
      <effect_group tiered="false">
        <passive_effect name="EntityDamage" operation="base_set" value="32"/>
        <passive_effect name="BlockDamage" operation="base_set" value="5"/>
      </effect_group>
      <effect_group tiered="false">
        <triggered_effect trigger="onSelfDamagedOther" action="AddBuff" target="other" buff="buffBurningMolotov"/>
      </effect_group>
    </item>

    <!-- #4 9mm 高速弹 -->
    <item name="ammoXin9mmVelocity">
      <property name="Extends" value="ammo9mmBulletBall"/>
      <property name="CustomIcon" value="ammo9mmBulletBall"/>
      <property name="CustomIconTint" value="66CCFF"/>
      <property name="DisplayType" value="ammoBullet"/>
      <property name="Tags" value="ammo,ammo9mm"/>
      <property name="DescriptionKey" value="ammoXin9mmVelocityDesc"/>
      <property name="EconomicValue" value="28"/>
      <property name="EconomicBundleSize" value="20"/>
      <property name="TraderStageTemplate" value="ammoTier2"/>
      <effect_group tiered="false">
        <passive_effect name="EntityDamage" operation="base_set" value="26"/>
        <passive_effect name="BlockDamage" operation="base_set" value="5"/>
        <passive_effect name="ProjectileVelocity" operation="perc_add" value="0.4"/>
        <passive_effect name="MaxRange" operation="perc_add" value="0.3"/>
      </effect_group>
    </item>

    <!-- #5 10mm 电击弹 -->
    <item name="ammoXin10mmShock">
      <property name="Extends" value="ulmAmmo10mmRoundST"/>
      <property name="CustomIcon" value="ulmAmmo10mmRoundST"/>
      <property name="CustomIconTint" value="FFDD00"/>
      <property name="DisplayType" value="ammoBullet"/>
      <property name="Tags" value="ammo,ammo10mm"/>
      <property name="DescriptionKey" value="ammoXin10mmShockDesc"/>
      <property name="EconomicValue" value="36"/>
      <property name="EconomicBundleSize" value="20"/>
      <property name="TraderStageTemplate" value="ammoTier2"/>
      <effect_group tiered="false">
        <passive_effect name="EntityDamage" operation="base_set" value="42"/>
        <passive_effect name="BlockDamage" operation="base_set" value="6"/>
      </effect_group>
      <effect_group tiered="false">
        <triggered_effect trigger="onSelfDamagedOther" action="AddBuff" target="other" buff="buffShocked"/>
        <triggered_effect trigger="onSelfDamagedOther" action="AddBuff" target="other" buff="buffInjuryStunned00"/>
      </effect_group>
    </item>

    <!-- #6 10mm 酸蚀弹 -->
    <item name="ammoXin10mmAcid">
      <property name="Extends" value="ulmAmmo10mmRoundST"/>
      <property name="CustomIcon" value="ulmAmmo10mmRoundST"/>
      <property name="CustomIconTint" value="33CC33"/>
      <property name="DisplayType" value="ammoBullet"/>
      <property name="Tags" value="ammo,ammo10mm"/>
      <property name="DescriptionKey" value="ammoXin10mmAcidDesc"/>
      <property name="EconomicValue" value="36"/>
      <property name="EconomicBundleSize" value="20"/>
      <property name="TraderStageTemplate" value="ammoTier2"/>
      <effect_group tiered="false">
        <passive_effect name="EntityDamage" operation="base_set" value="38"/>
        <passive_effect name="BlockDamage" operation="base_set" value="6"/>
      </effect_group>
      <effect_group tiered="false">
        <triggered_effect trigger="onSelfDamagedOther" action="AddBuff" target="other" buff="ulmBuffPoisoned"/>
      </effect_group>
    </item>

    <!-- #7 .44 电击弹 -->
    <item name="ammoXin44Shock">
      <property name="Extends" value="ammo44MagnumBulletBall"/>
      <property name="CustomIcon" value="ammo44MagnumBulletBall"/>
      <property name="CustomIconTint" value="FFDD00"/>
      <property name="DisplayType" value="ammoBullet"/>
      <property name="Tags" value="ammo,ammo44Mag"/>
      <property name="DescriptionKey" value="ammoXin44ShockDesc"/>
      <property name="EconomicValue" value="40"/>
      <property name="EconomicBundleSize" value="20"/>
      <property name="TraderStageTemplate" value="ammoTier2"/>
      <effect_group tiered="false">
        <passive_effect name="EntityDamage" operation="base_set" value="62"/>
        <passive_effect name="BlockDamage" operation="base_set" value="6"/>
      </effect_group>
      <effect_group tiered="false">
        <triggered_effect trigger="onSelfDamagedOther" action="AddBuff" target="other" buff="buffShocked"/>
        <triggered_effect trigger="onSelfDamagedOther" action="AddBuff" target="other" buff="buffInjuryStunned00"/>
      </effect_group>
    </item>

    <!-- #8 .44 酸蚀弹 -->
    <item name="ammoXin44Acid">
      <property name="Extends" value="ammo44MagnumBulletBall"/>
      <property name="CustomIcon" value="ammo44MagnumBulletBall"/>
      <property name="CustomIconTint" value="33CC33"/>
      <property name="DisplayType" value="ammoBullet"/>
      <property name="Tags" value="ammo,ammo44Mag"/>
      <property name="DescriptionKey" value="ammoXin44AcidDesc"/>
      <property name="EconomicValue" value="40"/>
      <property name="EconomicBundleSize" value="20"/>
      <property name="TraderStageTemplate" value="ammoTier2"/>
      <effect_group tiered="false">
        <passive_effect name="EntityDamage" operation="base_set" value="58"/>
        <passive_effect name="BlockDamage" operation="base_set" value="6"/>
      </effect_group>
      <effect_group tiered="false">
        <triggered_effect trigger="onSelfDamagedOther" action="AddBuff" target="other" buff="ulmBuffPoisoned"/>
      </effect_group>
    </item>

    <!-- #9 7.62mm 电击弹 -->
    <item name="ammoXin762Shock">
      <property name="Extends" value="ammo762mmBulletBall"/>
      <property name="CustomIcon" value="ammo762mmBulletBall"/>
      <property name="CustomIconTint" value="FFDD00"/>
      <property name="DisplayType" value="ammoBullet"/>
      <property name="Tags" value="ammo,ammo762mm"/>
      <property name="DescriptionKey" value="ammoXin762ShockDesc"/>
      <property name="EconomicValue" value="34"/>
      <property name="EconomicBundleSize" value="20"/>
      <property name="TraderStageTemplate" value="ammoTier2"/>
      <effect_group tiered="false">
        <passive_effect name="EntityDamage" operation="base_set" value="46"/>
        <passive_effect name="BlockDamage" operation="base_set" value="7"/>
      </effect_group>
      <effect_group tiered="false">
        <triggered_effect trigger="onSelfDamagedOther" action="AddBuff" target="other" buff="buffShocked"/>
        <triggered_effect trigger="onSelfDamagedOther" action="AddBuff" target="other" buff="buffInjuryStunned00"/>
      </effect_group>
    </item>

    <!-- #10 7.62mm 酸蚀弹 -->
    <item name="ammoXin762Acid">
      <property name="Extends" value="ammo762mmBulletBall"/>
      <property name="CustomIcon" value="ammo762mmBulletBall"/>
      <property name="CustomIconTint" value="33CC33"/>
      <property name="DisplayType" value="ammoBullet"/>
      <property name="Tags" value="ammo,ammo762mm"/>
      <property name="DescriptionKey" value="ammoXin762AcidDesc"/>
      <property name="EconomicValue" value="34"/>
      <property name="EconomicBundleSize" value="20"/>
      <property name="TraderStageTemplate" value="ammoTier2"/>
      <effect_group tiered="false">
        <passive_effect name="EntityDamage" operation="base_set" value="42"/>
        <passive_effect name="BlockDamage" operation="base_set" value="7"/>
      </effect_group>
      <effect_group tiered="false">
        <triggered_effect trigger="onSelfDamagedOther" action="AddBuff" target="other" buff="ulmBuffPoisoned"/>
      </effect_group>
    </item>

    <!-- #11 7.62mm 钨芯重弹（小爆炸+击退失衡） -->
    <item name="ammoXin762Tungsten">
      <property name="Extends" value="ammo762mmBulletBall"/>
      <property name="CustomIcon" value="ammo762mmBulletBall"/>
      <property name="CustomIconTint" value="C0C0C0"/>
      <property name="DisplayType" value="ammoBullet"/>
      <property name="Tags" value="ammo,ammo762mm"/>
      <property name="DescriptionKey" value="ammoXin762TungstenDesc"/>
      <property name="EconomicValue" value="42"/>
      <property name="EconomicBundleSize" value="20"/>
      <property name="TraderStageTemplate" value="ammoTier3"/>
      <effect_group tiered="false">
        <passive_effect name="EntityDamage" operation="base_set" value="65"/>
        <passive_effect name="BlockDamage" operation="base_set" value="7"/>
      </effect_group>
      <effect_group tiered="false">
        <triggered_effect trigger="onSelfDamagedOther" action="Explode" blast_power="2" block_damage="0" block_radius="1.2" entity_damage="15" entity_radius="1.2" damage_type="Special"/>
      </effect_group>
    </item>

    <!-- #12 12号 电击弹（每丸独立施电） -->
    <item name="ammoXin12GaugeShock">
      <property name="Extends" value="ammoShotgunShell"/>
      <property name="CustomIcon" value="ammoShotgunShell"/>
      <property name="CustomIconTint" value="FFDD00"/>
      <property name="DisplayType" value="ammoBullet"/>
      <property name="Tags" value="ammo,shotgun,ammoShells"/>
      <property name="DescriptionKey" value="ammoXin12GaugeShockDesc"/>
      <property name="EconomicValue" value="36"/>
      <property name="EconomicBundleSize" value="20"/>
      <property name="TraderStageTemplate" value="ammoTier2"/>
      <effect_group tiered="false">
        <passive_effect name="EntityDamage" operation="base_set" value="10"/>
        <passive_effect name="BlockDamage" operation="base_set" value="4"/>
        <passive_effect name="RoundRayCount" operation="base_set" value="8"/>
      </effect_group>
      <effect_group tiered="false">
        <triggered_effect trigger="onSelfDamagedOther" action="AddBuff" target="other" buff="buffShocked"/>
        <triggered_effect trigger="onSelfDamagedOther" action="AddBuff" target="other" buff="buffInjuryStunned00"/>
      </effect_group>
    </item>

    <!-- #13 12号 酸蚀弹（每丸独立施毒） -->
    <item name="ammoXin12GaugeAcid">
      <property name="Extends" value="ammoShotgunShell"/>
      <property name="CustomIcon" value="ammoShotgunShell"/>
      <property name="CustomIconTint" value="33CC33"/>
      <property name="DisplayType" value="ammoBullet"/>
      <property name="Tags" value="ammo,shotgun,ammoShells"/>
      <property name="DescriptionKey" value="ammoXin12GaugeAcidDesc"/>
      <property name="EconomicValue" value="36"/>
      <property name="EconomicBundleSize" value="20"/>
      <property name="TraderStageTemplate" value="ammoTier2"/>
      <effect_group tiered="false">
        <passive_effect name="EntityDamage" operation="base_set" value="10"/>
        <passive_effect name="BlockDamage" operation="base_set" value="4"/>
        <passive_effect name="RoundRayCount" operation="base_set" value="8"/>
      </effect_group>
      <effect_group tiered="false">
        <triggered_effect trigger="onSelfDamagedOther" action="AddBuff" target="other" buff="ulmBuffPoisoned"/>
      </effect_group>
    </item>

    <!-- #14 12号 独头爆燃弹（燃烧+微爆炸） -->
    <item name="ammoXin12GaugeSlugIncendiary">
      <property name="Extends" value="ammoShotgunSlug"/>
      <property name="CustomIcon" value="ammoShotgunSlug"/>
      <property name="CustomIconTint" value="FF4500"/>
      <property name="DisplayType" value="ammoBullet"/>
      <property name="Tags" value="ammo,shotgun,ammoShells"/>
      <property name="DescriptionKey" value="ammoXin12GaugeSlugIncendiaryDesc"/>
      <property name="EconomicValue" value="44"/>
      <property name="EconomicBundleSize" value="20"/>
      <property name="TraderStageTemplate" value="ammoTier3"/>
      <effect_group tiered="false">
        <passive_effect name="EntityDamage" operation="base_set" value="75"/>
        <passive_effect name="BlockDamage" operation="base_set" value="6"/>
      </effect_group>
      <effect_group tiered="false">
        <triggered_effect trigger="onSelfDamagedOther" action="AddBuff" target="other" buff="buffBurningMolotov"/>
        <triggered_effect trigger="onSelfDamagedOther" action="Explode" blast_power="1" block_damage="0" block_radius="1.0" entity_damage="20" entity_radius="1.0" damage_type="Special"/>
      </effect_group>
    </item>

    <!-- #15 12号 独头冲量弹（中爆炸） -->
    <item name="ammoXin12GaugeSlugImpulse">
      <property name="Extends" value="ammoShotgunSlug"/>
      <property name="CustomIcon" value="ammoShotgunSlug"/>
      <property name="CustomIconTint" value="3366CC"/>
      <property name="DisplayType" value="ammoBullet"/>
      <property name="Tags" value="ammo,shotgun,ammoShells"/>
      <property name="DescriptionKey" value="ammoXin12GaugeSlugImpulseDesc"/>
      <property name="EconomicValue" value="46"/>
      <property name="EconomicBundleSize" value="20"/>
      <property name="TraderStageTemplate" value="ammoTier3"/>
      <effect_group tiered="false">
        <passive_effect name="EntityDamage" operation="base_set" value="80"/>
        <passive_effect name="BlockDamage" operation="base_set" value="6"/>
        <passive_effect name="MaxRange" operation="base_set" value="40"/>
      </effect_group>
      <effect_group tiered="false">
        <triggered_effect trigger="onSelfDamagedOther" action="Explode" blast_power="3" block_damage="0" block_radius="2.5" entity_damage="25" entity_radius="2.5" damage_type="Special"/>
      </effect_group>
    </item>

    <!-- #16 电击弩箭 -->
    <item name="ammoXinBoltShock">
      <property name="Extends" value="ammoCrossbowBoltStone"/>
      <property name="CustomIcon" value="ammoCrossbowBoltStone"/>
      <property name="CustomIconTint" value="FFDD00"/>
      <property name="DisplayType" value="ammoCrossbowBolt"/>
      <property name="Tags" value="ammo,ranged,attAgility,perkArchery,perkPenetrator"/>
      <property name="DescriptionKey" value="ammoXinBoltShockDesc"/>
      <property name="EconomicValue" value="30"/>
      <property name="EconomicBundleSize" value="20"/>
      <property name="TraderStageTemplate" value="ammoTier2"/>
      <effect_group tiered="false">
        <passive_effect name="EntityDamage" operation="base_set" value="36"/>
        <passive_effect name="BlockDamage" operation="base_set" value="5"/>
      </effect_group>
      <effect_group tiered="false">
        <triggered_effect trigger="onSelfDamagedOther" action="AddBuff" target="other" buff="buffShocked"/>
        <triggered_effect trigger="onSelfDamagedOther" action="AddBuff" target="other" buff="buffInjuryStunned00"/>
      </effect_group>
    </item>

    <!-- #17 酸蚀箭 -->
    <item name="ammoXinArrowAcid">
      <property name="Extends" value="ammoArrowStone"/>
      <property name="CustomIcon" value="ammoArrowStone"/>
      <property name="CustomIconTint" value="33CC33"/>
      <property name="DisplayType" value="ammoArrow"/>
      <property name="Tags" value="ammo,ranged,attAgility,perkArchery,perkPenetrator"/>
      <property name="DescriptionKey" value="ammoXinArrowAcidDesc"/>
      <property name="EconomicValue" value="26"/>
      <property name="EconomicBundleSize" value="20"/>
      <property name="TraderStageTemplate" value="ammoTier2"/>
      <effect_group tiered="false">
        <passive_effect name="EntityDamage" operation="base_set" value="26"/>
        <passive_effect name="BlockDamage" operation="base_set" value="4"/>
      </effect_group>
      <effect_group tiered="false">
        <triggered_effect trigger="onSelfDamagedOther" action="AddBuff" target="other" buff="ulmBuffPoisoned"/>
      </effect_group>
    </item>

    <!-- #18 9mm 声波震荡弹（大爆炸群体冲量） -->
    <item name="ammoXin9mmSonic">
      <property name="Extends" value="ammo9mmBulletBall"/>
      <property name="CustomIcon" value="ammo9mmBulletBall"/>
      <property name="CustomIconTint" value="00CCCC"/>
      <property name="DisplayType" value="ammoBullet"/>
      <property name="Tags" value="ammo,ammo9mm"/>
      <property name="DescriptionKey" value="ammoXin9mmSonicDesc"/>
      <property name="EconomicValue" value="40"/>
      <property name="EconomicBundleSize" value="20"/>
      <property name="TraderStageTemplate" value="ammoTier3"/>
      <effect_group tiered="false">
        <passive_effect name="EntityDamage" operation="base_set" value="25"/>
        <passive_effect name="BlockDamage" operation="base_set" value="5"/>
      </effect_group>
      <effect_group tiered="false">
        <triggered_effect trigger="onSelfDamagedOther" action="Explode" blast_power="4" block_damage="0" block_radius="4.0" entity_damage="10" entity_radius="4.0" damage_type="Special"/>
      </effect_group>
    </item>

    <!-- #19 7.62mm 净化弹（高伤+强化酸蚀） -->
    <item name="ammoXin762Purifier">
      <property name="Extends" value="ammo762mmBulletBall"/>
      <property name="CustomIcon" value="ammo762mmBulletBall"/>
      <property name="CustomIconTint" value="FFCC00"/>
      <property name="DisplayType" value="ammoBullet"/>
      <property name="Tags" value="ammo,ammo762mm"/>
      <property name="DescriptionKey" value="ammoXin762PurifierDesc"/>
      <property name="EconomicValue" value="46"/>
      <property name="EconomicBundleSize" value="20"/>
      <property name="TraderStageTemplate" value="ammoTier3"/>
      <effect_group tiered="false">
        <passive_effect name="EntityDamage" operation="base_set" value="75"/>
        <passive_effect name="BlockDamage" operation="base_set" value="7"/>
      </effect_group>
      <effect_group tiered="false">
        <triggered_effect trigger="onSelfDamagedOther" action="AddBuff" target="other" buff="ulmBuffPoisoned"/>
      </effect_group>
    </item>

    <!-- #20 末日审判复合弹（电火双 tick+爆炸） -->
    <item name="ammoXin50CalJudgement">
      <property name="Extends" value="ulmAmmo50CalRoundST"/>
      <property name="CustomIcon" value="ulmAmmo50CalRoundST"/>
      <property name="CustomIconTint" value="9900FF"/>
      <property name="DisplayType" value="ammoBullet"/>
      <property name="Tags" value="ammo,ammo50Cal"/>
      <property name="DescriptionKey" value="ammoXin50CalJudgementDesc"/>
      <property name="EconomicValue" value="80"/>
      <property name="EconomicBundleSize" value="20"/>
      <property name="TraderStageTemplate" value="ammoTier3"/>
      <effect_group tiered="false">
        <passive_effect name="EntityDamage" operation="base_set" value="120"/>
        <passive_effect name="BlockDamage" operation="base_set" value="8"/>
      </effect_group>
      <effect_group tiered="false">
        <triggered_effect trigger="onSelfDamagedOther" action="AddBuff" target="other" buff="buffShocked"/>
        <triggered_effect trigger="onSelfDamagedOther" action="AddBuff" target="other" buff="buffBurningMolotov"/>
        <triggered_effect trigger="onSelfDamagedOther" action="Explode" blast_power="2" block_damage="0" block_radius="1.5" entity_damage="30" entity_radius="1.5" damage_type="Special"/>
      </effect_group>
    </item>

'@

# ============================================================
#  new Magazine_items injection sets
# ============================================================
$newSets = @'

  <!-- ══════════════════════════════════════════════════════════
       20 种新弹药的 Magazine_items 注入（2026-10-24 新增）
       UL 枪口径：10mm=Condor/Falcon/Scrap2、.44=Colt/Bugert38Cal、.50=M82
       ══════════════════════════════════════════════════════════ -->
  <set xpath="/items/item[@name='ulmGunKineticPistolCondor']/property[@class='Action0']/property[@name='Magazine_items']/@value">ulmAmmo10mmRoundST,ulmAmmo10mmRoundHP,ulmAmmo10mmRoundAP,ammoXin10mmShock,ammoXin10mmAcid</set>
  <set xpath="/items/item[@name='ulmGunKineticPistolFalcon']/property[@class='Action0']/property[@name='Magazine_items']/@value">ulmAmmo10mmRoundST,ulmAmmo10mmRoundHP,ulmAmmo10mmRoundAP,ammoXin10mmShock,ammoXin10mmAcid</set>
  <set xpath="/items/item[@name='ulmGunKineticPistolScrap2']/property[@class='Action0']/property[@name='Magazine_items']/@value">ulmAmmo10mmRoundST,ulmAmmo10mmRoundHP,ulmAmmo10mmRoundAP,ammoXin10mmShock,ammoXin10mmAcid</set>
  <set xpath="/items/item[@name='ulmGunKineticPistolColt']/property[@class='Action0']/property[@name='Magazine_items']/@value">ammo44MagnumBulletBall,ammo44MagnumBulletHP,ammo44MagnumBulletAP,ammoXin44Shock,ammoXin44Acid</set>
  <set xpath="/items/item[@name='ulmGunKineticRevolverBugert38Cal']/property[@class='Action0']/property[@name='Magazine_items']/@value">ammo44MagnumBulletBall,ammo44MagnumBulletHP,ammo44MagnumBulletAP,ammoXin44Shock,ammoXin44Acid</set>
  <set xpath="/items/item[@name='ulmGunKineticSniperRifleM82']/property[@class='Action0']/property[@name='Magazine_items']/@value">ulmAmmo50CalRoundST,ulmAmmo50CalRoundHP,ulmAmmo50CalRoundAP,ammoXin50CalJudgement</set>
  <set xpath="/items/item[@name='gunBowT0PrimitiveBow']/property[@class='Action0']/property[@name='Magazine_items']/@value">ammoArrowStone,ammoArrowIron,ammoArrowSteelAP,ammoArrowFlaming,ammoArrowExploding,ammoXinArrowAcid</set>
  <set xpath="/items/item[@name='gunBowT1WoodenBow']/property[@class='Action0']/property[@name='Magazine_items']/@value">ammoArrowStone,ammoArrowIron,ammoArrowSteelAP,ammoArrowFlaming,ammoArrowExploding,ammoXinArrowAcid</set>
  <set xpath="/items/item[@name='gunBowT3CompoundBow']/property[@class='Action0']/property[@name='Magazine_items']/@value">ammoArrowStone,ammoArrowIron,ammoArrowSteelAP,ammoArrowFlaming,ammoArrowExploding,ammoXinArrowAcid</set>
  <set xpath="/items/item[@name='gunBowT1IronCrossbow']/property[@class='Action0']/property[@name='Magazine_items']/@value">ammoCrossbowBoltStone,ammoCrossbowBoltIron,ammoCrossbowBoltSteelAP,ammoCrossbowBoltFlaming,ammoCrossbowBoltExploding,ammoXinBoltShock</set>
  <set xpath="/items/item[@name='gunBowT1DevCrossbow']/property[@class='Action0']/property[@name='Magazine_items']/@value">ammoCrossbowBoltStone,ammoCrossbowBoltIron,ammoCrossbowBoltSteelAP,ammoCrossbowBoltFlaming,ammoCrossbowBoltExploding,ammoXinBoltShock</set>
  <set xpath="/items/item[@name='gunBowT3CompoundCrossbow']/property[@class='Action0']/property[@name='Magazine_items']/@value">ammoCrossbowBoltStone,ammoCrossbowBoltIron,ammoCrossbowBoltSteelAP,ammoCrossbowBoltFlaming,ammoCrossbowBoltExploding,ammoXinBoltShock</set>

'@

# 1) 更新现有 9mm/7.62/12号 set value（追加新弹药）
$content = $content.Replace(
  "ammoXin9mmSkullpiercer,ammoXin9mmHeartseeker,ammoXin9mmTendonShredder",
  "ammoXin9mmSkullpiercer,ammoXin9mmHeartseeker,ammoXin9mmTendonShredder,ammoXin9mmShock,ammoXin9mmAcid,ammoXin9mmIncendiary,ammoXin9mmVelocity,ammoXin9mmSonic"
)
$content = $content.Replace(
  "ammoXin762mmSkullpiercer,ammoXin762mmHeartseeker,ammoXin762mmTendonShredder",
  "ammoXin762mmSkullpiercer,ammoXin762mmHeartseeker,ammoXin762mmTendonShredder,ammoXin762Shock,ammoXin762Acid,ammoXin762Tungsten,ammoXin762Purifier"
)
$content = $content.Replace(
  "ammoShotgunShell,ammoShotgunSlug,ammoShotgunBreachingSlug,ammoXin12GaugeDragonBreath",
  "ammoShotgunShell,ammoShotgunSlug,ammoShotgunBreachingSlug,ammoXin12GaugeDragonBreath,ammoXin12GaugeShock,ammoXin12GaugeAcid,ammoXin12GaugeSlugIncendiary,ammoXin12GaugeSlugImpulse"
)

# 2) 插入 20 个新 item：在龙息弹结束后的第一个 </append> 之前
$anchorItem = "      </effect_group>`r`n    </item>`r`n`r`n  </append>"
$idxItem = $content.IndexOf($anchorItem)
if ($idxItem -lt 0) {
  # 兜底：LF 换行
  $anchorItem = "      </effect_group>`n    </item>`n`n  </append>"
  $idxItem = $content.IndexOf($anchorItem)
}
if ($idxItem -lt 0) { throw "未找到弹药 append 结束锚点" }
$content = $content.Insert($idxItem, $newItems)

# 3) 插入新的 set xpath：在 source: Config 注释之前
$anchorSet = "<!-- ============ source: Config ============ -->"
$idxSet = $content.IndexOf($anchorSet)
if ($idxSet -lt 0) { throw "未找到 source: Config 锚点" }
$content = $content.Insert($idxSet, $newSets)

# 写回（UTF-8 无 BOM）
[System.IO.File]::WriteAllText($path, $content, $enc)

Write-Host "✓ 完成：20 个新弹药 item 已插入，Magazine_items set 已更新/新增"
