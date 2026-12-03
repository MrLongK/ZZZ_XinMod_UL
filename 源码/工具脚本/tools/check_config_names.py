#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""全量检测：各 DLL 内嵌的配置文件名 与 Config 目录实际文件名 是否一致。

2026-11-03 功能编号重命名把 Config\ 下的自定义配置加了编号前缀
（auto_fuel.xml → 5_auto_fuel.xml 等）。但**已编译的 DLL 把配置文件名
写死在元数据里**，若不重编，运行时读不到配置 → 静默用内置默认值，
玩家自定义数值全部被忽略，且不报错。

用法：python check_config_names.py
"""
import pathlib
import re

MOD = pathlib.Path(r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL")
CFG = MOD / "Config"

# 磁盘上的实际配置文件名。
# 注意：**各 DLL 的私有配置放在模组根目录**（不是 Config\），
# Config\ 放的是 XPath 补丁与参数 XML。两处都要比对。
on_disk = set()
for d in (MOD, CFG):
    if d.exists():
        for p in d.iterdir():
            if p.is_file():
                on_disk.add(p.name.lower())

# 只关心配置类扩展名
CFG_EXT = (".xml", ".cfg", ".json", ".csv", ".txt")

def embedded_names(blob: bytes):
    """从 DLL 字节里提取可能的配置文件名。

    .NET 元数据里字符串常量放在 #US（用户字符串堆），编码是 **UTF-16LE**；
    标识符/路径常量在 #Strings 堆，是 UTF-8/ASCII。两种都要扫。
    """
    out = set()

    def harvest(text):
        for ext in CFG_EXT:
            if text.lower().endswith(ext):
                out.add(text)
                break

    # ① UTF-16LE（用户字符串堆）
    for m in re.finditer(rb'(?:[\x20-\x7e]\x00){4,60}', blob):
        try:
            harvest(m.group().decode("utf-16-le"))
        except UnicodeDecodeError:
            pass

    # ② ASCII / UTF-8（标识符、路径）
    for m in re.finditer(rb'[\x20-\x7e]{4,60}', blob):
        harvest(m.group().decode("ascii"))

    # ③ 含中文的 UTF-8 文件名
    for m in re.finditer(rb'(?:[\xe4-\xe9][\x80-\xbf]{2}){2,20}', blob):
        try:
            harvest(m.group().decode("utf-8"))
        except UnicodeDecodeError:
            pass

    # ④ 含中文的 UTF-16LE 文件名
    for m in re.finditer(rb'(?:[\xe4-\xe9][\x80-\xbf]{2}\x00){2,20}', blob):
        try:
            harvest(m.group().decode("utf-16-le"))
        except UnicodeDecodeError:
            pass

    return out


def main():
    targets = []
    for d in (MOD, MOD / "plugins"):
        if d.exists():
            targets += sorted(d.glob("*.dll"))

    problems = []
    for dll in targets:
        blob = dll.read_bytes()
        names = embedded_names(blob)
        for n in sorted(names):
            low = n.lower()
            if low in on_disk:
                continue
            # 排除明显与配置无关的（引擎/框架常见名）
            if any(k in low for k in (
                ".xml.config", "system.", "microsoft.", "unityengine",
                "assembly-csharp", "netstandard", "mscorlib",
            )):
                continue
            # 是否存在"去掉编号前缀后"的同名文件？→ 说明是重命名造成的错配
            stripped = re.sub(r"^\d+_", "", low)
            hit = sorted(x for x in on_disk if x == stripped)
            problems.append((dll.name, n, hit))

    if not problems:
        print("未发现内嵌配置名与磁盘不匹配的情况。")
        return

    print("发现内嵌配置名与磁盘实际文件名不一致（需重编对应 DLL）：\n")
    seen = set()
    for dll_name, emb, hits in problems:
        base = emb.replace("\\", "/").split("/")[-1].strip()
        if not base or base.lower() in on_disk:
            continue
        key = (dll_name, base.lower())
        if key in seen:
            continue
        seen.add(key)
        stripped = re.sub(r"^\d+_", "", base.lower())
        hit = sorted(x for x in on_disk if x == stripped)
        print(f"  {dll_name}")
        print(f"      内嵌: {base}")
        if hit:
            print(f"      磁盘实际是: {', '.join(hit)}   ← 错配！需重编让 DLL 内嵌新名")
        else:
            print(f"      磁盘: 无对应文件（存档目录文件 / 已废弃配置，可忽略）")


if __name__ == "__main__":
    main()
