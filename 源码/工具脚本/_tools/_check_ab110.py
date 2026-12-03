# -*- coding: utf-8 -*-
"""核对 07-001 v1.1.0：GameUpdate 注册、真实时间计时、重入门闩、退出备份保留、周期日志串。"""
import io, os

T = r"C:\Users\Administrator\AppData\Local\Temp"

def show(fn, keys):
    p = os.path.join(T, fn)
    t = io.open(p, encoding="utf-8", errors="replace").read()
    print("=== %s (%d chars) ===" % (fn, len(t)))
    for k in keys:
        print(("  OK    " if k in t else "  MISS  ") + k)

show("ab_mod.cs", [
    'Version = "1.1.0"',
    "ModEvents.GameUpdate.RegisterHandler",
    "ModEvents.GameShutdown.RegisterHandler",
    "Time.realtimeSinceStartup",
    "backupRunning",
    "nextBackupAt",
    "InWorldWithPlayer",
    "GetPrimaryPlayer",
    "周期备份完成",
    "BackupCurrentSave",
])

show("ab_hub.cs", [
    "IntervalMinutes",
    "MaxBackups",
    "OnlyWhilePlaying",
    "IntervalMinutes = 30",
    '"IntervalMinutes"',
])

# 直接扫 dll 的 UTF-16LE 常量，找中文日志串
DLL = os.path.join(T, "ab110.dll")
data = open(DLL, "rb").read()
print("=== UTF-16LE 字符串常量 ===")
for k in ["v 存档自动备份已启用：每 ", " 分钟自动备份（仅游戏内）+ 退出时备份，保留最近 ", " 份",
          "周期备份完成：", " 份）", "周期备份异常（已跳过本次，后续继续尝试）："]:
    hit = data.find(k.encode("utf-16-le"))
    print(("  OK    " if hit >= 0 else "  MISS  ") + k)
