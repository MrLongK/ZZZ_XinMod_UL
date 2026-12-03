
# -*- coding: utf-8 -*-
import os,re
HERE=os.path.dirname(os.path.abspath(__file__))
xml=open(os.path.join(HERE,"build","item_modifiers_append.xml"),encoding="utf-8").read()
full=re.findall(r'<item_modifier name="xinMod_Ench_([A-Za-z]+)"(.*?)</item_modifier>',xml,re.S)
rows=[]
for i,(iid,body) in enumerate(full,1):
    pas=re.findall(r'<passive_effect name="([^"]+)" operation="([^"]+)" value="([^"]+)"(?: tier="([^"]+)")?',body)
    buffs=re.findall(r'buff="([^"]+)"',body)
    reqs=list(dict.fromkeys(re.findall(r'requirement name="([^"]+)"',body)))
    main=pas[0] if pas else None
    extra=[]
    if buffs: extra.append("触发→"+",".join(buffs))
    if reqs and not (main and main[3]): extra.append("条件:"+",".join(reqs))
    rows.append("| %d | %s | %s | %s | %s |"%(i,iid,main[0] if main else "-", main[2] if main else "-", "；".join(extra) or "—"))
open(os.path.join(HERE,"build","mapping_table.md"),"w",encoding="utf-8").write("\n".join(rows))
print("rows:",len(rows))
print("\n".join(rows[:6]))
