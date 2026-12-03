# -*- coding: utf-8 -*-
"""修复枪口/枪管共存判定（2026-11-08）

根因：装配互斥只由 item_modifier 的 modifier_tags（运行时映射为 ItemClassModifier.ItemTags）决定；
原版/UL 把「枪口件」与「枪管件」全部塞进同一个 barrelAttachment，导致枪管与枪口天然互斥。
本模组 4 件枪口件已改为 muzzleAttachment，但原版 4 件枪口类仍是 barrelAttachment。

本脚本做三件事（幂等）：
1) 把原版/UL 的 4 件枪口类件 modifier_tags 覆盖为 muzzleAttachment（XPath set 属性，不改子内容）。
2) 清理本模组 35 件里写进 blocked_tags 的「槽位 tag」误用
   （blocked_tags 运行时比对的是「武器自身 Tags」，写 barrelAttachment/magazine 之类
    要么永远不命中（噪声），要么命中真实武器 tag 造成装不上 —— magazine 就命中 AK47 等）。
3) 不动任何其他属性/效果组。
"""
import io, os, re, shutil, sys, datetime
import xml.etree.ElementTree as ET

PATH = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
BAK_DIR = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups"

# 原版/UL 里属于「枪口」的件（枪管类的 modGunBarrelExtender / modShotgunSawedOffBarrel 保持 barrelAttachment）
MUZZLE_VANILLA = [
    "modGunMuzzleBrake",                # 制退器
    "modGunSoundSuppressorSilencer",    # 消音器
    "modGunChoke",                      # 霰弹收束器
    "modGunDuckbill",                   # 霰弹鸭嘴口
]

# 本模组 blocked_tags 里混进来的「槽位 tag」：这些值要么不是武器 tag（永不命中=噪声），
# 要么是真实武器 tag（magazine）却被误当互斥用 -> 直接造成装不上。
NOISE = {"barrelAttachment", "muzzleAttachment", "magazine", "grips", "trigger", "scope", "sideAttachment",
         "drumMagazine", "accuracy", "stocks", "bottomAttachments"}

SET_BLOCK = """
<!-- ============ 枪口/枪管共存判定修正（2026-11-08） ============ -->
<!-- 装配互斥只由 modifier_tags 决定（= ItemClassModifier.ItemTags）。
     原版/UL 的枪口类件与枪管类件同为 barrelAttachment -> 枪管与枪口不能共存。
     这里把枪口类改到 muzzleAttachment，枪管类保持 barrelAttachment：
       · 枪管 + 枪口 = 可共存
       · 枪口 + 枪口 = 仍互斥（同槽）
       · 一体式消音枪管 = barrelAttachment,muzzleAttachment 双占（见 modGunXinIntegralSuppressor） -->
\t<set xpath="/item_modifiers/item_modifier[@name='modGunMuzzleBrake']/@modifier_tags">muzzleAttachment</set>
\t<set xpath="/item_modifiers/item_modifier[@name='modGunSoundSuppressorSilencer']/@modifier_tags">muzzleAttachment</set>
\t<set xpath="/item_modifiers/item_modifier[@name='modGunChoke']/@modifier_tags">muzzleAttachment</set>
\t<set xpath="/item_modifiers/item_modifier[@name='modGunDuckbill']/@modifier_tags">muzzleAttachment</set>
"""

def main(dry=False):
    raw = io.open(PATH, "r", encoding="utf-8").read()
    changed = []

    # --- 1) 清理 blocked_tags 噪声（只动 <item_modifier ...> 元素行） ---
    def fix_line(m):
        line = m.group(0)
        def repl(mm):
            toks = [t for t in mm.group(1).split(",") if t]
            kept = [t for t in toks if t not in NOISE]
            return 'blocked_tags="%s"' % ",".join(kept) if kept else 'blocked_tags=""'
        new = re.sub(r'blocked_tags="([^"]*)"', repl, line)
        if new != line:
            changed.append((re.search(r'name="([^"]*)"', line).group(1), line.strip(), new.strip()))
        return new

    new_raw = re.sub(r'\t\t<item_modifier [^\n]*\n', fix_line, raw)

    # --- 2) 追加原版枪口件的 modifier_tags 覆盖段（幂等） ---
    marker = "枪口/枪管共存判定修正"
    if marker in new_raw:
        print("[skip] 覆盖段已存在，不重复追加")
    else:
        assert new_raw.rstrip().endswith("</configs>"), "文件末尾不是 </configs>"
        idx = new_raw.rstrip().rfind("</configs>")
        new_raw = new_raw[:idx] + SET_BLOCK.lstrip("\n") + "\n" + new_raw[idx:]
        changed.append(("<追加>", "4 件原版枪口件 modifier_tags -> muzzleAttachment", ""))

    if dry:
        for c in changed:
            print("[plan]", c[0], "\n   old:", c[1][:120], "\n   new:", c[2][:120])
        return

    # 校验 XML
    ET.fromstring(new_raw.encode("utf-8"))

    ts = datetime.datetime.now().strftime("%Y%m%d_%H%M%S")
    bak = os.path.join(BAK_DIR, "item_modifiers.xml.bak_%s_muzzlebarrel" % ts)
    shutil.copy2(PATH, bak)
    io.open(PATH, "w", encoding="utf-8", newline="").write(new_raw)

    print("[ok] 备份 ->", bak)
    print("[ok] 变更条目 %d 个：" % len(changed))
    for c in changed:
        print("   -", c[0])

if __name__ == "__main__":
    main(dry="--dry" in sys.argv)
