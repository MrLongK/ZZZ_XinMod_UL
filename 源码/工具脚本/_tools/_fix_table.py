
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\_tools\gen_display_unify.py"
lines = open(p, encoding="utf-8").read().split("\n")
i = next(k for k, ln in enumerate(lines) if '| %s | %s | %s=%s | %s max=%s' in ln)
print("old:", lines[i][:120])
lines[i]   = '            f.write("| %s | %s | %s=%s | %s → #%s max=%s icon=%s title=%s %s |\\n" %'
lines[i+1] = '                    (p["name"], r["key"], r["d"], r["value"], p["new_dt"], r["d"],'
lines.insert(i+2, '                     max_from_value(value_list(r["value"]), r["dtype"]), r["icon"], r["title"], r["dtype"]))')
print("new next:", lines[i+2][:120])
open(p, "w", encoding="utf-8").write("\n".join(lines))
