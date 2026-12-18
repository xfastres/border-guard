import { readFileSync, readdirSync } from 'node:fs';
import { join } from 'node:path';
import { describe, expect, it } from 'vitest';
import {
  bootstrapCI,
  comboFirstTimes,
  describeSummary,
  groupRecords,
  histogram,
  iqr,
  lightShare,
  mean,
  meanDamage,
  median,
  modifiedZScores,
  mulberry32,
  outliers,
  p50,
  p95,
  p99,
  pairedCompare,
  quantile,
  stdDev,
  successRate,
  summarize,
  variance,
} from '../src/lib/stats';
import { parseInkTrialLog } from '../src/lib/parsers';
import type { TrialRecord } from '../src/types/domain';

const IMPORT_DIR = join(process.cwd(), 'data', 'imported');

function loadRealRecords(): TrialRecord[] {
  const files = readdirSync(IMPORT_DIR).filter((f) => f.endsWith('.log')).sort();
  const all: TrialRecord[] = [];
  for (const f of files) {
    all.push(...parseInkTrialLog(readFileSync(join(IMPORT_DIR, f), 'utf8'), f).records);
  }
  return all;
}

describe('基础统计量', () => {
  it('mulberry32 可复现且落在 [0,1)', () => {
    const a = mulberry32(42);
    const b = mulberry32(42);
    for (let i = 0; i < 100; i++) {
      const x = a();
      expect(x).toBe(b());
      expect(x).toBeGreaterThanOrEqual(0);
      expect(x).toBeLessThan(1);
    }
    expect(mulberry32(43)()).not.toBe(mulberry32(42)());
  });

  it('均值 / 方差 / 标准差', () => {
    expect(mean([1, 2, 3, 4])).toBe(2.5);
    // 样本方差（n-1）：[1,2,3,4] → 5/3
    expect(variance([1, 2, 3, 4])).toBeCloseTo(5 / 3, 10);
    expect(variance([1, 2, 3, 4], false)).toBeCloseTo(1.25, 10);
    expect(stdDev([2, 2, 2])).toBe(0);
  });

  it('空数组不会抛异常', () => {
    expect(Number.isNaN(mean([]))).toBe(true);
    expect(Number.isNaN(stdDev([]))).toBe(true);
  });

  it('分位数使用 R type 7', () => {
    const v = [1, 2, 3, 4, 5];
    expect(quantile(v, 0)).toBe(1);
    expect(quantile(v, 1)).toBe(5);
    expect(quantile(v, 0.5)).toBe(3);
    // type 7: h = (n-1)p + 1
    expect(quantile(v, 0.25)).toBeCloseTo(2, 10);
    expect(quantile(v, 0.75)).toBeCloseTo(4, 10);
  });

  it('分位数对未排序输入不敏感', () => {
    expect(quantile([5, 1, 4, 2, 3], 0.5)).toBe(3);
  });

  it('p50 / p95 / p99 与分位数一致', () => {
    const v = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    expect(p50(v)).toBe(quantile(v, 0.5));
    expect(p95(v)).toBe(quantile(v, 0.95));
    expect(p99(v)).toBe(quantile(v, 0.99));
  });

  it('中位数与四分位距', () => {
    expect(median([3, 1, 2])).toBe(2);
    expect(iqr([1, 2, 3, 4, 5])).toBeCloseTo(2, 10);
  });

  it('summarize 输出完整字段', () => {
    const s = summarize([1, 2, 3, 4, 5]);
    expect(s.n).toBe(5);
    expect(s.mean).toBe(3);
    expect(s.min).toBe(1);
    expect(s.max).toBe(5);
    expect(s.p50).toBe(3);
  });

  it('summarize 会剔除非有限值', () => {
    const s = summarize([1, 2, NaN, Infinity, 3]);
    expect(s.n).toBe(3);
    expect(s.mean).toBe(2);
  });

  it('describeSummary 生成的文字包含样本量', () => {
    const text = describeSummary('清场时间', summarize([1, 2, 3]), '秒');
    expect(text).toContain('清场时间');
    expect(text).toContain('3');
    expect(text).toContain('秒');
  });
});

describe('离群值', () => {
  it('modifiedZScores 对中位数与 MAD 稳健', () => {
    const v = [10, 10, 10, 10, 10, 10, 10, 100];
    const z = modifiedZScores(v);
    expect(z[7]).toBeGreaterThan(3.5);
    expect(Math.abs(z[0])).toBeLessThan(3.5);
  });

  it('outliers 找出异常值', () => {
    const v = [10, 10, 10, 10, 10, 10, 10, 100];
    const found = outliers(v);
    expect(found.map((o) => o.index)).toContain(7);
  });

  it('全部相同的值不会被判为离群', () => {
    expect(outliers([5, 5, 5, 5, 5])).toEqual([]);
  });
});

describe('自助法置信区间', () => {
  const sample = [4.1, 4.5, 3.9, 4.3, 4.0, 4.6, 4.2, 4.4];

  it('相同种子给出完全相同的区间（可复现）', () => {
    const a = bootstrapCI(sample, { seed: 7, resamples: 500 });
    const b = bootstrapCI(sample, { seed: 7, resamples: 500 });
    expect(a.lower).toBe(b.lower);
    expect(a.upper).toBe(b.upper);
  });

  it('不同种子给出不同区间', () => {
    // 注意：样本很小时分位数会落在离散质量点上，不同种子可能得到完全相同的区间
    // （实测 8 个一位小数的样本，种子 1 与 2 的区间完全一致）。
    // 因此这里用连续分布的样本验证种子确实参与了重采样。
    const rand = mulberry32(11);
    const continuous = Array.from({ length: 60 }, () => 4 + rand() * 2);
    const a = bootstrapCI(continuous, { seed: 1, resamples: 2000 });
    const b = bootstrapCI(continuous, { seed: 2, resamples: 2000 });
    expect(a.lower).not.toBe(b.lower);
    expect(a.upper).not.toBe(b.upper);
  });

  it('区间包含样本均值，且下界不大于上界', () => {
    const ci = bootstrapCI(sample, { resamples: 1000 });
    expect(ci.lower).toBeLessThanOrEqual(mean(sample));
    expect(ci.upper).toBeGreaterThanOrEqual(mean(sample));
    expect(ci.method).toBe('bootstrap-percentile');
    expect(ci.level).toBe(0.95);
  });

  it('样本量越大区间越窄', () => {
    const rand = mulberry32(99);
    const big = Array.from({ length: 400 }, () => 4 + rand());
    const small = big.slice(0, 12);
    const ciBig = bootstrapCI(big, { resamples: 800, seed: 3 });
    const ciSmall = bootstrapCI(small, { resamples: 800, seed: 3 });
    expect(ciBig.upper - ciBig.lower).toBeLessThan(ciSmall.upper - ciSmall.lower);
  });

  it('单个样本退化为点', () => {
    const ci = bootstrapCI([5], { resamples: 100 });
    expect(ci.lower).toBe(5);
    expect(ci.upper).toBe(5);
  });

  it('空样本返回 NaN 而不是抛异常', () => {
    const ci = bootstrapCI([], { resamples: 100 });
    expect(Number.isNaN(ci.lower)).toBe(true);
  });

  it('可以使用中位数作为统计量', () => {
    const ci = bootstrapCI([1, 2, 3, 100], { stat: median, resamples: 400, seed: 5 });
    expect(ci.lower).toBeLessThanOrEqual(ci.upper);
  });
});

describe('配对比较', () => {
  it('差值统计正确（默认数值更小算更好）', () => {
    const a = [10, 12, 14, 16];
    const b = [8, 12, 16, 20];
    const r = pairedCompare(a, b, { seed: 1, resamples: 200 });
    expect(r.n).toBe(4);
    expect(r.meanDiff).toBeCloseTo(mean([2, 0, -2, -4]), 10);
    expect(r.lowerIsBetter).toBe(true);
    // 差值 [2, 0, -2, -4]：A 更小的有 2 组，B 更小的有 1 组，持平 1 组
    expect(r.aBetter).toBe(2);
    expect(r.bBetter).toBe(1);
    expect(r.ties).toBe(1);
  });

  it('数值更大算更好时方向相反', () => {
    const a = [10, 12, 14, 16];
    const b = [8, 12, 16, 20];
    const r = pairedCompare(a, b, { seed: 1, resamples: 200, lowerIsBetter: false });
    expect(r.lowerIsBetter).toBe(false);
    expect(r.aBetter).toBe(1);
    expect(r.bBetter).toBe(2);
    expect(r.ties).toBe(1);
  });

  it('长度不一致时按较短者配对', () => {
    const r = pairedCompare([1, 2, 3], [1], { resamples: 50 });
    expect(r.n).toBe(1);
  });

  it('完全相同的两组只有平局', () => {
    const r = pairedCompare([1, 2, 3], [1, 2, 3], { resamples: 50 });
    expect(r.aBetter).toBe(0);
    expect(r.bBetter).toBe(0);
    expect(r.ties).toBe(3);
    expect(r.meanDiff).toBe(0);
  });
});

describe('直方图', () => {
  it('各箱计数之和等于样本数', () => {
    const v = [1, 2, 2, 3, 3, 3, 4, 5, 5, 9];
    const bins = histogram(v, 5);
    expect(bins.reduce((s, b) => s + b.count, 0)).toBe(v.length);
  });

  it('空输入返回空数组', () => {
    expect(histogram([], 5)).toEqual([]);
  });

  it('所有值相同时不会除零', () => {
    expect(() => histogram([3, 3, 3], 5)).not.toThrow();
  });
});

describe('真实记录上的指标', () => {
  const records = loadRealRecords();

  it('成功载入 360 条真实记录', () => {
    expect(records.length).toBe(360);
  });

  it('成功率在 0~1 之间', () => {
    const rate = successRate(records);
    expect(rate).toBeGreaterThanOrEqual(0);
    expect(rate).toBeLessThanOrEqual(1);
  });

  it('平均伤害为正', () => {
    expect(meanDamage(records)).toBeGreaterThan(0);
  });

  it('普攻伤害占比在 0~1 之间', () => {
    const share = lightShare(records);
    expect(share).toBeGreaterThanOrEqual(0);
    expect(share).toBeLessThanOrEqual(1);
  });

  it('当前真实日志没有受伤 / 死亡 / 首次组合技 / 积压字段', () => {
    // 这些字段在现有 INK TRIAL 输出里不存在，必须被识别为缺失而不是编造。
    expect(comboFirstTimes(records)).toEqual([]);
  });

  it('按预设分组', () => {
    const groups = groupRecords(records, (r) => r.presetName);
    expect(groups.size).toBeGreaterThan(1);
    let total = 0;
    for (const list of groups.values()) total += list.length;
    expect(total).toBe(records.length);
  });

  it('按（版本, 种子）分组后每组样本数一致（6 预设 × 3 策略）', () => {
    const groups = groupRecords(records, (r) => `${r.dataVersion}|${r.seed}`);
    expect(groups.size).toBe(20); // 4 个版本 × 5 个种子
    for (const list of groups.values()) {
      expect(list.length).toBe(18);
    }
  });
});
