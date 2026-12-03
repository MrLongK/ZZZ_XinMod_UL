# -*- coding: utf-8 -*-
"""给另外 4 个含 ContainerStandardControls 的窗口补齐 btnSnNetTag（消除
「ContainerStandardControls.Init：parent 里找不到 btnSnNetTag」WRN，本次日志 6 次）。

只做 UL 分支（当前环境）：按钮与 ContainerStandardControls 节点同级，挂在 __instance.Parent 上，
C# 的 GetChildById 才找得到；可见性仍由 SetNetworkButtonVisible 统一闸门按宿主控制（非箱子窗口保持隐藏）。
"""
import io, os, shutil
import xml.etree.ElementTree as ET

CFG = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\XUi\windows.xml"
BK = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\windowsxml_20261113"
os.makedirs(BK, exist_ok=True)

raw = io.open(CFG, "r", encoding="utf-8", newline="").read()
if raw.count("btnSnNetTag") >= 7:
    print("btnSnNetTag 已有 %d 处，似乎已补过，跳过" % raw.count("btnSnNetTag"))
    raise SystemExit(0)

if not os.path.exists(os.path.join(BK, "windows.xml.before")):
    shutil.copyfile(CFG, os.path.join(BK, "windows.xml.before"))
    print("备份 ->", os.path.join(BK, "windows.xml.before"))

BTN = ('<ulmButton pos="130,-4" depth="4" name="snNetTagBtn" id="btnSnNetTag" '
       'caption="网络：未挂签" caption_key="" tooltip_key="sn_btn_tag_tip" upper_case="false" />')

targets = [
    ("windowOutput", "//window[@name='windowOutput']/panel"),
    ("windowDewCollector", "//window[@name='windowDewCollector']/panel[@name='header']"),
    ("windowVehicleStorage", "//window[@name='windowVehicleStorage']/rect[@name='content']"),
    ("windowBackpack", "//window[@name='windowBackpack']/rect/rect[@name='content']"),
]

blocks = []
for name, xp in targets:
    blocks.append('\t\t\t<append xpath="%s">\n' % xp)
    blocks.append('\t\t\t\t<!-- 2026-11-13：%s 也运行 XUiC_ContainerStandardControls.Init，\n' % name)
    blocks.append('\t\t\t\t     缺这个按钮会打「parent 里找不到 btnSnNetTag」WRN；与 ContainerStandardControls 同级挂，\n')
    blocks.append('\t\t\t\t     显隐交给 C# 的 SetNetworkButtonVisible 统一闸门（非箱子窗口保持隐藏）。 -->\n')
    blocks.append('\t\t\t\t' + BTN + '\n')
    blocks.append('\t\t\t</append>\n')

ANCHOR = 'tooltip_key="sn_btn_tag_tip" upper_case="false" />\n\t\t\t</append>\n\t\t</if>'
anchors = raw.count(ANCHOR)
print("锚点命中 =", anchors)
if anchors != 1:
    raise SystemExit("锚点不唯一，拒绝改动")

NEWTAIL = 'tooltip_key="sn_btn_tag_tip" upper_case="false" />\n\t\t\t</append>\n' + "".join(blocks) + '\t\t</if>'
raw = raw.replace(ANCHOR, NEWTAIL)

io.open(CFG, "w", encoding="utf-8", newline="").write(raw)
ET.parse(CFG)
after = io.open(CFG, encoding="utf-8").read()
print("btnSnNetTag 出现次数 = %d（改前 3）" % after.count("btnSnNetTag"))
for name, _ in targets:
    print("  %-22s append=%d" % (name, after.count("//window[@name='%s']" % name)))
