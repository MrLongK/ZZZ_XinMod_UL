
import json, re
W = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
BK = W + r"\backups\display_unify_20261112"
inp = json.load(open(BK + r"\desc_input.json", encoding="utf-8"))
out = json.load(open(BK + r"\desc_output.json", encoding="utf-8"))
want = {x["desc_key"] for x in inp}
print("keys equal:", want == set(out), "| missing:", sorted(want - set(out)), "| extra:", sorted(set(out) - want))
NUM = re.compile(r"^[0-9]+[.、]\s|①|②|③")
bad = []
for k, v in out.items():
    for lang in ("english", "schinese", "tchinese"):
        t = (v.get(lang) or "").strip()
        if not t: bad.append((k, lang, "空"))
        if "," in t: bad.append((k, lang, "逗号"))
        if NUM.search(t): bad.append((k, lang, "分点"))
        if "1. " in t or "2. " in t: bad.append((k, lang, "残留 1./2."))
    if len(v["schinese"]) > 120: bad.append((k, "zh", len(v["schinese"])))
    if len(v["english"]) > 260: bad.append((k, "en", len(v["english"])))
print("异常:", len(bad), bad[:5])
print("全 36 条中文字数:", sorted(len(out[k]["schinese"]) for k in out))
for k in ("modGunXinThermalScopeDesc", "modGunXinStormMagazineDesc", "xinMod_Ench_LightweightDesc", "modGunXinAmmoSaverDesc"):
    print("\n== " + k)
    print("ZH:", out[k]["schinese"])
    print("EN:", out[k]["english"])
