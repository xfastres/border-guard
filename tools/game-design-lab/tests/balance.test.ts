import { describe, expect, it } from 'vitest';
import {
  BALANCE_COLUMNS,
  detectDataVersion,
  isBalanceRow,
  parseCsv,
  parseJson,
  toCsv,
} from '../src/lib/parsers';

/**
 * 注意：本地没有真实的 balance.csv（批量平衡属于另一位协作者的 CI 领域，
 * 本任务不触发该工作流）。这里的行是按 InkBench.WriteCsv 的列顺序手工构造的
 * **合成数据**，仅用于验证解析器行为，不代表任何真实战斗结果。
 */
const HEADER =
  'schema,id,seed,preset,scene,fixture,strategy,aim,success,frames,combat_s,hitstop_s,end,kills,peak,damage,taken,light_damage,indirect_damage,light_casts,heavy_casts,flying_casts,light_auto,heavy_auto,flying_auto,light_whiff,heavy_whiff,flying_whiff,heavy_idle_s,flying_idle_s,formation_casts,first_formation_s,formation_gap_s,formation_gaps,proj_peak,fx_peak';

// heavy_whiff / flying_whiff / heavy_idle_s / flying_idle_s / formation_gap_s 留空，
// 表示「没有发生」，不能被解析成 0。
const ROW_CLEAR =
  '2,20261217:1:pack0:slash,20261217,1,pack0,0,slash,none,clear,412,6.87,0.42,clear,100,30,5820,0,5820,0,40,0,0,40,0,0,0.05,,,,,1,3.2,,0,12,8';

const ROW_DEATH =
  '2,20261217:1:pack0:cast,20261217,1,pack0,0,cast,nearest,clear,720,12.00,0.90,death,63,52,4310,96,3900,410,35,12,9,35,0,9,0.11,0.25,0.33,1.4,0.8,0,,,0,20,15';

const ROW_FIXTURE =
  '2,20261217:2:lab8:slash,20261217,2,lab8,1,slash,none,clear,300,5.00,0.10,clear,50,20,2000,0,2000,0,20,0,0,20,0,0,,,,,,0,,,,5,3';

describe('批量平衡输出（balance schema v2）解析', () => {
  it('列顺序与 InkBench.WriteCsv 完全一致', () => {
    expect(HEADER.split(',')).toEqual([...BALANCE_COLUMNS]);
  });

  it('每条合成行的列数与表头一致（防止错位后静默通过）', () => {
    for (const row of [ROW_CLEAR, ROW_DEATH, ROW_FIXTURE]) {
      expect(row.split(',').length, row.slice(0, 40)).toBe(BALANCE_COLUMNS.length);
    }
  });

  it('能解析真实列名的 CSV，并映射到统一记录', () => {
    const result = parseCsv([HEADER, ROW_CLEAR].join('\n'), 'balance.csv');
    expect(result.failures).toEqual([]);
    expect(result.records.length).toBe(1);

    const r = result.records[0];
    expect(r.shape).toBe('balance-v2');
    expect(r.seed).toBe(20261217);
    expect(r.preset).toBe(1);
    expect(r.presetName).toBe('回锋');
    expect(r.strategy).toBe('slash');
    expect(r.modeName).toBe('slash');
    expect(r.mode).toBe(-1); // 批量平衡没有 0~2 的数字策略编号
    expect(r.frames).toBe(412);
    expect(r.ticks).toBe(412);
    expect(r.seconds).toBeCloseTo(6.87, 5);
    expect(r.hitstopSeconds).toBeCloseTo(0.42, 5);
    expect(r.end).toBe('clear');
    expect(r.clear).toBeCloseTo(6.87, 5); // 只有 clear 结局才算清场
    expect(r.kills).toBe(100);
    expect(r.damage).toBe(5820);
    expect(r.lightDamage).toBe(5820);
    expect(r.heavyCasts).toBe(0);
    expect(r.lightCasts).toBe(40);
    expect(r.formations).toBe(1);
    expect(r.firstFormation).toBeCloseTo(3.2, 5);
    expect(r.fightId).toBe('20261217:1:pack0:slash');
    expect(r.scene).toBe('pack0');
  });

  it('未清场（death）不会被记成清场时间', () => {
    const result = parseCsv([HEADER, ROW_DEATH].join('\n'), 'balance.csv');
    const r = result.records[0];
    expect(r.end).toBe('death');
    expect(r.clear).toBe(0);
    expect(r.seconds).toBeCloseTo(12, 5);
    expect(r.taken).toBe(96);
  });

  it('空单元格表示「没有发生」，不会被当成 0', () => {
    const result = parseCsv([HEADER, ROW_CLEAR].join('\n'), 'balance.csv');
    const r = result.records[0];
    // 该行 heavy_whiff / flying_whiff / *_idle_s 为空
    expect(r.heavyWhiff).toBeUndefined();
    expect(r.flyingWhiff).toBeUndefined();
    expect(r.heavyIdle).toBeUndefined();
    expect(r.flyingIdle).toBeUndefined();
    // 而 light_whiff 明确写了 0.05
    expect(r.lightWhiff).toBeCloseTo(0.05, 5);
    // formation_gap_s 为空表示发动少于两次
    expect(r.formationGap).toBeUndefined();
  });

  it('明确写成 0 的空放率仍然是 0（施放且全中）', () => {
    const result = parseCsv([HEADER, ROW_DEATH].join('\n'), 'balance.csv');
    const r = result.records[0];
    expect(r.lightWhiff).toBeCloseTo(0.11, 5);
    expect(r.heavyWhiff).toBeCloseTo(0.25, 5);
    expect(r.heavyIdle).toBeCloseTo(1.4, 5);
  });

  it('fixture 列为 1 的行被标记为夹具数据', () => {
    const result = parseCsv([HEADER, ROW_FIXTURE].join('\n'), 'balance.csv');
    expect(result.records[0].isFixture).toBe(true);
    expect(result.records[0].scene).toBe('lab8');
  });

  it('fixture 列为 0 的行不是夹具数据', () => {
    const result = parseCsv([HEADER, ROW_CLEAR].join('\n'), 'balance.csv');
    expect(result.records[0].isFixture).toBe(false);
  });

  it('缺少必需字段的行进入失败列表，不抛异常', () => {
    const broken = ROW_CLEAR.replace(',slash,', ',,');
    const result = parseCsv([HEADER, broken].join('\n'), 'balance.csv');
    expect(result.records.length).toBe(0);
    expect(result.failures.length).toBe(1);
    expect(result.failures[0].reason).toContain('strategy');
  });

  it('数据版本识别为 balance schema，而不是文件名里的 SHA', () => {
    const text = [HEADER, ROW_CLEAR].join('\n');
    expect(detectDataVersion('balance.csv', text)).toBe('balance-schema-2');
    expect(detectDataVersion('4aacd37-balance.csv', text)).toBe('balance-schema-2');
  });

  it('isBalanceRow 能区分两种形态', () => {
    expect(isBalanceRow({ combat_s: 1, strategy: 'slash' })).toBe(true);
    expect(isBalanceRow({ seed: 1, preset: 1, mode: 0, kills: 1, seconds: 1, clear: 1 })).toBe(false);
  });

  it('导出再导入后原始列完全一致（无损往返）', () => {
    const first = parseCsv([HEADER, ROW_CLEAR, ROW_DEATH].join('\n'), 'balance.csv');
    const exported = toCsv(first.records);
    expect(exported.split('\n')[0]).toBe(HEADER);

    const second = parseCsv(exported, 'balance.csv');
    expect(second.records.length).toBe(2);
    for (let i = 0; i < first.records.length; i++) {
      expect(second.records[i].balanceRaw).toEqual(first.records[i].balanceRaw);
    }
    // 空单元格往返后仍然是空
    expect(second.records[0].heavyWhiff).toBeUndefined();
    expect(second.records[0].balanceRaw!.heavy_whiff).toBe('');
  });

  it('balance-example.json（单行对象）能导入为一条记录', () => {
    const json = JSON.stringify({
      schema_version: 2,
      id: '20261217:1:pack0:slash',
      seed: 20261217,
      preset: 1,
      scene: 'pack0',
      fixture: false,
      strategy: 'slash',
      aim: 'none',
      success: 'clear',
      frames: 412,
      observe_frames: 720,
      combat_s: 6.87,
      hitstop_s: 0.42,
      end: 'clear',
      kills: 100,
      damage: 5820,
      taken: 0,
      heavy_whiff: null,
      first_formation_s: 3.2,
    });
    const result = parseJson(json, 'balance-example.json');
    expect(result.records.length).toBe(1);
    const r = result.records[0];
    expect(r.shape).toBe('balance-v2');
    expect(r.seconds).toBeCloseTo(6.87, 5);
    expect(r.clear).toBeCloseTo(6.87, 5);
    // JSON 里的 null 不能变成 0
    expect(r.heavyWhiff).toBeUndefined();
    expect(r.firstFormation).toBeCloseTo(3.2, 5);
    expect(result.batch.dataVersion).toBe('balance-schema-2');
  });

  it('balance-summary.json（汇总文件）不会被当成战斗记录', () => {
    const json = JSON.stringify({
      schema_version: 2,
      rows: 648,
      groups: [{ name: 'all', n: 648 }],
    });
    const result = parseJson(json, 'balance-summary.json');
    expect(result.records).toEqual([]);
    expect(result.batch.warnings?.join('')).toMatch(/汇总/);
  });

  it('anomalies.json（空数组）不会崩溃', () => {
    const result = parseJson('[]', 'anomalies.json');
    expect(result.records).toEqual([]);
    expect(result.failures).toEqual([]);
  });

  it('INK TRIAL 形态的记录不受影响', () => {
    const csv = 'seed,preset,mode,kills,seconds,clear\n20261217,1,0,100,4.63,4.63';
    const result = parseCsv(csv, 'a1b2c3d4.csv');
    expect(result.records.length).toBe(1);
    expect(result.records[0].shape).toBeUndefined();
    expect(result.records[0].mode).toBe(0);
  });
});
