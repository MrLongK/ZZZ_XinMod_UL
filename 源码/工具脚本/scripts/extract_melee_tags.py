# -*- coding: utf-8 -*-
"""
提取「原版 items.xml + UL items.xml 补丁」合并后近战武器的最终 Tags 清单。

关键事实（本轮实证）：
  · UL 的 items.xml 是 XPath 补丁文件（根 <Subquake>），不是完整物品表；
  · UL 对物品普遍用 <set xpath="/items/item[@name='X']"> 并写
    <property name="Extends" value="父物品"/> —— 清空原属性后靠 Extends 链继承，
    所以 Tags 必须沿继承链解析；
  · UL 还会用 <append xpath="/items"> 新建整份 <item> 定义（自造基类），
    这些物品必须一并纳入索引，否则继承链断在中途、Tags 被判为空。

解析顺序：原版直接属性 → 递归 Extends 继承 → UL 的 set 属性 → UL 的 append 属性
          → UL 的 setattribute 精确改写
"""
import xml.etree.ElementTree as ET
import re
import json

V = r"E:\Steam\steamapps\common\7 Days To Die\Data\Config\items.xml"
U = r"E:\Steam\steamapps\common\7 Days To Die\Mods\UndeadLegacy\Config\items.xml"
OUT_TXT = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\scripts\melee_tags.txt"
OUT_JSON = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\scripts\melee_tags.json"

LOG = []


def log(s=""):
    LOG.append(s)


def props_of(elem):
    d = {}
    for p in elem.findall("property"):
        n = p.get("name")
        if n:
            d[n] = p.get("value")
    return d


def name_from_xpath(xp):
    m = re.search(r"/items/item\[@name='([^']+)'\]", xp)
    return m.group(1) if m else None


def main():
    # ---------------- 原版 ----------------
    vroot = ET.parse(V).getroot()
    vanilla = {}
    for it in vroot.findall("item"):
        n = it.get("name")
        if n:
            vanilla[n] = props_of(it)

    # ---------------- UL 补丁 ----------------
    uroot = ET.parse(U).getroot()
    ul_set = {}
    ul_append = {}
    ul_new = {}       # UL 新建的整份 item 定义
    ul_attr = {}

    for el in uroot:
        xp = el.get("xpath", "")
        nm = name_from_xpath(xp)
        if el.tag == "set" and nm:
            ul_set[nm] = props_of(el)
        elif el.tag == "append" and nm:
            ul_append.setdefault(nm, {}).update(props_of(el))
        elif el.tag == "setattribute":
            m = re.search(r"/items/item\[@name='([^']+)'\]/property\[@name='([^']+)'\]/@value", xp)
            if m:
                ul_attr[(m.group(1), m.group(2))] = el.get("value")
        # 新建整份 item：任何指令块里出现的 <item name="...">
        for it in el.iter("item"):
            n2 = it.get("name")
            if n2:
                d = ul_new.setdefault(n2, {})
                d.update(props_of(it))

    all_names = set(vanilla) | set(ul_set) | set(ul_append) | set(ul_new) | {k[0] for k in ul_attr}

    # ---------------- 继承解析 ----------------
    memo = {}
    visiting = set()

    def resolve(name):
        if name in memo:
            return memo[name]
        if name in visiting:
            return {}
        visiting.add(name)

        # 该物品自身声明的属性
        if name in ul_new:
            base = dict(ul_new[name])
        elif name in ul_set:
            base = dict(ul_set[name])      # set 整体替换；若含 Extends 就靠它继承
        else:
            base = dict(vanilla.get(name, {}))

        result = {}
        parent = base.get("Extends")
        if parent:
            result.update(resolve(parent))
        result.update(base)
        if name in ul_append:
            result.update(ul_append[name])
        for (nm2, pn), val in ul_attr.items():
            if nm2 == name:
                result[pn] = val

        visiting.discard(name)
        memo[name] = result
        return result

    for n in all_names:
        resolve(n)

    # ---------------- 输出 ----------------
    melee_names = sorted([n for n in all_names if n.startswith("melee")])
    weapon_like, tool_like, other, null_tags = [], [], [], []

    for n in melee_names:
        t = memo[n].get("Tags")
        if not t:
            null_tags.append(n)
            continue
        toks = [x.strip() for x in t.split(",") if x.strip()]
        if "zombieHand" in toks or "parts" in toks:
            other.append((n, toks))
        elif "melee" in toks:
            weapon_like.append((n, toks))
        else:
            tool_like.append((n, toks))

    log("原版物品 = %d ；合并后 = %d ；melee* = %d" % (len(vanilla), len(all_names), len(melee_names)))
    log("")
    log("=== A. Tags 仍为空（继承链走完也没拿到）: %d ===" % len(null_tags))
    for n in null_tags:
        log("  - " + n)

    log("")
    log("=== B. 含 melee 标签 / 可装 melee 类配件: %d ===" % len(weapon_like))
    for n, toks in weapon_like:
        log("  %-46s %s" % (n, ",".join(toks)))

    log("")
    log("=== C. melee* 但不含 melee（工具/零件/生化手，装不上）: %d ===" % len(tool_like + other))
    for n, toks in tool_like:
        log("  [工具] %-40s %s" % (n, ",".join(toks)))
    for n, toks in other:
        log("  [其它] %-40s %s" % (n, ",".join(toks)))

    freq = {}
    for n, toks in weapon_like:
        for x in toks:
            freq[x] = freq.get(x, 0) + 1
    log("")
    log("=== D. 近战武器 Tags 词频（共 %d 个标签）===" % len(freq))
    for k, v in sorted(freq.items(), key=lambda x: -x[1]):
        log("  %-24s %d" % (k, v))

    open(OUT_TXT, "w", encoding="utf-8").write("\n".join(LOG))
    json.dump({
        "vanilla_total": len(vanilla),
        "merged_total": len(all_names),
        "melee_total": len(melee_names),
        "weapon_with_melee": [{"name": n, "tags": ",".join(t)} for n, t in weapon_like],
        "no_melee": [{"name": n, "tags": ",".join(t)} for n, t in tool_like + other],
        "null_tags": null_tags,
        "tag_freq": freq,
        "final_tags": {n: (memo[n].get("Tags") or "") for n in melee_names},
    }, open(OUT_JSON, "w", encoding="utf-8"), ensure_ascii=False, indent=1)

    print("OK vanilla=%d merged=%d melee=%d with_melee=%d null=%d"
          % (len(vanilla), len(all_names), len(melee_names), len(weapon_like), len(null_tags)))
    print("txt ->", OUT_TXT.encode("ascii", "replace").decode())


if __name__ == "__main__":
    main()
