/**
 * 统一的指标有效性处理。
 *
 * 这是全工作台唯一的「某条记录的某个指标能不能参与统计」判定入口。
 * 页面、图表、排名、CSV 导出、配对比较和异常检测都必须经过这里，
 * 禁止在某一个页面做临时修补。
 *
 * 解决的根本问题：
 *   过去用「clear > 0」当作所有场景的成功标准，并且只过滤非有限数字。
 *   结果是失败记录以 0 秒参与均值，把平均清场时间拉低，
 *   Boss 击杀与生存挑战的成功率也被算成清场成功率。
 *
 * 这里区分四种状态：
 *   - valid          真实有效数值，可以参与统计。
 *   - not-cleared    这一局没有达成该指标的前提（例如没清场就没有清场时间）。
 *   - missing        数据里根本没有这个字段。
 *   - not-applicable 这个字段对这条记录不适用（例如 boss 场景没有清场时间）。
 */

import type { FightEnd, SceneGoal, TrialRecord } from '../types/domain';
import { GOAL_SUCCESS_END, SCENE_GOAL_BY_NAME } from '../types/domain';

/**
 * 指标有效性的四种状态。
 *
 * 注意 not-cleared 与 missing 的区别：
 *   not-cleared 是「我们知道这一局没清场」（真实信息，不是缺失）；
 *   missing 是「我们不知道」（数据缺失）。
 * 两者都不能进均值，但只有 missing 才是数据缺失。
 */
export type ValidityKind = 'valid' | 'not-cleared' | 'missing' | 'not-applicable';

export interface MetricValue {
  kind: ValidityKind;
  /** 仅当 kind === 'valid' 时有值，其余情况一律 NaN。 */
  value: number;
}

/** 指标定义。 */
export type MetricKey =
  | 'clear'
  | 'seconds'
  | 'damage'
  | 'dps'
  | 'lightShare'
  | 'heavyCasts'
  | 'flyingCasts'
  | 'taken'
  | 'peak';

export interface MetricDef {
  key: MetricKey;
  label: string;
  unit: string;
  /** 一句话说明这个指标量的是什么。 */
  note: string;
  /** 数值更小是否算更好。 */
  lowerIsBetter: boolean;
  /** 这个指标是否只在「达成场景目标」的记录上才有意义。 */
  requiresSuccess: boolean;
  /** 通俗解释，给不懂统计的用户看。 */
  plain: string;
}

export const METRICS: MetricDef[] = [
  {
    key: 'clear',
    label: '清场时间',
    unit: '秒',
    note: '只有清场成功的对局才有清场时间。失败、超时、阵亡的对局不参与计算。',
    lowerIsBetter: true,
    requiresSuccess: true,
    plain: '打完一整波敌人花了多久。失败的对局没有这个数，不会被当成 0 秒算进去。',
  },
  {
    key: 'seconds',
    label: '战斗时长',
    unit: '秒',
    note: '这一局从开始到结束的总时长，所有对局都有。',
    lowerIsBetter: true,
    requiresSuccess: false,
    plain: '这一局打了多久，不管输赢。',
  },
  {
    key: 'damage',
    label: '总有效伤害',
    unit: '',
    note: '实际打掉的生命值，溢出的部分不算。',
    lowerIsBetter: false,
    requiresSuccess: false,
    plain: '这一局一共打掉了多少血。',
  },
  {
    key: 'dps',
    label: '每秒有效伤害',
    unit: '',
    note: '总伤害 ÷ 战斗时长，逐局计算后取平均。',
    lowerIsBetter: false,
    requiresSuccess: false,
    plain: '每秒能打多少血。数值越高输出越强。',
  },
  {
    key: 'lightShare',
    label: '普攻伤害占比',
    unit: '',
    note: '普攻伤害 ÷ 总伤害。',
    lowerIsBetter: false,
    requiresSuccess: false,
    plain: '普攻贡献了多少伤害。太高说明其他技能没存在感，太低说明普攻没用。',
  },
  {
    key: 'heavyCasts',
    label: '重击施放次数',
    unit: '次',
    note: '次数，不是伤害。',
    lowerIsBetter: false,
    requiresSuccess: false,
    plain: '这一局放了几次重击。',
  },
  {
    key: 'flyingCasts',
    label: '飞剑施放次数',
    unit: '次',
    note: '次数，不是伤害。',
    lowerIsBetter: false,
    requiresSuccess: false,
    plain: '这一局放了几次飞剑。',
  },
  {
    key: 'taken',
    label: '承伤',
    unit: '',
    note: '主角损失的生命值。只有批量平衡输出才有这个字段。',
    lowerIsBetter: true,
    requiresSuccess: false,
    plain: '这一局主角掉了多少血。越低说明越安全。',
  },
  {
    key: 'peak',
    label: '同屏敌人峰值',
    unit: '只',
    note: '场上同时存在的敌人数量最大值。只有批量平衡输出才有这个字段。',
    lowerIsBetter: true,
    requiresSuccess: false,
    plain: '场上同时最多有多少只怪。太高说明可能卡顿或应付不过来。',
  },
];

export function metricDef(key: MetricKey): MetricDef {
  const def = METRICS.find((m) => m.key === key);
  if (!def) throw new Error(`未知指标：${key}`);
  return def;
}

const NOT_CLEARED: MetricValue = { kind: 'not-cleared', value: NaN };
const MISSING: MetricValue = { kind: 'missing', value: NaN };
const NOT_APPLICABLE: MetricValue = { kind: 'not-applicable', value: NaN };

function valid(value: number): MetricValue {
  return Number.isFinite(value) ? { kind: 'valid', value } : MISSING;
}

/**
 * 这一局的场景目标。
 *
 * 判定顺序：
 *   1. 记录自带 success 列（批量平衡输出）——最可信。
 *   2. 按场景名查 SCENE_GOAL_BY_NAME。
 *   3. 都没有时按 clear 处理（INK TRIAL 的固定敌群清场）。
 */
export function sceneGoalOf(r: TrialRecord): SceneGoal {
  const s = r.success;
  if (s === 'clear' || s === 'boss' || s === 'survive') return s;
  if (r.scene && SCENE_GOAL_BY_NAME[r.scene]) return SCENE_GOAL_BY_NAME[r.scene];
  return 'clear';
}

/**
 * 这一局的结局。
 *
 * 批量平衡输出有 end 列，直接用。
 * INK TRIAL 没有 end 列：clear > 0 只能证明清场了，
 * 失败时我们无法区分是阵亡还是超时，因此返回 undefined（未知），禁止猜测。
 */
export function fightEndOf(r: TrialRecord): FightEnd | undefined {
  const e = r.end;
  if (e === 'clear' || e === 'boss' || e === 'survived' || e === 'death' || e === 'timeout') return e;
  // INK TRIAL：只有清场与否是确定的
  if (r.shape === undefined || r.shape === 'ink-trial') {
    return r.clear > 0 ? 'clear' : undefined;
  }
  return undefined;
}

/** 这一局是否达成了场景目标。结局未知时返回 undefined（不是 false）。 */
export function isSuccess(r: TrialRecord): boolean | undefined {
  const end = fightEndOf(r);
  if (end === undefined) return undefined;
  return end === GOAL_SUCCESS_END[sceneGoalOf(r)];
}

/**
 * 取得某条记录在某个指标上的有效值。
 *
 * 这是全工作台唯一的指标取值入口。
 */
export function metricOf(r: TrialRecord, key: MetricKey): MetricValue {
  const def = metricDef(key);

  // 需要「达成目标」才有意义的指标（目前只有清场时间）
  if (def.requiresSuccess) {
    const end = fightEndOf(r);
    const goal = sceneGoalOf(r);
    if (goal !== 'clear') {
      // Boss 场景和生存场景根本不存在「清场时间」这个概念
      return NOT_APPLICABLE;
    }
    if (end === undefined) return NOT_CLEARED;
    if (end !== 'clear') return NOT_CLEARED;
    // 达成清场：清场时间就是战斗秒数（批量平衡）或 clear 字段（INK TRIAL）
    const v = r.clear > 0 ? r.clear : r.seconds;
    return v > 0 ? valid(v) : MISSING;
  }

  switch (key) {
    case 'seconds':
      return r.seconds > 0 ? valid(r.seconds) : MISSING;
    case 'damage':
      return valid(r.damage);
    case 'dps':
      return r.seconds > 0 && r.damage > 0 ? valid(r.damage / r.seconds) : MISSING;
    case 'lightShare':
      return r.damage > 0 ? valid(r.lightDamage / r.damage) : MISSING;
    case 'heavyCasts':
      return valid(r.heavyCasts);
    case 'flyingCasts':
      return valid(r.flyingCasts);
    case 'taken': {
      // 承伤在批量平衡输出里是独立字段，在 INK TRIAL 里藏在 extra
      if (typeof r.taken === 'number') return valid(r.taken);
      const t = r.extra?.taken;
      return typeof t === 'number' ? valid(t) : MISSING;
    }
    case 'peak':
      return typeof r.peak === 'number' ? valid(r.peak) : MISSING;
    case 'clear':
      // requiresSuccess 为 true 的指标在函数开头已经处理，这里不会到达。
      return NOT_APPLICABLE;
  }
}

/** 只保留有效数值。 */
export function validValues(records: readonly TrialRecord[], key: MetricKey): number[] {
  const out: number[] = [];
  for (const r of records) {
    const m = metricOf(r, key);
    if (m.kind === 'valid') out.push(m.value);
  }
  return out;
}

/** 有效值的数量。 */
export function validCount(records: readonly TrialRecord[], key: MetricKey): number {
  let n = 0;
  for (const r of records) if (metricOf(r, key).kind === 'valid') n++;
  return n;
}

/** 指标有效性的完整分布，用于界面解释「为什么样本数比记录数少」。 */
export interface ValidityBreakdown {
  /** 记录总数。 */
  total: number;
  /** 真实有效数值。 */
  valid: number;
  /** 未达成前提（知道原因，不是缺失）。 */
  notCleared: number;
  /** 数据缺失。 */
  missing: number;
  /** 字段不适用。 */
  notApplicable: number;
}

export function validityBreakdown(records: readonly TrialRecord[], key: MetricKey): ValidityBreakdown {
  const b: ValidityBreakdown = { total: records.length, valid: 0, notCleared: 0, missing: 0, notApplicable: 0 };
  for (const r of records) {
    switch (metricOf(r, key).kind) {
      case 'valid':
        b.valid++;
        break;
      case 'not-cleared':
        b.notCleared++;
        break;
      case 'missing':
        b.missing++;
        break;
      case 'not-applicable':
        b.notApplicable++;
        break;
    }
  }
  return b;
}

/** 把有效性分布写成一句中文解释。 */
export function describeValidity(b: ValidityBreakdown, key: MetricKey): string {
  const def = metricDef(key);
  if (b.total === 0) return '没有记录。';
  const parts: string[] = [`共 ${b.total} 局，其中 ${b.valid} 局有有效的${def.label}`];
  if (b.notCleared > 0) parts.push(`${b.notCleared} 局没有达成前提（不是 0 秒，不参与计算）`);
  if (b.notApplicable > 0) parts.push(`${b.notApplicable} 局不适用这个指标`);
  if (b.missing > 0) parts.push(`${b.missing} 局数据缺失`);
  return parts.join('，') + '。';
}

/* ───────────────────────── 场景目标与成功率 ───────────────────────── */

/**
 * 某一种场景目标下的结果。
 *
 * 关键点：成功率的分母只包含「目标就是这种类型」的记录。
 * Boss 场景的对局不进清场成功率的分母，生存场景同理。
 */
export interface GoalOutcome {
  goal: SceneGoal;
  /** 这个目标的总局数（分母）。 */
  n: number;
  /** 达成目标的局数。 */
  successN: number;
  /** 成功率。n 为 0 时是 NaN。 */
  successRate: number;
  /** 阵亡局数。 */
  deathN: number;
  deathRate: number;
  /** 超时局数。 */
  timeoutN: number;
  timeoutRate: number;
  /** 结局未知（INK TRIAL 失败时无法区分）的局数。 */
  unknownEndN: number;
  /** 达成目标的对局的用时（秒）。 */
  successTimes: number[];
}

export function goalOutcome(records: readonly TrialRecord[], goal: SceneGoal): GoalOutcome {
  const rows = records.filter((r) => sceneGoalOf(r) === goal);
  const successEnd = GOAL_SUCCESS_END[goal];
  let successN = 0;
  let deathN = 0;
  let timeoutN = 0;
  let unknownEndN = 0;
  const successTimes: number[] = [];

  for (const r of rows) {
    const end = fightEndOf(r);
    if (end === undefined) {
      unknownEndN++;
      continue;
    }
    if (end === 'death') deathN++;
    if (end === 'timeout') timeoutN++;
    if (end === successEnd) {
      successN++;
      // 达成目标时的用时：清场取清场时间，其余取战斗时长
      const t = goal === 'clear' && r.clear > 0 ? r.clear : r.seconds;
      if (t > 0) successTimes.push(t);
    }
  }

  const n = rows.length;
  const rate = (c: number) => (n === 0 ? NaN : c / n);

  return {
    goal,
    n,
    successN,
    successRate: rate(successN),
    deathN,
    deathRate: rate(deathN),
    timeoutN,
    timeoutRate: rate(timeoutN),
    unknownEndN,
    successTimes,
  };
}

/** 三种场景目标的结果汇总。 */
export interface GoalSummary {
  clear: GoalOutcome;
  boss: GoalOutcome;
  survive: GoalOutcome;
  /** 玩家死亡率（跨全部记录）。 */
  deathRate: number;
  /** 超时失败率（跨全部记录）。 */
  timeoutRate: number;
  /** 结局未知的记录数。 */
  unknownEndN: number;
  total: number;
}

export function goalSummary(records: readonly TrialRecord[]): GoalSummary {
  const clear = goalOutcome(records, 'clear');
  const boss = goalOutcome(records, 'boss');
  const survive = goalOutcome(records, 'survive');
  const total = records.length;
  let deaths = 0;
  let timeouts = 0;
  let unknown = 0;
  for (const r of records) {
    const end = fightEndOf(r);
    if (end === undefined) unknown++;
    else if (end === 'death') deaths++;
    else if (end === 'timeout') timeouts++;
  }
  return {
    clear,
    boss,
    survive,
    deathRate: total === 0 ? NaN : deaths / total,
    timeoutRate: total === 0 ? NaN : timeouts / total,
    unknownEndN: unknown,
    total,
  };
}

/**
 * 判断一组记录是否「可以安全地混在一起排名」。
 *
 * 不同目标的对局用时没有可比性：
 * 清场时间是「多快打完」，生存场景是「撑了多久」，Boss 是「击杀用时」。
 * 混在一起排名会给出没有意义的结论。
 */
export function isComparableForTimeRanking(records: readonly TrialRecord[]): boolean {
  const goals = new Set(records.map(sceneGoalOf));
  return goals.size <= 1;
}
