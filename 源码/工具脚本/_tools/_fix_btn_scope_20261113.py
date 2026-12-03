# -*- coding: utf-8 -*-
"""windows.xml 收敛：删掉 windowBackpack 的 btnSnNetTag append，其余 3 个按钮默认 visible="false"。
判据：btnSnNetTag 计数 11 -> 9；ET.parse 通过；其余 append 不动。
"""
import io, os, re, shutil
import xml.etree.ElementTree as ET

CFG = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\XUi\windows.xml"
BK = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\windowsxml_20261113"
os.makedirs(BK, exist_ok=True)

raw = io.open(CFG, "r", encoding="utf-8", newline="").read()
print("改前 btnSnNetTag 计数 =", raw.count("btnSnNetTag"))

if not os.path.exists(os.path.join(BK, "windows.xml.before_btnfix")):
    shutil.copyfile(CFG, os.path.join(BK, "windows.xml.before_btnfix"))
    print("备份 -> windows.xml.before_btnfix")

# 1) 删除 windowBackpack 的整块 append（含其注释）
start_tag = '<append xpath="//window[@name=\'windowBackpack\']/rect/rect[@name=\'content\']">'
i = raw.find(start_tag)
if i < 0:
    raise SystemExit("未找到 windowBackpack append")
# 回溯到行首
ls = raw.rfind("\n", 0, i) + 1
je = raw.find("</append>", i)
if je < 0:
    raise SystemExit("windowBackpack append 未闭合")
jend = raw.find("\n", je) + 1
removed = raw[ls:jend]
print("删除块行数 =", removed.count("\n"))
raw = raw[:ls] + raw[jend:]

# 2) 其余 3 个窗口的 ulmButton 加 visible="false"
targets = ["windowOutput", "windowDewCollector", "windowVehicleStorage"]
for t in targets:
    tag = '<append xpath="//window[@name=\'%s\']' % t
    a = raw.find(tag)
    if a < 0:
        raise SystemExit("未找到 %s append" % t)
    b = raw.find("</append>", a)
    block = raw[a:b]
    m = re.search(r'<ulmButton([^>]*?)id="btnSnNetTag"([^>]*?)/>', block, re.S)
    if not m:
        raise SystemExit("%s 里未找到 ulmButton id=btnSnNetTag" % t)
    whole = m.group(0)
    if 'visible="false"' in whole:
        print("  %-22s 已有 visible=false，跳过" % t)
        continue
    newbtn = whole.replace('id="btnSnNetTag"', 'id="btnSnNetTag" visible="false"')
    raw = raw[:a] + block.replace(whole, newbtn) + raw[b:]
    print("  %-22s ulmButton 加 visible=false" % t)

io.open(CFG, "w", encoding="utf-8", newline="").write(raw)
ET.parse(CFG)
after = io.open(CFG, encoding="utf-8").read()
print("改后 btnSnNetTag 计数 =", after.count("btnSnNetTag"))
print("backpack 残留 =", after.count("windowBackpack"))
print("visible=\"false\" 的 btnSnNetTag =", len(re.findall(r'id="btnSnNetTag"\s+visible="false"', after)))
