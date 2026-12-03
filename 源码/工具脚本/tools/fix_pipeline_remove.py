#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""修复构建脚本里的管道式 Remove-Item（支持 2 行/3 行管道）。

问题：`Get-ChildItem ... | Sort-Object ... | Select-Object -Skip N | Remove-Item -Force`
在管道无输出时，Remove-Item 收到空 Path，抛 "missing path operand"
（-ErrorAction SilentlyContinue 只压制子命令错误，挡不住参数绑定阶段异常），
导致整个构建脚本失败。

修法：先把待删列表收进变量，非空才执行 Remove-Item。
"""
import pathlib

SRC = pathlib.Path(r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Source")

NOTE = (
    "# 2026-11-03：旧备份清理改为先收集再删除。\n"
    "# 原来写成 `... | Remove-Item`，管道无输出时 Remove-Item 收到空 Path，\n"
    '# 抛 "missing path operand"（-ErrorAction SilentlyContinue 挡不住参数绑定错误），\n'
    "# 整个构建脚本因此失败。\n"
)


def main():
    n = 0
    for p in SRC.rglob("*.ps1"):
        raw = p.read_bytes()
        try:
            lines = raw.decode("utf-8-sig").splitlines()
        except UnicodeDecodeError:
            continue
        bom = raw.startswith(b"\xef\xbb\xbf")

        out = []
        i = 0
        changed = False
        while i < len(lines):
            l = lines[i]
            s = l.strip()
            if s.startswith("Get-ChildItem ") and "|" in s:
                # 收集整条管道（直到某行含 Remove-Item）
                block = [l]
                j = i + 1
                while j < len(lines) and "Remove-Item" not in lines[j]:
                    block.append(lines[j])
                    j += 1
                if j < len(lines) and "Remove-Item" in lines[j]:
                    block.append(lines[j])
                    head = " ".join(x.strip() for x in block[:-1])
                    head = head.rstrip("|").strip()
                    indent = l[: len(l) - len(l.lstrip())]
                    out.append(f"{indent}$oldBackups = {head}")
                    out.append(
                        f"{indent}if ($oldBackups) {{ $oldBackups | Remove-Item -Force -ErrorAction SilentlyContinue }}"
                    )
                    i = j + 1
                    changed = True
                    continue
            out.append(l)
            i += 1

        if not changed:
            continue
        t = "\r\n".join(out) + "\r\n"
        if NOTE not in t:
            ls = t.splitlines()
            ls.insert(0, NOTE.rstrip("\n"))
            t = "\r\n".join(ls) + "\r\n"
        p.write_bytes((b"\xef\xbb\xbf" if bom else b"") + t.encode("utf-8"))
        n += 1
        print("已修正:", p.relative_to(SRC))
    print("合计:", n)


if __name__ == "__main__":
    main()
