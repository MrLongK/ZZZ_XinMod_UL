import io
p = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\XinScopeNV.cfg"
txt = io.open(p, encoding="utf-8").read()
if "IdleDisableScopeCam" not in txt:
    txt = txt.rstrip("\n") + "\n# 非开镜时停掉 PIP 相机渲染：掐掉「当前画面被透明复制到镜片里」的海市蜃楼式重影（开镜自动恢复）\nIdleDisableScopeCam=1\n"
    io.open(p, "w", encoding="utf-8", newline="").write(txt)
print(txt)