# -*- coding: utf-8 -*-
import io
W = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
p = W + r"\MEMORY.md"
raw = io.open(p, "r", encoding="utf-8", newline="").read()
nl = "\r\n" if "\r\n" in raw else "\n"
blob = io.open(W + r"\backups\restore_20261112\_mem_block19.md", "r", encoding="utf-8").read()
add = (nl if not raw.endswith(nl) else "") + blob.replace("\n", nl)
io.open(p, "a", encoding="utf-8", newline="").write(add)
print("MEMORY appended:", len(raw), "->", len(raw) + len(add))
