# -*- coding: utf-8 -*-
"""核对 07-001 v1.2.0：周期备份 + 土地征用区块（AABB 求交）备份。"""
import os

T = r"C:\Users\Administrator\AppData\Local\Temp"

def scan_ascii(fn, keys):
    p = os.path.join(T, fn)
    t = open(p, encoding="utf-8", errors="replace").read()
    print("=== %s ===" % fn)
    for k in keys:
        print(("  OK    " if k in t else "  MISS  ") + k)
    return t

mod = scan_ascii("ab120_mod.cs", [
    'Version = "1.2.0"',
    "SGameUpdateData",
    "GameUpdate",
    "GameShutdown",
    "realtimeSinceStartup",
    "backupRunning",
    "BackupClaimRegions",
    "LPBlocks",
    "GetPlayerDataFromEntityID",
    "LandClaimSize",
    "RegionBlockSize",
    "FloorDiv",
    "claim",
    ".7rg",
    "CleanupOldBackups",
])
scan_ascii("ab120_hub.cs", ["ClaimRegion", "IntervalMinutes = 30", "MaxBackups = 10", '"ClaimRegion"'])

# 中文串：直接扫 dll UTF-16LE 常量
data = open(os.path.join(T, "ab120.dll"), "rb").read()
print("=== UTF-16LE 中文字符串 ===")
for k in [" 分钟（仅游戏内）+ 退出时，保留最近 ", "；土地征用区块备份=",
          "土地征用区块已备份：领地石 (", ") 半径 ", " 格 -> ", " 个区块文件 -> ",
          "未放置土地征用块，跳过区块备份", "周期备份完成：", "（磁盘版本，可能比内存旧；改 mod 前请先正常退出一次再备份）"]:
    hit = data.find(k.encode("utf-16-le"))
    print(("  OK    @0x%05x  " % hit if hit >= 0 else "  MISS  -----  ") + repr(k))

# AABB 求交关键代码：region 索引范围循环
print("=== AABB 覆盖循环 ===")
for k in ["FloorDiv(minX,", "FloorDiv(maxX,", "FloorDiv(minZ,", "FloorDiv(maxZ,", "seen.Add(key)"]:
    print(("  OK    " if k in mod else "  MISS  ") + k)
