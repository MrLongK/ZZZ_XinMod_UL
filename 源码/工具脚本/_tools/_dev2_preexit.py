
# -*- coding: utf-8 -*-
import os, hashlib, glob, json
MOD = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL"
CACHE = r"C:/Users/Administrator/AppData/Roaming/7DaysToDie/UndeadLegacy/XmlCache"
SAVE = r"C:/Users/Administrator/AppData/Roaming/7DaysToDie/UndeadLegacy/Saves/Juvupe Valley/My Game2/Player"
def st(p):
    if not os.path.exists(p): return None
    raw = open(p,"rb").read()
    return {"path": p, "bytes": len(raw), "md5": hashlib.md5(raw).hexdigest(), "mtime": os.path.getmtime(p)}
targets = [
 MOD + "/02-001_Hub.dll", MOD + "/02-001_Hub.dll.new",
 MOD + "/06-020_XinCompass.dll", MOD + "/06-020_XinCompass.dll.new",
 MOD + "/plugins/XinBloodMoonCareer.dll.new",
 CACHE + "/items.xml", CACHE + "/item_modifiers.xml", CACHE + "/ui_display.xml",
]
out = {}
for t in targets:
    out[t.split("/")[-1] + ("(" + t.split("/")[-2] + ")" if "plugins" in t else "")] = st(t)
print(json.dumps(out, ensure_ascii=False, indent=1))
print("--- 目录里带 .new / .bak 的所有文件 ---")
for p in glob.glob(MOD + "/*.new") + glob.glob(MOD + "/*.bak*") + glob.glob(MOD + "/plugins/*.new"):
    print(os.path.basename(p), os.path.getsize(p))
print("--- ttp 基线 ---")
for p in sorted(glob.glob(SAVE + "/*")):
    print(os.path.basename(p), os.path.getsize(p), hashlib.md5(open(p,"rb").read()).hexdigest()[:16])
