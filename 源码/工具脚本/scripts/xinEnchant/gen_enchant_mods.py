
# -*- coding: utf-8 -*-
"""xinEnchantMods 生成器：item_modifier / buffs / Localization / loot 四件套"""
import os, re, sys, io
from xml.etree import ElementTree as ET

GAME = r"E:\Steam\steamapps\common\7 Days To Die"
MOD  = os.path.join(GAME, "Mods", "ZZZ_XinMod_UL")
OUT  = os.path.join(os.path.dirname(os.path.abspath(__file__)), "build")
os.makedirs(OUT, exist_ok=True)

# ---------- 类别 -> 丝带图标 ----------
ICON = {"strike":"xinEnchBookRed","element":"xinEnchBookOrange","control":"xinEnchBookYellow",
        "economy":"xinEnchBookGreen","operate":"xinEnchBookCyan","rhythm":"xinEnchBookBlue",
        "env":"xinEnchBookPurple","counter":"xinEnchBookWhite"}

# ---------- 47 项定义 ----------
# (序号, ID, 中文名, 英文名, 类别, 冲突组, 载体 passive, 基准值, 跨度, 额外效果)
# 载体 = 该附魔随品质缩放的主体数值；额外效果 = 触发型/条件型（固定值，报告注明降级）
P = {  # passive 名 -> (operation, 小数位)
 "EntityDamage":("perc_add",3),"TargetArmor":("perc_add",3),"BlockDamage":("perc_add",3),
 "StaminaLoss":("perc_add",3),"AttacksPerMinute":("perc_add",3),"Mobility":("perc_add",3),
 "PhysicalDamageResist":("perc_add",3),"DegradationPerUse":("perc_add",3),
 "LootQuantity":("perc_add",3),"LootDropProb":("perc_add",3),"PlayerExpGain":("perc_add",3),
 "HarvestCount":("perc_add",3),"HealthSteal":("perc_add",3),"StaminaChangeOT":("perc_add",3),
}
ITEMS = [
 (1,"Sharp","锋利","Sharpness","strike","A","EntityDamage",0.06,5.0,None),
 (2,"UndeadSlayer","亡灵杀手","Undead Slayer","strike","A","EntityDamage",0.02,5.0,("debuff","xin_debuff_vuln_zombie","zombie",35)),
 (3,"BeastSlayer","节肢杀手","Beast Slayer","strike","A","EntityDamage",0.02,5.0,("debuff","xin_debuff_vuln_animal","animal",35)),
 (4,"GiantSlayer","巨人杀手","Giant Slayer","strike","A","EntityDamage",0.02,4.0,("debuff","xin_debuff_vuln_giant","radiated",30)),
 (5,"Dragonslayer","屠龙","Dragonslayer","strike","A","EntityDamage",0.02,3.0,("debuff","xin_debuff_vuln_boss","boss",35)),
 (6,"ArmorPierce","破甲","Armor Piercing","strike","A2","TargetArmor",-0.05,4.0,None),
 (7,"Density","密度","Density","strike","","EntityDamage",0.05,3.0,None),
 (8,"HeavyBlow","重击","Heavy Blow","strike","","EntityDamage",0.06,3.5,None),
 (9,"Execute","处决","Execute","strike","","EntityDamage",0.02,4.0,("execdebuff","xin_debuff_execute",25)),
 (10,"PerfectStrike","完美打击","Perfect Strike","strike","","EntityDamage",0.05,3.0,None),
 (11,"FireAspect","火焰附加","Fire Aspect","element","Fire","EntityDamage",0.03,6.0,("proc","buffBurningElement",40)),
 (12,"FrostAspect","冰霜附加","Frost Aspect","element","Frost","EntityDamage",0.02,4.0,("proc","buffInjurySlow",30)),
 (13,"PoisonBlade","毒刃","Poison Blade","element","Poison","EntityDamage",0.02,5.0,("proc","xin_debuff_poison",35)),
 (14,"Bleed","出血","Bleed","element","Bleed","EntityDamage",0.02,5.0,("proc","buffInjuryBleedingOne",40)),
 (15,"Lightning","雷击","Lightning","element","Lightning","EntityDamage",0.02,5.0,("proc","buffShocked",25)),
 (16,"BloodDrinker","汲血","Blood Drinker","element","","HealthSteal",0.02,3.0,None),
 (17,"ManaDrinker","吸魔","Mana Drinker","element","","StaminaChangeOT",0.05,3.0,None),
 (18,"Knockback","击退","Knockback","control","","EntityDamage",0.02,3.0,("proc","buffInjuryKnockdown01",35)),
 (19,"Stun","眩晕","Stun","control","","EntityDamage",0.02,4.0,("proc","buffInjuryStunned02",25)),
 (20,"Cripple","致残","Cripple","control","","EntityDamage",0.02,3.0,("proc","buffBatterUpSlowDown",30)),
 (21,"Disarm","缴械","Disarm","control","","EntityDamage",0.02,2.0,("proc","buffInjuryKnockdown02",20)),
 (22,"Loot","抢夺","Looting","economy","C","LootQuantity",0.10,3.0,None),
 (23,"Durability","耐久","Durability","economy","D","DegradationPerUse",-0.15,3.0,None),
 (24,"XPRepair","经验修补","XP Repair","economy","D","PlayerExpGain",0.05,2.0,None),
 (25,"Scavenger","清道夫","Scavenger","economy","C","LootDropProb",0.10,3.0,None),
 (26,"WildLore","荒野学识","Wild Lore","economy","C","HarvestCount",0.10,3.0,None),
 (27,"Immortal","不朽","Immortal","economy","D","DegradationPerUse",-0.50,1.0,None),
 (28,"Lightweight","轻盈","Lightweight","operate","","StaminaLoss",-0.15,3.0,None),
 (29,"Swift","迅捷","Swiftness","operate","","AttacksPerMinute",0.05,3.0,None),
 (30,"Might","巨力","Might","operate","","BlockDamage",0.10,3.0,None),
 (31,"Nimble","灵巧","Nimbleness","operate","","Mobility",0.05,2.0,None),
 (32,"Combo","连击","Combo","rhythm","","EntityDamage",0.04,4.0,None),
 (33,"Charge","蓄力","Charge","rhythm","","EntityDamage",0.04,3.0,None),
 (34,"Berserk","狂战","Berserk","rhythm","","EntityDamage",0.08,3.5,("selfreq","Health","0.40")),
 (35,"Onslaught","猛攻","Onslaught","rhythm","","EntityDamage",0.03,3.0,("killbuff","xin_buff_onslaught")),
 (36,"Echo","回响","Echo","rhythm","","EntityDamage",0.05,2.5,None),
 (37,"ExecutionerBreath","处刑者之息","Executioner Breath","rhythm","","EntityDamage",0.02,1.0,("killbuff","xin_buff_stamina_refill")),
 (38,"SoulHarvest","灵魂收割","Soul Harvest","rhythm","","EntityDamage",0.03,4.0,("killbuff","xin_buff_soulharvest")),
 (39,"NightWalker","夜行者","Night Walker","env","E","EntityDamage",0.05,3.0,("isnight",)),
 (40,"BloodMoon","血月狂热","Blood Moon Frenzy","env","E","EntityDamage",0.07,3.0,("isnight",)),
 (41,"Dawn","晨曦","Dawn","env","E","Mobility",0.05,2.5,("daytime",)),
 (42,"HellInfusion","地狱灌注","Hell Infusion","env","E","EntityDamage",0.04,3.0,("proc","buffBurningElement",30)),
 (43,"RainBaptism","雨水洗礼","Rain Baptism","env","E","AttacksPerMinute",0.05,2.5,("outdoor",)),
 (44,"Thorns","荆棘","Thorns","counter","","PhysicalDamageResist",0.02,4.0,("onhit_self","buffInjuryBleedingOne",30)),
 (45,"FrostSpike","寒霜之刺","Frost Spike","counter","","PhysicalDamageResist",0.02,3.0,("onhit_self","buffInjurySlow",30)),
 (46,"Rebound","回弹","Rebound","counter","","PhysicalDamageResist",0.02,3.0,("onhit_self","buffInjuryKnockdown01",25)),
 (47,"Guard","守势","Guard","counter","","PhysicalDamageResist",0.04,3.0,None),
]
assert len(ITEMS)==47, len(ITEMS)

MELEE_BLOCKED = "noMods,tool,ranged,gun,armor,parts,admin,zombieHand"

def fmt(v, d):
    s = ("%."+str(d)+"f") % v
    s = s.rstrip("0").rstrip(".") if "." in s else s
    return s if s not in ("-0","") else "0"

def tags_for(group, iid):
    ts = ["xinEnch"+iid]                     # 同 ID 禁重复
    if group:
        ts.insert(0, "xinEnchGrp"+group)     # 组内互斥
    return ",".join(ts)

def build_item(seq,iid,cn,en,cls,grp,pname,base,span,extra):
    op,d = P[pname]
    lo = fmt(base,d); hi = fmt(base*span,d)
    L = []
    L.append('\t<!-- %02d %s %s -->' % (seq, cn, en))
    L.append('\t<item_modifier name="xinMod_Ench_%s" installable_tags="melee" modifier_tags="%s" blocked_tags="%s" type="attachment">'
             % (iid, tags_for(grp,iid), MELEE_BLOCKED))
    L.append('\t\t<property name="Extends" value="modGeneralMaster"/>')
    L.append('\t\t<property name="CustomIcon" value="%s"/>' % ICON[cls])
    L.append('\t\t<property name="DescriptionKey" value="xinMod_Ench_%sDesc"/>' % iid)
    L.append('\t\t<property name="EconomicValue" value="%d"/>' % (600 if grp else 500))
    L.append('\t\t<property name="MaxModsAllowed" value="1"/>')
    L.append('\t\t<property name="TraderStageTemplate" value="modsTier2"/>')
    L.append('\t\t<effect_group>')
    if extra and extra[0]=="selfreq":
        L.append('\t\t\t<requirement name="StatComparePercCurrentToMax" target="self" stat="%s" operation="LTE" value="%s"/>' % (extra[1],extra[2]))
    elif extra and extra[0]=="isnight":
        L.append('\t\t\t<requirement name="IsNight"/>')
    elif extra and extra[0]=="daytime":
        L.append('\t\t\t<requirement name="TimeOfDay" operation="GTE" value="600"/>')
        L.append('\t\t\t<requirement name="TimeOfDay" operation="LTE" value="1800"/>')
    elif extra and extra[0]=="outdoor":
        L.append('\t\t\t<requirement name="IsIndoors" invert="true"/>')
    if lo!=hi:
        L.append('\t\t\t<passive_effect name="%s" operation="%s" value="%s,%s" tier="1,90"/>' % (pname,op,lo,hi))
    else:
        L.append('\t\t\t<passive_effect name="%s" operation="%s" value="%s"/>' % (pname,op,lo))
    L.append('\t\t</effect_group>')
    # --- 触发/条件型附加 ---
    if extra:
        k = extra[0]
        if k=="debuff":
            buff,tag,ch = extra[1],extra[2],extra[3]
            L.append('\t\t<effect_group tiered="false">')
            L.append('\t\t\t<requirement name="RandomRoll" seed_type="Random" target="self" min_max="0,100" operation="LTE" value="%d"/>'%ch)
            L.append('\t\t\t<requirement name="EntityTagCompare" target="other" tags="%s"/>'%tag)
            L.append('\t\t\t<triggered_effect trigger="onSelfAttackedOther" action="AddBuff" target="other" buff="%s"/>'%buff)
            L.append('\t\t</effect_group>')
        elif k=="execdebuff":
            buff,ch = extra[1],extra[2]
            L.append('\t\t<effect_group tiered="false">')
            L.append('\t\t\t<requirement name="RandomRoll" seed_type="Random" target="self" min_max="0,100" operation="LTE" value="%d"/>'%ch)
            L.append('\t\t\t<requirement name="StatComparePercCurrentToMax" target="other" stat="Health" operation="LTE" value="0.25"/>')
            L.append('\t\t\t<triggered_effect trigger="onSelfAttackedOther" action="AddBuff" target="other" buff="%s"/>'%buff)
            L.append('\t\t</effect_group>')
        elif k=="proc":
            buff,ch = extra[1],extra[2]
            L.append('\t\t<effect_group tiered="false">')
            L.append('\t\t\t<requirement name="RandomRoll" seed_type="Random" target="self" min_max="0,100" operation="LTE" value="%d"/>'%ch)
            L.append('\t\t\t<triggered_effect trigger="onSelfAttackedOther" action="AddBuff" target="other" buff="%s"/>'%buff)
            L.append('\t\t</effect_group>')
        elif k=="killbuff":
            L.append('\t\t<effect_group tiered="false">')
            L.append('\t\t\t<triggered_effect trigger="onSelfKilledOther" action="AddBuff" target="self" buff="%s"/>'%extra[1])
            L.append('\t\t</effect_group>')
        elif k=="onhit_self":
            buff,ch = extra[1],extra[2]
            L.append('\t\t<effect_group tiered="false">')
            L.append('\t\t\t<requirement name="RandomRoll" seed_type="Random" target="self" min_max="0,100" operation="LTE" value="%d"/>'%ch)
            L.append('\t\t\t<triggered_effect trigger="onOtherDamagedSelf" action="AddBuff" target="other" buff="%s"/>'%buff)
            L.append('\t\t</effect_group>')
    L.append('\t</item_modifier>')
    return "\n".join(L)

block = "\n\n".join(build_item(*it) for it in ITEMS)
xml_mods = ('<?xml version="1.0" encoding="UTF-8"?>\n<configs>\n'
            '\t<!-- ===== xinEnchantMods：47 种近战附魔书（UL 原生配件）===== -->\n'
            '\t<append xpath="/item_modifiers">\n' + block + '\n\t</append>\n</configs>\n')
open(os.path.join(OUT,"item_modifiers_append.xml"),"w",encoding="utf-8").write(xml_mods)

# ---------- buffs ----------
BUFFS = [
 ("xin_debuff_vuln_zombie","PhysicalDamageResist","-0.25","4","僵尸易伤"),
 ("xin_debuff_vuln_animal","PhysicalDamageResist","-0.25","4","动物易伤"),
 ("xin_debuff_vuln_giant","PhysicalDamageResist","-0.30","4","巨型/辐射易伤"),
 ("xin_debuff_vuln_boss","PhysicalDamageResist","-0.35","4","BOSS易伤"),
 ("xin_debuff_execute","PhysicalDamageResist","-0.50","3","处决易伤"),
 ("xin_debuff_poison","HealthChangeOT","-0.6","5","毒伤DoT"),
]
KILL_BUFFS = [
 ("xin_buff_onslaught",[("AttacksPerMinute","perc_add","0.25",""),("EntityDamage","perc_add","0.15","")],"5"),
 ("xin_buff_stamina_refill",[("StaminaChangeOT","base_add","40","")],"1"),
 ("xin_buff_soulharvest",[("EntityDamage","perc_add","0.02","")],"45"),
]
bl=[]
for name,pn,val,dur,cn in BUFFS:
    bl.append('\t<buff name="%s" name_key="%s" description_key="%s_desc" icon="ui_game_symbol_skull" icon_color="255,80,80">' % (name,name,name))
    bl.append('\t\t<damage_type value="stun"/><stack_type value="replace"/><duration value="%s"/><display_value value="duration"/>'%dur)
    bl.append('\t\t<effect_group>')
    bl.append('\t\t\t<passive_effect name="%s" operation="perc_add" value="%s" duration="0,%s"/>'%(pn,val,dur))
    bl.append('\t\t</effect_group>')
    bl.append('\t</buff>')
for name,effs,dur in KILL_BUFFS:
    bl.append('\t<buff name="%s" name_key="%s" description_key="%s_desc" icon="ui_game_symbol_hand" icon_color="120,255,120">'%(name,name,name))
    bl.append('\t\t<stack_type value="replace"/><duration value="%s"/><display_value value="duration"/>'%dur)
    bl.append('\t\t<effect_group>')
    for pn,op,v,_ in effs:
        bl.append('\t\t\t<passive_effect name="%s" operation="%s" value="%s"/>'%(pn,op,v))
    bl.append('\t\t</effect_group>')
    bl.append('\t</buff>')
xml_buffs = ('<?xml version="1.0" encoding="UTF-8"?>\n<configs>\n\t<append xpath="/buffs">\n'
             + "\n".join(bl) + '\n\t</append>\n</configs>\n')
open(os.path.join(OUT,"buffs_append.xml"),"w",encoding="utf-8").write(xml_buffs)

# ---------- loot ----------
T1=os.path.join(GAME,"Data","Config","loot.xml"); T2=os.path.join(GAME,"Mods","UndeadLegacy","Config","loot.xml")
T3=os.path.join(GAME,"Mods","UndeadLegacy","Config","Custom","loot_groups.xml")
names=set()
for f in (T1,T2,T3):
    if os.path.exists(f):
        s=open(f,encoding="utf-8",errors="ignore").read()
        names|={m for m in re.findall(r'<lootgroup name="([A-Za-z0-9_]*)"',s)}
melee_groups=sorted(n for n in names if n.lower().startswith("modmelee"))
rare={"economy"}
ll=['<?xml version="1.0" encoding="UTF-8"?>','<configs>']
for g in melee_groups:
    ll.append('\t<!-- 汇入既有掉落组 %s（append-only）-->'%g)
    ll.append('\t<append xpath="/lootcontainers/lootgroup[@name=\'%s\']">'%g)
    for seq,iid,cn,en,cls,grp,pname,base,span,extra in ITEMS:
        prob = "0.25" if cls in rare else ("0.5" if cls in ("element","rhythm","counter","env") else "0.8")
        ll.append('\t\t<item name="xinMod_Ench_%s" prob="%s"/>'%(iid,prob))
    ll.append('\t</append>')
ll.append('</configs>')
open(os.path.join(OUT,"loot_append.xml"),"w",encoding="utf-8").write("\n".join(ll)+"\n")

# ---------- Localization ----------
rows=[]
hdr="Key,File,Type,UsedInMainMenu,NoTranslate,english,Context / Alternate Text,german,spanish,french,italian,japanese,koreana,polish,brazilian,russian,turkish,schinese,tchinese"
def row(k,en,zh):
    return "%s,Items,Item,,,%s,,,,,,,,,,,,%s,%s"%(k,en,zh,zh)
for seq,iid,cn,en,cls,grp,pname,base,span,extra in ITEMS:
    rows.append(row("xinMod_Ench_%s"%iid, "Enchant Book: %s"%en, "附魔书·%s"%cn))
    rows.append(row("xinMod_Ench_%sDesc"%iid,
        "Install into a melee weapon to gain %s. Effect scales with this book's quality (1-90)."%en,
        "装入近战武器后获得「%s」。效果随本书品质（1-90）线性增强。"%cn))
open(os.path.join(OUT,"localization_rows.csv"),"w",encoding="utf-8").write(hdr+"\n"+"\n".join(rows)+"\n")

# ---------- 静态校验 ----------
for f in ("item_modifiers_append.xml","buffs_append.xml","loot_append.xml"):
    p=os.path.join(OUT,f)
    try:
        ET.parse(p); print("XML OK :", f)
    except Exception as e:
        print("XML FAIL:", f, e)
print("配件条目数:", xml_mods.count("<item_modifier "))
print("buffs 数:", xml_buffs.count("<buff "))
print("loot 汇入组:", melee_groups)
print("本地化行:", len(rows))
