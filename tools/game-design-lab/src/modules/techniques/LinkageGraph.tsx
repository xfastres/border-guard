import React, { useMemo, useState } from 'react';
import type { Technique } from '../../types/domain';
import { RARITY_NAME, SCHOOL_NAME, SLOT_NAME } from '../../types/domain';
import { useLab } from '../../store/useLab';
import { analyzeTriggerGraph } from '../../lib/triggerGraph';
import { Callout, Empty, Panel, SchoolTag, Tag } from '../../components/ui';
import { SCHOOL_COLOR } from '../../components/EChart';

type EdgeFilter = 'all' | 'explicit' | 'implicit' | 'combo' | 'evolve' | 'conflict';

/**
 * 技能联动可视化。
 * 展示触发链、依赖关系、组合技解锁条件、进化路径、冲突关系和循环触发风险。
 */
export function LinkageGraph({
  selectedId,
  onSelect,
}: {
  selectedId: string | null;
  onSelect: (id: string) => void;
}) {
  const config = useLab((s) => s.config);
  const [edgeFilter, setEdgeFilter] = useState<EdgeFilter>('all');
  const [scope, setScope] = useState<'all' | 'selected'>('all');
  const [showSafeCycles, setShowSafeCycles] = useState(false);

  const analysis = useMemo(
    () => analyzeTriggerGraph(config.techniques, config.combos),
    [config.techniques, config.combos],
  );

  const byId = useMemo(() => new Map(config.techniques.map((t) => [t.id, t])), [config.techniques]);

  // 只保留与选中剑诀连通的节点（scope = selected）
  const visibleNodes = useMemo(() => {
    if (scope === 'all' || !selectedId) return null;
    const keep = new Set<string>([selectedId]);
    let changed = true;
    let guard = 0;
    while (changed && guard++ < 20) {
      changed = false;
      for (const e of analysis.graph.edges) {
        if (keep.has(e.from) && !keep.has(e.to)) {
          keep.add(e.to);
          changed = true;
        }
        if (keep.has(e.to) && !keep.has(e.from)) {
          keep.add(e.from);
          changed = true;
        }
      }
    }
    return keep;
  }, [scope, selectedId, analysis.graph.edges]);

  // 进化与冲突边（不在触发图里）
  const extraEdges = useMemo(() => {
    const out: { from: string; to: string; kind: 'evolve' | 'conflict'; reason: string }[] = [];
    for (const t of config.techniques) {
      for (const target of t.evolvesTo) {
        if (byId.has(target)) out.push({ from: t.id, to: target, kind: 'evolve', reason: `${t.name} 可进化为 ${byId.get(target)!.name}` });
      }
      for (const c of t.conflictsWith) {
        if (byId.has(c) && t.id < c) out.push({ from: t.id, to: c, kind: 'conflict', reason: `${t.name} 与 ${byId.get(c)!.name} 冲突` });
      }
    }
    return out;
  }, [config.techniques, byId]);

  // 布局：按品质分层
  const layout = useMemo(() => {
    const layerOrder = ['basic', 'advanced', 'dual', 'triple'] as const;
    const layers: Technique[][] = layerOrder.map((r) => config.techniques.filter((t) => t.rarity === r));
    const nodeW = 132;
    const nodeH = 40;
    const gapX = 16;
    const gapY = 74;
    const pos = new Map<string, { x: number; y: number }>();
    let y = 20;
    let maxWidth = 0;
    layers.forEach((layer) => {
      const visible = visibleNodes ? layer.filter((t) => visibleNodes.has(t.id)) : layer;
      if (visible.length === 0) return;
      const cols = Math.max(1, Math.min(8, Math.ceil(Math.sqrt(visible.length * 1.6))));
      visible.forEach((t, i) => {
        const col = i % cols;
        const row = Math.floor(i / cols);
        pos.set(t.id, { x: 20 + col * (nodeW + gapX), y: y + row * (nodeH + gapY) });
      });
      const rows = Math.ceil(visible.length / cols);
      maxWidth = Math.max(maxWidth, 20 + cols * (nodeW + gapX));
      y += rows * (nodeH + gapY) + 26;
    });
    return { pos, width: Math.max(680, maxWidth + 20), height: y + 20, nodeW, nodeH };
  }, [config.techniques, visibleNodes]);

  const edges = useMemo(() => {
    const list: {
      from: string;
      to: string;
      kind: 'explicit' | 'implicit' | 'combo' | 'evolve' | 'conflict';
      reason: string;
    }[] = [];
    for (const e of analysis.graph.edges) {
      if (visibleNodes && (!visibleNodes.has(e.from) || !visibleNodes.has(e.to))) continue;
      if (e.kind === 'combo' && !e.from.startsWith('combo:')) continue; // 只画组合技出边
      list.push({ from: e.from, to: e.to, kind: e.kind, reason: e.reason });
    }
    for (const e of extraEdges) {
      if (visibleNodes && (!visibleNodes.has(e.from) || !visibleNodes.has(e.to))) continue;
      list.push(e);
    }
    return list.filter((e) => edgeFilter === 'all' || e.kind === edgeFilter);
  }, [analysis.graph.edges, extraEdges, visibleNodes, edgeFilter]);

  const cycles = useMemo(
    () => analysis.cycles.filter((c) => showSafeCycles || c.risk !== 'safe'),
    [analysis.cycles, showSafeCycles],
  );

  const cycleNodeIds = useMemo(() => {
    const s = new Set<string>();
    for (const c of analysis.cycles) {
      if (c.risk === 'safe' && !showSafeCycles) continue;
      for (const id of c.path) s.add(id);
    }
    return s;
  }, [analysis.cycles, showSafeCycles]);

  const EDGE_STYLE: Record<string, { color: string; dash?: string; label: string }> = {
    explicit: { color: '#7fb4d9', label: '显式触发' },
    implicit: { color: '#566375', dash: '4 3', label: '隐式（事件匹配）' },
    combo: { color: '#d9a441', label: '组合技带动' },
    evolve: { color: '#6fbf8b', dash: '2 3', label: '进化路径' },
    conflict: { color: '#e06c6c', dash: '6 3', label: '冲突' },
  };

  return (
    <div>
      <div className="row wrap" style={{ marginBottom: 10 }}>
        <select value={scope} onChange={(e) => setScope(e.target.value as typeof scope)} style={{ width: 150 }}>
          <option value="all">全部剑诀</option>
          <option value="selected">仅选中剑诀的连通子图</option>
        </select>
        <select value={edgeFilter} onChange={(e) => setEdgeFilter(e.target.value as EdgeFilter)} style={{ width: 170 }}>
          <option value="all">全部关系（{edges.length}）</option>
          <option value="explicit">显式触发</option>
          <option value="implicit">隐式（事件匹配）</option>
          <option value="combo">组合技带动</option>
          <option value="evolve">进化路径</option>
          <option value="conflict">冲突</option>
        </select>
        <label className="row" style={{ margin: 0 }}>
          <input type="checkbox" checked={showSafeCycles} onChange={(e) => setShowSafeCycles(e.target.checked)} />
          <span>显示合法循环</span>
        </label>
      </div>

      <div className="row wrap" style={{ marginBottom: 8, gap: 12 }}>
        {Object.entries(EDGE_STYLE).map(([k, v]) => (
          <span key={k} className="row" style={{ gap: 5 }}>
            <svg width="26" height="8">
              <line x1="0" y1="4" x2="26" y2="4" stroke={v.color} strokeWidth="2" strokeDasharray={v.dash} />
            </svg>
            <span className="dim" style={{ fontSize: 11 }}>{v.label}</span>
          </span>
        ))}
      </div>

      <Panel title={`触发关系图（${layout.pos.size} 个节点，${edges.length} 条边）`}>
        {layout.pos.size === 0 ? (
          <Empty>没有可显示的节点。</Empty>
        ) : (
          <div style={{ overflow: 'auto', maxHeight: 520, border: '1px solid var(--line-1)', borderRadius: 4 }}>
            <svg width={layout.width} height={layout.height} style={{ display: 'block' }}>
              <defs>
                {Object.entries(EDGE_STYLE).map(([k, v]) => (
                  <marker key={k} id={`arrow-${k}`} markerWidth="8" markerHeight="8" refX="7" refY="4" orient="auto">
                    <path d="M0,0 L8,4 L0,8 Z" fill={v.color} />
                  </marker>
                ))}
              </defs>

              {edges.map((e, i) => {
                const a = layout.pos.get(e.from.replace('combo:', ''));
                const b = layout.pos.get(e.to.replace('combo:', ''));
                if (!a || !b) return null;
                const x1 = a.x + layout.nodeW / 2;
                const y1 = a.y + layout.nodeH;
                const x2 = b.x + layout.nodeW / 2;
                const y2 = b.y;
                const style = EDGE_STYLE[e.kind];
                const isCycle = cycleNodeIds.has(e.from) && cycleNodeIds.has(e.to);
                const midY = (y1 + y2) / 2;
                const d =
                  e.from === e.to
                    ? `M ${x1} ${y1} C ${x1 + 40} ${y1 + 30}, ${x1 + 40} ${y1 - 30}, ${x1} ${y1}`
                    : `M ${x1} ${y1} C ${x1} ${midY}, ${x2} ${midY}, ${x2} ${y2}`;
                return (
                  <path
                    key={i}
                    d={d}
                    fill="none"
                    stroke={isCycle ? '#e06c6c' : style.color}
                    strokeWidth={isCycle ? 2 : 1.3}
                    strokeDasharray={style.dash}
                    markerEnd={`url(#arrow-${e.kind})`}
                    opacity={0.85}
                  >
                    <title>{e.reason}</title>
                  </path>
                );
              })}

              {config.techniques
                .filter((t) => layout.pos.has(t.id))
                .map((t) => {
                  const p = layout.pos.get(t.id)!;
                  const selected = t.id === selectedId;
                  const inCycle = cycleNodeIds.has(t.id);
                  const color = SCHOOL_COLOR[t.school];
                  return (
                    <g
                      key={t.id}
                      transform={`translate(${p.x},${p.y})`}
                      onClick={() => onSelect(t.id)}
                      style={{ cursor: 'pointer' }}
                    >
                      <rect
                        width={layout.nodeW}
                        height={layout.nodeH}
                        rx={4}
                        fill={selected ? '#16222f' : '#171e29'}
                        stroke={inCycle ? '#e06c6c' : selected ? '#7fb4d9' : '#2f3b4d'}
                        strokeWidth={selected || inCycle ? 1.8 : 1}
                      />
                      <rect width={3} height={layout.nodeH} rx={2} fill={color} />
                      <text x={10} y={16} fill="#e6edf5" fontSize="12">
                        {t.name.length > 9 ? `${t.name.slice(0, 9)}…` : t.name}
                      </text>
                      <text x={10} y={31} fill="#7b8899" fontSize="10">
                        {RARITY_NAME[t.rarity]} · {t.slots.map((s) => SLOT_NAME[s]).join('/') || '无槽位'}
                      </text>
                      <title>
                        {t.name}（{t.id}）
                        {'\n'}门派：{t.schools.map((s) => SCHOOL_NAME[s]).join('、')}
                        {'\n'}适用槽位：{t.slots.map((s) => SLOT_NAME[s]).join('、') || '未指定'}
                      </title>
                    </g>
                  );
                })}
            </svg>
          </div>
        )}
        <div className="muted" style={{ marginTop: 8 }}>
          点击节点可选中并在右侧编辑。红色描边表示该节点处于需要关注的循环中。
          隐式边由「A 产生的输出事件恰好是 B 的触发事件」推导，推导规则公开在
          <span className="mono"> src/lib/triggerGraph.ts</span> 的 <span className="mono">outputsOf()</span>。
        </div>
      </Panel>

      <Panel
        title="循环触发风险"
        actions={
          <div className="row">
            <span className="tag err">危险 {analysis.cycleStats.dangerous}</span>
            <span className="tag warn">受限 {analysis.cycleStats.bounded}</span>
            <span className="tag ok">
              合法 {analysis.cycleStats.safeShown}
              {analysis.cycleStats.safeTruncated ? '+' : ''}
            </span>
          </div>
        }
      >
        <Callout kind="info">
          <strong>不能简单禁止所有循环。</strong>
          有冷却、次数限制或消耗约束的循环是合法设计。只有环上没有任何约束的循环才可能导致无限触发。
        </Callout>
        {analysis.cycleStats.dangerousOrBoundedExists ? (
          <Callout kind="warn">
            存在危险或受限循环。
            {analysis.cycleStats.safetyTruncated
              ? `明细枚举在 ${analysis.cycleStats.safetyLimit} 条处被截断，下面列出的不是全部。`
              : '下面列出了全部明细。'}
          </Callout>
        ) : (
          <Callout kind="ok">
            不存在危险或受限循环。该结论由强连通分量判定，不受枚举数量上限影响。
          </Callout>
        )}
        {analysis.cycleStats.safeTruncated && (
          <div className="dim" style={{ marginBottom: 8 }}>
            合法循环数量较多，只保留前 {analysis.cycleStats.safeDisplayLimit} 条用于展示（共{' '}
            {analysis.cycleStats.cyclicNodeCount} 个节点参与循环）。勾选「显示合法循环」可查看已保留的条目。
          </div>
        )}
        {cycles.length === 0 ? (
          <Empty>当前没有需要关注的循环。</Empty>
        ) : (
          cycles.slice(0, 60).map((c, i) => (
            <div
              key={i}
              className={`callout ${c.risk === 'dangerous' ? 'err' : c.risk === 'bounded' ? 'warn' : 'ok'}`}
            >
              <div className="row wrap">
                <span className={`tag ${c.risk === 'dangerous' ? 'err' : c.risk === 'bounded' ? 'warn' : 'ok'}`}>
                  {c.risk === 'dangerous' ? '危险' : c.risk === 'bounded' ? '受限' : '合法'}
                </span>
                <strong>{c.labels.join(' → ')}</strong>
              </div>
              <div style={{ marginTop: 4 }}>{c.explanation}</div>
              {c.boundedBy.length > 0 && (
                <div className="dim" style={{ marginTop: 3 }}>
                  约束：{c.boundedBy.map((b) => `${b.label}（${b.reason}）`).join('；')}
                </div>
              )}
              <div className="dim">
                估算单次出招最多绕行：
                {Number.isFinite(c.estimatedMaxLoops) ? `${c.estimatedMaxLoops} 次` : '无上限'}
              </div>
              <div className="dim">建议：{c.hint}</div>
            </div>
          ))
        )}
        {cycles.length > 60 && <div className="dim">仅显示前 60 个循环。</div>}
      </Panel>

      <Panel title={`自动检查（${analysis.unsatisfiable.length + analysis.unboundedCopy.length + analysis.timingIssues.length} 条）`}>
        {analysis.unsatisfiable.length === 0 &&
        analysis.unboundedCopy.length === 0 &&
        analysis.timingIssues.length === 0 ? (
          <Empty>没有发现问题。</Empty>
        ) : (
          <>
            {analysis.unsatisfiable.map((u) => (
              <div className="issue" key={`u-${u.nodeId}`}>
                <span className="tag err">条件不可满足</span>
                <div>
                  <div className="msg">
                    {u.label}：{u.reason}
                  </div>
                </div>
              </div>
            ))}
            {analysis.unboundedCopy.map((u) => (
              <div className="issue" key={`c-${u.nodeId}`}>
                <span className="tag warn">无上限复制</span>
                <div>
                  <div className="msg">
                    {u.label}：{u.reason}
                  </div>
                </div>
              </div>
            ))}
            {analysis.timingIssues.map((t, i) => (
              <div className="issue" key={`t-${i}`}>
                <span className={`tag ${t.severity === 'error' ? 'err' : 'warn'}`}>
                  {t.severity === 'error' ? '参数错误' : '冷却概率'}
                </span>
                <div>
                  <div className="msg">
                    {t.label}：{t.reason}
                  </div>
                </div>
              </div>
            ))}
          </>
        )}
      </Panel>

      <Panel title="组合技解锁条件">
        {config.combos.length === 0 ? (
          <Empty>没有组合技定义。</Empty>
        ) : (
          <table className="data">
            <thead>
              <tr>
                <th>组合技</th>
                <th style={{ width: 130 }}>门派</th>
                <th style={{ width: 150 }}>入口槽位</th>
                <th style={{ width: 90 }} className="num">冷却</th>
                <th style={{ width: 70 }}>递归</th>
                <th>成员剑诀</th>
              </tr>
            </thead>
            <tbody>
              {config.combos.map((c) => (
                <tr key={c.id}>
                  <td>
                    {c.name}
                    <div className="id">{c.id}</div>
                  </td>
                  <td>
                    <span className="tag-list">
                      {c.schools.map((s) => (
                        <SchoolTag key={s} school={s} />
                      ))}
                    </span>
                  </td>
                  <td>
                    <span className="tag-list">
                      {c.requiredSlots.map((s) => (
                        <Tag key={s}>{SLOT_NAME[s]}</Tag>
                      ))}
                    </span>
                  </td>
                  <td className="num">{c.cooldown}</td>
                  <td>{c.recursive ? <span className="tag err">允许</span> : <span className="tag ok">禁止</span>}</td>
                  <td>
                    <span className="tag-list">
                      {c.techniques.map((id) => (
                        <Tag key={id}>{byId.get(id)?.name ?? `${id}（不存在）`}</Tag>
                      ))}
                    </span>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </Panel>
    </div>
  );
}
