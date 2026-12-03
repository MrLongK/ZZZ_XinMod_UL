
# -*- coding: utf-8 -*-
import os, hashlib, datetime, glob, xml.etree.ElementTree as ET
PL = r"C:/Users/Administrator/AppData/Roaming/7DaysToDie/UndeadLegacy/Saves/Juvupe Valley/My Game2/Player"
def md5(p):
    h = hashlib.md5()
    with open(p, "rb") as f:
        for c in iter(lambda: f.read(1 << 20), b""):
            h.update(c)
    return h.hexdigest()
print("=== 存档三件（退出后现测基线）===")
for p in sorted(glob.glob(PL + "/*.ttp") + glob.glob(PL + "/*.ttp.bak") + glob.glob(PL + "/*.ttp.meta")):
    raw = open(p, "rb").read()
    print("  %-28s %8d B  %s  mtime %s  (含 %d 个换行)" % (
        os.path.basename(p), len(raw), hashlib.md5(raw).hexdigest(),
        datetime.datetime.fromtimestamp(os.path.getmtime(p)).strftime("%Y-%m-%d %H:%M:%S"), raw.count(b"\n")))
print("=== meta 内容 ===")
mp = PL + "/EOS_0002dc906dd54c9f9156ab2183d63528.ttp.meta"
print("  " + open(mp, encoding="utf-8").read().strip())
root = ET.parse(mp).getroot()
print("  现测 level = %s ｜ distanceWalked = %s ｜ name = %s" % (root.get("level"), root.get("distanceWalked"), root.get("name")))
print("=== 部署日志 C:/Temp/deploy_hub_compass.log ===")
lg = r"C:/Temp/deploy_hub_compass.log"
if os.path.exists(lg):
    raw = open(lg, "rb").read()
    print("  存在: %d B  md5 %s  mtime %s" % (len(raw), hashlib.md5(raw).hexdigest(),
          datetime.datetime.fromtimestamp(os.path.getmtime(lg)).strftime("%Y-%m-%d %H:%M:%S")))
    print("---- 全文 ----")
    for ln in raw.decode("utf-8", "replace").split("\n"):
        print("  | " + ln)
else:
    print("  不存在（说明守护连 started 都没写出来）")
print("=== 守护脚本是否存在 ===")
for cand in [r"D:/我的资料/Agent工作区/七日杀MOD制作工作区/Source/控制中心/autodeploy_hub_compass.ps1"]:
    print("  %s -> %s" % (cand, os.path.exists(cand)))
