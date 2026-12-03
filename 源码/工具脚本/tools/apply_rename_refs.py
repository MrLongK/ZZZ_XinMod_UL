#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""重命名后同步源码/脚本/文档中的文件名引用（2026-11-03 功能编号重命名）。

只改「文件名字符串」，不改逻辑。执行前会自动备份被改文件。
"""
import pathlib
import shutil
import sys

MOD = pathlib.Path(r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL")
SRC = MOD / "Source"
BACKUP = pathlib.Path(
    r"C:\Users\Administrator\Documents\deepseek-harness\七日杀MOD处理工作区"
    r"\backups\ZZZ_XinMod_UL_rename_backup_20261103_1105\src_refs_backup"
)

# ---- 配置类文件名（Config\ 下） ----
CONFIG_NAMES = {
    "storage_net.xml": "1_storage_net.xml",
    "storage_net_manual.csv": "1_storage_net_manual.csv",
    "storage_net_mapping.csv": "1_storage_net_mapping.csv",
    "storage_net_pinyin.csv": "1_storage_net_pinyin.csv",
    "storage_net_rules.json": "1_storage_net_rules.json",
    "storage_net_mapping.before_confidence_20261103.csv": "1_storage_net_mapping.before_confidence_20261103.csv",
    "storage_net_mapping.before_dataset_20261103.csv": "1_storage_net_mapping.before_dataset_20261103.csv",
    "storage_net_mapping.before_rerun_20261103_095016.csv": "1_storage_net_mapping.before_rerun_20261103_095016.csv",
    "storage_net_mapping.before_rerun_20261103_095230.csv": "1_storage_net_mapping.before_rerun_20261103_095230.csv",
    "storage_net_mapping.before_strict_misc_20261103.csv": "1_storage_net_mapping.before_strict_misc_20261103.csv",
    "bank.xml": "8_bank.xml",
    "hub_hotkeys.xml": "2_hub_hotkeys.xml",
    "auto_eat_drink.xml": "7_auto_eat_drink.xml",
    "auto_fuel.xml": "5_auto_fuel.xml",
    "block_regen.xml": "5_block_regen.xml",
    "stack_gestures.xml": "7_stack_gestures.xml",
    "turret_tuner.xml": "5_turret_tuner.xml",
    "vehicle_steering.xml": "6_vehicle_steering.xml",
    "task_dots.cfg": "6_task_dots.cfg",
    "sleeper_fix.cfg": "6_sleeper_fix.cfg",
    "quest_zombie_marker.cfg": "6_quest_zombie_marker.cfg",
    # 根目录（DLL 自读）
    "always_loot.xml": "6_always_loot.xml",
    "auto_link.xml": "1_auto_link.xml",
    "minimap.xml": "2_minimap.xml",
    "noerror_console.xml": "7_noerror_console.xml",
    "trader_overhaul.xml": "3_trader_overhaul.xml",
    "trader_quicksell.xml": "3_trader_quicksell.xml",
    "CorpseCleanup.cfg": "2_CorpseCleanup.cfg",
    "EntityLod.cfg": "2_EntityLod.cfg",
    "Hub.cfg": "2_Hub.cfg",
    "Hub.Perf.backup.txt": "2_Hub.Perf.backup.txt",
}

# ---- DLL 文件名（根目录） ----
DLL_NAMES = {
    "XinStorageNet.dll": "1_XinStorageNet.dll",
    "ULBroadcastLink.dll": "1_ULBroadcastLink.dll",
    "SnufkinSlotsBridge.dll": "1_SnufkinSlotsBridge.dll",
    "Hub.dll": "2_Hub.dll",
    "AlwaysMiniMap.dll": "2_AlwaysMiniMap.dll",
    "CorpseCleanup.dll": "2_CorpseCleanup.dll",
    "EntityLod.dll": "2_EntityLod.dll",
    "CombatForecast.dll": "2_CombatForecast.dll",
    "CombatForecast.Core.dll": "2_CombatForecast.Core.dll",
    "ZZZ_UL_ExactDurabilityHUD.dll": "2_ZZZ_UL_ExactDurabilityHUD.dll",
    "TraderOverhaul.dll": "3_TraderOverhaul.dll",
    "TraderQuickSell.dll": "3_TraderQuickSell.dll",
    "CasinoDoubleUp.dll": "3_CasinoDoubleUp.dll",
    "ULSlotMachine.dll": "3_ULSlotMachine.dll",
    "WeaponQoL.dll": "4_WeaponQoL.dll",
    "AmmoSaver.dll": "4_AmmoSaver.dll",
    "TriggerSemantics.dll": "4_TriggerSemantics.dll",
    "XinAcidGrowth.dll": "4_XinAcidGrowth.dll",
    "AimReloadQoL.dll": "4_AimReloadQoL.dll",
    "BetterHit.dll": "4_BetterHit.dll",
    "ULParallelPowered.dll": "5_ULParallelPowered.dll",
    "ULWaystone.dll": "5_ULWaystone.dll",
    "XinQuestLootScope.dll": "6_XinQuestLootScope.dll",
    "XinTaskDots.dll": "6_XinTaskDots.dll",
    "XinSleeperFix.dll": "6_XinSleeperFix.dll",
    "XinVehicleSteering.dll": "6_XinVehicleSteering.dll",
    "ParallelCrafting.dll": "7_ParallelCrafting.dll",
    "AutoBackup.dll": "7_AutoBackup.dll",
    "NoErrorConsole.dll": "7_NoErrorConsole.dll",
    "AutoEatDrink.dll": "7_AutoEatDrink.dll",
    "XinBank.dll": "8_XinBank.dll",
}

# 这些名字必须保持原样，绝不能改（引擎按名匹配 / 程序集标识）
PROTECTED = {
    "Assembly-CSharp.dll",
    "UndeadLegacy.dll",
    "0Harmony.dll",
    "LogLibrary.dll",
    "BepInEx.dll",
    "Cecil.dll",
    "InControl.dll",
    "MemoryPack.dll",
    "NGUI.dll",
}

TEXT_EXT = {".cs", ".ps1", ".py", ".md", ".txt", ".cfg", ".xml", ".json", ".csproj"}

# 需要小心的替换顺序：长名优先，避免 "bank.xml" 命中 "8_bank.xml" 之类的重复
ORDERED = sorted(
    list(CONFIG_NAMES.items()) + list(DLL_NAMES.items()),
    key=lambda kv: -len(kv[0]),
)


def main():
    changed = []
    skipped_protected = []
    for path in SRC.rglob("*"):
        if not path.is_file() or path.suffix.lower() not in TEXT_EXT:
            continue
        try:
            text = path.read_text(encoding="utf-8")
        except (UnicodeDecodeError, OSError):
            continue
        original = text
        for old, new in ORDERED:
            if old in PROTECTED:
                continue
            if old not in text:
                continue
            text = text.replace(old, new)
        if text != original:
            rel = path.relative_to(MOD)
            bak = BACKUP / rel
            bak.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(path, bak)
            path.write_text(text, encoding="utf-8")
            changed.append(str(rel))

    print("已修改文件数:", len(changed))
    for c in changed:
        print("  ", c)
    if skipped_protected:
        print("受保护未改:", skipped_protected)


if __name__ == "__main__":
    main()
