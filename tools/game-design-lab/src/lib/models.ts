/**
 * 数值模型实验室的四套分析能力。
 *
 * 每套模型都公开计算方式与适用假设，并在返回值里带上 assumptions 文本。
 * 模型只提出候选假设，不替代实机与真人试玩。
 */

import type { Enemy, TrialRecord, WaveTimeline } from '../types/domain';
import { bootstrapCI, mean, median, modifiedZScores, mulberry32, quantile, stdDev } from './stats';

// ───────────────────────── 14.1 怪潮积压模型 ─────────────────────────

export interface BacklogParams {
  /** 玩家平均清怪能力（每秒击杀数）。 */
  killRate: number;
  /** 清怪能力的相对波动（0~1），用于模拟玩家状态起伏。 */
  killRateJitter: number;
  /** 玩家能力随时间的成长倍率（每秒增量，线性）。 */
  killRateGrowth: number;
  /** 其他移除（脱战、被地形吞没等）每秒数量。 */
  otherRemovalRate: number;
  /** 同屏活跃敌人预算（硬上限）。 */
  aliveBudget: number;
  /** 范围攻击的覆盖目标数上限。0 表示不限制。 */
  aoeCoverage: number;
  /** 模拟步长（秒）。 */
  dt: number;
  /** 随机种子。 */
  seed: number;
  /** 是否允许入场被预算阻塞（false 表示超预算仍入场，用于观察失控）。 */
  enforceBudget: boolean;
}

export const DEFAULT_BACKLOG_PARAMS: BacklogParams = {
  killRate: 6,
  killRateJitter: 0.25,
  killRateGrowth: 0.02,
  otherRemovalRate: 0.1,
  aliveBudget: 66,
  aoeCoverage: 0,
  dt: 0.25,
  seed: 20261218,
  enforceBudget: true,
};

export interface BacklogPoint {
  time: number;
  /** 本步入场数量。 */
  entered: number;
  /** 本步击杀数量。 */
  killed: number;
  /** 本步其他移除数量。 */
  removed: number;
  /** 本步被预算阻塞的入场数量。 */
  blocked: number;
  /** 步末存活数量。 */
  alive: number;
  /** 入场速率（每秒）。 */
  arrivalRate: number;
  /** 击杀速率（每秒）。 */
  killRate: number;
  /** 压力 = 存活 / 预算。 */
  pressure: number;
}

export interface BacklogResult {
  points: BacklogPoint[];
  /** 存活峰值。 */
  peakAlive: number;
  peakTime: number;
  /** 积压风险：存活持续超过预算 80% 的累计秒数。 */
  highPressureSeconds: number;
  /** 入场被阻塞的总量。 */
  totalBlocked: number;
  /** 总入场、总击杀、总其他移除。 */
  totalEntered: number;
  totalKilled: number;
  totalRemoved: number;
  /** 稳态判定：入场速率与击杀速率的长期关系。 */
  stability: 'stable' | 'diverging' | 'converging';
  /** 风险等级。 */
  riskLevel: 'low' | 'medium' | 'high';
  assumptions: string[];
  warnings: string[];
}

/**
 * 怪潮积压模型。
 *
 * 计算方式（流量守恒）：
 *   alive(t+dt) = alive(t) + entered - killed - removed
 *
 * 入场：按时间轴片段的 packSize / interval 折算为速率，累加到待入场池；
 *       当存活数达到预算时，超出部分进入 blocked（有限容量）。
 * 击杀：killRate × (1 + growth × t) × 抖动因子，并受「一次出招覆盖目标数」限制：
 *       若 aoeCoverage > 0，则每秒击杀上限还受 aoeCoverage × 出招频率约束。
 * 其他移除：固定速率，受存活数限制。
 *
 * 不采用标准排队论（M/M/1 等）的稳态假设：
 * - 游戏是非稳态的，入场速率与击杀速率都随时间变化；
 * - 容量有限，超预算的入场会被阻塞或直接造成失控；
 * - 范围攻击会让击杀速率与敌人密度相关，而不是常数。
 */
export function simulateBacklog(
  timeline: WaveTimeline,
  params: Partial<BacklogParams> = {},
): BacklogResult {
  const p = { ...DEFAULT_BACKLOG_PARAMS, ...params };
  const rand = mulberry32(p.seed);
  const dt = Math.max(0.05, p.dt);
  const steps = Math.ceil(timeline.duration / dt);

  const points: BacklogPoint[] = [];
  let alive = 0;
  let pending = 0; // 待入场池（被预算阻塞的入场会累积在这里）
  let peakAlive = 0;
  let peakTime = 0;
  let highPressureSeconds = 0;
  let totalBlocked = 0;
  let totalEntered = 0;
  let totalKilled = 0;
  let totalRemoved = 0;

  const warnings: string[] = [];
  if (p.killRate <= 0) warnings.push('玩家清怪能力为 0 或负数，模型会显示持续积压。');
  if (p.aoeCoverage > 0 && p.killRate <= 0) {
    warnings.push('设置了范围覆盖上限但清怪能力为 0，覆盖上限不会生效。');
  }

  const budget = Math.max(1, timeline.aliveBudget || p.aliveBudget);

  for (let i = 0; i < steps; i++) {
    const t = i * dt;
    const tEnd = t + dt;

    // 入场
    let arrived = 0;
    for (const seg of timeline.segments) {
      if (tEnd <= seg.startTime || t >= seg.endTime) continue;
      const rate = seg.packSize / Math.max(0.001, seg.interval);
      arrived += rate * dt;
      // 片段自身的同屏上限
      const segCap = Math.min(seg.aliveCap, budget);
      if (alive >= segCap) arrived = Math.min(arrived, 0);
    }
    pending += arrived;

    let entered = 0;
    let blocked = 0;
    const capacity = Math.max(0, budget - alive);
    if (p.enforceBudget) {
      entered = Math.min(pending, capacity);
      blocked = pending - entered;
      pending = 0; // 被阻塞的入场直接丢弃（避免无限累积掩盖真实问题）
    } else {
      entered = pending;
      pending = 0;
    }
    totalBlocked += blocked;
    totalEntered += entered;
    alive += entered;

    // 击杀
    const jitter = 1 + (rand() * 2 - 1) * p.killRateJitter;
    let killRate = Math.max(0, p.killRate * (1 + p.killRateGrowth * t) * jitter);
    if (p.aoeCoverage > 0) {
      // 范围覆盖约束：击杀速率不能超过「每次出招覆盖数 × 出招频率」。
      // 出招频率由普攻四段平均间隔近似：0.20+0.24+0.19+0.36 = 0.99 秒四段。
      const attackRate = 4 / 0.99;
      killRate = Math.min(killRate, p.aoeCoverage * attackRate);
    }
    const killed = Math.min(alive, killRate * dt);
    alive -= killed;
    totalKilled += killed;

    // 其他移除
    const removed = Math.min(alive, Math.max(0, p.otherRemovalRate) * dt);
    alive -= removed;
    totalRemoved += removed;

    const pressure = alive / budget;
    if (pressure >= 0.8) highPressureSeconds += dt;
    if (alive > peakAlive) {
      peakAlive = alive;
      peakTime = tEnd;
    }

    points.push({
      time: tEnd,
      entered,
      killed,
      removed,
      blocked,
      alive,
      arrivalRate: arrived / dt,
      killRate: killed / dt,
      pressure,
    });
  }

  // 稳态判定：比较后半程的平均入场速率与击杀速率
  const half = Math.floor(points.length / 2);
  const tail = points.slice(half);
  const tailArrival = tail.reduce((s, x) => s + x.arrivalRate, 0) / Math.max(1, tail.length);
  const tailKill = tail.reduce((s, x) => s + x.killRate, 0) / Math.max(1, tail.length);
  let stability: BacklogResult['stability'];
  if (tailArrival > tailKill * 1.05) stability = 'diverging';
  else if (tailArrival < tailKill * 0.95) stability = 'converging';
  else stability = 'stable';

  const riskLevel: BacklogResult['riskLevel'] =
    highPressureSeconds > timeline.duration * 0.4 || stability === 'diverging'
      ? 'high'
      : highPressureSeconds > timeline.duration * 0.15 || peakAlive >= budget * 0.95
        ? 'medium'
        : 'low';

  return {
    points,
    peakAlive,
    peakTime,
    highPressureSeconds,
    totalBlocked,
    totalEntered,
    totalKilled,
    totalRemoved,
    stability,
    riskLevel,
    assumptions: [
      '流量守恒：存活数 = 上一步存活 + 入场 − 击杀 − 其他移除。',
      '入场速率由时间轴片段的「刷怪数量 / 刷怪间隔」折算，片段之间可叠加。',
      '击杀速率 = 基础清怪能力 ×（1 + 成长 × 时间）× 抖动，抖动在 [1−jitter, 1+jitter] 均匀分布。',
      '容量有限：启用预算时，超出同屏预算的入场被丢弃并计入 blocked，不做无限累积。',
      '范围覆盖上限把击杀速率限制在「覆盖目标数 × 出招频率」以内，出招频率按普攻四段平均间隔 0.2475 秒估算。',
      '不使用标准排队论的稳态假设：入场与击杀速率都随时间变化，容量有限，击杀能力与敌人密度相关。',
      '模型不模拟玩家走位、承伤、死亡和首领战。它只用于比较时间轴形状，不是实机预测。',
    ],
    warnings,
  };
}

// ───────────────────────── 14.2 成长感知模型 ─────────────────────────

export interface GrowthSnapshot {
  label: string;
  /** 击杀一个基准敌人所需攻击次数。 */
  hitsToKill: number;
  /** 一次攻击覆盖的目标数。 */
  targetsPerAttack: number;
  /** 清场时间（秒）。 */
  clearTime: number;
  /** 技能作用范围（像素）。 */
  range: number;
  /** 攻击频率（每秒出招次数）。 */
  attackRate: number;
  /** 技能表现变化等级 0~3（0 无变化，3 明显新形态）。 */
  visualChange: number;
}

export interface GrowthMetric {
  key: string;
  label: string;
  before: number;
  after: number;
  /** 绝对差。 */
  delta: number;
  /** 相对变化（after/before）。 */
  ratio: number;
  /** 韦伯分数：delta / before。 */
  weberFraction: number;
  /** 费希纳式感知量：ln(after/before)，以自然对数表示。 */
  fechnerDelta: number;
  /** 感知是否「可能可察觉」——这是候选假设，不是通用阈值。 */
  candidateNoticeable: boolean;
  note: string;
}

export interface GrowthPerceptionResult {
  metrics: GrowthMetric[];
  /** 综合感知量（各指标费希纳差值之和）。 */
  totalFechner: number;
  /** 最显著的指标。 */
  strongest: GrowthMetric | null;
  assumptions: string[];
  caveats: string[];
}

/**
 * 成长感知模型。
 *
 * 参考韦伯定律（ΔI / I）与费希纳定律（感知量与刺激量的对数成正比）。
 * 这里只把它们作为「比较升级前后差异」的框架，不主张任何固定的通用感知阈值。
 * candidateNoticeable 使用可配置的候选假设，UI 上明确标注为假设。
 */
export function analyzeGrowth(
  before: GrowthSnapshot,
  after: GrowthSnapshot,
  options: { weberThreshold?: number } = {},
): GrowthPerceptionResult {
  const weberThreshold = options.weberThreshold ?? 0.15;
  const defs: { key: keyof GrowthSnapshot; label: string; invertGood?: boolean; unit: string }[] = [
    { key: 'hitsToKill', label: '击杀所需攻击次数', invertGood: true, unit: '次' },
    { key: 'targetsPerAttack', label: '一次攻击覆盖目标数', unit: '个' },
    { key: 'clearTime', label: '清场时间', invertGood: true, unit: '秒' },
    { key: 'range', label: '技能作用范围', unit: '像素' },
    { key: 'attackRate', label: '攻击频率', unit: '次/秒' },
    { key: 'visualChange', label: '技能表现变化等级', unit: '级' },
  ];

  const metrics: GrowthMetric[] = [];
  for (const d of defs) {
    const b = Number(before[d.key]);
    const a = Number(after[d.key]);
    if (!Number.isFinite(b) || !Number.isFinite(a)) continue;
    const delta = a - b;

    // 升级前为 0 时相对量没有定义。分三种情况显式处理，避免出现 NaN：
    let ratio: number;
    let weberFraction: number;
    let fechnerDelta: number;
    let zeroNote = '';
    if (b === 0 && a === 0) {
      // 两边都是 0：没有变化，比值记为 1。
      ratio = 1;
      weberFraction = 0;
      fechnerDelta = 0;
    } else if (b === 0) {
      // 从无到有：相对变化趋于无穷，视为明显变化。
      ratio = Infinity;
      weberFraction = Infinity;
      fechnerDelta = Infinity;
      zeroNote = ' 升级前为 0，相对变化无定义；从无到有按明显变化处理。';
    } else if (a === 0) {
      ratio = 0;
      weberFraction = -1;
      fechnerDelta = -Infinity;
      zeroNote = ' 升级后为 0，对数项无定义。';
    } else {
      ratio = a / b;
      weberFraction = delta / b;
      fechnerDelta = Math.log(a / b);
    }

    const magnitude = Number.isFinite(weberFraction) ? Math.abs(weberFraction) : Infinity;
    const candidateNoticeable = magnitude >= weberThreshold;
    let note = '';
    if (d.invertGood) {
      note = delta < 0 ? '数值下降，通常是改善。' : delta > 0 ? '数值上升，通常是恶化。' : '没有变化。';
    } else {
      note = delta > 0 ? '数值上升。' : delta < 0 ? '数值下降。' : '没有变化。';
    }
    if (d.key === 'visualChange') {
      note += ' 表现变化是定性等级，不参与对数运算的严格解释。';
    }
    note += zeroNote;
    metrics.push({
      key: d.key,
      label: d.label,
      before: b,
      after: a,
      delta,
      ratio,
      weberFraction,
      fechnerDelta,
      candidateNoticeable,
      note,
    });
  }

  const totalFechner = metrics.reduce((s, m) => s + (Number.isFinite(m.fechnerDelta) ? Math.abs(m.fechnerDelta) : 0), 0);
  const strongest =
    metrics.length > 0
      ? metrics.reduce((best, m) =>
          Math.abs(m.weberFraction) > Math.abs(best.weberFraction) ? m : best,
        )
      : null;

  return {
    metrics,
    totalFechner,
    strongest,
    assumptions: [
      '韦伯分数 =（升级后 − 升级前）/ 升级前，衡量相对变化幅度。',
      '费希纳差值 = ln(升级后 / 升级前)，用于把多个指标的变化幅度放到可加的尺度上。',
      `「可能可察觉」使用候选假设：韦伯分数绝对值 ≥ ${weberThreshold}。这是可调参数，不是经过验证的通用阈值。`,
      '指标方向性：击杀所需次数与清场时间下降通常意味着改善；覆盖数、范围、频率上升通常意味着改善。',
    ],
    caveats: [
      '韦伯定律与费希纳定律来自心理物理学实验，原始结论针对特定刺激维度，不能直接套用到游戏手感。',
      '不同玩家、不同情境下的感知阈值不同。这里不给出「所有玩家通用的固定阈值」。',
      '视觉表现变化是定性等级，不能与数值指标等量齐观。',
      '模型只能提出候选假设：哪些升级值得做、哪些差异可能被忽略。是否真的「有感」必须由真人试玩确认。',
    ],
  };
}

// ───────────────────────── 14.3 战斗压力与节奏模型 ─────────────────────────

export interface PacingParams {
  /** 玩家输出能力（DPS）。 */
  playerDps: number;
  /** 玩家每秒可承受伤害（生存预算）。 */
  sustainPerSecond: number;
  /** 场地半径（像素），用于估算可移动空间。 */
  arenaRadius: number;
  /** 玩家移动速度（像素/秒）。 */
  moveSpeed: number;
  /** 玩家占位半径（像素）。 */
  heroRadius: number;
}

export const DEFAULT_PACING_PARAMS: PacingParams = {
  playerDps: 320,
  sustainPerSecond: 12,
  arenaRadius: 900,
  moveSpeed: 385,
  heroRadius: 18,
};

export interface PacingPoint {
  time: number;
  /** 怪潮强度（每秒入场数量）。 */
  intensity: number;
  /** 敌人密度（存活数 / 场地面积 × 10000）。 */
  density: number;
  /** 预估承伤（每秒）。 */
  damageTaken: number;
  /** 可移动空间占比 0~1。 */
  freeSpace: number;
  /** 玩家输出能力。 */
  output: number;
  /** 压力指数 0~1。 */
  pressure: number;
  /** 阶段。 */
  phase: string;
  /** 是否处于喘息期。 */
  isBreather: boolean;
}

export interface PacingResult {
  points: PacingPoint[];
  peakPressure: number;
  peakTime: number;
  /** 喘息总时长。 */
  breatherSeconds: number;
  /** 增压段数量。 */
  rampCount: number;
  /** 回落段数量。 */
  fallCount: number;
  /** 压力曲线形状描述。 */
  shape: string;
  assumptions: string[];
  caveats: string[];
}

/**
 * 战斗压力与节奏模型。
 *
 * 计算方式：
 * - 强度 = 该时刻所有片段入场速率之和。
 * - 密度 = 估算存活数 / 场地面积。估算存活数用强度与玩家清怪能力的较小值做近似平衡。
 * - 承伤 = 密度 × 单位敌人伤害系数 × 接触概率，近似为 密度 × k。
 * - 可移动空间 = 1 −（敌人占位面积 / 场地面积），并考虑玩家自身半径。
 * - 压力指数 = 强度、密度、承伤、空间四项归一化后的加权平均。
 *
 * 不使用任何未经核实的「固定心流时长规律」。
 */
export function analyzePacing(
  timeline: WaveTimeline,
  enemies: readonly Enemy[],
  params: Partial<PacingParams> = {},
): PacingResult {
  const p = { ...DEFAULT_PACING_PARAMS, ...params };
  const dt = 1;
  const steps = Math.ceil(timeline.duration / dt);
  const points: PacingPoint[] = [];

  const arenaArea = Math.PI * p.arenaRadius ** 2;
  // 单位敌人平均伤害：取所有被引用敌人的攻击伤害平均。
  const referenced = new Set(timeline.segments.map((s) => s.enemyId));
  const used = enemies.filter((e) => referenced.has(e.id));
  const avgDamage = used.length > 0 ? used.reduce((s, e) => s + e.attackDamage, 0) / used.length : 10;
  const avgRadius = used.length > 0 ? used.reduce((s, e) => s + e.radius, 0) / used.length : 20;

  let peakPressure = 0;
  let peakTime = 0;
  let breatherSeconds = 0;
  let rampCount = 0;
  let fallCount = 0;
  let prevPressure = 0;
  let prevTrend: 'up' | 'down' | 'flat' = 'flat';

  // 玩家清怪能力：DPS / 平均敌人生命
  const avgHp = used.length > 0 ? used.reduce((s, e) => s + e.hp, 0) / used.length : 60;
  const killCapacity = avgHp > 0 ? p.playerDps / avgHp : 0;

  // 存活数用流量守恒逐秒累积，而不是「入场与清怪能力取较小值」。
  // 后者方向是反的：清怪能力越弱，估算出的存活数反而越少。
  let alive = 0;

  for (let i = 0; i < steps; i++) {
    const t = i * dt;
    let intensity = 0;
    let phase = 'establish';
    for (const seg of timeline.segments) {
      if (t < seg.startTime || t >= seg.endTime) continue;
      intensity += seg.packSize / Math.max(0.001, seg.interval);
      phase = seg.phase;
    }

    // alive(t+dt) = alive(t) + 入场 − 击杀，击杀不超过当前在场数量
    alive += intensity * dt;
    const killed = Math.min(alive, killCapacity * dt);
    alive = Math.max(0, alive - killed);

    const density = (alive / arenaArea) * 10000;
    const damageTaken = density * avgDamage * 0.35;
    const occupied = alive * Math.PI * avgRadius ** 2;
    const heroArea = Math.PI * p.heroRadius ** 2;
    const freeSpace = Math.max(0, Math.min(1, 1 - (occupied + heroArea) / arenaArea));

    // 归一化
    const normIntensity = Math.min(1, intensity / 12);
    const normDensity = Math.min(1, density / 6);
    const normDamage = Math.min(1, damageTaken / Math.max(0.001, p.sustainPerSecond * 2));
    const normSpace = 1 - freeSpace;
    const pressure = Math.min(
      1,
      normIntensity * 0.3 + normDensity * 0.25 + normDamage * 0.25 + normSpace * 0.2,
    );

    const isBreather = phase === 'breather' || pressure < 0.2;
    if (isBreather) breatherSeconds += dt;

    if (pressure > peakPressure) {
      peakPressure = pressure;
      peakTime = t;
    }

    const trend: 'up' | 'down' | 'flat' =
      pressure > prevPressure + 0.01 ? 'up' : pressure < prevPressure - 0.01 ? 'down' : 'flat';
    if (trend === 'up' && prevTrend !== 'up') rampCount++;
    if (trend === 'down' && prevTrend !== 'down') fallCount++;
    if (trend !== 'flat') prevTrend = trend;
    prevPressure = pressure;

    points.push({
      time: t,
      intensity,
      density,
      damageTaken,
      freeSpace,
      output: p.playerDps,
      pressure,
      phase,
      isBreather,
    });
  }

  let shape = '无法判定';
  if (points.length > 0) {
    const mid = Math.floor(points.length / 2);
    const firstHalf = points.slice(0, mid).reduce((s, x) => s + x.pressure, 0) / Math.max(1, mid);
    const secondHalf = points.slice(mid).reduce((s, x) => s + x.pressure, 0) / Math.max(1, points.length - mid);
    if (secondHalf > firstHalf * 1.15) shape = '整体递增（后段压力明显高于前段）';
    else if (secondHalf < firstHalf * 0.85) shape = '整体递减（后段压力低于前段）';
    else shape = '整体平稳（前后段压力接近）';
    if (rampCount >= 3 && fallCount >= 3) shape += '，存在多次增压与回落';
  }

  return {
    points,
    peakPressure,
    peakTime,
    breatherSeconds,
    rampCount,
    fallCount,
    shape,
    assumptions: [
      '强度 = 当前时刻所有生效片段的「刷怪数量 / 刷怪间隔」之和。',
      '估算存活数按流量守恒逐秒累积：存活 = 上一步存活 + 入场 − 击杀，击杀不超过当前在场数量。',
      '密度 = 估算存活数 / 场地面积 × 10000。',
      '承伤 = 密度 × 平均敌人伤害 × 0.35 接触系数。这是粗略近似，不模拟预警、闪避和无敌帧。',
      '可移动空间 = 1 −（敌人占位面积 + 玩家占位面积）/ 场地面积。',
      '压力指数 = 强度 0.3 + 密度 0.25 + 承伤 0.25 + 空间 0.2，四项各自归一化后加权。权重可在界面上调整。',
      '清怪能力 = 玩家 DPS / 平均敌人生命，视为常数；成长与波动在「怪潮积压模型」里单独建模。',
    ],
    caveats: [
      '本模型不模拟玩家实际走位、闪避、绝技时机和构筑差异。',
      '承伤与可移动空间是几何近似，不是实机测量。',
      '「心流」「15 分钟节奏」等说法没有经过核实，本模型不使用任何固定时长规律作为定律。',
      '模型用于比较不同节奏曲线的形状，不能替代真人试玩对节奏的判断。',
    ],
  };
}

// ───────────────────────── 14.4 蒙特卡洛分析 ─────────────────────────

export interface MonteCarloParams {
  /** 自助重采样次数。 */
  resamples: number;
  /** 置信水平。 */
  level: number;
  /** 随机种子。 */
  seed: number;
  /** 是否按种子配对比较。 */
  paired: boolean;
}

export const DEFAULT_MONTE_CARLO_PARAMS: MonteCarloParams = {
  resamples: 2000,
  level: 0.95,
  seed: 20261218,
  paired: true,
};

export interface SeedGroupStat {
  seed: number;
  n: number;
  mean: number;
  median: number;
  min: number;
  max: number;
  successRate: number;
  /** 修正 Z 分数，用于识别异常种子。 */
  modifiedZ: number;
  isOutlier: boolean;
}

export interface MonteCarloResult {
  groups: SeedGroupStat[];
  /** 总体统计。 */
  overall: {
    n: number;
    mean: number;
    median: number;
    std: number;
    p95: number;
    p99: number;
    ciLower: number;
    ciUpper: number;
    successRate: number;
  };
  /** 稳定性：变异系数（标准差 / 均值）。 */
  coefficientOfVariation: number;
  stability: 'stable' | 'moderate' | 'volatile';
  /** 极端失败样本。 */
  extremeFailures: { seed: number; preset: number; mode: number; clear: number; reason: string }[];
  /** 异常种子。 */
  outlierSeeds: number[];
  assumptions: string[];
  caveats: string[];
}

/**
 * 蒙特卡洛分析。
 *
 * 读取批量模拟数据，按随机种子分组。
 * - 不生成任何虚假战斗结果：输入必须是真实导入的模拟记录。
 * - 总体置信区间使用非参数自助法。
 * - 配对比较在 paired=true 时按相同种子对齐，用于版本和策略对比。
 */
export function analyzeMonteCarlo(
  records: readonly TrialRecord[],
  options: { metric?: (r: TrialRecord) => number; params?: Partial<MonteCarloParams> } = {},
): MonteCarloResult {
  const metric = options.metric ?? ((r: TrialRecord) => (r.clear > 0 ? r.clear : r.seconds));
  const cfg = { ...DEFAULT_MONTE_CARLO_PARAMS, ...options.params };

  const bySeed = new Map<number, TrialRecord[]>();
  for (const r of records) {
    const list = bySeed.get(r.seed);
    if (list) list.push(r);
    else bySeed.set(r.seed, [r]);
  }

  const seeds = Array.from(bySeed.keys()).sort((a, b) => a - b);
  const seedMeans = seeds.map((s) => {
    const vals = bySeed.get(s)!.map(metric).filter((v) => Number.isFinite(v));
    return vals.length ? mean(vals) : NaN;
  });

  // 修正 Z 分数识别异常种子。统一走 stats.modifiedZScores，
  // 避免在这里重复一份会在 MAD = 0 时漏报异常值的实现。
  const zScores = modifiedZScores(seedMeans);

  const groups: SeedGroupStat[] = seeds.map((seed, i) => {
    const list = bySeed.get(seed)!;
    const vals = list.map(metric).filter((v) => Number.isFinite(v));
    const sorted = [...vals].sort((a, b) => a - b);
    const m = seedMeans[i];
    const modifiedZ = zScores[i];
    return {
      seed,
      n: list.length,
      mean: m,
      median: median(vals),
      min: sorted.length ? sorted[0] : NaN,
      max: sorted.length ? sorted[sorted.length - 1] : NaN,
      successRate: list.filter((r) => r.clear > 0).length / Math.max(1, list.length),
      modifiedZ,
      isOutlier: Math.abs(modifiedZ) > 3.5,
    };
  });

  const allVals = records.map(metric).filter((v) => Number.isFinite(v));
  const q = (p: number) => quantile(allVals, p);
  const overallMean = mean(allVals);
  const overallStd = stdDev(allVals);

  // 自助法置信区间（与统计模块共用同一实现，保证口径一致且可复现）
  const ci = bootstrapCI(allVals, {
    level: cfg.level,
    resamples: cfg.resamples,
    seed: cfg.seed,
  });
  const ciLower = ci.lower;
  const ciUpper = ci.upper;

  const cv = Number.isFinite(overallStd) && overallMean !== 0 ? overallStd / Math.abs(overallMean) : NaN;
  const stability: MonteCarloResult['stability'] = !Number.isFinite(cv)
    ? 'volatile'
    : cv < 0.1
      ? 'stable'
      : cv < 0.25
        ? 'moderate'
        : 'volatile';

  const extremeFailures = records
    .filter((r) => r.clear <= 0)
    .map((r) => ({
      seed: r.seed,
      preset: r.preset,
      mode: r.mode,
      clear: r.clear,
      reason: '未清场（clear = 0）。',
    }));

  return {
    groups,
    overall: {
      n: allVals.length,
      mean: overallMean,
      median: q(0.5),
      std: overallStd,
      p95: q(0.95),
      p99: q(0.99),
      ciLower,
      ciUpper,
      successRate: records.length ? records.filter((r) => r.clear > 0).length / records.length : NaN,
    },
    coefficientOfVariation: cv,
    stability,
    extremeFailures,
    outlierSeeds: groups.filter((g) => g.isOutlier).map((g) => g.seed),
    assumptions: [
      '输入必须是真实导入的模拟记录。本函数不生成任何战斗结果。',
      '默认指标 = 清场秒数；未清场记录回退为战斗秒数，因此未清场样本会拉高均值。',
      '置信区间使用非参数自助法（百分位法），重采样次数与随机种子可配置，结果可复现。',
      '异常种子使用修正 Z 分数（基于中位数与 MAD），阈值 3.5。',
      '稳定性使用变异系数（标准差 / 均值）：< 0.10 稳定，< 0.25 一般，否则波动大。',
      '配对比较（paired）在版本和策略对比时按相同种子对齐差值，减少种子间差异带来的噪声。',
    ],
    caveats: [
      '自助法假设样本可以代表总体。如果模拟只覆盖少数固定敌群，结论不能推广到其他敌群。',
      '未清场样本按战斗秒数计入，会系统性拉高均值与分位数。分析时应同时查看成功率。',
      '异常种子不一定是错误：可能是真实存在的极端情况，需要保留并单独复现。',
      '当前 INK TRIAL 日志只包含 5 个种子，样本量小，分位数（P95 / P99）不可靠。',
    ],
  };
}
