
import re,os
MOD=r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
im=open(os.path.join(MOD,"Config","item_modifiers.xml"),encoding="utf-8").read()
loc=open(os.path.join(MOD,"Config","Localization.txt"),encoding="utf-8").read()
ids=re.findall(r'<item_modifier name="xinMod_Ench_([A-Za-z]+)"',im)
keys=set(l.split(",")[0] for l in loc.splitlines())
missing_name=[i for i in ids if "xinMod_Ench_"+i not in keys]
missing_desc=[i for i in ids if "xinMod_Ench_%sDesc"%i not in keys]
dk=set(re.findall(r'DescriptionKey" value="([^"]+)"',im[im.index("xinEnchantMods"):]))
print("配件数:",len(ids),"唯一:",len(set(ids)))
print("缺显示名:",missing_name or "无")
print("缺描述:",missing_desc or "无")
print("DescriptionKey 总数:",len(dk),"全命中本地化:", all(k in keys for k in dk))
# icon 存在性
for i,c in [("Sharp","Red")]: pass
icons=set(re.findall(r'CustomIcon" value="([^"]+)"',im[im.index("xinEnchantMods"):]))
ape=os.path.join(MOD,"UIAtlases","ItemIconAtlas")
miss=[c for c in icons if not os.path.exists(os.path.join(ape,c+".png"))]
print("引用图标:",sorted(icons))
print("缺图标文件:",miss or "无")
