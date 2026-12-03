# -*- coding: utf-8 -*-
"""直接在校验 dll 的字节里找 UTF-16LE 字符串常量（.NET #US 堆），比反编译文本可靠。
用法：python _tools/_check_qc12_utf16.py <dll-path>"""
import sys, os

DLL = sys.argv[1] if len(sys.argv) > 1 else r"C:\Users\Administrator\AppData\Local\Temp\xinqc_check.dll"

KEYS = [
    " 自动回退=",            # 加载行里的片段（" 自动回退=" + on/off + "）"）
    "已加载（半径=",
    "冷却过紧，已回退 ",
    "条最久未用记录以避免任务为空",
    "AutoRelax",
    "CooldownDays",
]

data = open(DLL, "rb").read()
print("dll bytes =", len(data))
for k in KEYS:
    b = k.encode("utf-16-le")
    hit = data.find(b)
    print(("  OK    " if hit >= 0 else "  MISS  ") + k + (("  @0x%x" % hit) if hit >= 0 else ""))
