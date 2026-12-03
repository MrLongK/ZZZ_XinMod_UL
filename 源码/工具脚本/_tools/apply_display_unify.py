# -*- coding: utf-8 -*-
"""把 plan.json 落到 item_modifiers.xml / ui_display.xml（单源 + 写盘前 ET 校验）。"""
import re, json, xml.etree.ElementTree as ET

BK = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\display_unify_20261112"
M  = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config"
CR = chr(13); LF = chr(10)
plan = json.load(open(BK + r"\plan.json", encoding="utf-8"))

def max_from_value(vals, dtype):
    last = vals[-1]
    n = abs(last) if dtype == "Integer" else abs(last) * 100
    s = ("%.4f" % n).rstrip("0").rstrip(".")
    return s if s else "0"

def value_list(v):
    return [float(x) for x in v.split(",") if x.strip()]

def rewrite_block(b, p, nl):
    lines = [ln for ln in b.split(LF) if "<display_value" not in ln]
    dt_re = re.compile(r'^\s*<property name="DisplayType" value="[^"]*"/>')
    idx = [i for i, ln in enumerate(lines) if dt_re.match(ln.rstrip(CR))]
    if idx:
        ind = re.match(r"^(\s*)", lines[idx[0]]).group(1)
        pos = idx[0]
        for i in reversed(idx):
            del lines[i]
    else:
        last = max(i for i, ln in enumerate(lines) if ln.strip().startswith("<property "))
        ind = re.match(r"^(\s*)", lines[last]).group(1)
        pos = last + 1
    lines.insert(pos, ind + '<property name="DisplayType" value="' + p["new_dt"] + '"/>' + nl)
    dl, seen = [], set()
    for r in p["rows"]:
        if r["d"] in seen:
            continue
        seen.add(r["d"])
        dl.append(ind + '<property name="' + r["d"] + '" value="' + r["value"] + '"/>' + nl)
    ins = next((i for i, ln in enumerate(lines) if "<effect_group" in ln), len(lines) - 1)
    for ln in reversed(dl):
        lines.insert(ins, ln)
    return LF.join(lines)

def entry_line(r):
    m = max_from_value(value_list(r["value"]), r["dtype"])
    neg = any(x < 0 for x in value_list(r["value"]))
    extra = 'negative_preferred="true"' if neg else 'display_leading_plus="true"'
    return ('\t\t\t<display_entry name="#%s" max="%s" icon="%s" title_key="%s" %s display_type="%s"/>'
            % (r["d"], m, r["icon"], r["title"], extra, r["dtype"]))

def build_ui_display(types):
    out = ['<?xml version="1.0" encoding="UTF-8"?>', "<configs>", "",
           "\t<!-- ===== 自研配件统一数值栏：配件侧 d 属性 + item_display_info（2026-11-12） ===== -->",
           '\t<!-- display_entry name="#dXxx" 由 UL 的 XUiC_ULM_ItemInfoWindow 解析成物品自身',
           "\t     property dXxx（ULM_Items.GetProperty）：带逗号的取值按品质 1..90 线性插值，",
           '\t     与 passive_effect 的 value/tier="1,90" 同源，所以显示值 = 实效值。',
           "\t     ⚠ 仅 UL 生效：纯原版不认 # 前缀，这些行会读成 0。 -->",
           '\t<append xpath="/ui_display_info/item_display">']
    for t in sorted(types):
        out.append('\t\t<item_display_info display_type="%s" display_group="modAttire">' % t)
        for r in types[t][0]["rows"]:
            out.append(entry_line(r))
        out.append("\t\t</item_display_info>")
    out += ["\t</append>", "</configs>", ""]
    return LF.join(out)

raw = open(BK + r"\item_modifiers.xml", "rb").read()
bom = raw.startswith(b"\xef\xbb\xbf")
src = raw.decode("utf-8-sig")
nl = CR if (CR + LF) in src else ""
blocks = [(m.start(), m.end(), m.group(0)) for m in
          re.finditer(r"<item_modifier\b[^>]*>.*?</item_modifier>", src, re.S)]
assert len(blocks) == 63, len(blocks)
parts, pos = [], 0
for p, (s, e, b) in zip(plan, blocks):
    assert re.search(r'name="%s"' % re.escape(p["name"]), b), p["name"]
    parts.append(src[pos:s]); parts.append(rewrite_block(b, p, nl)); pos = e
parts.append(src[pos:])
newtxt = "".join(parts)

root = ET.fromstring(newtxt)
assert newtxt.count("<display_value") == 0
n_dt = sum(1 for m in root.iter("item_modifier") if any(x.get("name") == "DisplayType" for x in m.findall("property")))
assert n_dt == 63, n_dt
print("校验通过 well-formed / item_modifier=%d / 全部有 DisplayType / display_value=0" % len(list(root.iter("item_modifier")))
      + " / CRLF=" + str(nl == CR))
open(M + r"\item_modifiers.xml", "wb").write((b"\xef\xbb\xbf" if bom else b"") + newtxt.encode("utf-8"))

types = {}
for q in plan:
    types.setdefault(q["new_dt"], []).append(q)
ui = build_ui_display(types) + LF
ET.fromstring(ui)
open(M + r"\ui_display.xml", "w", encoding="utf-8").write(ui)
print("ui_display.xml 已写入，类型:", len(types))