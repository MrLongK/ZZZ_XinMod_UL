# -*- coding: utf-8 -*-
import io
W = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
p = W + r"\docs\存档修复\2026-11-12_存档清零与区块重置修复_执行记录.md"
raw = io.open(p, "r", encoding="utf-8", newline="").read()
nl = "\r\n" if "\r\n" in raw else "\n"
blob = io.open(W + r"\backups\disabled_20261112_悬停出售\_doc_block.md", "r", encoding="utf-8").read()
io.open(p, "a", encoding="utf-8", newline="").write((nl if not raw.endswith(nl) else "") + blob.replace("\n", nl))
print("执行记录已追加")
