# -*- coding: utf-8 -*-
"""修复 15 条 csv 未命中：删除冗余/错口径的逐枪注入条目（--dry 只打印计划）

依据（XmlCache 最终数据实测）：
  类1 继承型（12 条）：枪元素自身无 Magazine_items，值由 Extends 父枪继承 ⇒ XPath 不跟随继承，定位失败；
        而其注入目标弹已由「父枪条目」完成，功能无损失。
  类2 口径型（3 条）：枪自身有属性，但 UL 已换口径（SMG5→10mm、PipeRifle→7.92、PipeMachineGun→5.56），
        contains(原弹名) 不成立；正确口径条目已存在。
"""
import sys, io, re, os, shutil, datetime
sys.stdout.reconfigure(encoding="utf-8")

MINE = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\items.xml"
BAK = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups"

# (行号(1-based), 必须出现的枪名, 必须出现的 contains 弹名, 归类, 由哪条已命中条目覆盖)
DEL = [
    (63,   "gunBowT1WoodenBow",               "ammoArrowIron",        "类1 继承", "L62 gunBowT0PrimitiveBow"),
    (64,   "gunBowT3CompoundBow",             "ammoArrowIron",        "类1 继承", "L62 gunBowT0PrimitiveBow"),
    (70,   "gunBowT3CompoundCrossbow",        "ammoCrossbowBoltIron", "类1 继承", "L67 gunBowT1IronCrossbow"),
    (2445, "gunHandgunT1Pistol",              "ammo9mmBulletBall",    "类1 继承", "L2444 gunHandgunT0PipePistol"),
    (2448, "gunHandgunT3SMG5",                "ammo9mmBulletBall",    "类2 口径", "L2449 同枪 ulmAmmo10mmRound（10mm 部位弹）"),
    (2452, "gunRifleT1HuntingRifle",          "ammo762mmBulletBall",  "类1 继承+口径", "L2461 gunRifleT0PipeRifle（792 部位弹）"),
    (2453, "gunRifleT2LeverActionRifle",      "ammo762mmBulletBall",  "类1 继承+口径", "L2461 gunRifleT0PipeRifle（792 部位弹）"),
    (2454, "gunRifleT3SniperRifle",           "ammo762mmBulletBall",  "类1 继承+口径", "L2461 gunRifleT0PipeRifle（792 部位弹）"),
    (2456, "gunMGT2TacticalAR",               "ammo762mmBulletBall",  "类1 继承", "L2455 gunMGT1AK47"),
    (2457, "gunMGT3M60",                      "ammo762mmBulletBall",  "类1 继承", "L2455 gunMGT1AK47"),
    (2460, "gunRifleT0PipeRifle",             "ammo762mmBulletBall",  "类2 口径", "L2461 同枪 ulmAmmo792mmRound（7.92 部位弹）"),
    (2464, "gunMGT0PipeMachineGun",           "ammo762mmBulletBall",  "类2 口径", "L2465 同枪 ulmAmmo556mmRound（5.56 部位弹）"),
    (2485, "gunShotgunT1DoubleBarrel",        "ammoShotgunShell",     "类1 继承", "L2484 gunShotgunT0PipeShotgun"),
    (2486, "gunShotgunT2PumpShotgun",         "ammoShotgunShell",     "类1 继承", "L2484 gunShotgunT0PipeShotgun"),
    (2487, "gunShotgunT3AutoShotgun",         "ammoShotgunShell",     "类1 继承", "L2484 gunShotgunT0PipeShotgun"),
]

raw = io.open(MINE, encoding="utf-8-sig").read()
lines = raw.split("\n")
if len(lines) < 2488:
    print("[abort] 文件行数不足，行号可能已过期：", len(lines)); sys.exit(1)

plan = []
for ln, gun, ammo, kind, cover in DEL:
    text = lines[ln - 1]
    ok = (gun in text) and (ammo in text) and text.lstrip().startswith("<csv") and "op=\"add\"" in text
    plan.append((ln, ok, gun, kind, cover))

print("== 删除计划（内容断言）==")
allok = True
for ln, ok, gun, kind, cover in plan:
    if not ok: allok = False
    print("  %s L%-5d %-30s %-12s <- %s" % ("✅" if ok else "❌行内容不符", ln, gun, kind, cover))
if not allok:
    print("[abort] 有行内容与预期不符，停止。"); sys.exit(1)

if "--dry" in sys.argv:
    print("\n[dry] 未落盘。"); sys.exit(0)

ts = datetime.datetime.now().strftime("%Y%m%d_%H%M%S")
bak = os.path.join(BAK, "items.xml.bak_%s_csvfix" % ts)
shutil.copy2(MINE, bak)

for ln, ok, *_ in plan:
    lines[ln - 1] = None          # 标记删除，不重排其它行
out = "\n".join(l for l in lines if l is not None)

# 合法性校验
import xml.etree.ElementTree as ET
ET.fromstring(out.encode("utf-8"))
io.open(MINE, "w", encoding="utf-8", newline="").write(out)
print("\n[ok] 备份 ->", bak)
print("[ok] 已删除 %d 条；剩余 csv 注入 %d 条"
      % (len(plan), len([l for l in out.split("\n") if l.lstrip().startswith("<csv")])))
