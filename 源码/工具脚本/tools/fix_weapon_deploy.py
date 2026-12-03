#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""把「直接编译到编号名」的构建脚本改成「原名编译 + 编号部署」。

程序集标识（assembly name）写在 .NET 元数据里，csc 会用输出文件名作为它。
若直接编译成 4_AmmoSaver.dll，程序集标识就变成 4_AmmoSaver，
别处 Type.GetType("AmmoSaver.X, AmmoSaver") 就会静默失效。

改法：编译输出用原名，编译完复制成编号名部署。
"""
import pathlib

SRC = pathlib.Path(r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Source")

# 脚本 -> (编号名, 原程序集名)
JOBS = {
    "4_武器与弹道/build_ammosaver.ps1": ("4_AmmoSaver.dll", "AmmoSaver"),
    "4_武器与弹道/build_triggersemantics.ps1": ("4_TriggerSemantics.dll", "TriggerSemantics"),
    "4_武器与弹道/build_weaponqol.ps1": ("4_WeaponQoL.dll", "WeaponQoL"),
}

NOTE = (
    "# 2026-11-03 功能编号重命名：部署文件名带编号前缀，但**程序集标识必须保持原名**\n"
    "# —— 其它 DLL 用 Type.GetType(\"<类型>, <程序集名>\") 按程序集名反射调用，\n"
    "# 程序集名一变，跨 DLL 通信会静默失效。故编译输出用原名，编译完再改名部署。\n"
)


def main():
    for rel, (deploy, asm) in JOBS.items():
        p = SRC / rel
        if not p.exists():
            print("跳过:", rel)
            continue
        raw = p.read_bytes()
        bom = raw.startswith(b"\xef\xbb\xbf")
        t = raw.decode("utf-8-sig")
        o = t

        t = t.replace(
            '$out = Join-Path $modDir "%s"' % deploy,
            '$out = Join-Path $modDir "%s"\n$deployOut = Join-Path $modDir "%s"' % (asm + ".dll", deploy),
        )
        t = t.replace(
            'Write-Host ("OK: {0} ({1} bytes)" -f $out, (Get-Item $out).Length)',
            '# 部署用编号名；程序集标识仍为 %s\nCopy-Item $out $deployOut -Force\n'
            'Write-Host ("OK: {0} ({1} bytes)" -f $deployOut, (Get-Item $deployOut).Length)' % asm,
        )

        if t == o:
            print("未改动:", rel)
            continue
        if NOTE not in t:
            lines = t.splitlines()
            lines.insert(0, NOTE.rstrip("\n"))
            t = "\r\n".join(lines) + "\r\n"
        p.write_bytes((b"\xef\xbb\xbf" if bom else b"") + t.encode("utf-8"))
        print("已修正:", rel)


if __name__ == "__main__":
    main()
