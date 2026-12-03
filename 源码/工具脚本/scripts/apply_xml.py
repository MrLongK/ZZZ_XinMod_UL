#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""把 artifacts 里的补丁片段安全追加进模组 Config（备份 + 校验 + 幂等）
用法: python apply_xml.py [--dry]
"""
import os, re, sys, shutil, datetime

WS = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
SRC = os.path.join(WS, "artifacts", "xinEnchantBooks")
BK  = os.path.join(WS, "backups")

TARGETS = [("items.xml", "xinBook_Ench"), ("buffs.xml", "xin_buff_marker")]

def inner_patch(path):
    """从完整 XML 文档中取出 <append xpath=...> 节点文本"""
    with open(path, encoding="utf-8") as f:
        txt = f.read()
    m = re.search(r"(<append xpath=.*?</append>)", txt, re.S)
    if not m:
        raise SystemExit("片段里没找到 append 节点: " + path)
    return m.group(1)

def apply_one(frag_path, mod_path, marker, dry):
    if not os.path.exists(mod_path):
        print("缺失目标:", mod_path); return False
    # 幂等：已含 xinBook_Ench 就跳过
    with open(mod_path, encoding="utf-8-sig") as f:
        cur = f.read()
    if "xinBook_Ench" in cur or "xin_debuff_" in cur:
        print("已存在附魔内容，跳过:", os.path.basename(mod_path)); return True
    frag = inner_patch(frag_path)
    idx = cur.rfind("</configs>")
    if idx < 0:
        print("找不到 </configs>:", mod_path); return False
    merged = cur[:idx] + "\n<!-- ===== 近战附魔书系统 xinEnchantBooks（脚本生成，请勿手改） ===== -->\n" + frag + "\n" + cur[idx:]

    from lxml import etree
    try:
        etree.fromstring(merged.encode("utf-8"))
    except Exception as e:
        print("!! 合并后 XML 非法，已中止:", e); return False

    if dry:
        print("[dry] 将写入", mod_path, "增加", len(frag.splitlines()), "行"); return True

    os.makedirs(BK, exist_ok=True)
    stamp = datetime.datetime.now().strftime("%Y%m%d_%H%M%S")
    bak = os.path.join(BK, os.path.basename(mod_path) + ".bak_xinEnch_" + stamp)
    shutil.copy2(mod_path, bak)
    with open(mod_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(merged)
    print("OK", mod_path, "| 备份:", bak)
    return True

def main():
    dry = "--dry" in sys.argv
    ok = True
    ok &= apply_one(os.path.join(SRC, "items.xml"), os.path.join(MOD, "Config", "items.xml"), "xinBook_Ench", dry)
    ok &= apply_one(os.path.join(SRC, "buffs.xml"), os.path.join(MOD, "Config", "buffs.xml"), "xin_buff", dry)
    print("DONE" if ok else "FAILED")

if __name__ == "__main__":
    main()
