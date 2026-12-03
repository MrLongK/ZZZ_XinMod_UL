
import io, re
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\_tools\gen_scope_reuse.py"
txt = io.open(p, encoding='utf-8').read()
i = txt.find("no_pip")
print(txt[i-200:i+900])
