#!/usr/bin/env python3
# 用法: python perf_analyze.py frame.csv [--scene 名称] [--target 60] [--label 改动前/后]
# 从 PresentMon 的 frame.csv 取 MsBetweenPresents，算中位帧时间 / P95 / P99 / 1% low / 尖峰次数。
import argparse, csv, statistics

def load(path):
    vals = []
    with open(path, newline='', encoding='utf-8-sig') as f:
        for row in csv.DictReader(f):
            s = row.get('MsBetweenPresents')
            if not s:
                continue
            try:
                x = float(s)
            except ValueError:
                continue
            if 0.0 < x < 10000.0:
                vals.append(x)
    return vals

def pctl(sorted_vals, p):
    n = len(sorted_vals)
    if n == 0:
        return float('nan')
    k = int(round(p * n + 0.5))
    k = max(1, min(k, n))
    return sorted_vals[k - 1]

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('csv')
    ap.add_argument('--scene', default='未命名场景')
    ap.add_argument('--target', type=float, default=60.0, help='目标帧率，用于 1%% low 判定')
    ap.add_argument('--label', default='')
    a = ap.parse_args()
    vals = load(a.csv)
    if len(vals) < 100:
        print('样本不足(%d)，请确认 capture 时段覆盖了完整场景' % len(vals)); return
    s = sorted(vals)
    med = statistics.median(vals)
    p95 = pctl(s, 0.95); p99 = pctl(s, 0.99)
    n1 = max(1, int(len(vals) * 0.01))
    low1_ms = sum(s[-n1:]) / n1
    fps_med = 1000.0 / med; fps_low1 = 1000.0 / low1_ms
    spikes = sum(1 for v in vals if v > 2.0 * med)
    ok_p99 = p99 <= 1.5 * med
    ok_low = fps_low1 >= 0.6 * a.target
    ok_spike = spikes <= 1
    print('场景=%s 标签=%s 帧数=%d' % (a.scene, a.label or '-', len(vals)))
    print('  中位帧时间 %.2f ms (=%.1f FPS)  P95 %.2f ms  P99 %.2f ms' % (med, fps_med, p95, p99))
    print('  1%% low %.1f FPS (最慢1%%平均 %.2f ms)  >2×中位尖峰 %d 次' % (fps_low1, low1_ms, spikes))
    print('  判定 P99<=1.5×中位: %s | 1%%low>=%.0f%%×%.0f=%.1f: %s | 尖峰<=1: %s' % (
        'PASS' if ok_p99 else 'FAIL', 60, a.target, 0.6 * a.target, 'PASS' if ok_low else 'FAIL',
        'PASS' if ok_spike else 'FAIL'))

if __name__ == '__main__':
    main()
