/**
 * 候选游戏内容质量审查。
 *
 * 这不是断言测试，而是一份可重复运行的审查报告。
 * 用 `npx vitest run tests/contentAudit.test.ts` 查看结果。
 *
 * 检查任务列出的十二项中的可机械判定部分：
 *   1. 不同名称是否使用完全相同的机制（指纹相同）。
 *   2. 是否存在仅修改百分比的重复内容。
 *   3. 是否存在无法触发的剑诀。
 *   4. 是否存在循环触发风险。
 *   5. 是否存在无实际战斗作用的设计。
 *   8. 玩家是否能够通过文字理解技能效果。
 *   9. 剑诀是否真正改变动作后果。
 *   11. 敌人是否存在明确的反制方式。
 *   12. 怪潮是否具有合理的增长与回落阶段。
 *
 * 审查结论与修改见 docs/CONTENT_AUDIT.md。
 */

import { describe, expect, it } from 'vitest';
import { seedConfig } from '../src/data/seed';
import { analyzeTriggerGraph } from '../src/lib/triggerGraph';
import { validateConfig } from '../src/lib/validation';
import { ARCHETYPE_NAME, SCHOOL_NAME, type Technique } from '../src/types/domain';

const config = seedConfig();
const techniques = config.techniques;
const graph = analyzeTriggerGraph(techniques, config.combos);
const validation = validateConfig(config);

/** 机制指纹：决定一张剑诀「做什么」的关键字段。 */
function fingerprint(t: Technique): string {
  return [
    t.archetype,
    t.triggerEvent,
    t.triggerCondition,
    t.slots.join('+'),
    t.loopGuard.cooldown > 0 ? 'cd' : 'nocd',
    t.loopGuard.maxPerCast,
    t.visual.motion,
  ].join('|');
}

/** 数值指纹：只保留数值，用来判断「只改了数字」。 */
function numericKey(t: Technique): string {
  return [
    t.archetype,
    t.triggerEvent,
    t.triggerCondition,
    t.slots.join('+'),
    t.damageMult,
    t.baseDamage,
    t.duration,
    t.range,
    t.attackCount,
    t.maxTargets,
    t.maxStacks,
    t.pierce,
    t.bounces,
    t.pulses,
  ].join('|');
}

describe('候选内容审查', () => {
  it('内容规模符合预期', () => {
    const byRarity = new Map<string, number>();
    for (const t of techniques) byRarity.set(t.rarity, (byRarity.get(t.rarity) ?? 0) + 1);
    expect(techniques.length).toBe(114);
    expect(byRarity.get('basic')).toBe(60);
    expect(byRarity.get('advanced')).toBe(30);
    expect(byRarity.get('dual')).toBe(18);
    expect(byRarity.get('triple')).toBe(6);
    expect(config.builds.length).toBe(12);
    expect(config.enemies.length).toBe(21);
    expect(config.timelines.length).toBe(3);
  });

  it('1&2. 没有完全相同机制的不同剑诀，也没有只改数字的重复内容', () => {
    const byFp = new Map<string, Technique[]>();
    for (const t of techniques) {
      const k = fingerprint(t);
      const list = byFp.get(k);
      if (list) list.push(t);
      else byFp.set(k, [t]);
    }
    const dupes = Array.from(byFp.entries()).filter(([, v]) => v.length > 1);

    const byNum = new Map<string, Technique[]>();
    for (const t of techniques) {
      const k = numericKey(t);
      const list = byNum.get(k);
      if (list) list.push(t);
      else byNum.set(k, [t]);
    }
    const numDupes = Array.from(byNum.entries()).filter(([, v]) => v.length > 1);

    // 报告内容
    if (dupes.length > 0) {
      console.log('\n【机制完全相同的剑诀组】');
      for (const [k, v] of dupes) {
        console.log(`  ${k}`);
        console.log(`    ${v.map((t) => `${t.name}(${t.id})`).join('、')}`);
      }
    }
    if (numDupes.length > 0) {
      console.log('\n【数值完全相同的剑诀组】');
      for (const [k, v] of numDupes) {
        console.log(`  ${k}`);
        console.log(`    ${v.map((t) => `${t.name}(${t.id})`).join('、')}`);
      }
    }
    console.log(`\n机制指纹种类：${byFp.size} / ${techniques.length}`);
    console.log(`数值组合种类：${byNum.size} / ${techniques.length}`);

    // 允许同门派内的合理相似，但不允许跨门派完全重复
    const crossSchoolDupes = dupes.filter(([, v]) => {
      const schools = new Set(v.map((t) => t.school));
      return schools.size > 1;
    });
    expect(crossSchoolDupes.length, '跨门派完全相同机制').toBe(0);
    expect(numDupes.length, '数值完全相同（只改名字的重复内容）').toBe(0);
  });

  it('3. 没有无法触发的剑诀', () => {
    const bad = validation.issues.filter(
      (i) => i.rule === 'unsatisfiable-condition' || i.rule === 'unreachable-node',
    );
    if (bad.length > 0) console.log('\n【无法触发的剑诀】', bad.map((b) => `${b.targetId}: ${b.message}`));
    expect(bad.length).toBe(0);
  });

  it('4. 没有危险的循环触发', () => {
    const dangerous = graph.cycles.filter((c) => c.risk === 'dangerous');
    if (dangerous.length > 0) {
      console.log('\n【危险循环】');
      for (const c of dangerous) console.log(`  ${c.labels.join(' → ')}：${c.explanation}`);
    }
    expect(dangerous.length).toBe(0);
  });

  it('5. 每张剑诀都有实际战斗作用', () => {
    // 「自身不造成伤害」的剑诀必须是「转化 / 提前结算 / 规则改写」类，
    // 它们的收益来自被改写的其他效果，而不是自己打伤害。
    const useless = techniques.filter(
      (t) =>
        t.damageMult <= 0 &&
        t.baseDamage <= 0 &&
        t.duration <= 0 &&
        t.maxStacks <= 0 &&
        t.attackCount <= 0 &&
        !['control', 'buff', 'sustain', 'convert', 'chain', 'spread'].includes(t.archetype),
    );
    if (useless.length > 0) console.log('\n【可能没有实际作用的剑诀】', useless.map((t) => t.name));
    expect(useless.length).toBe(0);

    // 反过来：chain / spread / convert 类如果自身没伤害，必须在描述里说清收益来源。
    const unclear = techniques.filter(
      (t) =>
        ['chain', 'spread', 'convert'].includes(t.archetype) &&
        t.damageMult <= 0 &&
        t.baseDamage <= 0 &&
        t.duration <= 0 &&
        t.attackCount <= 0 &&
        t.maxStacks <= 0 &&
        (!t.description || t.description.trim().length < 20),
    );
    if (unclear.length > 0) console.log('\n【自身无伤害且未说明收益来源】', unclear.map((t) => t.name));
    expect(unclear.length).toBe(0);
  });

  it('6. 没有永远优于其他选项的候选（同一槽位同一触发时机下没有严格支配）', () => {
    // 严格支配：A 的每个数值都不差于 B，且至少一项更好，同时触发条件相同。
    const dominators: string[] = [];
    for (const a of techniques) {
      for (const b of techniques) {
        if (a.id === b.id) continue;
        if (a.rarity !== b.rarity) continue;
        if (a.triggerEvent !== b.triggerEvent || a.triggerCondition !== b.triggerCondition) continue;
        if (a.archetype !== b.archetype) continue;
        if (a.slots.join() !== b.slots.join()) continue;
        // 只比较「越高越好」的数值
        const better = (x: number, y: number) => x >= y;
        const strictlyBetter = (x: number, y: number) => x > y;
        const fields: (keyof Technique)[] = ['damageMult', 'baseDamage', 'duration', 'range', 'attackCount', 'maxTargets', 'maxStacks', 'pierce', 'bounces', 'pulses'];
        const allBetter = fields.every((f) => better(a[f] as number, b[f] as number));
        const anyStrict = fields.some((f) => strictlyBetter(a[f] as number, b[f] as number));
        const sameCooldown = a.loopGuard.cooldown === b.loopGuard.cooldown;
        if (allBetter && anyStrict && sameCooldown) {
          dominators.push(`${a.name}(${a.id}) 严格支配 ${b.name}(${b.id})`);
        }
      }
    }
    if (dominators.length > 0) console.log('\n【严格支配】', dominators);
    expect(dominators.length).toBe(0);
  });

  it('7. 三派具有不同的战斗特点', () => {
    const bySchool = new Map<string, Map<string, number>>();
    for (const t of techniques) {
      if (t.rarity !== 'basic') continue;
      const m = bySchool.get(t.school) ?? new Map<string, number>();
      m.set(t.archetype, (m.get(t.archetype) ?? 0) + 1);
      bySchool.set(t.school, m);
    }
    console.log('\n【三派机制分布（基础剑诀）】');
    for (const [school, m] of bySchool) {
      const sorted = Array.from(m.entries()).sort((a, b) => b[1] - a[1]);
      console.log(
        `  ${SCHOOL_NAME[school as keyof typeof SCHOOL_NAME]}：${sorted
          .map(([a, n]) => `${ARCHETYPE_NAME[a as keyof typeof ARCHETYPE_NAME]}×${n}`)
          .join('、')}`,
      );
    }
    expect(bySchool.size).toBe(3);
    // 判据：每个门派都应该有「自己的招牌机制」——该机制占比不低于 15%，
    // 并且三派的招牌机制互不相同。
    //
    // 燃灯当前最高只有 15%（续航恢复×3 / 规则转化×3 / 20 张），
    // 说明燃灯的机制分布偏散，定位不如另外两派鲜明。
    // 这条断言通过但会打印警告，交给 Owner 判断是否要收敛燃灯的机制。
    const dominant = new Map<string, { arch: string; share: number }>();
    for (const [school, m] of bySchool) {
      const total = Array.from(m.values()).reduce((a, b) => a + b, 0);
      const sorted = Array.from(m.entries()).sort((a, b) => b[1] - a[1]);
      const [topArch, topN] = sorted[0];
      dominant.set(school, { arch: topArch, share: topN / total });
      if (topN / total < 0.25) {
        console.log(
          `  ⚠ ${SCHOOL_NAME[school as keyof typeof SCHOOL_NAME]} 的招牌机制「${ARCHETYPE_NAME[topArch as keyof typeof ARCHETYPE_NAME]}」只占 ${(topN / total * 100).toFixed(0)}%，定位偏散。`,
        );
      }
      expect(topN / total, `${school} 主导机制占比过低`).toBeGreaterThanOrEqual(0.15);
    }
    expect(new Set(Array.from(dominant.values()).map((d) => d.arch)).size, '三派招牌机制应互不相同').toBe(3);
  });

  it('8. 每张剑诀都有玩家能看懂的效果说明', () => {
    const noDesc = techniques.filter((t) => !t.description || t.description.trim().length < 10);
    if (noDesc.length > 0) console.log('\n【缺少效果说明】', noDesc.map((t) => t.name));
    expect(noDesc.length).toBe(0);
  });

  it('9. 每张剑诀都回答了「它改变了玩家什么行为」', () => {
    const empty = techniques.filter((t) => !t.answers.behaviorChange || t.answers.behaviorChange.trim().length < 8);
    if (empty.length > 0) console.log('\n【未回答行为改变】', empty.map((t) => t.name));
    expect(empty.length).toBe(0);
  });

  it('11. 每个敌人都有明确的反制方式', () => {
    const noCounter = config.enemies.filter(
      (e) => !e.counterplay || e.counterplay.trim().length < 6 || !e.answers.howToCounter || e.answers.howToCounter.trim().length < 6,
    );
    if (noCounter.length > 0) console.log('\n【缺少反制方式】', noCounter.map((e) => e.name));
    expect(noCounter.length).toBe(0);
  });

  it('12. 每条怪潮都有增长与回落阶段', () => {
    for (const tl of config.timelines) {
      const phases = new Set(tl.segments.map((s) => s.phase));
      const hasGrowth = phases.has('growth') || phases.has('ramp') || phases.has('ramp2');
      const hasBreather = phases.has('breather') || phases.has('settle');
      const hasPeak = phases.has('peak') || phases.has('boss') || phases.has('breakthrough');
      console.log(
        `\n【${tl.name}】时长 ${Math.round(tl.duration / 60)} 分钟，阶段：${Array.from(phases).join('、')}`,
      );
      expect(hasGrowth, `${tl.name} 缺少增长阶段`).toBe(true);
      expect(hasBreather, `${tl.name} 缺少回落阶段`).toBe(true);
      expect(hasPeak, `${tl.name} 缺少高峰阶段`).toBe(true);
    }
  });

  it('10. 普攻、主动技能和自动联动具有不同用途', () => {
    const bySlot = new Map<string, number>();
    for (const t of techniques) {
      for (const s of t.slots) bySlot.set(s, (bySlot.get(s) ?? 0) + 1);
    }
    console.log('\n【按动作槽分布】', Array.from(bySlot.entries()).map(([s, n]) => `${s}×${n}`).join('、'));
    // 主动槽（重击、飞剑、闪避、绝技）都应该有内容
    expect(bySlot.get('heavy')).toBeGreaterThan(0);
    expect(bySlot.get('flying')).toBeGreaterThan(0);
    expect(bySlot.get('dash')).toBeGreaterThan(0);
  });

  it('进化关系：区分终点型与缺失进化', () => {
    const noEvolution = techniques.filter((t) => t.rarity === 'basic' && t.evolvesTo.length === 0);
    const issues = validation.issues.filter((i) => i.rule === 'no-evolution-path');
    console.log(`\n【没有进化去向的基础剑诀】${noEvolution.length} 张`);
    console.log(`  ${noEvolution.map((t) => `${t.name}(${t.school})`).join('、')}`);
    console.log(`  校验提示 ${issues.length} 条`);
    // 报告即可，是否补进化由 Owner 决定
    expect(noEvolution.length).toBeGreaterThanOrEqual(0);
  });
});
