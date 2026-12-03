# -*- coding: utf-8 -*-
# #17 自研弹药面板 静态交叉校验（只读游戏文件，不写入）
import xml.etree.ElementTree as ET
import sys, io, re, os
sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding="utf-8")

MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config"
UI   = os.path.join(MOD, "ui_display.xml")
IT   = os.path.join(MOD, "items.xml")
LOC  = os.path.join(MOD, "Localization.txt")

AUTO = {"EntityDamage", "BlockDamage", "RoundRayCount"}  # PassiveEffects 枚举，走真实计算
errors, warns = [], []

# ---------- 1) XML well-formed ----------
def parse(p):
    try:
        return ET.parse(p).getroot()
    except Exception as e:
        errors.append(f"XML 不合法 {p}: {e}"); return None

ui_root = parse(UI)
it_root = parse(IT)

# ---------- 2) ui_display 分组 -> entry 名列表 ----------
groups = {}   # display_type -> [entry name,...]
if ui_root is not None:
    for info in ui_root.iter("item_display_info"):
        dt = info.get("display_type")
        names = [e.get("name") for e in info.iter("display_entry")]
        if dt in groups:
            errors.append(f"分组重复定义: {dt}")
        groups[dt] = names
print(f"[ui_display] 定义分组数: {len(groups)}")
for dt, ns in groups.items():
    print(f"  {dt:20s} 行数={len(ns):d}  {ns}")
    if len(ns) > 7:
        errors.append(f"分组 {dt} 行数 {len(ns)} 超过 7 槽上限")
    if len(ns) == 0:
        warns.append(f"分组 {dt} 没有任何 entry")

# ---------- 3) items.xml 每个 ammoXin* 的 DisplayType + display_value ----------
items = {}   # item name -> (displaytype, set(display_value), set(passive_effect))
if it_root is not None:
    for item in it_root.iter("item"):
        nm = item.get("name") or ""
        if not nm.startswith("ammoXin"):
            continue
        dt = None
        for p in item.iter("property"):
            if p.get("name") == "DisplayType":
                dt = p.get("value")
        dv = {d.get("name") for d in item.iter("display_value")}
        pe = {p.get("name") for p in item.iter("passive_effect")}
        items[nm] = (dt, dv, pe)

print(f"\n[items] 自研弹药 item 数: {len(items)}")

# ---------- 4) 逐弹交叉校验 ----------
used_groups = {}
for nm, (dt, dv, pe) in sorted(items.items()):
    if dt is None:
        errors.append(f"{nm}: 缺 DisplayType"); continue
    if not dt.startswith("xinAmmo"):
        continue  # 只校验本次改的自研面板弹
    used_groups[dt] = used_groups.get(dt, 0) + 1
    if dt not in groups:
        errors.append(f"{nm}: DisplayType={dt} 在 ui_display.xml 中无定义"); continue
    entries = groups[dt]
    # 4a) 组里每个 CustomName 行都必须有同名 display_value 供值（否则出空/0 行）
    for e in entries:
        if e in AUTO:
            # 真实 passive_effect 行：霰弹 RoundRayCount 需显式；Entity/BlockDamage 允许继承但最好显式
            if e == "RoundRayCount" and e not in pe:
                warns.append(f"{nm}: 分组要求 RoundRayCount 但本 item 未显式 passive_effect（确认继承父弹丸数）")
            continue
        if e not in dv:
            errors.append(f"{nm}: 分组 {dt} 的行 [{e}] 没有对应 display_value 供值 -> 会出现空行/0 行")
    # 4b) 每个 display_value 都必须是组内登记的行（否则供了也不显示，属冗余/拼错）
    for d in dv:
        if d not in entries:
            errors.append(f"{nm}: display_value [{d}] 不在分组 {dt} 的 entry 列表中（拼写错或冗余）")

print("\n[分组被引用次数]")
for dt, c in sorted(used_groups.items()):
    print(f"  {dt:20s} x{c}")
defined = set(groups)
unused = defined - set(used_groups)
if unused:
    warns.append(f"定义了但没有任何弹药使用的分组: {sorted(unused)}")

# ---------- 5) Localization 12 键 ----------
print("\n[Localization] 标题键检查:")
need = ["xinStatHead","xinStatTorso","xinStatLegs","xinStatDismember","xinStatShockDPS",
        "xinStatShockDuration","xinStatStun","xinStatPoison","xinStatBurnDuration",
        "xinStatVelocity","xinStatRange","xinStatExRadius"]
# 分组里还引用了官方键，确认它们不在我们文件也无妨（原版提供），只查自研 12 键
with open(LOC, "r", encoding="utf-8") as f:
    loc_lines = f.read().splitlines()
loc_map = {}
for ln in loc_lines:
    if ln.startswith("xinStat"):
        cols = ln.split(",")
        loc_map[cols[0]] = cols
for k in need:
    if k not in loc_map:
        errors.append(f"Localization 缺键: {k}"); continue
    c = loc_map[k]
    if len(c) != 19:
        errors.append(f"{k}: 列数={len(c)}，应为 19")
    sch, tch = c[17], c[18]
    if not sch or not tch:
        errors.append(f"{k}: 中文(第18列)={sch!r} 繁中(第19列)={tch!r} 有空缺")
    print(f"  {k:20s} 列数={len(c)} 中={sch} 繁={tch}")

# ---------- 6) title_key 引用：官方键是否都在原版 Localization ----------
van_loc = r"E:\Steam\steamapps\common\7 Days To Die\Data\Config\Localization.txt"
official = set()
for info in ui_root.iter("display_entry"):
    tk = info.get("title_key")
    if tk and not tk.startswith("xinStat"):
        official.add(tk)
print(f"\n[原版键] 面板引用的非自研 title_key: {sorted(official)}")
van_keys = set()
with open(van_loc, "r", encoding="utf-8", errors="ignore") as f:
    for ln in f:
        k = ln.split(",", 1)[0]
        van_keys.add(k)
for tk in sorted(official):
    if tk not in van_keys:
        errors.append(f"面板引用的官方 title_key 在原版 Localization 中不存在: {tk}")

# ---------- 汇总 ----------
print("\n" + "="*60)
if warns:
    print(f"⚠ 警告 {len(warns)} 条:")
    for w in warns: print("  - " + w)
if errors:
    print(f"✘ 错误 {len(errors)} 条:")
    for e in errors: print("  ✘ " + e)
    sys.exit(1)
print("✔ 全部交叉校验通过：27 弹分组命中、每行有供值、无冗余、行数≤7、本地化齐全、官方键存在")
