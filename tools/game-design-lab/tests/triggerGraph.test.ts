import { describe, expect, it } from 'vitest';
import {
  analyzeTriggerGraph,
  buildTriggerGraph,
  classifyCycle,
  cyclicComponents,
  enumerateCycles,
  hasHardBound,
  outputsOf,
} from '../src/lib/triggerGraph';
import type { ComboDefinition, Technique, TriggerEvent } from '../src/types/domain';

function makeTechnique(id: string, overrides: Partial<Technique> = {}): Technique {
  return {
    id,
    name: id,
    school: 'returnEdge',
    schools: ['returnEdge'],
    rarity: 'basic',
    level: 1,
    status: 'candidate',
    archetype: 'echo',
    slots: ['light'],
    triggerEvent: 'onHit',
    triggerCondition: 'always',
    triggerChance: 1,
    loopGuard: { cooldown: 0, maxPerCast: 0, consumesResource: false, allowBackEdge: true },
    damageMult: 1,
    baseDamage: 0,
    duration: 0,
    range: 100,
    attackCount: 1,
    maxTargets: 0,
    maxStacks: 0,
    pierce: 0,
    bounces: 0,
    pulses: 0,
    evolvesTo: [],
    evolvesFrom: [],
    comboRequires: [],
    conflictsWith: [],
    triggers: [],
    tags: [],
    visual: { tintSchool: 'returnEdge', motion: 'crescent', description: '', occludesHero: false },
    audio: '',
    description: '',
    designIntent: '',
    risks: '',
    answers: {
      behaviorChange: 'a',
      whyChoose: 'b',
      howToObserve: 'c',
      synergy: 'd',
      weakness: 'e',
      balanceRisk: 'f',
    },
    notes: '',
    ...overrides,
  };
}

/** 两个互相以 onHit 触发、且都造成伤害的剑诀 → 隐式双向边 + 各自的自环。 */
function mutualPair(a: Partial<Technique>, b: Partial<Technique>): Technique[] {
  return [
    makeTechnique('A', { triggerEvent: 'onHit', damageMult: 1, ...a }),
    makeTechnique('B', { triggerEvent: 'onHit', damageMult: 1, ...b }),
  ];
}

/**
 * 纯显式边构成的双向环：没有伤害 → 不产生任何隐式边，也没有自环。
 * 用于干净地测试「环上节点的约束决定风险等级」。
 */
function explicitPair(a: Partial<Technique>, b: Partial<Technique>): Technique[] {
  return [
    makeTechnique('A', { triggers: ['B'], damageMult: 0, triggerEvent: 'onCast', ...a }),
    makeTechnique('B', { triggers: ['A'], damageMult: 0, triggerEvent: 'onCast', ...b }),
  ];
}

const NO_COMBOS: ComboDefinition[] = [];

describe('outputsOf 推导规则', () => {
  it('有伤害才产生命中类事件', () => {
    expect(outputsOf(makeTechnique('x', { damageMult: 1 }))).toEqual(
      expect.arrayContaining(['onHit', 'onCrit', 'onKill']),
    );
    const noDamage = makeTechnique('y', { damageMult: 0, baseDamage: 0 });
    expect(outputsOf(noDamage)).not.toContain('onHit');
  });

  it('固定伤害同样算有伤害', () => {
    expect(outputsOf(makeTechnique('z', { damageMult: 0, baseDamage: 20 }))).toContain('onHit');
  });

  it('穿透与多段产生投射物事件', () => {
    expect(outputsOf(makeTechnique('p', { pierce: 1 }))).toContain('onProjectileHit');
    expect(outputsOf(makeTechnique('q', { attackCount: 3 }))).toContain('onProjectileHit');
    expect(outputsOf(makeTechnique('r', { pierce: 2 }))).toContain('onPierce');
  });

  it('区域与持续产生进入事件', () => {
    expect(outputsOf(makeTechnique('s', { archetype: 'zone' }))).toContain('onEnemyEnter');
    expect(outputsOf(makeTechnique('t', { duration: 2 }))).toContain('onEnemyEnter');
  });

  it('组合技产生阵型事件', () => {
    const dual = makeTechnique('u', { rarity: 'dual', schools: ['returnEdge', 'thunder'] });
    expect(outputsOf(dual)).toContain('onFormation');
  });
});

describe('循环分类', () => {
  it('无任何约束的互相触发 = 危险循环', () => {
    const techniques = mutualPair({}, {});
    const analysis = analyzeTriggerGraph(techniques, NO_COMBOS);
    expect(analysis.cycleStats.dangerous).toBeGreaterThan(0);
    expect(analysis.cycleStats.dangerousOrBoundedExists).toBe(true);
    const dangerous = analysis.cycles.filter((c) => c.risk === 'dangerous');
    expect(dangerous.length).toBeGreaterThan(0);
    expect(dangerous[0].estimatedMaxLoops).toBe(Infinity);
  });

  it('只有冷却 = 受限循环（不是安全，也不是危险）', () => {
    const techniques = explicitPair(
      { loopGuard: { cooldown: 2, maxPerCast: 0, consumesResource: false, allowBackEdge: true } },
      {},
    );
    const analysis = analyzeTriggerGraph(techniques, NO_COMBOS);
    expect(analysis.cycleStats.dangerous).toBe(0);
    expect(analysis.cycleStats.bounded).toBeGreaterThan(0);
    const bounded = analysis.cycles.find((c) => c.risk === 'bounded')!;
    expect(bounded.boundedBy.some((b) => b.reason.includes('冷却'))).toBe(true);
  });

  it('单次出招上限 = 合法循环', () => {
    const techniques = explicitPair(
      { loopGuard: { cooldown: 0, maxPerCast: 1, consumesResource: false, allowBackEdge: true } },
      {},
    );
    const analysis = analyzeTriggerGraph(techniques, NO_COMBOS);
    expect(analysis.cycleStats.dangerous).toBe(0);
    expect(analysis.cycleStats.bounded).toBe(0);
    expect(analysis.cycleStats.dangerousOrBoundedExists).toBe(false);
    const safe = analysis.cycles.find((c) => c.risk === 'safe')!;
    expect(safe.estimatedMaxLoops).toBe(1);
  });

  it('消耗资源 = 合法循环', () => {
    const techniques = explicitPair(
      { loopGuard: { cooldown: 0, maxPerCast: 0, consumesResource: true, allowBackEdge: true } },
      {},
    );
    const analysis = analyzeTriggerGraph(techniques, NO_COMBOS);
    expect(analysis.cycleStats.dangerousOrBoundedExists).toBe(false);
    expect(analysis.cycles.every((c) => c.risk === 'safe')).toBe(true);
  });

  it('禁止回边 = 合法循环', () => {
    const techniques = explicitPair(
      { loopGuard: { cooldown: 0, maxPerCast: 0, consumesResource: false, allowBackEdge: false } },
      {},
    );
    const analysis = analyzeTriggerGraph(techniques, NO_COMBOS);
    expect(analysis.cycleStats.dangerousOrBoundedExists).toBe(false);
    expect(analysis.cycles.every((c) => c.risk === 'safe')).toBe(true);
  });

  it('环上只要有一个节点带硬约束，整环即为合法', () => {
    const techniques = explicitPair(
      {},
      { loopGuard: { cooldown: 0, maxPerCast: 2, consumesResource: false, allowBackEdge: true } },
    );
    const graph = buildTriggerGraph(techniques, NO_COMBOS);
    const paths = enumerateCycles(graph).paths;
    expect(paths.length).toBeGreaterThan(0);
    for (const p of paths) {
      expect(classifyCycle(p, graph).risk).toBe('safe');
    }
  });

  it('有伤害且以命中事件触发的剑诀会自带隐式自环', () => {
    // 这是一个真实存在的设计陷阱：自环同样可能无限触发，必须被报出来。
    const techniques = mutualPair(
      { loopGuard: { cooldown: 0, maxPerCast: 1, consumesResource: false, allowBackEdge: true } },
      {},
    );
    const analysis = analyzeTriggerGraph(techniques, NO_COMBOS);
    // A 的自环被自己的上限约束，但 B 的自环没有任何约束 → 仍然危险。
    expect(analysis.cycleStats.dangerousOrBoundedExists).toBe(true);
    const selfLoops = analysis.cycles.filter((c) => c.path.length === 2);
    expect(selfLoops.some((c) => c.path[0] === 'B' && c.risk === 'dangerous')).toBe(true);
  });

  it('自环也会被识别', () => {
    const self = makeTechnique('S', {
      triggerEvent: 'onHit',
      damageMult: 1,
      loopGuard: { cooldown: 0, maxPerCast: 0, consumesResource: false, allowBackEdge: true },
    });
    const analysis = analyzeTriggerGraph([self], NO_COMBOS);
    expect(analysis.cycleStats.anyCycleExists).toBe(true);
    expect(analysis.cycleStats.dangerous).toBeGreaterThan(0);
    const selfCycle = analysis.cycles.find((c) => c.path.length === 2);
    expect(selfCycle?.path).toEqual(['S', 'S']);
  });

  it('显式 triggers 构成的危险循环', () => {
    const techniques = [
      makeTechnique('A', { triggers: ['B'], damageMult: 0, triggerEvent: 'onCast' }),
      makeTechnique('B', { triggers: ['A'], damageMult: 0, triggerEvent: 'onCast' }),
    ];
    const analysis = analyzeTriggerGraph(techniques, NO_COMBOS);
    expect(analysis.cycleStats.dangerous).toBeGreaterThan(0);
  });

  it('无环图不产生任何循环', () => {
    const techniques = [
      makeTechnique('A', { triggers: ['B'], damageMult: 0, triggerEvent: 'onCast' }),
      makeTechnique('B', { damageMult: 0, triggerEvent: 'onCast' }),
    ];
    const analysis = analyzeTriggerGraph(techniques, NO_COMBOS);
    expect(analysis.cycles).toEqual([]);
    expect(analysis.cycleStats.anyCycleExists).toBe(false);
    expect(analysis.cycleStats.dangerousOrBoundedExists).toBe(false);
  });

  it('不把自环重复计入：同一环的不同旋转只保留一条', () => {
    const techniques = mutualPair({}, {});
    const graph = buildTriggerGraph(techniques, NO_COMBOS);
    const { paths } = enumerateCycles(graph);
    const keys = paths.map((p) => p.slice(0, -1).sort().join('|'));
    expect(new Set(keys).size).toBe(keys.length);
  });
});

describe('危险循环判定是精确的（不因枚举截断漏报）', () => {
  it('危险 / 受限循环恰好是「无硬约束」诱导子图上的环', () => {
    const techniques: Technique[] = [
      // 无硬约束的三个节点，互相触发 → 危险环
      makeTechnique('U1', { triggerEvent: 'onHit', damageMult: 1 }),
      makeTechnique('U2', { triggerEvent: 'onHit', damageMult: 1 }),
      // 有硬约束的节点参与同一个大环
      makeTechnique('H1', {
        triggerEvent: 'onHit',
        damageMult: 1,
        loopGuard: { cooldown: 0, maxPerCast: 1, consumesResource: false, allowBackEdge: true },
      }),
    ];
    const graph = buildTriggerGraph(techniques, NO_COMBOS);

    const unbounded = [...graph.nodes.values()].filter((n) => !hasHardBound(n)).map((n) => n.id);
    expect(unbounded.sort()).toEqual(['U1', 'U2']);

    const safety = enumerateCycles(graph, { nodeFilter: (n) => !hasHardBound(n) });
    expect(safety.hasCycle).toBe(true);
    // 安全子图上的环必须全部落在无硬约束节点之间
    for (const p of safety.paths) {
      for (const id of p) expect(unbounded).toContain(id);
    }
  });

  it('即使明细枚举被截断，存在性结论依然可靠', () => {
    // 构造一个环很多的小图，把 maxCycles 压到 1
    const techniques = mutualPair({}, {});
    const graph = buildTriggerGraph(techniques, NO_COMBOS);
    const tiny = enumerateCycles(graph, { maxCycles: 1 });
    expect(tiny.paths.length).toBe(1);
    // 截断不影响 hasCycle
    expect(tiny.hasCycle).toBe(true);
  });

  it('强连通分量只返回含环分量', () => {
    const techniques: Technique[] = [
      makeTechnique('A', { triggers: ['B'], damageMult: 0, triggerEvent: 'onCast' }),
      makeTechnique('B', { triggers: ['A'], damageMult: 0, triggerEvent: 'onCast' }),
      makeTechnique('C', { triggers: ['A'], damageMult: 0, triggerEvent: 'onCast' }),
    ];
    const graph = buildTriggerGraph(techniques, NO_COMBOS);
    const comps = cyclicComponents(graph);
    expect(comps).toHaveLength(1);
    expect(comps[0].sort()).toEqual(['A', 'B']);
  });

  it('规模为 1 但有自环的分量也算含环', () => {
    const self = makeTechnique('S', { triggerEvent: 'onHit', damageMult: 1 });
    const graph = buildTriggerGraph([self], NO_COMBOS);
    expect(cyclicComponents(graph)).toEqual([['S']]);
  });

  it('单个起点耗尽预算不会让其余起点的环消失', () => {
    // 回归测试。旧实现：最小 ID 起点的 DFS 吃光预算后直接退出外层循环，
    // 导致同一个强连通分量里其余起点上的环一条都枚举不出来。
    // 这里把扇出很大的 a1 和带自环的 z9 放进同一个强连通分量：
    // a1 排在最前面且很快耗尽单起点预算，z9 的自环必须仍然能被发现。
    const fanout = ['d1', 'd2', 'd3', 'd4', 'd5', 'd6', 'd7', 'd8'];
    const techniques: Technique[] = [
      makeTechnique('a1', {
        triggerEvent: 'onCast',
        damageMult: 0,
        triggers: [...fanout, 'z9'],
      }),
      ...fanout.map((id) =>
        makeTechnique(id, { triggerEvent: 'onCast', damageMult: 0, triggers: ['a1'] }),
      ),
      // 自环：有伤害 + 以 onHit 触发；同时与 a1 互连，保证落在同一分量里
      makeTechnique('z9', { triggerEvent: 'onHit', damageMult: 1, triggers: ['a1'] }),
    ];
    const graph = buildTriggerGraph(techniques, NO_COMBOS);

    // 确认前提：a1 与 z9 确实在同一强连通分量
    const comps = cyclicComponents(graph);
    const shared = comps.find((c) => c.includes('a1') && c.includes('z9'));
    expect(shared, '测试前提不成立：a1 与 z9 不在同一分量').toBeDefined();

    const result = enumerateCycles(graph, { maxCycles: 200, perStartBudget: 2 });

    expect(result.hasCycle).toBe(true);
    expect(result.truncated).toBe(true); // a1 确实耗尽了预算
    // 关键断言：a1 耗尽预算后，z9 的自环仍然被枚举出来
    expect(result.paths.some((p) => p[0] === 'z9' && p.length === 2)).toBe(true);
  });
});

describe('组合技节点', () => {
  it('recursive 为 false 的组合技带硬约束', () => {
    const combo: ComboDefinition = {
      id: 'c1',
      name: '组合技一',
      schools: ['returnEdge', 'thunder'],
      requiredSlots: ['flying'],
      status: 'candidate',
      entry: '',
      telegraph: '',
      impact: '',
      finisher: '',
      tacticalUse: '',
      shape: 'ring',
      radius: 100,
      length: 0,
      damage: 100,
      pulses: 1,
      pulseInterval: 0.5,
      cooldown: 6,
      recursive: false,
      techniques: ['A'],
      notes: '',
    };
    const techniques = [makeTechnique('A', { triggers: ['c1'], damageMult: 0, triggerEvent: 'onCast' })];
    const graph = buildTriggerGraph(techniques, [combo]);
    const node = graph.nodes.get('combo:c1')!;
    expect(hasHardBound(node)).toBe(true);
  });

  it('recursive 为 true 的组合技没有硬约束，参与危险循环时会被报出', () => {
    const combo: ComboDefinition = {
      id: 'c1',
      name: '组合技一',
      schools: ['returnEdge', 'thunder'],
      requiredSlots: ['flying'],
      status: 'candidate',
      entry: '',
      telegraph: '',
      impact: '',
      finisher: '',
      tacticalUse: '',
      shape: 'ring',
      radius: 100,
      length: 0,
      damage: 100,
      pulses: 1,
      pulseInterval: 0.5,
      cooldown: 0,
      recursive: true,
      techniques: ['A'],
      notes: '',
    };
    const techniques = [makeTechnique('A', { triggers: ['c1'], damageMult: 0, triggerEvent: 'onCast' })];
    const analysis = analyzeTriggerGraph(techniques, [combo]);
    expect(analysis.cycleStats.dangerousOrBoundedExists).toBe(true);
  });
});

describe('触发事件枚举覆盖', () => {
  it('outputsOf 返回的都是合法触发事件', () => {
    const legal: TriggerEvent[] = [
      'onCast', 'onHit', 'onFinisher', 'onKill', 'onCrit', 'onDashStart', 'onDashEnd',
      'onDodge', 'onProjectileHit', 'onPierce', 'onUlt', 'onHurt', 'onLowHp', 'onMarked',
      'onBurning', 'onPeriodic', 'onFormation', 'onEnemyEnter',
    ];
    const t = makeTechnique('x', { damageMult: 1, pierce: 3, duration: 2, rarity: 'dual' });
    for (const ev of outputsOf(t)) expect(legal).toContain(ev);
  });
});
