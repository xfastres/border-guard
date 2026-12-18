/**
 * P0-04 完整备份与恢复的测试。
 *
 * 覆盖任务要求的完整流程：
 *   创建内容 → 导入战斗数据 → 导出完整备份 →
 *   使用独立测试状态模拟新环境 → 恢复备份 → 验证语义一致。
 *
 * 「独立测试数据库」用一份全新的 LabConfig + 空 trials 模拟，
 * 不触碰任何真实用户数据。
 */

import { describe, expect, it } from 'vitest';
import { buildFullBackup, checkBackup, countsOf, restorePayloadOf } from '../src/lib/backup';
import { parseInkTrialLog } from '../src/lib/parsers';
import { seedConfig } from '../src/data/seed';
import type { ImportBatch, LabConfig, TrialRecord } from '../src/types/domain';

function makeTrials(): { trials: TrialRecord[]; batch: ImportBatch } {
  const log = [
    'INK TRIAL seed=20261217 ticks=312 preset=1 mode=0 kills=100 seconds=4.63 clear=4.63 damage=5820 light=5820 heavy=0 flying=0',
    'INK TRIAL seed=20261218 ticks=318 preset=2 mode=1 kills=100 seconds=4.80 clear=4.80 damage=6010 light=5100 heavy=3 flying=2',
  ].join('\n');
  const parsed = parseInkTrialLog(log, 'test-run.log');
  return { trials: parsed.records, batch: parsed.batch };
}

/** 模拟「一个全新的工作台」：只有初始内容，没有任何导入数据。 */
function freshEnvironment(): { config: LabConfig; trials: TrialRecord[]; batches: ImportBatch[] } {
  return { config: seedConfig(), trials: [], batches: [] };
}

describe('P0-04 完整备份与恢复', () => {
  it('完整备份包含配置、战斗数据与批次', () => {
    const { trials, batch } = makeTrials();
    const backup = buildFullBackup({
      config: seedConfig(),
      trials,
      batches: [batch],
      editLog: [],
    });

    expect(backup.config.techniques.length).toBe(114);
    expect(backup.trials.length).toBe(2);
    expect(backup.batches.length).toBe(1);
    expect(backup.backupVersion).toBe(1);
  });

  it('旧实现导出 trials 但恢复时丢失（证明这是回归测试）', () => {
    const { trials, batch } = makeTrials();
    const backup = buildFullBackup({ config: seedConfig(), trials, batches: [batch], editLog: [] });
    const text = JSON.stringify(backup);

    // 旧做法：只读 config，忽略 trials / batches
    const parsed = JSON.parse(text);
    const oldRestoredTrials = parsed.trials ?? [];
    expect(oldRestoredTrials.length).toBe(2); // 文件里确实有

    // 旧代码的 handleImport 只取 config：
    const oldImportResult = { config: parsed.config, trials: [] };
    expect(oldImportResult.trials.length).toBe(0); // 恢复后丢失

    // 新做法：restorePayloadOf 同时带出三项
    const check = checkBackup(text);
    expect(check.ok).toBe(true);
    if (!check.ok) return;
    const payload = restorePayloadOf(check.backup);
    expect(payload.trials.length).toBe(2);
    expect(payload.batches.length).toBe(1);
  });

  it('完整流程：创建 → 导入 → 导出 → 新环境 → 恢复 → 语义一致', () => {
    // 1. 创建内容：修改一张剑诀
    const original = seedConfig();
    const edited: LabConfig = {
      ...original,
      configVersion: original.configVersion + 1,
      techniques: original.techniques.map((t, i) =>
        i === 0 ? { ...t, name: '测试改名剑诀', damageMult: 2.5 } : t,
      ),
    };

    // 2. 导入战斗数据
    const { trials, batch } = makeTrials();

    // 3. 导出完整备份
    const backupText = JSON.stringify(
      buildFullBackup({ config: edited, trials, batches: [batch], editLog: [] }),
    );

    // 4. 独立的新环境
    const fresh = freshEnvironment();
    expect(fresh.config.techniques[0].name).not.toBe('测试改名剑诀');
    expect(fresh.trials.length).toBe(0);

    // 5. 恢复
    const check = checkBackup(backupText);
    expect(check.ok).toBe(true);
    if (!check.ok) return;
    const payload = restorePayloadOf(check.backup);

    // 6. 验证语义一致
    expect(payload.config.techniques.length).toBe(edited.techniques.length);
    expect(payload.config.techniques[0].name).toBe('测试改名剑诀');
    expect(payload.config.techniques[0].damageMult).toBe(2.5);
    expect(payload.config.combos.length).toBe(edited.combos.length);
    expect(payload.config.builds.length).toBe(edited.builds.length);
    expect(payload.config.enemies.length).toBe(edited.enemies.length);
    expect(payload.config.timelines.length).toBe(edited.timelines.length);

    // 战斗数据与批次也恢复了
    expect(payload.trials.length).toBe(2);
    expect(payload.batches.length).toBe(1);
    expect(payload.trials[0].seed).toBe(20261217);
    expect(payload.trials[1].preset).toBe(2);
    expect(payload.batches[0].fileName).toBe('test-run.log');
  });

  it('恢复前可以展示将被覆盖的数量', () => {
    const { trials, batch } = makeTrials();
    const backup = buildFullBackup({ config: seedConfig(), trials, batches: [batch], editLog: [] });
    const check = checkBackup(JSON.stringify(backup));
    expect(check.ok).toBe(true);
    if (!check.ok) return;

    const current = countsOf(seedConfig(), [], []);
    expect(current.trials).toBe(0);
    expect(check.counts.trials).toBe(2);
    expect(check.counts.techniques).toBe(114);
  });
});

describe('P0-04 非法文件不得破坏当前工作台', () => {
  it('非 JSON 文件被拒绝', () => {
    const check = checkBackup('这不是 JSON {{{');
    expect(check.ok).toBe(false);
    if (check.ok) return;
    expect(check.reason).toContain('JSON');
    expect(check.hint).toBeTruthy();
  });

  it('缺少配置数组的文件被拒绝', () => {
    const check = checkBackup(JSON.stringify({ config: { techniques: '不是数组' } }));
    expect(check.ok).toBe(false);
    if (check.ok) return;
    expect(check.reason).toContain('techniques');
  });

  it('缺少 id 的配置项被拒绝', () => {
    const check = checkBackup(
      JSON.stringify({
        config: { techniques: [{ name: '没有 id' }], combos: [], builds: [], enemies: [], timelines: [] },
      }),
    );
    expect(check.ok).toBe(false);
    if (check.ok) return;
    expect(check.reason).toContain('id');
  });

  it('损坏的战斗数据被拒绝', () => {
    const check = checkBackup(
      JSON.stringify({
        config: { techniques: [], combos: [], builds: [], enemies: [], timelines: [] },
        trials: [{ seed: '不是数字' }],
      }),
    );
    expect(check.ok).toBe(false);
    if (check.ok) return;
    expect(check.reason).toContain('seed');
  });

  it('来自更新版本的备份被拒绝', () => {
    const check = checkBackup(
      JSON.stringify({
        schemaVersion: 999,
        config: { techniques: [], combos: [], builds: [], enemies: [], timelines: [] },
      }),
    );
    expect(check.ok).toBe(false);
    if (check.ok) return;
    expect(check.reason).toContain('999');
  });

  it('顶层不是对象被拒绝', () => {
    expect(checkBackup('[1,2,3]').ok).toBe(false);
    expect(checkBackup('"字符串"').ok).toBe(false);
  });

  it('只有配置的旧格式文件可以恢复，但给出警告', () => {
    const check = checkBackup(
      JSON.stringify({
        schemaVersion: 1,
        config: { techniques: [], combos: [], builds: [], enemies: [], timelines: [] },
      }),
    );
    expect(check.ok).toBe(true);
    if (!check.ok) return;
    expect(check.backup.trials).toEqual([]);
    expect(check.warnings.some((w) => w.includes('战斗数据'))).toBe(true);
  });
});
