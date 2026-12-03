
# -*- coding: utf-8 -*-
"""把 build/ 三份 XML 与本地化行合并进 ZZZ_XinMod_UL（带备份 + CRLF 统一）"""
import os, shutil, xml.etree.ElementTree as ET, datetime
GAME=r"E:\Steam\steamapps\common\7 Days To Die"; MOD=os.path.join(GAME,"Mods","ZZZ_XinMod_UL")
HERE=os.path.dirname(os.path.abspath(__file__)); B=os.path.join(HERE,"build")
STAMP=datetime.datetime.now().strftime("%Y%m%d_%H%M%S")
BK=os.path.join(MOD,"backups","xinench_"+STAMP); os.makedirs(BK,exist_ok=True)

def inner(path):
    t=open(path,encoding="utf-8").read()
    return t[t.index("<configs>")+len("<configs>"):t.rindex("</configs>")]

def merge(fname, block):
    p=os.path.join(MOD,"Config",fname)
    if not os.path.exists(p): print("SKIP(缺失):",fname); return
    shutil.copy2(p,os.path.join(BK,fname))
    t=open(p,encoding="utf-8").read()
    i=t.rindex("</configs>")
    t=t[:i]+block.rstrip()+"\n"+t[i:]
    t=t.replace("\r\n","\n").replace("\n","\r\n")
    open(p,"w",encoding="utf-8",newline="").write(t)
    print("merged:",fname,len(t),"B")

merge("item_modifiers.xml", inner(os.path.join(B,"item_modifiers_append.xml")))
merge("buffs.xml",           inner(os.path.join(B,"buffs_append.xml")))
merge("loot.xml",            inner(os.path.join(B,"loot_append.xml")))

# 本地化
loc=os.path.join(MOD,"Config","Localization.txt")
shutil.copy2(loc,os.path.join(BK,"Localization.txt"))
rows=open(os.path.join(B,"localization_rows.csv"),encoding="utf-8").read().splitlines()[1:]
keys=set(r.split(",")[0] for r in rows)
have=set(l.split(",")[0] for l in open(loc,encoding="utf-8").read().splitlines())
new=[r for r in rows if r.split(",")[0] not in have]
with open(loc,"a",encoding="utf-8",newline="") as f:
    f.write("\n".join(new)+"\n")
print("localization +%d 行 (已存在跳过 %d)"%(len(new),len(rows)-len(new)))

# 校验
for f in ("item_modifiers.xml","buffs.xml","loot.xml"):
    p=os.path.join(MOD,"Config",f)
    try:
        ET.parse(p); print("XML OK :",f)
    except Exception as e:
        print("XML FAIL:",f,e)
im=open(os.path.join(MOD,"Config","item_modifiers.xml"),encoding="utf-8").read()
print("xinMod_Ench 条目:", im.count('name="xinMod_Ench_'))
print("备份目录:", BK)
