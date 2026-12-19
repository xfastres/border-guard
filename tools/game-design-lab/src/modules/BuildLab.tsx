import React, { useMemo, useState } from 'react';
import type { ActionSlot, Build } from '../types/domain';
import { ACTION_SLOTS, ARCHETYPE_NAME, SCHOOL_NAME, SLOT_KEY_HINT, SLOT_NAME } from '../types/domain';
import { useLab } from '../store/useLab';
import { analyzeBuild, compareBuilds, generateRandomBuild } from '../lib/buildAnalysis';
import { readBuild } from '../lib/buildReadout';
import { deepClone, uid } from '../lib/util';
import {
  Bar,
  Callout,
  ConfirmDialog,
  Empty,
  Panel,
  SchoolTag,
  SearchBox,
  StatusTag,
  Tag,
  downloadText,
} from '../components/ui';
import { SlotAssembly } from './techniques/SlotAssembly';
import { CHART_BASE, AXIS_LINE, AXIS_LABEL, EChart, SERIES_COLORS } from '../components/EChart';

function emptyBuild(): Build {
  return {
    id: uid('build'),
    name: '新构筑',
    status: 'candidate',
    slots: { light: [], heavy: [], dash: [], flying: [], ult: [] },
    tags: [],
    summary: '',
    playstyle: '',
    keyActions: '',
    weaknesses: '',
    notes: '',
  };
}

export function BuildLabModule({ focusId }: { focusId?: string } = {}) {
  const config = useLab((s) => s.config);
  const upsertBuild = useLab((s) => s.upsertBuild);
  const deleteBuild = useLab((s) => s.deleteBuild);
  const duplicateBuild = useLab((s) => s.duplicateBuild);

  const [selectedId, setSelectedId] = useState<string | null>(focusId ?? config.builds[0]?.id ?? null);
  const [compareIds, setCompareIds] = useState<string[]>([]);
  const [tagFilter, setTagFilter] = useState('');
  const [query, setQuery] = useState('');
  const [randomSeed, setRandomSeed] = useState(1);
  const [confirmDelete, setConfirmDelete] = useState<string | null>(null);
  const [tab, setTab] = useState<'single' | 'compare'>('single');

  const selected = useMemo(
    () => config.builds.find((b) => b.id === selectedId) ?? null,
    [config.builds, selectedId],
  );

  const analysis = useMemo(
    () => (selected ? analyzeBuild(selected, config.techniques, config.combos) : null),
    [selected, config.techniques, config.combos],
  );

  const allTags = useMemo(() => {
    const s = new Set<string>();
    for (const b of config.builds) for (const t of b.tags) s.add(t);
    return Array.from(s).sort((a, b) => a.localeCompare(b, 'zh-CN'));
  }, [config.builds]);

  const filtered = useMemo(() => {
    const q = query.trim().toLowerCase();
    return config.builds.filter((b) => {
      if (tagFilter && !b.tags.includes(tagFilter)) return false;
      if (!q) return true;
      return (
        b.name.toLowerCase().includes(q) ||
        b.id.toLowerCase().includes(q) ||
        b.summary.toLowerCase().includes(q) ||
        b.tags.some((t) => t.toLowerCase().includes(q))
      );
    });
  }, [config.builds, query, tagFilter]);

  const compared = useMemo(() => {
    const builds = compareIds
      .map((id) => config.builds.find((b) => b.id === id))
      .filter((b): b is Build => !!b);
    if (builds.length < 2) return null;
    return builds.map((b) => analyzeBuild(b, config.techniques, config.combos));
  }, [compareIds, config.builds, config.techniques, config.combos]);

  const handleCreate = () => {
    const b = emptyBuild();
    upsertBuild(b, `新建构筑「${b.name}」`);
    setSelectedId(b.id);
  };

  const handleRandom = () => {
    const b = generateRandomBuild(config.techniques, { seed: randomSeed, maxPerSlot: 2 });
    const id = `random-${randomSeed}-${Date.now().toString(36)}`;
    const created = { ...b, id, name: `随机构筑 #${randomSeed}` };
    upsertBuild(created, `随机生成构筑（种子 ${randomSeed}）`);
    setSelectedId(id);
    setRandomSeed((s) => s + 1);
  };

  const handleExport = (b: Build) => {
    downloadText(`build-${b.id}.json`, JSON.stringify(b, null, 2));
  };

  const handleImport = async (file: File) => {
    try {
      const text = await file.text();
      const parsed = JSON.parse(text);
      const list: Build[] = Array.isArray(parsed) ? parsed : [parsed];
      let ok = 0;
      for (const raw of list) {
        if (!raw || typeof raw !== 'object' || !raw.id || !raw.name) continue;
        const slots = { light: [], heavy: [], dash: [], flying: [], ult: [] } as Record<ActionSlot, string[]>;
        for (const k of ACTION_SLOTS) {
          const v = raw.slots?.[k];
          slots[k] = Array.isArray(v) ? v.filter((x: unknown) => typeof x === 'string') : [];
        }
        let id = String(raw.id);
        if (config.builds.some((b) => b.id === id)) id = `${id}-${Date.now().toString(36)}`;
        upsertBuild(
          {
            id,
            name: String(raw.name),
            status: raw.status === 'implemented' || raw.status === 'future' ? raw.status : 'candidate',
            slots,
            tags: Array.isArray(raw.tags) ? raw.tags.map(String) : [],
            summary: String(raw.summary ?? ''),
            playstyle: String(raw.playstyle ?? ''),
            keyActions: String(raw.keyActions ?? ''),
            weaknesses: String(raw.weaknesses ?? ''),
            notes: String(raw.notes ?? ''),
          },
          `导入构筑「${raw.name}」`,
        );
        ok++;
      }
      if (ok === 0) alert('文件中没有可识别的构筑。');
    } catch (e) {
      alert(`导入失败：${(e as Error).message}`);
    }
  };

  return (
    <div>
      <div className="page-head">
        <div>
          <h1>{tab === 'single' ? '构筑搭配' : '多套构筑对照'}</h1>
          <p className="desc">
            {tab === 'single'
              ? '把剑诀装进五个动作槽，看这套剑谱在做什么。'
              : '并排比较几套构筑的理论能力。'}
          </p>
        </div>
        <div className="actions">
          <button className={tab === 'single' ? 'active' : ''} onClick={() => setTab('single')}>
            单套构筑
          </button>
          <button className={tab === 'compare' ? 'active' : ''} onClick={() => setTab('compare')}>
            多套对照（{compareIds.length}）
          </button>
          <button className="primary" onClick={handleCreate}>
            + 新建构筑
          </button>
        </div>
      </div>

      {tab === 'single' && (
        <div style={{ display: 'grid', gridTemplateColumns: '260px 1fr', gap: 12, alignItems: 'start' }}>
          <Panel
            title={`构筑（${filtered.length} / ${config.builds.length}）`}
            tight
          >
            <div style={{ padding: '8px 10px', borderBottom: '1px solid var(--line-1)' }}>
              <SearchBox value={query} onChange={setQuery} placeholder="搜索构筑" />
              <select
                value={tagFilter}
                onChange={(e) => setTagFilter(e.target.value)}
                style={{ marginTop: 6 }}
              >
                <option value="">全部标签</option>
                {allTags.map((t) => (
                  <option key={t} value={t}>
                    {t}
                  </option>
                ))}
              </select>
            </div>
            {filtered.length === 0 ? (
              <Empty>没有匹配的构筑。</Empty>
            ) : (
              <div style={{ maxHeight: 'calc(100vh - 320px)', overflowY: 'auto' }}>
                {filtered.map((b) => {
                  const count = ACTION_SLOTS.reduce((s, k) => s + (b.slots[k]?.length ?? 0), 0);
                  return (
                    <div
                      key={b.id}
                      onClick={() => setSelectedId(b.id)}
                      style={{
                        padding: '8px 10px',
                        borderBottom: '1px solid var(--line-1)',
                        cursor: 'pointer',
                        background: b.id === selectedId ? 'var(--accent-bg)' : undefined,
                      }}
                    >
                      <div className="row">
                        <span className="grow ellipsis" style={{ fontWeight: b.id === selectedId ? 600 : 400 }}>
                          {b.name}
                        </span>
                        <span className="dim num" style={{ fontSize: 11 }}>{count} 诀</span>
                      </div>
                      <div className="id">{b.id}</div>
                      {b.tags.length > 0 && (
                        <div className="tag-list" style={{ marginTop: 4 }}>
                          {b.tags.slice(0, 4).map((t) => (
                            <Tag key={t}>{t}</Tag>
                          ))}
                        </div>
                      )}
                      <div className="row" style={{ marginTop: 4, gap: 3 }} onClick={(e) => e.stopPropagation()}>
                        <button className="small ghost" onClick={() => duplicateBuild(b.id)}>复制</button>
                        <button className="small ghost" onClick={() => handleExport(b)}>导出</button>
                        <button className="small ghost" onClick={() => setConfirmDelete(b.id)}>删除</button>
                        <span className="grow" />
                        <label className="row" style={{ margin: 0, gap: 3 }}>
                          <input
                            type="checkbox"
                            checked={compareIds.includes(b.id)}
                            onChange={(e) => {
                              if (e.target.checked) setCompareIds([...compareIds, b.id]);
                              else setCompareIds(compareIds.filter((x) => x !== b.id));
                            }}
                          />
                          <span style={{ fontSize: 11 }}>对照</span>
                        </label>
                      </div>
                    </div>
                  );
                })}
              </div>
            )}
          </Panel>

          <div style={{ minWidth: 0 }}>
            {selected && analysis ? (
              <BuildDetail
                build={selected}
                analysis={analysis}
                onChange={(patch) => upsertBuild({ ...selected, ...patch })}
                onExport={() => handleExport(selected)}
              />
            ) : (
              <Empty>选择或新建一套构筑。</Empty>
            )}
          </div>
        </div>
      )}

      {tab === 'compare' && (
        <div>
          {compareIds.length < 2 ? (
            <Empty>在左侧构筑列表里勾选至少两套构筑进行对照。</Empty>
          ) : (
            <>
              <div className="row wrap" style={{ marginBottom: 10 }}>
                <span className="muted">对照中：</span>
                {compareIds.map((id) => {
                  const b = config.builds.find((x) => x.id === id);
                  return (
                    <span className="tag" key={id}>
                      {b?.name ?? id}
                      <span className="x" style={{ cursor: 'pointer', marginLeft: 4 }} onClick={() => setCompareIds(compareIds.filter((x) => x !== id))}>
                        ✕
                      </span>
                    </span>
                  );
                })}
                <span className="grow" />
                <button className="small" onClick={() => setCompareIds([])}>
                  清空对照
                </button>
              </div>
              {compared && <CompareView analyses={compared} builds={compareIds.map((id) => config.builds.find((b) => b.id === id)!).filter(Boolean)} />}
            </>
          )}
        </div>
      )}

      {confirmDelete && (
        <ConfirmDialog
          title="删除构筑"
          message={`确定删除构筑「${config.builds.find((b) => b.id === confirmDelete)?.name}」？可以用撤销恢复。`}
          confirmLabel="删除"
          onConfirm={() => {
            deleteBuild(confirmDelete);
            if (selectedId === confirmDelete) setSelectedId(null);
            setCompareIds(compareIds.filter((x) => x !== confirmDelete));
            setConfirmDelete(null);
          }}
          onCancel={() => setConfirmDelete(null)}
        />
      )}
    </div>
  );
}

/* ───── 单套构筑详情 ───── */
function BuildDetail({
  build,
  analysis,
  onChange,
  onExport,
}: {
  build: Build;
  analysis: ReturnType<typeof analyzeBuild>;
  onChange: (patch: Partial<Build>) => void;
  onExport: () => void;
}) {
  const [showAssembly, setShowAssembly] = useState(false);
  const [showAssumptions, setShowAssumptions] = useState(false);
  /** 专业信息默认折叠：完整触发关系图、强连通分量、原始条件表达式等。 */
  const [showExpert, setShowExpert] = useState(false);

  const allTechniques = useLab((s) => s.config.techniques);

  const readout = useMemo(
    () => readBuild(analysis, allTechniques),
    [analysis, allTechniques],
  );

  const capabilityChart = useMemo(() => {
    const keys = Object.keys(analysis.capability) as (keyof typeof analysis.capability)[];
    const labels: Record<string, string> = {
      control: '控制',
      survival: '生存',
      burst: '爆发',
      clear: '清场',
      sustained: '持续',
      mobility: '机动',
    };
    return {
      ...CHART_BASE,
      grid: { left: 56, right: 16, top: 12, bottom: 24 },
      tooltip: { ...CHART_BASE.tooltip, trigger: 'axis' as const },
      xAxis: { type: 'value' as const, max: 10, axisLine: AXIS_LINE, axisLabel: AXIS_LABEL, splitLine: { lineStyle: { color: '#232d3c' } } },
      yAxis: { type: 'category' as const, data: keys.map((k) => labels[k]), axisLine: AXIS_LINE, axisLabel: AXIS_LABEL },
      series: [
        {
          type: 'bar' as const,
          barWidth: 14,
          data: keys.map((k) => analysis.capability[k]),
          itemStyle: { color: '#7fb4d9', borderRadius: [0, 3, 3, 0] },
          label: { show: true, position: 'right' as const, color: '#a9b6c7', fontSize: 11 },
        },
      ],
    };
  }, [analysis.capability]);

  const damageChart = useMemo(() => {
    const top = analysis.damageSources.slice(0, 10);
    return {
      ...CHART_BASE,
      grid: { left: 120, right: 40, top: 12, bottom: 24 },
      tooltip: {
        ...CHART_BASE.tooltip,
        trigger: 'axis' as const,
        formatter: (params: unknown) => {
          const p = (params as { dataIndex: number }[])[0];
          const src = top[p.dataIndex];
          return `${src.name}（${SLOT_NAME[src.slot]}）<br/>理论占比 ${(src.estimatedShare * 100).toFixed(1)}%<br/><span style="color:#7b8899">${src.note}</span>`;
        },
      },
      xAxis: { type: 'value' as const, axisLine: AXIS_LINE, axisLabel: { ...AXIS_LABEL, formatter: '{value}%' }, splitLine: { lineStyle: { color: '#232d3c' } } },
      yAxis: {
        type: 'category' as const,
        data: top.map((s) => s.name),
        axisLine: AXIS_LINE,
        axisLabel: { ...AXIS_LABEL, width: 110, overflow: 'truncate' as const },
      },
      series: [
        {
          type: 'bar' as const,
          barWidth: 14,
          data: top.map((s) => Number((s.estimatedShare * 100).toFixed(2))),
          itemStyle: { color: '#7fd6cf', borderRadius: [0, 3, 3, 0] },
          label: { show: true, position: 'right' as const, color: '#a9b6c7', fontSize: 11, formatter: '{c}%' },
        },
      ],
    };
  }, [analysis.damageSources]);

  return (
    <div>
      {/* ───── 第一眼：我的这套剑谱在做什么 ───── */}
      <Panel title="我的这套剑谱在做什么">
        <div className="build-readout">
          <div className="build-core">
            <div className="build-core-label">核心打法</div>
            <div className="build-core-text">{readout.corePlaystyle}</div>
          </div>

          {/* 五个动作槽位 */}
          <div className="slot-cards">
            {ACTION_SLOTS.map((slot) => {
              const list = analysis.slotLoadout[slot] ?? [];
              return (
                <div key={slot} className={`slot-card${list.length === 0 ? ' empty' : ''}`}>
                  <div className="slot-card-head">
                    <span className="slot-name">{SLOT_NAME[slot]}</span>
                    <span className="slot-key">{SLOT_KEY_HINT[slot]}</span>
                  </div>
                  {list.length === 0 ? (
                    <div className="slot-empty">还没有装配</div>
                  ) : (
                    <div className="slot-techs">
                      {list.map((t, i) => (
                        <div key={t.id} className="slot-tech">
                          <span className="slot-tech-name">
                            {i === 0 && <span className="slot-main">主</span>}
                            {t.name}
                          </span>
                          <span className="slot-tech-arch">{ARCHETYPE_NAME[t.archetype]}</span>
                        </div>
                      ))}
                    </div>
                  )}
                </div>
              );
            })}
          </div>

          <div className="build-columns">
            <div className="build-col">
              <div className="build-col-title">已激活</div>
              {readout.activated.length === 0 ? (
                <div className="dim">还没有激活任何组合技或联动。</div>
              ) : (
                <ul className="build-list">
                  {readout.activated.map((a, i) => (
                    <li key={i}>
                      {a.kind === 'combo' && <span className="tag ok">组合技</span>}
                      {a.label}
                    </li>
                  ))}
                </ul>
              )}
            </div>
            <div className="build-col">
              <div className="build-col-title">当前优势</div>
              <ul className="build-list">
                {readout.strengths.map((s, i) => (
                  <li key={i}>{s}</li>
                ))}
              </ul>
            </div>
            <div className="build-col">
              <div className="build-col-title">当前弱点</div>
              <ul className="build-list weak">
                {readout.weaknesses.map((s, i) => (
                  <li key={i}>{s}</li>
                ))}
              </ul>
            </div>
          </div>
        </div>
      </Panel>

      {/* ───── 未激活的组合技：直接告诉用户还缺什么 ───── */}
      {readout.missing.length > 0 && (
        <Panel title={`还差一步就能激活（${readout.missing.length}）`}>
          {readout.missing.map((m, i) => (
            <div key={i} className="missing-combo">
              <div className="missing-name">{m.comboName}</div>
              <div className="missing-need">
                还缺少：
                {m.need.map((n, j) => (
                  <span className="tag warn" key={j} style={{ marginLeft: 4 }}>
                    {n}
                  </span>
                ))}
              </div>
              <button className="small" onClick={() => setShowAssembly(true)}>
                查看可用剑诀
              </button>
            </div>
          ))}
        </Panel>
      )}

      {/* ───── 装配：改剑诀的地方 ───── */}
      <Panel
        title="装配剑诀"
        actions={
          <button className="small ghost" onClick={() => setShowAssembly((v) => !v)}>
            {showAssembly ? '收起装配面板' : '展开装配面板'}
          </button>
        }
      >
        {showAssembly ? (
          <SlotAssembly build={build} />
        ) : (
          <div className="muted">点「展开装配面板」把剑诀装进动作槽。</div>
        )}
      </Panel>

      {/* ───── 基本信息：改名与备注，默认折叠 ───── */}
      <details className="disclosure">
        <summary>基本信息与备注（名称、标签、打法描述、弱点）</summary>
        <div>
          <div className="form-grid" style={{ marginTop: 10 }}>
            <div className="field">
              <label>名称</label>
              <input value={build.name} onChange={(e) => onChange({ name: e.target.value })} />
            </div>
            <div className="field">
              <label>ID</label>
              <input value={build.id} readOnly className="mono" />
            </div>
            <div className="field full">
              <label>一句话核心思路</label>
              <input value={build.summary} onChange={(e) => onChange({ summary: e.target.value })} />
            </div>
            <div className="field full">
              <label>标签（逗号分隔）</label>
              <input
                value={build.tags.join(', ')}
                onChange={(e) =>
                  onChange({
                    tags: e.target.value.split(/[,，]/).map((x) => x.trim()).filter(Boolean),
                  })
                }
              />
            </div>
            <div className="field full">
              <label>打法描述</label>
              <textarea value={build.playstyle} onChange={(e) => onChange({ playstyle: e.target.value })} />
            </div>
            <div className="field">
              <label>关键操作</label>
              <textarea value={build.keyActions} onChange={(e) => onChange({ keyActions: e.target.value })} />
            </div>
            <div className="field">
              <label>弱点</label>
              <textarea value={build.weaknesses} onChange={(e) => onChange({ weaknesses: e.target.value })} />
            </div>
            <div className="field full">
              <label>备注</label>
              <textarea value={build.notes} onChange={(e) => onChange({ notes: e.target.value })} />
            </div>
          </div>
        </div>
      </details>

      {analysis.problems.length > 0 && (
        <Panel title={`构筑潜在问题（${analysis.problems.length}）`}>
          {analysis.problems.map((p, i) => (
            <div className="issue" key={i}>
              <span className={`tag ${p.severity === 'error' ? 'err' : p.severity === 'warning' ? 'warn' : 'info'}`}>
                {p.severity === 'error' ? '错误' : p.severity === 'warning' ? '警告' : '提示'}
              </span>
              <div className="msg">{p.message}</div>
            </div>
          ))}
        </Panel>
      )}

      {/* ───── 专业信息：默认折叠 ───── */}
      <div className="tech-more">
        <button className="small ghost" onClick={() => setShowExpert((v) => !v)}>
          {showExpert
            ? '收起详细分析'
            : '展开详细分析（理论评分、伤害来源、完整触发关系、覆盖范围）'}
        </button>
      </div>

      {showExpert && (
        <>
      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(320px, 1fr))', gap: 12 }}>
        <Panel title="控制 / 生存 / 爆发 / 清场能力（理论评分）">
          <EChart option={capabilityChart} height={220} />
          <div className="muted" style={{ fontSize: 11 }}>
            按剑诀的机制原型加权累加，再归一化到 0~10。这是<strong>理论估算</strong>，不是实机测量。
          </div>
        </Panel>

        <Panel title="主要伤害来源（理论估算）">
          {analysis.damageSources.length > 0 ? (
            <>
              <EChart option={damageChart} height={Math.max(180, analysis.damageSources.slice(0, 10).length * 24 + 40)} />
              <div className="muted" style={{ fontSize: 11 }}>
                理论 DPS 合计 <span className="num">{analysis.theoreticalDps.value.toFixed(1)}</span>
                。<strong>这是理论估算，不代表实机表现。</strong>
              </div>
            </>
          ) : (
            <Empty>没有装配任何剑诀。</Empty>
          )}
        </Panel>
      </div>

      <Panel
        title="计算方式与适用假设"
        actions={
          <button className="small ghost" onClick={() => setShowAssumptions((v) => !v)}>
            {showAssumptions ? '收起' : '展开'}
          </button>
        }
      >
        <Callout kind="warn">
          <strong>理论估算。</strong>未经过真实游戏模拟。禁止把这里的数字当作 DPS、胜率或清场时间。
        </Callout>
        {showAssumptions && (
          <ul style={{ margin: 0, paddingLeft: 18, color: 'var(--text-2)' }}>
            {analysis.theoreticalDps.assumptions.map((a, i) => (
              <li key={i} style={{ marginBottom: 3 }}>{a}</li>
            ))}
          </ul>
        )}
      </Panel>

      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(320px, 1fr))', gap: 12 }}>
        <Panel title={`已激活组合技（${analysis.activeCombos.length}）`}>
          {analysis.activeCombos.length === 0 ? (
            <Empty>没有激活任何组合技。</Empty>
          ) : (
            analysis.activeCombos.map((c) => (
              <div key={c.id} style={{ marginBottom: 8 }}>
                <div className="row">
                  <strong>{c.name}</strong>
                  <span className="tag-list">
                    {c.schools.map((s) => (
                      <SchoolTag key={s} school={s} />
                    ))}
                  </span>
                </div>
                <div className="muted" style={{ fontSize: 12 }}>{c.tacticalUse}</div>
              </div>
            ))
          )}
        </Panel>

        <Panel title={`未满足的组合条件（${analysis.unmetCombo.length}）`}>
          {analysis.unmetCombo.length === 0 ? (
            <Empty>所有组合条件都已满足。</Empty>
          ) : (
            analysis.unmetCombo.map((u) => (
              <div className="issue" key={u.techniqueId}>
                <span className="tag info">缺少</span>
                <div className="msg">
                  {u.techniqueName} 需要：{u.missing.join('、')}
                </div>
              </div>
            ))
          )}
        </Panel>
      </div>

      <Panel title={`触发依赖（${analysis.edges.length}）`}>
        {analysis.edges.length === 0 ? (
          <Empty>构筑内部没有显式触发关系。</Empty>
        ) : (
          <div className="tag-list">
            {analysis.edges.map((e, i) => (
              <span className="tag" key={i}>{e.reason}</span>
            ))}
          </div>
        )}
      </Panel>

      <Panel title="技能覆盖范围">
        {analysis.coverage.length === 0 ? (
          <Empty>没有装配剑诀。</Empty>
        ) : (
          <table className="data">
            <thead>
              <tr>
                <th style={{ width: 80 }}>槽位</th>
                <th className="num" style={{ width: 100 }}>最大范围</th>
                <th>说明</th>
              </tr>
            </thead>
            <tbody>
              {analysis.coverage.map((c) => (
                <tr key={c.slot}>
                  <td>{c.label}</td>
                  <td className="num">{c.range > 0 ? c.range : '—'}</td>
                  <td className="muted">{c.note}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </Panel>

      <Panel title="门派与标签">
        <div className="row wrap" style={{ gap: 14 }}>
          <div>
            <div className="dim" style={{ fontSize: 11 }}>门派</div>
            <div className="tag-list">
              {analysis.schools.length === 0 && <span className="dim">无</span>}
              {analysis.schools.map((s) => (
                <SchoolTag key={s} school={s} />
              ))}
            </div>
          </div>
          <div>
            <div className="dim" style={{ fontSize: 11 }}>标签</div>
            <div className="tag-list">
              {analysis.tags.length === 0 && <span className="dim">无</span>}
              {analysis.tags.map((t) => (
                <Tag key={t}>{t}</Tag>
              ))}
            </div>
          </div>
        </div>
      </Panel>
        </>
      )}
    </div>
  );
}

/* ───── 多套对照 ───── */
function CompareView({
  analyses,
  builds,
}: {
  analyses: ReturnType<typeof analyzeBuild>[];
  builds: Build[];
}) {
  const capKeys = ['control', 'survival', 'burst', 'clear', 'sustained', 'mobility'] as const;
  const labels: Record<string, string> = {
    control: '控制',
    survival: '生存',
    burst: '爆发',
    clear: '清场',
    sustained: '持续',
    mobility: '机动',
  };

  const chart = useMemo(
    () => ({
      ...CHART_BASE,
      grid: { left: 56, right: 16, top: 34, bottom: 24 },
      tooltip: { ...CHART_BASE.tooltip, trigger: 'axis' as const },
      legend: { ...CHART_BASE.legend, data: builds.map((b) => b.name) },
      xAxis: { type: 'value' as const, max: 10, axisLine: AXIS_LINE, axisLabel: AXIS_LABEL, splitLine: { lineStyle: { color: '#232d3c' } } },
      yAxis: { type: 'category' as const, data: capKeys.map((k) => labels[k]), axisLine: AXIS_LINE, axisLabel: AXIS_LABEL },
      series: builds.map((b, i) => ({
        name: b.name,
        type: 'bar' as const,
        barWidth: 10,
        data: capKeys.map((k) => analyses[i].capability[k]),
        itemStyle: { color: SERIES_COLORS[i % SERIES_COLORS.length], borderRadius: [0, 3, 3, 0] },
      })),
    }),
    [analyses, builds],
  );

  return (
    <div>
      <Panel title="能力对照（理论评分）">
        <EChart option={chart} height={260} />
      </Panel>

      <Panel title="并排对照">
        <div style={{ overflowX: 'auto' }}>
          <table className="data">
            <thead>
              <tr>
                <th style={{ width: 150 }}>项目</th>
                {builds.map((b) => (
                  <th key={b.id}>{b.name}</th>
                ))}
              </tr>
            </thead>
            <tbody>
              <tr>
                <td>装配剑诀数</td>
                {analyses.map((a, i) => (
                  <td key={i} className="num">
                    {ACTION_SLOTS.reduce((s, k) => s + a.slotLoadout[k].length, 0)}
                  </td>
                ))}
              </tr>
              <tr>
                <td>门派</td>
                {analyses.map((a, i) => (
                  <td key={i}>
                    <span className="tag-list">
                      {a.schools.map((s) => (
                        <SchoolTag key={s} school={s} />
                      ))}
                    </span>
                  </td>
                ))}
              </tr>
              {ACTION_SLOTS.map((slot) => (
                <tr key={slot}>
                  <td>{SLOT_NAME[slot]}槽</td>
                  {analyses.map((a, i) => (
                    <td key={i}>
                      {a.slotLoadout[slot].length === 0 ? (
                        <span className="dim">空</span>
                      ) : (
                        a.slotLoadout[slot].map((t) => t.name).join('、')
                      )}
                    </td>
                  ))}
                </tr>
              ))}
              <tr>
                <td>已激活组合技</td>
                {analyses.map((a, i) => (
                  <td key={i}>{a.activeCombos.map((c) => c.name).join('、') || <span className="dim">无</span>}</td>
                ))}
              </tr>
              <tr>
                <td>理论 DPS（估算）</td>
                {analyses.map((a, i) => (
                  <td key={i} className="num">
                    {a.theoreticalDps.value.toFixed(1)}
                  </td>
                ))}
              </tr>
              <tr>
                <td>主要伤害来源</td>
                {analyses.map((a, i) => (
                  <td key={i}>
                    {a.damageSources[0] ? (
                      <>
                        {a.damageSources[0].name}
                        <span className="dim"> ({(a.damageSources[0].estimatedShare * 100).toFixed(0)}%)</span>
                      </>
                    ) : (
                      <span className="dim">—</span>
                    )}
                  </td>
                ))}
              </tr>
              <tr>
                <td>潜在问题</td>
                {analyses.map((a, i) => (
                  <td key={i} className="num">
                    {a.problems.length}
                  </td>
                ))}
              </tr>
            </tbody>
          </table>
        </div>
      </Panel>

      <Panel title="覆盖范围对照">
        <table className="data">
          <thead>
            <tr>
              <th style={{ width: 100 }}>槽位</th>
              {builds.map((b) => (
                <th key={b.id} className="num">{b.name}</th>
              ))}
            </tr>
          </thead>
          <tbody>
            {ACTION_SLOTS.map((slot) => (
              <tr key={slot}>
                <td>{SLOT_NAME[slot]}</td>
                {analyses.map((a, i) => {
                  const c = a.coverage.find((x) => x.slot === slot);
                  return (
                    <td key={i} className="num">
                      {c && c.range > 0 ? c.range : '—'}
                    </td>
                  );
                })}
              </tr>
            ))}
          </tbody>
        </table>
      </Panel>

      <Callout kind="warn">
        理论 DPS 的差值基于相同假设，只用于粗略比较。<strong>不能</strong>当作实机强度结论。
      </Callout>
    </div>
  );
}

export { compareBuilds, deepClone, Bar, SCHOOL_NAME };
