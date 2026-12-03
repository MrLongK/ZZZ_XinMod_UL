
W = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
p = W + r"\7DTD-MOD-SPEC.md"
src = open(p, encoding="utf-8").read().split("\n")
a = [i for i, ln in enumerate(src) if ln.startswith("1k. **存档前置备份")]
first, second = a[0], a[1]
n = second - first
blk1 = src[first:second]
blk2 = src[second:second + n]
print("块长度", n, "| 一致:", blk1 == blk2)
if blk1 == blk2:
    del src[second:second + n]
    open(p, "w", encoding="utf-8").write("\n".join(src))
    print("已删除重复块；剩余 1k 出现行号:", [i + 1 for i, ln in enumerate(src) if ln.startswith("1k. **存档前置备份")])
else:
    print("不一致:", [(x[:20], y[:20]) for x, y in zip(blk1, blk2) if x != y])
