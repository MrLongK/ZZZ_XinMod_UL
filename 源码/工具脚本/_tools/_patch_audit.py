
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\_tools\final_audit.py"
lines = open(p, encoding="utf-8").read().split("\n")
i = next(k for k, ln in enumerate(lines) if ln.startswith('w("6)'))
lines[i] = 'd6 = dict(sorted(cnt.items()))\nw("6) 行数分布：" + str(d6))'
open(p, "w", encoding="utf-8").write("\n".join(lines))
print("ok", i)
