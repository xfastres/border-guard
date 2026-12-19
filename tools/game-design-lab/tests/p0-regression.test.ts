/**
 * P0 统计正确性回归测试。
 *
 * 这些测试的预期值都是**手工算出来的独立答案**，不是调用生产代码算出来的。
 * 任何一条断言失败都意味着统计逻辑有错，不能通过修改预期值来让它通过。
 */

import { describe, expect, it } from 'vitest';
import {
  goalOutcome,
  goalSummary,
  isComparableForTimeRanking,
  metricOf,
  sceneGoalOf,
  fightEndOf,
  isSuccess,
  validityBreakdown,
  validValues,
} from '../src/lib/metrics';
import { buildPairs, pairingPlan } from '../src/lib/pairing';
import { detectRunIdentity, parseCsv } from '../src/lib/parsers';
import type { TrialRecord } from '../src/types/domain';

/** 构造一条最小的 INK TRIAL 记录。 */
function inkTrial(over: Partial<TrialRecord> = {}): TrialRecord {
  return {
    source: 'test',
    dataVersion: 'test-commit',
    gameVersion: 'test',
    seed: 1,
    preset: 1,
    presetName: '回锋',
    mode: 0,
    modeName: '仅连斩',
    ticks: 300,
    kills: 100,
    seconds: 10,
    clear: 10,
    damage: 1000,
    lightDamage: 1000,
    heavyCasts: 0,
    flyingCasts: 0,
    packSize: 100,
    packLabel: '固定 100 敌',
    schools: ['returnEdge'],
    extra: {},
    importedAt: 0,
    isFixture: false,
    ...over,
  };
}

/** 构造一条批量平衡记录。 */
function balance(over: Partial<TrialRecord> = {}): TrialRecord {
  return {
    ...inkTrial({
      shape: 'balance-v2',
      seconds: 5,
      clear: 0,
      end: 'timeout',
      success: 'clear',
      ...over,
    }),
  };
}

const mean = (v: number[]) => (v.length === 0 ? NaN : v.reduce((a, b) => a + b, 0) / v.length);

/* ───────────────────────── P0-01 清场失败导致平均清场时间错误 ───────────────────────── */

describe('P0-01 清场失败不得以 0 秒参与均值', () => {
  it('场景A：一局成功 6 秒 + 一局失败 0 秒', () => {
    const records = [inkTrial({ seconds: 6, clear: 6 }), inkTrial({ seconds: 9, clear: 0 })];

    const out = goalOutcome(records, 'clear');
    expect(out.n).toBe(2); // 总局数 2
    expect(out.successN).toBe(1); // 清场成功 1
    expect(out.successRate).toBeCloseTo(0.5, 10); // 成功率 50%
    expect(mean(out.successTimes)).toBeCloseTo(6, 10); // 成功局平均 6 秒
    expect(out.successTimes.length).toBe(1); // 有效清场时间样本 1

    // 失败那一局的清场时间是「未达成前提」，不是 0
    expect(metricOf(records[1], 'clear').kind).toBe('not-cleared');
    expect(Number.isNaN(metricOf(records[1], 'clear').value)).toBe(true);

    // 有效样本只有 1 个，不是 2 个
    expect(validValues(records, 'clear')).toEqual([6]);
  });

  it('场景B：全部失败时不得展示 0 秒清场', () => {
    const records = [inkTrial({ seconds: 9, clear: 0 }), inkTrial({ seconds: 8, clear: 0 })];

    const out = goalOutcome(records, 'clear');
    expect(out.successRate).toBe(0); // 成功率 0%
    expect(out.successTimes).toEqual([]); // 没有任何有效清场时间
    expect(Number.isNaN(mean(out.successTimes))).toBe(true); // 平均清场时间不可用

    const b = validityBreakdown(records, 'clear');
    expect(b.total).toBe(2);
    expect(b.valid).toBe(0);
    expect(b.notCleared).toBe(2);
    expect(b.missing).toBe(0); // 不是数据缺失，是确实没清场
  });

  it('场景C：区分未清场、数据缺失、字段不适用、真实有效数值', () => {
    const records = [
      inkTrial({ seconds: 6, clear: 6 }), // 真实有效数值
      inkTrial({ seconds: 9, clear: 0 }), // 未清场（INK TRIAL 失败：结局未知）
      balance({ scene: 'boss', success: 'boss', end: 'boss', seconds: 7 }), // 字段不适用（boss 没有清场时间）
      // 数据缺失：结局是 clear（达成了目标），但清场时间与战斗时长都是 0 —— 记录本身不完整
      balance({ scene: 'dense', success: 'clear', end: 'clear', seconds: 0, clear: 0 }),
    ];

    const b = validityBreakdown(records, 'clear');
    expect(b.total).toBe(4);
    expect(b.valid).toBe(1);
    expect(b.notCleared).toBe(1);
    expect(b.notApplicable).toBe(1);
    expect(b.missing).toBe(1);
  });

  it('结局未知（INK TRIAL 失败）算「未清场」，不算「数据缺失」', () => {
    // INK TRIAL 失败时没有 end 列，我们知道它没清场，但不知道是阵亡还是超时。
    // 这属于「未达成前提」，不是数据缺失。
    const r = inkTrial({ seconds: 9, clear: 0 });
    expect(fightEndOf(r)).toBeUndefined();
    expect(metricOf(r, 'clear').kind).toBe('not-cleared');
  });

  it('旧实现会把失败局算成 0 秒（证明这是回归测试而非同义反复）', () => {
    const records = [inkTrial({ seconds: 6, clear: 6 }), inkTrial({ seconds: 9, clear: 0 })];
    // 旧做法：只过滤非有限数字 → [6, 0]，均值 3 秒
    const naive = records.map((r) => r.clear).filter((v) => Number.isFinite(v));
    expect(mean(naive)).toBeCloseTo(3, 10);
    // 新做法：只取真正清场的 → [6]，均值 6 秒
    expect(mean(validValues(records, 'clear'))).toBeCloseTo(6, 10);
  });
});

/* ───────────────────────── P0-03 Boss 和生存场景成功率错误 ───────────────────────── */

describe('P0-03 不同场景目标使用各自的成功率', () => {
  it('100 局 Boss 全部击杀 → 击杀成功率 100%', () => {
    const records = Array.from({ length: 100 }, (_, i) =>
      balance({ seed: i, scene: 'boss', success: 'boss', end: 'boss', seconds: 8, clear: 0 }),
    );
    const out = goalOutcome(records, 'boss');
    expect(out.n).toBe(100);
    expect(out.successN).toBe(100);
    expect(out.successRate).toBeCloseTo(1, 10);
    // 旧实现用 clear > 0 判定，Boss 击杀时 clear 是 0，会得出 0% 的错误结论
    expect(records.every((r) => r.clear === 0)).toBe(true);
  });

  it('100 局生存场景全部存活 → 生存成功率 100%', () => {
    const records = Array.from({ length: 100 }, (_, i) =>
      balance({ seed: i, scene: 'trickle', success: 'survive', end: 'survived', seconds: 12, clear: 0 }),
    );
    const out = goalOutcome(records, 'survive');
    expect(out.n).toBe(100);
    expect(out.successRate).toBeCloseTo(1, 10);
  });

  it('清场成功率的分母只包含清场目标的对局', () => {
    const records = [
      balance({ seed: 1, scene: 'dense', success: 'clear', end: 'clear', seconds: 3, clear: 3 }),
      balance({ seed: 2, scene: 'dense', success: 'clear', end: 'timeout', seconds: 12 }),
      balance({ seed: 3, scene: 'boss', success: 'boss', end: 'boss', seconds: 8 }),
      balance({ seed: 4, scene: 'trickle', success: 'survive', end: 'survived', seconds: 12 }),
    ];

    const clear = goalOutcome(records, 'clear');
    expect(clear.n).toBe(2); // 只有两局是清场目标
    expect(clear.successRate).toBeCloseTo(0.5, 10);

    const boss = goalOutcome(records, 'boss');
    expect(boss.n).toBe(1);
    expect(boss.successRate).toBeCloseTo(1, 10);

    const survive = goalOutcome(records, 'survive');
    expect(survive.n).toBe(1);
    expect(survive.successRate).toBeCloseTo(1, 10);
  });

  it('玩家死亡率与超时失败率跨全部记录统计', () => {
    const records = [
      balance({ seed: 1, scene: 'dense', success: 'clear', end: 'clear', seconds: 3, clear: 3 }),
      balance({ seed: 2, scene: 'dense', success: 'clear', end: 'death', seconds: 4 }),
      balance({ seed: 3, scene: 'boss', success: 'boss', end: 'timeout', seconds: 12 }),
      balance({ seed: 4, scene: 'trickle', success: 'survive', end: 'survived', seconds: 12 }),
    ];
    const s = goalSummary(records);
    expect(s.total).toBe(4);
    expect(s.deathRate).toBeCloseTo(0.25, 10);
    expect(s.timeoutRate).toBeCloseTo(0.25, 10);
  });

  it('不同目标的对局不能混在一起按时间排名', () => {
    const clearOnly = [balance({ scene: 'dense', success: 'clear', end: 'clear', clear: 3, seconds: 3 })];
    const mixed = [
      balance({ scene: 'dense', success: 'clear', end: 'clear', clear: 3, seconds: 3 }),
      balance({ scene: 'boss', success: 'boss', end: 'boss', seconds: 8 }),
    ];
    expect(isComparableForTimeRanking(clearOnly)).toBe(true);
    expect(isComparableForTimeRanking(mixed)).toBe(false);
  });

  it('Boss 场景的清场时间被标记为不适用，而不是 0', () => {
    const r = balance({ scene: 'boss', success: 'boss', end: 'boss', seconds: 8, clear: 0 });
    expect(sceneGoalOf(r)).toBe('boss');
    expect(fightEndOf(r)).toBe('boss');
    expect(isSuccess(r)).toBe(true);
    expect(metricOf(r, 'clear').kind).toBe('not-applicable');
  });
});

/* ───────────────────────── P0-02 构筑配对比较错误 ───────────────────────── */

describe('P0-02 配对条件随比较维度动态确定', () => {
  const mk = (seed: number, preset: number, strategy: string, seconds: number, aim = 'auto') =>
    balance({
      seed,
      preset,
      strategy,
      aim,
      scene: 'dense',
      success: 'clear',
      end: 'clear',
      seconds,
      clear: seconds,
      modeName: strategy,
    });

  it('比较不同构筑时，preset 是被比较变量，不参与配对键', () => {
    const plan = pairingPlan('preset');
    expect(plan.vary).toBe('preset');
    expect(plan.holdConstant).not.toContain('preset');
    expect(plan.holdConstant).toContain('seed');
    expect(plan.holdConstant).toContain('strategy');

    const a = [mk(1, 1, 'slash', 5), mk(2, 1, 'slash', 6)];
    const b = [mk(1, 2, 'slash', 4), mk(2, 2, 'slash', 7)];
    const res = buildPairs(a, b, 'clear', 'preset');
    expect(res.pairs).toBe(2);
    expect(res.a).toEqual([5, 6]);
    expect(res.b).toEqual([4, 7]);
    expect(res.usable).toBe(true);
  });

  it('旧的固定配对键 `${seed}|${preset}` 在比较构筑时一对都配不上', () => {
    const a = [mk(1, 1, 'slash', 5)];
    const b = [mk(1, 2, 'slash', 4)];
    const oldKey = (r: TrialRecord) => `${r.seed}|${r.preset}`;
    expect(oldKey(a[0])).not.toBe(oldKey(b[0]));
    // 新逻辑能配上
    expect(buildPairs(a, b, 'clear', 'preset').pairs).toBe(1);
  });

  it('比较不同操作策略时，aim 属于策略本身，不作为固定条件', () => {
    const plan = pairingPlan('strategy');
    expect(plan.vary).toBe('strategy');
    expect(plan.holdConstant).not.toContain('aim');
    expect(plan.holdConstant).toContain('preset');

    // slash 的 aim 是 auto，cast 的 aim 是 facing；要求 aim 一致会一对都配不上
    const a = [mk(1, 1, 'slash', 5, 'auto')];
    const b = [mk(1, 1, 'cast', 4, 'facing')];
    const res = buildPairs(a, b, 'clear', 'strategy');
    expect(res.pairs).toBe(1);
  });

  it('比较不同版本时，version 是被比较变量', () => {
    const plan = pairingPlan('version');
    expect(plan.vary).toBe('version');
    expect(plan.holdConstant).not.toContain('version');

    const a = [mk(1, 1, 'slash', 5)];
    const b = [{ ...mk(1, 1, 'slash', 4), dataVersion: 'other-commit' }];
    const res = buildPairs(a, b, 'clear', 'version');
    expect(res.pairs).toBe(1);
  });

  it('重复样本不会静默覆盖，全部被排除并报告', () => {
    const a = [mk(1, 1, 'slash', 5), mk(1, 1, 'slash', 5.5)];
    const b = [mk(1, 2, 'slash', 4)];
    const res = buildPairs(a, b, 'clear', 'preset');

    expect(res.duplicatesA.length).toBe(1);
    expect(res.duplicatesA[0].count).toBe(2);
    expect(res.duplicateExcluded).toBe(2);
    expect(res.pairs).toBe(0);
    expect(res.usable).toBe(false);
    expect(res.exclusions.some((e) => e.reason.includes('重复运行'))).toBe(true);
  });

  it('未配对样本与排除原因都被报告', () => {
    const a = [mk(1, 1, 'slash', 5), mk(2, 1, 'slash', 6), mk(3, 1, 'slash', 7)];
    const b = [mk(1, 2, 'slash', 4)]; // 只有种子 1 能配对
    const res = buildPairs(a, b, 'clear', 'preset');

    expect(res.rawA).toBe(3);
    expect(res.rawB).toBe(1);
    expect(res.pairs).toBe(1);
    expect(res.unpairedA).toBe(2);
    expect(res.exclusions.length).toBeGreaterThan(0);
  });

  it('没有有效配对时给出明确原因', () => {
    const a = [mk(1, 1, 'slash', 5)];
    const b = [{ ...mk(9, 2, 'slash', 4) }]; // 种子不同，配不上
    const res = buildPairs(a, b, 'clear', 'preset');
    expect(res.usable).toBe(false);
    expect(res.unusableReason).toBeTruthy();
  });

  it('失败局不进入清场时间配对，并标注选择性偏差', () => {
    const a = [
      mk(1, 1, 'slash', 5),
      balance({ seed: 2, preset: 1, strategy: 'slash', scene: 'dense', success: 'clear', end: 'timeout', seconds: 12 }),
    ];
    const b = [mk(1, 2, 'slash', 4), mk(2, 2, 'slash', 4)];
    const res = buildPairs(a, b, 'clear', 'preset');

    expect(res.invalidA).toBe(1);
    expect(res.pairs).toBe(1);
    expect(res.selectionBias).toBeTruthy();
  });
});

/* ───────────────────────── P0-05 游戏版本识别错误 ───────────────────────── */

describe('P0-05 版本识别不得混淆运行编号与提交 SHA', () => {
  const REAL_LOG_NAME = 'ink-smoke-run-50204349908-542220721f9d12a227f1d00050e73b2533199666.log';
  // Actions 日志开头有 runner 自身仓库的 Commit 行，四份日志完全相同。
  const RUNNER_NOISE = 'smoke\tUNKNOWN STEP\t2026-12-18T01:49:31.6758255Z Commit: b8a594ea514ff44cadb5342986c68b1eac6e22ed\n';

  it('把 Actions 运行编号和提交 SHA 分开', () => {
    const id = detectRunIdentity(REAL_LOG_NAME, RUNNER_NOISE);
    expect(id.actionsRunId).toBe('50204349908');
    expect(id.gameCommit).toBe('542220721f9d12a227f1d00050e73b2533199666');
    // 关键：运行编号绝不能被当成提交 SHA
    expect(id.gameCommit).not.toBe('50204349908');
    expect(id.gameCommit).not.toContain('50204349908');
  });

  it('不会把 runner 自身的 Commit 行当成游戏版本', () => {
    const id = detectRunIdentity(REAL_LOG_NAME, RUNNER_NOISE);
    expect(id.gameCommit).not.toBe('b8a594ea514ff44cadb5342986c68b1eac6e22ed');
  });

  it('run-manifest.json 的 git_commit 优先', () => {
    const manifest = '{"schema_version":3,"git_commit":"2578126dc51d1572b8b11c826fc295fb2d21c1f6","run_id":"20261218T043046Z","godot_version":"4.7.2"}';
    const id = detectRunIdentity('run-manifest.json', manifest);
    expect(id.gameCommit).toBe('2578126dc51d1572b8b11c826fc295fb2d21c1f6');
    expect(id.dataSchemaVersion).toBe(3);
    expect(id.godotVersion).toBe('4.7.2');
    expect(id.batchRunId).toBe('20261218T043046Z');
  });

  it('无法识别时留空而不是猜测', () => {
    const id = detectRunIdentity('mystery.csv', 'a,b,c\n1,2,3');
    expect(id.gameCommit).toBeUndefined();
    expect(id.actionsRunId).toBeUndefined();
  });
});

/* ───────────────────────── P0-06 真实批量模拟数据兼容性 ───────────────────────── */

describe('P0-06 schema 3 真实数据', () => {
  const V3_HEADER =
    'schema,id,seed,preset,scene,fixture,strategy,aim,success,frames,combat_s,hitstop_s,end,kills,peak,damage,taken,damage_light,damage_heavy,damage_dash,damage_flying,damage_ult,damage_net,damage_garden,damage_fault,damage_chain,damage_echo,damage_burn,damage_ring,damage_lotus,auto_light,auto_heavy,auto_flying,light_casts,heavy_casts,flying_casts,light_auto,heavy_auto,flying_auto,light_whiff,heavy_whiff,flying_whiff,heavy_idle_s,flying_idle_s,formation_casts,first_formation_s,formation_gap_s,formation_gaps,proj_peak,fx_peak';
  const V3_ROW =
    '3,20261217:1:dense:slash,20261217,1,dense,0,slash,auto,clear,156,2.300,0.300,clear,100,100,6426.003,8.000,4774.345,0.000,0.000,0.000,0.000,0.000,0.000,0.000,0.000,1651.656,0.000,0.000,0.000,4774.345,0.000,0.000,10,0,0,10,0,0,0.000,,,2.300,2.300,0,,,0,0,484';

  it('解析 schema 3 并拆分十三个伤害来源', () => {
    const result = parseCsv([V3_HEADER, V3_ROW].join('\n'), 'balance.csv');
    expect(result.failures).toEqual([]);
    const r = result.records[0];
    expect(r.shape).toBe('balance-v3');
    expect(r.damageChannels?.light).toBeCloseTo(4774.345, 3);
    expect(r.damageChannels?.echo).toBeCloseTo(1651.656, 3);
    expect(r.damageChannels?.heavy).toBe(0);
    // 十三列之和等于 damage
    const sum = Object.values(r.damageChannels ?? {}).reduce((a, b) => a + (b ?? 0), 0);
    expect(sum).toBeCloseTo(r.damage, 2);
    expect(r.lightDamage).toBeCloseTo(4774.345, 3);
    expect(r.autoChannels?.light).toBeCloseTo(4774.345, 3);
  });

  it('空单元格保持为「没有发生」，不是 0', () => {
    const result = parseCsv([V3_HEADER, V3_ROW].join('\n'), 'balance.csv');
    const r = result.records[0];
    expect(r.heavyWhiff).toBeUndefined();
    expect(r.flyingWhiff).toBeUndefined();
    expect(r.firstFormation).toBeUndefined();
    // 对比：施放且全中的 light_whiff 是 0，不是 undefined
    expect(r.lightWhiff).toBe(0);
  });

  it('字符串策略名被正确保留', () => {
    const result = parseCsv([V3_HEADER, V3_ROW].join('\n'), 'balance.csv');
    const r = result.records[0];
    expect(r.strategy).toBe('slash');
    expect(r.modeName).toBe('slash');
    expect(r.mode).toBe(-1);
  });

  it('schema 2 仍然可以解析（向后兼容）', () => {
    const v2Header =
      'schema,id,seed,preset,scene,fixture,strategy,aim,success,frames,combat_s,hitstop_s,end,kills,peak,damage,taken,light_damage,indirect_damage,light_casts,heavy_casts,flying_casts,light_auto,heavy_auto,flying_auto,light_whiff,heavy_whiff,flying_whiff,heavy_idle_s,flying_idle_s,formation_casts,first_formation_s,formation_gap_s,formation_gaps,proj_peak,fx_peak';
    const v2Row =
      '2,20261217:1:pack0:slash,20261217,1,pack0,0,slash,none,clear,412,6.87,0.42,clear,100,30,5820,0,5820,0,40,0,0,40,0,0,0.05,,,,,1,3.2,,0,12,8';
    const result = parseCsv([v2Header, v2Row].join('\n'), 'balance.csv');
    expect(result.failures).toEqual([]);
    expect(result.records[0].shape).toBe('balance-v2');
    expect(result.records[0].lightDamage).toBe(5820);
    expect(result.records[0].damageChannels).toBeUndefined();
  });
});
