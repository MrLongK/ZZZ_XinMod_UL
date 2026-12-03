#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""把构建脚本改成「csc 用原名输出 → 部署时改名」，保持程序集标识不变。

背景（2026-11-03 功能编号重命名）：
  磁盘文件名带数字前缀没问题，但 .NET 的**程序集标识**写在元数据里，
  重新编译后默认会跟着输出文件名变（1_XinStorageNet.dll → 程序集名 1_XinStorageNet）。
  而其它 DLL 用 Type.GetType("XinStorageNet.StorageNetApi, XinStorageNet")
  按程序集名反射调用 —— 程序集名一变，跨 DLL 通信静默失效（无任何报错）。

做法：
  1) 暂存/编译输出改用原名（如 XinStorageNet.dll）；
  2) 部署时复制成编号名（1_XinStorageNet.dll）到模组根目录。
  程序集标识留在元数据里，不受磁盘改名影响。
"""
import pathlib
import re

SRC = pathlib.Path(r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Source")

# 部署名 -> 原程序集名
TARGETS = {
    "1_XinStorageNet.dll": "XinStorageNet",
    "2_Hub.dll": "Hub",
    "2_AlwaysMiniMap.dll": "AlwaysMiniMap",
    "2_CorpseCleanup.dll": "CorpseCleanup",
    "3_TraderOverhaul.dll": "TraderOverhaul",
    "3_TraderQuickSell.dll": "TraderQuickSell",
    "4_XinAcidGrowth.dll": "XinAcidGrowth",
    "4_AimReloadQoL.dll": "AimReloadQoL",
    "6_XinTaskDots.dll": "XinTaskDots",
    "8_XinBank.dll": "XinBank",
}

NOTE = (
    "# 2026-11-03 功能编号重命名：部署文件名带编号前缀，但**程序集标识必须保持原名**\n"
    "# —— 其它 DLL 用 Type.GetType(\"<类型>, <程序集名>\") 按程序集名反射调用，\n"
    "# 程序集名一变，跨 DLL 通信会静默失效（找不到类型、无报错）。\n"
    "# 故：csc 输出用原名，编译完再改名部署；程序集标识留在元数据里不受影响。\n"
)

# 每个脚本：部署名 -> (stage 变量名, final 变量名) 或特殊处理
SCRIPTS = {
    "2_界面与控制中心/控制中心/build_hub.ps1": ("2_Hub.dll", "Hub", "stageDll", "finalDll"),
    "2_界面与控制中心/左上角小地图/build_AlwaysMiniMap.ps1": ("2_AlwaysMiniMap.dll", "AlwaysMiniMap", "stageDll", "finalDll"),
    "2_界面与控制中心/尸体速清/build_corpsecleanup.ps1": ("2_CorpseCleanup.dll", "CorpseCleanup", "stageOut", "out"),
    "2_界面与控制中心/任务僵尸小点/build_taskdots.ps1": ("6_XinTaskDots.dll", "XinTaskDots", "stageDll", "finalDll"),
    "6_任务与世界_清剿台账自愈/build_sleeperfix.ps1": ("6_XinSleeperFix.dll", "XinSleeperFix", "stageDll", "finalDll"),
}


def main():
    for rel, (deploy, asm, stage_var, final_var) in SCRIPTS.items():
        p = SRC / rel
        if not p.exists():
            print("跳过(不存在):", rel)
            continue
        raw = p.read_bytes()
        has_bom = raw.startswith(b"\xef\xbb\xbf")
        t = raw.decode("utf-8-sig")
        orig = t

        # 1) stage 变量改用原名
        t = re.sub(
            r'(\$' + stage_var + r'\s*=\s*Join-Path\s+\$\w+\s+")' + re.escape(deploy) + r'(")',
            r'\1' + asm + r'.dll\2',
            t,
        )
        # 2) 部署：在复制到 final 之前，先把 stage 文件复制成编号名
        #    统一改成：Copy-Item $stage <numbered> ; Copy-Item <numbered> $final
        numbered_stage = f'{stage_var}_numbered'
        insert = (
            f'    # 部署用编号名（程序集标识保持 {asm}）\r\n'
            f'    ${numbered_stage} = Join-Path (Split-Path -Parent ${stage_var}) "{deploy}"\r\n'
            f'    Copy-Item ${stage_var} ${numbered_stage} -Force\r\n'
        )
        # 替换 Copy-Item $stage... $final 的两处
        t = re.sub(
            r'([ \t]*)Copy-Item \$' + stage_var + r' (\(\$final_var \+ "\.new"\)|\$final_var) -Force',
            lambda m: (
                f"{m.group(1)}{insert}"
                f"{m.group(1)}Copy-Item ${numbered_stage} {m.group(2)} -Force"
            ),
            t,
        )

        if t == orig:
            print("未改动(模式不匹配):", rel)
            continue

        if NOTE not in t:
            lines = t.splitlines()
            lines.insert(0, NOTE.rstrip("\n"))
            t = "\r\n".join(lines) + "\r\n"
        p.write_bytes((b"\xef\xbb\xbf" if has_bom else b"") + t.encode("utf-8"))
        print("已修正:", rel)


if __name__ == "__main__":
    main()
