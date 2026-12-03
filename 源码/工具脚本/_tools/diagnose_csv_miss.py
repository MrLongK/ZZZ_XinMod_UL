# -*- coding: utf-8 -*-
"""定位 15 条 csv 未命中：每把枪从头沿 Extends 链找「真正持有 Magazine_items 的祖先」

输出：枪名 → (持值祖先, 该祖先的机会值截断, 目标弹名是否在其中, 链)
"""
import sys, xml.etree.ElementTree as ET
sys.stdout.reconfigure(encoding="utf-8")

XC = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\XmlCache\items.xml"
r = ET.parse(XC).getroot()
defs = {}
for it in r.iter("item"):
    n = it.get("name")
    if n: defs[n] = it

def prop_el(it, key):
    for c in it.iter("property"):
        if c.get("name") == key: return c
    return None

def ext(it):
    for c in it:
        if c.tag == "property" and c.get("name") == "Extends":
            return c.get("value").split(",")[0].strip()
    return None

TARGETS = [
    ("gunHandgunT1Pistol", "ammo9mmBulletBall"), ("gunHandgunT3SMG5", "ammo9mmBulletBall"),
    ("gunRifleT1HuntingRifle", "ammo762mmBulletBall"), ("gunRifleT2LeverActionRifle", "ammo762mmBulletBall"),
    ("gunRifleT3SniperRifle", "ammo762mmBulletBall"), ("gunMGT2TacticalAR", "ammo762mmBulletBall"),
    ("gunMGT3M60", "ammo762mmBulletBall"), ("gunRifleT0PipeRifle", "ammo762mmBulletBall"),
    ("gunMGT0PipeMachineGun", "ammo762mmBulletBall"),
    ("gunBowT1WoodenBow", "ammoArrowIron"), ("gunBowT3CompoundBow", "ammoArrowIron"),
    ("gunBowT3CompoundCrossbow", "ammoCrossbowBoltIron"),
    ("gunShotgunT1DoubleBarrel", "ammoShotgunShell"), ("gunShotgunT2PumpShotgun", "ammoShotgunShell"),
    ("gunShotgunT3AutoShotgun", "ammoShotgunShell"),
]

for gun, ammo in TARGETS:
    chain, cur, holder, val = [], gun, None, None
    while cur and cur in defs and cur not in chain:
        chain.append(cur)
        pe = prop_el(defs[cur], "Magazine_items")
        if pe is not None:
            holder, val = cur, pe.get("value")
            break
        cur = ext(defs[cur])
    own = prop_el(defs.get(gun), "Magazine_items") is not None
    print("\n%-32s 目标弹=%-22s" % (gun, ammo))
    print("   链: %s" % " -> ".join(chain))
    print("   自身有属性=%s | 持值祖先=%s" % (own, holder))
    if val:
        has = ammo in [x.strip() for x in val.split(",")]
        print("   值(前80)=%s" % val[:80])
        print("   含目标弹=%s" % has)
    else:
        print("   ⚠ 全链上没有 Magazine_items")
