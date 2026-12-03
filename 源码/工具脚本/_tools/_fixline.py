
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\_tools\apply_display_unify.py"
lines = open(p, encoding="utf-8").read().split("\n")
i = next(k for k, ln in enumerate(lines) if ln.startswith('nl = '))
print("before:", repr(lines[i]), repr(lines[i+1]))
lines[i] = 'nl = chr(13) if (chr(13) + chr(10)) in src else ""'
del lines[i+1]
open(p, "w", encoding="utf-8").write("\n".join(lines))
print("fixed")
