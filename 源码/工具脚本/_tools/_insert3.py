
import json
W = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
B = json.load(open(W + r"\backups\_rule_blocks2.json", encoding="utf-8"))
SPEC = W + r"\7DTD-MOD-SPEC.md"
MEM = W + r"\MEMORY.md"
src = open(SPEC, encoding="utf-8").read().split("\n")
k = next(i for i, ln in enumerate(src) if ln.startswith("## 十三"))
nxt = next(i for i in range(k + 1, len(src)) if src[i].startswith("## "))
src[nxt:nxt] = B["p"]
open(SPEC, "w", encoding="utf-8").write("\n".join(src))
print("SPEC 坑位 30/31 已插入（原第 %d 行前）" % (nxt + 1))
mem = open(MEM, encoding="utf-8").read().split("\n")
j = next(i for i, ln in enumerate(mem) if ln.startswith("## 16."))
mem[j + 1:j + 1] = B["m"]
open(MEM, "w", encoding="utf-8").write("\n".join(mem))
print("MEMORY §16 已补记")
