
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\_tools\backup_before_change.py"
s = open(p, encoding="utf-8").read()
s = s.replace('# -*- coding: utf-8 -*-\n"""', '# -*- coding: utf-8 -*-\nr"""', 1)
open(p, "w", encoding="utf-8").write(s)
print("docstring fixed")
