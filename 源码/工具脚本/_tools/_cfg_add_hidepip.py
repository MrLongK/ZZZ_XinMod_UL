import io
p = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\XinScopeNV.cfg"
txt = io.open(p, encoding="utf-8").read()
if "HidePipScopeWhenIdle" not in txt:
    txt = txt.rstrip("\n") + "\n# 非开镜时隐藏 PipScope 面片（ScopeView 贴的镜头 RT / ScopeBlur 模糊拷贝），开镜时 ULM 会自己恢复\nHidePipScopeWhenIdle=1\n"
    io.open(p, "w", encoding="utf-8", newline="").write(txt)
print("keys:", [l.split("=")[0] for l in txt.splitlines() if "=" in l and not l.startswith("#")])