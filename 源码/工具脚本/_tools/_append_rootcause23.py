import io, os
W = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
io.open(os.path.join(W, "7DTD-MOD-SPEC.md"), "a", encoding="utf-8").write(io.open(os.path.join(W, "_tools", "_spec_append_rootcause23.md"), encoding="utf-8").read())
io.open(os.path.join(W, "MEMORY.md"), "a", encoding="utf-8").write(io.open(os.path.join(W, "_tools", "_mem_append_rootcause23.md"), encoding="utf-8").read())
print("appended ok")