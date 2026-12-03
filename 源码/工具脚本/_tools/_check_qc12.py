# -*- coding: utf-8 -*-
"""核对 06-004 v1.2.0 反编译产物里的关键符号与中文日志串。"""
import io, os

T = r"C:\Users\Administrator\AppData\Local\Temp"

CASES = [
    ("qc_init.cs", "QuestCooldownInit", [
        'Version = "1.2.0"',
        "自动回退=",
        "已加载（半径=",
    ]),
    ("qc_Patch_QuestCooldown_Summary.cs", "Patch_QuestCooldown_Summary", [
        "冷却过紧，已回退",
        "条最久未用记录以避免任务为空",
        "Postfix(EntityTrader",
        "RelaxOldest",
    ]),
    ("qc_QuestCooldownCfg.cs", "QuestCooldownCfg", [
        "CooldownDays = 30",
        "AutoRelax = true",
        "AutoRelaxMinQuests = 3",
        'text3.Equals("AutoRelax"',
    ]),
    ("qc_QuestCooldownStore.cs", "QuestCooldownStore", [
        "public static int RelaxOldest",
        "entries.RemoveAt(0)",
    ]),
]

for fn, label, keys in CASES:
    p = os.path.join(T, fn)
    if not os.path.exists(p):
        print("[MISSING FILE]", p)
        continue
    t = io.open(p, encoding="utf-8", errors="replace").read()
    print("=== %s (%d chars) ===" % (label, len(t)))
    for k in keys:
        print(("  OK    " if k in t else "  MISS  ") + k)
