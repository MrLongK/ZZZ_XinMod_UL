# -*- coding: utf-8 -*-
import math

P = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\GeneratedWorlds\Juvupe Valley\prefabs.xml"
HOME = (-735, 46, -560)

def attr(s, key):
    k = key + '="'
    i = s.find(k)
    if i < 0:
        return None
    i += len(k)
    j = s.find('"', i)
    return s[i:j]

rows = []
txt = open(P, "r", encoding="utf-8-sig", errors="replace").read()
for line in txt.splitlines():
    if "<decoration" not in line:
        continue
    name = attr(line, "name")
    pos = attr(line, "position")
    if not name or not pos:
        continue
    try:
        x, y, z = [int(v) for v in pos.split(",")]
    except ValueError:
        continue
    d = math.hypot(x - HOME[0], z - HOME[2])
    rows.append((d, name, x, y, z))

rows.sort()
print("条目总数 =", len(rows))
print("=== 距离家最近的 12 个预制体 ===")
for d, n, x, y, z in rows[:12]:
    print("  %6.1f m  %-50s pos=(%d,%d,%d)" % (d, n, x, y, z))
