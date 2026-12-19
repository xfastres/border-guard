/**
 * 初始候选内容聚合入口。
 *
 * 事实边界：
 * - 本文件聚合的所有条目 status 均为 'candidate'（候选设计），不等于已确认的正式游戏内容，
 *   也不等于已接入 Godot 工程。已实现的真实数值只在 src/data/gameBaseline.ts。
 * - 聚合过程只做两件事：深拷贝（避免污染模块级常量）与补齐进化双向引用。
 *   不改写任何数值、不新增、不删除条目。
 * - 进化双向引用是校验规则的要求（validateConfig 会报 evolve-asymmetric），
 *   因此这里从「进阶 / 组合技的 evolvesFrom」反向补齐「基础剑诀的 evolvesTo」。
 */

import type { LabConfig, School, Technique } from '../types/domain';
import { deepClone } from '../lib/util';
import { SCHEMA_VERSION } from '../lib/schema';
import { RETURN_EDGE_BASIC } from './techniques.returnEdge';
import { THUNDER_BASIC } from './techniques.thunder';
import { LANTERN_BASIC } from './techniques.lantern';
import { ADVANCED_TECHNIQUES } from './techniques.advanced';
import { DUAL_COMBO_TECHNIQUES, TRIPLE_COMBO_TECHNIQUES, COMBO_DEFINITIONS } from './techniques.combos';
import { ENEMIES } from './enemies';
import { BUILDS } from './builds';
import { TIMELINES } from './timelines';

/** 配额要求（来自研发任务书），用于自检与测试断言。 */
export const QUOTA = {
  basicPerSchool: 20,
  advancedPerSchool: 10,
  dualPerPair: 6,
  triple: 6,
  builds: 12,
  normalEnemies: 12,
  eliteEnemies: 6,
  bossEnemies: 3,
} as const;

const SCHOOLS: School[] = ['returnEdge', 'thunder', 'lantern'];

export interface SeedIssue {
  kind: 'dangling-evolve-from' | 'dangling-combo-technique' | 'dangling-build-technique' | 'dangling-timeline-enemy';
  owner: string;
  ref: string;
}

export interface SeedReport {
  counts: {
    techniques: number;
    basic: Record<School, number>;
    advanced: Record<School, number>;
    dual: number;
    triple: number;
    combos: number;
    builds: number;
    enemies: number;
    normal: number;
    elite: number;
    boss: number;
    timelines: number;
  };
  quotaMet: boolean;
  quotaGaps: string[];
  issues: SeedIssue[];
}

function countBy<T>(items: T[], key: (item: T) => string): Record<string, number> {
  const out: Record<string, number> = {};
  for (const item of items) {
    const k = key(item);
    out[k] = (out[k] ?? 0) + 1;
  }
  return out;
}

/**
 * 补齐进化双向引用：把 evolvesFrom 反向写回 evolvesTo。
 * 返回悬空引用（指向不存在的剑诀），交给 validateConfig 统一报错，这里不静默丢弃。
 */
function backfillEvolution(techniques: Technique[]): SeedIssue[] {
  const issues: SeedIssue[] = [];
  const byId = new Map(techniques.map((t) => [t.id, t] as const));

  for (const t of techniques) {
    for (const ref of t.evolvesFrom) {
      const src = byId.get(ref);
      if (!src) {
        issues.push({ kind: 'dangling-evolve-from', owner: t.id, ref });
        continue;
      }
      if (!src.evolvesTo.includes(t.id)) src.evolvesTo.push(t.id);
    }
  }

  // 稳定排序，避免不同运行顺序导致的 diff 抖动
  for (const t of techniques) {
    t.evolvesTo.sort();
    t.evolvesFrom.sort();
  }
  return issues;
}

function collectRefIssues(
  techniques: Technique[],
  combos: { id: string; techniques: string[] }[],
  builds: { id: string; slots: Record<string, string[]> }[],
  timelines: { id: string; segments: { enemyId: string }[] }[],
  enemies: { id: string }[],
): SeedIssue[] {
  const issues: SeedIssue[] = [];
  const techIds = new Set(techniques.map((t) => t.id));
  const enemyIds = new Set(enemies.map((e) => e.id));

  for (const c of combos) {
    for (const ref of c.techniques) {
      if (!techIds.has(ref)) issues.push({ kind: 'dangling-combo-technique', owner: c.id, ref });
    }
  }
  for (const b of builds) {
    for (const list of Object.values(b.slots)) {
      for (const ref of list) {
        if (!techIds.has(ref)) issues.push({ kind: 'dangling-build-technique', owner: b.id, ref });
      }
    }
  }
  for (const tl of timelines) {
    for (const seg of tl.segments) {
      if (!enemyIds.has(seg.enemyId)) {
        issues.push({ kind: 'dangling-timeline-enemy', owner: tl.id, ref: seg.enemyId });
      }
    }
  }
  return issues;
}

function buildSeed(): { config: LabConfig; report: SeedReport } {
  const techniques: Technique[] = deepClone([
    ...RETURN_EDGE_BASIC,
    ...THUNDER_BASIC,
    ...LANTERN_BASIC,
    ...ADVANCED_TECHNIQUES,
    ...DUAL_COMBO_TECHNIQUES,
    ...TRIPLE_COMBO_TECHNIQUES,
  ]);
  const combos = deepClone(COMBO_DEFINITIONS);
  const builds = deepClone(BUILDS);
  const enemies = deepClone(ENEMIES);
  const timelines = deepClone(TIMELINES);

  const issues = [
    ...backfillEvolution(techniques),
    ...collectRefIssues(techniques, combos, builds, timelines, enemies),
  ];

  const basic = techniques.filter((t) => t.rarity === 'basic');
  const advanced = techniques.filter((t) => t.rarity === 'advanced');
  const basicBySchool = countBy(basic, (t) => t.school);
  const advancedBySchool = countBy(advanced, (t) => t.school);

  const counts = {
    techniques: techniques.length,
    basic: {
      returnEdge: basicBySchool.returnEdge ?? 0,
      thunder: basicBySchool.thunder ?? 0,
      lantern: basicBySchool.lantern ?? 0,
    },
    advanced: {
      returnEdge: advancedBySchool.returnEdge ?? 0,
      thunder: advancedBySchool.thunder ?? 0,
      lantern: advancedBySchool.lantern ?? 0,
    },
    dual: techniques.filter((t) => t.rarity === 'dual').length,
    triple: techniques.filter((t) => t.rarity === 'triple').length,
    combos: combos.length,
    builds: builds.length,
    enemies: enemies.length,
    normal: enemies.filter((e) => e.tier === 'normal').length,
    elite: enemies.filter((e) => e.tier === 'elite').length,
    boss: enemies.filter((e) => e.tier === 'boss').length,
    timelines: timelines.length,
  };

  const quotaGaps: string[] = [];
  for (const s of SCHOOLS) {
    if (counts.basic[s] < QUOTA.basicPerSchool) {
      quotaGaps.push(`基础剑诀 ${s}：${counts.basic[s]}/${QUOTA.basicPerSchool}`);
    }
    if (counts.advanced[s] < QUOTA.advancedPerSchool) {
      quotaGaps.push(`进阶剑诀 ${s}：${counts.advanced[s]}/${QUOTA.advancedPerSchool}`);
    }
  }
  if (counts.dual < QUOTA.dualPerPair * 3) {
    quotaGaps.push(`双派组合技：${counts.dual}/${QUOTA.dualPerPair * 3}`);
  }
  if (counts.triple < QUOTA.triple) quotaGaps.push(`三派组合技：${counts.triple}/${QUOTA.triple}`);
  if (counts.builds < QUOTA.builds) quotaGaps.push(`构筑：${counts.builds}/${QUOTA.builds}`);
  if (counts.normal < QUOTA.normalEnemies) quotaGaps.push(`普通敌人：${counts.normal}/${QUOTA.normalEnemies}`);
  if (counts.elite < QUOTA.eliteEnemies) quotaGaps.push(`精英敌人：${counts.elite}/${QUOTA.eliteEnemies}`);
  if (counts.boss < QUOTA.bossEnemies) quotaGaps.push(`首领：${counts.boss}/${QUOTA.bossEnemies}`);

  const config: LabConfig = {
    schemaVersion: SCHEMA_VERSION,
    configVersion: 1,
    updatedAt: 0,
    techniques,
    combos,
    builds,
    enemies,
    timelines,
  };

  return {
    config,
    report: {
      counts,
      quotaMet: quotaGaps.length === 0,
      quotaGaps,
      issues,
    },
  };
}

let cached: { config: LabConfig; report: SeedReport } | null = null;

function getSeed(): { config: LabConfig; report: SeedReport } {
  if (!cached) cached = buildSeed();
  return cached;
}

/** 初始候选配置。每次调用返回全新深拷贝，可安全写入 store。 */
export function seedConfig(): LabConfig {
  return deepClone(getSeed().config);
}

/** 初始候选内容的自检报告（配额与悬空引用）。 */
export function seedReport(): SeedReport {
  return deepClone(getSeed().report);
}
