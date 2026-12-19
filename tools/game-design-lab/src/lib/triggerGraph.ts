/**
 * 技能触发图与循环风险分析。
 *
 * 设计原则：不能简单禁止所有循环。
 * 有冷却、次数限制或消耗约束的循环是合法设计；
 * 没有任何约束的循环才可能导致无限触发。
 *
 * 图的构造方式（全部公开，可复算）：
 * 1. 显式边：technique.triggers 中列出的下游剑诀。
 * 2. 隐式边：A 产生的输出事件恰好是 B 的触发事件。
 *    A 的输出事件由其数值推导，推导规则见 outputsOf()。
 * 3. 组合技节点：combo -> 其成员剑诀；triggers 中提到 combo 的剑诀 -> combo。
 *
 * 循环分类规则见 classifyCycle()。
 */

import type { ComboDefinition, Technique, TriggerEvent } from '../types/domain';

export type EdgeKind = 'explicit' | 'implicit' | 'combo';

export interface GraphEdge {
  from: string;
  to: string;
  kind: EdgeKind;
  /** 隐式边的依据：A 产生了哪个事件，恰好是 B 的触发事件。 */
  viaEvent?: TriggerEvent;
  reason: string;
}

export interface GraphNode {
  id: string;
  label: string;
  nodeType: 'technique' | 'combo';
  /** 该节点自身是否可能再次被同一轮链路触发。 */
  bounds: {
    cooldown: number;
    maxPerCast: number;
    consumesResource: boolean;
    allowBackEdge: boolean;
  };
}

export interface TriggerGraph {
  nodes: Map<string, GraphNode>;
  /** 邻接表：from -> edges */
  out: Map<string, GraphEdge[]>;
  edges: GraphEdge[];
}

export type CycleRisk = 'safe' | 'bounded' | 'dangerous';

export interface CycleReport {
  /** 循环节点序列，首尾相同。 */
  path: string[];
  labels: string[];
  risk: CycleRisk;
  /** 约束该循环的节点与原因。 */
  boundedBy: { nodeId: string; label: string; reason: string }[];
  /** 估算单次出招内该循环最多绕行次数。Infinity 表示无上限。 */
  estimatedMaxLoops: number;
  /** 触发该循环的边类型。 */
  edgeKinds: EdgeKind[];
  /** 说明。 */
  explanation: string;
  /** 建议。 */
  hint: string;
}

export interface GraphAnalysis {
  graph: TriggerGraph;
  cycles: CycleReport[];
  /** 循环枚举统计。dangerous / bounded 是安全关键结论，safe 仅用于展示。 */
  cycleStats: CycleStats;
  /** 不可达节点（没有任何入边且不是入口）。 */
  unreachable: string[];
  /** 无法满足的触发条件。 */
  unsatisfiable: { nodeId: string; label: string; reason: string }[];
  /** 无上限复制风险。 */
  unboundedCopy: { nodeId: string; label: string; reason: string }[];
  /** 冷却与概率异常。 */
  timingIssues: { nodeId: string; label: string; severity: 'error' | 'warning'; reason: string }[];
}

export interface CycleStats {
  dangerous: number;
  bounded: number;
  /** 实际保留的合法循环条数（受 safeDisplayLimit 限制）。 */
  safeShown: number;
  /**
   * 危险 / 受限循环的明细枚举是否被截断。
   * 为 true 时明细不完整，但 dangerousOrBoundedExists 仍然可靠。
   */
  safetyTruncated: boolean;
  /**
   * 是否存在危险或受限循环。由强连通分量判定，不受枚举截断影响，
   * 因此「为 false」可以作为「不存在危险循环」的可靠结论。
   */
  dangerousOrBoundedExists: boolean;
  /** 全图是否存在任何循环。 */
  anyCycleExists: boolean;
  /** 合法循环是否只展示了前 N 条。 */
  safeTruncated: boolean;
  /** 危险 / 受限循环的枚举上限。 */
  safetyLimit: number;
  /** 合法循环的展示上限。 */
  safeDisplayLimit: number;
  /** 参与环的节点数。 */
  cyclicNodeCount: number;
}

/** 合法循环默认只展示这么多条，避免淹没校验面板。 */
export const SAFE_DISPLAY_LIMIT = 40;
/** 危险 / 受限循环的枚举上限。超过即视为截断。 */
export const SAFETY_CYCLE_LIMIT = 2000;
/** DFS 节点访问预算，防止内容规模增长后卡死界面。 */
export const VISIT_BUDGET = 400_000;

/** 节点是否带硬性约束（能阻止同一次出招内再次触发）。 */
export function hasHardBound(node: GraphNode): boolean {
  const b = node.bounds;
  return b.maxPerCast > 0 || b.consumesResource || !b.allowBackEdge;
}

/** 节点是否带冷却。 */
export function hasCooldown(node: GraphNode): boolean {
  return node.bounds.cooldown > 0;
}

export interface CycleEnumeration {
  paths: string[][];
  /** 是否因为达到 maxCycles 或访问预算而提前停止。 */
  truncated: boolean;
  /** 是否存在至少一个环（由强连通分量判定，不受枚举截断影响）。 */
  hasCycle: boolean;
  /** 参与环的节点数（强连通分量内）。 */
  cyclicNodeCount: number;
}

/**
 * 强连通分量（迭代版 Tarjan，避免内容规模增长后递归爆栈）。
 * 只返回「含环」的分量：规模 ≥ 2，或规模为 1 但存在自环。
 */
export function cyclicComponents(
  graph: TriggerGraph,
  nodeFilter?: (node: GraphNode) => boolean,
): string[][] {
  const allowed = new Set<string>();
  for (const [id, node] of graph.nodes) {
    if (!nodeFilter || nodeFilter(node)) allowed.add(id);
  }

  let index = 0;
  const indices = new Map<string, number>();
  const lowlink = new Map<string, number>();
  const onStack = new Set<string>();
  const stack: string[] = [];
  const components: string[][] = [];

  const successors = (id: string): string[] => {
    const out: string[] = [];
    for (const e of graph.out.get(id) ?? []) {
      if (allowed.has(e.to)) out.push(e.to);
    }
    return out;
  };

  for (const root of allowed) {
    if (indices.has(root)) continue;

    // 显式调用栈：每个帧保存节点、当前邻居下标。
    const callStack: { id: string; succ: string[]; i: number }[] = [];
    indices.set(root, index);
    lowlink.set(root, index);
    index++;
    stack.push(root);
    onStack.add(root);
    callStack.push({ id: root, succ: successors(root), i: 0 });

    while (callStack.length > 0) {
      const frame = callStack[callStack.length - 1];
      if (frame.i < frame.succ.length) {
        const next = frame.succ[frame.i];
        frame.i++;
        if (!indices.has(next)) {
          indices.set(next, index);
          lowlink.set(next, index);
          index++;
          stack.push(next);
          onStack.add(next);
          callStack.push({ id: next, succ: successors(next), i: 0 });
        } else if (onStack.has(next)) {
          lowlink.set(frame.id, Math.min(lowlink.get(frame.id)!, indices.get(next)!));
        }
        continue;
      }

      // 该节点邻居已遍历完
      callStack.pop();
      if (callStack.length > 0) {
        const parent = callStack[callStack.length - 1];
        lowlink.set(parent.id, Math.min(lowlink.get(parent.id)!, lowlink.get(frame.id)!));
      }

      if (lowlink.get(frame.id) === indices.get(frame.id)) {
        const comp: string[] = [];
        while (true) {
          const w = stack.pop()!;
          onStack.delete(w);
          comp.push(w);
          if (w === frame.id) break;
        }
        const selfLoop =
          comp.length === 1 && (graph.out.get(comp[0]) ?? []).some((e) => e.to === comp[0]);
        if (comp.length >= 2 || selfLoop) components.push(comp);
      }
    }
  }

  return components;
}

/**
 * 枚举基本环。
 *
 * 先用强连通分量把搜索限制在真正可能成环的子图上，再在分量内做受限 DFS，
 * 只保留从环上最小节点开始的环以避免重复。
 *
 * 关键点：单个起点的 DFS 可能是指数级的，因此每个起点单独分配访问预算，
 * 并且**不会**因为某个起点耗尽预算就放弃其余起点——否则最小 ID 的节点会吃掉
 * 全部预算，导致明明存在的环一条都枚举不出来。
 */
export function enumerateCycles(
  graph: TriggerGraph,
  options: {
    maxCycles?: number;
    nodeFilter?: (node: GraphNode) => boolean;
    visitBudget?: number;
    perStartBudget?: number;
  } = {},
): CycleEnumeration {
  const maxCycles = options.maxCycles ?? SAFETY_CYCLE_LIMIT;
  const visitBudget = options.visitBudget ?? VISIT_BUDGET;
  const perStartBudget = options.perStartBudget ?? Math.max(2000, Math.floor(visitBudget / 20));
  const nodeFilter = options.nodeFilter;

  const components = cyclicComponents(graph, nodeFilter);
  const paths: string[][] = [];
  const seen = new Set<string>();
  let truncated = false;
  let totalVisits = 0;

  const normalize = (path: string[]): string => {
    const ring = path.slice(0, -1);
    if (ring.length === 0) return '';
    let minIdx = 0;
    for (let i = 1; i < ring.length; i++) {
      if (ring[i] < ring[minIdx]) minIdx = i;
    }
    const rotated = [...ring.slice(minIdx), ...ring.slice(0, minIdx)];
    return rotated.join('>');
  };

  let stop = false;

  for (const component of components) {
    if (stop) break;
    const inComponent = new Set(component);
    const ids = [...component].sort();

    for (const start of ids) {
      if (paths.length >= maxCycles || totalVisits >= visitBudget) {
        truncated = true;
        stop = true;
        break;
      }

      let startVisits = 0;
      let startExhausted = false;
      const stack: string[] = [start];
      const onStack = new Set<string>([start]);

      const dfs = (current: string) => {
        for (const edge of graph.out.get(current) ?? []) {
          if (paths.length >= maxCycles || totalVisits >= visitBudget || startVisits >= perStartBudget) {
            truncated = true;
            startExhausted = true;
            return;
          }
          startVisits++;
          totalVisits++;
          const next = edge.to;
          if (!inComponent.has(next)) continue;

          if (next === start) {
            const path = [...stack, start];
            const key = normalize(path);
            if (key && !seen.has(key)) {
              seen.add(key);
              paths.push(path);
            }
            continue;
          }
          if (next < start) continue; // 只保留从最小节点开始的环，避免重复
          if (onStack.has(next)) continue;
          onStack.add(next);
          stack.push(next);
          dfs(next);
          stack.pop();
          onStack.delete(next);
          if (startExhausted) return;
        }
      };

      dfs(start);
    }
  }

  const cyclicNodeCount = components.reduce((sum, c) => sum + c.length, 0);

  return {
    paths,
    truncated,
    hasCycle: components.length > 0,
    cyclicNodeCount,
  };
}

/**
 * 枚举基本环（兼容旧调用）。返回的环已去重（按最小节点 ID 旋转归一化）。
 * 注意：这是全图枚举，结果会被 maxCycles 截断，
 * 安全关键结论请使用 analyzeTriggerGraph()，它对危险 / 受限循环单独做完整枚举。
 */
export function findElementaryCycles(graph: TriggerGraph, maxCycles = 400): string[][] {
  return enumerateCycles(graph, { maxCycles }).paths;
}

/**
 * 推导一个节点会产生哪些触发事件。
 * 规则公开如下，编辑器与测试使用同一套推导：
 * - 有伤害（damageMult > 0 或 baseDamage > 0）→ onHit / onCrit / onKill
 * - pierce > 0 或 attackCount > 1 → onProjectileHit
 * - pierce > 1 → onPierce
 * - archetype 为 zone，或 duration > 0 → onEnemyEnter
 * - archetype 为 sustain → onHurt
 * - archetype 为 control → onDodge
 * - rarity 为 dual / triple（组合技）→ onFormation
 */
export function outputsOf(t: Technique): TriggerEvent[] {
  const out = new Set<TriggerEvent>();
  const hasDamage = t.damageMult > 0 || t.baseDamage > 0;
  if (hasDamage) {
    out.add('onHit');
    out.add('onCrit');
    out.add('onKill');
  }
  if (t.pierce > 0 || t.attackCount > 1) out.add('onProjectileHit');
  if (t.pierce > 1) out.add('onPierce');
  if (t.archetype === 'zone' || t.duration > 0) out.add('onEnemyEnter');
  if (t.archetype === 'sustain') out.add('onHurt');
  if (t.archetype === 'control') out.add('onDodge');
  if (t.rarity === 'dual' || t.rarity === 'triple') out.add('onFormation');
  return Array.from(out);
}

export function buildTriggerGraph(
  techniques: readonly Technique[],
  combos: readonly ComboDefinition[],
): TriggerGraph {
  const nodes = new Map<string, GraphNode>();
  const out = new Map<string, GraphEdge[]>();
  const edges: GraphEdge[] = [];

  for (const t of techniques) {
    nodes.set(t.id, {
      id: t.id,
      label: t.name,
      nodeType: 'technique',
      bounds: {
        cooldown: t.loopGuard.cooldown,
        maxPerCast: t.loopGuard.maxPerCast,
        consumesResource: t.loopGuard.consumesResource,
        allowBackEdge: t.loopGuard.allowBackEdge,
      },
    });
  }
  for (const c of combos) {
    nodes.set(`combo:${c.id}`, {
      id: `combo:${c.id}`,
      label: `组合技·${c.name}`,
      nodeType: 'combo',
      bounds: {
        cooldown: c.cooldown,
        maxPerCast: c.recursive ? 0 : 1,
        consumesResource: false,
        allowBackEdge: c.recursive,
      },
    });
  }

  const push = (edge: GraphEdge) => {
    edges.push(edge);
    const list = out.get(edge.from);
    if (list) list.push(edge);
    else out.set(edge.from, [edge]);
  };

  const byId = new Map(techniques.map((t) => [t.id, t]));

  // 1. 显式边
  for (const t of techniques) {
    for (const targetId of t.triggers) {
      if (!byId.has(targetId)) continue; // 无效引用由校验模块报告
      push({
        from: t.id,
        to: targetId,
        kind: 'explicit',
        reason: `${t.name} 的「触发下游」字段列出了 ${byId.get(targetId)!.name}`,
      });
    }
    for (const comboId of t.triggers) {
      if (!nodes.has(`combo:${comboId}`)) continue;
      push({
        from: t.id,
        to: `combo:${comboId}`,
        kind: 'combo',
        reason: `${t.name} 的「触发下游」字段列出了组合技 ${comboId}`,
      });
    }
  }

  // 2. 隐式边
  const eventIndex = new Map<TriggerEvent, Technique[]>();
  for (const t of techniques) {
    const list = eventIndex.get(t.triggerEvent);
    if (list) list.push(t);
    else eventIndex.set(t.triggerEvent, [t]);
  }
  for (const t of techniques) {
    for (const ev of outputsOf(t)) {
      for (const target of eventIndex.get(ev) ?? []) {
        if (target.id === t.id) continue; // 自环单独处理
        push({
          from: t.id,
          to: target.id,
          kind: 'implicit',
          viaEvent: ev,
          reason: `${t.name} 会产生「${ev}」事件，而 ${target.name} 恰好以该事件为触发条件`,
        });
      }
    }
    // 自环
    if (outputsOf(t).includes(t.triggerEvent)) {
      push({
        from: t.id,
        to: t.id,
        kind: 'implicit',
        viaEvent: t.triggerEvent,
        reason: `${t.name} 以「${t.triggerEvent}」为触发条件，同时自身又会产生该事件`,
      });
    }
    for (const targetId of t.triggers) {
      if (targetId === t.id) {
        push({
          from: t.id,
          to: t.id,
          kind: 'explicit',
          reason: `${t.name} 的「触发下游」字段列出了自己`,
        });
      }
    }
  }

  // 3. 组合技边
  for (const c of combos) {
    for (const memberId of c.techniques) {
      if (!byId.has(memberId)) continue;
      push({
        from: `combo:${c.id}`,
        to: memberId,
        kind: 'combo',
        reason: `组合技 ${c.name} 发动时会带动成员剑诀 ${byId.get(memberId)!.name}`,
      });
    }
  }

  return { nodes, out, edges };
}

/**
 * 分类一个循环。
 *
 * dangerous：环上没有任何节点能阻止自身在同一轮链路里再次触发。
 * bounded  ：环上存在约束，但仅靠冷却或仅靠「不允许回边」，仍有失控风险。
 * safe     ：环上存在硬性约束（次数上限或资源消耗）。
 */
export function classifyCycle(path: string[], graph: TriggerGraph): CycleReport {
  const ring = path.slice(0, -1);
  const boundedBy: CycleReport['boundedBy'] = [];
  let estimatedMaxLoops = Infinity;

  for (const id of ring) {
    const node = graph.nodes.get(id);
    if (!node) continue;
    const b = node.bounds;
    if (b.maxPerCast > 0) {
      boundedBy.push({ nodeId: id, label: node.label, reason: `单次出招最多触发 ${b.maxPerCast} 次` });
      estimatedMaxLoops = Math.min(estimatedMaxLoops, b.maxPerCast);
    }
    if (b.consumesResource) {
      boundedBy.push({ nodeId: id, label: node.label, reason: '每次触发消耗资源（剑意 / 层数 / 充能）' });
      estimatedMaxLoops = Math.min(estimatedMaxLoops, 1);
    }
    if (!b.allowBackEdge) {
      boundedBy.push({ nodeId: id, label: node.label, reason: '不允许被自己的上游再次触发' });
      estimatedMaxLoops = Math.min(estimatedMaxLoops, 1);
    }
    if (b.cooldown > 0) {
      boundedBy.push({ nodeId: id, label: node.label, reason: `内置冷却 ${b.cooldown} 秒` });
      // 冷却只能限制时间上的重复，不能限制单次出招内的链式重复。
      // 因此它不改变 estimatedMaxLoops，只降低风险等级。
    }
  }

  const hasHard = ring.some((id) => {
    const node = graph.nodes.get(id);
    return !!node && hasHardBound(node);
  });
  const hasCool = ring.some((id) => {
    const node = graph.nodes.get(id);
    return !!node && hasCooldown(node);
  });

  let risk: CycleRisk;
  let explanation: string;
  let hint: string;

  if (!hasHard && !hasCool) {
    risk = 'dangerous';
    explanation = '环上没有任何节点带冷却、次数上限或资源消耗，同一次出招内可能无限绕行。';
    hint = '给环上任意一个节点加上内置冷却、单次出招触发上限，或让它消耗资源。';
  } else if (!hasHard && hasCool) {
    risk = 'bounded';
    explanation = '环上只有冷却约束。冷却能限制时间上的重复，但同一次出招内仍可能连续绕行。';
    hint = '建议再加单次出招触发上限或资源消耗，避免高密度命中时爆发式连锁。';
  } else {
    risk = 'safe';
    explanation = '环上存在硬性约束（次数上限、资源消耗或禁止回边），循环不会无限展开。';
    hint = '这是合法循环，无需修改。';
  }

  const edgeKinds: EdgeKind[] = [];
  for (let i = 0; i < path.length - 1; i++) {
    const from = path[i];
    const to = path[i + 1];
    const edge = (graph.out.get(from) ?? []).find((e) => e.to === to);
    if (edge) edgeKinds.push(edge.kind);
  }

  return {
    path,
    labels: path.map((id) => graph.nodes.get(id)?.label ?? id),
    risk,
    boundedBy,
    estimatedMaxLoops,
    edgeKinds,
    explanation,
    hint,
  };
}

/** 判断一个触发条件在给定槽位上是否可能满足。 */
export function checkSatisfiable(t: Technique): string | null {
  // 概率为 0 时无论触发条件是什么都不会生效，必须最先判断，
  // 否则会被下面各条件的提前返回跳过。
  if (t.triggerChance <= 0) {
    return '触发概率为 0 或负数，该剑诀永远不会生效。';
  }
  const cond = t.triggerCondition;
  if (cond === 'always') return null;
  if (cond === 'intentFull' && !t.slots.includes('ult')) {
    return '「剑意已满」只在绝技槽有意义，但该剑诀没有装配到绝技槽。';
  }
  if (cond === 'afterDodge' && !t.slots.includes('dash')) {
    return '「刚完成闪避」要求剑诀与闪避相关，但该剑诀没有装配到闪避槽。';
  }
  if (cond === 'targetBurning' && t.school !== 'lantern' && !t.schools.includes('lantern')) {
    return '「目标灼烧中」需要燃灯来源，但该剑诀不属于燃灯，也没有燃灯协同。';
  }
  if (cond === 'targetMarked' && t.school !== 'thunder' && !t.schools.includes('thunder')) {
    return '「目标带雷印」需要鸣雷来源，但该剑诀不属于鸣雷，也没有鸣雷协同。';
  }
  if (cond === 'comboReady' && t.rarity === 'basic') {
    return '「组合技就绪」用于组合技自身，基础剑诀不应使用该条件。';
  }
  if (cond === 'stacksFull' && t.maxStacks <= 1) {
    return '「叠加层数已满」要求最大叠加层数大于 1。';
  }
  if (cond === 'targetCountAtLeast' && t.maxTargets <= 1) {
    return '「范围内目标数达标」要求最大目标数大于 1。';
  }
  return null;
}

/** 完整图分析。 */
export function analyzeTriggerGraph(
  techniques: readonly Technique[],
  combos: readonly ComboDefinition[],
): GraphAnalysis {
  const graph = buildTriggerGraph(techniques, combos);

  // 安全关键部分：危险环与受限环恰好是「全部节点都没有硬性约束」的诱导子图上的环。
  // 这是一个精确划分，不是近似：
  //   环上存在硬性约束节点 → safe；环上不存在 → dangerous 或 bounded。
  // 因此只要在这个子图上做完整枚举，就不会因为全图环数爆炸而漏掉危险环。
  const safetyEnum = enumerateCycles(graph, {
    nodeFilter: (node) => !hasHardBound(node),
    maxCycles: SAFETY_CYCLE_LIMIT,
  });
  const safetyCycles = safetyEnum.paths.map((p) => classifyCycle(p, graph));

  // 展示部分：合法循环数量可能极大，只保留前 SAFE_DISPLAY_LIMIT 条。
  const displayEnum = enumerateCycles(graph, { maxCycles: SAFE_DISPLAY_LIMIT });
  const safeCycles = displayEnum.paths
    .map((p) => classifyCycle(p, graph))
    .filter((c) => c.risk === 'safe');

  const cycles: CycleReport[] = [...safetyCycles, ...safeCycles];
  const cycleStats: CycleStats = {
    dangerous: safetyCycles.filter((c) => c.risk === 'dangerous').length,
    bounded: safetyCycles.filter((c) => c.risk === 'bounded').length,
    safeShown: safeCycles.length,
    safetyTruncated: safetyEnum.truncated,
    dangerousOrBoundedExists: safetyEnum.hasCycle,
    anyCycleExists: displayEnum.hasCycle,
    safeTruncated: displayEnum.truncated || safeCycles.length >= SAFE_DISPLAY_LIMIT,
    safetyLimit: SAFETY_CYCLE_LIMIT,
    safeDisplayLimit: SAFE_DISPLAY_LIMIT,
    cyclicNodeCount: displayEnum.cyclicNodeCount,
  };

  // 入口节点：没有任何入边的节点视为入口，不算不可达。
  const inDegree = new Map<string, number>();
  for (const id of graph.nodes.keys()) inDegree.set(id, 0);
  for (const e of graph.edges) inDegree.set(e.to, (inDegree.get(e.to) ?? 0) + 1);

  const unreachable: string[] = [];
  const queue: string[] = [];
  for (const [id, deg] of inDegree) {
    if (deg === 0) queue.push(id);
  }
  const visited = new Set<string>(queue);
  while (queue.length > 0) {
    const cur = queue.shift()!;
    for (const e of graph.out.get(cur) ?? []) {
      if (!visited.has(e.to)) {
        visited.add(e.to);
        queue.push(e.to);
      }
    }
  }
  for (const id of graph.nodes.keys()) {
    if (!visited.has(id)) unreachable.push(id);
  }

  const unsatisfiable: GraphAnalysis['unsatisfiable'] = [];
  const unboundedCopy: GraphAnalysis['unboundedCopy'] = [];
  const timingIssues: GraphAnalysis['timingIssues'] = [];

  for (const t of techniques) {
    const reason = checkSatisfiable(t);
    if (reason) unsatisfiable.push({ nodeId: t.id, label: t.name, reason });

    const copiesOthers =
      t.archetype === 'echo' || t.archetype === 'summon' || t.archetype === 'spread';
    if (copiesOthers && t.loopGuard.maxPerCast <= 0 && !t.loopGuard.consumesResource) {
      unboundedCopy.push({
        nodeId: t.id,
        label: t.name,
        reason:
          t.archetype === 'echo'
            ? '复制类剑诀没有单次出招触发上限，复制出的剑影可能继续复制。'
            : t.archetype === 'summon'
              ? '协攻单位没有单次出招触发上限，可能无限增殖。'
              : '扩散类剑诀没有单次出招触发上限，可能无限蔓延。',
      });
    }

    if (t.triggerChance > 1) {
      timingIssues.push({ nodeId: t.id, label: t.name, severity: 'error', reason: `触发概率 ${t.triggerChance} 超过 1。` });
    }
    if (t.triggerChance < 0) {
      timingIssues.push({ nodeId: t.id, label: t.name, severity: 'error', reason: `触发概率 ${t.triggerChance} 小于 0。` });
    }
    if (t.triggerChance === 1 && t.loopGuard.cooldown === 0 && t.loopGuard.maxPerCast <= 0) {
      timingIssues.push({
        nodeId: t.id,
        label: t.name,
        severity: 'warning',
        reason: '必定触发且没有任何冷却或次数限制。',
      });
    }
    if (t.loopGuard.cooldown < 0) {
      timingIssues.push({ nodeId: t.id, label: t.name, severity: 'error', reason: `内置冷却 ${t.loopGuard.cooldown} 为负数。` });
    }
    if (t.loopGuard.cooldown > 0 && t.loopGuard.cooldown < 0.05) {
      timingIssues.push({
        nodeId: t.id,
        label: t.name,
        severity: 'warning',
        reason: `内置冷却 ${t.loopGuard.cooldown} 秒短于一个 60Hz 模拟帧（0.0167 秒）的三倍，实际可能每帧都触发。`,
      });
    }
    if (t.loopGuard.maxPerCast < 0) {
      timingIssues.push({ nodeId: t.id, label: t.name, severity: 'error', reason: '单次出招触发上限为负数。' });
    }
    if (t.duration < 0) {
      timingIssues.push({ nodeId: t.id, label: t.name, severity: 'error', reason: `持续时间 ${t.duration} 为负数。` });
    }
    if (t.damageMult < 0 || t.baseDamage < 0) {
      timingIssues.push({ nodeId: t.id, label: t.name, severity: 'error', reason: '伤害为负数。' });
    }
  }

  return { graph, cycles, cycleStats, unreachable, unsatisfiable, unboundedCopy, timingIssues };
}
