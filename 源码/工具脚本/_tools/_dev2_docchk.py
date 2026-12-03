
import hashlib, os, glob
G = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL"
for f in ["02-001_Hub.dll", "02-001_Hub.dll.v271_hold_20261115_0115", "06-020_XinCompass.dll"]:
    p = os.path.join(G, f)
    raw = open(p, "rb").read()
    print("%-42s %8d B  md5 %s  mtime %s" % (f, len(raw), hashlib.md5(raw).hexdigest(),
          __import__("datetime").datetime.fromtimestamp(os.path.getmtime(p)).strftime("%Y-%m-%d %H:%M")))
print("--- 找 9_audio_mix.cfg ---")
hits = glob.glob(G + "/**/9_audio_mix.cfg", recursive=True)
print(hits if hits else "（不存在）")
print("--- Config 当前 md5 ---")
for f in ["Localization.txt", "item_modifiers.xml", "ui_display.xml", "items.xml"]:
    raw = open(os.path.join(G, "Config", f), "rb").read()
    print("%-20s %s  %d B" % (f, hashlib.md5(raw).hexdigest(), len(raw)))
