# -*- coding: utf-8 -*-
import io
W = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
def append(p, blk):
    raw = io.open(p, "r", encoding="utf-8", newline="").read()
    nl = "\r\n" if "\r\n" in raw else "\n"
    blob = io.open(blk, "r", encoding="utf-8").read()
    add = (nl if not raw.endswith(nl) else "") + blob.replace("\n", nl)
    io.open(p, "a", encoding="utf-8", newline="").write(add)
    print("appended", p.split(chr(92))[-1], repr(nl), len(raw), "->", len(raw) + len(add))
append(W + r"\MEMORY.md", W + r"\backups\region_fix_20261112\_mem_block.md")
append(W + r"\7DTD-MOD-SPEC.md", W + r"\backups\region_fix_20261112\_spec_block.md")