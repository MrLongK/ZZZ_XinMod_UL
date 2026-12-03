
import json
W = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
BK = W + r"\backups\display_unify_20261112"
inp = {x["desc_key"]: x for x in json.load(open(BK + r"\desc_input.json", encoding="utf-8"))}
out = json.load(open(BK + r"\desc_output.json", encoding="utf-8"))
with open(BK + r"\_desc_review.txt", "w", encoding="utf-8") as f:
    for k in sorted(out):
        it = inp[k]
        f.write("## %s  (%s)\n" % (k, it["item"]))
        f.write("BEFORE_zh: " + it["schinese_now"] + "\n")
        f.write("AFTER_zh : " + out[k]["schinese"] + "\n")
        f.write("AFTER_en : " + out[k]["english"] + "\n\n")
print("dumped", len(out))
