$ErrorActionPreference = 'Stop'
$p = 'E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml'
$t = [System.IO.File]::ReadAllText($p, [System.Text.Encoding]::UTF8)

$block = @'

			<!-- Reuse vanilla silencer assets: same-looking mod calls vanilla sound + prefab model node -->
			<item_property_overrides name="*">
				<property name="Sound_start" value="pistol_s_fire"/>
				<property name="Sound_end" value=""/>
				<property name="Sound_loop" value="pistol_s_fire"/>
			</item_property_overrides>
			<item_property_overrides name="gunHandgunT0PipePistol">
				<property name="Sound_start" value="pistol_s_fire"/>
				<property name="Sound_loop" value="pistol_s_fire"/>
			</item_property_overrides>
			<item_property_overrides name="gunHandgunT1Pistol">
				<property name="Sound_start" value="pistol_s_fire"/>
				<property name="BarrelOffset" value="0,-.006,.127"/>
				<property name="BarrelScale" value="1,1,1"/>
			</item_property_overrides>
			<item_property_overrides name="gunHandgunT3SMG5">
				<property name="Sound_start" value="smg_s_fire"/>
				<property name="Sound_end" value="silencefiller"/>
				<property name="Sound_loop" value="smg_s_fire"/>
				<property name="BarrelOffset" value="0,0,0"/>
				<property name="BarrelScale" value="1,1,1"/>
			</item_property_overrides>
			<item_property_overrides name="gunHandgunT2Magnum44">
				<property name="Sound_start" value="44magnum_s_fire"/>
				<property name="BarrelOffset" value="0,.028,.165"/>
				<property name="BarrelScale" value="1,1,1"/>
			</item_property_overrides>
			<item_property_overrides name="gunHandgunT3DesertVulture">
				<property name="Sound_start" value="desertvulture_s_fire"/>
				<property name="Sound_loop" value="desertvulture_s_fire"/>
				<property name="BarrelOffset" value="0,0,0"/>
				<property name="BarrelScale" value="1,1,1"/>
			</item_property_overrides>
			<item_property_overrides name="gunShotgunT1DoubleBarrel">
				<property name="Sound_start" value="pump_shotgun_s_fire"/>
			</item_property_overrides>
			<item_property_overrides name="gunShotgunT2PumpShotgun">
				<property name="Sound_start" value="pump_shotgun_s_fire"/>
				<property name="BarrelOffset" value="0,-.0322,.4516"/>
				<property name="BarrelScale" value="1.1,1.1,1.5"/>
			</item_property_overrides>
			<item_property_overrides name="gunShotgunT3AutoShotgun">
				<property name="Sound_start" value="pump_shotgun_s_fire"/>
				<property name="Sound_loop" value="pump_shotgun_s_fire"/>
				<property name="BarrelOffset" value="0,-.0322,.4516"/>
				<property name="BarrelScale" value="1.1,1.1,1.5"/>
			</item_property_overrides>
			<item_property_overrides name="gunRifleT1HuntingRifle">
				<property name="Sound_start" value="hunting_rifle_s_fire"/>
				<property name="BarrelOffset" value="0,-.009,.551"/>
				<property name="BarrelScale" value="1,1,1"/>
			</item_property_overrides>
			<item_property_overrides name="gunRifleT2LeverActionRifle">
				<property name="Sound_start" value="sniperrifle_s_fire"/>
				<property name="Sound_loop" value="sniperrifle_s_fire"/>
				<property name="BarrelOffset" value="0,-.02,.2182"/>
				<property name="BarrelScale" value=".88,.88,.88"/>
			</item_property_overrides>
			<item_property_overrides name="gunRifleT3SniperRifle">
				<property name="Sound_start" value="sniperrifle_s_fire"/>
				<property name="Sound_loop" value="sniperrifle_s_fire"/>
				<property name="BarrelOffset" value="0,-.02,.2182"/>
				<property name="BarrelScale" value=".88,.88,.88"/>
			</item_property_overrides>
			<item_property_overrides name="gunMGT1AK47">
				<property name="Sound_start" value="ak47_s_fire"/>
				<property name="Sound_end" value="silencefiller"/>
				<property name="Sound_loop" value="ak47_s_fire"/>
				<property name="BarrelOffset" value="-.001,-.0197,.3197"/>
				<property name="BarrelScale" value="1,1,1"/>
			</item_property_overrides>
			<item_property_overrides name="gunMGT2TacticalAR">
				<property name="Sound_start" value="ak47_s_fire"/>
				<property name="Sound_end" value="silencefiller"/>
				<property name="Sound_loop" value="ak47_s_fire"/>
				<property name="BarrelOffset" value="0,.005,.275"/>
				<property name="BarrelScale" value="1,1,1"/>
			</item_property_overrides>
			<item_property_overrides name="gunMGT3M60">
				<property name="Sound_start" value="m60_s_fire"/>
				<property name="Sound_end" value="silencefiller"/>
				<property name="Sound_loop" value="m60_s_fire"/>
				<property name="BarrelOffset" value="0,-.005,.31"/>
			</item_property_overrides>
			<item_property_overrides name="gunMGT0PipeMachineGun">
				<property name="Sound_start" value="smg_s_fire"/>
				<property name="Sound_end" value="silencefiller"/>
				<property name="Sound_loop" value="smg_s_fire"/>
			</item_property_overrides>
			<!-- Activate the pre-made silencer node inside the weapon prefab -->
			<effect_group tiered="false" name="visible silencer prefab">
				<requirement name="HoldingItemHasTags" tags="attachmentsIncluded"/>
				<triggered_effect trigger="onSelfHoldingItemCreated" action="SetTransformActive" active="true" parent_transform="#HeldItemRoot" transform_path="silencer"/>
			</effect_group>
'@

$targets = @(
    'value="modGunXinSubsonicSuppressorDesc"/>',
    'value="modGunXinIntegralSuppressorDesc"/>'
)

$changed = 0
foreach ($anchor in $targets) {
    if ($t.Contains($anchor)) {
        $t = $t.Replace($anchor, $anchor + $block)
        $changed++
    }
}

$oldTags = 'modifier_tags="barrelAttachment" blocked_tags="barrelAttachment,noMods" type="attachment"'
$newTags = 'modifier_tags="barrelAttachment" blocked_tags="barrelAttachment,noMods,noSilencer" type="attachment"'
if ($t.Contains($oldTags)) {
    $t = $t.Replace($oldTags, $newTags)
    Write-Host "blocked_tags patched with noSilencer"
}

[System.IO.File]::WriteAllText($p, $t, (New-Object System.Text.UTF8Encoding($false)))
Write-Host "injected: $changed / 2"

try {
    $x = New-Object System.Xml.XmlDocument
    $x.Load($p)
    Write-Host "XML parse OK, root=$($x.DocumentElement.Name)"
} catch {
    Write-Host "XML parse FAILED: $($_.Exception.Message)"
}
