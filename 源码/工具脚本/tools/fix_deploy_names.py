#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""给 4 个构建脚本补上「改名部署」：暂存用原名，部署时复制成编号名。

程序集标识写在 .NET 元数据里，与磁盘文件名无关；
csc 用原名输出即可保证 Type.GetType("类型, 原程序集名") 反射照常工作。
"""
import pathlib

SRC = pathlib.Path(r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Source")

# 脚本 -> (stage 变量, final 变量, 编号文件名)
JOBS = {
    "2_界面与控制中心/左上角小地图/build_AlwaysMiniMap.ps1": ("stageDll", "finalDll", "2_AlwaysMiniMap.dll"),
    "2_界面与控制中心/尸体速清/build_corpsecleanup.ps1": ("stageOut", "out", "2_CorpseCleanup.dll"),
    "2_界面与控制中心/任务僵尸小点/build_taskdots.ps1": ("stageDll", "finalDll", "6_XinTaskDots.dll"),
    "6_任务与世界_清剿台账自愈/build_sleeperfix.ps1": ("stageDll", "finalDll", "6_XinSleeperFix.dll"),
}


def main():
    for rel, (stage_var, final_var, numbered) in JOBS.items():
        p = SRC / rel
        if not p.exists():
            print("跳过:", rel)
            continue
        raw = p.read_bytes()
        bom = raw.startswith(b"\xef\xbb\xbf")
        t = raw.decode("utf-8-sig")
        o = t

        # 在每个 Copy-Item $stage... 之前插入「复制成编号名」
        lines = t.splitlines()
        out = []
        for l in lines:
            s = l.strip()
            if s.startswith("Copy-Item $" + stage_var + " ") and "$numbered" not in l:
                indent = l[: len(l) - len(l.lstrip())]
                out.append(
                    f"{indent}$numberedDll = Join-Path (Split-Path -Parent ${stage_var}) \"{numbered}\""
                )
                out.append(f"{indent}Copy-Item ${stage_var} $numberedDll -Force")
                # 原来的 Copy-Item 改为从 numberedDll 复制
                l = l.replace(f"Copy-Item ${stage_var} ", "Copy-Item $numberedDll ", 1)
            out.append(l)
        t = "\r\n".join(out) + ("\r\n" if t.endswith("\n") else "")

        if t == o:
            print("未改动(未匹配):", rel)
            continue
        p.write_bytes((b"\xef\xbb\xbf" if bom else b"") + t.encode("utf-8"))
        print("已插入改名部署:", rel)


if __name__ == "__main__":
    main()
