import io
p = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\XinScopeNV.cfg"
txt = io.open(p, encoding="utf-8").read()
if "DisablePlayerOcclusion" not in txt:
    txt = txt.rstrip("\n") + "\n# 关闭主相机的 Umbra 遮挡剔除：玩家自建结构会被误判为被遮挡 ⇒ 方块整块消失/看穿建筑（0=恢复游戏原行为）\nDisablePlayerOcclusion=1\n"
    io.open(p, "w", encoding="utf-8", newline="").write(txt)
print([l.split("=")[0] for l in txt.splitlines() if "=" in l and not l.startswith("#")])