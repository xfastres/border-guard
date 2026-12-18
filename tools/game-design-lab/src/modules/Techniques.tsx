import React, { useMemo, useState } from 'react';
import type { Archetype, Rarity, School, Technique } from '../types/domain';
import {
  ACTION_SLOTS,
  ARCHETYPE_NAME,
  RARITY_NAME,
  SCHOOLS,
  SCHOOL_NAME,
  SLOT_NAME,
} from '../types/domain';
import { useLab } from '../store/useLab';
import { deepClone, slugify, uid } from '../lib/util';
import {
  ConfirmDialog,
  Empty,
  Panel,
  RarityTag,
  SchoolTag,
  SearchBox,
  SortableTh,
  StatusTag,
  Tag,
  useSort,
} from '../components/ui';
import { TechniqueEditor } from './techniques/TechniqueEditor';
import { SlotAssembly } from './techniques/SlotAssembly';
import { LinkageGraph } from './techniques/LinkageGraph';
import { seedConfig } from '../data/seed';

type Tab = 'list' | 'slots' | 'linkage' | 'combos';
type SortField = 'name' | 'id' | 'school' | 'rarity' | 'level' | 'slots';

const RARITY_ORDER: Record<Rarity, number> = { basic: 0, advanced: 1, dual: 2, triple: 3 };

function emptyTechnique(): Technique {
  return {
    id: uid('tech'),
    name: '新剑诀',
    school: 'returnEdge',
    schools: ['returnEdge'],
    rarity: 'basic',
    level: 1,
    status: 'candidate',
    archetype: 'echo',
    slots: ['light'],
    triggerEvent: 'onHit',
    triggerCondition: 'always',
    triggerChance: 1,
    loopGuard: { cooldown: 0, maxPerCast: 1, consumesResource: false, allowBackEdge: false },
    damageMult: 0.5,
    baseDamage: 0,
    duration: 0,
    range: 150,
    attackCount: 1,
    maxTargets: 1,
    maxStacks: 0,
    pierce: 0,
    bounces: 0,
    pulses: 1,
    evolvesTo: [],
    evolvesFrom: [],
    comboRequires: [],
    conflictsWith: [],
    triggers: [],
    tags: [],
    visual: { tintSchool: 'returnEdge', motion: 'crescent', description: '', occludesHero: false },
    audio: '',
    description: '',
    designIntent: '',
    risks: '',
    answers: {
      behaviorChange: '',
      whyChoose: '',
      howToObserve: '',
      synergy: '',
      weakness: '',
      balanceRisk: '',
    },
    notes: '',
  };
}

export function TechniquesModule() {
  const config = useLab((s) => s.config);
  const upsertTechnique = useLab((s) => s.upsertTechnique);
  const deleteTechnique = useLab((s) => s.deleteTechnique);
  const duplicateTechnique = useLab((s) => s.duplicateTechnique);
  const replaceConfig = useLab((s) => s.replaceConfig);

  const [tab, setTab] = useState<Tab>('list');
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [query, setQuery] = useState('');
  const [schoolFilter, setSchoolFilter] = useState<'all' | School>('all');
  const [rarityFilter, setRarityFilter] = useState<'all' | Rarity>('all');
  const [slotFilter, setSlotFilter] = useState<'all' | (typeof ACTION_SLOTS)[number]>('all');
  const [archetypeFilter, setArchetypeFilter] = useState<'all' | Archetype>('all');
  const [statusFilter, setStatusFilter] = useState<'all' | Technique['status']>('all');
  const [onlyIssues, setOnlyIssues] = useState(false);
  const [confirmDelete, setConfirmDelete] = useState<string | null>(null);
  const [confirmRestore, setConfirmRestore] = useState(false);
  const [assemblyBuildId, setAssemblyBuildId] = useState<string | null>(null);

  const sort = useSort<SortField>('rarity');

  const selected = useMemo(
    () => config.techniques.find((t) => t.id === selectedId) ?? null,
    [config.techniques, selectedId],
  );

  const issuesById = useMemo(() => {
    const map = new Map<string, { err: number; warn: number }>();
    for (const t of config.techniques) {
      let err = 0;
      let warn = 0;
      if (!t.name.trim()) err++;
      if (t.slots.length === 0) warn++;
      if (!t.answers.behaviorChange.trim()) warn++;
      if (!t.answers.whyChoose.trim()) warn++;
      if (!t.answers.howToObserve.trim()) warn++;
      if (!t.answers.synergy.trim()) warn++;
      if (!t.answers.weakness.trim()) warn++;
      if (!t.answers.balanceRisk.trim()) warn++;
      if (t.loopGuard.cooldown <= 0 && t.loopGuard.maxPerCast <= 0 && t.triggerChance >= 1) warn++;
      map.set(t.id, { err, warn });
    }
    return map;
  }, [config.techniques]);

  const filtered = useMemo(() => {
    const q = query.trim().toLowerCase();
    const list = config.techniques.filter((t) => {
      if (schoolFilter !== 'all' && !t.schools.includes(schoolFilter)) return false;
      if (rarityFilter !== 'all' && t.rarity !== rarityFilter) return false;
      if (slotFilter !== 'all' && !t.slots.includes(slotFilter)) return false;
      if (archetypeFilter !== 'all' && t.archetype !== archetypeFilter) return false;
      if (statusFilter !== 'all' && t.status !== statusFilter) return false;
      if (onlyIssues) {
        const iss = issuesById.get(t.id);
        if (!iss || (iss.err === 0 && iss.warn === 0)) return false;
      }
      if (!q) return true;
      return (
        t.name.toLowerCase().includes(q) ||
        t.id.toLowerCase().includes(q) ||
        t.description.toLowerCase().includes(q) ||
        t.tags.some((x) => x.toLowerCase().includes(q))
      );
    });
    return list.sort((a, b) => {
      let cmp = 0;
      switch (sort.field) {
        case 'name':
          cmp = a.name.localeCompare(b.name, 'zh-CN');
          break;
        case 'id':
          cmp = a.id.localeCompare(b.id);
          break;
        case 'school':
          cmp = a.school.localeCompare(b.school);
          break;
        case 'rarity':
          cmp = RARITY_ORDER[a.rarity] - RARITY_ORDER[b.rarity];
          break;
        case 'level':
          cmp = a.level - b.level;
          break;
        case 'slots':
          cmp = a.slots.length - b.slots.length;
          break;
      }
      if (cmp === 0) cmp = a.id.localeCompare(b.id);
      return sort.dir === 'asc' ? cmp : -cmp;
    });
  }, [
    config.techniques,
    query,
    schoolFilter,
    rarityFilter,
    slotFilter,
    archetypeFilter,
    statusFilter,
    onlyIssues,
    issuesById,
    sort.field,
    sort.dir,
  ]);

  const activeBuild = useMemo(
    () => config.builds.find((b) => b.id === assemblyBuildId) ?? config.builds[0] ?? null,
    [config.builds, assemblyBuildId],
  );

  const handleCreate = () => {
    const t = emptyTechnique();
    upsertTechnique(t, `新建剑诀「${t.name}」`);
    setSelectedId(t.id);
    setTab('list');
  };

  const handleDuplicate = (id: string) => {
    const newId = duplicateTechnique(id);
    if (newId) setSelectedId(newId);
  };

  const handleRestoreDefaults = () => {
    const seed = seedConfig();
    replaceConfig(
      {
        ...config,
        techniques: deepClone(seed.techniques),
        combos: deepClone(seed.combos),
      },
      '恢复剑诀与组合技的初始候选内容',
    );
    setConfirmRestore(false);
    setSelectedId(null);
  };

  return (
    <div>
      <div className="page-head">
        <div>
          <h1>剑谱与技能设计器</h1>
          <p className="desc">
            候选设计，不等于已确认的正式游戏内容。修改会立即反映到触发链分析、构筑实验室和配置校验。
            已实现的真实数值见「已实现基线」。
          </p>
        </div>
        <div className="actions">
          <button className={tab === 'list' ? 'active' : ''} onClick={() => setTab('list')}>
            剑诀列表
          </button>
          <button className={tab === 'slots' ? 'active' : ''} onClick={() => setTab('slots')}>
            动作槽装配
          </button>
          <button className={tab === 'linkage' ? 'active' : ''} onClick={() => setTab('linkage')}>
            技能联动
          </button>
          <button className={tab === 'combos' ? 'active' : ''} onClick={() => setTab('combos')}>
            组合技
          </button>
        </div>
      </div>

      {tab === 'list' && (
        <div style={{ display: 'grid', gridTemplateColumns: '1fr auto', gap: 12, alignItems: 'start' }}>
          <div style={{ minWidth: 0 }}>
            <Panel
              title={`剑诀（${filtered.length} / ${config.techniques.length}）`}
              actions={
                <div className="row wrap">
                  <SearchBox value={query} onChange={setQuery} placeholder="搜索名称 / ID / 描述 / 标签" />
                  <button className="primary small" onClick={handleCreate}>
                    + 新建
                  </button>
                  <button className="small" onClick={() => setConfirmRestore(true)}>
                    恢复默认
                  </button>
                </div>
              }
              tight
            >
              <div className="row wrap" style={{ padding: '8px 12px', borderBottom: '1px solid var(--line-1)' }}>
                <select value={schoolFilter} onChange={(e) => setSchoolFilter(e.target.value as typeof schoolFilter)} style={{ width: 96 }}>
                  <option value="all">全部门派</option>
                  {SCHOOLS.map((s) => (
                    <option key={s} value={s}>
                      {SCHOOL_NAME[s]}
                    </option>
                  ))}
                </select>
                <select value={rarityFilter} onChange={(e) => setRarityFilter(e.target.value as typeof rarityFilter)} style={{ width: 110 }}>
                  <option value="all">全部品质</option>
                  {Object.entries(RARITY_NAME).map(([k, v]) => (
                    <option key={k} value={k}>
                      {v}
                    </option>
                  ))}
                </select>
                <select value={slotFilter} onChange={(e) => setSlotFilter(e.target.value as typeof slotFilter)} style={{ width: 96 }}>
                  <option value="all">全部槽位</option>
                  {ACTION_SLOTS.map((s) => (
                    <option key={s} value={s}>
                      {SLOT_NAME[s]}
                    </option>
                  ))}
                </select>
                <select value={archetypeFilter} onChange={(e) => setArchetypeFilter(e.target.value as typeof archetypeFilter)} style={{ width: 120 }}>
                  <option value="all">全部原型</option>
                  {Object.entries(ARCHETYPE_NAME).map(([k, v]) => (
                    <option key={k} value={k}>
                      {v}
                    </option>
                  ))}
                </select>
                <select value={statusFilter} onChange={(e) => setStatusFilter(e.target.value as typeof statusFilter)} style={{ width: 100 }}>
                  <option value="all">全部状态</option>
                  <option value="candidate">候选设计</option>
                  <option value="implemented">已实现</option>
                  <option value="future">未来机制</option>
                </select>
                <label className="row" style={{ margin: 0 }}>
                  <input type="checkbox" checked={onlyIssues} onChange={(e) => setOnlyIssues(e.target.checked)} />
                  <span>仅看有问题的</span>
                </label>
                {(query || schoolFilter !== 'all' || rarityFilter !== 'all' || slotFilter !== 'all' || archetypeFilter !== 'all' || statusFilter !== 'all' || onlyIssues) && (
                  <button
                    className="small ghost"
                    onClick={() => {
                      setQuery('');
                      setSchoolFilter('all');
                      setRarityFilter('all');
                      setSlotFilter('all');
                      setArchetypeFilter('all');
                      setStatusFilter('all');
                      setOnlyIssues(false);
                    }}
                  >
                    清除筛选
                  </button>
                )}
              </div>

              {filtered.length === 0 ? (
                <Empty>没有匹配的剑诀。</Empty>
              ) : (
                <div style={{ maxHeight: 'calc(100vh - 380px)', overflowY: 'auto' }}>
                  <table className="data">
                    <thead>
                      <tr>
                        <SortableTh field="name" current={sort.field} dir={sort.dir} onSort={sort.toggle}>
                          名称
                        </SortableTh>
                        <SortableTh field="school" current={sort.field} dir={sort.dir} onSort={sort.toggle} className="nowrap">
                          门派
                        </SortableTh>
                        <SortableTh field="rarity" current={sort.field} dir={sort.dir} onSort={sort.toggle} className="nowrap">
                          品质
                        </SortableTh>
                        <SortableTh field="slots" current={sort.field} dir={sort.dir} onSort={sort.toggle} className="nowrap">
                          槽位
                        </SortableTh>
                        <th className="nowrap">原型</th>
                        <SortableTh field="level" current={sort.field} dir={sort.dir} onSort={sort.toggle} className="num nowrap">
                          等级
                        </SortableTh>
                        <th className="nowrap">状态</th>
                        <th className="nowrap">检查</th>
                        <th style={{ width: 96 }}>操作</th>
                      </tr>
                    </thead>
                    <tbody>
                      {filtered.map((t) => {
                        const iss = issuesById.get(t.id);
                        return (
                          <tr
                            key={t.id}
                            className={t.id === selectedId ? 'selected' : ''}
                            onClick={() => setSelectedId(t.id)}
                            style={{ cursor: 'pointer' }}
                          >
                            <td>
                              <div>{t.name || <span className="dim">未命名</span>}</div>
                              <div className="id">{t.id}</div>
                            </td>
                            <td>
                              <span className="tag-list">
                                {t.schools.map((s) => (
                                  <SchoolTag key={s} school={s} />
                                ))}
                              </span>
                            </td>
                            <td>
                              <RarityTag rarity={t.rarity} />
                            </td>
                            <td>
                              <span className="tag-list">
                                {t.slots.length === 0 && <span className="tag err">无槽位</span>}
                                {t.slots.map((s) => (
                                  <Tag key={s}>{SLOT_NAME[s]}</Tag>
                                ))}
                              </span>
                            </td>
                            <td>
                              <Tag>{ARCHETYPE_NAME[t.archetype]}</Tag>
                            </td>
                            <td className="num">{t.level}</td>
                            <td>
                              <StatusTag status={t.status} />
                            </td>
                            <td className="nowrap">
                              {iss && iss.err > 0 && <span className="tag err">错误 {iss.err}</span>}
                              {iss && iss.warn > 0 && <span className="tag warn">警告 {iss.warn}</span>}
                              {iss && iss.err === 0 && iss.warn === 0 && <span className="tag ok">通过</span>}
                            </td>
                            <td onClick={(e) => e.stopPropagation()}>
                              <div className="row" style={{ gap: 3 }}>
                                <button className="small ghost" onClick={() => handleDuplicate(t.id)} title="复制">
                                  复制
                                </button>
                                <button className="small ghost" onClick={() => setConfirmDelete(t.id)} title="删除">
                                  删除
                                </button>
                              </div>
                            </td>
                          </tr>
                        );
                      })}
                    </tbody>
                  </table>
                </div>
              )}
            </Panel>
          </div>

          <div className="side" style={{ width: 400 }}>
            {selected ? (
              <TechniqueEditor technique={selected} />
            ) : (
              <Empty>
                在左侧选择一张剑诀进行编辑。
                <div style={{ marginTop: 8 }}>
                  <button className="primary small" onClick={handleCreate}>
                    + 新建剑诀
                  </button>
                </div>
              </Empty>
            )}
          </div>
        </div>
      )}

      {tab === 'slots' && (
        <div>
          <div className="row wrap" style={{ marginBottom: 10 }}>
            <span className="muted">装配目标构筑：</span>
            <select
              value={activeBuild?.id ?? ''}
              onChange={(e) => setAssemblyBuildId(e.target.value)}
              style={{ width: 240 }}
            >
              {config.builds.length === 0 && <option value="">（没有构筑）</option>}
              {config.builds.map((b) => (
                <option key={b.id} value={b.id}>
                  {b.name}
                </option>
              ))}
            </select>
            <span className="dim">装配会直接修改该构筑。</span>
          </div>
          {activeBuild ? (
            <SlotAssembly build={activeBuild} />
          ) : (
            <Empty>还没有构筑。请先到「构筑实验室」创建一套。</Empty>
          )}
        </div>
      )}

      {tab === 'linkage' && (
        <div style={{ display: 'grid', gridTemplateColumns: '1fr auto', gap: 12, alignItems: 'start' }}>
          <LinkageGraph selectedId={selectedId} onSelect={(id) => setSelectedId(id)} />
          <div className="side" style={{ width: 380 }}>
            {selected ? (
              <TechniqueEditor technique={selected} />
            ) : (
              <Empty>点击图中的节点进行编辑。</Empty>
            )}
          </div>
        </div>
      )}

      {tab === 'combos' && <CombosTab />}

      {confirmDelete && (
        <ConfirmDialog
          title="删除剑诀"
          message={
            <>
              确定删除剑诀「{config.techniques.find((t) => t.id === confirmDelete)?.name}」？
              <div className="muted" style={{ marginTop: 6 }}>
                会同时清理其他剑诀、构筑和组合技对它的引用。此操作可以用撤销恢复。
              </div>
            </>
          }
          confirmLabel="删除"
          onConfirm={() => {
            deleteTechnique(confirmDelete);
            if (selectedId === confirmDelete) setSelectedId(null);
            setConfirmDelete(null);
          }}
          onCancel={() => setConfirmDelete(null)}
        />
      )}

      {confirmRestore && (
        <ConfirmDialog
          title="恢复默认剑诀"
          message={
            <>
              这会把剑诀和组合技恢复为初始候选内容，<strong>保留</strong>敌人、构筑和怪潮。
              <div className="muted" style={{ marginTop: 6 }}>
                当前的剑诀修改会丢失，但可以用撤销恢复。
              </div>
            </>
          }
          confirmLabel="恢复默认"
          onConfirm={handleRestoreDefaults}
          onCancel={() => setConfirmRestore(false)}
        />
      )}
    </div>
  );
}

/* ───── 组合技页签 ───── */
function CombosTab() {
  const config = useLab((s) => s.config);
  const upsertCombo = useLab((s) => s.upsertCombo);
  const deleteCombo = useLab((s) => s.deleteCombo);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [confirmDelete, setConfirmDelete] = useState<string | null>(null);

  const selected = config.combos.find((c) => c.id === selectedId) ?? null;
  const byId = new Map(config.techniques.map((t) => [t.id, t]));

  const create = () => {
    const id = slugify(`combo-${Date.now().toString(36)}`) || uid('combo');
    upsertCombo(
      {
        id,
        name: '新组合技',
        schools: ['returnEdge', 'thunder'],
        requiredSlots: ['flying'],
        status: 'candidate',
        entry: '',
        telegraph: '',
        impact: '',
        finisher: '',
        tacticalUse: '',
        shape: 'ring',
        radius: 160,
        length: 0,
        damage: 80,
        pulses: 1,
        pulseInterval: 0.5,
        cooldown: 3.6,
        recursive: false,
        techniques: [],
        notes: '',
      },
      '新建组合技',
    );
    setSelectedId(id);
  };

  return (
    <div style={{ display: 'grid', gridTemplateColumns: '1fr auto', gap: 12, alignItems: 'start' }}>
      <div style={{ minWidth: 0 }}>
        <Panel
          title={`组合技定义（${config.combos.length}）`}
          actions={
            <button className="primary small" onClick={create}>
              + 新建
            </button>
          }
          tight
        >
          {config.combos.length === 0 ? (
            <Empty>还没有组合技。</Empty>
          ) : (
            <table className="data">
              <thead>
                <tr>
                  <th>名称</th>
                  <th style={{ width: 130 }}>门派</th>
                  <th style={{ width: 150 }}>入口槽位</th>
                  <th style={{ width: 70 }}>形态</th>
                  <th className="num" style={{ width: 70 }}>伤害</th>
                  <th className="num" style={{ width: 70 }}>半径</th>
                  <th className="num" style={{ width: 70 }}>冷却</th>
                  <th style={{ width: 70 }}>递归</th>
                  <th style={{ width: 90 }}>操作</th>
                </tr>
              </thead>
              <tbody>
                {config.combos.map((c) => (
                  <tr
                    key={c.id}
                    className={c.id === selectedId ? 'selected' : ''}
                    onClick={() => setSelectedId(c.id)}
                    style={{ cursor: 'pointer' }}
                  >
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
                    <td>
                      <Tag>{c.shape}</Tag>
                    </td>
                    <td className="num">{c.damage}</td>
                    <td className="num">{c.radius}</td>
                    <td className="num">{c.cooldown}</td>
                    <td>{c.recursive ? <span className="tag err">允许</span> : <span className="tag ok">禁止</span>}</td>
                    <td onClick={(e) => e.stopPropagation()}>
                      <button className="small ghost" onClick={() => setConfirmDelete(c.id)}>
                        删除
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </Panel>
      </div>

      <div className="side" style={{ width: 380 }}>
        {selected ? (
          <div>
            <div className="row" style={{ marginBottom: 10 }}>
              <span style={{ fontWeight: 600, fontSize: 14 }}>{selected.name}</span>
              <span className="id mono dim">{selected.id}</span>
            </div>
            <div className="form-grid">
              <div className="field">
                <label>名称</label>
                <input value={selected.name} onChange={(e) => upsertCombo({ ...selected, name: e.target.value })} />
              </div>
              <div className="field">
                <label>空间形态</label>
                <select value={selected.shape} onChange={(e) => upsertCombo({ ...selected, shape: e.target.value as typeof selected.shape })}>
                  <option value="ring">环形</option>
                  <option value="line">直线</option>
                  <option value="zone">驻留区域</option>
                  <option value="fan">扇形</option>
                  <option value="net">收束网</option>
                </select>
              </div>
              <div className="field">
                <label>伤害</label>
                <input type="number" value={selected.damage} onChange={(e) => upsertCombo({ ...selected, damage: Number(e.target.value) })} />
              </div>
              <div className="field">
                <label>半径</label>
                <input type="number" value={selected.radius} onChange={(e) => upsertCombo({ ...selected, radius: Number(e.target.value) })} />
              </div>
              <div className="field">
                <label>长度</label>
                <input type="number" value={selected.length} onChange={(e) => upsertCombo({ ...selected, length: Number(e.target.value) })} />
              </div>
              <div className="field">
                <label>脉冲次数</label>
                <input type="number" value={selected.pulses} onChange={(e) => upsertCombo({ ...selected, pulses: Number(e.target.value) })} />
              </div>
              <div className="field">
                <label>脉冲间隔（秒）</label>
                <input type="number" step="0.05" value={selected.pulseInterval} onChange={(e) => upsertCombo({ ...selected, pulseInterval: Number(e.target.value) })} />
              </div>
              <div className="field">
                <label>冷却（秒）</label>
                <input
                  type="number"
                  step="0.1"
                  className={selected.cooldown > 0 ? '' : 'invalid'}
                  value={selected.cooldown}
                  onChange={(e) => upsertCombo({ ...selected, cooldown: Number(e.target.value) })}
                />
              </div>
              <div className="field full">
                <label>门派（多选）</label>
                <div className="row wrap">
                  {SCHOOLS.map((s) => (
                    <button
                      key={s}
                      className={`small${selected.schools.includes(s) ? ' active' : ''}`}
                      onClick={() => {
                        const next = selected.schools.includes(s)
                          ? selected.schools.filter((x) => x !== s)
                          : [...selected.schools, s];
                        if (next.length > 0) upsertCombo({ ...selected, schools: next });
                      }}
                    >
                      {SCHOOL_NAME[s]}
                    </button>
                  ))}
                </div>
              </div>
              <div className="field full">
                <label>入口槽位（多选）</label>
                <div className="row wrap">
                  {ACTION_SLOTS.map((s) => (
                    <button
                      key={s}
                      className={`small${selected.requiredSlots.includes(s) ? ' active' : ''}`}
                      onClick={() => {
                        const next = selected.requiredSlots.includes(s)
                          ? selected.requiredSlots.filter((x) => x !== s)
                          : [...selected.requiredSlots, s];
                        upsertCombo({ ...selected, requiredSlots: next });
                      }}
                    >
                      {SLOT_NAME[s]}
                    </button>
                  ))}
                </div>
              </div>
              <div className="field full">
                <label>成员剑诀</label>
                <div className="tag-list" style={{ marginBottom: 4 }}>
                  {selected.techniques.map((id) => (
                    <span className="tag" key={id}>
                      {byId.get(id)?.name ?? `${id}（不存在）`}
                      <span
                        className="x"
                        style={{ cursor: 'pointer', marginLeft: 4 }}
                        onClick={() => upsertCombo({ ...selected, techniques: selected.techniques.filter((x) => x !== id) })}
                      >
                        ✕
                      </span>
                    </span>
                  ))}
                </div>
                <select
                  value=""
                  onChange={(e) => {
                    if (!e.target.value) return;
                    if (!selected.techniques.includes(e.target.value)) {
                      upsertCombo({ ...selected, techniques: [...selected.techniques, e.target.value] });
                    }
                  }}
                >
                  <option value="">+ 添加成员剑诀…</option>
                  {config.techniques
                    .filter((t) => !selected.techniques.includes(t.id))
                    .map((t) => (
                      <option key={t.id} value={t.id}>
                        {t.name}（{t.id}）
                      </option>
                    ))}
                </select>
              </div>
              <div className="field full">
                <label>触发入口</label>
                <textarea value={selected.entry} onChange={(e) => upsertCombo({ ...selected, entry: e.target.value })} />
              </div>
              <div className="field full">
                <label>先兆</label>
                <textarea value={selected.telegraph} onChange={(e) => upsertCombo({ ...selected, telegraph: e.target.value })} />
              </div>
              <div className="field full">
                <label>命中时机</label>
                <textarea value={selected.impact} onChange={(e) => upsertCombo({ ...selected, impact: e.target.value })} />
              </div>
              <div className="field full">
                <label>收尾</label>
                <textarea value={selected.finisher} onChange={(e) => upsertCombo({ ...selected, finisher: e.target.value })} />
              </div>
              <div className="field full">
                <label>战术用途</label>
                <textarea value={selected.tacticalUse} onChange={(e) => upsertCombo({ ...selected, tacticalUse: e.target.value })} />
              </div>
              <div className="field full">
                <label className="row" style={{ margin: 0 }}>
                  <input
                    type="checkbox"
                    checked={selected.recursive}
                    onChange={(e) => upsertCombo({ ...selected, recursive: e.target.checked })}
                  />
                  <span style={{ color: 'var(--text-1)' }}>允许被递归触发</span>
                </label>
                <div className="hint">
                  当前已实现的组合技禁止递归。开启会带来无限触发风险。
                </div>
              </div>
              <div className="field full">
                <label>备注</label>
                <textarea value={selected.notes} onChange={(e) => upsertCombo({ ...selected, notes: e.target.value })} />
              </div>
            </div>
          </div>
        ) : (
          <Empty>选择一个组合技进行编辑。</Empty>
        )}
      </div>

      {confirmDelete && (
        <ConfirmDialog
          title="删除组合技"
          message={`确定删除组合技「${config.combos.find((c) => c.id === confirmDelete)?.name}」？`}
          confirmLabel="删除"
          onConfirm={() => {
            deleteCombo(confirmDelete);
            if (selectedId === confirmDelete) setSelectedId(null);
            setConfirmDelete(null);
          }}
          onCancel={() => setConfirmDelete(null)}
        />
      )}
    </div>
  );
}
