/**
 * 统计分析工具。
 *
 * 所有统计方法都是确定性的、可复算的。
 * 置信区间使用非参数自助法（bootstrap），因为清场时间分布通常偏态，
 * 正态假设不可靠。随机数使用可复现的 mulberry32。
 */

import type { TrialRecord } from '../types/domain';

export function mulberry32(seed: number): () => number {
  let a = seed >>> 0;
  return () => {
    a |= 0;
    a = (a + 0x6d2b79f5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

export function mean(values: readonly number[]): number {
  if (values.length === 0) return NaN;
  let sum = 0;
  for (const v of values) sum += v;
  return sum / values.length;
}

export function variance(values: readonly number[], sample = true): number {
  const n = values.length;
  if (n < 2) return NaN;
  const m = mean(values);
  let acc = 0;
  for (const v of values) acc += (v - m) ** 2;
  return acc / (sample ? n - 1 : n);
}

export function stdDev(values: readonly number[], sample = true): number {
  return Math.sqrt(variance(values, sample));
}

/** 线性插值分位数（与 R type 7 一致）。 */
export function quantile(values: readonly number[], q: number): number {
  if (values.length === 0) return NaN;
  const sorted = [...values].sort((a, b) => a - b);
  if (sorted.length === 1) return sorted[0];
  const pos = (sorted.length - 1) * Math.min(1, Math.max(0, q));
  const lo = Math.floor(pos);
  const hi = Math.ceil(pos);
  if (lo === hi) return sorted[lo];
  return sorted[lo] + (sorted[hi] - sorted[lo]) * (pos - lo);
}

export const p50 = (v: readonly number[]) => quantile(v, 0.5);
export const p95 = (v: readonly number[]) => quantile(v, 0.95);
export const p99 = (v: readonly number[]) => quantile(v, 0.99);

export function median(values: readonly number[]): number {
  return quantile(values, 0.5);
}

/** 四分位距。 */
export function iqr(values: readonly number[]): number {
  return quantile(values, 0.75) - quantile(values, 0.25);
}

/** 离群值判定（1.5 倍 IQR 规则）。返回离群值及其索引。 */
export function outliers(values: readonly number[]): { index: number; value: number }[] {
  if (values.length < 4) return [];
  const q1 = quantile(values, 0.25);
  const q3 = quantile(values, 0.75);
  const range = q3 - q1;
  const lo = q1 - 1.5 * range;
  const hi = q3 + 1.5 * range;
  const out: { index: number; value: number }[] = [];
  values.forEach((v, index) => {
    if (v < lo || v > hi) out.push({ index, value: v });
  });
  return out;
}

/** 修正 Z 分数（基于中位数与 MAD），对偏态分布更稳健。 */
export function modifiedZScores(values: readonly number[]): number[] {
  if (values.length === 0) return [];
  const med = median(values);
  const absDev = values.map((v) => Math.abs(v - med));
  const mad = median(absDev);
  if (mad === 0) {
    // MAD 为 0 说明超过一半的值与中位数完全相同（确定性模拟里很常见）。
    // 此时不能退化成普通 Z 分数：那样会把明显的异常值压到阈值以下而漏报。
    // 改用平均绝对偏差，并换算到与 MAD 同一尺度：
    //   正态下 MAD ≈ 0.6745σ，meanAD ≈ 0.7979σ，
    //   所以 (x - med) / σ ≈ (x - med) × 0.7979 / meanAD。
    const meanAD = mean(absDev);
    if (!Number.isFinite(meanAD) || meanAD === 0) return values.map(() => 0);
    return values.map((v) => (0.7979 * (v - med)) / meanAD);
  }
  return values.map((v) => (0.6745 * (v - med)) / mad);
}

export interface Summary {
  n: number;
  mean: number;
  std: number;
  min: number;
  max: number;
  p50: number;
  p95: number;
  p99: number;
  iqr: number;
}

export function summarize(values: readonly number[]): Summary {
  const clean = values.filter((v) => Number.isFinite(v));
  return {
    n: clean.length,
    mean: mean(clean),
    std: stdDev(clean),
    min: clean.length ? Math.min(...clean) : NaN,
    max: clean.length ? Math.max(...clean) : NaN,
    p50: p50(clean),
    p95: p95(clean),
    p99: p99(clean),
    iqr: iqr(clean),
  };
}

export interface ConfidenceInterval {
  lower: number;
  upper: number;
  level: number;
  method: string;
  resamples: number;
}

/** 非参数自助法置信区间（百分位法）。 */
export function bootstrapCI(
  values: readonly number[],
  options: { level?: number; resamples?: number; seed?: number; stat?: (v: number[]) => number } = {},
): ConfidenceInterval {
  const level = options.level ?? 0.95;
  const resamples = options.resamples ?? 2000;
  const stat = options.stat ?? mean;
  const clean = values.filter((v) => Number.isFinite(v));
  if (clean.length === 0) {
    return { lower: NaN, upper: NaN, level, method: 'bootstrap-percentile', resamples };
  }
  if (clean.length === 1) {
    return { lower: clean[0], upper: clean[0], level, method: 'bootstrap-percentile', resamples };
  }
  const rand = mulberry32(options.seed ?? 20261218);
  const stats: number[] = [];
  for (let i = 0; i < resamples; i++) {
    const sample: number[] = [];
    for (let j = 0; j < clean.length; j++) {
      sample.push(clean[Math.floor(rand() * clean.length)]);
    }
    stats.push(stat(sample));
  }
  const alpha = (1 - level) / 2;
  return {
    lower: quantile(stats, alpha),
    upper: quantile(stats, 1 - alpha),
    level,
    method: 'bootstrap-percentile',
    resamples,
  };
}

/** 配对差值分析：同一组种子在两种条件下的差。 */
export interface PairedResult {
  n: number;
  meanDiff: number;
  stdDiff: number;
  ci: ConfidenceInterval;
  /** 条件 A 更好的配对数（由 lowerIsBetter 决定「更好」的方向）。 */
  aBetter: number;
  bBetter: number;
  ties: number;
  /** 本次比较中「数值更小」是否算更好。 */
  lowerIsBetter: boolean;
}

export function pairedCompare(
  a: readonly number[],
  b: readonly number[],
  options: { seed?: number; resamples?: number; lowerIsBetter?: boolean } = {},
): PairedResult {
  const lowerIsBetter = options.lowerIsBetter ?? true;
  const n = Math.min(a.length, b.length);
  const diffs: number[] = [];
  let aBetter = 0;
  let bBetter = 0;
  let ties = 0;
  for (let i = 0; i < n; i++) {
    const d = a[i] - b[i];
    diffs.push(d);
    const aWins = lowerIsBetter ? d < -1e-9 : d > 1e-9;
    const bWins = lowerIsBetter ? d > 1e-9 : d < -1e-9;
    if (aWins) aBetter++;
    else if (bWins) bBetter++;
    else ties++;
  }
  return {
    n,
    meanDiff: mean(diffs),
    stdDiff: stdDev(diffs),
    ci: bootstrapCI(diffs, { seed: options.seed, resamples: options.resamples }),
    aBetter,
    bBetter,
    ties,
    lowerIsBetter,
  };
}

/** 直方图分箱。 */
export interface Bin {
  from: number;
  to: number;
  count: number;
  label: string;
}

export function histogram(values: readonly number[], binCount = 10): Bin[] {
  const clean = values.filter((v) => Number.isFinite(v));
  if (clean.length === 0) return [];
  const min = Math.min(...clean);
  const max = Math.max(...clean);
  if (min === max) {
    return [{ from: min, to: max, count: clean.length, label: `${min.toFixed(2)}` }];
  }
  const count = Math.max(1, Math.min(binCount, clean.length));
  const width = (max - min) / count;
  const bins: Bin[] = [];
  for (let i = 0; i < count; i++) {
    const from = min + i * width;
    const to = i === count - 1 ? max : from + width;
    bins.push({ from, to, count: 0, label: `${from.toFixed(2)}~${to.toFixed(2)}` });
  }
  for (const v of clean) {
    let idx = Math.floor((v - min) / width);
    if (idx >= count) idx = count - 1;
    bins[idx].count++;
  }
  return bins;
}

/**
 * 成功率：清场（clear > 0）占比。
 *
 * @deprecated 这是旧的「用 clear > 0 当作所有场景成功标准」的实现。
 *   它对 Boss 场景和生存场景会给出错误结果（一局成功击杀 Boss 的对局
 *   clear 是 0，会被算成失败）。新代码必须使用 lib/metrics.ts 的
 *   goalOutcome / goalSummary，它们按场景目标分别计算。
 *   保留这个函数只是为了让旧测试不失败。
 */
export function successRate(records: readonly TrialRecord[]): number {
  if (records.length === 0) return NaN;
  const ok = records.filter((r) => r.clear > 0).length;
  return ok / records.length;
}

/**
 * 平均有效伤害。
 *
 * @deprecated 应使用 metrics.ts 的 metricOf(records, 'damage')，
 *   它会正确区分「没有达成前提」与「数据缺失」。
 */
export function meanDamage(records: readonly TrialRecord[]): number {
  return mean(records.map((r) => r.damage));
}

/**
 * 平均 DPS（伤害 / 战斗秒数）。
 *
 * @deprecated 应使用 metrics.ts 的 metricOf(records, 'dps')。
 */
export function meanDps(records: readonly TrialRecord[]): number {
  const values = records.filter((r) => r.seconds > 0).map((r) => r.damage / r.seconds);
  return mean(values);
}

/**
 * 普攻伤害占比。
 *
 * @deprecated 应使用 metrics.ts 的 metricOf(records, 'lightShare')。
 */
export function lightShare(records: readonly TrialRecord[]): number {
  const total = records.reduce((s, r) => s + r.damage, 0);
  if (total <= 0) return NaN;
  return records.reduce((s, r) => s + r.lightDamage, 0) / total;
}

/** 组合技首次触发时间（来自 extra 字段）。 */
export function comboFirstTimes(records: readonly TrialRecord[]): number[] {
  return records
    .map((r) => r.extra.comboFirstTime)
    .filter((v): v is number => typeof v === 'number' && Number.isFinite(v));
}

/** 承伤（来自 extra 字段）。 */
export function takenValues(records: readonly TrialRecord[]): number[] {
  return records.map((r) => r.extra.taken).filter((v): v is number => typeof v === 'number' && Number.isFinite(v));
}

/** 积压峰值（来自 extra 字段）。 */
export function backlogPeaks(records: readonly TrialRecord[]): number[] {
  return records.map((r) => r.extra.backlogPeak).filter((v): v is number => typeof v === 'number' && Number.isFinite(v));
}

/** 按字段分组。 */
export function groupRecords(
  records: readonly TrialRecord[],
  key: (r: TrialRecord) => string,
): Map<string, TrialRecord[]> {
  const map = new Map<string, TrialRecord[]>();
  for (const r of records) {
    const k = key(r);
    const list = map.get(k);
    if (list) list.push(r);
    else map.set(k, [r]);
  }
  return map;
}

/** 描述性结论文本。 */
export function describeSummary(label: string, s: Summary, unit = ''): string {
  if (s.n === 0) return `${label}：无有效样本。`;
  return `${label}：n=${s.n}，均值 ${s.mean.toFixed(2)}${unit}，中位数 ${s.p50.toFixed(2)}${unit}，P95 ${s.p95.toFixed(2)}${unit}，标准差 ${s.std.toFixed(2)}${unit}。`;
}
