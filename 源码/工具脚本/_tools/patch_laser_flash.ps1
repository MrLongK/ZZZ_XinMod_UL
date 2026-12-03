$ErrorActionPreference = 'Stop'
$p = 'E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml'
$t = [System.IO.File]::ReadAllText($p, [System.Text.Encoding]::UTF8)
$t = ($t -replace "`r`n","`n") -replace "`n","`r`n"

$laser = @'
		<!-- Reuse vanilla laser sight visuals + F-toggle buff (m01803/m01824) -->
		<item_property_overrides name="*">
			<property name="CrosshairOnAim" value="true"/>
		</item_property_overrides>
		<item_property_overrides name="gunHandgunT1Pistol"><property name="SideOffset" value="0,.0148,.0479"/><property name="SideScale" value="1,1,1"/></item_property_overrides>
		<item_property_overrides name="gunRifleT0PipeRifle"><property name="SideOffset" value="0,.0148,.0479"/><property name="SideScale" value="1,1,1"/></item_property_overrides>
		<item_property_overrides name="gunShotgunT2PumpShotgun"><property name="SideOffset" value="0,0,.41"/><property name="SideScale" value="1.12,1.12,1.12"/></item_property_overrides>
		<item_property_overrides name="gunShotgunT1DoubleBarrel"><property name="SideOffset" value="0,-.055,.07"/><property name="SideScale" value=".4,.4,.4"/></item_property_overrides>
		<item_property_overrides name="gunMGT1AK47"><property name="SideOffset" value="0,0,.31"/><property name="SideScale" value="1,1,1"/></item_property_overrides>
		<item_property_overrides name="gunMGT2TacticalAR"><property name="SideOffset" value="0,0.021,0.258"/><property name="SideScale" value="1,1,1"/></item_property_overrides>
		<item_property_overrides name="gunMGT3M60"><property name="SideOffset" value="-.0386,.0382,.3735"/><property name="SideRotation" value="0,0,-90"/><property name="SideScale" value="1,1,1"/></item_property_overrides>
		<item_property_overrides name="gunHandgunT2Magnum44"><property name="SideOffset" value="0,.065,.14"/><property name="SideScale" value=".75,.75,.75"/></item_property_overrides>
		<item_property_overrides name="gunHandgunT3SMG5"><property name="SideOffset" value="0,.0108,.0148"/><property name="SideScale" value="1.25,1.25,1.25"/></item_property_overrides>
		<item_property_overrides name="gunRifleT2LeverActionRifle"><property name="SideOffset" value="0,.003,.1674"/><property name="SideScale" value="1,1,1"/></item_property_overrides>
		<item_property_overrides name="gunExplosivesT3RocketLauncher"><property name="SideOffset" value=".037,-.1,.19"/><property name="SideScale" value="1,1,1"/><property name="SideRotation" value="0,0,20"/></item_property_overrides>
		<item_property_overrides name="gunBowT1IronCrossbow"><property name="SideOffset" value="0,-.038,.32"/><property name="SideScale" value="1,1,1"/><property name="SideRotation" value="0,0,0"/></item_property_overrides>
		<item_property_overrides name="gunHandgunT3DesertVulture"><property name="SideOffset" value="0,0,.32"/><property name="SideScale" value="1,1,1"/></item_property_overrides>
		<effect_group tiered="false" name="visible attachment: laser designator">
			<requirement name="!HoldingItemHasTags" tags="attachmentsIncluded"/>
			<triggered_effect trigger="onSelfHoldingItemCreated" action="AttachPrefabToHeldItem" prefab="@:Other/Items/Mods/Sides/side_attachment_laserPrefab.prefab" parent_transform="Attachments/Side" local_rotation="0,0,0"/>
			<triggered_effect trigger="onSelfItemActivate" action="SetTransformChildrenActive" active="true" parent_transform="Side" transform_path="gun_laser"/>
			<triggered_effect trigger="onSelfItemDeactivate" action="SetTransformChildrenActive" active="false" parent_transform="Side" transform_path="gun_laser"/>
			<triggered_effect trigger="onSelfEquipStop" action="SetTransformChildrenActive" active="false" parent_transform="Side" transform_path="gun_laser"/>
		</effect_group>
		<effect_group tiered="false" name="internal attachment prefab (A19)">
			<requirement name="HoldingItemHasTags" tags="attachmentsIncluded"/>
			<triggered_effect trigger="onSelfHoldingItemCreated" action="SetTransformActive" active="true" parent_transform="#HeldItemRoot" transform_path="gunlaser"/>
			<triggered_effect trigger="onSelfItemActivate" action="SetTransformActive" active="true" parent_transform="#HeldItemRoot" transform_path="gunlaser/gunlaser"/>
			<triggered_effect trigger="onSelfItemDeactivate" action="SetTransformActive" active="false" parent_transform="#HeldItemRoot" transform_path="gunlaser/gunlaser"/>
			<triggered_effect trigger="onSelfEquipStop" action="SetTransformActive" active="false" parent_transform="#HeldItemRoot" transform_path="gunlaser/gunlaser"/>
			<triggered_effect trigger="onSelfItemActivate" action="PlaySound" silent_on_equip="true" target="self" sound="flashlight_toggle" play_in_head="false"/>
			<triggered_effect trigger="onSelfItemDeactivate" action="PlaySound" silent_on_equip="true" target="self" sound="flashlight_toggle" play_in_head="false"/>
		</effect_group>
		<effect_group tiered="false" name="F toggle: on = accuracy up, off = accuracy down">
			<triggered_effect trigger="onSelfItemActivate" action="AddBuff" target="self" buff="buffXinLaserDesignatorOn"/>
			<triggered_effect trigger="onSelfItemDeactivate" action="RemoveBuff" target="self" buff="buffXinLaserDesignatorOn"/>
			<triggered_effect trigger="onSelfEquipStop" action="RemoveBuff" target="self" buff="buffXinLaserDesignatorOn"/>
		</effect_group>
'@

$flash = @'
			<!-- Reuse vanilla flashlight visuals (m01803) -->
			<item_property_overrides name="gunHandgunT1Pistol"><property name="SideOffset" value="0,.0198,.0475"/><property name="SideScale" value=".75,.75,.75"/></item_property_overrides>
			<item_property_overrides name="gunShotgunT1DoubleBarrel"><property name="SideOffset" value="0,-.03,.066"/><property name="SideScale" value=".4,.4,.4"/></item_property_overrides>
			<item_property_overrides name="gunShotgunT2PumpShotgun"><property name="SideOffset" value="0,0,.41"/><property name="SideScale" value="1.12,1.12,1.12"/></item_property_overrides>
			<item_property_overrides name="gunMGT1AK47"><property name="SideOffset" value="0,0,.28"/><property name="SideScale" value="1,1,1"/></item_property_overrides>
			<item_property_overrides name="gunMGT2TacticalAR"><property name="SideOffset" value="0,0.0,0.23"/><property name="SideScale" value="1,1,1"/></item_property_overrides>
			<item_property_overrides name="gunMGT3M60"><property name="SideOffset" value="-.0386,.0382,.3519"/><property name="SideRotation" value="0,0,-90"/><property name="SideScale" value="1,1,1"/></item_property_overrides>
			<item_property_overrides name="gunHandgunT2Magnum44"><property name="SideOffset" value="0,.0621,.095"/><property name="SideScale" value=".75,.75,.75"/></item_property_overrides>
			<item_property_overrides name="gunHandgunT3SMG5"><property name="SideOffset" value="0,.0065,0"/><property name="SideScale" value="1.5,1.5,1.5"/></item_property_overrides>
			<item_property_overrides name="gunRifleT1HuntingRifle"><property name="SideOffset" value="0,.0061,.2455"/><property name="SideScale" value="1,1,1"/></item_property_overrides>
			<item_property_overrides name="gunRifleT2LeverActionRifle"><property name="SideOffset" value="0,-.0025,.175"/><property name="SideScale" value="1.12,1.12,1.12"/></item_property_overrides>
			<item_property_overrides name="gunExplosivesT3RocketLauncher"><property name="SideOffset" value=".037,-.1,.16"/><property name="SideScale" value="1,1,1"/><property name="SideRotation" value="0,0,20"/></item_property_overrides>
			<item_property_overrides name="gunBowT1IronCrossbow"><property name="SideOffset" value="0,-.038,.32"/><property name="SideScale" value="1,1,1"/><property name="SideRotation" value="0,0,0"/></item_property_overrides>
			<item_property_overrides name="gunBowT3CompoundCrossbow"><property name="SideOffset" value="0,0,.32"/><property name="SideScale" value="1,1,1"/></item_property_overrides>
			<effect_group tiered="false" name="visible attachment: flashlight">
				<requirement name="!HoldingItemHasTags" tags="attachmentsIncluded"/>
				<triggered_effect trigger="onSelfHoldingItemCreated" action="AttachPrefabToHeldItem" prefab="@:Other/Items/Mods/Sides/side_attachment_flashlightPrefab.prefab" parent_transform="Attachments/Side"/>
				<triggered_effect trigger="onSelfItemActivate" action="SetTransformActive" active="true" parent_transform="Side" transform_path="lightSource"/>
				<triggered_effect trigger="onSelfItemDeactivate" action="SetTransformActive" active="false" parent_transform="Side" transform_path="lightSource"/>
				<triggered_effect trigger="onSelfEquipStop" action="SetTransformActive" active="false" parent_transform="Side" transform_path="lightSource"/>
			</effect_group>
			<effect_group tiered="false" name="internal attachment prefab (A19)">
				<requirement name="HoldingItemHasTags" tags="attachmentsIncluded"/>
				<triggered_effect trigger="onSelfHoldingItemCreated" action="SetTransformActive" active="true" parent_transform="#HeldItemRoot" transform_path="flashlight"/>
				<triggered_effect trigger="onSelfItemActivate" action="SetTransformActive" active="true" parent_transform="#HeldItemRoot" transform_path="flashlight_lightSource"/>
				<triggered_effect trigger="onSelfItemDeactivate" action="SetTransformActive" active="false" parent_transform="#HeldItemRoot" transform_path="flashlight_lightSource"/>
				<triggered_effect trigger="onSelfEquipStop" action="SetTransformActive" active="false" parent_transform="#HeldItemRoot" transform_path="flashlight_lightSource"/>
				<triggered_effect trigger="onSelfItemActivate" action="PlaySound" silent_on_equip="true" target="self" sound="flashlight_toggle" play_in_head="false"/>
				<triggered_effect trigger="onSelfItemDeactivate" action="PlaySound" silent_on_equip="true" target="self" sound="flashlight_toggle" play_in_head="false"/>
			</effect_group>
'@

$repl = 0

# 1. PiercerModule: flip 3 passive values to positive (off-state penalty)
$old1 = "`t`t`t<passive_effect name=`"SpreadMultiplierHip`" operation=`"perc_add`" value=`"-0.22`"/>`r`n`t`t`t<passive_effect name=`"SpreadMultiplierRunning`" operation=`"perc_add`" value=`"-0.15`"/>`r`n`t`t`t<passive_effect name=`"SpreadMultiplierWalking`" operation=`"perc_add`" value=`"-0.12`"/>"
$new1 = "`t`t`t<passive_effect name=`"SpreadMultiplierHip`" operation=`"perc_add`" value=`"0.06`"/>`r`n`t`t`t<passive_effect name=`"SpreadMultiplierRunning`" operation=`"perc_add`" value=`"0.04`"/>`r`n`t`t`t<passive_effect name=`"SpreadMultiplierWalking`" operation=`"perc_add`" value=`"0.03`"/>"
$c = ([regex]::Matches($t, [regex]::Escape($old1))).Count
if($c -ne 1){ throw "anchor1 count=$c" }
$t = $t.Replace($old1, $new1); $repl++
Write-Host "1. PiercerModule passive values flipped"

# 2. inject laser before PiercerModule closing </item_modifier>
$anchor2 = "`t`t`t<passive_effect name=`"SpreadMultiplierAiming`" operation=`"perc_add`" value=`"0.05`"/>`r`n`t`t`t<passive_effect name=`"WeaponHandling`" operation=`"perc_add`" value=`"-0.03`"/>`r`n`t`t</effect_group>`r`n`t</item_modifier>"
$c = ([regex]::Matches($t, [regex]::Escape($anchor2))).Count
if($c -ne 1){ throw "anchor2 count=$c" }
$new2 = "`t`t`t<passive_effect name=`"SpreadMultiplierAiming`" operation=`"perc_add`" value=`"0.05`"/>`r`n`t`t`t<passive_effect name=`"WeaponHandling`" operation=`"perc_add`" value=`"-0.03`"/>`r`n`t`t</effect_group>`r`n" + $laser.TrimEnd("`r`n") + "`r`n`t</item_modifier>"
$t = $t.Replace($anchor2, $new2); $repl++
Write-Host "2. laser visuals injected into PiercerModule"

# 3. NightVision LightValue after DescriptionKey
$anchor3 = "`t`t`t<property name=`"DescriptionKey`" value=`"modGunXinNightVisionDesc`"/>"
$c = ([regex]::Matches($t, [regex]::Escape($anchor3))).Count
if($c -ne 1){ throw "anchor3 count=$c" }
$t = $t.Replace($anchor3, $anchor3 + "`r`n`t`t`t<property name=`"LightValue`" value=`".5`"/>"); $repl++
Write-Host "3. NightVision LightValue inserted"

# 4. inject flash before NightVision closing </item_modifier>
$anchor4 = "`t`t`t`t<passive_effect name=`"SpreadMultiplierHip`" operation=`"perc_add`" value=`"-0.1`"/>`r`n`t`t`t</effect_group>`r`n`t`t</item_modifier>"
$c = ([regex]::Matches($t, [regex]::Escape($anchor4))).Count
if($c -ne 1){ throw "anchor4 count=$c" }
$new4 = "`t`t`t`t<passive_effect name=`"SpreadMultiplierHip`" operation=`"perc_add`" value=`"-0.1`"/>`r`n`t`t`t</effect_group>`r`n" + $flash.TrimEnd("`r`n") + "`r`n`t`t</item_modifier>"
$t = $t.Replace($anchor4, $new4); $repl++
Write-Host "4. flashlight visuals injected into NightVision"

[System.IO.File]::WriteAllText($p, $t, (New-Object System.Text.UTF8Encoding($false)))
Write-Host "written, $repl replacements done, len=$($t.Length)"

try {
    $x = [xml]$t
    Write-Host "XML OK root=$($x.DocumentElement.Name)"
} catch {
    Write-Host "XML FAIL: $($_.Exception.Message)"
}
