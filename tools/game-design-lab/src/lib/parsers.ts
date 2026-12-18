/**
 * 数据导入解析器。
 *
 * 支持：
 * - INK TRIAL 日志（Actions 原始日志，含 `INK TRIAL key=value ...` 行）
 * - CSV
 * - JSON（数组或 { records: [...] }）
 * - JSONL
 *
 * 原则：
 * - 未知字段原样保留到 extra。
 * - 缺失字段明确提示，不静默丢弃。
 * - 单行错误不导致整个导入失败。
 * - 允许字段映射。
 */

import type { ImportBatch, School, TrialRecord } from '../types/domain';
import { MODE_BASELINE, PRESET_BASELINE } from '../data/gameBaseline';
import { uid } from './util';

export interface ParseResult {
  batch: ImportBatch;
  records: TrialRecord[];
  /** 未能解析的行（行号与原文片段）。 */
  failures: { line: number; text: string; reason: string }[];
}

export interface FieldMapping {
  /** 标准字段 -> 源字段名。 */
  [standard: string]: string;
}

export const STANDARD_FIELDS = [
  'seed',
  'ticks',
  'preset',
  'mode',
  'kills',
  'seconds',
  'clear',
  'damage',
  'light',
  'heavy',
  'flying',
  'packSize',
  'packLabel',
  'gameVersion',
  'taken',
  'deathTime',
  'comboFirstTime',
  'backlogPeak',
] as const;

export type StandardField = (typeof STANDARD_FIELDS)[number];

export const FIELD_LABEL: Record<string, string> = {
  seed: '随机种子',
  ticks: '模拟帧数',
  preset: '预设编号',
  mode: '操作策略',
  kills: '击杀数',
  seconds: '战斗秒数',
  clear: '清场秒数',
  damage: '总有效伤害',
  light: '普攻伤害',
  heavy: '重击施放次数',
  flying: '飞剑施放次数',
  packSize: '敌群规模',
  packLabel: '敌群描述',
  gameVersion: '游戏版本',
  taken: '承伤',
  deathTime: '死亡时间',
  comboFirstTime: '组合技首次触发时间',
  backlogPeak: '敌人积压峰值',
};

/** 需要数值化的标准字段。 */
const NUMERIC_FIELDS = new Set([
  'seed',
  'ticks',
  'preset',
  'mode',
  'kills',
  'seconds',
  'clear',
  'damage',
  'light',
  'heavy',
  'flying',
  'packSize',
  'taken',
  'deathTime',
  'comboFirstTime',
  'backlogPeak',
]);

const REQUIRED_FIELDS: StandardField[] = ['seed', 'preset', 'mode', 'kills', 'seconds', 'clear'];

/** 从文件名或内容推断数据版本。 */
export function detectDataVersion(fileName: string, text: string): string {
  // 批量平衡输出自带 schema 版本，优先使用，避免与 commit SHA 混淆
  const schemaJson = text.match(/"schema_version"\s*:\s*(\d+)/);
  if (schemaJson) return `balance-schema-${schemaJson[1]}`;
  const schemaCsv = text.match(/^schema,id,seed/m);
  if (schemaCsv) {
    const firstRow = text.split(/\r?\n/)[1] ?? '';
    const v = firstRow.split(',')[0]?.trim();
    if (v && /^\d+$/.test(v)) return `balance-schema-${v}`;
    return 'balance-schema-unknown';
  }
  const fromName = fileName.match(/[0-9a-f]{7,40}/i);
  if (fromName) return fromName[0].toLowerCase().slice(0, 40);
  const fromText = text.match(/commit[:\s]+([0-9a-f]{7,40})/i);
  if (fromText) return fromText[1].toLowerCase();
  return 'unknown';
}

/** 推断游戏版本。 */
export function detectGameVersion(fileName: string, text: string): string {
  const m = text.match(/Godot[^\n]*?(\d+\.\d+\.\d+)/i);
  if (m) return `godot-${m[1]}`;
  const v = fileName.match(/v(\d+[.\d]*)/i);
  if (v) return `v${v[1]}`;
  return 'unknown';
}

function toNumber(raw: unknown): number | null {
  if (typeof raw === 'number') return Number.isFinite(raw) ? raw : null;
  if (typeof raw === 'string') {
    const trimmed = raw.trim();
    if (trimmed === '') return null;
    const n = Number(trimmed);
    return Number.isFinite(n) ? n : null;
  }
  return null;
}

function presetName(preset: number): string {
  return PRESET_BASELINE.find((p) => p.preset === preset)?.name ?? `预设${preset}`;
}

function presetSchools(preset: number): School[] {
  return PRESET_BASELINE.find((p) => p.preset === preset)?.schools ?? [];
}

function modeName(mode: number): string {
  return MODE_BASELINE.find((m) => m.mode === mode)?.name ?? `策略${mode}`;
}

interface RawRow {
  values: Record<string, unknown>;
  line: number;
  text: string;
}

/**
 * 把一行原始键值转换成统一记录。
 * mapping 允许把源字段名映射到标准字段名。
 */
/** balance schema v2 的列名（与 InkBench.WriteCsv 一致）。 */
export const BALANCE_COLUMNS = [
  'schema', 'id', 'seed', 'preset', 'scene', 'fixture', 'strategy', 'aim', 'success',
  'frames', 'combat_s', 'hitstop_s', 'end', 'kills', 'peak', 'damage', 'taken',
  'light_damage', 'indirect_damage', 'light_casts', 'heavy_casts', 'flying_casts',
  'light_auto', 'heavy_auto', 'flying_auto', 'light_whiff', 'heavy_whiff', 'flying_whiff',
  'heavy_idle_s', 'flying_idle_s', 'formation_casts', 'first_formation_s',
  'formation_gap_s', 'formation_gaps', 'proj_peak', 'fx_peak',
] as const;

const BALANCE_REQUIRED = ['seed', 'preset', 'strategy', 'frames', 'combat_s', 'end', 'kills'] as const;

/** 这一行是否属于批量平衡输出（而不是 INK TRIAL 形态）。 */
export function isBalanceRow(values: Record<string, unknown>): boolean {
  return 'combat_s' in values && ('strategy' in values || 'scene' in values || 'schema' in values);
}

/** 空值语义：schema 2 用空单元格 / null 表示「没有发生」，不能当成 0。 */
function optionalNumber(raw: unknown): number | undefined {
  if (raw === null || raw === undefined) return undefined;
  if (typeof raw === 'string' && raw.trim() === '') return undefined;
  const n = toNumber(raw);
  return n === null ? undefined : n;
}

function optionalString(raw: unknown): string | undefined {
  if (raw === null || raw === undefined) return undefined;
  const s = String(raw).trim();
  return s === '' ? undefined : s;
}

function truthyFlag(raw: unknown): boolean {
  if (typeof raw === 'boolean') return raw;
  const s = String(raw ?? '').trim().toLowerCase();
  return s === '1' || s === 'true' || s === 'yes';
}

/**
 * 构造批量平衡记录。
 *
 * 与 INK TRIAL 的关键区别：
 * - 必需字段不同（没有 mode / seconds / clear，改用 strategy / combat_s / end）；
 * - 空放率、闲置时间、首次组合技时间是「可空」的，空表示没有发生，不能记成 0；
 * - fixture 列必须映射到 isFixture，演武场夹具数据不能被当成正式数据。
 */
function buildBalanceRecord(
  values: Record<string, unknown>,
  ctx: { source: string; dataVersion: string; gameVersion: string; isFixture: boolean },
): { record: TrialRecord | null; warnings: string[]; error?: string } {
  const warnings: string[] = [];

  const missing: string[] = [];
  const num: Record<string, number> = {};
  for (const field of BALANCE_REQUIRED) {
    if (field === 'strategy' || field === 'end') {
      if (!optionalString(values[field])) missing.push(field);
      continue;
    }
    const n = toNumber(values[field]);
    if (n === null) missing.push(field);
    else num[field] = n;
  }
  if (missing.length > 0) {
    return { record: null, warnings, error: `缺少批量平衡必需字段：${missing.join('、')}` };
  }

  const preset = Math.round(num.preset);
  const combatSeconds = num.combat_s;
  const end = String(values.end).trim();
  const strategy = String(values.strategy).trim();

  if (preset < 1 || preset > 6) warnings.push(`预设编号 ${preset} 超出已知范围 1~6。`);

  const raw: Record<string, string> = {};
  for (const col of BALANCE_COLUMNS) {
    const v = values[col];
    raw[col] = v === null || v === undefined ? '' : String(v);
  }

  const known = new Set<string>(BALANCE_COLUMNS as readonly string[]);
  const extra: Record<string, string | number> = {};
  for (const [k, v] of Object.entries(values)) {
    if (known.has(k)) continue;
    if (typeof v === 'number' || typeof v === 'string') extra[k] = v;
    else if (v !== null && v !== undefined) extra[k] = JSON.stringify(v);
  }

  const record: TrialRecord = {
    source: ctx.source,
    dataVersion: ctx.dataVersion,
    gameVersion: ctx.gameVersion,
    seed: Math.round(num.seed),
    preset,
    presetName: presetName(preset),
    // 批量平衡用字符串策略而不是 0~2 的数字编号
    mode: -1,
    modeName: strategy,
    ticks: Math.round(num.frames),
    kills: num.kills,
    seconds: combatSeconds,
    // 只有结局为 clear 才算清场；清场时间取战斗秒数
    clear: end === 'clear' ? combatSeconds : 0,
    damage: optionalNumber(values.damage) ?? 0,
    lightDamage: optionalNumber(values.light_damage) ?? 0,
    heavyCasts: optionalNumber(values.heavy_casts) ?? 0,
    flyingCasts: optionalNumber(values.flying_casts) ?? 0,
    packSize: 0,
    packLabel: optionalString(values.scene) ?? '未知场景',
    schools: presetSchools(preset),
    extra,
    importedAt: Date.now(),
    // 演武场夹具行必须标记出来，不能被当成正式数据
    isFixture: ctx.isFixture || truthyFlag(values.fixture),

    shape: 'balance-v2',
    fightId: optionalString(values.id),
    scene: optionalString(values.scene),
    strategy,
    aim: optionalString(values.aim),
    end,
    success: optionalString(values.success),
    frames: Math.round(num.frames),
    hitstopSeconds: optionalNumber(values.hitstop_s),
    taken: optionalNumber(values.taken),
    indirectDamage: optionalNumber(values.indirect_damage),
    lightCasts: optionalNumber(values.light_casts),
    lightAuto: optionalNumber(values.light_auto),
    heavyAuto: optionalNumber(values.heavy_auto),
    flyingAuto: optionalNumber(values.flying_auto),
    formations: optionalNumber(values.formation_casts),
    formationGaps: optionalNumber(values.formation_gaps),
    firstFormation: optionalNumber(values.first_formation_s),
    formationGap: optionalNumber(values.formation_gap_s),
    lightWhiff: optionalNumber(values.light_whiff),
    heavyWhiff: optionalNumber(values.heavy_whiff),
    flyingWhiff: optionalNumber(values.flying_whiff),
    heavyIdle: optionalNumber(values.heavy_idle_s),
    flyingIdle: optionalNumber(values.flying_idle_s),
    peak: optionalNumber(values.peak),
    projPeak: optionalNumber(values.proj_peak),
    fxPeak: optionalNumber(values.fx_peak),
    balanceRaw: raw,
  };

  return { record, warnings };
}

export function buildRecord(
  row: RawRow,
  ctx: { source: string; dataVersion: string; gameVersion: string; isFixture: boolean },
  mapping: FieldMapping = {},
): { record: TrialRecord | null; warnings: string[]; error?: string } {
  const warnings: string[] = [];
  const values: Record<string, unknown> = {};
  for (const [k, v] of Object.entries(row.values)) {
    const std = mapping[k] ?? k;
    values[std] = v;
  }

  // 批量平衡输出走另一套必需字段与空值语义
  if (isBalanceRow(values)) {
    return buildBalanceRecord(values, ctx);
  }

  const missing: string[] = [];
  const num: Record<string, number> = {};
  for (const field of REQUIRED_FIELDS) {
    const n = toNumber(values[field]);
    if (n === null) missing.push(field);
    else num[field] = n;
  }
  if (missing.length > 0) {
    return { record: null, warnings, error: `缺少必需字段：${missing.join('、')}` };
  }

  for (const field of NUMERIC_FIELDS) {
    if (field in num) continue;
    if (field in values) {
      const n = toNumber(values[field]);
      if (n === null) {
        warnings.push(`字段「${field}」的值「${String(values[field])}」不是数字，已忽略。`);
      } else {
        num[field] = n;
      }
    }
  }

  const known = new Set<string>([...STANDARD_FIELDS, 'packLabel', 'gameVersion', 'dataVersion', 'source', 'isFixture']);
  const extra: Record<string, string | number> = {};
  for (const [k, v] of Object.entries(values)) {
    if (known.has(k)) continue;
    if (typeof v === 'number' || typeof v === 'string') extra[k] = v;
    else if (v !== null && v !== undefined) extra[k] = JSON.stringify(v);
  }

  const preset = Math.round(num.preset);
  const mode = Math.round(num.mode);
  const kills = num.kills;
  const packSize = num.packSize ?? (kills > 0 ? kills : 0);

  if (preset < 1 || preset > 6) {
    warnings.push(`预设编号 ${preset} 超出已知范围 1~6。`);
  }
  if (mode < 0 || mode > 2) {
    warnings.push(`操作策略 ${mode} 超出已知范围 0~2。`);
  }
  if (num.clear > 0 && num.clear > num.seconds + 0.01) {
    warnings.push(`清场秒数 ${num.clear} 大于战斗秒数 ${num.seconds}。`);
  }

  const record: TrialRecord = {
    source: ctx.source,
    dataVersion: (values.dataVersion as string) ?? ctx.dataVersion,
    gameVersion: (values.gameVersion as string) ?? ctx.gameVersion,
    seed: Math.round(num.seed),
    preset,
    presetName: presetName(preset),
    mode,
    modeName: modeName(mode),
    ticks: num.ticks ?? 0,
    kills,
    seconds: num.seconds,
    clear: num.clear,
    damage: num.damage ?? 0,
    lightDamage: num.light ?? 0,
    heavyCasts: num.heavy ?? 0,
    flyingCasts: num.flying ?? 0,
    packSize,
    packLabel: (values.packLabel as string) ?? (packSize > 0 ? `固定 ${packSize} 敌` : '未知敌群'),
    schools: presetSchools(preset),
    extra: {
      ...extra,
      ...(num.taken !== undefined ? { taken: num.taken } : {}),
      ...(num.deathTime !== undefined ? { deathTime: num.deathTime } : {}),
      ...(num.comboFirstTime !== undefined ? { comboFirstTime: num.comboFirstTime } : {}),
      ...(num.backlogPeak !== undefined ? { backlogPeak: num.backlogPeak } : {}),
    },
    importedAt: Date.now(),
    isFixture: ctx.isFixture,
  };

  return { record, warnings };
}

/** 解析 INK TRIAL 日志。容忍 Actions 的 `job\tstep\ttimestamp` 前缀。 */
export function parseInkTrialLog(
  text: string,
  fileName: string,
  options: { isFixture?: boolean } = {},
): ParseResult {
  const lines = text.split(/\r?\n/);
  const dataVersion = detectDataVersion(fileName, text);
  const gameVersion = detectGameVersion(fileName, text);
  const records: TrialRecord[] = [];
  const failures: ParseResult['failures'] = [];
  const warnings: string[] = [];
  let trialLines = 0;

  for (let i = 0; i < lines.length; i++) {
    const line = lines[i];
    const idx = line.indexOf('INK TRIAL ');
    if (idx < 0) continue;
    trialLines++;
    const body = line.slice(idx + 'INK TRIAL '.length).trim();
    const values: Record<string, unknown> = {};
    let malformed = false;
    for (const token of body.split(/\s+/)) {
      if (!token) continue;
      const eq = token.indexOf('=');
      if (eq <= 0) {
        malformed = true;
        continue;
      }
      values[token.slice(0, eq)] = token.slice(eq + 1);
    }
    if (malformed) {
      warnings.push(`第 ${i + 1} 行存在无法识别的片段，已跳过该片段。`);
    }
    const built = buildRecord(
      { values, line: i + 1, text: line },
      { source: fileName, dataVersion, gameVersion, isFixture: options.isFixture ?? false },
    );
    if (!built.record) {
      failures.push({ line: i + 1, text: line.slice(0, 200), reason: built.error ?? '未知错误' });
      continue;
    }
    warnings.push(...built.warnings.map((w) => `第 ${i + 1} 行：${w}`));
    records.push(built.record);
  }

  if (trialLines === 0) {
    warnings.push('文件中没有找到任何 INK TRIAL 行。');
  }

  return {
    batch: {
      id: uid('batch'),
      fileName,
      importedAt: Date.now(),
      dataVersion,
      gameVersion,
      recordCount: records.length,
      warnings,
      errorLines: failures.length,
      isFixture: options.isFixture ?? false,
      format: 'ink-trial-log',
    },
    records,
    failures,
  };
}

/** 解析 CSV。支持引号与逗号转义。 */
export function parseCsv(
  text: string,
  fileName: string,
  options: { isFixture?: boolean; mapping?: FieldMapping } = {},
): ParseResult {
  const dataVersion = detectDataVersion(fileName, text);
  const gameVersion = detectGameVersion(fileName, text);
  const rows = splitCsv(text);
  const records: TrialRecord[] = [];
  const failures: ParseResult['failures'] = [];
  const warnings: string[] = [];

  if (rows.length === 0) {
    warnings.push('CSV 为空。');
  } else {
    const header = rows[0].map((h) => h.trim());
    if (header.length === 0 || header.every((h) => !h)) {
      warnings.push('CSV 表头为空。');
    }
    for (let i = 1; i < rows.length; i++) {
      const cells = rows[i];
      if (cells.length === 1 && cells[0].trim() === '') continue;
      const values: Record<string, unknown> = {};
      for (let c = 0; c < header.length; c++) {
        if (!header[c]) continue;
        values[header[c]] = cells[c] ?? '';
      }
      const built = buildRecord(
        { values, line: i + 1, text: cells.join(',') },
        { source: fileName, dataVersion, gameVersion, isFixture: options.isFixture ?? false },
        options.mapping ?? {},
      );
      if (!built.record) {
        failures.push({ line: i + 1, text: cells.join(',').slice(0, 200), reason: built.error ?? '未知错误' });
        continue;
      }
      warnings.push(...built.warnings.map((w) => `第 ${i + 1} 行：${w}`));
      records.push(built.record);
    }
  }

  return {
    batch: {
      id: uid('batch'),
      fileName,
      importedAt: Date.now(),
      dataVersion,
      gameVersion,
      recordCount: records.length,
      warnings,
      errorLines: failures.length,
      isFixture: options.isFixture ?? false,
      format: 'csv',
    },
    records,
    failures,
  };
}

/** 解析 JSON / JSONL。 */
export function parseJson(
  text: string,
  fileName: string,
  options: { isFixture?: boolean; mapping?: FieldMapping; jsonl?: boolean } = {},
): ParseResult {
  const dataVersion = detectDataVersion(fileName, text);
  const gameVersion = detectGameVersion(fileName, text);
  const records: TrialRecord[] = [];
  const failures: ParseResult['failures'] = [];
  const warnings: string[] = [];
  let rawRows: unknown[] = [];

  if (options.jsonl) {
    const lines = text.split(/\r?\n/);
    for (let i = 0; i < lines.length; i++) {
      const line = lines[i].trim();
      if (!line) continue;
      try {
        rawRows.push(JSON.parse(line));
      } catch (e) {
        failures.push({ line: i + 1, text: line.slice(0, 200), reason: `JSON 解析失败：${(e as Error).message}` });
      }
    }
  } else {
    try {
      const parsed = JSON.parse(text);
      if (Array.isArray(parsed)) rawRows = parsed;
      else if (parsed && typeof parsed === 'object') {
        const obj = parsed as Record<string, unknown>;
        if (Array.isArray(obj.records)) rawRows = obj.records;
        else if (Array.isArray(obj.trials)) rawRows = obj.trials;
        else if (Array.isArray(obj.data)) rawRows = obj.data;
        else if (Array.isArray(obj.groups)) {
          // balance-summary.json 是汇总文件，不是逐行数据，不能当成战斗记录导入
          warnings.push('这是汇总文件（含 groups），不是逐行战斗数据，无法导入为记录。');
        } else if (typeof obj.schema_version === 'number' && 'combat_s' in obj) {
          // balance-example.json：单行真实数据
          rawRows = [obj];
        } else {
          warnings.push('JSON 对象中没有找到 records / trials / data 数组。');
        }
        if (typeof obj.dataVersion === 'string') {
          return finishJson(rawRows, { ...options, dataVersion: obj.dataVersion, gameVersion, fileName, warnings, failures, records });
        }
      } else {
        warnings.push('JSON 顶层既不是数组也不是对象。');
      }
    } catch (e) {
      failures.push({ line: 1, text: text.slice(0, 200), reason: `JSON 解析失败：${(e as Error).message}` });
    }
  }

  return finishJson(rawRows, { ...options, dataVersion, gameVersion, fileName, warnings, failures, records });
}

function finishJson(
  rawRows: unknown[],
  ctx: {
    isFixture?: boolean;
    mapping?: FieldMapping;
    dataVersion: string;
    gameVersion: string;
    fileName: string;
    warnings: string[];
    failures: ParseResult['failures'];
    records: TrialRecord[];
  },
): ParseResult {
  for (let i = 0; i < rawRows.length; i++) {
    const row = rawRows[i];
    if (!row || typeof row !== 'object' || Array.isArray(row)) {
      ctx.failures.push({ line: i + 1, text: JSON.stringify(row).slice(0, 200), reason: '该行不是对象。' });
      continue;
    }
    const built = buildRecord(
      { values: row as Record<string, unknown>, line: i + 1, text: JSON.stringify(row) },
      {
        source: ctx.fileName,
        dataVersion: ctx.dataVersion,
        gameVersion: ctx.gameVersion,
        isFixture: ctx.isFixture ?? false,
      },
      ctx.mapping ?? {},
    );
    if (!built.record) {
      ctx.failures.push({ line: i + 1, text: JSON.stringify(row).slice(0, 200), reason: built.error ?? '未知错误' });
      continue;
    }
    ctx.warnings.push(...built.warnings.map((w) => `第 ${i + 1} 行：${w}`));
    ctx.records.push(built.record);
  }

  return {
    batch: {
      id: uid('batch'),
      fileName: ctx.fileName,
      importedAt: Date.now(),
      dataVersion: ctx.dataVersion,
      gameVersion: ctx.gameVersion,
      recordCount: ctx.records.length,
      warnings: ctx.warnings,
      errorLines: ctx.failures.length,
      isFixture: ctx.isFixture ?? false,
      format: ctx.mapping ? 'json' : 'json',
    },
    records: ctx.records,
    failures: ctx.failures,
  };
}

/** 根据文件名与内容自动选择解析器。 */
export function parseAny(
  text: string,
  fileName: string,
  options: { isFixture?: boolean; mapping?: FieldMapping; format?: ImportBatch['format'] } = {},
): ParseResult {
  const format = options.format ?? guessFormat(fileName, text);
  switch (format) {
    case 'csv':
      return parseCsv(text, fileName, options);
    case 'json':
      return parseJson(text, fileName, options);
    case 'jsonl':
      return parseJson(text, fileName, { ...options, jsonl: true });
    case 'ink-trial-log':
    default:
      return parseInkTrialLog(text, fileName, options);
  }
}

export function guessFormat(fileName: string, text: string): ImportBatch['format'] {
  const lower = fileName.toLowerCase();
  if (lower.endsWith('.csv')) return 'csv';
  if (lower.endsWith('.jsonl') || lower.endsWith('.ndjson')) return 'jsonl';
  if (lower.endsWith('.json')) return 'json';
  if (text.includes('INK TRIAL ')) return 'ink-trial-log';
  const trimmed = text.trimStart();
  if (trimmed.startsWith('[') || trimmed.startsWith('{')) {
    // 多行对象且每行都能独立解析视为 JSONL
    const lines = trimmed.split(/\r?\n/).filter((l) => l.trim());
    if (lines.length > 1 && lines.every((l) => l.trim().startsWith('{'))) return 'jsonl';
    return 'json';
  }
  if (trimmed.includes(',')) return 'csv';
  return 'ink-trial-log';
}

/** CSV 切分，支持引号与转义。 */
export function splitCsv(text: string): string[][] {
  const rows: string[][] = [];
  let row: string[] = [];
  let cell = '';
  let inQuotes = false;
  for (let i = 0; i < text.length; i++) {
    const ch = text[i];
    if (inQuotes) {
      if (ch === '"') {
        if (text[i + 1] === '"') {
          cell += '"';
          i++;
        } else {
          inQuotes = false;
        }
      } else {
        cell += ch;
      }
      continue;
    }
    if (ch === '"') {
      inQuotes = true;
      continue;
    }
    if (ch === ',') {
      row.push(cell);
      cell = '';
      continue;
    }
    if (ch === '\n') {
      row.push(cell);
      rows.push(row);
      row = [];
      cell = '';
      continue;
    }
    if (ch === '\r') continue;
    cell += ch;
  }
  if (cell.length > 0 || row.length > 0) {
    row.push(cell);
    rows.push(row);
  }
  return rows;
}

/** 导出为 CSV。 */
export function toCsv(records: readonly TrialRecord[]): string {
  // 批量平衡记录按原始列导出，保证往返无损（空单元格仍然为空）
  if (records.length > 0 && records.every((r) => r.shape === 'balance-v2' && r.balanceRaw)) {
    const cols = [...BALANCE_COLUMNS];
    const esc = (v: unknown) => {
      const s = String(v ?? '');
      return /[",\n]/.test(s) ? `"${s.replace(/"/g, '""')}"` : s;
    };
    const lines = [cols.join(',')];
    for (const r of records) {
      lines.push(cols.map((c) => esc(r.balanceRaw?.[c] ?? '')).join(','));
    }
    return lines.join('\n');
  }

  const cols = [
    'source',
    'dataVersion',
    'gameVersion',
    'seed',
    'preset',
    'mode',
    'ticks',
    'kills',
    'seconds',
    'clear',
    'damage',
    'light',
    'heavy',
    'flying',
    'packSize',
    'packLabel',
    'isFixture',
  ];
  const esc = (v: unknown) => {
    const s = String(v ?? '');
    return /[",\n]/.test(s) ? `"${s.replace(/"/g, '""')}"` : s;
  };
  const lines = [cols.join(',')];
  for (const r of records) {
    lines.push(
      [
        r.source,
        r.dataVersion,
        r.gameVersion,
        r.seed,
        r.preset,
        r.mode,
        r.ticks,
        r.kills,
        r.seconds,
        r.clear,
        r.damage,
        r.lightDamage,
        r.heavyCasts,
        r.flyingCasts,
        r.packSize,
        r.packLabel,
        r.isFixture,
      ]
        .map(esc)
        .join(','),
    );
  }
  return lines.join('\n');
}
