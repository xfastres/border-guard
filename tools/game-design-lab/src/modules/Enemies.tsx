import React, { useMemo, useState } from 'react';
import type { AttackKind, Enemy, EnemySkill, TacticalRole } from '../types/domain';
import {
  ATTACK_NAME,
  BEHAVIOR_NAME,
  ROLE_NAME,
  SCHOOLS,
  TIER_NAME,
} from '../types/domain';
import { ENEMY_BASELINE } from '../data/gameBaseline';
import { useLab } from '../store/useLab';
import { uid } from '../lib/util';
import {
  Callout,
  ConfirmDialog,
  Empty,
  Panel,
  SearchBox,
  StatusTag,
  Tag,
  TierTag,
} from '../components/ui';

const ROLES = Object.keys(ROLE_NAME) as TacticalRole[];
const ATTACKS = Object.keys(ATTACK_NAME) as AttackKind[];
const STATES = Object.keys(BEHAVIOR_NAME) as Enemy['states'][number][];

function emptyEnemy(): Enemy {
  return {
    id: uid('enemy'),
    name: '新敌人',
    tier: 'normal',
    roles: ['fodder'],
    status: 'candidate',
    hp: 60,
    speed: 150,
    radius: 20,
    attackRange: 40,
    attackDamage: 10,
    attackInterval: 1.2,
    windup: 0.3,
    recover: 0.4,
    telegraph: 0.5,
    chaseRange: 900,
    turnRate: 1,
    knockbackResist: 1,
    staggerResist: 0,
    states: ['approach', 'windup', 'attack', 'recover', 'stagger', 'dead'],
    skills: [],
    spawnCondition: '',
    earliestTime: 0,
    xpOrbs: 1,
    xpValue: 4.2,
    intentGain: 3.2,
    silhouette: '',
    counterplay: '',
    answers: {
      whyNeeded: '',
      whatProblem: '',
      howToRead: '',
      howToCounter: '',
      goodWith: '',
      unfairWith: '',
    },
    phases: [],
    notes: '',
  };
}

export function EnemiesModule({
  filterTier,
  focusId,
}: {
  /**
   * 只展示某一类敌人。
   * 'boss' 只看首领；'non-boss' 看普通与精英（首领设计单独一页）。
   */
  filterTier?: Enemy['tier'] | 'non-boss';
  focusId?: string;
} = {}) {
  const config = useLab((s) => s.config);
  const upsertEnemy = useLab((s) => s.upsertEnemy);
  const deleteEnemy = useLab((s) => s.deleteEnemy);
  const duplicateEnemy = useLab((s) => s.duplicateEnemy);

  const [selectedId, setSelectedId] = useState<string | null>(focusId ?? config.enemies[0]?.id ?? null);
  const [query, setQuery] = useState('');
  const [tierFilter, setTierFilter] = useState<'all' | Enemy['tier'] | 'non-boss'>(filterTier ?? 'all');
  const [roleFilter, setRoleFilter] = useState<'all' | TacticalRole>('all');
  const [confirmDelete, setConfirmDelete] = useState<string | null>(null);

  const selected = useMemo(
    () => config.enemies.find((e) => e.id === selectedId) ?? null,
    [config.enemies, selectedId],
  );

  const filtered = useMemo(() => {
    const q = query.trim().toLowerCase();
    return config.enemies.filter((e) => {
      if (tierFilter === 'non-boss' && e.tier === 'boss') return false;
      if (tierFilter !== 'all' && tierFilter !== 'non-boss' && e.tier !== tierFilter) return false;
      if (roleFilter !== 'all' && !e.roles.includes(roleFilter)) return false;
      if (!q) return true;
      return (
        e.name.toLowerCase().includes(q) ||
        e.id.toLowerCase().includes(q) ||
        e.silhouette.toLowerCase().includes(q) ||
        e.answers.whatProblem.toLowerCase().includes(q)
      );
    });
  }, [config.enemies, query, tierFilter, roleFilter]);

  const roleCoverage = useMemo(() => {
    const map = new Map<TacticalRole, number>();
    for (const r of ROLES) map.set(r, 0);
    for (const e of config.enemies) for (const r of e.roles) map.set(r, (map.get(r) ?? 0) + 1);
    return map;
  }, [config.enemies]);

  const handleCreate = () => {
    const e = emptyEnemy();
    upsertEnemy(e, `新建敌人「${e.name}」`);
    setSelectedId(e.id);
  };

  return (
    <div>
      <div className="page-head">
        <div>
          <h1>敌人设计器</h1>
          <p className="desc">
            候选敌人，不等于已实现的敌人。当前游戏只有四种敌人（见「已实现基线」）。
            每种敌人必须承担明确的战术职责，并说明玩家如何识别与反制。
          </p>
        </div>
        <div className="actions">
          <button className="primary" onClick={handleCreate}>
            + 新建敌人
          </button>
        </div>
      </div>

      <Panel title="战术职责覆盖">
        <div className="row wrap">
          {ROLES.map((r) => {
            const n = roleCoverage.get(r) ?? 0;
            return (
              <span key={r} className={`tag ${n === 0 ? 'err' : n === 1 ? 'warn' : 'ok'}`}>
                {ROLE_NAME[r]} {n}
              </span>
            );
          })}
        </div>
        <div className="muted" style={{ marginTop: 6, fontSize: 11 }}>
          每种职责至少应有一种敌人承担。红色表示没有任何敌人承担该职责。
        </div>
      </Panel>

      <div style={{ display: 'grid', gridTemplateColumns: '1fr auto', gap: 12, alignItems: 'start' }}>
        <div style={{ minWidth: 0 }}>
          <Panel
            title={`敌人（${filtered.length} / ${config.enemies.length}）`}
            actions={<SearchBox value={query} onChange={setQuery} placeholder="搜索名称 / ID / 特征" />}
            tight
          >
            <div className="row wrap" style={{ padding: '8px 12px', borderBottom: '1px solid var(--line-1)' }}>
              <select value={tierFilter} onChange={(e) => setTierFilter(e.target.value as typeof tierFilter)} style={{ width: 110 }}>
                <option value="all">全部层级</option>
                <option value="normal">普通</option>
                <option value="elite">精英</option>
                <option value="boss">首领</option>
              </select>
              <select value={roleFilter} onChange={(e) => setRoleFilter(e.target.value as typeof roleFilter)} style={{ width: 130 }}>
                <option value="all">全部职责</option>
                {ROLES.map((r) => (
                  <option key={r} value={r}>
                    {ROLE_NAME[r]}
                  </option>
                ))}
              </select>
              {(query || tierFilter !== 'all' || roleFilter !== 'all') && (
                <button
                  className="small ghost"
                  onClick={() => {
                    setQuery('');
                    setTierFilter('all');
                    setRoleFilter('all');
                  }}
                >
                  清除筛选
                </button>
              )}
            </div>

            {filtered.length === 0 ? (
              <Empty>没有匹配的敌人。</Empty>
            ) : (
              <div style={{ maxHeight: 'calc(100vh - 380px)', overflowY: 'auto' }}>
                <table className="data">
                  <thead>
                    <tr>
                      <th>名称</th>
                      <th style={{ width: 60 }}>层级</th>
                      <th style={{ width: 160 }}>职责</th>
                      <th className="num" style={{ width: 70 }}>生命</th>
                      <th className="num" style={{ width: 60 }}>速度</th>
                      <th className="num" style={{ width: 60 }}>半径</th>
                      <th className="num" style={{ width: 60 }}>技能</th>
                      <th style={{ width: 70 }}>状态</th>
                      <th style={{ width: 96 }}>操作</th>
                    </tr>
                  </thead>
                  <tbody>
                    {filtered.map((e) => (
                      <tr
                        key={e.id}
                        className={e.id === selectedId ? 'selected' : ''}
                        onClick={() => setSelectedId(e.id)}
                        style={{ cursor: 'pointer' }}
                      >
                        <td>
                          {e.name}
                          <div className="id">{e.id}</div>
                        </td>
                        <td>
                          <TierTag tier={e.tier} />
                        </td>
                        <td>
                          <span className="tag-list">
                            {e.roles.map((r) => (
                              <Tag key={r}>{ROLE_NAME[r]}</Tag>
                            ))}
                          </span>
                        </td>
                        <td className="num">{e.hp}</td>
                        <td className="num">{e.speed}</td>
                        <td className="num">{e.radius}</td>
                        <td className="num">{e.skills.length}</td>
                        <td>
                          <StatusTag status={e.status} />
                        </td>
                        <td onClick={(ev) => ev.stopPropagation()}>
                          <div className="row" style={{ gap: 3 }}>
                            <button className="small ghost" onClick={() => duplicateEnemy(e.id)}>复制</button>
                            <button className="small ghost" onClick={() => setConfirmDelete(e.id)}>删除</button>
                          </div>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </Panel>

          <Panel title="已实现的敌人（参考基线）">
            <table className="data">
              <thead>
                <tr>
                  <th>名称</th>
                  <th className="num">生命</th>
                  <th className="num">速度</th>
                  <th className="num">半径</th>
                  <th className="num">击退抗性</th>
                  <th>攻击</th>
                </tr>
              </thead>
              <tbody>
                {ENEMY_BASELINE.map((b) => (
                  <tr key={b.kind}>
                    <td>
                      {b.name}
                      <div className="id">
                        {b.source.file}:{b.source.lines}
                      </div>
                    </td>
                    <td className="num">{b.hp}</td>
                    <td className="num">{b.speed}</td>
                    <td className="num">{b.radius}</td>
                    <td className="num">{b.knockbackResist}</td>
                    <td className="muted">{b.attackSummary}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </Panel>
        </div>

        <div className="side" style={{ width: 420 }}>
          {selected ? (
            <EnemyEditor enemy={selected} onChange={(patch) => upsertEnemy({ ...selected, ...patch })} />
          ) : (
            <Empty>选择一个敌人进行编辑。</Empty>
          )}
        </div>
      </div>

      {confirmDelete && (
        <ConfirmDialog
          title="删除敌人"
          message={
            <>
              确定删除敌人「{config.enemies.find((e) => e.id === confirmDelete)?.name}」？
              <div className="muted" style={{ marginTop: 6 }}>
                引用了该敌人的怪潮片段和事件也会被移除。可以用撤销恢复。
              </div>
            </>
          }
          confirmLabel="删除"
          onConfirm={() => {
            deleteEnemy(confirmDelete);
            if (selectedId === confirmDelete) setSelectedId(null);
            setConfirmDelete(null);
          }}
          onCancel={() => setConfirmDelete(null)}
        />
      )}
    </div>
  );
}

/* ───── 编辑器 ───── */
function EnemyEditor({ enemy, onChange }: { enemy: Enemy; onChange: (patch: Partial<Enemy>) => void }) {
  const [previewSkillId, setPreviewSkillId] = useState<string | null>(null);
  const previewSkill = enemy.skills.find((s) => s.id === previewSkillId) ?? enemy.skills[0] ?? null;

  const addSkill = () => {
    const s: EnemySkill = {
      id: uid('skill'),
      name: '新技能',
      kind: 'slam',
      windup: 0.4,
      telegraph: 0.6,
      active: 0.2,
      recover: 0.5,
      cooldown: 2.5,
      damage: 15,
      range: 120,
      arcDeg: 0,
      minRange: 0,
      maxRange: 300,
      description: '',
      shape: 'circle',
    };
    onChange({ skills: [...enemy.skills, s] });
    setPreviewSkillId(s.id);
  };

  const updateSkill = (id: string, patch: Partial<EnemySkill>) => {
    onChange({ skills: enemy.skills.map((s) => (s.id === id ? { ...s, ...patch } : s)) });
  };

  const removeSkill = (id: string) => {
    onChange({
      skills: enemy.skills.filter((s) => s.id !== id),
      phases: enemy.phases.map((p) => ({ ...p, skills: p.skills.filter((x) => x !== id) })),
    });
  };

  const ANSWERS: { key: keyof Enemy['answers']; label: string }[] = [
    { key: 'whyNeeded', label: '为什么需要这种敌人' },
    { key: 'whatProblem', label: '它解决什么玩法问题' },
    { key: 'howToRead', label: '玩家如何提前识别危险' },
    { key: 'howToCounter', label: '玩家如何反制' },
    { key: 'goodWith', label: '应与哪些敌人组合' },
    { key: 'unfairWith', label: '哪些组合容易产生不公平体验' },
  ];

  return (
    <div>
      <div className="row" style={{ marginBottom: 10 }}>
        <span style={{ fontWeight: 600, fontSize: 14 }}>{enemy.name}</span>
        <span className="id mono dim">{enemy.id}</span>
        <span className="grow" />
        <TierTag tier={enemy.tier} />
      </div>

      <div className="section-title">基础</div>
      <div className="form-grid">
        <div className="field">
          <label>名称</label>
          <input value={enemy.name} onChange={(e) => onChange({ name: e.target.value })} />
        </div>
        <div className="field">
          <label>层级</label>
          <select value={enemy.tier} onChange={(e) => onChange({ tier: e.target.value as Enemy['tier'] })}>
            {Object.entries(TIER_NAME).map(([k, v]) => (
              <option key={k} value={k}>
                {v}
              </option>
            ))}
          </select>
        </div>
        <div className="field full">
          <label>战术职责（多选）</label>
          <div className="row wrap">
            {ROLES.map((r) => (
              <button
                key={r}
                className={`small${enemy.roles.includes(r) ? ' active' : ''}`}
                onClick={() => {
                  const next = enemy.roles.includes(r) ? enemy.roles.filter((x) => x !== r) : [...enemy.roles, r];
                  onChange({ roles: next });
                }}
              >
                {ROLE_NAME[r]}
              </button>
            ))}
          </div>
        </div>
        <div className="field">
          <label>生命值</label>
          <input type="number" className={enemy.hp > 0 ? '' : 'invalid'} value={enemy.hp} onChange={(e) => onChange({ hp: Number(e.target.value) })} />
        </div>
        <div className="field">
          <label>移动速度</label>
          <input type="number" value={enemy.speed} onChange={(e) => onChange({ speed: Number(e.target.value) })} />
        </div>
        <div className="field">
          <label>碰撞半径</label>
          <input type="number" className={enemy.radius > 0 ? '' : 'invalid'} value={enemy.radius} onChange={(e) => onChange({ radius: Number(e.target.value) })} />
        </div>
        <div className="field">
          <label>攻击距离</label>
          <input type="number" value={enemy.attackRange} onChange={(e) => onChange({ attackRange: Number(e.target.value) })} />
        </div>
        <div className="field">
          <label>攻击伤害</label>
          <input type="number" value={enemy.attackDamage} onChange={(e) => onChange({ attackDamage: Number(e.target.value) })} />
        </div>
        <div className="field">
          <label>攻击间隔（秒）</label>
          <input type="number" step="0.1" value={enemy.attackInterval} onChange={(e) => onChange({ attackInterval: Number(e.target.value) })} />
        </div>
        <div className="field">
          <label>前摇（秒）</label>
          <input type="number" step="0.05" value={enemy.windup} onChange={(e) => onChange({ windup: Number(e.target.value) })} />
        </div>
        <div className="field">
          <label>后摇（秒）</label>
          <input type="number" step="0.05" value={enemy.recover} onChange={(e) => onChange({ recover: Number(e.target.value) })} />
        </div>
        <div className="field">
          <label>预警时间（秒）</label>
          <input
            type="number"
            step="0.05"
            className={enemy.telegraph >= 0.3 ? '' : 'invalid'}
            value={enemy.telegraph}
            onChange={(e) => onChange({ telegraph: Number(e.target.value) })}
          />
          <div className="hint">参考：妖卒 0.52、魔傀 0.68、首领 0.62~0.78。</div>
        </div>
        <div className="field">
          <label>追击范围</label>
          <input type="number" value={enemy.chaseRange} onChange={(e) => onChange({ chaseRange: Number(e.target.value) })} />
        </div>
        <div className="field">
          <label>转向能力 0~1</label>
          <input type="number" step="0.05" min={0} max={1} value={enemy.turnRate} onChange={(e) => onChange({ turnRate: Number(e.target.value) })} />
        </div>
        <div className="field">
          <label>击退抗性 0~1</label>
          <input type="number" step="0.05" min={0} max={1} value={enemy.knockbackResist} onChange={(e) => onChange({ knockbackResist: Number(e.target.value) })} />
          <div className="hint">参考：小妖 1.0、魔傀 0.28、首领 0.08。</div>
        </div>
        <div className="field">
          <label>硬直抗性 0~1</label>
          <input type="number" step="0.05" min={0} max={1} value={enemy.staggerResist} onChange={(e) => onChange({ staggerResist: Number(e.target.value) })} />
        </div>
        <div className="field">
          <label>最早出现时间（秒）</label>
          <input type="number" value={enemy.earliestTime} onChange={(e) => onChange({ earliestTime: Number(e.target.value) })} />
        </div>
        <div className="field">
          <label>经验球数量</label>
          <input type="number" value={enemy.xpOrbs} onChange={(e) => onChange({ xpOrbs: Number(e.target.value) })} />
        </div>
        <div className="field">
          <label>单球经验</label>
          <input type="number" step="0.1" value={enemy.xpValue} onChange={(e) => onChange({ xpValue: Number(e.target.value) })} />
        </div>
        <div className="field">
          <label>击杀剑意</label>
          <input type="number" step="0.1" value={enemy.intentGain} onChange={(e) => onChange({ intentGain: Number(e.target.value) })} />
        </div>
        <div className="field full">
          <label>出现条件</label>
          <input value={enemy.spawnCondition} onChange={(e) => onChange({ spawnCondition: e.target.value })} />
        </div>
        <div className="field full">
          <label>视觉辨识特征</label>
          <textarea value={enemy.silhouette} onChange={(e) => onChange({ silhouette: e.target.value })} />
        </div>
        <div className="field full">
          <label>玩家应对方式</label>
          <textarea value={enemy.counterplay} onChange={(e) => onChange({ counterplay: e.target.value })} />
        </div>
      </div>

      <div className="section-title">行为状态</div>
      <div className="row wrap" style={{ marginBottom: 8 }}>
        {STATES.map((s) => (
          <button
            key={s}
            className={`small${enemy.states.includes(s) ? ' active' : ''}`}
            onClick={() => {
              const next = enemy.states.includes(s) ? enemy.states.filter((x) => x !== s) : [...enemy.states, s];
              onChange({ states: next });
            }}
          >
            {BEHAVIOR_NAME[s]}
          </button>
        ))}
      </div>
      <BehaviorDiagram enemy={enemy} />

      <div className="section-title">
        技能（{enemy.skills.length}）
        <button className="small primary" style={{ marginLeft: 'auto' }} onClick={addSkill}>
          + 添加技能
        </button>
      </div>
      {enemy.tier === 'boss' && enemy.skills.length < 3 && (
        <Callout kind="err">首领至少需要三个技能。</Callout>
      )}
      {enemy.skills.map((s) => (
        <div key={s.id} className="panel" style={{ marginBottom: 8 }}>
          <div className="panel-head">
            <span>{s.name}</span>
            <span className="id">{s.id}</span>
            <span className="spacer" />
            <button className="small ghost" onClick={() => setPreviewSkillId(s.id)}>
              预览
            </button>
            <button className="small ghost" onClick={() => removeSkill(s.id)}>
              删除
            </button>
          </div>
          <div className="panel-body">
            <div className="form-grid">
              <div className="field">
                <label>名称</label>
                <input value={s.name} onChange={(e) => updateSkill(s.id, { name: e.target.value })} />
              </div>
              <div className="field">
                <label>攻击方式</label>
                <select value={s.kind} onChange={(e) => updateSkill(s.id, { kind: e.target.value as AttackKind })}>
                  {ATTACKS.map((a) => (
                    <option key={a} value={a}>
                      {ATTACK_NAME[a]}
                    </option>
                  ))}
                </select>
              </div>
              <div className="field">
                <label>预警形状</label>
                <select value={s.shape} onChange={(e) => updateSkill(s.id, { shape: e.target.value as EnemySkill['shape'] })}>
                  <option value="circle">圆形</option>
                  <option value="fan">扇形</option>
                  <option value="line">直线</option>
                  <option value="ring">环形</option>
                  <option value="point">单点</option>
                </select>
              </div>
              <div className="field">
                <label>伤害</label>
                <input type="number" value={s.damage} onChange={(e) => updateSkill(s.id, { damage: Number(e.target.value) })} />
              </div>
              <div className="field">
                <label>预警时间（秒）</label>
                <input
                  type="number"
                  step="0.05"
                  className={s.telegraph >= 0.3 ? '' : 'invalid'}
                  value={s.telegraph}
                  onChange={(e) => updateSkill(s.id, { telegraph: Number(e.target.value) })}
                />
              </div>
              <div className="field">
                <label>前摇（秒）</label>
                <input type="number" step="0.05" value={s.windup} onChange={(e) => updateSkill(s.id, { windup: Number(e.target.value) })} />
              </div>
              <div className="field">
                <label>判定持续（秒）</label>
                <input type="number" step="0.05" value={s.active} onChange={(e) => updateSkill(s.id, { active: Number(e.target.value) })} />
              </div>
              <div className="field">
                <label>后摇（秒）</label>
                <input type="number" step="0.05" value={s.recover} onChange={(e) => updateSkill(s.id, { recover: Number(e.target.value) })} />
              </div>
              <div className="field">
                <label>冷却（秒）</label>
                <input type="number" step="0.1" value={s.cooldown} onChange={(e) => updateSkill(s.id, { cooldown: Number(e.target.value) })} />
              </div>
              <div className="field">
                <label>范围 / 半径</label>
                <input type="number" value={s.range} onChange={(e) => updateSkill(s.id, { range: Number(e.target.value) })} />
              </div>
              <div className="field">
                <label>角度（度）</label>
                <input type="number" value={s.arcDeg} onChange={(e) => updateSkill(s.id, { arcDeg: Number(e.target.value) })} />
              </div>
              <div className="field">
                <label>触发最小距离</label>
                <input type="number" value={s.minRange} onChange={(e) => updateSkill(s.id, { minRange: Number(e.target.value) })} />
              </div>
              <div className="field">
                <label>触发最大距离</label>
                <input type="number" value={s.maxRange} onChange={(e) => updateSkill(s.id, { maxRange: Number(e.target.value) })} />
              </div>
              <div className="field full">
                <label>描述</label>
                <textarea value={s.description} onChange={(e) => updateSkill(s.id, { description: e.target.value })} />
              </div>
            </div>
          </div>
        </div>
      ))}

      <div className="section-title">二维攻击范围预览</div>
      <AttackRangePreview enemy={enemy} skill={previewSkill} />
      {enemy.skills.length > 0 && (
        <select
          value={previewSkill?.id ?? ''}
          onChange={(e) => setPreviewSkillId(e.target.value)}
          style={{ marginTop: 6 }}
        >
          {enemy.skills.map((s) => (
            <option key={s.id} value={s.id}>
              预览：{s.name}
            </option>
          ))}
        </select>
      )}

      {enemy.tier === 'boss' && (
        <>
          <div className="section-title">
            转阶段（{enemy.phases.length}）
            <button
              className="small primary"
              style={{ marginLeft: 'auto' }}
              onClick={() =>
                onChange({
                  phases: [
                    ...enemy.phases,
                    {
                      id: uid('phase'),
                      name: `阶段 ${enemy.phases.length + 1}`,
                      hpThreshold: 0.5,
                      skills: enemy.skills.map((s) => s.id),
                      intervalMult: 1,
                      telegraphMult: 1,
                      description: '',
                    },
                  ],
                })
              }
            >
              + 添加阶段
            </button>
          </div>
          {enemy.phases.map((p, i) => (
            <div key={p.id} className="panel" style={{ marginBottom: 8 }}>
              <div className="panel-head">
                <span>{p.name}</span>
                <span className="spacer" />
                <button
                  className="small ghost"
                  onClick={() => onChange({ phases: enemy.phases.filter((x) => x.id !== p.id) })}
                >
                  删除
                </button>
              </div>
              <div className="panel-body">
                <div className="form-grid">
                  <div className="field">
                    <label>名称</label>
                    <input
                      value={p.name}
                      onChange={(e) =>
                        onChange({ phases: enemy.phases.map((x, j) => (j === i ? { ...x, name: e.target.value } : x)) })
                      }
                    />
                  </div>
                  <div className="field">
                    <label>生命阈值 0~1</label>
                    <input
                      type="number"
                      step="0.05"
                      min={0}
                      max={1}
                      value={p.hpThreshold}
                      onChange={(e) =>
                        onChange({ phases: enemy.phases.map((x, j) => (j === i ? { ...x, hpThreshold: Number(e.target.value) } : x)) })
                      }
                    />
                  </div>
                  <div className="field">
                    <label>攻击间隔倍率</label>
                    <input
                      type="number"
                      step="0.05"
                      value={p.intervalMult}
                      onChange={(e) =>
                        onChange({ phases: enemy.phases.map((x, j) => (j === i ? { ...x, intervalMult: Number(e.target.value) } : x)) })
                      }
                    />
                  </div>
                  <div className="field">
                    <label>预警时间倍率</label>
                    <input
                      type="number"
                      step="0.05"
                      value={p.telegraphMult}
                      onChange={(e) =>
                        onChange({ phases: enemy.phases.map((x, j) => (j === i ? { ...x, telegraphMult: Number(e.target.value) } : x)) })
                      }
                    />
                  </div>
                  <div className="field full">
                    <label>可用技能</label>
                    <div className="row wrap">
                      {enemy.skills.map((s) => (
                        <button
                          key={s.id}
                          className={`small${p.skills.includes(s.id) ? ' active' : ''}`}
                          onClick={() => {
                            const next = p.skills.includes(s.id) ? p.skills.filter((x) => x !== s.id) : [...p.skills, s.id];
                            onChange({ phases: enemy.phases.map((x, j) => (j === i ? { ...x, skills: next } : x)) });
                          }}
                        >
                          {s.name}
                        </button>
                      ))}
                    </div>
                  </div>
                  <div className="field full">
                    <label>阶段描述</label>
                    <textarea
                      value={p.description}
                      onChange={(e) =>
                        onChange({ phases: enemy.phases.map((x, j) => (j === i ? { ...x, description: e.target.value } : x)) })
                      }
                    />
                  </div>
                </div>
              </div>
            </div>
          ))}
        </>
      )}

      <div className="section-title">战术职责说明</div>
      <div className="col">
        {ANSWERS.map((a) => (
          <div className="field" key={a.key}>
            <label>{a.label}</label>
            <textarea
              className={enemy.answers[a.key]?.trim() ? '' : 'invalid'}
              value={enemy.answers[a.key]}
              onChange={(e) => onChange({ answers: { ...enemy.answers, [a.key]: e.target.value } })}
            />
          </div>
        ))}
      </div>

      <div className="section-title">备注</div>
      <textarea value={enemy.notes} onChange={(e) => onChange({ notes: e.target.value })} />
    </div>
  );
}

/* ───── 行为状态图 ───── */
function BehaviorDiagram({ enemy }: { enemy: Enemy }) {
  const order: Enemy['states'][number][] = ['approach', 'windup', 'attack', 'recover', 'stagger', 'retreat', 'support', 'dead'];
  const active = order.filter((s) => enemy.states.includes(s));
  const W = 340;
  const boxW = 76;
  const boxH = 28;
  const gap = 10;
  const cols = 3;
  const rows = Math.ceil(active.length / cols);
  const H = rows * (boxH + gap) + 16;

  return (
    <div style={{ overflowX: 'auto', border: '1px solid var(--line-1)', borderRadius: 4, background: 'var(--bg-0)' }}>
      <svg width={W} height={H} style={{ display: 'block' }}>
        <defs>
          <marker id="state-arrow" markerWidth="7" markerHeight="7" refX="6" refY="3.5" orient="auto">
            <path d="M0,0 L7,3.5 L0,7 Z" fill="#3d4b60" />
          </marker>
        </defs>
        {active.map((s, i) => {
          const col = i % cols;
          const row = Math.floor(i / cols);
          const x = 12 + col * (boxW + gap);
          const y = 10 + row * (boxH + gap);
          const next = active[i + 1];
          const nx = next ? 12 + ((i + 1) % cols) * (boxW + gap) : null;
          const ny = next ? 10 + Math.floor((i + 1) / cols) * (boxH + gap) : null;
          return (
            <g key={s}>
              {next && nx !== null && ny !== null && (
                <line
                  x1={x + boxW / 2}
                  y1={y + boxH}
                  x2={nx + boxW / 2}
                  y2={ny}
                  stroke="#3d4b60"
                  strokeWidth={1.2}
                  markerEnd="url(#state-arrow)"
                />
              )}
              <rect
                x={x}
                y={y}
                width={boxW}
                height={boxH}
                rx={4}
                fill={s === 'dead' ? '#2b1719' : s === 'windup' ? '#2a2114' : '#171e29'}
                stroke={s === 'dead' ? '#6b3538' : s === 'windup' ? '#6a5224' : '#2f3b4d'}
              />
              <text x={x + boxW / 2} y={y + boxH / 2 + 4} textAnchor="middle" fill="#e6edf5" fontSize="11">
                {BEHAVIOR_NAME[s]}
              </text>
            </g>
          );
        })}
      </svg>
    </div>
  );
}

/* ───── 二维攻击范围预览 ───── */
function AttackRangePreview({ enemy, skill }: { enemy: Enemy; skill: EnemySkill | null }) {
  const size = 300;
  const center = size / 2;
  // 缩放：让最大范围正好填满画布
  const maxRange = Math.max(
    skill?.range ?? 0,
    skill?.maxRange ?? 0,
    enemy.attackRange,
    enemy.radius,
    120,
  );
  const scale = (center - 20) / maxRange;

  if (!skill) {
    return (
      <div style={{ border: '1px solid var(--line-1)', borderRadius: 4, background: 'var(--bg-0)', padding: 12 }}>
        <div className="dim">该敌人没有技能，无法预览攻击范围。</div>
      </div>
    );
  }

  const r = Math.max(2, skill.range * scale);
  const arcRad = (skill.arcDeg * Math.PI) / 180;

  return (
    <div style={{ border: '1px solid var(--line-1)', borderRadius: 4, background: 'var(--bg-0)' }}>
      <svg width={size} height={size} style={{ display: 'block', margin: '0 auto' }}>
        {/* 网格 */}
        {[0.25, 0.5, 0.75, 1].map((f) => (
          <circle
            key={f}
            cx={center}
            cy={center}
            r={maxRange * scale * f}
            fill="none"
            stroke="#232d3c"
            strokeDasharray="2 3"
          />
        ))}
        {/* 触发距离范围 */}
        {skill.maxRange > 0 && (
          <circle
            cx={center}
            cy={center}
            r={skill.maxRange * scale}
            fill="none"
            stroke="#3d4b60"
            strokeDasharray="4 4"
          />
        )}
        {skill.minRange > 0 && (
          <circle
            cx={center}
            cy={center}
            r={skill.minRange * scale}
            fill="none"
            stroke="#566375"
            strokeDasharray="2 2"
          />
        )}

        {/* 攻击判定形状 */}
        {skill.shape === 'circle' && (
          <circle cx={center} cy={center} r={r} fill="rgba(224,108,108,0.16)" stroke="#e06c6c" strokeWidth={1.5} />
        )}
        {skill.shape === 'ring' && (
          <>
            <circle cx={center} cy={center} r={r} fill="rgba(224,108,108,0.10)" stroke="#e06c6c" strokeWidth={1.5} />
            <circle cx={center} cy={center} r={r * 0.55} fill="#0d1117" stroke="#e06c6c" strokeWidth={1} strokeDasharray="3 3" />
          </>
        )}
        {skill.shape === 'fan' && (
          <path
            d={`M ${center} ${center} L ${center + r * Math.cos(-arcRad / 2)} ${center + r * Math.sin(-arcRad / 2)} A ${r} ${r} 0 ${
              arcRad > Math.PI ? 1 : 0
            } 1 ${center + r * Math.cos(arcRad / 2)} ${center + r * Math.sin(arcRad / 2)} Z`}
            fill="rgba(224,108,108,0.16)"
            stroke="#e06c6c"
            strokeWidth={1.5}
          />
        )}
        {skill.shape === 'line' && (
          <rect
            x={center}
            y={center - Math.max(4, enemy.radius * scale)}
            width={r}
            height={Math.max(8, enemy.radius * scale * 2)}
            fill="rgba(224,108,108,0.16)"
            stroke="#e06c6c"
            strokeWidth={1.5}
          />
        )}
        {skill.shape === 'point' && (
          <circle cx={center} cy={center} r={Math.max(4, enemy.radius * scale)} fill="rgba(224,108,108,0.3)" stroke="#e06c6c" />
        )}

        {/* 敌人本体 */}
        <circle
          cx={center}
          cy={center}
          r={Math.max(4, enemy.radius * scale)}
          fill="#1e2734"
          stroke="#a9b6c7"
          strokeWidth={1.5}
        />

        {/* 玩家参考位置（距离 = 触发最大距离的 70%） */}
        {skill.maxRange > 0 && (
          <g>
            <circle
              cx={center + skill.maxRange * scale * 0.7}
              cy={center}
              r={Math.max(3, 18 * scale)}
              fill="#16222f"
              stroke="#7fb4d9"
              strokeWidth={1.2}
            />
            <text x={center + skill.maxRange * scale * 0.7} y={center - 8} textAnchor="middle" fill="#7fb4d9" fontSize="10">
              玩家
            </text>
          </g>
        )}

        <text x={8} y={14} fill="#7b8899" fontSize="10">
          满刻度 {maxRange} 像素
        </text>
      </svg>
      <div style={{ padding: '6px 10px', borderTop: '1px solid var(--line-1)', fontSize: 11, color: 'var(--text-3)' }}>
        <div>
          技能「{skill.name}」· {ATTACK_NAME[skill.kind]} · 预警 {skill.telegraph} 秒 · 伤害 {skill.damage}
        </div>
        <div>
          虚线外圈 = 触发最大距离 {skill.maxRange || '未设'}；内圈 = 触发最小距离 {skill.minRange || '未设'}。
          红色区域 = 判定范围。这是示意预览，不是实机截图。
        </div>
      </div>
    </div>
  );
}

export { SCHOOLS };
