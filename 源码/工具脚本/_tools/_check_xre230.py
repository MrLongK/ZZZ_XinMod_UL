# -*- coding: utf-8 -*-
"""核对 XinRandomEvents v2.3.0：删掉自研选址/容器钉子，改走原版 Quest.SetupPosition。"""
import io, os

T = r"C:\Users\Administrator\AppData\Local\Temp"

def load(fn):
    return io.open(os.path.join(T, fn), encoding="utf-8", errors="replace").read()

init = load("xre230_init.cs")
req = load("xre230_requeests.cs")

print("=== XinRandomEventsInit ===")
print(("  OK    " if 'Version = "2.3.0"' in init else "  MISS  ") + 'Version = "2.3.0"')

print("=== 自研方法是否已删除 ===")
for name in ["TryPickContractSpot", "PointFetchContainerAt"]:
    print(("  已删除  OK    " if name not in req else "  仍存在 MISS  ") + name)

print("=== DeliverContract 结构 ===")
i = req.find("public static bool DeliverContract")
j = req.find("public static void SettleAllCurrent", i)
body = req[i:j]
for k in ["SetupPosition", "AddQuest", "Tracked = true", "HandleMapObject", "TrackedQuest"]:
    print(("  OK    " if k in body else "  MISS  ") + k)

# 顺序：SetupPosition 必须在 AddQuest 之前，且紧跟 if (!...) return false
pSetup = body.find("SetupPosition")
pAdd = body.find("AddQuest")
print("  顺序：SetupPosition@%d  AddQuest@%d  -> %s"
      % (pSetup, pAdd, "选点先于 AddQuest" if 0 <= pSetup < pAdd else "顺序异常"))
# 打印 SetupPosition 附近 6 行（ASCII）
lines = body.split("\n")
for idx, line in enumerate(lines):
    if "SetupPosition" in line:
        for k in range(max(0, idx - 2), min(len(lines), idx + 6)):
            a = "".join(ch if ord(ch) < 128 else "" for ch in lines[k]).rstrip()
            if a.strip():
                print("    " + a[:150])
        break

# 手工 SetPositionData 是否已移除
print("=== 手工位置写入是否已移除 ===")
for k in ["SetPositionData", "PositionData[", "FinalizePoint"]:
    print(("  仍存在  " if k in body else "  已移除  OK    ") + k)

print("=== UTF-16LE 中文日志串 ===")
data = open(os.path.join(T, "xre230.dll"), "rb").read()
for k in ["原版未选到合适地点，本日不下发（避免留下无位置任务）", "选址=原版 SetupPosition", "委托已静默入簿并标注："]:
    hit = data.find(k.encode("utf-16-le"))
    print(("  OK    @0x%05x  " % hit if hit >= 0 else "  MISS  -----  ") + repr(k))
