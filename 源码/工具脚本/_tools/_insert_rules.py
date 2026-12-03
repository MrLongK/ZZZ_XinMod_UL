
import json
W = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
B = json.load(open(W + r"\backups\_rule_blocks.json", encoding="utf-8"))
SPEC = W + r"\7DTD-MOD-SPEC.md"
MEM = W + r"\MEMORY.md"

def insert_after(path, marker, lines):
    src = open(path, encoding="utf-8").read().split("\n")
    i = next(k for k, ln in enumerate(src) if marker in ln)
    src[i+1:i+1] = lines
    open(path, "w", encoding="utf-8").write("\n".join(src))
    print("after '%s' 插入 %d 行 -> %s" % (marker, len(lines), path))

def insert_before(path, marker, lines):
    src = open(path, encoding="utf-8").read().split("\n")
    i = next(k for k, ln in enumerate(src) if ln.startswith(marker))
    src[i:i] = lines
    open(path, "w", encoding="utf-8").write("\n".join(src))
    print("before '%s' 插入 %d 行 -> %s" % (marker, len(lines), path))

insert_after(SPEC, "判据复盘", B["rule1k"])
insert_before(SPEC, "## 十四、记忆更新协议", B["pit29"])
insert_before(MEM, "## 5. 技术要点速查", B["mem4"])
