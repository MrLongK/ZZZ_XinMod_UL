# -*- coding: utf-8 -*-
"""
修复：给自研 4 件瞄具补上 UL 瞄具都有的「关掉枪模自带 StockSights 节点」语句。
依据：UL item_modifiers.xml L1553/1649/1722（ScopeSmall/Medium/Large 的 General 组）：
   <triggered_effect trigger="onSelfHoldingItemCreated" action="SetTransformActive" active="false"
       parent_transform="#HeldItemRoot" transform_path="StockSights">
       <requirement name="HoldingItemHasTags" tags="stockSights"/>
   </triggered_effect>
带 stockSights tag 的 UL 枪（8 把）：AKM12 / M4 / MP5 / R90 / AT4 / Spas / SRD63 / M82(HSR-82)
"""
import io
from lxml import etree

P = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
SCOPES = ["modGunXinSkullScope", "modGunXinTorsoScope", "modGunXinLimbScope", "modGunXinThermalScope"]

tree = etree.parse(P)
changed = []

for n in SCOPES:
    node = tree.xpath("/configs/append/item_modifier[@name=$n]", n=n)
    if not node:
        print("!! 未找到", n)
        continue
    m = node[0]
    # 定位 internal 组
    internal = None
    for g in m.xpath("effect_group"):
        for req in g.xpath("requirement[@name='HoldingItemHasTags']"):
            if req.get("tags") == "attachmentsIncluded":
                internal = g
                break
        if internal is not None:
            break
    if internal is None:
        print("!! 未找到 internal 组:", n)
        continue
    # 已存在则不重复
    if internal.xpath("triggered_effect[@transform_path='StockSights']"):
        print("  已存在 StockSights 语句，跳过:", n)
        continue

    te = etree.SubElement(internal, "triggered_effect")
    te.set("trigger", "onSelfHoldingItemCreated")
    te.set("action", "SetTransformActive")
    te.set("active", "false")
    te.set("parent_transform", "#HeldItemRoot")
    te.set("transform_path", "StockSights")
    rq = etree.SubElement(te, "requirement")
    rq.set("name", "HoldingItemHasTags")
    rq.set("tags", "stockSights")
    changed.append(n)

print("修改件数:", len(changed), changed)

if changed:
    with io.open(P, "rb") as f:
        src = f.read()
    with io.open(P + ".bak_stocksights", "wb") as f:
        f.write(src)
    tree.write(P, encoding="UTF-8", xml_declaration=True)
    print("已写盘，备份:", P + ".bak_stocksights")
