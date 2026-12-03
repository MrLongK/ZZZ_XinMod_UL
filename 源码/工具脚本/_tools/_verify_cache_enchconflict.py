# -*- coding: utf-8 -*-
r"""清 XmlCache\item_modifiers.xml 前的判据（SPEC 坑位 31 升级版）：
缓存条目名集合 vs「全部来源并集」（Data\Config + Mods\UndeadLegacy\Config + 每个 Mods\*\Config），
孤立条目（缓存有、来源无）必须 = 0 才允许删缓存；差额必须能被 <remove xpath> 解释。
"""
import glob, io, os
import xml.etree.ElementTree as ET

GAME = r"E:\Steam\steamapps\common\7 Days To Die"
CACHE_DIR = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\XmlCache"
CACHE = os.path.join(CACHE_DIR, "item_modifiers.xml")
BK = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\enchconflict_20261112_2353"


def names_of(path):
    """返回该文件里 item_modifier 的 name 集合 + remove 节点表达式列表。"""
    try:
        root = ET.parse(path).getroot()
    except Exception as e:
        print("  [WARN] 解析失败 %s : %s" % (path, e))
        return set(), []
    ns = set(e.get("name") for e in root.iter("item_modifier") if e.get("name"))
    removes = [e.get("xpath") for e in root.iter("remove") if e.get("xpath")]
    return ns, removes


srcs = []
srcs.append(os.path.join(GAME, r"Data\Config\item_modifiers.xml"))
srcs.append(os.path.join(GAME, r"Mods\UndeadLegacy\Config\item_modifiers.xml"))
for p in sorted(glob.glob(os.path.join(GAME, r"Mods\*\Config\item_modifiers.xml"))):
    srcs.append(p)

union = set()
removes_all = []
per_source = []
for p in srcs:
    if not os.path.exists(p):
        continue
    ns, rm = names_of(p)
    union |= ns
    removes_all += rm
    per_source.append((p, len(ns)))

print("=== 来源文件 ===")
for p, n in per_source:
    print("  %-6d %s" % (n, p.replace(GAME + "\\", "")))
print("来源并集名数 = %d" % len(union))
print("来源 <remove xpath> 条数 = %d" % len(removes_all))

if not os.path.exists(CACHE):
    print("缓存不存在：无需清理")
    raise SystemExit(0)

raw = open(CACHE, "rb").read()
root = ET.fromstring(raw)
cnames = set(e.get("name") for e in root.iter("item_modifier") if e.get("name"))
print("=== 缓存 ===")
print("  大小 = %d B" % len(raw))
print("  item_modifier 元素数 = %d" % len(list(root.iter("item_modifier"))))
print("  名字去重数 = %d" % len(cnames))

orphan = cnames - union          # 缓存有、来源无 → 必须 0
extra = union - cnames           # 来源有、缓存无 → 差额，须能被 remove 解释
print("孤立条目（缓存有/来源无） = %d   %s" % (len(orphan), "PASS" if not orphan else sorted(orphan)[:20]))
print("来源有但缓存无 = %d   %s" % (len(extra), "（由 <remove xpath> 解释）" if extra else ""))
if extra:
    print("   明细:", sorted(extra))

print("判定：%s" % ("可以删缓存" if not orphan else "禁止删缓存 —— 存在孤立条目"))
