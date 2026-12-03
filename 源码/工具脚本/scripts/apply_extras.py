#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""xinEnchantBooks 扩展 XML 落盘：方块 / 配方 / 掉落池 / 残页 / 本地化
特性：备份到工作区 backups\、lxml 校验、幂等（重复跑不重复插入）
用法: python apply_extras.py [--dry]
"""
import os, sys, shutil, datetime
from lxml import etree
import importlib.util

WS  = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
DATA= r"E:\Steam\steamapps\common\7 Days To Die\Data\Config"
BK  = os.path.join(WS, "backups")

# 复用生成器的数据表
spec = importlib.util.spec_from_file_location("gen", os.path.join(WS, "scripts", "gen_enchant_books.py"))
gen = importlib.util.module_from_spec(spec); spec.loader.exec_module(gen)
E, ROMAN, RARITY = gen.E, gen.ROMAN, gen.RARITY

MARK = "xinEnchantBooks ext"

def books_by_rarity():
    d = {"普通": [], "稀有": [], "史诗": [], "传说": []}
    for e in E:
        (i, short, cn, mx, ch, grp, rar, desc, pe, db) = e
        for lv in range(1, mx + 1):
            d[rar].append("xinBook_Ench_%s_%s" % (short, ROMAN[lv-1]))
    return d

POOL = {"普通": "xinEnchPoolCommon", "稀有": "xinEnchPoolRare",
        "史诗": "xinEnchPoolEpic", "传说": "xinEnchPoolLegendary"}

def loot_root():
    r = etree.parse(os.path.join(DATA, "loot.xml")).getroot()
    return r.tag

def build_loot():
    b = books_by_rarity()
    root = loot_root()
    s = []
    s.append(f'<append xpath="/{root}/lootgroup">')
    for rar, gname in POOL.items():
        s.append(f'\t<!-- {rar}附魔书池（{len(b[rar])} 本） -->')
        s.append(f'\t<lootgroup name="{gname}">')
        for bn in b[rar]:
            s.append(f'\t\t<item name="{bn}" prob="1"/>')
        s.append('\t</lootgroup>')
    s.append('</append>')
    # 丧尸尸体 9 个基础组注入，按稀有度概率
    probs = {"普通": "2", "稀有": "1", "史诗": "0.4", "传说": "0.15"}
    base = ["groupZpackReg", "groupZpackNurse", "groupZpackLab", "groupZpackUtility",
            "groupZpackSoldier", "groupZpackThug", "groupZpackStrong", "groupZpackBoss",
            "groupZpackPlague"]
    for g in base:
        s.append(f'<append xpath="/{root}/lootgroup[@name=\'{g}\']">')
        for rar, gname in POOL.items():
            s.append(f'\t<item group="{gname}" prob="{probs[rar]}"/>')
        s.append('</append>')
    return "\n".join(s)

def build_blocks():
    return f'''<append xpath="/blocks">
	<!-- 附魔台：无 Unity 环境下的占位形态（继承原版 workbench 的模型/碰撞/交互）
	     待 Unity 2022.3.62f2 导出 xinEnchantTable.unity3d 后，替换 Model 指向自定义 prefab -->
	<block name="xinEnchantTable">
		<property name="Extends" value="workbench"/>
		<property name="DescriptionKey" value="xinEnchantTableDesc"/>
		<property name="CustomIcon" value="xinEnchBookIcon"/>
		<property name="CreativeMode" value="Player"/>
		<property name="WorkstationIcon" value="xinEnchBookIcon"/>
	</block>
</append>'''

def build_recipes():
    return f'''<append xpath="/recipes">
	<!-- 附魔台：锻铁×4 + 纸×8 + 机械零件×2 + 公爵币×500 -->
	<recipe name="xinEnchantTable" count="1" craft_time="12" craft_exp_gain="0">
		<ingredient name="resourceForgedIron" count="4"/>
		<ingredient name="resourcePaper" count="8"/>
		<ingredient name="resourceMechanicalParts" count="2"/>
		<ingredient name="casinoCoin" count="500"/>
	</recipe>
	<!-- 残页 → 指定普通书（随机化产物需 C#，纯 XML 无法随机产出；先固定为锋利 I 作保底） -->
	<recipe name="xinBook_Ench_sharp_I" count="1" craft_time="6" craft_exp_gain="0">
		<ingredient name="xinBook_Page" count="10"/>
		<ingredient name="resourcePaper" count="2"/>
		<ingredient name="resourceGlue" count="1"/>
	</recipe>
</append>'''

def build_page_item():
    return '''<append xpath="/items">
	<!-- 附魔残页：附魔书碎片，10 张可换一本普通书 -->
	<item name="xinBook_Page">
		<property name="Extends" value="schematicMaster"/>
		<property name="CustomIcon" value="xinEnchBookIcon"/>
		<property name="CustomIconTint" value="BBBBBB"/>
		<property name="Stacksize" value="100"/>
		<property name="DescriptionKey" value="xinBook_PageDesc"/>
	</item>
</append>'''

def build_localization():
    rows = []
    rows.append(("xinEnchantTable", "blocks", "附魔台 (Enchanting Table)", "附魔台"))
    rows.append(("xinEnchantTableDesc", "blocks", "A table for enchanting melee weapons with books.", "用来把附魔书装到近战武器上的台子。"))
    rows.append(("xinBook_Page", "items", "Enchant Page", "附魔残页"))
    rows.append(("xinBook_PageDesc", "items", "Ten pages can be exchanged for one common enchant book.", "十张残页可换一本普通附魔书。"))
    return rows

def insert(mod_file, patch, tag_check, dry):
    p = os.path.join(MOD, "Config", mod_file)
    if not os.path.exists(p):
        print("缺失:", p); return False
    with open(p, encoding="utf-8-sig") as f:
        cur = f.read()
    if tag_check in cur:
        print("已存在，跳过:", mod_file); return True
    idx = cur.rfind("</configs>")
    if idx < 0:
        print("无 </configs>:", mod_file); return False
    merged = cur[:idx] + "\n<!-- ===== " + MARK + "（脚本生成，勿手改） ===== -->\n" + patch + "\n" + cur[idx:]
    try:
        etree.fromstring(merged.encode("utf-8"))
    except Exception as e:
        print("!! 合并后非法 XML:", mod_file, e); return False
    if dry:
        print("[dry]", mod_file, "+", len(patch.splitlines()), "行"); return True
    os.makedirs(BK, exist_ok=True)
    stamp = datetime.datetime.now().strftime("%Y%m%d_%H%M%S")
    shutil.copy2(p, os.path.join(BK, mod_file + ".bak_xinExt_" + stamp))
    with open(p, "w", encoding="utf-8", newline="\n") as f:
        f.write(merged)
    print("OK", mod_file, "+", len(patch.splitlines()), "行")
    return True

def append_localization(dry):
    p = os.path.join(MOD, "Config", "Localization.txt")
    with open(p, encoding="utf-8-sig") as f:
        cur = f.read()
    if "xinEnchantTableDesc" in cur:
        print("本地化已存在，跳过"); return True
    lines = []
    for k, f_, en, cn in build_localization():
        en2 = en.replace(",", " ")
        cn2 = cn.replace(",", "、")
        lines.append("%s,%s,Text,false,false,%s,%s" % (k, f_, en2, cn2))
    txt = cur.rstrip("\n") + "\n# ===== xinEnchantBooks =====\n" + "\n".join(lines) + "\n"
    if dry:
        print("[dry] Localization +", len(lines), "行"); return True
    os.makedirs(BK, exist_ok=True)
    stamp = datetime.datetime.now().strftime("%Y%m%d_%H%M%S")
    shutil.copy2(p, os.path.join(BK, "Localization.txt.bak_xinExt_" + stamp))
    with open(p, "w", encoding="utf-8", newline="\n") as f:
        f.write(txt)
    print("OK Localization +", len(lines), "行")
    return True

def main():
    dry = "--dry" in sys.argv
    ok = True
    ok &= insert("blocks.xml",  build_blocks(),  'name="xinEnchantTable"', dry)
    ok &= insert("recipes.xml", build_recipes(), 'name="xinEnchantTable"', dry)
    ok &= insert("loot.xml",    build_loot(),    "xinEnchPoolCommon",    dry)
    ok &= insert("items.xml",   build_page_item(),'name="xinBook_Page"',  dry)
    ok &= append_localization(dry)
    print("DONE" if ok else "FAILED")

if __name__ == "__main__":
    main()
