#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""修正剩余 4 个构建脚本：编译输出用原程序集名，部署时再改名。

背景见 fix_assembly_names.py：程序集标识必须保持原名，否则跨 DLL 反射静默失效。
"""
import pathlib

SRC = pathlib.Path(r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Source")

NOTE = (
    "# 2026-11-03 功能编号重命名：部署文件名带编号前缀，但**程序集标识必须保持原名**\n"
    "# —— 其它 DLL 用 Type.GetType(\"<类型>, <程序集名>\") 按程序集名反射调用，\n"
    "# 程序集名一变，跨 DLL 通信会静默失效。故编译输出用原名，编译完再改名部署。\n"
)

# 模式 1：$tmp 编译 -> Move-Item 到 $out
MODE1 = {
    "8_银行与资金/build_bank.ps1": ("8_XinBank.dll", "XinBank"),
    "3_商人与经济/商人体验/build_traderoverhaul.ps1": ("3_TraderOverhaul.dll", "TraderOverhaul"),
    "3_商人与经济/一键出售/build_traderquicksell.ps1": ("3_TraderQuickSell.dll", "TraderQuickSell"),
}

# 模式 2：$out 直接作为编译输出
MODE2 = {
    "4_武器与弹道/酸蚀成长/build_acidgrowth.ps1": ("4_XinAcidGrowth.dll", "XinAcidGrowth"),
    "4_武器与弹道/build_aimreloadqol.ps1": ("4_AimReloadQoL.dll", "AimReloadQoL"),
}


def save(p, t, bom):
    if NOTE not in t:
        lines = t.splitlines()
        lines.insert(0, NOTE.rstrip("\n"))
        t = "\r\n".join(lines) + "\r\n"
    p.write_bytes((b"\xef\xbb\xbf" if bom else b"") + t.encode("utf-8"))


def main():
    for rel, (deploy, asm) in MODE1.items():
        p = SRC / rel
        if not p.exists():
            print("跳过:", rel)
            continue
        raw = p.read_bytes()
        bom = raw.startswith(b"\xef\xbb\xbf")
        t = raw.decode("utf-8-sig")
        o = t
        t = t.replace(
            '$tmp = Join-Path $modDir "%s.tmp"' % deploy,
            '$tmp = Join-Path $modDir "%s.dll.tmp"' % asm,
        )
        t = t.replace(
            '$out = Join-Path $modDir "%s"' % deploy,
            '$out = Join-Path $modDir "%s"\n$asmOut = Join-Path $modDir "%s.dll"' % (deploy, asm),
        )
        t = t.replace(
            "Move-Item -Path $tmp -Destination $out -Force",
            "Move-Item -Path $tmp -Destination $asmOut -Force\n    Copy-Item $asmOut $out -Force",
        )
        if t != o:
            save(p, t, bom)
            print("已修正:", rel)
        else:
            print("未改动:", rel)

    for rel, (deploy, asm) in MODE2.items():
        p = SRC / rel
        if not p.exists():
            print("跳过:", rel)
            continue
        raw = p.read_bytes()
        bom = raw.startswith(b"\xef\xbb\xbf")
        t = raw.decode("utf-8-sig")
        o = t
        t = t.replace(
            "$out = Join-Path $outDir '%s'" % deploy,
            "$out = Join-Path $outDir '%s'\n$asmOut = Join-Path $outDir '%s.dll'" % (deploy, asm),
        )
        t = t.replace('"/out:$out" `', '"/out:$asmOut" `')
        t = t.replace(
            '$out = "$out.new"',
            '$out = "$out.new"\n    $asmOut = "$asmOut.new"',
        )
        if t != o:
            save(p, t, bom)
            print("已修正:", rel)
        else:
            print("未改动:", rel)


if __name__ == "__main__":
    main()
