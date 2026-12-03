
# -*- coding: utf-8 -*-
import os,re
GAME=r"E:\Steam\steamapps\common\7 Days To Die"
MOD=os.path.join(GAME,"Mods","ZZZ_XinMod_UL")
SRC=[os.path.join(GAME,"Data","Config"),
     os.path.join(GAME,"Mods","UndeadLegacy","Config"),
     os.path.join(MOD,"Config")]

def alltext(ext=".xml"):
    blob=[]
    for d in SRC:
        for root,_,fs in os.walk(d):
            for f in fs:
                if f.endswith(ext):
                    try: blob.append(open(os.path.join(root,f),encoding="utf-8",errors="ignore").read())
                    except: pass
    return "\n".join(blob)

xml=alltext()
buff_names=set(re.findall(r'<buff name="([^"]+)"',xml))
pas_names=set(re.findall(r'passive_effect name="([^"]+)"',xml))
req_names=set(re.findall(r'requirement name="([^"]+)"',xml))
trg_names=set(re.findall(r'trigger="([a-zA-Z]+)"',xml))

im=open(os.path.join(MOD,"Config","item_modifiers.xml"),encoding="utf-8").read()
# 只看我们这段
part=im[im.index("xinEnchantMods"):] if "xinEnchantMods" in im else im
bm=open(os.path.join(MOD,"Config","buffs.xml"),encoding="utf-8").read()
bp=bm[bm.index('<buff name="xin_debuff_vuln_zombie"'):]
use_buffs=set(re.findall(r'buff="([^"]+)"',part))
use_pas=set(re.findall(r'passive_effect name="([^"]+)"',part+bp))
use_req=set(re.findall(r'requirement name="([^"]+)"',part+bp))
use_trg=set(re.findall(r'trigger="([a-zA-Z]+)"',part+bp))
print("引用的 buff 是否都存在:")
for b in sorted(use_buffs):
    print("  ", ("OK " if b in buff_names else "MISS"), b)
print("passive 未知:", sorted(use_pas-pas_names) or "无")
print("requirement 未知:", sorted(use_req-req_names) or "无")
print("trigger 未知:", sorted(use_trg-trg_names) or "无")
print("我们的 buff 定义:", sorted(b for b in buff_names if b.startswith("xin_")))
