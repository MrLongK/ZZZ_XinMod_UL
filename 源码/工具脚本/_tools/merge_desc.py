
import json, csv, io, re, sys
W = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
M = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config"
BK = W + r"\backups\display_unify_20261112"
inp = json.load(open(BK + r"\desc_input.json", encoding="utf-8"))
out = json.load(open(BK + r"\desc_output.json", encoding="utf-8"))
want = {x["desc_key"] for x in inp}
got = set(out)
print("输入键:", len(want), "| 输出键:", len(got), "| 缺失:", sorted(want - got), "| 多余:", sorted(got - want))
NUM = re.compile(r"(^|\s)([0-9]+\.[\s　]|①|②|③)")
bad = []
for k, v in out.items():
    for lang in ("english", "schinese", "tchinese"):
        t = (v.get(lang) or "").strip()
        if not t: bad.append((k, lang, "空"))
        elif "," in t: bad.append((k, lang, "ASCII 逗号"))
        elif NUM.search(t): bad.append((k, lang, "分点编号"))
    if len(v.get("schinese", "")) > 120: bad.append((k, "schinese", "超长 %d" % len(v["schinese"])))
    if len(v.get("english", "")) > 260: bad.append((k, "english", "超长 %d" % len(v["english"])))
print("自检异常:", len(bad), bad[:6])
if bad and "--force" not in sys.argv:
    print("有异常，未写盘（加 --force 强制执行）"); sys.exit(1)
p = M + r"\Localization.txt"
raw = open(p, "rb").read(); bom = raw.startswith(b"\xef\xbb\xbf")
txt = raw.decode("utf-8-sig")
lines = txt.split("\n")
n = 0
for i, ln in enumerate(lines):
    if not ln.strip(): continue
    key = ln.split(",")[0]
    v = out.get(key)
    if not v: continue
    f = next(csv.reader([ln]))
    while len(f) < 19: f.append("")
    f[5] = v["english"]; f[17] = v["schinese"]; f[18] = v["tchinese"]
    lines[i] = ",".join(f); n += 1
open(p, "wb").write((b"\xef\xbb\xbf" if bom else b"") + "\n".join(lines).encode("utf-8"))
print("已替换描述行:", n)
rows = list(csv.reader(open(p, encoding="utf-8-sig")))
bad2 = [(i+1, len(r), r[0] if r else "") for i, r in enumerate(rows) if r and len(r) != 19]
print("非 19 列行:", bad2[:5], "| 共", len(bad2))
