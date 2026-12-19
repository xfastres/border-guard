/**
 * 配置合法性检查。
 *
 * 覆盖：唯一 ID、引用完整性、无效动作槽、不可到达的进化路径、
 * 重复内容、构筑组合合法性、怪潮引用、敌人技能引用。
 */

import type {
  Build,
  ComboDefinition,
  Enemy,
  LabConfig,
  Technique,
  ValidationIssue,
  WaveTimeline,
} from '../types/domain';
import { ACTION_SLOTS, SCHOOLS } from '../types/domain';
import { SLOT_BASELINE } from '../data/gameBaseline';
import { analyzeTriggerGraph } from './triggerGraph';
import { isValidId } from './util';

export interface ValidationResult {
  issues: ValidationIssue[];
  errorCount: number;
  warningCount: number;
  infoCount: number;
  byScope: Record<ValidationIssue['scope'], ValidationIssue[]>;
}

function emptyByScope(): ValidationResult['byScope'] {
  return { technique: [], combo: [], build: [], enemy: [], wave: [], config: [] };
}

/** 校验问题收集器。 */
export class IssueBag {
  readonly issues: ValidationIssue[] = [];
  private seq = 0;
  add(
    severity: ValidationIssue['severity'],
    scope: ValidationIssue['scope'],
    targetId: string,
    rule: string,
    message: string,
    hint: string,
  ) {
    this.issues.push({
      id: `v-${++this.seq}`,
      severity,
      scope,
      targetId,
      rule,
      message,
      hint,
    });
  }
}

/** 检查剑诀。 */
export function validateTechniques(techniques: readonly Technique[], bag: IssueBag): void {
  const byId = new Map<string, Technique>();
  const dupIds = new Set<string>();

  for (const t of techniques) {
    if (byId.has(t.id)) dupIds.add(t.id);
    byId.set(t.id, t);
  }

  for (const id of dupIds) {
    bag.add('error', 'technique', id, 'duplicate-id', `剑诀 ID「${id}」重复。`, '每个剑诀必须使用唯一 ID。');
  }

  const nameCount = new Map<string, number>();
  for (const t of techniques) nameCount.set(t.name, (nameCount.get(t.name) ?? 0) + 1);

  for (const t of techniques) {
    if (!isValidId(t.id)) {
      bag.add(
        'error',
        'technique',
        t.id,
        'invalid-id',
        `剑诀 ID「${t.id}」格式不合法。`,
        'ID 只能包含小写字母、数字和连字符，长度 2~64，且以字母或数字开头。',
      );
    }
    if (!t.name.trim()) {
      bag.add('error', 'technique', t.id, 'empty-name', '剑诀名称为空。', '填写中文名称。');
    }
    if ((nameCount.get(t.name) ?? 0) > 1) {
      bag.add('warning', 'technique', t.id, 'duplicate-name', `剑诀名称「${t.name}」重复。`, '同名剑诀会让玩家难以区分。');
    }
    if (!SCHOOLS.includes(t.school)) {
      bag.add('error', 'technique', t.id, 'invalid-school', `门派「${t.school}」不合法。`, '使用回锋、鸣雷或燃灯。');
    }
    if (t.schools.length === 0) {
      bag.add('error', 'technique', t.id, 'empty-schools', '剑诀没有归属门派。', '至少指定一个门派。');
    }
    if (!t.schools.includes(t.school)) {
      bag.add(
        'error',
        'technique',
        t.id,
        'school-mismatch',
        `主门派「${t.school}」不在门派列表 ${t.schools.join('、')} 中。`,
        '把主门派加入门派列表，或修正主门派。',
      );
    }
    if (t.slots.length === 0) {
      bag.add('warning', 'technique', t.id, 'no-slot', '剑诀没有指定适用动作槽。', '指定至少一个动作槽，否则无法装配。');
    }
    for (const slot of t.slots) {
      if (!ACTION_SLOTS.includes(slot)) {
        bag.add('error', 'technique', t.id, 'invalid-slot', `动作槽「${slot}」不合法。`, '使用普攻、重击、闪避、飞剑或绝技。');
        continue;
      }
      const baseline = SLOT_BASELINE.find((s) => s.slot === slot);
      if (baseline && !baseline.implemented) {
        bag.add(
          'info',
          'technique',
          t.id,
          'slot-not-implemented',
          `动作槽「${slot}」在当前游戏中尚未实现为可装配槽位。`,
          '这是候选设计。绝技目前没有门派插槽，接入前需要先扩展游戏。',
        );
      }
    }
    if (t.rarity === 'basic' && t.schools.length > 1) {
      bag.add('error', 'technique', t.id, 'basic-multi-school', '基础剑诀不能跨门派。', '基础剑诀只属于一个门派；跨门派请用组合技。');
    }
    if ((t.rarity === 'dual' || t.rarity === 'triple') && t.schools.length < 2) {
      bag.add('error', 'technique', t.id, 'combo-single-school', '组合技至少需要两个门派。', '补全门派列表。');
    }
    if (t.rarity === 'dual' && t.schools.length !== 2) {
      bag.add('error', 'technique', t.id, 'dual-school-count', `双派组合技应恰好两个门派，当前 ${t.schools.length} 个。`, '改为两个门派，或改用三派组合技。');
    }
    if (t.rarity === 'triple' && t.schools.length !== 3) {
      bag.add('error', 'technique', t.id, 'triple-school-count', `三派组合技应恰好三个门派，当前 ${t.schools.length} 个。`, '改为三个门派。');
    }
    if (t.level < 1) {
      bag.add('error', 'technique', t.id, 'invalid-level', `等级 ${t.level} 小于 1。`, '等级从 1 开始。');
    }
    if (t.range < 0 || t.attackCount < 0 || t.maxTargets < 0 || t.maxStacks < 0) {
      bag.add('error', 'technique', t.id, 'negative-value', '范围、数量或层数为负数。', '修正为非负数。');
    }

    // 引用完整性
    for (const ref of t.triggers) {
      if (ref === t.id) {
        bag.add('warning', 'technique', t.id, 'self-trigger', '剑诀把自己列为触发下游。', '确认这是有意的自触发，并检查循环约束。');
      } else if (!byId.has(ref)) {
        bag.add('error', 'technique', t.id, 'dangling-trigger', `触发下游引用了不存在的剑诀「${ref}」。`, '改为已存在的剑诀 ID，或删除该引用。');
      }
    }
    for (const ref of t.comboRequires) {
      if (!byId.has(ref)) {
        bag.add('error', 'technique', t.id, 'dangling-combo-require', `组合条件引用了不存在的剑诀「${ref}」。`, '改为已存在的剑诀 ID。');
      }
      if (ref === t.id) {
        bag.add('error', 'technique', t.id, 'self-combo-require', '组合条件引用了自己。', '删除该引用。');
      }
    }
    for (const ref of t.conflictsWith) {
      if (!byId.has(ref)) {
        bag.add('error', 'technique', t.id, 'dangling-conflict', `冲突关系引用了不存在的剑诀「${ref}」。`, '改为已存在的剑诀 ID。');
      }
    }
    if (t.conflictsWith.includes(t.id)) {
      bag.add('error', 'technique', t.id, 'self-conflict', '剑诀与自己冲突。', '删除该引用。');
    }

    // 进化路径
    for (const ref of t.evolvesTo) {
      const target = byId.get(ref);
      if (!target) {
        bag.add('error', 'technique', t.id, 'dangling-evolve', `进化目标「${ref}」不存在。`, '改为已存在的剑诀 ID。');
        continue;
      }
      if (!target.evolvesFrom.includes(t.id)) {
        bag.add(
          'warning',
          'technique',
          t.id,
          'evolve-asymmetric',
          `进化目标「${target.name}」没有把本剑诀列为前置。`,
          '在目标剑诀的「进化前置」中补上本剑诀 ID，保持双向一致。',
        );
      }
      if (target.rarity === 'basic' && t.rarity === 'basic') {
        bag.add('warning', 'technique', t.id, 'evolve-same-rarity', '基础剑诀进化到另一张基础剑诀。', '通常应进化到进阶或组合技。');
      }
    }
    for (const ref of t.evolvesFrom) {
      const src = byId.get(ref);
      if (!src) {
        bag.add('error', 'technique', t.id, 'dangling-evolve-from', `进化前置「${ref}」不存在。`, '改为已存在的剑诀 ID。');
        continue;
      }
      if (!src.evolvesTo.includes(t.id)) {
        bag.add(
          'warning',
          'technique',
          t.id,
          'evolve-asymmetric',
          `进化前置「${src.name}」没有把本剑诀列为进化目标。`,
          '在前置剑诀的「进化目标」中补上本剑诀 ID。',
        );
      }
    }

    // 基础剑诀应当有成长去向；进阶 / 组合技本身就是终点，不要求。
    if (t.rarity === 'basic' && t.evolvesTo.length === 0) {
      bag.add(
        'info',
        'technique',
        t.id,
        'no-evolution-path',
        `基础剑诀「${t.name}」没有任何进化去向，是成长链的末端。`,
        '如果这是有意的「终点型」基础剑诀可以忽略；否则补一张进阶剑诀并把本剑诀列为前置。',
      );
    }

    // 六个设计问题
    const answers = t.answers;
    const required: [keyof typeof answers, string][] = [
      ['behaviorChange', '改变了玩家什么行为'],
      ['whyChoose', '玩家为什么愿意选择它'],
      ['howToObserve', '怎样观察到它已经生效'],
      ['synergy', '与什么技能协同'],
      ['weakness', '弱点和限制'],
      ['balanceRisk', '潜在平衡问题'],
    ];
    for (const [key, label] of required) {
      if (!answers[key]?.trim()) {
        bag.add('warning', 'technique', t.id, 'missing-answer', `缺少设计回答：${label}。`, '每张剑诀必须回答全部六个问题。');
      }
    }
    if (!t.description.trim()) {
      bag.add('warning', 'technique', t.id, 'missing-description', '缺少玩家可见描述。', '填写玩家能看懂的说明。');
    }
    if (!t.designIntent.trim()) {
      bag.add('warning', 'technique', t.id, 'missing-intent', '缺少设计目的。', '说明这张剑诀要解决什么设计问题。');
    }
    if (t.status === 'candidate' && !t.risks.trim()) {
      bag.add('info', 'technique', t.id, 'missing-risks', '候选剑诀没有填写风险说明。', '记录已知的平衡风险。');
    }
  }

  // 不可到达的进化路径：从任意「没有进化前置」的根出发，遍历 evolvesTo，
  // 未能被访问到的、且带有 evolvesFrom 的剑诀视为不可到达。
  const roots = techniques.filter((t) => t.evolvesFrom.length === 0);
  const reached = new Set<string>();
  const queue = roots.map((t) => t.id);
  for (const id of queue) reached.add(id);
  while (queue.length > 0) {
    const cur = byId.get(queue.shift()!);
    if (!cur) continue;
    for (const next of cur.evolvesTo) {
      if (!reached.has(next)) {
        reached.add(next);
        queue.push(next);
      }
    }
  }
  for (const t of techniques) {
    if (t.evolvesFrom.length > 0 && !reached.has(t.id)) {
      bag.add(
        'error',
        'technique',
        t.id,
        'unreachable-evolution',
        '该剑诀有进化前置，但没有任何根剑诀能进化到它。',
        '检查进化链是否断裂，或把某个前置的 evolvesTo 指向它。',
      );
    }
  }

  // 进化环：进化关系不应成环
  const color = new Map<string, 0 | 1 | 2>();
  const walk = (id: string, stack: string[]) => {
    const state = color.get(id) ?? 0;
    if (state === 1) {
      bag.add(
        'error',
        'technique',
        id,
        'evolution-cycle',
        `进化路径成环：${[...stack, id].map((x) => byId.get(x)?.name ?? x).join(' → ')}`,
        '进化必须是有向无环的。',
      );
      return;
    }
    if (state === 2) return;
    color.set(id, 1);
    const t = byId.get(id);
    for (const next of t?.evolvesTo ?? []) walk(next, [...stack, id]);
    color.set(id, 2);
  };
  for (const t of techniques) if ((color.get(t.id) ?? 0) === 0) walk(t.id, []);
}

/** 检查组合技定义。 */
export function validateCombos(
  combos: readonly ComboDefinition[],
  techniques: readonly Technique[],
  bag: IssueBag,
): void {
  const byId = new Map(techniques.map((t) => [t.id, t]));
  const seen = new Set<string>();
  for (const c of combos) {
    if (seen.has(c.id)) {
      bag.add('error', 'combo', c.id, 'duplicate-id', `组合技 ID「${c.id}」重复。`, '使用唯一 ID。');
    }
    seen.add(c.id);
    if (!isValidId(c.id)) {
      bag.add('error', 'combo', c.id, 'invalid-id', `组合技 ID「${c.id}」格式不合法。`, '使用小写字母、数字和连字符。');
    }
    if (c.schools.length < 2) {
      bag.add('error', 'combo', c.id, 'combo-schools', '组合技至少需要两个门派。', '补全门派列表。');
    }
    if (c.requiredSlots.length === 0) {
      bag.add('warning', 'combo', c.id, 'combo-no-slot', '组合技没有指定入口槽位。', '指定组合技在哪些槽位触发。');
    }
    for (const slot of c.requiredSlots) {
      if (!ACTION_SLOTS.includes(slot)) {
        bag.add('error', 'combo', c.id, 'combo-invalid-slot', `入口槽位「${slot}」不合法。`, '使用合法动作槽。');
      }
    }
    if (c.techniques.length === 0) {
      bag.add('warning', 'combo', c.id, 'combo-no-member', '组合技没有关联任何剑诀。', '关联构成该组合技的剑诀。');
    }
    for (const ref of c.techniques) {
      if (!byId.has(ref)) {
        bag.add('error', 'combo', c.id, 'combo-dangling-member', `关联剑诀「${ref}」不存在。`, '改为已存在的剑诀 ID。');
      }
    }
    if (c.cooldown <= 0) {
      bag.add('warning', 'combo', c.id, 'combo-no-cooldown', '组合技没有冷却。', '组合技需要冷却，否则可能连续发动。');
    }
    if (c.recursive) {
      bag.add(
        'warning',
        'combo',
        c.id,
        'combo-recursive',
        '组合技允许被递归触发。',
        '当前游戏的组合技伤害、击杀和后续连锁不能递归发动下一式。确认这是有意设计。',
      );
    }
    if (c.damage < 0 || c.radius < 0 || c.length < 0) {
      bag.add('error', 'combo', c.id, 'combo-negative', '组合技数值存在负数。', '修正为非负数。');
    }
  }
}

/** 检查构筑。 */
export function validateBuilds(
  builds: readonly Build[],
  techniques: readonly Technique[],
  bag: IssueBag,
): void {
  const byId = new Map(techniques.map((t) => [t.id, t]));
  const seen = new Set<string>();
  for (const b of builds) {
    if (seen.has(b.id)) {
      bag.add('error', 'build', b.id, 'duplicate-id', `构筑 ID「${b.id}」重复。`, '使用唯一 ID。');
    }
    seen.add(b.id);
    if (!isValidId(b.id)) {
      bag.add('error', 'build', b.id, 'invalid-id', `构筑 ID「${b.id}」格式不合法。`, '使用小写字母、数字和连字符。');
    }
    if (!b.name.trim()) {
      bag.add('error', 'build', b.id, 'empty-name', '构筑名称为空。', '填写名称。');
    }
    for (const slot of ACTION_SLOTS) {
      const list = b.slots[slot] ?? [];
      const dup = list.filter((x, i) => list.indexOf(x) !== i);
      if (dup.length > 0) {
        bag.add('error', 'build', b.id, 'build-duplicate-technique', `槽位「${slot}」重复装配了 ${dup.join('、')}。`, '同一槽位内不应重复装配同一张剑诀。');
      }
      for (const ref of list) {
        const t = byId.get(ref);
        if (!t) {
          bag.add('error', 'build', b.id, 'build-dangling-technique', `槽位「${slot}」装配了不存在的剑诀「${ref}」。`, '改为已存在的剑诀 ID。');
          continue;
        }
        if (t.slots.length > 0 && !t.slots.includes(slot)) {
          bag.add(
            'error',
            'build',
            b.id,
            'build-slot-mismatch',
            `剑诀「${t.name}」不适用于槽位「${slot}」。`,
            `该剑诀只能装配到：${t.slots.join('、')}。`,
          );
        }
      }
    }
    // 同一张剑诀不应出现在多个槽位（当前游戏以「槽位 × 门派」为单位，没有跨槽实体）
    const all = ACTION_SLOTS.flatMap((s) => b.slots[s] ?? []);
    const crossSlot = all.filter((x, i) => all.indexOf(x) !== i);
    if (crossSlot.length > 0) {
      bag.add(
        'warning',
        'build',
        b.id,
        'build-cross-slot',
        `同一张剑诀出现在多个槽位：${Array.from(new Set(crossSlot)).join('、')}。`,
        '当前游戏没有跨槽移动同一枚剑诀的独立实体，这属于未来机制。',
      );
    }
    // 冲突关系
    for (const slot of ACTION_SLOTS) {
      for (const ref of b.slots[slot] ?? []) {
        const t = byId.get(ref);
        if (!t) continue;
        for (const conflict of t.conflictsWith) {
          if (all.includes(conflict)) {
            bag.add(
              'error',
              'build',
              b.id,
              'build-conflict',
              `剑诀「${t.name}」与「${byId.get(conflict)?.name ?? conflict}」冲突，但两者同时装配。`,
              '移除其中一张。',
            );
          }
        }
        // 组合条件
        for (const need of t.comboRequires) {
          if (!all.includes(need)) {
            bag.add(
              'info',
              'build',
              b.id,
              'build-combo-unmet',
              `剑诀「${t.name}」的组合条件未满足：缺少「${byId.get(need)?.name ?? need}」。`,
              '补上所需剑诀，或接受该剑诀以未强化状态生效。',
            );
          }
        }
      }
    }
  }
}

/** 检查敌人。 */
export function validateEnemies(enemies: readonly Enemy[], bag: IssueBag): void {
  const seen = new Set<string>();
  const skillIds = new Set<string>();
  for (const e of enemies) {
    for (const s of e.skills) skillIds.add(s.id);
  }
  for (const e of enemies) {
    if (seen.has(e.id)) {
      bag.add('error', 'enemy', e.id, 'duplicate-id', `敌人 ID「${e.id}」重复。`, '使用唯一 ID。');
    }
    seen.add(e.id);
    if (!isValidId(e.id)) {
      bag.add('error', 'enemy', e.id, 'invalid-id', `敌人 ID「${e.id}」格式不合法。`, '使用小写字母、数字和连字符。');
    }
    if (!e.name.trim()) {
      bag.add('error', 'enemy', e.id, 'empty-name', '敌人名称为空。', '填写名称。');
    }
    if (e.hp <= 0) {
      bag.add('error', 'enemy', e.id, 'enemy-hp', `生命值 ${e.hp} 必须大于 0。`, '修正生命值。');
    }
    if (e.speed < 0) {
      bag.add('error', 'enemy', e.id, 'enemy-speed', `移动速度 ${e.speed} 为负数。`, '修正速度。');
    }
    if (e.radius <= 0) {
      bag.add('error', 'enemy', e.id, 'enemy-radius', `碰撞半径 ${e.radius} 必须大于 0。`, '修正半径。');
    }
    if (e.knockbackResist < 0 || e.knockbackResist > 1) {
      bag.add('error', 'enemy', e.id, 'enemy-kbresist', `击退抗性 ${e.knockbackResist} 超出 0~1。`, '抗性取值 0~1。');
    }
    if (e.staggerResist < 0 || e.staggerResist > 1) {
      bag.add('error', 'enemy', e.id, 'enemy-stagger', `硬直抗性 ${e.staggerResist} 超出 0~1。`, '抗性取值 0~1。');
    }
    if (e.turnRate < 0 || e.turnRate > 1) {
      bag.add('error', 'enemy', e.id, 'enemy-turn', `转向能力 ${e.turnRate} 超出 0~1。`, '取值 0~1。');
    }
    if (e.roles.length === 0) {
      bag.add('warning', 'enemy', e.id, 'enemy-no-role', '敌人没有指定战术职责。', '每种敌人必须承担明确的战术职责。');
    }
    if (e.skills.length === 0) {
      bag.add('warning', 'enemy', e.id, 'enemy-no-skill', '敌人没有技能。', '至少定义一种攻击方式。');
    }
    for (const s of e.skills) {
      if (s.windup < 0 || s.telegraph < 0 || s.active < 0 || s.recover < 0 || s.cooldown < 0) {
        bag.add('error', 'enemy', e.id, 'skill-negative-time', `技能「${s.name}」存在负数时间。`, '修正时间参数。');
      }
      if (s.telegraph > 0 && s.telegraph < 0.3) {
        bag.add(
          'warning',
          'enemy',
          e.id,
          'skill-short-telegraph',
          `技能「${s.name}」预警只有 ${s.telegraph} 秒。`,
          '预警过短会让玩家无法反应。参考已实现数值：妖卒 0.52 秒、魔傀 0.68 秒、首领 0.62~0.78 秒。',
        );
      }
      if (s.maxRange > 0 && s.minRange > s.maxRange) {
        bag.add('error', 'enemy', e.id, 'skill-range', `技能「${s.name}」的最小距离大于最大距离。`, '修正触发距离。');
      }
      if (s.damage < 0) {
        bag.add('error', 'enemy', e.id, 'skill-negative-damage', `技能「${s.name}」伤害为负数。`, '修正伤害。');
      }
    }
    if (e.tier === 'boss') {
      if (e.skills.length < 3) {
        bag.add('error', 'enemy', e.id, 'boss-skills', `首领只有 ${e.skills.length} 个技能。`, '首领至少包含三个技能。');
      }
      if (e.phases.length < 2) {
        bag.add('warning', 'enemy', e.id, 'boss-phases', '首领没有定义转阶段。', '首领应有清晰的转阶段机制。');
      }
      for (const p of e.phases) {
        for (const ref of p.skills) {
          if (!e.skills.some((s) => s.id === ref)) {
            bag.add('error', 'enemy', e.id, 'boss-phase-skill', `阶段「${p.name}」引用了不存在的技能「${ref}」。`, '改为该敌人已有的技能 ID。');
          }
        }
        if (p.hpThreshold < 0 || p.hpThreshold > 1) {
          bag.add('error', 'enemy', e.id, 'boss-phase-threshold', `阶段「${p.name}」的生命阈值 ${p.hpThreshold} 超出 0~1。`, '阈值取值 0~1。');
        }
      }
    }
    const a = e.answers;
    const required: [keyof typeof a, string][] = [
      ['whyNeeded', '为什么需要这种敌人'],
      ['whatProblem', '解决什么玩法问题'],
      ['howToRead', '如何提前识别危险'],
      ['howToCounter', '如何反制'],
      ['goodWith', '应与哪些敌人组合'],
      ['unfairWith', '哪些组合容易不公平'],
    ];
    for (const [key, label] of required) {
      if (!a[key]?.trim()) {
        bag.add('warning', 'enemy', e.id, 'enemy-missing-answer', `缺少说明：${label}。`, '每种敌人必须说明全部六项。');
      }
    }
    if (!e.counterplay.trim()) {
      bag.add('warning', 'enemy', e.id, 'enemy-no-counterplay', '缺少玩家应对方式。', '填写玩家如何应对。');
    }
  }
}

/** 检查怪潮。 */
export function validateTimelines(
  timelines: readonly WaveTimeline[],
  enemies: readonly Enemy[],
  bag: IssueBag,
): void {
  const enemyIds = new Set(enemies.map((e) => e.id));
  const seen = new Set<string>();
  for (const tl of timelines) {
    if (seen.has(tl.id)) {
      bag.add('error', 'wave', tl.id, 'duplicate-id', `时间轴 ID「${tl.id}」重复。`, '使用唯一 ID。');
    }
    seen.add(tl.id);
    if (!isValidId(tl.id)) {
      bag.add('error', 'wave', tl.id, 'invalid-id', `时间轴 ID「${tl.id}」格式不合法。`, '使用小写字母、数字和连字符。');
    }
    if (tl.duration <= 0) {
      bag.add('error', 'wave', tl.id, 'wave-duration', `总时长 ${tl.duration} 必须大于 0。`, '修正时长。');
    }
    if (tl.aliveBudget <= 0) {
      bag.add('error', 'wave', tl.id, 'wave-budget', `同屏预算 ${tl.aliveBudget} 必须大于 0。`, '修正预算。');
    }
    if (tl.segments.length === 0) {
      bag.add('warning', 'wave', tl.id, 'wave-no-segment', '时间轴没有任何片段。', '添加刷怪片段。');
    }
    for (const seg of tl.segments) {
      if (seg.startTime < 0) {
        bag.add('error', 'wave', tl.id, 'seg-negative-start', `片段「${seg.label}」开始时间为负数。`, '修正开始时间。');
      }
      if (seg.endTime <= seg.startTime) {
        bag.add('error', 'wave', tl.id, 'seg-invalid-range', `片段「${seg.label}」结束时间不大于开始时间。`, '修正时间范围。');
      }
      if (seg.endTime > tl.duration) {
        bag.add('error', 'wave', tl.id, 'seg-beyond-duration', `片段「${seg.label}」超出总时长。`, '缩短片段或延长总时长。');
      }
      if (seg.interval <= 0) {
        bag.add('error', 'wave', tl.id, 'seg-interval', `片段「${seg.label}」刷怪间隔必须大于 0。`, '修正间隔。');
      }
      if (seg.packSize <= 0) {
        bag.add('error', 'wave', tl.id, 'seg-pack', `片段「${seg.label}」刷怪数量必须大于 0。`, '修正数量。');
      }
      if (seg.aliveCap <= 0) {
        bag.add('error', 'wave', tl.id, 'seg-cap', `片段「${seg.label}」同屏上限必须大于 0。`, '修正上限。');
      }
      if (seg.pressure < 0 || seg.pressure > 1) {
        bag.add('error', 'wave', tl.id, 'seg-pressure', `片段「${seg.label}」压力权重 ${seg.pressure} 超出 0~1。`, '取值 0~1。');
      }
      if (!enemyIds.has(seg.enemyId)) {
        bag.add('error', 'wave', tl.id, 'seg-enemy', `片段「${seg.label}」引用了不存在的敌人「${seg.enemyId}」。`, '改为已存在的敌人 ID。');
      }
    }
    for (const ev of tl.events) {
      if (ev.time < 0 || ev.time > tl.duration) {
        bag.add('error', 'wave', tl.id, 'event-time', `事件「${ev.label}」时间超出时间轴范围。`, '修正时间。');
      }
      if (ev.enemyId && !enemyIds.has(ev.enemyId)) {
        bag.add('error', 'wave', tl.id, 'event-enemy', `事件「${ev.label}」引用了不存在的敌人「${ev.enemyId}」。`, '改为已存在的敌人 ID。');
      }
    }
  }
}

/** 校验完整配置。 */
export function validateConfig(config: LabConfig): ValidationResult {
  const bag = new IssueBag();

  validateTechniques(config.techniques, bag);
  validateCombos(config.combos, config.techniques, bag);
  validateBuilds(config.builds, config.techniques, bag);
  validateEnemies(config.enemies, bag);
  validateTimelines(config.timelines, config.enemies, bag);

  // 触发图分析
  const analysis = analyzeTriggerGraph(config.techniques, config.combos);
  // 只有「确实存在危险 / 受限循环、但明细枚举被截断」才需要警告。
  // dangerousOrBoundedExists 由强连通分量判定，不受截断影响：
  // 它为 false 时可以可靠地断言不存在危险循环。
  if (analysis.cycleStats.dangerousOrBoundedExists && analysis.cycleStats.safetyTruncated) {
    bag.add(
      'warning',
      'technique',
      '',
      'cycle-enumeration-truncated',
      `存在危险或受限循环，但明细枚举在 ${analysis.cycleStats.safetyLimit} 条处被截断，下面列出的不是全部。`,
      '精简触发关系，或给更多剑诀加上单次出招触发上限 / 资源消耗，让无硬约束的子图变小。',
    );
  }
  for (const c of analysis.cycles) {
    const targetId = c.path[0];
    if (c.risk === 'dangerous') {
      bag.add(
        'error',
        'technique',
        targetId,
        'cycle-dangerous',
        `危险循环：${c.labels.join(' → ')}。${c.explanation}`,
        c.hint,
      );
    } else if (c.risk === 'bounded') {
      bag.add(
        'warning',
        'technique',
        targetId,
        'cycle-bounded',
        `受限循环：${c.labels.join(' → ')}。${c.explanation}`,
        c.hint,
      );
    } else {
      bag.add('info', 'technique', targetId, 'cycle-safe', `合法循环：${c.labels.join(' → ')}。${c.explanation}`, c.hint);
    }
  }
  if (analysis.cycleStats.safeTruncated && analysis.cycleStats.safeShown > 0) {
    bag.add(
      'info',
      'technique',
      '',
      'cycle-safe-truncated',
      `合法循环共展示 ${analysis.cycleStats.safeShown} 条（上限 ${analysis.cycleStats.safeDisplayLimit}），其余未逐条列出。`,
      '合法循环已有硬性约束，不逐条列出不影响安全性；需要逐条查看请到「技能联动」页。',
    );
  }
  for (const u of analysis.unsatisfiable) {
    bag.add('error', 'technique', u.nodeId, 'unsatisfiable-condition', `${u.label}：${u.reason}`, '调整触发条件或补齐所需门派 / 槽位。');
  }
  for (const u of analysis.unboundedCopy) {
    bag.add('warning', 'technique', u.nodeId, 'unbounded-copy', `${u.label}：${u.reason}`, '加上单次出招触发上限或资源消耗。');
  }
  for (const t of analysis.timingIssues) {
    bag.add(t.severity, 'technique', t.nodeId, 'timing', `${t.label}：${t.reason}`, '修正冷却或概率。');
  }
  for (const id of analysis.unreachable) {
    const node = analysis.graph.nodes.get(id);
    bag.add(
      'info',
      'technique',
      id,
      'unreachable-node',
      `${node?.label ?? id} 不在任何触发链上，也没有入口。`,
      '如果这是独立剑诀可以忽略；如果应被联动，检查触发关系。',
    );
  }

  const byScope = emptyByScope();
  for (const issue of bag.issues) byScope[issue.scope].push(issue);

  return {
    issues: bag.issues,
    errorCount: bag.issues.filter((i) => i.severity === 'error').length,
    warningCount: bag.issues.filter((i) => i.severity === 'warning').length,
    infoCount: bag.issues.filter((i) => i.severity === 'info').length,
    byScope,
  };
}
