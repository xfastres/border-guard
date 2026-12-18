/**
 * 战斗数据分析的结论推导。
 *
 * 设计原则（来自 Owner 的反馈「不能要求用户先理解一堆统计图表」）：
 *   - 先给结论，再给依据。
 *   - 条件不充分时明确说「无法判断」，禁止强行给出结论。
 *   - 每条结论都能定位到依据、对比和异常样本。
 *   - 所有数值都由实际数据推导，没有任何硬编码的示例数字。
 */

import type { TrialRecord } from '../types/domain';
import {
  goalOutcome,
  goalSummary,
  isComparableForTimeRanking,
  sceneGoalOf,
  validValues,
  type MetricKey,
} from './metrics';
import { mean, quantile } from './stats';
import { buildPairs, type CompareDimension } from './pairing';
import { pairedCompare } from './stats';

export type ConclusionKind = 'answer' | 'insufficient' | 'warning';

export interface Conclusion {
  id: string;
  kind: ConclusionKind;
  /** 问题，例如「哪套构筑清怪最快？」 */
  question: string;
  /** 结论正文。 */
  answer: string;
  /** 依据说明。 */
  basis: string;
  /** 样本量。 */
  sampleSize: number;
  /** 适用条件。 */
  conditions: string;
  /** 可以跳转的关联页面。 */
  links: { label: string; target: 'detail' | 'compare' | 'anomalies' }[];
  /** 建议的进一步测试。 */
  suggestions: string[];
}

const fmt = (v: number, digits = 2): string => (Number.isFinite(v) ? v.toFixed(digits) : '—');
const pct = (v: number): string => (Number.isFinite(v) ? `${(v * 100).toFixed(1)}%` : '—');

/** 按构筑（preset）分组统计清场表现。 */
function byPreset(records: readonly TrialRecord[]) {
  const map = new Map<number, TrialRecord[]>();
  for (const r of records) {
    const list = map.get(r.preset);
    if (list) list.push(r);
    else map.set(r.preset, [r]);
  }
  return Array.from(map.entries()).map(([preset, list]) => {
    const out = goalOutcome(list, 'clear');
    return {
      preset,
      name: list[0].presetName,
      n: out.n,
      successN: out.successN,
      successRate: out.successRate,
      meanTime: mean(out.successTimes),
      medianTime: quantile(out.successTimes, 0.5),
    };
  });
}

/** 按操作策略分组。 */
function byStrategy(records: readonly TrialRecord[]) {
  const map = new Map<string, TrialRecord[]>();
  for (const r of records) {
    const key = r.strategy ?? r.modeName;
    const list = map.get(key);
    if (list) list.push(r);
    else map.set(key, [r]);
  }
  return Array.from(map.entries()).map(([strategy, list]) => {
    const out = goalOutcome(list, 'clear');
    return {
      strategy,
      n: out.n,
      successN: out.successN,
      successRate: out.successRate,
      meanTime: mean(out.successTimes),
    };
  });
}

/**
 * 推导全部结论。
 *
 * 只回答任务要求的五个问题：
 *   1. 哪套构筑清怪最快？
 *   2. 哪套构筑最稳定？
 *   3. 主动释放技能有没有明显收益？
 *   4. 哪种敌群最容易导致失败？
 *   5. 是否存在明显异常？
 * 数据不足以回答时，明确说明缺什么。
 */
export function deriveConclusions(records: readonly TrialRecord[]): Conclusion[] {
  const out: Conclusion[] = [];

  if (records.length === 0) return out;

  const goals = goalSummary(records);
  const clearRows = records.filter((r) => sceneGoalOf(r) === 'clear');
  const presets = byPreset(clearRows).filter((p) => p.successN > 0);
  const allLinks: Conclusion['links'] = [
    { label: '查看依据', target: 'detail' },
    { label: '对比构筑', target: 'compare' },
    { label: '查看异常样本', target: 'anomalies' },
  ];

  /* ── 1. 哪套构筑清怪最快？ ── */
  if (!isComparableForTimeRanking(records)) {
    out.push({
      id: 'fastest',
      kind: 'insufficient',
      question: '哪套构筑清怪最快？',
      answer: '当前数据混合了不同类型的场景，不能直接比较用时。',
      basis: `清场场景 ${goals.clear.n} 局、首领场景 ${goals.boss.n} 局、生存场景 ${goals.survive.n} 局。首领战的「击杀用时」和生存战的「存活时长」与清场时间不是一回事，混在一起排名没有意义。`,
      sampleSize: records.length,
      conditions: '混合场景',
      links: [{ label: '查看依据', target: 'detail' }],
      suggestions: ['在「详细数据」里按场景筛选，只看清场场景的构筑对比。'],
    });
  } else if (presets.length < 2) {
    out.push({
      id: 'fastest',
      kind: 'insufficient',
      question: '哪套构筑清怪最快？',
      answer: '当前数据只包含一套构筑，无法比较。',
      basis: `只有 ${presets.length} 套构筑有清场成功的记录。`,
      sampleSize: clearRows.length,
      conditions: '单一构筑',
      links: allLinks,
      suggestions: ['导入包含多套构筑的测试结果。'],
    });
  } else {
    const sorted = [...presets].sort((a, b) => a.meanTime - b.meanTime);
    const fastest = sorted[0];
    const slowest = sorted[sorted.length - 1];
    const gap = slowest.meanTime - fastest.meanTime;
    const meaningful = gap > 0.05 && fastest.successN >= 5;

    out.push({
      id: 'fastest',
      kind: meaningful ? 'answer' : 'insufficient',
      question: '哪套构筑清怪最快？',
      answer: meaningful
        ? `「${fastest.name}」平均 ${fmt(fastest.meanTime)} 秒清场，最慢的「${slowest.name}」要 ${fmt(slowest.meanTime)} 秒，相差 ${fmt(gap)} 秒。`
        : `各套构筑的清场时间相差不到 0.05 秒，目前看不出明显区别。`,
      basis: `只统计清场成功的对局。「${fastest.name}」成功 ${fastest.successN} / ${fastest.n} 局（${pct(fastest.successRate)}），「${slowest.name}」成功 ${slowest.successN} / ${slowest.n} 局（${pct(slowest.successRate)}）。失败的局不参与用时计算，否则会把失败当成 0 秒拉低均值。`,
      sampleSize: clearRows.length,
      conditions: `清场场景，${presets.length} 套构筑`,
      links: allLinks,
      suggestions: meaningful ? [] : ['增加测试局数或换成更难的敌群，放大构筑之间的差异。'],
    });
  }

  /* ── 2. 哪套构筑最稳定？ ── */
  if (presets.length >= 2) {
    const withRate = presets.filter((p) => p.n >= 5);
    if (withRate.length >= 2) {
      const sorted = [...withRate].sort((a, b) => b.successRate - a.successRate);
      const best = sorted[0];
      const worst = sorted[sorted.length - 1];
      out.push({
        id: 'stable',
        kind: best.successRate - worst.successRate > 0.02 ? 'answer' : 'insufficient',
        question: '哪套构筑最稳定？',
        answer:
          best.successRate - worst.successRate > 0.02
            ? `「${best.name}」最稳，成功率 ${pct(best.successRate)}；「${worst.name}」最低，只有 ${pct(worst.successRate)}。`
            : '各套构筑的成功率相差不到 2%，稳定性上没有明显区别。',
        basis: `成功率 = 达成场景目标的局数 ÷ 该目标的总局数。「${best.name}」${best.successN} / ${best.n} 局，「${worst.name}」${worst.successN} / ${worst.n} 局。`,
        sampleSize: withRate.reduce((s, p) => s + p.n, 0),
        conditions: '清场场景',
        links: allLinks,
        suggestions: [],
      });
    }
  }

  /* ── 3. 主动释放技能有没有明显收益？ ── */
  const strategies = byStrategy(clearRows);
  // slash 是基线（自动连斩、不手动施放），cast 是手动施放重击与飞剑。
  const baseline = strategies.find((s) => s.strategy === 'slash' || s.strategy === '0 仅连斩与固有联动' || s.strategy === '仅连斩与固有联动');
  const manual = strategies.find((s) => s.strategy === 'cast' || s.strategy === '2 脚本主动重击与飞剑' || s.strategy === '脚本主动重击与飞剑');

  if (!baseline || !manual) {
    out.push({
      id: 'active',
      kind: 'insufficient',
      question: '主动释放技能有没有明显收益？',
      answer: '当前数据缺少「不手动施放」或「手动施放」的对照，无法判断。',
      basis: `已有的操作策略：${strategies.map((s) => s.strategy).join('、') || '无'}。`,
      sampleSize: clearRows.length,
      conditions: '缺少对照策略',
      links: allLinks,
      suggestions: ['导入同时包含 slash（不手动施放）与 cast（手动施放）的测试结果。'],
    });
  } else {
    const a = clearRows.filter((r) => (r.strategy ?? r.modeName) === baseline.strategy);
    const b = clearRows.filter((r) => (r.strategy ?? r.modeName) === manual.strategy);
    const res = buildPairs(a, b, 'clear', 'strategy');

    if (!res.usable) {
      out.push({
        id: 'active',
        kind: 'insufficient',
        question: '主动释放技能有没有明显收益？',
        answer: '两种策略之间没有足够的可比样本，无法判断。',
        basis: res.unusableReason ?? '配对失败。',
        sampleSize: res.pairs,
        conditions: res.conditions.join('、'),
        links: allLinks,
        suggestions: ['需要在相同种子、相同场景、相同构筑下分别运行两种策略。'],
      });
    } else {
      const cmp = pairedCompare(res.a, res.b, { lowerIsBetter: true, seed: 20261218 });
      const significant = cmp.ci.lower > 0 || cmp.ci.upper < 0;
      const diff = cmp.meanDiff; // 基线 − 手动，正数表示手动更快
      out.push({
        id: 'active',
        kind: significant ? 'answer' : 'insufficient',
        question: '主动释放技能有没有明显收益？',
        answer: significant
          ? `手动施放平均缩短了 ${fmt(Math.abs(diff))} 秒清场时间，这个差异在统计上是可靠的。`
          : `手动施放平均缩短了 ${fmt(Math.abs(diff))} 秒，但差异太小，当前数据不足以证明主动操作有明显优势。`,
        basis: `在相同种子、相同场景、相同构筑下比较 ${res.pairs} 组。手动更快的有 ${cmp.bBetter} 组，更慢的有 ${cmp.aBetter} 组，持平 ${cmp.ties} 组。95% 置信区间是 [${fmt(cmp.ci.lower)}, ${fmt(cmp.ci.upper)}] 秒，区间跨过 0 就说明差异可能只是随机波动。`,
        sampleSize: res.pairs,
        conditions: res.conditions.join('、'),
        links: allLinks,
        suggestions: significant
          ? []
          : ['增加测试局数。', '在首领战、生存压力、高血量敌群下再测一次，主动操作的收益可能在这些场景才显现。'],
      });
    }
  }

  /* ── 4. 哪种敌群最容易导致失败？ ── */
  const byScene = new Map<string, TrialRecord[]>();
  for (const r of clearRows) {
    const key = r.scene ?? r.packLabel;
    const list = byScene.get(key);
    if (list) list.push(r);
    else byScene.set(key, [r]);
  }
  const scenes = Array.from(byScene.entries())
    .map(([scene, list]) => {
      const o = goalOutcome(list, 'clear');
      return { scene, n: o.n, successRate: o.successRate, failN: o.n - o.successN };
    })
    .filter((s) => s.n >= 3);

  if (scenes.length === 0) {
    out.push({
      id: 'hardest',
      kind: 'insufficient',
      question: '哪种敌群最容易导致失败？',
      answer: '当前数据里没有足够的敌群样本。',
      basis: '需要至少 3 局同一敌群的数据。',
      sampleSize: clearRows.length,
      conditions: '敌群样本不足',
      links: allLinks,
      suggestions: ['导入覆盖多种敌群的测试结果。'],
    });
  } else {
    const sorted = [...scenes].sort((a, b) => a.successRate - b.successRate);
    const worst = sorted[0];
    out.push({
      id: 'hardest',
      kind: 'answer',
      question: '哪种敌群最容易导致失败？',
      answer: `「${worst.scene}」最容易失败，成功率只有 ${pct(worst.successRate)}（${worst.n - worst.failN} / ${worst.n} 局成功）。`,
      basis: `共比较 ${scenes.length} 种敌群。失败包含超时与阵亡。`,
      sampleSize: scenes.reduce((s, x) => s + x.n, 0),
      conditions: '清场场景',
      links: allLinks,
      suggestions: [],
    });
  }

  /* ── 5. 是否存在明显异常？ ── */
  // 最简单也最可靠的判据：成功率远低于整体，或清场时间出现极端离群值。
  const outlierNotes: string[] = [];
  for (const p of presets) {
    if (p.n >= 5 && p.successRate < goals.clear.successRate - 0.3) {
      outlierNotes.push(`「${p.name}」成功率 ${pct(p.successRate)}，比整体 ${pct(goals.clear.successRate)} 低 30 个百分点以上`);
    }
  }
  const clearTimes = validValues(clearRows, 'clear');
  if (clearTimes.length >= 10) {
    const med = quantile(clearTimes, 0.5);
    const p99 = quantile(clearTimes, 0.99);
    if (p99 > med * 3) {
      outlierNotes.push(`清场时间的 P99（${fmt(p99)} 秒）是中位数（${fmt(med)} 秒）的三倍以上，说明存在极端慢的对局`);
    }
  }

  out.push({
    id: 'anomaly',
    kind: outlierNotes.length > 0 ? 'warning' : 'answer',
    question: '是否存在明显异常？',
    answer:
      outlierNotes.length > 0
        ? `发现 ${outlierNotes.length} 处值得注意的情况。`
        : '没有发现明显异常。',
    basis: outlierNotes.length > 0 ? outlierNotes.join('；') + '。' : '各构筑的成功率与整体接近，清场时间没有极端离群值。',
    sampleSize: records.length,
    conditions: '全部记录',
    links: [{ label: '查看异常样本', target: 'anomalies' }, { label: '查看依据', target: 'detail' }],
    suggestions: outlierNotes.length > 0 ? ['到「异常样本」里查看具体是哪些对局。'] : [],
  });

  return out;
}

/** 数值模型页需要的分组数据。 */
export interface GroupStat {
  name: string;
  n: number;
  successN: number;
  successRate: number;
  meanTime: number;
  medianTime: number;
}

export function presetStats(records: readonly TrialRecord[]): GroupStat[] {
  return byPreset(records.filter((r) => sceneGoalOf(r) === 'clear')).map((p) => ({
    name: p.name,
    n: p.n,
    successN: p.successN,
    successRate: p.successRate,
    meanTime: p.meanTime,
    medianTime: p.medianTime,
  }));
}

export function strategyStats(records: readonly TrialRecord[]): GroupStat[] {
  return byStrategy(records.filter((r) => sceneGoalOf(r) === 'clear')).map((s) => ({
    name: s.strategy,
    n: s.n,
    successN: s.successN,
    successRate: s.successRate,
    meanTime: s.meanTime,
    medianTime: s.meanTime,
  }));
}

export type { MetricKey, CompareDimension };
