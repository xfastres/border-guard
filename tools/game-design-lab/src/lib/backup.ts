/**
 * 完整备份的打包、校验与恢复。
 *
 * 修复的根本问题：
 *   过去「导出完整备份」写出了 config 和 trials，
 *   但「导入」只读 config，于是恢复后战斗数据全部丢失。
 *   而且没有任何校验：非法文件、损坏数据或不兼容版本会直接覆盖当前工作台。
 *
 * 这里的规则：
 *   - 恢复前必须先校验，任何一项不通过都不触碰当前数据。
 *   - 提供两种操作：仅恢复设计配置 / 恢复完整工作台。
 *   - 恢复前展示将被覆盖的数量。
 *   - 恢复前自动建立可恢复快照。
 */

import type { ImportBatch, LabConfig, TrialRecord, EditLogEntry } from '../types/domain';
import { BACKUP_VERSION, type FullBackup, type FullRestorePayload } from '../store/useLab';
import { SCHEMA_VERSION } from './schema';
import { BASELINE_BRANCH, BASELINE_COMMIT } from '../data/gameBaseline';

export interface BackupCounts {
  techniques: number;
  combos: number;
  builds: number;
  enemies: number;
  timelines: number;
  trials: number;
  batches: number;
}

export function countsOf(
  config: LabConfig,
  trials: readonly TrialRecord[],
  batches: readonly ImportBatch[],
): BackupCounts {
  return {
    techniques: config.techniques?.length ?? 0,
    combos: config.combos?.length ?? 0,
    builds: config.builds?.length ?? 0,
    enemies: config.enemies?.length ?? 0,
    timelines: config.timelines?.length ?? 0,
    trials: trials.length,
    batches: batches.length,
  };
}

/** 打包完整备份。 */
export function buildFullBackup(input: {
  config: LabConfig;
  trials: readonly TrialRecord[];
  batches: readonly ImportBatch[];
  editLog: readonly EditLogEntry[];
}): FullBackup {
  return {
    backupVersion: BACKUP_VERSION,
    schemaVersion: SCHEMA_VERSION,
    exportedAt: new Date().toISOString(),
    baseline: { branch: BASELINE_BRANCH, commit: BASELINE_COMMIT },
    config: input.config,
    trials: [...input.trials],
    batches: [...input.batches],
    editLog: [...input.editLog],
  };
}

export type BackupCheck =
  | { ok: true; backup: FullBackup; counts: BackupCounts; warnings: string[] }
  | { ok: false; reason: string; hint: string };

function isPlainObject(v: unknown): v is Record<string, unknown> {
  return !!v && typeof v === 'object' && !Array.isArray(v);
}

/** 配置结构是否可用。 */
function validateConfig(cfg: unknown): { ok: true; config: LabConfig } | { ok: false; reason: string } {
  if (!isPlainObject(cfg)) return { ok: false, reason: 'config 不是对象。' };
  const required = ['techniques', 'combos', 'builds', 'enemies', 'timelines'] as const;
  for (const key of required) {
    if (!Array.isArray((cfg as Record<string, unknown>)[key])) {
      return { ok: false, reason: `config.${key} 不是数组。` };
    }
  }
  // 每个数组的元素必须是带 id 的对象，否则引用会断。
  for (const key of required) {
    const list = (cfg as Record<string, unknown>)[key] as unknown[];
    for (let i = 0; i < list.length; i++) {
      const item = list[i];
      if (!isPlainObject(item) || typeof item.id !== 'string') {
        return { ok: false, reason: `config.${key}[${i}] 缺少字符串类型的 id。` };
      }
    }
  }
  const normalized: LabConfig = {
    schemaVersion: SCHEMA_VERSION,
    configVersion: typeof cfg.configVersion === 'number' ? cfg.configVersion : 1,
    updatedAt: typeof cfg.updatedAt === 'number' ? cfg.updatedAt : Date.now(),
    techniques: cfg.techniques as LabConfig['techniques'],
    combos: cfg.combos as LabConfig['combos'],
    builds: cfg.builds as LabConfig['builds'],
    enemies: cfg.enemies as LabConfig['enemies'],
    timelines: cfg.timelines as LabConfig['timelines'],
  };
  return { ok: true, config: normalized };
}

/**
 * 校验备份文件。
 *
 * 任何一项不通过都返回 ok: false，并说明原因与解决方式。
 * 调用方在 ok 为 false 时不得触碰当前工作台。
 */
export function checkBackup(text: string): BackupCheck {
  let parsed: unknown;
  try {
    parsed = JSON.parse(text);
  } catch (e) {
    return {
      ok: false,
      reason: `文件不是合法的 JSON：${(e as Error).message}`,
      hint: '请确认文件没有在传输中损坏，且确实是本工作台导出的备份。',
    };
  }

  if (!isPlainObject(parsed)) {
    return { ok: false, reason: '文件顶层不是对象。', hint: '请选择本工作台导出的备份文件。' };
  }

  // 兼容两种形态：完整备份（含 trials / batches）与纯配置包（只有 config）。
  const hasTrials = 'trials' in parsed;
  const hasBatches = 'batches' in parsed;
  const rawConfig = isPlainObject(parsed.config) ? parsed.config : parsed;

  const cfgCheck = validateConfig(rawConfig);
  if (!cfgCheck.ok) {
    return {
      ok: false,
      reason: `配置结构不完整：${cfgCheck.reason}`,
      hint: '备份文件缺少必要的配置数组，无法安全恢复。当前工作台未被修改。',
    };
  }

  // 数据结构版本不兼容时拒绝，而不是强行读取。
  const fileSchema = typeof parsed.schemaVersion === 'number' ? parsed.schemaVersion : SCHEMA_VERSION;
  if (fileSchema > SCHEMA_VERSION) {
    return {
      ok: false,
      reason: `备份的数据结构版本是 ${fileSchema}，当前工作台只支持到 ${SCHEMA_VERSION}。`,
      hint: '这份备份来自更新的工作台版本。请升级工作台后再恢复，当前工作台未被修改。',
    };
  }

  const warnings: string[] = [];

  let trials: TrialRecord[] = [];
  if (hasTrials) {
    if (!Array.isArray(parsed.trials)) {
      return { ok: false, reason: 'trials 不是数组。', hint: '备份文件已损坏，当前工作台未被修改。' };
    }
    for (let i = 0; i < parsed.trials.length; i++) {
      const t = parsed.trials[i];
      if (!isPlainObject(t) || typeof t.seed !== 'number' || typeof t.preset !== 'number') {
        return {
          ok: false,
          reason: `trials[${i}] 缺少必需字段（seed / preset）。`,
          hint: '备份文件中的战斗数据已损坏，当前工作台未被修改。',
        };
      }
    }
    trials = parsed.trials as TrialRecord[];
  } else {
    warnings.push('这份文件不包含战斗数据，恢复后战斗分析会是空的。');
  }

  let batches: ImportBatch[] = [];
  if (hasBatches) {
    if (!Array.isArray(parsed.batches)) {
      return { ok: false, reason: 'batches 不是数组。', hint: '备份文件已损坏，当前工作台未被修改。' };
    }
    batches = parsed.batches as ImportBatch[];
  }

  const editLog = Array.isArray(parsed.editLog) ? (parsed.editLog as EditLogEntry[]) : [];

  // 战斗数据与批次数量不一致时给出警告（不阻断）。
  if (hasTrials && trials.length > 0 && batches.length === 0) {
    warnings.push(`有 ${trials.length} 条战斗数据但没有任何导入批次信息，来源将无法追溯。`);
  }

  const backup: FullBackup = {
    backupVersion: typeof parsed.backupVersion === 'number' ? parsed.backupVersion : BACKUP_VERSION,
    schemaVersion: fileSchema,
    exportedAt: typeof parsed.exportedAt === 'string' ? parsed.exportedAt : '',
    baseline: isPlainObject(parsed.baseline)
      ? (parsed.baseline as FullBackup['baseline'])
      : { branch: BASELINE_BRANCH, commit: BASELINE_COMMIT },
    config: cfgCheck.config,
    trials,
    batches,
    editLog,
  };

  return { ok: true, backup, counts: countsOf(backup.config, backup.trials, backup.batches), warnings };
}

/** 从校验通过的备份构造完整恢复载荷。 */
export function restorePayloadOf(backup: FullBackup): FullRestorePayload {
  return {
    config: backup.config,
    trials: backup.trials,
    batches: backup.batches,
    editLog: backup.editLog,
  };
}
