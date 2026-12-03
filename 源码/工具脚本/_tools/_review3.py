
import json, re
W = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
BK = W + r"\backups\display_unify_20261112"
inp = {x["desc_key"]: x for x in json.load(open(BK + r"\desc_input.json", encoding="utf-8"))}
out = json.load(open(BK + r"\desc_output.json", encoding="utf-8"))
print("keys===36:", set(inp) == set(out), len(out))
NUM = re.compile(r"^[0-9]+[.、]\s|①|②|③")
bad = []
for k, v in out.items():
    for lang in ("english", "schinese", "tchinese"):
        t = (v.get(lang) or "").strip()
        if not t or "," in t or NUM.search(t) or "1. " in t or "2. " in t: bad.append((k, lang))
print("异常:", len(bad), bad[:4])
with open(BK + r"\_desc_final3.txt", "w", encoding="utf-8") as f:
    for k in ("modGunDoubleTapTriggerDesc", "modGunXinAmmoSaverDesc", "modGunXinQuickDrawKitDesc"):
        f.write("## " + k + "\n" + out[k]["schinese"] + "\n\n")
print("ok")
