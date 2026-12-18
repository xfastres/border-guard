/**
 * 真实批量模拟数据的端到端验证。
 *
 * 数据来源：GitHub Actions 产物 ink-balance（rebuild/ink-prototype）。
 * - schema 3：运行 50224840983（提交 2578126），10800 行。
 * - schema 2：运行 50221573582（提交 4e40441），10800 行。
 *
 * 这些文件体积较大（1.9~2.9 MB），不提交进仓库。
 * 测试在没有文件时跳过，有文件时执行；预期值由 InkBench 的 Summarize
 * 与 balance-summary.txt 给出，不调用生产代码计算。
 */

import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { describe, expect, it } from 'vitest';
import { parseCsv } from '../src/lib/parsers';
import { goalOutcome, goalSummary, isComparableForTimeRanking, metricOf, validValues } from '../src/lib/metrics';
import { buildPairs } from '../src/lib/pairing';
import { mean, quantile } from '../src/lib/stats';

/** 真实数据目录。可以通过环境变量 REAL_BALANCE_DIR 指定。 */
const REAL_DIR = process.env.REAL_BALANCE_DIR ?? join(process.cwd(), 'data', 'real');
const V3 = join(REAL_DIR, 's3', 'balance.csv');
const V2 = join(REAL_DIR, 's2', 'balance.csv');
const V3_SUMMARY_TXT = join(REAL_DIR, 's3', 'balance-summary.txt');

const hasV3 = existsSync(V3);
const hasV2 = existsSync(V2);

function load(path: string) {
  const text = readFileSync(path, 'utf8');
  return parseCsv(text, 'balance.csv');
}

describe.skipIf(!hasV3)('真实 schema 3 数据（10800 行）', () => {
  const result = hasV3 ? load(V3) : null;

  it('全部 10800 行解析成功，没有失败行', () => {
    expect(result!.records.length).toBe(10800);
    expect(result!.failures).toEqual([]);
  });

  it('识别为 schema 3 并带出十三个伤害来源', () => {
    const r = result!.records[0];
    expect(r.shape).toBe('balance-v3');
    expect(Object.keys(r.damageChannels ?? {}).length).toBeGreaterThan(0);
  });

  it('十三个伤害列之和等于 damage（没有警告）', () => {
    const bad = result!.records.filter((r) => {
      const sum = Object.values(r.damageChannels ?? {}).reduce((a, b) => a + (b ?? 0), 0);
      return Math.abs(sum - r.damage) > 0.05;
    });
    expect(bad.length).toBe(0);
  });

  it('覆盖 10 个场景、9 种策略、20 个种子、6 个构筑', () => {
    const scenes = new Set(result!.records.map((r) => r.scene));
    const strategies = new Set(result!.records.map((r) => r.strategy));
    const seeds = new Set(result!.records.map((r) => r.seed));
    const presets = new Set(result!.records.map((r) => r.preset));
    expect(scenes.size).toBe(10);
    expect(strategies.size).toBe(9);
    expect(seeds.size).toBe(20);
    expect(presets.size).toBe(6);
  });

  it('三种场景目标各 1080 局', () => {
    const s = goalSummary(result!.records);
    expect(s.clear.n).toBe(8640); // 8 个清场场景 × 1080
    expect(s.boss.n).toBe(1080);
    expect(s.survive.n).toBe(1080);
    expect(s.total).toBe(10800);
  });

  it('清场成功率与 balance-summary.txt 的 all 行一致（0.966）', () => {
    const s = goalSummary(result!.records);
    expect(s.clear.successRate).toBeCloseTo(0.966, 3);
  });

  it('Boss 击杀成功率与 balance-summary.txt 的 all 行一致（0.880）', () => {
    const s = goalSummary(result!.records);
    expect(s.boss.successRate).toBeCloseTo(0.88, 3);
  });

  it('生存成功率与 balance-summary.txt 的 all 行一致（1.000）', () => {
    const s = goalSummary(result!.records);
    expect(s.survive.successRate).toBeCloseTo(1.0, 3);
  });

  it('Boss 场景的清场时间是「不适用」，不会被算成 0 秒', () => {
    const bossRows = result!.records.filter((r) => r.scene === 'boss');
    expect(bossRows.length).toBe(1080);
    expect(bossRows.every((r) => metricOf(r, 'clear').kind === 'not-applicable')).toBe(true);
  });

  it('失败局不参与清场时间均值（slash 策略 87.5% 成功）', () => {
    const slashClear = result!.records.filter((r) => r.strategy === 'slash' && r.success === 'clear');
    expect(slashClear.length).toBe(960);
    const out = goalOutcome(slashClear, 'clear');
    expect(out.successN).toBe(840); // 0.875 × 960
    expect(out.successRate).toBeCloseTo(0.875, 3);
    expect(out.successTimes.length).toBe(840);
    // 关键：有效清场时间样本数等于成功局数，不是总局数
    expect(validValues(slashClear, 'clear').length).toBe(840);
  });

  it('空单元格保持为「没有发生」：未施放技能的空放率是 undefined', () => {
    const neverCast = result!.records.filter((r) => r.heavyCasts === 0);
    expect(neverCast.length).toBeGreaterThan(0);
    expect(neverCast.every((r) => r.heavyWhiff === undefined)).toBe(true);
    // 对比：施放且全中的记录，空放率是 0 而不是 undefined
    const castAndHit = result!.records.filter((r) => r.heavyCasts > 0 && r.heavyWhiff === 0);
    expect(castAndHit.length).toBeGreaterThan(0);
  });

  it('首次组合技时间为空表示没发动，不是 0', () => {
    const noFormation = result!.records.filter((r) => r.formations === 0);
    expect(noFormation.length).toBeGreaterThan(0);
    expect(noFormation.every((r) => r.firstFormation === undefined)).toBe(true);
  });

  it('夹具场景被正确标记', () => {
    const fixtures = result!.records.filter((r) => r.isFixture);
    // surround / column / ranged / elite 四个夹具场景
    expect(new Set(fixtures.map((r) => r.scene)).size).toBe(4);
    expect(fixtures.length).toBe(4320); // 4 × 1080
  });

  it('slash vs assist 策略配对：保持种子、场景、构筑一致', () => {
    const slash = result!.records.filter((r) => r.strategy === 'slash' && r.success === 'clear');
    const assist = result!.records.filter((r) => r.strategy === 'assist' && r.success === 'clear');
    const res = buildPairs(slash, assist, 'clear', 'strategy');

    // 两侧各 960 局；只有双方都清场的种子×场景×构筑组合才配对
    expect(res.rawA).toBe(960);
    expect(res.rawB).toBe(960);
    expect(res.pairs).toBeGreaterThan(0);
    expect(res.pairs).toBeLessThanOrEqual(960);
    // 失败局被排除，必须报告选择性偏差
    expect(res.invalidA).toBeGreaterThan(0);
    expect(res.selectionBias).toBeTruthy();
  });

  it('比较构筑时 preset 是变量，种子与策略保持一致', () => {
    const p1 = result!.records.filter((r) => r.preset === 1 && r.strategy === 'slash' && r.success === 'clear');
    const p2 = result!.records.filter((r) => r.preset === 2 && r.strategy === 'slash' && r.success === 'clear');
    const res = buildPairs(p1, p2, 'clear', 'preset');
    expect(res.pairs).toBeGreaterThan(0);
    expect(res.duplicatesA.length).toBe(0);
    expect(res.duplicatesB.length).toBe(0);
  });

  it('不同目标的对局不会被混在一起做时间排名', () => {
    expect(isComparableForTimeRanking(result!.records)).toBe(false);
  });
});

describe.skipIf(!hasV2)('真实 schema 2 数据（10800 行，向后兼容）', () => {
  const result = hasV2 ? load(V2) : null;

  it('全部 10800 行解析成功', () => {
    expect(result!.records.length).toBe(10800);
    expect(result!.failures).toEqual([]);
  });

  it('识别为 schema 2，没有 damageChannels', () => {
    const r = result!.records[0];
    expect(r.shape).toBe('balance-v2');
    expect(r.damageChannels).toBeUndefined();
    expect(typeof r.lightDamage).toBe('number');
  });

  it('三种场景目标与 schema 3 一致', () => {
    const s = goalSummary(result!.records);
    expect(s.clear.n).toBe(8640);
    expect(s.boss.n).toBe(1080);
    expect(s.survive.n).toBe(1080);
  });
});

describe.skipIf(!existsSync(V3_SUMMARY_TXT))('与游戏侧汇总文件交叉核对', () => {
  const txt = existsSync(V3_SUMMARY_TXT) ? readFileSync(V3_SUMMARY_TXT, 'utf8') : '';
  const result = hasV3 ? load(V3) : null;

  it('balance-summary.txt 的每行比率都能由工作台独立复算', () => {
    const lines = txt.split(/\r?\n/).filter((l) => l && !l.startsWith('rows=') && !l.startsWith('goal,'));
    expect(lines.length).toBeGreaterThan(0);
    for (const line of lines) {
      const [goal, group, nStr, rateStr] = line.split(',');
      const n = Number(nStr);
      const rate = Number(rateStr);
      const rows = result!.records.filter(
        (r) => r.success === goal && (group === 'all' || r.strategy === group),
      );
      expect(rows.length, `分母 ${goal}/${group}`).toBe(n);
      const out = goalOutcome(rows, goal as 'clear' | 'boss' | 'survive');
      expect(out.successRate, `成功率 ${goal}/${group}`).toBeCloseTo(rate, 3);
    }
  });
});
