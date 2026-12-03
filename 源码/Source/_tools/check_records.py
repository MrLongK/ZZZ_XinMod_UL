# -*- coding: utf-8 -*-
"""记录完整性校验工具（XinMod 工作区）

规则依据：用户 2026-11-08 约定 —— 所有需要记录的内容都以本地文档保存；
模组维护/修复后不得导致已有记录丢失。

用法：
    py check_records.py snapshot     生成当前记录快照 -> backups\\records_manifest\\manifest_<时间戳>.txt
    py check_records.py verify       与最近一次快照比对；记录丢失/缩水/锚点消失 -> 退出码 1

判据（三项都过才算完好）：
    1. 文件仍存在
    2. 字节数不小于快照的 95%（防"文件在但被清空/截断"）
    3. 关键锚点字符串仍出现（防"内容被重写成别的主题"）

退出码：0 = 完好；1 = 发现丢失或异常。
"""
import hashlib
import io
import os
import sys
import time

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
MANIFEST_DIR = os.path.join(ROOT, "backups", "records_manifest")

# 必检的核心记录文件 + 每个文件的"不能消失的锚点"
CORE = [
    ("7DTD-MOD-SPEC.md", ["## 三、铁律", "常见坑位库"]),
    ("MEMORY.md", ["### 6.2 当前关注"]),
    ("AGENTS.md", ["开工协议"]),
]

# 整目录纳入记录范围（只收 .md）
RECORD_DIRS = ["docs", "Specs"]


def collect():
    items = []
    for name, anchors in CORE:
        p = os.path.join(ROOT, name)
        if os.path.isfile(p):
            items.append((p, anchors))
        else:
            items.append((p, anchors))  # 仍然记录，便于 verify 报"缺失"
    for d in RECORD_DIRS:
        base = os.path.join(ROOT, d)
        if not os.path.isdir(base):
            continue
        for dirpath, _, filenames in os.walk(base):
            for fn in filenames:
                if fn.lower().endswith(".md"):
                    items.append((os.path.join(dirpath, fn), []))
    return items


def read_bytes(p):
    try:
        with open(p, "rb") as fh:
            return fh.read()
    except Exception:
        return None


def snapshot():
    os.makedirs(MANIFEST_DIR, exist_ok=True)
    stamp = time.strftime("%Y%m%d_%H%M%S")
    path = os.path.join(MANIFEST_DIR, "manifest_%s.txt" % stamp)
    lines = []
    items = collect()
    for p, anchors in items:
        data = read_bytes(p)
        rel = os.path.relpath(p, ROOT).replace("\\", "/")
        if data is None:
            lines.append("%s|0|-|MISSING" % rel)
            continue
        h = hashlib.sha256(data).hexdigest()[:16]
        ok = all(a.encode("utf-8") in data for a in anchors) if anchors else True
        lines.append("%s|%d|%s|%s" % (rel, len(data), h, "OK" if ok else "ANCHOR_MISSING"))
    with io.open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write("# 记录快照 %s\n" % stamp)
        f.write("# 格式: 相对路径|字节数|sha256前16位|状态\n")
        for ln in lines:
            f.write(ln + "\n")
    print("snapshot: %s (%d 条记录)" % (path, len(items)))
    return 0


def latest_manifest():
    if not os.path.isdir(MANIFEST_DIR):
        return None
    files = sorted(f for f in os.listdir(MANIFEST_DIR) if f.startswith("manifest_") and f.endswith(".txt"))
    return os.path.join(MANIFEST_DIR, files[-1]) if files else None


def verify():
    man = latest_manifest()
    if man is None:
        print("verify: 没有快照可比对，先跑一次 snapshot")
        return 1

    entries = []
    with io.open(man, "r", encoding="utf-8") as f:
        for line in f:
            line = line.strip()
            if not line or line.startswith("#"):
                continue
            parts = line.split("|")
            if len(parts) >= 4:
                entries.append(parts)

    problems = []
    for rel, size_s, _h, state in entries:
        p = os.path.join(ROOT, rel.replace("/", os.sep))
        data = read_bytes(p)
        if data is None:
            problems.append("丢失: %s" % rel)
            continue
        try:
            old_size = int(size_s)
        except ValueError:
            old_size = 0
        if old_size > 0 and len(data) < old_size * 0.95:
            problems.append("缩水: %s (%d -> %d 字节)" % (rel, old_size, len(data)))
        for name, anchors in CORE:
            if rel == name.replace("\\", "/"):
                for a in anchors:
                    if a.encode("utf-8") not in data:
                        problems.append("锚点丢失: %s 里找不到「%s」" % (rel, a))
        if state == "MISSING" and data is not None:
            pass  # 后来补上了，不算问题

    print("verify: 比对 %s" % os.path.basename(man))
    if problems:
        print("发现 %d 处问题：" % len(problems))
        for p in problems:
            print("  - " + p)
        return 1
    print("记录完好：%d 个文件全部在位、未缩水、锚点齐全" % len(entries))
    return 0


if __name__ == "__main__":
    cmd = sys.argv[1] if len(sys.argv) > 1 else "verify"
    if cmd == "snapshot":
        sys.exit(snapshot())
    elif cmd == "verify":
        sys.exit(verify())
    else:
        print("用法: py check_records.py [snapshot|verify]")
        sys.exit(2)
