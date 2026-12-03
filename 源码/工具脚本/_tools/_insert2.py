
import json
W = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
B = json.load(open(W + r"\backups\_rule_blocks.json", encoding="utf-8"))
SPEC = W + r"\7DTD-MOD-SPEC.md"
MEM = W + r"\MEMORY.md"

src = open(SPEC, encoding="utf-8").read().split("\n")
k = next(i for i, ln in enumerate(src) if ln.startswith("## 十三"))
nxt = next(i for i in range(k + 1, len(src)) if src[i].startswith("## "))
print("坑位库 %d 行，下一节 %d 行: %s" % (k + 1, nxt + 1, src[nxt][:40]))
src[nxt:nxt] = B["pit29"]
open(SPEC, "w", encoding="utf-8").write("\n".join(src))
print("坑位 29 已插入")

mem = open(MEM, encoding="utf-8").read().split("\n")
j = next(i for i, ln in enumerate(mem) if ln.startswith("## 5. 技术要点速查"))
mem[j:j] = B["mem4"]
open(MEM, "w", encoding="utf-8").write("\n".join(mem))
print("MEMORY 铁律速记 1k 已插入")
