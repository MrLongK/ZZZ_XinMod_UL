import io
p = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\XinScopeNV.cfg"
txt = io.open(p, encoding="utf-8").read()
txt = txt.replace("UseNvMaterial=1", "UseNvMaterial=0")  # 夜视改由 XML(ModifyScreenEffect) 提供
if "MaskEnabled" not in txt:
    txt = txt.rstrip("\n") + "\n" + "\n".join([
      "# --- 2026-11-09 三角洲式开镜：# \u5f00\u955c\u753b\u9762\u6539\u4e3a\u4e3b\u76f8\u673a\u539f\u751f FOV \u653e\u5927 + \u81ea\u7ed8\u5706\u5f62\u955c\u7247\uff08\u4e0d\u518d\u7528 UL \u753b\u4e2d\u753b\uff09",
      "MaskEnabled=1",
      "CircleRadiusPct=0.36",
      "OutsideDarkness=0.9",
      "SoftEdge=0.05",
      "HideWeaponModel=1"]) + "\n"
io.open(p, "w", encoding="utf-8", newline="").write(txt)
print([l for l in txt.splitlines() if "=" in l and not l.startswith("#")])