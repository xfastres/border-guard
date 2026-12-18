/**
 * 构筑 / 策略 / 版本的配对比较。
 *
 * 修复的根本问题：
 *   过去固定用 `${seed}|${preset}` 作为配对键。
 *   - 比较不同构筑时，preset 本身是被比较的变量，用它配对会导致完全配不上；
 *   - 用 Map 存储，遇到重复样本会静默覆盖，把多个样本当成一个；
 *   - 不报告未配对的样本，用户看不到自己丢了多少数据。
 *
 * 这里的做法：
 *   1. 根据「比较维度」动态决定哪些条件必须一致、哪个变量允许不同。
 *   2. 重复样本不静默覆盖，全部报告。
 *   3. 明确给出原始样本数、有效配对数、未配对数与排除原因。
 */

import type { TrialRecord } from '../types/domain';
import { metricOf, sceneGoalOf, type MetricKey } from './metrics';

/** 比较维度：这次比较想看哪个变量的差异。 */
export type CompareDimension = 'preset' | 'strategy' | 'version' | 'scene';

/** 实验条件字段。 */
export type ConditionField =
  | 'seed'
  | 'scene'
  | 'preset'
  | 'strategy'
  | 'aim'
  | 'version'
  | 'goal'
  | 'fixture';

export const CONDITION_LABEL: Record<ConditionField, string> = {
  seed: '随机种子',
  scene: '场景',
  preset: '构筑',
  strategy: '操作策略',
  aim: '瞄准方式',
  version: '游戏版本',
  goal: '场景目标',
  fixture: '是否测试夹具',
};

export const DIMENSION_LABEL: Record<CompareDimension, string> = {
  preset: '不同构筑',
  strategy: '不同操作策略',
  version: '不同游戏版本',
  scene: '不同场景',
};

export interface PairingPlan {
  dimension: CompareDimension;
  /** 必须保持一致的实验条件。 */
  holdConstant: ConditionField[];
  /** 允许不同、并且正是被比较对象的变量。 */
  vary: ConditionField;
  /** 这套条件为什么合理，给用户看的一句话。 */
  rationale: string;
}

/**
 * 各种比较维度对应的配对条件。
 *
 * 关键判断：哪些字段属于「策略本身」。
 *   在 InkBench.cs 里，操作策略（strategy）决定 aim：
 *     slash/assist/dodge 的 aim 是 auto，cast 是 facing，preempt 是 nearest，
 *     face 是 facing，dense 是 density，gather 是 density，heavy 是 coverage。
 *   也就是说 aim 是策略的一部分，不是独立的实验条件。
 *   所以比较策略时不能要求 aim 一致；比较构筑时策略不变，aim 自然一致，可以要求。
 */
export function pairingPlan(dimension: CompareDimension): PairingPlan {
  switch (dimension) {
    case 'preset':
      return {
        dimension,
        holdConstant: ['seed', 'scene', 'strategy', 'aim', 'version', 'goal', 'fixture'],
        vary: 'preset',
        rationale:
          '比较不同构筑时，保持随机种子、场景、操作策略、瞄准方式、游戏版本和场景目标一致，只让构筑不同。',
      };
    case 'strategy':
      return {
        dimension,
        holdConstant: ['seed', 'scene', 'preset', 'version', 'goal', 'fixture'],
        vary: 'strategy',
        rationale:
          '比较不同操作策略时，保持随机种子、场景、构筑、游戏版本和场景目标一致，只让操作策略不同。瞄准方式由策略本身决定（见 InkBench.cs 的 Strategies 表），因此不作为固定条件。',
      };
    case 'version':
      return {
        dimension,
        holdConstant: ['seed', 'scene', 'preset', 'strategy', 'aim', 'goal', 'fixture'],
        vary: 'version',
        rationale:
          '比较不同游戏版本时，保持随机种子、场景、构筑、操作策略、瞄准方式和场景目标一致，只让游戏版本不同。',
      };
    case 'scene':
      return {
        dimension,
        holdConstant: ['seed', 'preset', 'strategy', 'aim', 'version', 'fixture'],
        vary: 'scene',
        rationale:
          '比较不同场景时，保持随机种子、构筑、操作策略、瞄准方式和游戏版本一致，只让场景不同。场景目标随场景变化，因此不作为固定条件。',
      };
  }
}

/** 取得一条记录在某个条件字段上的值（字符串形式，便于做键）。 */
export function conditionValue(r: TrialRecord, field: ConditionField): string {
  switch (field) {
    case 'seed':
      return String(r.seed);
    case 'scene':
      return r.scene ?? r.packLabel ?? 'unknown';
    case 'preset':
      return String(r.preset);
    case 'strategy':
      return r.strategy ?? r.modeName ?? String(r.mode);
    case 'aim':
      return r.aim ?? 'unknown';
    case 'version':
      return r.dataVersion || 'unknown';
    case 'goal':
      return sceneGoalOf(r);
    case 'fixture':
      return r.isFixture ? 'fixture' : 'real';
  }
}

/** 配对键：把所有必须一致的条件拼起来。 */
export function pairingKey(r: TrialRecord, plan: PairingPlan): string {
  return plan.holdConstant.map((f) => `${f}=${conditionValue(r, f)}`).join('|');
}

/** 被比较变量在一条记录上的取值。 */
export function varyValue(r: TrialRecord, plan: PairingPlan): string {
  return conditionValue(r, plan.vary);
}

/** 一组重复样本。 */
export interface DuplicateGroup {
  key: string;
  varyValue: string;
  /** 这一组里有几条。 */
  count: number;
  /** 组内样本的指标值。 */
  values: number[];
}

export interface PairingResult {
  plan: PairingPlan;
  /** A 侧原始样本数。 */
  rawA: number;
  /** B 侧原始样本数。 */
  rawB: number;
  /** A 侧有有效指标值的样本数。 */
  validA: number;
  /** B 侧有有效指标值的样本数。 */
  validB: number;
  /** 有效配对数。 */
  pairs: number;
  /** 配对后的 A 值。 */
  a: number[];
  /** 配对后的 B 值。 */
  b: number[];
  /** A 侧未配对的样本数。 */
  unpairedA: number;
  /** B 侧未配对的样本数。 */
  unpairedB: number;
  /** A 侧因指标无效被排除的样本数。 */
  invalidA: number;
  /** B 侧因指标无效被排除的样本数。 */
  invalidB: number;
  /** A 侧重复样本组。 */
  duplicatesA: DuplicateGroup[];
  /** B 侧重复样本组。 */
  duplicatesB: DuplicateGroup[];
  /** 被排除的重复样本总数。 */
  duplicateExcluded: number;
  /** 排除原因汇总。 */
  exclusions: { reason: string; count: number }[];
  /** 当前比较条件的人类可读描述。 */
  conditions: string[];
  /** 是否存在选择性偏差。 */
  selectionBias: string | null;
  /** 是否可以给出比较结论。 */
  usable: boolean;
  /** 不能比较时的原因。 */
  unusableReason?: string;
}

/**
 * 在两组记录之间按计划配对。
 *
 * @param listA   A 侧记录
 * @param listB   B 侧记录
 * @param key     比较哪个指标
 * @param dimension 比较维度
 */
export function buildPairs(
  listA: readonly TrialRecord[],
  listB: readonly TrialRecord[],
  key: MetricKey,
  dimension: CompareDimension,
): PairingResult {
  const plan = pairingPlan(dimension);
  const exclusions = new Map<string, number>();
  const bump = (reason: string, n = 1) => exclusions.set(reason, (exclusions.get(reason) ?? 0) + n);

  const metricLabel = key === 'clear' ? '清场时间' : key;

  // 第一步：每侧按「配对键 + 被比较变量」分组，保留全部样本（不用 Map 覆盖）。
  //
  // 配对键只由 holdConstant 构成。被比较变量（vary）在两侧本来就不同，
  // 不能进入配对键，否则永远配不上。
  const collect = (list: readonly TrialRecord[], side: string) => {
    const groups = new Map<string, { key: string; vary: string; values: number[] }>();
    let valid = 0;
    let invalid = 0;
    for (const r of list) {
      const m = metricOf(r, key);
      if (m.kind !== 'valid') {
        invalid++;
        bump(
          `指标无效（${metricLabel}）：${
            m.kind === 'not-cleared' ? '未达成前提' : m.kind === 'not-applicable' ? '不适用' : '数据缺失'
          }`,
        );
        continue;
      }
      valid++;
      const k = pairingKey(r, plan);
      const v = varyValue(r, plan);
      const gk = `${k}||${v}`;
      const g = groups.get(gk);
      if (g) g.values.push(m.value);
      else groups.set(gk, { key: k, vary: v, values: [m.value] });
    }

    // 重复样本：同一侧、同一实验条件、同一被比较变量出现多次。
    // 无法确定该用哪一条，因此全部排除并如实报告，而不是静默取最后一条。
    const dupes: DuplicateGroup[] = [];
    const byKey = new Map<string, { key: string; vary: string; value: number }>();
    let dupExcluded = 0;
    for (const g of groups.values()) {
      if (g.values.length > 1) {
        dupes.push({ key: g.key, varyValue: g.vary, count: g.values.length, values: [...g.values] });
        dupExcluded += g.values.length;
        bump(`${side} 侧同一实验条件重复运行 ${g.values.length} 次，无法确定用哪一条，已全部排除`);
        continue;
      }
      // 同一配对键在一侧只应有一个样本；若出现多个不同的 vary 值，同样属于歧义。
      const existing = byKey.get(g.key);
      if (existing) {
        dupes.push({ key: g.key, varyValue: `${existing.vary} / ${g.vary}`, count: 2, values: [existing.value, g.values[0]] });
        dupExcluded += 2;
        bump(`${side} 侧同一实验条件下存在多个不同的被比较变量，无法确定用哪一条，已全部排除`);
        byKey.delete(g.key);
        continue;
      }
      byKey.set(g.key, { key: g.key, vary: g.vary, value: g.values[0] });
    }
    return { byKey, dupes, valid, invalid, dupExcluded, raw: list.length };
  };

  const A = collect(listA, 'A');
  const B = collect(listB, 'B');

  // 第二步：在配对键上取交集。
  const a: number[] = [];
  const b: number[] = [];
  const usedB = new Set<string>();
  let unpairedA = 0;

  for (const [k, ga] of A.byKey) {
    const gb = B.byKey.get(k);
    if (!gb) {
      unpairedA++;
      continue;
    }
    a.push(ga.value);
    b.push(gb.value);
    usedB.add(k);
  }

  const unpairedB = B.byKey.size - usedB.size;
  if (unpairedA > 0) bump('A 侧找不到满足相同实验条件的 B 侧样本');
  if (unpairedB > 0) bump('B 侧找不到满足相同实验条件的 A 侧样本');

  const exclusionList = Array.from(exclusions.entries())
    .map(([reason, count]) => ({ reason, count }))
    .sort((x, y) => y.count - x.count);

  // 选择性偏差：清场时间这类「只有成功局才有」的指标，
  // 失败的局被排除后，剩下的都是成功局，结论只对成功局成立。
  let selectionBias: string | null = null;
  if (key === 'clear') {
    selectionBias =
      '清场时间只统计清场成功的对局。失败的局被排除后，这里比较的是「成功局之间的快慢」，不能推广到「整体胜率」。';
  }

  const usable = a.length >= 2;
  let unusableReason: string | undefined;
  if (!usable) {
    if (A.valid === 0 || B.valid === 0) {
      unusableReason = `至少一侧没有有效的${metricLabel}样本。`;
    } else if (A.dupes.length > 0 || B.dupes.length > 0) {
      unusableReason = '重复样本被排除后，剩余可配对样本不足 2 组。';
    } else {
      unusableReason = `两侧没有满足相同实验条件的样本（${plan.holdConstant.map((f) => CONDITION_LABEL[f]).join('、')}都对不上）。`;
    }
  }

  return {
    plan,
    rawA: A.raw,
    rawB: B.raw,
    validA: A.valid,
    validB: B.valid,
    pairs: a.length,
    a,
    b,
    unpairedA,
    unpairedB,
    invalidA: A.invalid,
    invalidB: B.invalid,
    duplicatesA: A.dupes,
    duplicatesB: B.dupes,
    duplicateExcluded: A.dupExcluded + B.dupExcluded,
    exclusions: exclusionList,
    conditions: plan.holdConstant.map((f) => `${CONDITION_LABEL[f]}一致`),
    selectionBias,
    usable,
    unusableReason,
  };
}
