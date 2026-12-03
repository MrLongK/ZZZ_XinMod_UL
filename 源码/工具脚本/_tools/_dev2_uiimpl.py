
# -*- coding: utf-8 -*-
import hashlib, io, sys, xml.etree.ElementTree as ET
UI  = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/ui_display.xml"
ITM = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/items.xml"
def md5b(b): return hashlib.md5(b).hexdigest()

ui_pre = open(UI, "rb").read()
print("ui_display.xml 改前 md5", md5b(ui_pre), "bytes", len(ui_pre), "crlf", ui_pre.count(b"\r\n"))
print("items.xml 现状 md5", md5b(open(ITM,'rb').read()), "（基线 af121ad39eca02d2fccb1f3624b2aecc）")

txt = ui_pre.decode("utf-8")
lines = txt.split("\r\n")
assert lines[17].strip() == "</item_display_info>", repr(lines[17])

def E(name, maxv, key, pct=False, plus=True):
    extra = ""
    if pct:
        extra += ' display_leading_plus="%s"' % ("true" if plus else "false")
    return ('\t\t\t<display_entry name="%s" max="%s" title_key="%s"%s%s/>'
            % (name, maxv, key, extra, ' display_type="Percent"' if pct else ' display_type="Integer"'))

def BLOCK(dt, entries):
    out = ['\t\t<item_display_info display_type="%s" display_group="groupAmmo">' % dt]
    out += entries
    out.append('\t\t</item_display_info>')
    return out

blocks = []
blocks.append('\t\t<!-- ===== 弹药 · 12 类数值栏（2026-11-15 卡 DISPLAY-IMPL）：entry 名 = items.xml 里 display_value 的 name，')
blocks.append('\t\t     不带 #d —— #d 前缀走 UL 的「物品 property」分支，而这批数值是 effect_group 里的 display_value，')
blocks.append('\t\t     故与原版/UL 都兼容（同下面 xinAmmoBlast 的写法）。title_key 全部复用已存在的 xinStat*/stat* 键。 ===== -->')
for dt, ents in [
  ("xinAmmoHead",    [E("xinHead", 1, "xinStatHead", pct=True)]),
  ("xinAmmoTorso",   [E("xinTorso", 0.6, "xinStatTorso", pct=True)]),
  ("xinAmmoLimb",    [E("xinLegs", 0.7, "xinStatLegs", pct=True), E("xinDismember", 0.3, "xinStatDismember", pct=True)]),
  ("xinAmmoShock",   [E("xinShockDPS", 6, "xinStatShockDPS"), E("dDuration", 4, "xinStatShockDuration"), E("xinStun", 2, "xinStatStun")]),
  ("xinAmmoShockShell", [E("xinShockDPS", 6, "xinStatShockDPS"), E("dDuration", 4, "xinStatShockDuration"), E("xinStun", 2, "xinStatStun")]),
  ("xinAmmoAcid",    [E("xinPoison", 12, "xinStatPoison"), E("xinAcidSlow", 0.35, "xinStatAcidSlow", pct=True), E("xinAcidRefresh", 12, "xinStatAcidRefresh")]),
  ("xinAmmoAcidShell", [E("xinPoison", 12, "xinStatPoison"), E("xinAcidSlow", 0.35, "xinStatAcidSlow", pct=True), E("xinAcidRefresh", 12, "xinStatAcidRefresh")]),
  ("xinAmmoFire",    [E("dDuration", 16, "xinStatBurnDuration")]),
  ("xinAmmoDragon",  [E("dEntityDamageFire", 120, "xinStatFireDamage"), E("dDuration", 16, "xinStatBurnDuration")]),
  ("xinAmmoVelocity",[E("dProjectileVelocity", 0.4, "xinStatVelocity", pct=True), E("xinRange", 0.3, "xinStatRange", pct=True)]),
  ("xinAmmoSlugFire",[E("dDuration", 16, "xinStatBurnDuration"), E("dExEntityDamage", 250, "statEntityDamageExplosion"), E("dExRadius", 10, "statExRadius")]),
  ("xinAmmoJudgement",[E("xinShockDPS", 6, "xinStatShockDPS"), E("dDuration", 4, "xinStatShockDuration"), E("dExEntityDamage", 250, "statEntityDamageExplosion"), E("dExRadius", 10, "statExRadius")]),
]:
    blocks += BLOCK(dt, ents)

lines[18:18] = blocks
new = "\r\n".join(lines)
# 三处 max 修正（用唯一子串，不依赖行号）
fixes = [('name="#dHealthSteal" max="6"', 'name="#dHealthSteal" max="15"'),
         ('name="#dPhysicalDamageResist" max="12"', 'name="#dPhysicalDamageResist" max="30"'),
         ('name="#dMobility" max="10"', 'name="#dMobility" max="15"')]
for old, rep in fixes:
    if new.count(old) != 1:
        print("MAX FIX 命中数异常:", old, new.count(old)); sys.exit(1)
    new = new.replace(old, rep)

out = new.encode("utf-8")
open(UI, "wb").write(out)
ET.parse(UI)
nb = open(UI, "rb").read()
print("ui_display.xml 改后 md5", md5b(nb), "bytes", len(nb), "crlf", nb.count(b"\r\n"), "lines", nb.decode('utf-8').count("\n"))
print("item_display_info 计数:", nb.count(b"<item_display_info"), "（目标 71）")
print("display_entry 计数:", nb.count(b"<display_entry"))
print("新块落点：从第 19 行开始，共 %d 行" % len(blocks))
for i, ln in enumerate(nb.decode("utf-8").split("\r\n")[18:18+len(blocks)], 19):
    print("  L%d %s" % (i, ln.strip()))
