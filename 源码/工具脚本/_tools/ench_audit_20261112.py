# -*- coding: utf-8 -*-
"""附魔书（xinMod_Ench_*）台账提取：只读，不改任何模组文件。
输出：每条附魔书的 适用标签 / 显示类型 / d 属性 / 被动效果 / 触发效果 / 描述里的百分比
"""
import csv, io, re, sys, json
from lxml import etree

MOD = r"E:\Steam\steamapps\common\7 Days to Die\Mods\ZZZ_XinMod_UL"
IM = MOD + r"\Config\item_modifiers.xml"
LOC = MOD + r"\Config\Localization.txt"
UD = MOD + r"\Config\ui_display.xml"

def parse_items():
    tree = etree.parse(IM)
    root = tree.getroot()
    rows = []
    for im in root.xpath("//item_modifier[starts-with(@name,'xinMod_Ench_')]"):
        props = {}
        for p in im.findall("property"):
            props[p.get("name")] = p.get("value")
        pe, te, reqs = [], [], []
        for eg in im.findall("effect_group"):
            tiered = eg.get("tiered")
            for peff in eg.findall("passive_effect"):
                pe.append((tiered, peff.get("name"), peff.get("operation"),
                           peff.get("value"), peff.get("tier")))
            for r in eg.findall("requirement"):
                reqs.append((tiered, r.get("name"), r.get("value"), r.get("operation"),
                             r.get("min_max"), r.get("tags")))
            for t in eg.findall("triggered_effect"):
                te.append((tiered, t.get("trigger"), t.get("action"),
                           t.get("buff") or t.get("buff_name") or "", t.get("target")))
        rows.append(dict(
            name=im.get("name"),
            installable=im.get("installable_tags"),
            blocked=im.get("blocked_tags"),
            mtags=im.get("modifier_tags"),
            itype=im.get("type"),
            display=props.get("DisplayType"),
            icon=props.get("CustomIcon"),
            econ=props.get("EconomicValue"),
            trader=props.get("TraderStageTemplate"),
            dprops={k: v for k, v in props.items() if k.startswith("d") and k != "DescriptionKey"},
            passive=pe, trig=te, req=reqs,
        ))
    return rows

def parse_loc():
    out = {}
    with io.open(LOC, "r", encoding="utf-8-sig", errors="replace") as f:
        rd = csv.reader(f)
        for row in rd:
            if not row or not row[0].startswith("xinMod_Ench_"):
                continue
            # 简中 = 倒数第 2 列，繁中 = 最后一列
            zh = row[-2] if len(row) >= 2 else ""
            out[row[0]] = zh
    return out

def parse_ui():
    tree = etree.parse(UD)
    res = {}
    for di in tree.xpath("//item_display_info[starts-with(@display_type,'xinEnch')]"):
        entries = []
        for e in di.findall("display_entry"):
            entries.append((e.get("name"), e.get("max"), e.get("title_key"),
                            e.get("display_type"), e.get("display_leading_plus")))
        res[di.get("display_type")] = entries
    return res

def pcts(text):
    return sorted(set(re.findall(r"(\d+(?:\.\d+)?)\s*%", text)))

def main():
    rows = parse_items()
    loc = parse_loc()
    ui = parse_ui()
    print("### 台账：%d 条\n" % len(rows))
    hdr = ("name|installable|blocked|DisplayType|d属性|passive|触发|RandomRoll|描述%")
    print(hdr)
    print("|".join(["-"] * 9))
    for r in rows:
        desc = loc.get(r["name"] + "Desc", "")
        rr = [q[2] for q in r["req"] if q[1] == "RandomRoll"]
        pe_s = ";".join("%s%s=%s%s" % (a, b, (c or ""), ("tier:" + d if d else ""))
                        for _, a, b, c, d in r["passive"])
        te_s = ";".join("%s/%s" % (t[2], t[3]) for t in r["trig"])
        print("%s|%s|%s|%s|%s|%s|%s|%s|%s" % (
            r["name"].replace("xinMod_Ench_", ""), r["installable"], r["blocked"] or "-",
            r["display"], json.dumps(r["dprops"], ensure_ascii=False) if r["dprops"] else "-",
            pe_s or "-", te_s or "-", ",".join(rr) or "-", ",".join(pcts(desc)) or "-"))
    print("\n### ui_display 里各 display_type 引用的条目\n")
    for k, v in sorted(ui.items()):
        print("%s -> %s" % (k, v))
    print("\n### 描述全文（简中）\n")
    for r in rows:
        n = r["name"]
        print("[%s] %s" % (n.replace("xinMod_Ench_", ""), loc.get(n + "Desc", "<无描述>")))
        print("    NAME键: %s" % loc.get(n, "<无名称>"))

if __name__ == "__main__":
    main()
