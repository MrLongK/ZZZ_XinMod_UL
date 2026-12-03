# -*- utf-8 -*-
"""核对 07-001 v1.1.0 的中文字符串常量（直接扫 dll 的 UTF-16LE #US 堆）。"""
import os

T = r"C:\Users\Administrator\AppData\Local\Temp"
DLL = os.path.join(T, "ab110.dll")
data = open(DLL, "rb").read()

KEYS = [
    " 存档自动备份已启用：每 ",
    " 分钟自动备份（仅游戏内）+ 退出时备份，保留最近 ",
    " 份",
    "周期备份完成：",
    "  -> ",
    "（保留 ",
    " 份）",
    "周期备份异常（已跳过本次，后续继续尝试）：",
    "退出游戏时自动备份",
]
print("dll bytes =", len(data))
for k in KEYS:
    hit = data.find(k.encode("utf-16-le"))
    print(("  OK    @0x%05x  " % hit if hit >= 0 else "  MISS  -----  ") + repr(k))
