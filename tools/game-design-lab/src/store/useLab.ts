/**
 * 工作台状态仓库。
 *
 * - 撤销 / 重做：保存配置快照栈（不含导入的模拟记录，模拟记录不可撤销）。
 * - 持久化：IndexedDB（idb-keyval），避免 localStorage 容量限制。
 * - 未保存提示：dirty 标记 + beforeunload 拦截。
 */

import { create } from 'zustand';
import { get as idbGet, set as idbSet, del as idbDel } from 'idb-keyval';
import type {
  Build,
  ComboDefinition,
  EditLogEntry,
  Enemy,
  ImportBatch,
  LabConfig,
  Technique,
  TrialRecord,
  WaveTimeline,
} from '../types/domain';
import { deepClone, uid } from '../lib/util';
import { SCHEMA_VERSION } from '../lib/schema';

export { SCHEMA_VERSION };
const STORAGE_KEY = 'lingguan-design-lab-state-v1';
const MAX_UNDO = 60;
const MAX_EDIT_LOG = 200;

export interface PersistedState {
  schemaVersion: number;
  config: LabConfig;
  trials: TrialRecord[];
  batches: ImportBatch[];
  editLog: EditLogEntry[];
  savedAt: number;
  /** 恢复点。 */
  restorePoints?: RestorePoint[];
}

/**
 * 完整备份的载荷。
 *
 * 这是「导出完整备份」写出的文件结构，也是「恢复完整工作台」读取的结构。
 * 备份必须包含导入的战斗数据和批次，否则恢复后战斗分析会变成空的。
 */
export interface FullBackup {
  /** 备份格式版本。 */
  backupVersion: number;
  schemaVersion: number;
  exportedAt: string;
  baseline: { branch: string; commit: string };
  config: LabConfig;
  trials: TrialRecord[];
  batches: ImportBatch[];
  editLog: EditLogEntry[];
}

/** 恢复完整工作台时要写入的数据。 */
export interface FullRestorePayload {
  config: LabConfig;
  trials: TrialRecord[];
  batches: ImportBatch[];
  editLog: EditLogEntry[];
}

/** 可恢复快照。 */
export interface RestorePoint {
  id: string;
  label: string;
  at: number;
  config: LabConfig;
  trials: TrialRecord[];
  batches: ImportBatch[];
  /** 快照内容的数量摘要，用于界面展示。 */
  counts: { techniques: number; combos: number; builds: number; enemies: number; timelines: number; trials: number; batches: number };
}

/** 备份格式版本。结构变化时递增。 */
export const BACKUP_VERSION = 1;

/** 最多保留的恢复点数量。 */
const MAX_RESTORE_POINTS = 5;

export const FULL_BACKUP_REQUIRED_KEYS = ['config', 'trials', 'batches'] as const;

export interface LabState {
  config: LabConfig;
  trials: TrialRecord[];
  batches: ImportBatch[];
  editLog: EditLogEntry[];

  /** 是否已从存储加载完成。 */
  hydrated: boolean;
  /** 自上次保存以来是否有改动。 */
  dirty: boolean;
  /** 上次保存时间。 */
  savedAt: number | null;

  undoStack: LabConfig[];
  redoStack: LabConfig[];

  /** 载入初始内容。 */
  hydrate: () => Promise<void>;
  /** 保存到本地存储。 */
  save: () => Promise<void>;
  /** 重新从本地存储读取。 */
  reload: () => Promise<void>;

  undo: () => void;
  redo: () => void;
  canUndo: () => boolean;
  canRedo: () => boolean;

  /** 整体替换配置（用于导入、恢复默认）。 */
  replaceConfig: (config: LabConfig, summary: string) => void;

  /**
   * 恢复完整工作台：配置 + 导入的战斗数据 + 导入批次 + 编辑记录。
   *
   * 与 replaceConfig 的区别：replaceConfig 只换配置，保留导入数据；
   * 这个会连同导入数据一起替换，用于「恢复完整备份」。
   * 调用前会自动建立可恢复快照。
   */
  restoreFull: (payload: FullRestorePayload, summary: string) => void;

  /** 恢复前的可恢复快照（最近一次）。 */
  restorePoints: RestorePoint[];
  /** 手动建立一份可恢复快照。 */
  createRestorePoint: (label: string) => void;
  /** 从快照恢复。 */
  applyRestorePoint: (id: string) => void;
  /** 删除快照。 */
  removeRestorePoint: (id: string) => void;

  upsertTechnique: (t: Technique, summary?: string) => void;
  deleteTechnique: (id: string) => void;
  duplicateTechnique: (id: string) => string | null;

  upsertCombo: (c: ComboDefinition, summary?: string) => void;
  deleteCombo: (id: string) => void;

  upsertBuild: (b: Build, summary?: string) => void;
  deleteBuild: (id: string) => void;
  duplicateBuild: (id: string) => string | null;

  upsertEnemy: (e: Enemy, summary?: string) => void;
  deleteEnemy: (id: string) => void;
  duplicateEnemy: (id: string) => string | null;

  upsertTimeline: (t: WaveTimeline, summary?: string) => void;
  deleteTimeline: (id: string) => void;
  duplicateTimeline: (id: string) => string | null;

  addImport: (batch: ImportBatch, records: TrialRecord[]) => void;
  removeBatch: (batchId: string) => void;
  clearAllTrials: () => void;
  markFixture: (isFixture: boolean) => void;

  /** 当前配置快照（用于导出）。 */
  snapshot: () => LabConfig;
  /** 配置差异比较用：与某个快照比较。 */
  diffAgainst: (other: LabConfig) => ConfigDiff;
}

export interface ConfigDiffEntry {
  kind: 'technique' | 'combo' | 'build' | 'enemy' | 'timeline';
  id: string;
  name: string;
  change: 'added' | 'removed' | 'modified';
  fields: { field: string; before: unknown; after: unknown }[];
}

export interface ConfigDiff {
  entries: ConfigDiffEntry[];
  added: number;
  removed: number;
  modified: number;
}

const EMPTY_CONFIG: LabConfig = {
  schemaVersion: SCHEMA_VERSION,
  configVersion: 1,
  updatedAt: 0,
  techniques: [],
  combos: [],
  builds: [],
  enemies: [],
  timelines: [],
};

function pushUndo(state: LabState): { undoStack: LabConfig[]; redoStack: LabConfig[] } {
  const next = [...state.undoStack, deepClone(state.config)];
  if (next.length > MAX_UNDO) next.shift();
  return { undoStack: next, redoStack: [] };
}

function logEdit(
  state: LabState,
  module: string,
  action: string,
  targetId: string,
  summary: string,
): EditLogEntry[] {
  const entry: EditLogEntry = {
    id: uid('edit'),
    at: Date.now(),
    module,
    action,
    targetId,
    summary,
  };
  return [entry, ...state.editLog].slice(0, MAX_EDIT_LOG);
}

function nextConfig(config: LabConfig): LabConfig {
  return { ...config, configVersion: config.configVersion + 1, updatedAt: Date.now() };
}

/** 比较两个配置。 */
export function diffConfigs(a: LabConfig, b: LabConfig): ConfigDiff {
  const entries: ConfigDiffEntry[] = [];
  const kinds: [ConfigDiffEntry['kind'], keyof Pick<LabConfig, 'techniques' | 'combos' | 'builds' | 'enemies' | 'timelines'>][] = [
    ['technique', 'techniques'],
    ['combo', 'combos'],
    ['build', 'builds'],
    ['enemy', 'enemies'],
    ['timeline', 'timelines'],
  ];

  for (const [kind, key] of kinds) {
    const mapA = new Map((a[key] as { id: string; name?: string }[]).map((x) => [x.id, x]));
    const mapB = new Map((b[key] as { id: string; name?: string }[]).map((x) => [x.id, x]));
    const allIds = new Set([...mapA.keys(), ...mapB.keys()]);
    for (const id of allIds) {
      const xa = mapA.get(id);
      const xb = mapB.get(id);
      if (!xa && xb) {
        entries.push({ kind, id, name: xb.name ?? id, change: 'added', fields: [] });
      } else if (xa && !xb) {
        entries.push({ kind, id, name: xa.name ?? id, change: 'removed', fields: [] });
      } else if (xa && xb) {
        const fields: ConfigDiffEntry['fields'] = [];
        const keys = new Set([...Object.keys(xa), ...Object.keys(xb)]);
        for (const f of keys) {
          const va = (xa as Record<string, unknown>)[f];
          const vb = (xb as Record<string, unknown>)[f];
          if (JSON.stringify(va) !== JSON.stringify(vb)) {
            fields.push({ field: f, before: va, after: vb });
          }
        }
        if (fields.length > 0) {
          entries.push({ kind, id, name: xb.name ?? id, change: 'modified', fields });
        }
      }
    }
  }

  return {
    entries,
    added: entries.filter((e) => e.change === 'added').length,
    removed: entries.filter((e) => e.change === 'removed').length,
    modified: entries.filter((e) => e.change === 'modified').length,
  };
}

export const useLab = create<LabState>((set, get) => ({
  config: EMPTY_CONFIG,
  trials: [],
  batches: [],
  editLog: [],
  hydrated: false,
  dirty: false,
  savedAt: null,
  undoStack: [],
  redoStack: [],
  restorePoints: [],

  hydrate: async () => {
    try {
      const stored = (await idbGet(STORAGE_KEY)) as PersistedState | undefined;
      if (stored && stored.schemaVersion === SCHEMA_VERSION) {
        set({
          config: stored.config,
          trials: stored.trials ?? [],
          batches: stored.batches ?? [],
          editLog: stored.editLog ?? [],
          restorePoints: stored.restorePoints ?? [],
          savedAt: stored.savedAt ?? null,
          hydrated: true,
          dirty: false,
        });
        return;
      }
    } catch (e) {
      console.warn('读取本地存储失败，使用初始内容。', e);
    }
    set({ hydrated: true });
  },

  save: async () => {
    const s = get();
    const payload: PersistedState = {
      schemaVersion: SCHEMA_VERSION,
      config: s.config,
      trials: s.trials,
      batches: s.batches,
      editLog: s.editLog,
      restorePoints: s.restorePoints,
      savedAt: Date.now(),
    };
    await idbSet(STORAGE_KEY, payload);
    set({ dirty: false, savedAt: payload.savedAt });
  },

  reload: async () => {
    await idbDel(STORAGE_KEY);
    set({ undoStack: [], redoStack: [], dirty: false });
    await get().hydrate();
  },

  undo: () => {
    const s = get();
    if (s.undoStack.length === 0) return;
    const prev = s.undoStack[s.undoStack.length - 1];
    const nextUndo = s.undoStack.slice(0, -1);
    set({
      config: prev,
      undoStack: nextUndo,
      redoStack: [...s.redoStack, deepClone(s.config)].slice(-MAX_UNDO),
      dirty: true,
      editLog: logEdit(s, '全局', '撤销', '', '撤销上一步修改'),
    });
  },

  redo: () => {
    const s = get();
    if (s.redoStack.length === 0) return;
    const next = s.redoStack[s.redoStack.length - 1];
    set({
      config: next,
      redoStack: s.redoStack.slice(0, -1),
      undoStack: [...s.undoStack, deepClone(s.config)].slice(-MAX_UNDO),
      dirty: true,
      editLog: logEdit(s, '全局', '重做', '', '重做上一步修改'),
    });
  },

  canUndo: () => get().undoStack.length > 0,
  canRedo: () => get().redoStack.length > 0,

  replaceConfig: (config, summary) => {
    const s = get();
    set({
      ...pushUndo(s),
      config: nextConfig(config),
      dirty: true,
      editLog: logEdit(s, '配置', '替换', '', summary),
    });
  },

  restoreFull: (payload, summary) => {
    const s = get();
    // 恢复前自动建立快照，保证这次操作本身可回退。
    const point: RestorePoint = {
      id: uid('restore'),
      label: `恢复前自动快照（${summary}）`,
      at: Date.now(),
      config: deepClone(s.config),
      trials: deepClone(s.trials),
      batches: deepClone(s.batches),
      counts: {
        techniques: s.config.techniques.length,
        combos: s.config.combos.length,
        builds: s.config.builds.length,
        enemies: s.config.enemies.length,
        timelines: s.config.timelines.length,
        trials: s.trials.length,
        batches: s.batches.length,
      },
    };
    set({
      ...pushUndo(s),
      config: nextConfig(payload.config),
      trials: payload.trials,
      batches: payload.batches,
      editLog: logEdit(s, '备份', '恢复完整工作台', '', summary),
      restorePoints: [point, ...s.restorePoints].slice(0, MAX_RESTORE_POINTS),
      dirty: true,
    });
  },

  createRestorePoint: (label) => {
    const s = get();
    const point: RestorePoint = {
      id: uid('restore'),
      label,
      at: Date.now(),
      config: deepClone(s.config),
      trials: deepClone(s.trials),
      batches: deepClone(s.batches),
      counts: {
        techniques: s.config.techniques.length,
        combos: s.config.combos.length,
        builds: s.config.builds.length,
        enemies: s.config.enemies.length,
        timelines: s.config.timelines.length,
        trials: s.trials.length,
        batches: s.batches.length,
      },
    };
    set({
      restorePoints: [point, ...s.restorePoints].slice(0, MAX_RESTORE_POINTS),
      dirty: true,
      editLog: logEdit(s, '备份', '建立快照', point.id, `建立可恢复快照「${label}」`),
    });
  },

  applyRestorePoint: (id) => {
    const s = get();
    const point = s.restorePoints.find((p) => p.id === id);
    if (!point) return;
    set({
      ...pushUndo(s),
      config: nextConfig(deepClone(point.config)),
      trials: deepClone(point.trials),
      batches: deepClone(point.batches),
      dirty: true,
      editLog: logEdit(s, '备份', '从快照恢复', id, `从快照「${point.label}」恢复`),
    });
  },

  removeRestorePoint: (id) => {
    const s = get();
    set({ restorePoints: s.restorePoints.filter((p) => p.id !== id), dirty: true });
  },

  upsertTechnique: (t, summary) => {
    const s = get();
    const exists = s.config.techniques.some((x) => x.id === t.id);
    const techniques = exists
      ? s.config.techniques.map((x) => (x.id === t.id ? t : x))
      : [...s.config.techniques, t];
    set({
      ...pushUndo(s),
      config: nextConfig({ ...s.config, techniques }),
      dirty: true,
      editLog: logEdit(s, '剑诀', exists ? '修改' : '新建', t.id, summary ?? `${exists ? '修改' : '新建'}剑诀「${t.name}」`),
    });
  },

  deleteTechnique: (id) => {
    const s = get();
    const target = s.config.techniques.find((x) => x.id === id);
    if (!target) return;
    // 同时清理其他剑诀对它的引用
    const techniques = s.config.techniques
      .filter((x) => x.id !== id)
      .map((x) => ({
        ...x,
        triggers: x.triggers.filter((r) => r !== id),
        comboRequires: x.comboRequires.filter((r) => r !== id),
        conflictsWith: x.conflictsWith.filter((r) => r !== id),
        evolvesTo: x.evolvesTo.filter((r) => r !== id),
        evolvesFrom: x.evolvesFrom.filter((r) => r !== id),
      }));
    const builds = s.config.builds.map((b) => {
      const slots = { ...b.slots };
      for (const k of Object.keys(slots) as (keyof typeof slots)[]) {
        slots[k] = slots[k].filter((r) => r !== id);
      }
      return { ...b, slots };
    });
    const combos = s.config.combos.map((c) => ({ ...c, techniques: c.techniques.filter((r) => r !== id) }));
    set({
      ...pushUndo(s),
      config: nextConfig({ ...s.config, techniques, builds, combos }),
      dirty: true,
      editLog: logEdit(s, '剑诀', '删除', id, `删除剑诀「${target.name}」并清理引用`),
    });
  },

  duplicateTechnique: (id) => {
    const s = get();
    const src = s.config.techniques.find((x) => x.id === id);
    if (!src) return null;
    let newId = `${src.id}-copy`;
    let n = 2;
    while (s.config.techniques.some((x) => x.id === newId)) {
      newId = `${src.id}-copy${n++}`;
    }
    const copy: Technique = {
      ...deepClone(src),
      id: newId,
      name: `${src.name}（副本）`,
      status: 'candidate',
      evolvesTo: [],
      evolvesFrom: [],
      comboRequires: [],
      triggers: [],
    };
    set({
      ...pushUndo(s),
      config: nextConfig({ ...s.config, techniques: [...s.config.techniques, copy] }),
      dirty: true,
      editLog: logEdit(s, '剑诀', '复制', newId, `复制剑诀「${src.name}」为「${copy.name}」`),
    });
    return newId;
  },

  upsertCombo: (c, summary) => {
    const s = get();
    const exists = s.config.combos.some((x) => x.id === c.id);
    const combos = exists ? s.config.combos.map((x) => (x.id === c.id ? c : x)) : [...s.config.combos, c];
    set({
      ...pushUndo(s),
      config: nextConfig({ ...s.config, combos }),
      dirty: true,
      editLog: logEdit(s, '组合技', exists ? '修改' : '新建', c.id, summary ?? `${exists ? '修改' : '新建'}组合技「${c.name}」`),
    });
  },

  deleteCombo: (id) => {
    const s = get();
    const target = s.config.combos.find((x) => x.id === id);
    if (!target) return;
    set({
      ...pushUndo(s),
      config: nextConfig({ ...s.config, combos: s.config.combos.filter((x) => x.id !== id) }),
      dirty: true,
      editLog: logEdit(s, '组合技', '删除', id, `删除组合技「${target.name}」`),
    });
  },

  upsertBuild: (b, summary) => {
    const s = get();
    const exists = s.config.builds.some((x) => x.id === b.id);
    const builds = exists ? s.config.builds.map((x) => (x.id === b.id ? b : x)) : [...s.config.builds, b];
    set({
      ...pushUndo(s),
      config: nextConfig({ ...s.config, builds }),
      dirty: true,
      editLog: logEdit(s, '构筑', exists ? '修改' : '新建', b.id, summary ?? `${exists ? '修改' : '新建'}构筑「${b.name}」`),
    });
  },

  deleteBuild: (id) => {
    const s = get();
    const target = s.config.builds.find((x) => x.id === id);
    if (!target) return;
    set({
      ...pushUndo(s),
      config: nextConfig({ ...s.config, builds: s.config.builds.filter((x) => x.id !== id) }),
      dirty: true,
      editLog: logEdit(s, '构筑', '删除', id, `删除构筑「${target.name}」`),
    });
  },

  duplicateBuild: (id) => {
    const s = get();
    const src = s.config.builds.find((x) => x.id === id);
    if (!src) return null;
    let newId = `${src.id}-copy`;
    let n = 2;
    while (s.config.builds.some((x) => x.id === newId)) {
      newId = `${src.id}-copy${n++}`;
    }
    const copy: Build = { ...deepClone(src), id: newId, name: `${src.name}（副本）`, status: 'candidate' };
    set({
      ...pushUndo(s),
      config: nextConfig({ ...s.config, builds: [...s.config.builds, copy] }),
      dirty: true,
      editLog: logEdit(s, '构筑', '复制', newId, `复制构筑「${src.name}」`),
    });
    return newId;
  },

  upsertEnemy: (e, summary) => {
    const s = get();
    const exists = s.config.enemies.some((x) => x.id === e.id);
    const enemies = exists ? s.config.enemies.map((x) => (x.id === e.id ? e : x)) : [...s.config.enemies, e];
    set({
      ...pushUndo(s),
      config: nextConfig({ ...s.config, enemies }),
      dirty: true,
      editLog: logEdit(s, '敌人', exists ? '修改' : '新建', e.id, summary ?? `${exists ? '修改' : '新建'}敌人「${e.name}」`),
    });
  },

  deleteEnemy: (id) => {
    const s = get();
    const target = s.config.enemies.find((x) => x.id === id);
    if (!target) return;
    const timelines = s.config.timelines.map((t) => ({
      ...t,
      segments: t.segments.filter((seg) => seg.enemyId !== id),
      events: t.events.filter((ev) => ev.enemyId !== id),
    }));
    set({
      ...pushUndo(s),
      config: nextConfig({ ...s.config, enemies: s.config.enemies.filter((x) => x.id !== id), timelines }),
      dirty: true,
      editLog: logEdit(s, '敌人', '删除', id, `删除敌人「${target.name}」并清理怪潮引用`),
    });
  },

  duplicateEnemy: (id) => {
    const s = get();
    const src = s.config.enemies.find((x) => x.id === id);
    if (!src) return null;
    let newId = `${src.id}-copy`;
    let n = 2;
    while (s.config.enemies.some((x) => x.id === newId)) {
      newId = `${src.id}-copy${n++}`;
    }
    const copy: Enemy = { ...deepClone(src), id: newId, name: `${src.name}（副本）`, status: 'candidate' };
    set({
      ...pushUndo(s),
      config: nextConfig({ ...s.config, enemies: [...s.config.enemies, copy] }),
      dirty: true,
      editLog: logEdit(s, '敌人', '复制', newId, `复制敌人「${src.name}」`),
    });
    return newId;
  },

  upsertTimeline: (t, summary) => {
    const s = get();
    const exists = s.config.timelines.some((x) => x.id === t.id);
    const timelines = exists ? s.config.timelines.map((x) => (x.id === t.id ? t : x)) : [...s.config.timelines, t];
    set({
      ...pushUndo(s),
      config: nextConfig({ ...s.config, timelines }),
      dirty: true,
      editLog: logEdit(s, '怪潮', exists ? '修改' : '新建', t.id, summary ?? `${exists ? '修改' : '新建'}时间轴「${t.name}」`),
    });
  },

  deleteTimeline: (id) => {
    const s = get();
    const target = s.config.timelines.find((x) => x.id === id);
    if (!target) return;
    set({
      ...pushUndo(s),
      config: nextConfig({ ...s.config, timelines: s.config.timelines.filter((x) => x.id !== id) }),
      dirty: true,
      editLog: logEdit(s, '怪潮', '删除', id, `删除时间轴「${target.name}」`),
    });
  },

  duplicateTimeline: (id) => {
    const s = get();
    const src = s.config.timelines.find((x) => x.id === id);
    if (!src) return null;
    let newId = `${src.id}-copy`;
    let n = 2;
    while (s.config.timelines.some((x) => x.id === newId)) {
      newId = `${src.id}-copy${n++}`;
    }
    const copy: WaveTimeline = {
      ...deepClone(src),
      id: newId,
      name: `${src.name}（副本）`,
      status: 'candidate',
      segments: src.segments.map((seg) => ({ ...seg, id: uid('seg') })),
      events: src.events.map((ev) => ({ ...ev, id: uid('ev') })),
    };
    set({
      ...pushUndo(s),
      config: nextConfig({ ...s.config, timelines: [...s.config.timelines, copy] }),
      dirty: true,
      editLog: logEdit(s, '怪潮', '复制', newId, `复制时间轴「${src.name}」`),
    });
    return newId;
  },

  addImport: (batch, records) => {
    const s = get();
    set({
      trials: [...s.trials, ...records],
      batches: [batch, ...s.batches],
      dirty: true,
      editLog: logEdit(
        s,
        '数据',
        '导入',
        batch.id,
        `导入 ${batch.fileName}：${records.length} 条记录${batch.errorLines > 0 ? `，${batch.errorLines} 行失败` : ''}`,
      ),
    });
  },

  removeBatch: (batchId) => {
    const s = get();
    const batch = s.batches.find((b) => b.id === batchId);
    if (!batch) return;
    set({
      trials: s.trials.filter((r) => r.source !== batch.fileName),
      batches: s.batches.filter((b) => b.id !== batchId),
      dirty: true,
      editLog: logEdit(s, '数据', '移除批次', batchId, `移除批次 ${batch.fileName}`),
    });
  },

  clearAllTrials: () => {
    const s = get();
    set({
      trials: [],
      batches: [],
      dirty: true,
      editLog: logEdit(s, '数据', '清空', '', '清空全部导入数据'),
    });
  },

  markFixture: (isFixture) => {
    const s = get();
    set({
      trials: s.trials.map((r) => ({ ...r, isFixture })),
      batches: s.batches.map((b) => ({ ...b, isFixture })),
      dirty: true,
    });
  },

  snapshot: () => deepClone(get().config),

  diffAgainst: (other) => diffConfigs(other, get().config),
}));
