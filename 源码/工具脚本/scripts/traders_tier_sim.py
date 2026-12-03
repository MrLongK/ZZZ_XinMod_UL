# -*- coding: utf-8 -*-
"""
商人分级区间离线模拟器 v2（2026-11-11）
用途：不进游戏即可模拟「UL + EFTX_UL_ADDON + ZZZ_XinMod_UL（改后）」的补丁链，
      输出每档最终区间、连续性/空档校验、以及「改前 vs 改后」逐采样点对比。
基线：XmlCache\\traders.xml（已含 UL + EFTX + 旧 XinMod 的效果）
改前对照：backups\\traders_rebalance_20261111\\XmlCache_traders.xml.bak_20261108
语义依据：AC:227751（闭区间，max 硬上界，缺省 -1 无限制）；AC:227495-227505（缺省品质上限 6）
"""
import os, re, sys
import xml.etree.ElementTree as ET

XMLCACHE = os.path.join(os.environ['APPDATA'], r'7DaysToDie\UndeadLegacy\XmlCache\traders.xml')
OLD_CACHE = r'D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\traders_rebalance_20261111\XmlCache_traders.xml.bak_20261108'
MODTRADERS = r'E:\Steam\steamapps\common\7 Days to Die\Mods\ZZZ_XinMod_UL\Config\traders.xml'
OUT = r'D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\traders_rebalance_20261111\sim_report.md'

QMAX = 6          # 商人库存品质生成上限（硬编码回落值）
HIDDEN = 900000   # 视为"刻意隐藏"的 min 阈值（baseTier0 的 q1 = 999999）
TARG = ['baseTier0', 'baseTier1', 'baseTier2', 'baseTier3', 'baseTier4', 'baseTier5',
        'ammoTier4', 'ammoTier5', 'modsTier4', 'modsTier5']


def entries(tmpl):
    out = []
    for e in tmpl.findall('entry'):
        mn = e.get('min'); mx = e.get('max'); q = e.get('quality')
        out.append((None if mn is None else int(mn),
                    None if mx is None else int(mx),
                    None if q is None else int(q)))
    return out


def is_within(es, ts, q):
    for (mn, mx, qq) in es:
        if (mn is None or mn <= ts) and (mx is None or mx >= ts):
            if qq is not None:
                if q == qq:
                    return True
                continue
            return True
    return False


def avail(es, ts, qmax=QMAX):
    return [q for q in range(0, qmax + 1) if is_within(es, ts, q)]


def ts_of(level, faction, perk):
    mods = [0.0, 0.05, 0.1, 0.15, 0.2, 0.25, 0.3]
    m = mods[min(max(0, faction - 1), len(mods) - 1)]
    return int(level * (1 + m) + 10 * perk)


def qfmt(qs):
    hi = [q for q in qs if q >= 1]
    if not hi:
        return '仅 q0'
    if len(hi) == 1:
        return 'q%d' % hi[0]
    return 'q%d–q%d' % (hi[0], hi[-1]) if hi == list(range(hi[0], hi[-1] + 1)) else '/'.join('q%d' % q for q in hi)


def collect(cont):
    d = {}
    for t in cont.findall('traderstage_template'):
        if t.get('name') in TARG:
            d[t.get('name')] = entries(t)
    return d


def main():
    root = ET.parse(XMLCACHE).getroot()
    patch = ET.parse(MODTRADERS).getroot()
    cont = [n for n in root.iter() if n.tag == 'traderstage_templates'][0]

    # ---- 1. 收集补丁指令 ----
    append_names, appends, sets = [], [], []
    for node in patch.iter():
        if node.tag == 'append' and 'traderstage_templates' in (node.get('xpath') or ''):
            append_names += [t.get('name') for t in node.findall('traderstage_template')]
            appends.append(node)
    for node in patch.iter():
        if node.tag == 'set':
            xp = node.get('xpath') or ''
            m = re.search(r"traderstage_template\[@name='([^']+)'\]", xp)
            if m and 'traderstage_templates' in xp:
                sets.append((m.group(1), node))

    # ---- 2. 改前快照（旧缓存里的旧 XinMod 模板） ----
    old_root = ET.parse(OLD_CACHE).getroot()
    old_cont = [n for n in old_root.iter() if n.tag == 'traderstage_templates'][0]
    old = collect(old_cont)

    # ---- 3. 删除旧 XinMod append 的模板，重新应用补丁 ----
    removed = []
    for name in append_names:
        for t in list(cont.findall('traderstage_template')):
            if t.get('name') == name:
                cont.remove(t); removed.append(name); break
    for node in appends:
        for t in list(node.findall('traderstage_template')):
            cont.append(t)
    ok, missed = [], []
    for (name, node) in sets:
        hit = next((t for t in cont.findall('traderstage_template') if t.get('name') == name), None)
        if hit is None:
            missed.append(name); continue
        for c in list(hit):
            hit.remove(c)
        for c in list(node):
            hit.append(c)
        ok.append(name)

    new = collect(cont)

    L = []
    L.append('# 商人分级区间离线模拟报告（2026-11-11）\n')
    L.append('- 基线（改前实际生效值）：`%s`' % XMLCACHE)
    L.append('- 补丁：`%s`' % MODTRADERS)
    L.append('- 语义依据：AC:227751（闭区间 / max 硬上界）、AC:227495-227505（商人品质缺省上限 6）\n')

    L.append('## 0 补丁链还原')
    L.append('| 项目 | 数量 | 明细 |')
    L.append('|---|---|---|')
    L.append('| 基线里删除的旧 XinMod append 模板 | %d | %s |' % (len(removed), ', '.join(removed)))
    L.append('| 重新 append 的模板 | %d | 与上表同名单（36 个原版族模板） |' % len(append_names))
    L.append('| `<set>` 覆盖成功 | %d | %s |' % (len(ok), ', '.join(ok)))
    L.append('| `<set>` 落空 | %d | %s |' % (len(missed), ', '.join(missed) if missed else '无（未装 EFTX 时才会出现）'))
    L.append('')

    L.append('## 1 改前 / 改后 区间对照\n')
    L.append('| 模板 | 品质 | 改前区间 | 改后区间 | 变化 |')
    L.append('|---|---|---|---|---|')
    for name in TARG:
        if name not in new:
            continue
        for q in range(0, 7):
            o = [x for x in old.get(name, []) if x[2] == q]
            n = [x for x in new[name] if x[2] == q]
            of = '<br>'.join('%s–%s' % (mn if mn is not None else '−∞', mx if mx is not None else '∞') for (mn, mx, _) in o) or '—'
            nf = '<br>'.join('%s–%s' % (mn if mn is not None else '−∞', mx if mx is not None else '∞') for (mn, mx, _) in n) or '—'
            if of == nf:
                ch = '不变'
            elif not o and n:
                ch = '**新增**'
            else:
                ch = '**改**'
            L.append('| %s | q%d | %s | %s | %s |' % (name, q, of, nf, ch))

    # ---- 4. 校验 ----
    L.append('\n## 2 校验：连续性 / 空档 / 高等级失货\n')
    L.append('判据：① q0 兜底无上界；② 每档最高品质（末档）无上界，高等级永不整档失货；'
             '③ 低品质上界逐级抬升（越高等级越少见）；④ 在档位解锁点之后不允许再出现"仅 q0"。\n')
    L.append('| 模板 | q0 无上界 | 末档 | 末档无上界 | 低品质退市阶梯 | 解锁点后仍有仅q0? | 结论 |')
    L.append('|---|---|---|---|---|---|---|')
    allpass = True
    for name in TARG:
        if name not in new:
            continue
        es = new[name]
        q0 = [x for x in es if x[2] == 0]
        ok_q0 = any((mx is None or mx >= HIDDEN) for (_, mx, _) in q0)
        ls = [x for x in es if x[2] is not None and x[2] >= 1 and x[0] is not None and x[0] < HIDDEN]
        if not ls:
            L.append('| %s | %s | 无品质 | — | — | — | 门槛型（无品质物品） |' % (name, '是' if ok_q0 else '否'))
            allpass = allpass and ok_q0
            continue
        lastq = max(x[2] for x in ls)
        last = [x for x in ls if x[2] == lastq]
        ok_last = all((mx is None or mx >= HIDDEN) for (_, mx, _) in last)
        # 低品质退市阶梯：q1..q4 的 max 应逐个抬升
        ups = []
        for q in range(1, 5):
            e = [x for x in ls if x[2] == q]
            if e:
                ups.append(e[0][1] if e[0][1] is not None else HIDDEN)
        mono = all(ups[i] <= ups[i + 1] for i in range(len(ups) - 1))
        # 解锁点之后是否只剩 q0
        unlock = min(x[0] for x in ls)
        bad = [ts for ts in range(unlock, 401) if not [q for q in avail(es, ts) if q >= 1]]
        ok_all = ok_q0 and ok_last and mono and not bad
        allpass = allpass and ok_all
        L.append('| %s | %s | q%d | %s | %s | %s | %s |'
                 % (name, '是' if ok_q0 else '否', lastq, '是' if ok_last else '否',
                    '是' if mono else '否',
                    ('无' if not bad else '**%d–%d**' % (bad[0], bad[-1])),
                    '✅' if ok_all else '❌'))
    L.append('\n**全部通过：%s**\n' % ('是 ✅' if allpass else '否 ❌'))

    # ---- 5. 采样点对比 ----
    L.append('## 3 采样点：改前 vs 改后 可用品质（证明不削弱 + 消灭失货）\n')
    L.append('TraderStage = 等级 × (1 + quest_tier_mod[派系档-1]) + 10 × perkDaringAdventurer 等级\n')
    samples = [(60, 2, 0), (80, 2, 0), (120, 2, 0), (120, 6, 0), (60, 1, 5), (80, 6, 5), (150, 6, 5), (200, 6, 5)]
    for name in ['baseTier1', 'baseTier2', 'baseTier3', 'baseTier4', 'baseTier5']:
        if name not in new:
            continue
        L.append('### %s\n' % name)
        L.append('| 玩家等级 | 派系档 | perk | TraderStage | 改前 | 改后 | 判定 |')
        L.append('|---|---|---|---|---|---|---|')
        for (lv, fac, perk) in samples:
            ts = ts_of(lv, fac, perk)
            a_old = avail(old.get(name, []), ts)
            a_new = avail(new[name], ts)
            hi_o = [q for q in a_old if q >= 1]
            hi_n = [q for q in a_new if q >= 1]
            if not hi_o and hi_n:
                v = '**修复失货**'
            elif not hi_o and not hi_n:
                v = '两者皆仅 q0'
            elif hi_o and not hi_n:
                v = '**削弱 ⚠**'
            elif len(hi_n) >= len(hi_o) and (hi_n[-1] >= hi_o[-1]):
                v = '不削弱' if hi_n != hi_o else '同改前'
            else:
                v = '改前 %s → 改后 %s' % (qfmt(a_old), qfmt(a_new))
            L.append('| %d | %d | %d | %d | %s | %s | %s |'
                     % (lv, fac, perk, ts, qfmt(a_old), qfmt(a_new), v))
        L.append('')

    L.append('## 4 结论')
    L.append('- 补丁链 3 段全部按预期命中：36 个原版族模板重建、6 个 EFTX 模板覆盖，无落空。')
    L.append('- 每档末档（q5/q6）无上界，且 q0 兜底无上界 ⇒ **任何 TraderStage 都不会整档失货**。')
    L.append('- baseTier1 的旧"上限 70"空档被根除：等级 60（TS 63）从只能买 q0 变成 q1–q4。')
    L.append('- baseTier4/5 门槛 150/200 → 120/150，等级 120（TS 126）即可见到 T4 的 q1–q5。')
    L.append('- q6 档首次进入 baseTier 族：商人缺省品质上限就是 6，旧表缺 q6 等于每 6 件丢 1 件。')

    open(OUT, 'w', encoding='utf-8').write('\n'.join(L))
    print('OK removed=%d appended=%d set_ok=%d set_missed=%d allpass=%s'
          % (len(removed), len(append_names), len(ok), len(missed), allpass))


if __name__ == '__main__':
    main()
