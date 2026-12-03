# -*- coding: utf-8 -*-
"""核对 XinRandomEvents v2.2.0：委托选址 + 容器定位 + 地图标记链；以及失败分支不 AddQuest。"""
import io, os, re

T = r"C:\Users\Administrator\AppData\Local\Temp"

def load(fn):
    return io.open(os.path.join(T, fn), encoding="utf-8", errors="replace").read()

init = load("xre_init.cs")
req = load("xre_requeests.cs")

print("=== XinRandomEventsInit ===")
for k in ['Version = "2.2.0"']:
    print(("  OK    " if k in init else "  MISS  ") + k)

print("=== REQuests / DeliverContract ===")
i = req.find("public static bool DeliverContract")
j = req.find("public static void SettleAllCurrent", i)
body = req[i:j if j > 0 else i + 6000]
for k in ["TryPickContractSpot", "PointFetchContainerAt", "Tracked = true",
          "HandleMapObject", "TrackedQuest = q", "AddQuest", "SetPositionData"]:
    print(("  OK    " if k in body else "  MISS  ") + k)

# 关键顺序：选址检查必须在 AddQuest 之前
pTry = body.find("TryPickContractSpot")
pAdd = body.find("AddQuest")
print("  顺序：TryPickContractSpot@%d  AddQuest@%d  => %s"
      % (pTry, pAdd, "选址先于 AddQuest ✔" if 0 <= pTry < pAdd else "顺序异常 ✘"))

print("=== 选址/容器 helper ===")
i2 = req.find("static bool TryPickContractSpot")
j2 = req.find("static bool PointFetchContainerAt", i2)
spot = req[i2:j2 if j2 > 0 else i2 + 3000]
for k in ["GetRandomPOINearWorldPos", "GetHeightAt", "CanPlayersSpawnAtPos",
          "FastTags", "GetDynamicPrefabDecorator"]:
    print(("  OK    " if k in spot else "  MISS  ") + k)
# 确认没有把 difficulty 传进 POI 筛选（第 5 个参数是 0）
m = re.search(r"GetRandomPOINearWorldPos\(([^;]{0,300})\)", spot, re.S)
print("  POI 调用片段:", " ".join((m.group(1) if m else "<none>").split())[:200])

i3 = req.find("static bool PointFetchContainerAt")
body3 = req[i3:i3 + 1200]
for k in ["ObjectiveFetchFromContainer", "FinalizePoint"]:
    print(("  OK    " if k in body3 else "  MISS  ") + k)

print("=== UTF-16LE 中文字符串（dll 内） ===")
data = open(os.path.join(T, "xre220.dll"), "rb").read()
for k in ["选址失败，放弃下发（避免给玩家一个走不到的任务）", "委托已静默入簿并标注：", "容器=", "委托容器定位失败："]:
    hit = data.find(k.encode("utf-16-le"))
    print(("  OK    @0x%05x  " % hit if hit >= 0 else "  MISS  -----  ") + repr(k))
