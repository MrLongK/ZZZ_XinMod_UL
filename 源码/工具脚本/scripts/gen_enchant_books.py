#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
xinEnchantBooks XML 生成器（数据驱动，数值集中在此，不散落 XML）
产物 -> artifacts/xinEnchantBooks/  校验通过后才追加进模组 Config。
"""
import os, html
from collections import defaultdict

OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
                   "artifacts", "xinEnchantBooks")
ROMAN = ["I", "II", "III", "IV", "V"]

# ── 稀有度 → 图标染色（MC 附魔书统一图标 + tint 区分稀有度，免画 141 张图）
RARITY = {
    "普通": ("FFFFFF", 250),
    "稀有": ("00FF55", 800),
    "史诗": ("AA55FF", 2000),
    "传说": ("FF9900", 5000),
}

# ── 47 种附魔数据表
# ch: 被=buff被动 / 命=命中补丁 / 杀=击杀补丁 / 受=受击补丁 / 补=耐久补丁
# pe: (passive_effect 名, operation, 每级值, tags) —— 仅 ch=='被' 且已核实属性
# db: (damage_type, stack_type, 时长, [(pe名, op, 每级值)]) —— 目标侧减益
E = [
 # id short 中文名 最大级 通道 组 稀有 效果描述 pe / db
 (1,"sharp","锋利",5,"被","A","普通","挥砍更狠，一刀更比一刀重。",
  ("EntityDamage","perc_add",0.06,"melee"),None),
 (2,"undead","亡灵杀手",5,"被","A","普通","对腐坏之躯格外锋利。",
  ("EntityDamage","perc_add",0.10,"zombie"),None),
 (3,"arthropod","节肢杀手",5,"被","A","普通","野兽与异种在你面前更脆弱。",
  ("EntityDamage","perc_add",0.10,"animal"),None),
 (4,"giant","巨人杀手",3,"被","A","稀有","体型越庞大，伤口越深。",("EntityDamage","perc_add",0.08,None),None),
 (5,"dragon","屠龙",2,"被","A","传说","面对精英与首领，刃口燃起杀意。",
  ("EntityDamage","perc_add",0.25,"boss"),None),
 (6,"armorpen","破甲",4,"被","A2","稀有","护甲在它面前只是一层薄纸。",("EntityPenetrationCount","add",1.0,None),None),
 (7,"density","密度",3,"被","-","稀有","从高处落下的一击格外沉重。",("EntityDamage","perc_add",0.07,None),None),
 (8,"heavy","重击",3,"被","-","普通","命中要害时，力量成倍释放。",("EntityDamage","perc_add",0.05,None),None),
 (9,"execute","处决",3,"命","-","史诗","残血的目标，活不过下一次挥击。",None,None),
 (10,"backstrike","完美打击",3,"命","-","稀有","从背后出手，最为致命。",None,None),
 (11,"fire","火焰附加",2,"命","B","普通","命中时点燃目标，火光会替你继续战斗。",None,
  ("heat","replace",4,[("HealthChangeOT","base_subtract","5,8")])),
 (12,"frost","冰霜附加",2,"命","B","普通","寒气顺着伤口爬进骨头。",None,
  ("stun","replace",3,[("RunSpeed","perc_subtract","0.30,0.45"),("WalkSpeed","perc_subtract","0.30,0.45")])),
 (13,"poison","毒刃",3,"命","B","稀有","伤口不会愈合，只会慢慢烂下去。",None,
  ("Bashing","replace",5,[("HealthChangeOT","base_subtract","4,6,8")])),
 (14,"bleed","出血",3,"命","B","普通","血流不止，力气随血一起流走。",None,
  ("bloodloss","replace",6,[("HealthChangeOT","base_subtract","5,8,11")])),
 (15,"lightning","雷击",3,"命","B","史诗","天雷顺着刃口落下，还会跳向旁人。",None,("electrical","replace",3,[("RunSpeed","perc_subtract","0.3,0.4,0.5")])),
 (16,"lifesteal","汲血",2,"命","B","稀有","每道伤口都替你续上一口气。",None,None),
 (17,"manasteal","吸魔",2,"命","B","普通","抽走对方的气力，补回自己的。",None,None),
 (18,"knockback","击退",2,"被","-","普通","一击之下，目标踉跄后退。",
  None,None),
 (19,"daze","眩晕",2,"命","-","稀有","眼前一花，攻势就断了。",None,None),
 (20,"cripple","致残",2,"命","-","稀有","手脚不听使唤，出手越来越慢。",None,("Bashing","replace",6,[("RunSpeed","perc_subtract","0.35,0.5"),("WalkSpeed","perc_subtract","0.35,0.5")])),
 (21,"disarm","缴械",1,"命","-","史诗","一记打在手上，武器脱手飞出。",None,None),
 (22,"looting","抢夺",3,"被","C","稀有","倒下的人，身上总能多掏出点什么。",("LootProb","perc_add",0.10,None),None),
 (23,"durability","耐久",3,"被","D","普通","用得再狠，也不容易磨损。",
  ("DegradationPerUse","perc_subtract",0.20,"melee"),None),
 (24,"mending","经验修补",1,"杀","D","史诗","从经验里，修补自己的刃。",None,None),
 (25,"scavenger","清道夫",3,"被","C","史诗","搜刮得比谁都干净。",("LootProb","perc_add",0.15,None),None),
 (26,"wildlore","荒野学识",3,"被","C","传说","战利品在你手中化为见识。",("LootStage","add",1.0,None),None),
 (27,"immortal","不朽",1,"被","D","传说","它不会碎，最多只剩一口气。",("DegradationPerUse","perc_subtract",1.0,"melee"),None),
 (28,"light","轻盈",3,"被","-","普通","挥动起来，几乎感觉不到重量。",
  ("StaminaLoss","perc_subtract",0.10,"primary"),None),
 (29,"swift","迅捷",3,"被","-","普通","出手快得看不清。",
  ("AttacksPerMinute","perc_add",0.06,None),None),
 (30,"power","巨力",2,"被","-","普通","砸下去的力道，连石头都怕。",
  ("BlockDamage","perc_add",0.20,None),None),
 (31,"nimble","灵巧",1,"被","-","稀有","握在手里，脚步也轻快起来。",
  ("RunSpeed","perc_add",0.05,None),None),
 (32,"combo","连击",3,"命","-","史诗","一刀接一刀，越打越快。",None,None),
 (33,"charge","蓄力",3,"命","-","稀有","沉住气，第一击便是雷霆。",None,None),
 (34,"berserk","狂战",3,"被","-","史诗","越接近死亡，打得越凶。",
  ("EntityDamage","perc_add",0.15,None),None),
 (35,"onslaught","猛攻",2,"杀","-","稀有","解决一个，立刻扑向下一个。",None,None),
 (36,"echo","回响",2,"命","-","史诗","某些挥击，会再重来一次。",None,None),
 (37,"executioner","处刑者之息",1,"杀","-","稀有","击杀之后，呼吸重新变得平稳。",None,None),
 (38,"soulharvest","灵魂收割",3,"杀","-","传说","每一条命，都让你的刃更沉。",None,None),
 (39,"nightwalker","夜行者",2,"被","E","普通","黑暗里，你比它们更适应。",("EntityDamage","perc_add",0.10,None),None),
 (40,"bloodmoon","血月狂热",2,"被","E","稀有","红月升起时，杀意也随之高涨。",("EntityDamage","perc_add",0.12,None),None),
 (41,"dawn","晨曦",2,"被","E","普通","天亮之后，脚步格外轻快。",
  ("RunSpeed","perc_add",0.06,None),None),
 (42,"hellfire","地狱灌注",2,"被","E","稀有","灼热之地，反而让你更强大。",("EntityDamage","perc_add",0.10,None),None),
 (43,"raindance","雨水洗礼",1,"被","E","稀有","雨声里，挥击变得更流畅。",("AttacksPerMinute","perc_add",0.08,None),None),
 (44,"thorns","荆棘",3,"受","-","普通","碰它的人，自己也会疼。",None,None),
 (45,"frostspike","寒霜之刺",2,"受","-","稀有","攻击者被寒气反噬。",None,None),
 (46,"rebound","回弹",2,"受","-","稀有","打它的人，被弹了回去。",None,None),
 (47,"guard","守势",2,"被","-","普通","举着它，就像多了一层铠甲。",
  ("PhysicalDamageResist","perc_add",0.05,None),None),
]

def esc(s):
    return html.escape(str(s), quote=True)

def gen_buffs():
    """玩家侧被动 buff + 目标侧减益 buff"""
    lines = ['<append xpath="/buffs">']
    for e in E:
        (i, short, cn, mx, ch, grp, rar, desc, pe, db) = e
        # 目标侧减益（元素类）
        if db:
            dt, stack, dur, effs = db
            for lv in range(1, mx + 1):
                name = f"xin_debuff_{short}_{lv}"
                lines.append(f'\t<buff name="{name}" name_key="{name}Name" description_key="{name}Desc" '
                             f'icon="xinEnchBookIcon" icon_color="255,120,0" hidden="true">')
                lines.append(f'\t\t<damage_type value="{dt}"/>')
                lines.append(f'\t\t<stack_type value="{stack}"/>')
                lines.append(f'\t\t<duration value="{dur}"/>')
                lines.append('\t\t<effect_group>')
                for (pname, op, vals) in effs:
                    v = vals.split(",")
                    val = v[lv-1] if lv-1 < len(v) else v[-1]
                    lines.append(f'\t\t\t<passive_effect name="{pname}" operation="{op}" value="{val}"/>')
                lines.append('\t\t</effect_group>')
                lines.append('\t</buff>')
        # 玩家侧被动
        if pe and ch == "被":
            pname, op, per, tags = pe
            for lv in range(1, mx + 1):
                name = f"xin_ench_{short}_{lv}"
                val = round(per * lv, 4)
                lines.append(f'\t<buff name="{name}" hidden="true">')
                lines.append('\t\t<effect_group>')
                tattr = f' tags="{tags}"' if tags else ""
                if short == "berserk":  # 狂战：自身 HP<40% 才生效
                    lines.append('\t\t\t<requirement name="StatCompareCurrent" stat="Health" operation="LT" value="0.4"/>')
                if short == "nightwalker":  # 夜行者：夜间生效（19:00 之后；V2.6 无血月/天气 requirement）
                    lines.append('\t\t\t<requirement name="TimeOfDay" operation="GTE" value="1900"/>')
                lines.append(f'\t\t\t<passive_effect name="{pname}" operation="{op}" value="{val}"{tattr}/>')
                lines.append('\t\t</effect_group>')
                lines.append('\t</buff>')
            if short == "berserk":  # 附带攻速
                for lv in range(1, mx + 1):
                    name = f"xin_ench_{short}_as_{lv}"
                    lines.append(f'\t<buff name="{name}" hidden="true">')
                    lines.append('\t\t<effect_group>')
                    lines.append('\t\t\t<requirement name="StatCompareCurrent" stat="Health" operation="LT" value="0.4"/>')
                    lines.append(f'\t\t\t<passive_effect name="AttacksPerMinute" operation="perc_add" value="{round(0.10*lv,3)}"/>')
                    lines.append('\t\t</effect_group>')
                    lines.append('\t</buff>')
        # 猛攻（35）：击杀后临时攻速（由 C# 在击杀时挂载）
        if short == "onslaught":
            for lv in range(1, mx + 1):
                name = f"xin_ench_onslaught_{lv}"
                lines.append(f'\t<buff name="{name}" hidden="true" duration="10" stack_type="replace">')
                lines.append('\t\t<effect_group>')
                lines.append(f'\t\t\t<passive_effect name="AttacksPerMinute" operation="perc_add" value="{round(0.08*lv,3)}"/>')
                lines.append('\t\t</effect_group>')
                lines.append('\t</buff>')
        # 击退（18）：buff 内的命中触发 + Ragdoll
        if short == "knockback":
            for lv in range(1, mx + 1):
                name = f"xin_ench_knockback_{lv}"
                force = 200 + 60 * lv
                lines.append(f'\t<buff name="{name}" hidden="true">')
                lines.append('\t\t<effect_group>')
                lines.append('\t\t\t<triggered_effect trigger="onSelfAttackedOther" action="Ragdoll" '
                             f'target="other" duration=".2" force="{force}"/>')
                lines.append('\t\t</effect_group>')
                lines.append('\t</buff>')
    lines.append('</append>')
    return "\n".join(lines)

def gen_items():
    lines = ['<append xpath="/items">']
    for e in E:
        (i, short, cn, mx, ch, grp, rar, desc, pe, db) = e
        tint, price = RARITY[rar]
        for lv in range(1, mx + 1):
            rl = ROMAN[lv-1]
            name = f"xinBook_Ench_{short}_{rl}"
            lines.append(f'\t<!-- 附魔书：{cn} {rl}（#{i} / {rar} / 通道 {ch} / 冲突组 {grp}） -->')
            lines.append(f'\t<item name="{name}">')
            lines.append('\t\t<property name="Extends" value="schematicMaster"/>')
            lines.append('\t\t<property name="CustomIcon" value="xinEnchBookIcon"/>')
            lines.append(f'\t\t<property name="CustomIconTint" value="{tint}"/>')
            lines.append('\t\t<property name="Stacksize" value="64"/>')
            lines.append(f'\t\t<property name="DescriptionKey" value="{name}Desc"/>')
            lines.append('\t</item>')
    lines.append('</append>')
    return "\n".join(lines)

def gen_localization():
    rows = []
    for e in E:
        (i, short, cn, mx, ch, grp, rar, desc, pe, db) = e
        for lv in range(1, mx + 1):
            rl = ROMAN[lv-1]
            name = f"xinBook_Ench_{short}_{rl}"
            rows.append((name, "items", "附魔书·%s %s" % (cn, rl), "Enchant Book - %s %s" % (short.title(), rl)))
            rows.append((name + "Desc", "items", desc, desc))
        # buff 本地化
        if db:
            for lv in range(1, mx + 1):
                b = f"xin_debuff_{short}_{lv}"
                rows.append((b + "Name", "buffs", cn, cn))
                rows.append((b + "Desc", "buffs", desc, desc))
        if (pe and ch == "被") or short in ("knockback", "berserk"):
            for lv in range(1, mx + 1):
                b = f"xin_ench_{short}_{lv}"
                rows.append((b + "Name", "buffs", cn, cn))
                rows.append((b + "Desc", "buffs", desc, desc))
    # V2.6 真实表头是 19 列、逗号分隔：english=第6列，schinese=第18列，tchinese=第19列
    head = ("Key,File,Type,UsedInMainMenu,NoTranslate,english,Context / Alternate Text,"
            "german,spanish,french,italian,japanese,koreana,polish,brazilian,russian,turkish,"
            "schinese,tchinese")
    out = [head]
    EMPTY = [""] * 11   # 第7~17 列（Context / 德 西 法 意 日 韩 波 葡 俄 土）
    for k, f, cn_, en in rows:
        cn2 = cn_.replace(",", "、").replace("\n", " ")
        en2 = en.replace(",", " ").replace("\n", " ")
        out.append(",".join([k, f, "", "", "false", en2] + EMPTY + [cn2, cn2]))
    return "\n".join(out)

def main():
    os.makedirs(OUT, exist_ok=True)
    parts = {
        "buffs.xml": ("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<configs>\n" + gen_buffs() + "\n</configs>\n"),
        "items.xml": ("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<configs>\n" + gen_items() + "\n</configs>\n"),
        "Localization.csv": gen_localization(),
    }
    for fn, content in parts.items():
        p = os.path.join(OUT, fn)
        with open(p, "w", encoding="utf-8", newline="\n") as f:
            f.write(content)
        print("WROTE", p, len(content.splitlines()), "lines")

    # XML 结构校验（lxml，杜绝 not well-formed）
    from lxml import etree
    for fn in ("buffs.xml", "items.xml"):
        etree.parse(os.path.join(OUT, fn))
        print("XML OK:", fn)
    # 统计
    total_books = sum(e[3] for e in E)
    print("附魔数:", len(E), "书物品数:", total_books)

if __name__ == "__main__":
    main()
