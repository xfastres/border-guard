import { readFileSync, readdirSync } from 'node:fs';
import { join } from 'node:path';
import { describe, expect, it } from 'vitest';
import {
  analyzeGrowth,
  analyzeMonteCarlo,
  analyzePacing,
  DEFAULT_BACKLOG_PARAMS,
  simulateBacklog,
  type GrowthSnapshot,
} from '../src/lib/models';
import { seedConfig } from '../src/data/seed';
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

const config = seedConfig();
const timeline = config.timelines[0];

describe('怪潮积压模型', () => {
  it('满足流量守恒：alive(t+dt) = alive(t) + entered - killed - removed', () => {
    const result = simulateBacklog(timeline, { seed: 1, dt: 0.25 });
    expect(result.points.length).toBeGreaterThan(10);
    let prev = 0;
    for (const p of result.points) {
      const expected = prev + p.entered - p.killed - p.removed;
      expect(p.alive).toBeCloseTo(expected, 6);
      prev = p.alive;
    }
  });

  it('总量自洽：总入场 = 总击杀 + 总移除 + 期末存活 + 被阻塞', () => {
    const result = simulateBacklog(timeline, { seed: 2, dt: 0.25, enforceBudget: false });
    const last = result.points[result.points.length - 1];
    const balance =
      result.totalEntered - result.totalKilled - result.totalRemoved - last.alive - result.totalBlocked;
    expect(Math.abs(balance)).toBeLessThan(1e-6);
  });

  it('开启预算时存活数不会超过预算上限', () => {
    const budget = 40;
    const result = simulateBacklog(timeline, { aliveBudget: budget, enforceBudget: true, seed: 3 });
    for (const p of result.points) {
      expect(p.alive).toBeLessThanOrEqual(budget + 1e-6);
    }
    expect(result.peakAlive).toBeLessThanOrEqual(budget + 1e-6);
  });

  it('关闭预算时可以观察到失控（存活超过预算）', () => {
    const result = simulateBacklog(timeline, {
      aliveBudget: 20,
      enforceBudget: false,
      killRate: 0.5,
      seed: 4,
    });
    expect(result.peakAlive).toBeGreaterThan(20);
  });

  it('击杀能力越强，峰值存活越低', () => {
    const weak = simulateBacklog(timeline, { killRate: 2, seed: 5 });
    const strong = simulateBacklog(timeline, { killRate: 20, seed: 5 });
    expect(strong.peakAlive).toBeLessThan(weak.peakAlive);
  });

  it('相同种子结果完全一致（可复现）', () => {
    const a = simulateBacklog(timeline, { seed: 99 });
    const b = simulateBacklog(timeline, { seed: 99 });
    expect(a.peakAlive).toBe(b.peakAlive);
    expect(a.points.length).toBe(b.points.length);
    expect(a.points[10].alive).toBe(b.points[10].alive);
  });

  it('始终公开计算假设，并说明没有使用标准排队论稳态假设', () => {
    const result = simulateBacklog(timeline);
    expect(result.assumptions.length).toBeGreaterThan(0);
    expect(result.assumptions.join('')).toMatch(/排队|稳态/);
  });

  it('清怪能力为 0 时给出明确警告', () => {
    const result = simulateBacklog(timeline, { killRate: 0 });
    expect(result.warnings.join('')).toMatch(/清怪能力/);
  });

  it('压力 = 存活 / 预算', () => {
    const result = simulateBacklog(timeline, { aliveBudget: 50, seed: 6 });
    for (const p of result.points) {
      expect(p.pressure).toBeCloseTo(p.alive / 50, 6);
    }
  });

  it('空时间轴不会抛异常', () => {
    const empty = { ...timeline, segments: [], duration: 10 };
    expect(() => simulateBacklog(empty)).not.toThrow();
  });

  it('极端参数不会产生 NaN 或负数存活', () => {
    const result = simulateBacklog(timeline, {
      killRate: 0,
      killRateJitter: 1,
      killRateGrowth: 0,
      otherRemovalRate: 0,
      dt: 0.05,
      seed: 7,
    });
    for (const p of result.points) {
      expect(Number.isFinite(p.alive)).toBe(true);
      expect(p.alive).toBeGreaterThanOrEqual(0);
    }
  });

  it('默认参数与文档一致', () => {
    expect(DEFAULT_BACKLOG_PARAMS.aliveBudget).toBe(66);
    expect(DEFAULT_BACKLOG_PARAMS.enforceBudget).toBe(true);
  });
});

describe('成长感知模型', () => {
  const before: GrowthSnapshot = {
    label: '升级前',
    hitsToKill: 4,
    targetsPerAttack: 2,
    clearTime: 12,
    range: 120,
    attackRate: 2.2,
    visualChange: 0,
  };
  const after: GrowthSnapshot = { ...before, label: '升级后', hitsToKill: 3, clearTime: 9, range: 150 };

  it('韦伯分数与费希纳差值计算正确', () => {
    const r = analyzeGrowth(before, after);
    const hits = r.metrics.find((m) => m.key === 'hitsToKill')!;
    expect(hits.before).toBe(4);
    expect(hits.after).toBe(3);
    expect(hits.delta).toBe(-1);
    expect(hits.ratio).toBeCloseTo(0.75, 10);
    expect(hits.weberFraction).toBeCloseTo(-0.25, 10);
    expect(hits.fechnerDelta).toBeCloseTo(Math.log(3 / 4), 10);
  });

  it('没有变化时所有差值为 0，且不出现 NaN', () => {
    const r = analyzeGrowth(before, before);
    for (const m of r.metrics) {
      expect(m.delta).toBe(0);
      expect(m.weberFraction).toBe(0);
      expect(m.fechnerDelta).toBe(0);
      expect(Number.isNaN(m.ratio)).toBe(false);
      expect(Number.isNaN(m.weberFraction)).toBe(false);
      expect(Number.isNaN(m.fechnerDelta)).toBe(false);
      expect(m.candidateNoticeable).toBe(false);
    }
  });

  it('升级前为 0 时不产生 NaN，并标记为明显变化', () => {
    const fromZero: GrowthSnapshot = { ...before, visualChange: 0 };
    const toTwo: GrowthSnapshot = { ...before, visualChange: 2 };
    const r = analyzeGrowth(fromZero, toTwo);
    const visual = r.metrics.find((m) => m.key === 'visualChange')!;
    expect(Number.isNaN(visual.ratio)).toBe(false);
    expect(Number.isNaN(visual.weberFraction)).toBe(false);
    expect(visual.candidateNoticeable).toBe(true);
    expect(visual.note).toContain('升级前为 0');
  });

  it('候选阈值可配置，并明确标注为假设', () => {
    const loose = analyzeGrowth(before, after, { weberThreshold: 0.01 });
    const strict = analyzeGrowth(before, after, { weberThreshold: 0.9 });
    const hitsLoose = loose.metrics.find((m) => m.key === 'hitsToKill')!;
    const hitsStrict = strict.metrics.find((m) => m.key === 'hitsToKill')!;
    expect(hitsLoose.candidateNoticeable).toBe(true);
    expect(hitsStrict.candidateNoticeable).toBe(false);
    expect(loose.caveats.join('')).toMatch(/假设|阈值/);
  });

  it('返回假设与限制说明', () => {
    const r = analyzeGrowth(before, after);
    expect(r.assumptions.length).toBeGreaterThan(0);
    expect(r.caveats.length).toBeGreaterThan(0);
    expect(r.totalFechner).toBeGreaterThan(0);
    expect(r.strongest).not.toBeNull();
  });

  it('极端输入不会抛异常，也不会出现 NaN', () => {
    const zero: GrowthSnapshot = { ...before, hitsToKill: 0, clearTime: 0, range: 0, attackRate: 0 };
    expect(() => analyzeGrowth(zero, before)).not.toThrow();
    const r = analyzeGrowth(zero, before);
    expect(r.metrics.length).toBeGreaterThan(0);
    for (const m of r.metrics) {
      expect(Number.isNaN(m.ratio)).toBe(false);
      expect(Number.isNaN(m.weberFraction)).toBe(false);
      expect(Number.isNaN(m.fechnerDelta)).toBe(false);
    }
  });
});

describe('战斗压力与节奏模型', () => {
  it('输出逐秒压力曲线', () => {
    const r = analyzePacing(timeline, config.enemies);
    expect(r.points.length).toBeGreaterThan(0);
    for (const p of r.points) {
      expect(p.pressure).toBeGreaterThanOrEqual(0);
      expect(p.pressure).toBeLessThanOrEqual(1);
      expect(p.freeSpace).toBeGreaterThanOrEqual(0);
      expect(p.freeSpace).toBeLessThanOrEqual(1);
    }
  });

  it('返回峰值、喘息时长与曲线形状', () => {
    const r = analyzePacing(timeline, config.enemies);
    expect(r.peakPressure).toBeGreaterThanOrEqual(0);
    expect(r.peakTime).toBeGreaterThanOrEqual(0);
    expect(r.breatherSeconds).toBeGreaterThanOrEqual(0);
    expect(typeof r.shape).toBe('string');
    expect(r.shape.length).toBeGreaterThan(0);
  });

  it('明确说明没有使用未经核实的固定心流时长规律', () => {
    const r = analyzePacing(timeline, config.enemies);
    const text = [...r.assumptions, ...r.caveats].join('');
    expect(text).toMatch(/心流|固定|未经核实|不主张|假设/);
  });

  it('玩家输出越高，压力越低', () => {
    const weak = analyzePacing(timeline, config.enemies, { playerDps: 50 });
    const strong = analyzePacing(timeline, config.enemies, { playerDps: 2000 });
    expect(strong.peakPressure).toBeLessThanOrEqual(weak.peakPressure);
  });

  it('空敌人列表不会抛异常', () => {
    expect(() => analyzePacing(timeline, [])).not.toThrow();
  });
});

describe('蒙特卡洛分析', () => {
  const records = loadRealRecords();

  it('只使用真实导入的记录，不生成任何虚构战斗结果', () => {
    const r = analyzeMonteCarlo(records);
    expect(r.overall.n).toBe(records.length);
    expect(r.groups.length).toBe(5); // 真实日志里的 5 个种子
  });

  it('分位数有序：median ≤ p95 ≤ p99', () => {
    const r = analyzeMonteCarlo(records);
    expect(r.overall.median).toBeLessThanOrEqual(r.overall.p95);
    expect(r.overall.p95).toBeLessThanOrEqual(r.overall.p99);
  });

  it('置信区间包含均值且可复现', () => {
    const a = analyzeMonteCarlo(records, { params: { seed: 5, resamples: 500 } });
    const b = analyzeMonteCarlo(records, { params: { seed: 5, resamples: 500 } });
    expect(a.overall.ciLower).toBe(b.overall.ciLower);
    expect(a.overall.ciUpper).toBe(b.overall.ciUpper);
    expect(a.overall.ciLower).toBeLessThanOrEqual(a.overall.mean);
    expect(a.overall.ciUpper).toBeGreaterThanOrEqual(a.overall.mean);
  });

  it('稳定性分级与变异系数一致', () => {
    const r = analyzeMonteCarlo(records);
    expect(['stable', 'moderate', 'volatile']).toContain(r.stability);
    if (r.coefficientOfVariation < 0.1) expect(r.stability).toBe('stable');
    if (r.coefficientOfVariation >= 0.25) expect(r.stability).toBe('volatile');
  });

  it('每个种子分组的样本数与统计量都有效', () => {
    const r = analyzeMonteCarlo(records);
    for (const g of r.groups) {
      expect(g.n).toBeGreaterThan(0);
      expect(Number.isFinite(g.mean)).toBe(true);
      expect(Number.isFinite(g.median)).toBe(true);
      expect(g.min).toBeLessThanOrEqual(g.max);
      expect(g.successRate).toBeGreaterThanOrEqual(0);
      expect(g.successRate).toBeLessThanOrEqual(1);
    }
  });

  it('异常种子判定使用修正 Z 分数阈值 3.5', () => {
    const r = analyzeMonteCarlo(records);
    for (const g of r.groups) {
      expect(g.isOutlier).toBe(Math.abs(g.modifiedZ) > 3.5);
    }
    expect(r.outlierSeeds.length).toBe(r.groups.filter((g) => g.isOutlier).length);
  });

  it('空记录不会抛异常，且明确不给出结论', () => {
    const r = analyzeMonteCarlo([]);
    expect(r.groups).toEqual([]);
    expect(r.overall.n).toBe(0);
    expect(Number.isNaN(r.overall.mean)).toBe(true);
  });

  it('返回假设与限制说明', () => {
    const r = analyzeMonteCarlo(records);
    expect(r.assumptions.length).toBeGreaterThan(0);
    expect(r.caveats.length).toBeGreaterThan(0);
  });

  it('可以换指标（例如总伤害）', () => {
    const r = analyzeMonteCarlo(records, { metric: (x) => x.damage });
    expect(r.overall.mean).toBeGreaterThan(1000);
  });
});
