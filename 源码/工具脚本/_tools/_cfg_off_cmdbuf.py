import io
p = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\XinScopeNV.cfg"
txt = io.open(p, encoding="utf-8").read()
assert "CopyCommandBuffers=1" in txt
txt = txt.replace("CopyCommandBuffers=1", "CopyCommandBuffers=0", 1)
io.open(p, "w", encoding="utf-8", newline="").write(txt)
print("cfg updated")