
import json
W = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
BK = W + r"\backups\display_unify_20261112"
inp = {x["desc_key"]: x for x in json.load(open(BK + r"\desc_input.json", encoding="utf-8"))}
out = json.load(open(BK + r"\desc_output.json", encoding="utf-8"))
KEYS = ["modGunXinCompensatorDesc","modGunXinConcussiveBrakeDesc","modGunXinDoubleStackMagDesc",
        "modGunXinNightVisionDesc","modGunXinPiercerModuleDesc","modGunXinPolymerStockDesc",
        "modGunXinQuickDrawKitDesc","modGunXinRifledSlugBarrelDesc","modGunXinRipperGripDesc",
        "modGunXinShotgunDrumDesc","modGunXinSkullScopeDesc"]
with open(BK + r"\_desc_review2.txt", "w", encoding="utf-8") as f:
    for k in KEYS:
        if k not in out: f.write("## %s  MISSING\n" % k); continue
        f.write("## %s\nBEFORE: %s\nBAR: %s\nAFTER : %s\n\n" % (
            k, inp[k]["schinese_now"],
            ", ".join(x["d"] + "=" + x["value"] for x in inp[k]["attribute_bar"]),
            out[k]["schinese"]))
print("ok")
