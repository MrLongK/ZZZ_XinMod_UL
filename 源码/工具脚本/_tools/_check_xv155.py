# -*- coding: utf-8 -*-
"""核对 03-004 v1.5.5 的 Fulfill：只有一个 new ItemStack(..., tx.Remaining)，SaveTransaction 调用 1 次。"""
import io, re

P = r"C:\Users\Administrator\AppData\Local\Temp\xv_core.cs"
t = io.open(P, encoding="utf-8", errors="replace").read()

i = t.find("private static void Fulfill")
if i < 0:
    print("MISS Fulfill 方法")
    raise SystemExit(1)

# 截取 Fulfill 方法体（到下一个方法定义或类尾）
j = t.find("\n\tprivate static void Refund", i)
body = t[i:j if j > 0 else i + 2000]
print("=== Fulfill 方法体行数:", body.count("\n"), "===")
# 中文日志串单独比较（反编译输出可能是乱码，逐行只打印 ASCII 结构）
for line in body.split("\n"):
    ascii_only = "".join(ch if ord(ch) < 128 else "" for ch in line)
    if ascii_only.strip():
        print("  ", ascii_only.rstrip()[:150])

print("--- 关键计数 ---")
print("  new ItemStack( 次数:", body.count("new ItemStack("))
print("  new ItemStack(..., Remaining) 次数:", len(re.findall(r"new ItemStack\([^;]*Remaining", body)))
print("  SaveTransaction( 次数:", body.count("SaveTransaction("))
print("  ItemDropServer 次数:", body.count("ItemDropServer"))
print("  ShowTooltip 次数:", body.count("ShowTooltip"))
print("  while ( 次数:", body.count("while ("))
