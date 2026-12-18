/**
 * 构筑分析。
 *
 * 所有数值都是理论估算，计算方式与假设全部公开。
 * 未经真实游戏模拟的内容一律标记为「理论估算」。
 */

import type {
  ActionSlot,
  Build,
  ComboDefinition,
  School,
  Technique,
} from '../types/domain';
import { ACTION_SLOTS, SLOT_NAME } from '../types/domain';
import { LIGHT_COMBO } from '../data/gameBaseline';

export interface BuildAnalysis {
  buildId: string;
  /** 各槽位装配。 */
  slotLoadout: Record<ActionSlot, Technique[]>;
  /** 未知剑诀 ID。 */
  unknown: string[];
  /** 门派覆盖。 */
  schools: School[];
  /** 已激活的组合技。 */
  activeCombos: ComboDefinition[];
  /** 未满足的组合条件。 */
  unmetCombo: { techniqueId: string; techniqueName: string; missing: string[] }[];
  /** 冲突。 */
  conflicts: { a: string; b: string }[];
  /** 触发依赖图边。 */
  edges: { from: string; to: string; reason: string }[];
  /** 标签覆盖。 */
  tags: string[];
  /** 能力评分（理论估算）。 */
  capability: {
    control: number;
    survival: number;
    burst: number;
    clear: number;
    sustained: number;
    mobility: number;
  };
  /** 技能覆盖范围（像素）。 */
  coverage: { slot: ActionSlot; label: string; range: number; note: string }[];
  /** 主要伤害来源（理论估算）。 */
  damageSources: { techniqueId: string; name: string; slot: ActionSlot; estimatedShare: number; note: string }[];
  /** 潜在问题。 */
  problems: { severity: 'error' | 'warning' | 'info'; message: string }[];
  /** 理论估算的 DPS（带明确假设）。 */
  theoreticalDps: {
    value: number;
    isTheoretical: true;
    assumptions: string[];
  };
}

/** 普攻四段平均间隔（秒），来自已实现数值。 */
const LIGHT_CYCLE = LIGHT_COMBO.reduce((s, c) => s + c.cooldown, 0);
const LIGHT_AVG_DAMAGE = LIGHT_COMBO.reduce((s, c) => s + c.damage, 0) / LIGHT_COMBO.length;
const LIGHT_AVG_INTERVAL = LIGHT_CYCLE / LIGHT_COMBO.length;

/** 能力评分权重：按 archetype 映射到六项能力。 */
const ARCHETYPE_CAPABILITY: Record<
  Technique['archetype'],
  Partial<Record<keyof BuildAnalysis['capability'], number>>
> = {
  echo: { burst: 0.6, clear: 0.4 },
  chase: { clear: 0.5, mobility: 0.3 },
  chain: { clear: 0.8, sustained: 0.2 },
  charge: { burst: 0.9, sustained: 0.1 },
  burn: { sustained: 0.8, clear: 0.2 },
  spread: { clear: 0.7, sustained: 0.3 },
  zone: { control: 0.6, clear: 0.4 },
  sustain: { survival: 1.0 },
  control: { control: 0.9, survival: 0.2 },
  buff: { burst: 0.3, sustained: 0.4, survival: 0.3 },
  summon: { clear: 0.5, sustained: 0.5 },
  convert: { burst: 0.4, clear: 0.4, control: 0.2 },
};

/** 槽位基础冷却（秒），来自已实现数值。 */
const SLOT_COOLDOWN: Record<ActionSlot, number> = {
  light: LIGHT_AVG_INTERVAL,
  heavy: 2.2,
  dash: 0.92,
  flying: 2.9,
  ult: 20, // 绝技依赖剑意积累，这里用一个保守的等效间隔
};

/** 槽位基础伤害（来自已实现数值）。 */
const SLOT_BASE_DAMAGE: Record<ActionSlot, number> = {
  light: LIGHT_AVG_DAMAGE,
  heavy: 72,
  dash: 44,
  flying: 36 * 5,
  ult: 0,
};

export function analyzeBuild(
  build: Build,
  techniques: readonly Technique[],
  combos: readonly ComboDefinition[],
): BuildAnalysis {
  const byId = new Map(techniques.map((t) => [t.id, t]));
  const slotLoadout = {} as Record<ActionSlot, Technique[]>;
  const unknown: string[] = [];

  for (const slot of ACTION_SLOTS) {
    const list: Technique[] = [];
    for (const id of build.slots[slot] ?? []) {
      const t = byId.get(id);
      if (t) list.push(t);
      else unknown.push(id);
    }
    slotLoadout[slot] = list;
  }

  const all = ACTION_SLOTS.flatMap((s) => slotLoadout[s]);
  const allIds = new Set(all.map((t) => t.id));
  const schools = Array.from(new Set(all.flatMap((t) => t.schools)));

  // 组合技
  const activeCombos = combos.filter((c) => {
    if (c.schools.length < 2) return false;
    const schoolOk = c.schools.every((s) => schools.includes(s));
    if (!schoolOk) return false;
    // 入口槽位：要求这些槽位里都出现了组合技涉及的门派
    if (c.requiredSlots.length === 0) return true;
    return c.requiredSlots.every((slot) => {
      const list = slotLoadout[slot];
      const present = new Set(list.flatMap((t) => t.schools));
      return c.schools.every((s) => present.has(s));
    });
  });

  // 未满足的组合条件
  const unmetCombo: BuildAnalysis['unmetCombo'] = [];
  for (const t of all) {
    const missing = t.comboRequires.filter((r) => !allIds.has(r));
    if (missing.length > 0) {
      unmetCombo.push({
        techniqueId: t.id,
        techniqueName: t.name,
        missing: missing.map((m) => byId.get(m)?.name ?? `${m}（不存在）`),
      });
    }
  }

  // 冲突
  const conflicts: BuildAnalysis['conflicts'] = [];
  for (const t of all) {
    for (const c of t.conflictsWith) {
      if (allIds.has(c)) {
        conflicts.push({ a: t.name, b: byId.get(c)?.name ?? c });
      }
    }
  }

  // 触发依赖边（仅构筑内部）
  const edges: BuildAnalysis['edges'] = [];
  for (const t of all) {
    for (const target of t.triggers) {
      if (!allIds.has(target)) continue;
      edges.push({
        from: t.id,
        to: target,
        reason: `${t.name} → ${byId.get(target)!.name}`,
      });
    }
  }

  const tags = Array.from(new Set(all.flatMap((t) => t.tags)));

  // 能力评分
  const capability: BuildAnalysis['capability'] = {
    control: 0,
    survival: 0,
    burst: 0,
    clear: 0,
    sustained: 0,
    mobility: 0,
  };
  for (const t of all) {
    const weights = ARCHETYPE_CAPABILITY[t.archetype];
    for (const [k, v] of Object.entries(weights)) {
      capability[k as keyof typeof capability] += (v ?? 0) * (1 + (t.level - 1) * 0.1);
    }
    if (t.slots.includes('dash')) capability.mobility += 0.5;
  }
  // 归一化到 0~10
  const maxCap = Math.max(1, ...Object.values(capability));
  for (const k of Object.keys(capability) as (keyof typeof capability)[]) {
    capability[k] = Math.round((capability[k] / maxCap) * 100) / 10;
  }

  // 覆盖范围
  const coverage: BuildAnalysis['coverage'] = [];
  for (const slot of ACTION_SLOTS) {
    const list = slotLoadout[slot];
    if (list.length === 0) continue;
    const ranges = list.map((t) => t.range).filter((r) => r > 0);
    const maxRange = ranges.length ? Math.max(...ranges) : 0;
    coverage.push({
      slot,
      label: SLOT_NAME[slot],
      range: maxRange,
      note:
        maxRange > 0
          ? `取该槽位装配剑诀的最大范围（${ranges.length} 张有范围值）`
          : '该槽位装配的剑诀没有填写范围',
    });
  }

  // 伤害来源（理论估算）
  const damageSources: BuildAnalysis['damageSources'] = [];
  const rawShares: { id: string; name: string; slot: ActionSlot; value: number; note: string }[] = [];
  for (const slot of ACTION_SLOTS) {
    for (const t of slotLoadout[slot]) {
      const base = SLOT_BASE_DAMAGE[slot];
      const perCast = t.baseDamage > 0 ? t.baseDamage : base * (t.damageMult > 0 ? t.damageMult : 1);
      const castsPerSecond = 1 / Math.max(0.05, SLOT_COOLDOWN[slot] + t.loopGuard.cooldown);
      const expectedTargets = Math.min(
        t.maxTargets > 0 ? t.maxTargets : 1,
        Math.max(1, t.attackCount) * Math.max(1, t.pierce + 1),
      );
      const value = perCast * castsPerSecond * expectedTargets * t.triggerChance;
      rawShares.push({
        id: t.id,
        name: t.name,
        slot,
        value,
        note: `单次 ${perCast.toFixed(1)} × 频率 ${castsPerSecond.toFixed(2)}/秒 × 目标 ${expectedTargets} × 概率 ${t.triggerChance}`,
      });
    }
  }
  const total = rawShares.reduce((s, r) => s + r.value, 0);
  for (const r of rawShares) {
    damageSources.push({
      techniqueId: r.id,
      name: r.name,
      slot: r.slot,
      estimatedShare: total > 0 ? r.value / total : 0,
      note: r.note,
    });
  }
  damageSources.sort((a, b) => b.estimatedShare - a.estimatedShare);

  // 理论 DPS
  const theoreticalValue = total;
  const assumptions = [
    '槽位基础伤害与冷却取自已实现数值：普攻四段平均 28.5 伤害 / 0.2475 秒间隔，重击 72 伤害 / 2.2 秒，闪避残影 44 伤害 / 0.92 秒，飞剑 5×36 伤害 / 2.9 秒。',
    '剑诀单次伤害 = baseDamage（若大于 0）或 槽位基础伤害 × damageMult。',
    '出招频率 = 1 /（槽位冷却 + 剑诀内置冷却）。',
    '期望命中目标数 = min(最大目标数, 攻击数量 ×（穿透 + 1)），未填写的字段按 1 计算。',
    '再乘以触发概率。不计入暴击、敌人抗性、溢出伤害和实际命中率。',
    '绝技没有槽位基础伤害，其估算值恒为 0。',
  ];

  // 问题
  const problems: BuildAnalysis['problems'] = [];
  for (const slot of ACTION_SLOTS) {
    if (slotLoadout[slot].length === 0 && slot !== 'ult') {
      problems.push({
        severity: 'info',
        message: `${SLOT_NAME[slot]}槽为空。当前游戏要求每槽至少保留一诀。`,
      });
    }
  }
  if (unknown.length > 0) {
    problems.push({
      severity: 'error',
      message: `装配了不存在的剑诀：${Array.from(new Set(unknown)).join('、')}。`,
    });
  }
  if (conflicts.length > 0) {
    problems.push({
      severity: 'error',
      message: `存在冲突：${conflicts.map((c) => `${c.a} × ${c.b}`).join('；')}。`,
    });
  }
  for (const u of unmetCombo) {
    problems.push({
      severity: 'info',
      message: `${u.techniqueName} 的组合条件未满足，缺少：${u.missing.join('、')}。`,
    });
  }
  if (schools.length === 1) {
    problems.push({
      severity: 'info',
      message: `只有单一门派（${schools[0]}），无法激活任何双派组合技。`,
    });
  }
  if (capability.survival < 1) {
    problems.push({
      severity: 'warning',
      message: '没有任何续航或控制类剑诀，生存能力理论评分最低。',
    });
  }
  if (damageSources.length > 0 && damageSources[0].estimatedShare > 0.6) {
    problems.push({
      severity: 'warning',
      message: `伤害高度集中在「${damageSources[0].name}」（理论占比 ${(damageSources[0].estimatedShare * 100).toFixed(0)}%），该剑诀被削弱时整套构筑会明显变弱。`,
    });
  }

  return {
    buildId: build.id,
    slotLoadout,
    unknown,
    schools,
    activeCombos,
    unmetCombo,
    conflicts,
    edges,
    tags,
    capability,
    coverage,
    damageSources,
    problems,
    theoreticalDps: {
      value: theoreticalValue,
      isTheoretical: true,
      assumptions,
    },
  };
}

/** 比较两套构筑。 */
export interface BuildComparison {
  a: BuildAnalysis;
  b: BuildAnalysis;
  capabilityDiff: Record<keyof BuildAnalysis['capability'], number>;
  sharedTechniques: string[];
  onlyA: string[];
  onlyB: string[];
  dpsDiff: number;
  dpsDiffNote: string;
}

export function compareBuilds(
  buildA: Build,
  buildB: Build,
  techniques: readonly Technique[],
  combos: readonly ComboDefinition[],
): BuildComparison {
  const a = analyzeBuild(buildA, techniques, combos);
  const b = analyzeBuild(buildB, techniques, combos);
  const idsA = new Set(ACTION_SLOTS.flatMap((s) => buildA.slots[s] ?? []));
  const idsB = new Set(ACTION_SLOTS.flatMap((s) => buildB.slots[s] ?? []));
  const byId = new Map(techniques.map((t) => [t.id, t.name]));

  const capabilityDiff = {} as BuildComparison['capabilityDiff'];
  for (const k of Object.keys(a.capability) as (keyof BuildAnalysis['capability'])[]) {
    capabilityDiff[k] = Math.round((a.capability[k] - b.capability[k]) * 10) / 10;
  }

  return {
    a,
    b,
    capabilityDiff,
    sharedTechniques: [...idsA].filter((x) => idsB.has(x)).map((x) => byId.get(x) ?? x),
    onlyA: [...idsA].filter((x) => !idsB.has(x)).map((x) => byId.get(x) ?? x),
    onlyB: [...idsB].filter((x) => !idsA.has(x)).map((x) => byId.get(x) ?? x),
    dpsDiff: a.theoreticalDps.value - b.theoreticalDps.value,
    dpsDiffNote:
      '两套构筑的理论 DPS 差值基于相同的假设，只用于粗略比较，不代表实机表现。',
  };
}

/** 随机生成一套合法构筑。 */
export function generateRandomBuild(
  techniques: readonly Technique[],
  options: { seed: number; maxPerSlot?: number; schools?: School[]; allowUlt?: boolean } = { seed: 1 },
): Build {
  const maxPerSlot = options.maxPerSlot ?? 2;
  const allowUlt = options.allowUlt ?? false;
  // 简单可复现随机数
  let a = options.seed >>> 0;
  const rand = () => {
    a = (a + 0x6d2b79f5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };

  const pool = techniques.filter((t) => {
    if (t.status === 'future') return false;
    if (options.schools && options.schools.length > 0) {
      return t.schools.some((s) => options.schools!.includes(s));
    }
    return true;
  });

  const byId = new Map(techniques.map((t) => [t.id, t] as const));
  const allPicked: string[] = [];

  /** 候选是否与已装配的任何剑诀冲突（双向检查）。 */
  const conflictsWithPicked = (candidate: Technique): boolean => {
    for (const pickedId of allPicked) {
      if (pickedId === candidate.id) return true; // 同一张剑诀不跨槽重复
      const picked = byId.get(pickedId);
      if (candidate.conflictsWith.includes(pickedId)) return true;
      if (picked?.conflictsWith.includes(candidate.id)) return true;
    }
    return false;
  };

  const slots = {} as Record<ActionSlot, string[]>;
  for (const slot of ACTION_SLOTS) {
    if (slot === 'ult' && !allowUlt) {
      slots[slot] = [];
      continue;
    }
    const candidates = pool.filter((t) => t.slots.includes(slot));
    if (candidates.length === 0) {
      slots[slot] = [];
      continue;
    }
    const picked: string[] = [];
    const want = 1 + Math.floor(rand() * maxPerSlot);
    for (let i = 0; i < want; i++) {
      const available = candidates.filter((c) => !conflictsWithPicked(c));
      if (available.length === 0) break;
      const choice = available[Math.floor(rand() * available.length)];
      picked.push(choice.id);
      allPicked.push(choice.id);
    }
    slots[slot] = picked;
  }

  return {
    id: `random-${options.seed}`,
    name: `随机构筑 #${options.seed}`,
    status: 'candidate',
    slots,
    tags: ['随机生成'],
    summary: '由随机生成器产生的合法构筑，尚未验证强度。',
    playstyle: '',
    keyActions: '',
    weaknesses: '',
    notes: `随机种子 ${options.seed}。可复现。`,
  };
}
