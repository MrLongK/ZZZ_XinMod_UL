#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""把「源文件在中文路径」的构建脚本改成先拷到 ASCII 临时目录再编译。

csc 在中文路径上会失败，且错误信息被吞（只报 exit 1，看不到真实原因）。
功能编号重命名后路径更长，这类脚本更容易触发。规范做法：源文件与产物都放 ASCII 目录。
"""
import pathlib

SRC = pathlib.Path(r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Source")

NOTE = (
    "# 2026-11-03：源文件与产物都放纯 ASCII 临时目录。\n"
    "# 原因：csc 在中文路径下会失败且错误信息被吞（只报 exit 1），\n"
    "# 且中文路径上的文件删除会被宿主安全策略拦截。\n"
)

# 脚本 -> (源文件变量, 源文件名, 阶段目录名)
JOBS = {
    "4_武器与弹道/build_ammosaver.ps1": ("src", "AmmoSaver.cs", "zzz_weapon_build"),
    "4_武器与弹道/build_doubletap.ps1": ("src", "DoubleTapBurst.cs", "zzz_weapon_build"),
    "4_武器与弹道/build_triggersemantics.ps1": ("src", "TriggerSemantics.cs", "zzz_weapon_build"),
    "4_武器与弹道/build_weaponqol.ps1": ("src", "WeaponQoL.cs", "zzz_weapon_build"),
}


def main():
    for rel, (var, fname, stage) in JOBS.items():
        p = SRC / rel
        if not p.exists():
            print("跳过:", rel)
            continue
        raw = p.read_bytes()
        bom = raw.startswith(b"\xef\xbb\xbf")
        t = raw.decode("utf-8-sig")
        o = t

        stage_path = "C:\\Users\\Administrator\\AppData\\Local\\Temp\\" + stage
        # 源文件定义 -> 拷到 ASCII 阶段目录
        old_src_variants = [
            '$%s = Join-Path $modDir "Source\\4_武器与弹道\\%s"' % (var, fname),
            '$%s = Join-Path $modDir "Source\\4_武器与弹道\\%s"' % (var, fname),
        ]
        new_src = (
            '$buildStage = "%s"\n'
            'if (-not (Test-Path $buildStage)) { New-Item -ItemType Directory -Force -Path $buildStage | Out-Null }\n'
            '$%s = Join-Path $buildStage "%s"\n'
            'Copy-Item (Join-Path $modDir "Source\\4_武器与弹道\\%s") $%s -Force'
            % (stage_path, var, fname, fname, var)
        )
        replaced = False
        for old in old_src_variants:
            if old in t:
                t = t.replace(old, new_src)
                replaced = True
                break
        if not replaced:
            print("  未匹配源文件定义:", rel)
            continue

        # 产物路径统一改到阶段目录
        for asm in ("AmmoSaver.dll", "DoubleTapBurst.dll", "TriggerSemantics.dll", "WeaponQoL.dll"):
            t = t.replace(
                '$out = Join-Path "C:\\Users\\Administrator\\AppData\\Local\\Temp\\zzz_weapon_build" "%s"' % asm,
                '$out = Join-Path $buildStage "%s"' % asm,
            )

        if NOTE not in t:
            lines = t.splitlines()
            lines.insert(0, NOTE.rstrip("\n"))
            t = "\r\n".join(lines) + "\r\n"
        p.write_bytes((b"\xef\xbb\xbf" if bom else b"") + t.encode("utf-8"))
        print("已修正:", rel)


if __name__ == "__main__":
    main()
