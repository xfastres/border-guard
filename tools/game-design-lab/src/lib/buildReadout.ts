/**
 * 构筑的自然语言解读。
 *
 * 任务要求：「核心打法」「已激活」「当前优势」「当前弱点」必须由实际配置推导，
 * 不能根据构筑名称编造。
 *
 * 这里的每一句话都来自 BuildAnalysis 的结构化结果：
 *   - 核心打法：按槽位顺序描述每张剑诀的作用动作与机制。
 *   - 已激活：真正满足条件的组合技与联动边。
 *   - 优势 / 弱点：由能力评分、覆盖范围、伤害来源和问题列表推导。
 */

import type { ActionSlot, School, Technique } from '../types/domain';
import { ACTION_SLOTS, ARCHETYPE_NAME, SLOT_NAME, SCHOOL_NAME } from '../types/domain';
import type { BuildAnalysis } from './buildAnalysis';

export interface BuildReadout {
  /** 一句话核心打法。 */
  corePlaystyle: string;
  /** 逐条的打法步骤。 */
  steps: string[];
  /** 已激活的联动。 */
  activated: { label: string; kind: 'combo' | 'link' }[];
  /** 当前优势。 */
  strengths: string[];
  /** 当前弱点。 */
  weaknesses: string[];
  /** 还缺少什么才能激活的组合技。 */
  missing: { comboName: string; have: string[]; need: string[] }[];
  /** 是否有严重问题。 */
  hasErrors: boolean;
}

/** 机制类型对应的打法短语。 */
const ARCHETYPE_PHRASE: Record<string, string> = {
  echo: '留下残影再次攻击',
  chase: '沿原路返回追击',
  chain: '在敌人之间传导',
  charge: '积蓄后引爆',
  burn: '点燃持续伤害',
  spread: '向周围蔓延',
  zone: '留下持续区域',
  sustain: '恢复生命',
  control: '控制敌人行动',
  buff: '提供增益',
  summon: '召唤协攻单位',
  convert: '转化效果',
};

/** 能力维度的中文名与方向。 */
const CAPABILITY_LABEL: Record<keyof BuildAnalysis['capability'], { label: string; good: string; bad: string }> = {
  clear: { label: '清怪效率', good: '密集怪群清理', bad: '清理大量杂兵偏慢' },
  burst: { label: '爆发', good: '短时间内打出高伤害', bad: '爆发不足' },
  sustained: { label: '持续输出', good: '长时间保持输出', bad: '持续输出可能不足' },
  control: { label: '控制', good: '能限制敌人行动', bad: '缺少控制手段' },
  survival: { label: '生存', good: '有一定自保能力', bad: '生存能力偏弱' },
  mobility: { label: '机动', good: '移动与闪避灵活', bad: '机动性不足' },
};

export function readBuild(
  analysis: BuildAnalysis,
  allTechniques: readonly Technique[] = [],
): BuildReadout {
  const steps: string[] = [];
  const activated: BuildReadout['activated'] = [];
  const strengths: string[] = [];
  const weaknesses: string[] = [];

  /* ── 核心打法：按动作顺序描述 ── */
  const slotOrder: ActionSlot[] = ['light', 'heavy', 'dash', 'flying', 'ult'];
  const clauses: string[] = [];

  for (const slot of slotOrder) {
    const list = analysis.slotLoadout[slot] ?? [];
    if (list.length === 0) continue;
    const parts = list.map((t) => ARCHETYPE_PHRASE[t.archetype] ?? ARCHETYPE_NAME[t.archetype]);
    const unique = Array.from(new Set(parts));
    const text = `${SLOT_NAME[slot]}${unique.join('、')}`;
    clauses.push(text);
    steps.push(`${SLOT_NAME[slot]}：${list.map((t) => `${t.name}（${ARCHETYPE_NAME[t.archetype]}）`).join('、')}`);
  }

  const corePlaystyle =
    clauses.length > 0
      ? `${clauses.join('，')}。`
      : '这套构筑还没有装配任何剑诀。';

  /* ── 已激活：组合技与联动 ── */
  for (const c of analysis.activeCombos) {
    activated.push({ label: c.name, kind: 'combo' });
  }
  // 联动边：把 ID 换成剑诀名称，并且跳过自己触发自己的边。
  const nameOf = (id: string): string =>
    allTechniques.find((t) => t.id === id)?.name ?? id;
  const seenEdges = new Set<string>();
  for (const e of analysis.edges) {
    if (seenEdges.size >= 6) break;
    if (e.from === e.to) continue;
    const key = `${e.from}->${e.to}`;
    if (seenEdges.has(key)) continue;
    seenEdges.add(key);
    activated.push({ label: `${nameOf(e.from)} → ${nameOf(e.to)}`, kind: 'link' });
  }

  /* ── 优势与弱点：由能力评分推导 ── */
  const caps = Object.entries(analysis.capability) as [keyof BuildAnalysis['capability'], number][];
  const finite = caps.filter(([, v]) => Number.isFinite(v));
  if (finite.length > 0) {
    const max = Math.max(...finite.map(([, v]) => v));
    const min = Math.min(...finite.map(([, v]) => v));
    for (const [k, v] of finite) {
      // 只有明显高于或低于其他维度时才说，避免每项都评价一遍
      if (v >= max - 1e-6 && max > 0) strengths.push(CAPABILITY_LABEL[k].good);
      if (v <= min + 1e-6 && max - min > 1e-6) weaknesses.push(CAPABILITY_LABEL[k].bad);
    }
  }

  /* ── 由伤害来源补充说明 ── */
  const top = [...analysis.damageSources].sort((a, b) => b.estimatedShare - a.estimatedShare)[0];
  if (top && top.estimatedShare > 0.6) {
    weaknesses.push(`伤害过度依赖「${top.name}」（理论占比 ${Math.round(top.estimatedShare * 100)}%），这张剑诀被限制时整体输出会明显下降`);
  }

  /* ── 由问题列表补充 ── */
  for (const p of analysis.problems) {
    if (p.severity === 'error') weaknesses.push(p.message);
  }

  /* ── 覆盖范围 ── */
  const maxRange = Math.max(0, ...analysis.coverage.map((c) => c.range));
  if (maxRange > 0 && maxRange < 160) {
    weaknesses.push(`所有技能的范围都不超过 ${maxRange} 像素，远程敌群可能难以应对`);
  }

  /* ── 未激活的组合技 ── */
  const missing = analysis.unmetCombo.map((u) => ({
    comboName: u.techniqueName,
    have: [] as string[],
    need: u.missing,
  }));

  if (strengths.length === 0) strengths.push('没有明显强于其他构筑的方面');
  if (weaknesses.length === 0) weaknesses.push('没有发现明显弱点');

  return {
    corePlaystyle,
    steps,
    activated,
    strengths,
    weaknesses,
    missing,
    hasErrors: analysis.problems.some((p) => p.severity === 'error'),
  };
}

/** 门派战斗特点（由实际剑诀推导，不是固定文案）。 */
export function schoolTraits(
  schools: readonly School[],
  analysis: BuildAnalysis,
): { school: School; trait: string }[] {
  const out: { school: School; trait: string }[] = [];
  for (const s of schools) {
    const mine = analysis.slotLoadout
      ? (Object.values(analysis.slotLoadout).flat() as { school: School; archetype: string }[]).filter(
          (t) => t.school === s,
        )
      : [];
    if (mine.length === 0) {
      out.push({ school: s, trait: '这套构筑里没有装配这个门派的剑诀。' });
      continue;
    }
    const archetypes = Array.from(new Set(mine.map((t) => ARCHETYPE_NAME[t.archetype as keyof typeof ARCHETYPE_NAME])));
    out.push({
      school: s,
      trait: `${SCHOOL_NAME[s]}：装配了 ${mine.length} 张剑诀，机制是${archetypes.join('、')}。`,
    });
  }
  return out;
}

/** 槽位是否为空。 */
export function emptySlots(analysis: BuildAnalysis): ActionSlot[] {
  return ACTION_SLOTS.filter((s) => (analysis.slotLoadout[s] ?? []).length === 0);
}
