/**
 * 首页「当前值得关注的问题」。
 *
 * 规则：
 *   - 只列出真正影响设计的问题，最多 3 个，按严重程度排序。
 *   - 每个问题都能直接定位到对应位置。
 *   - 没有问题时返回空数组，不制造虚假的待办事项。
 *
 * 这里刻意不展示全部校验结果。完整校验在「更多工具 → 原始配置」里。
 */

import type { LabConfig, TrialRecord, ImportBatch } from '../types/domain';
import { validateConfig } from './validation';
import { analyzeTriggerGraph } from './triggerGraph';
import type { PageKey } from './nav';

export type IssueSeverity = 'high' | 'medium';

export interface AttentionItem {
  id: string;
  severity: IssueSeverity;
  /** 一句话问题描述。 */
  title: string;
  /** 为什么这值得注意。 */
  why: string;
  /** 点击后跳到哪里。 */
  target: PageKey;
  /** 跳转后要定位的对象 ID（可选）。 */
  targetId?: string;
  /** 按钮文字。 */
  actionLabel: string;
}

/** 最多展示的问题数量。 */
export const MAX_ATTENTION = 3;

export function deriveAttention(
  config: LabConfig,
  trials: readonly TrialRecord[],
  batches: readonly ImportBatch[],
): AttentionItem[] {
  const items: AttentionItem[] = [];
  const validation = validateConfig(config);
  const graph = analyzeTriggerGraph(config.techniques, config.combos);

  // 1. 存在无限触发风险的构筑（最严重，排在最前）
  const dangerous = graph.cycles.filter((c) => c.risk === 'dangerous');
  if (dangerous.length > 0) {
    const involved = new Set(dangerous.flatMap((c) => c.path));
    // 找出哪些构筑实际装配了这条危险链上的剑诀
    const affected = config.builds.filter((b) =>
      Object.values(b.slots).some((list) => list.some((id) => involved.has(id))),
    );
    items.push({
      id: 'dangerous-cycle',
      severity: 'high',
      title:
        affected.length > 0
          ? `有 ${affected.length} 套构筑存在无限触发风险`
          : `有 ${dangerous.length} 组剑诀互相触发且没有冷却保护`,
      why:
        affected.length > 0
          ? `例如「${affected[0].name}」。这些剑诀会互相触发且没有内置冷却，可能导致伤害无限叠加。`
          : '这些剑诀会互相触发且没有内置冷却。虽然目前没有构筑装配它们，但一旦装配就会出问题。',
      target: 'tech-builds',
      targetId: affected[0]?.id,
      actionLabel: affected.length > 0 ? '查看这套构筑' : '查看触发关系',
    });
  }

  // 2. 无法正常触发的剑诀：触发条件永远不成立，或没有任何入边且不是入口。
  const neverTrigger = validation.issues.filter(
    (i) => i.rule === 'unsatisfiable-condition' || i.rule === 'unreachable-node',
  );
  if (neverTrigger.length > 0) {
    items.push({
      id: 'never-trigger',
      severity: 'high',
      title: `有 ${neverTrigger.length} 张剑诀无法正常触发`,
      why: '这些剑诀的触发条件在游戏里永远不会成立，或者没有任何技能能触发它，装上去也没有效果。',
      target: 'tech-list',
      targetId: neverTrigger[0].targetId,
      actionLabel: '查看这些剑诀',
    });
  }

  // 3. 导入的数据还没分析过
  if (trials.length > 0) {
    const latest = batches[0];
    const real = trials.filter((t) => !t.isFixture).length;
    items.push({
      id: 'unanalyzed-data',
      severity: 'medium',
      title: `已导入 ${trials.length} 条战斗数据，尚未查看结论`,
      why:
        real > 0
          ? `其中 ${real} 条是真实模拟结果。查看结论可以知道哪套构筑表现最好、主动操作有没有收益。`
          : '这些数据全部标记为测试夹具，不能用于设计结论。可以导入真实的测试结果。',
      target: 'ana-conclusions',
      actionLabel: '查看分析结论',
    });
  } else if (config.techniques.length > 0) {
    items.push({
      id: 'no-data',
      severity: 'medium',
      title: '还没有导入任何战斗测试结果',
      why: '导入一次测试结果，就能看到不同流派在相同条件下的表现区别。',
      target: 'ana-import',
      actionLabel: '导入测试结果',
    });
  }

  // 4. 引用完整性错误（断链）
  const brokenRefs = validation.issues.filter(
    (i) => i.severity === 'error' && (i.rule.startsWith('dangling-') || i.rule === 'build-dangling-technique' || i.rule === 'combo-dangling-member'),
  );
  if (brokenRefs.length > 0) {
    items.push({
      id: 'broken-refs',
      severity: 'high',
      title: `有 ${brokenRefs.length} 处配置引用了不存在的内容`,
      why: '例如剑诀引用了已被删除的另一张剑诀，或者构筑装配了不存在的剑诀。',
      target: 'more-config',
      actionLabel: '查看校验结果',
    });
  }

  // 排序：高优先级在前；同类问题保持上面的顺序。
  items.sort((a, b) => (a.severity === b.severity ? 0 : a.severity === 'high' ? -1 : 1));

  return items.slice(0, MAX_ATTENTION);
}

/** 最近修改的内容，用于「继续上次工作」。 */
export interface RecentItem {
  id: string;
  kind: 'technique' | 'build' | 'wave' | 'enemy';
  name: string;
  /** 一句话说明。 */
  summary: string;
  target: PageKey;
  targetId: string;
}

/**
 * 最近修改的内容，用于「继续上次工作」。
 *
 * 刻意混合各类型，而不是只堆叠同一类：
 * 只显示剑诀会让用户以为这个工具只有剑诀。
 */
export function deriveRecent(config: LabConfig, limit = 4): RecentItem[] {
  const items: RecentItem[] = [];

  // 每类取一条，轮流填充，保证类型多样。
  const pools: RecentItem[][] = [
    config.builds.map((b) => ({
      id: `build-${b.id}`,
      kind: 'build' as const,
      name: b.name,
      summary: b.summary || b.playstyle || '一套剑谱搭配',
      target: 'tech-builds' as const,
      targetId: b.id,
    })),
    config.techniques.map((t) => ({
      id: `tech-${t.id}`,
      kind: 'technique' as const,
      name: t.name,
      summary: t.description || t.designIntent || '一张剑诀',
      target: 'tech-list' as const,
      targetId: t.id,
    })),
    config.timelines.map((w) => ({
      id: `wave-${w.id}`,
      kind: 'wave' as const,
      name: w.name,
      summary: w.summary || `时长 ${Math.round(w.duration / 60)} 分钟的怪潮`,
      target: 'wave-editor' as const,
      targetId: w.id,
    })),
    config.enemies.map((e) => ({
      id: `enemy-${e.id}`,
      kind: 'enemy' as const,
      name: e.name,
      summary: e.counterplay || e.silhouette || '一种敌人',
      target: 'enemy-list' as const,
      targetId: e.id,
    })),
  ];

  const cursors = pools.map(() => 0);
  let added = 0;
  let round = 0;
  while (added < limit && round < 20) {
    let progressed = false;
    for (let i = 0; i < pools.length && added < limit; i++) {
      const item = pools[i][cursors[i]];
      if (!item) continue;
      items.push(item);
      cursors[i]++;
      added++;
      progressed = true;
    }
    if (!progressed) break;
    round++;
  }

  return items;
}
