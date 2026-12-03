
import sys, importlib.util, re
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\_tools\gen_display_unify.py"
spec = importlib.util.spec_from_file_location("gen", p)
g = importlib.util.module_from_spec(spec)
sys.argv = ["x"]
spec.loader.exec_module(g)   # 模块级：parse_mods(M) -> 现在 M 已损坏
raw = open(g.BK + r"\item_modifiers.xml", encoding="utf-8-sig").read()
tb = g.parse_mods(g.BK + r"\item_modifiers.xml")[1]
print("BK blocks:", len(tb))
s0, e0, b0 = tb[0]
print("BK prefix tail:", repr(raw[s0-10:s0]))
sM, eM, bM = g.blocks[0].__class__  # noop
print("M  blocks[0] start:", g.blocks[0][0], "| BK blocks[0] start:", s0)
print("M  text at s0-10:", repr(g.txt[s0-10:s0]))
print("M  text at M-start:", repr(g.txt[g.blocks[0][0]-10:g.blocks[0][0]+20]))
