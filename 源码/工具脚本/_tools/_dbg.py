
import re
BK = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\display_unify_20261112"
txt = open(BK + r"\item_modifiers.xml", encoding="utf-8-sig").read()
m = re.search(r"<item_modifier\b[^>]*>.*?</item_modifier>", txt, re.S)
print("MATCH START REPR:", repr(txt[m.start()-40:m.start()+60]))
print("MATCH END REPR:", repr(txt[m.end():m.end()+40]))
print("GROUP0 HEAD:", repr(m.group(0)[:120]))
