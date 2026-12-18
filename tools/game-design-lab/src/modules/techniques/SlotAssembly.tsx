import React, { useMemo, useState } from 'react';
import type { ActionSlot, Build, Technique } from '../../types/domain';
import { ACTION_SLOTS, SCHOOL_NAME, SLOT_KEY_HINT, SLOT_NAME } from '../../types/domain';
import { SLOT_BASELINE } from '../../data/gameBaseline';
import { useLab } from '../../store/useLab';
import { Callout, Empty, Panel, SchoolTag, Tag } from '../../components/ui';

interface DragPayload {
  techniqueId: string;
  fromSlot: ActionSlot | null;
}

/**
 * 动作槽装配。
 * 支持拖拽装配、跨槽移动、卸下、交换和同槽组合。
 */
export function SlotAssembly({ build }: { build: Build }) {
  const techniques = useLab((s) => s.config.techniques);
  const upsertBuild = useLab((s) => s.upsertBuild);
  const [drag, setDrag] = useState<DragPayload | null>(null);
  const [overSlot, setOverSlot] = useState<ActionSlot | null>(null);
  const [poolFilter, setPoolFilter] = useState('');
  const [poolSchool, setPoolSchool] = useState<string>('all');

  const byId = useMemo(() => new Map(techniques.map((t) => [t.id, t])), [techniques]);

  const setSlots = (slots: Record<ActionSlot, string[]>, summary: string) => {
    upsertBuild({ ...build, slots }, summary);
  };

  const equip = (techniqueId: string, toSlot: ActionSlot, fromSlot: ActionSlot | null) => {
    const t = byId.get(techniqueId);
    if (!t) return;
    const slots = { ...build.slots } as Record<ActionSlot, string[]>;
    for (const k of ACTION_SLOTS) slots[k] = [...(slots[k] ?? [])];

    if (fromSlot === toSlot) {
      // 同槽：移到首位（作为主剑诀）
      slots[toSlot] = [techniqueId, ...slots[toSlot].filter((x) => x !== techniqueId)];
      setSlots(slots, `把「${t.name}」设为${SLOT_NAME[toSlot]}槽主位`);
      return;
    }
    if (fromSlot) {
      slots[fromSlot] = slots[fromSlot].filter((x) => x !== techniqueId);
    }
    if (!slots[toSlot].includes(techniqueId)) {
      slots[toSlot] = [...slots[toSlot], techniqueId];
    }
    setSlots(
      slots,
      fromSlot
        ? `把「${t.name}」从${SLOT_NAME[fromSlot]}槽移到${SLOT_NAME[toSlot]}槽`
        : `把「${t.name}」装入${SLOT_NAME[toSlot]}槽`,
    );
  };

  const unequip = (techniqueId: string, slot: ActionSlot) => {
    const t = byId.get(techniqueId);
    const slots = { ...build.slots } as Record<ActionSlot, string[]>;
    slots[slot] = slots[slot].filter((x) => x !== techniqueId);
    setSlots(slots, `从${SLOT_NAME[slot]}槽卸下「${t?.name ?? techniqueId}」`);
  };

  const swapSlots = (a: ActionSlot, b: ActionSlot) => {
    if (a === b) return;
    const slots = { ...build.slots } as Record<ActionSlot, string[]>;
    const tmp = slots[a];
    slots[a] = slots[b];
    slots[b] = tmp;
    setSlots(slots, `交换${SLOT_NAME[a]}槽与${SLOT_NAME[b]}槽`);
  };

  const pool = useMemo(() => {
    const q = poolFilter.trim().toLowerCase();
    return techniques.filter((t) => {
      if (poolSchool !== 'all' && !t.schools.includes(poolSchool as Technique['school'])) return false;
      if (!q) return true;
      return (
        t.name.toLowerCase().includes(q) ||
        t.id.toLowerCase().includes(q) ||
        t.tags.some((x) => x.toLowerCase().includes(q))
      );
    });
  }, [techniques, poolFilter, poolSchool]);

  const equipped = new Set(ACTION_SLOTS.flatMap((s) => build.slots[s] ?? []));

  return (
    <div>
      <Callout kind="info">
        拖拽剑诀到动作槽即可装配。拖到已有剑诀的槽位会<strong>组合</strong>（同槽多位）；
        从一个槽拖到另一个槽是<strong>跨槽移动</strong>；点剑诀上的 ✕ 是<strong>卸下</strong>。
        绝技槽在当前游戏中尚未实现为可装配槽位。
      </Callout>

      <div className="slot-grid">
        {ACTION_SLOTS.map((slot) => {
          const base = SLOT_BASELINE.find((s) => s.slot === slot);
          const list = (build.slots[slot] ?? []).map((id) => byId.get(id)).filter((t): t is Technique => !!t);
          const unknown = (build.slots[slot] ?? []).filter((id) => !byId.has(id));
          return (
            <div
              key={slot}
              className={`slot-card${base && !base.implemented ? ' unimplemented' : ''}${overSlot === slot ? ' drag-over' : ''}`}
              onDragOver={(e) => {
                e.preventDefault();
                setOverSlot(slot);
              }}
              onDragLeave={() => setOverSlot((s) => (s === slot ? null : s))}
              onDrop={(e) => {
                e.preventDefault();
                setOverSlot(null);
                if (drag) {
                  equip(drag.techniqueId, slot, drag.fromSlot);
                  setDrag(null);
                }
              }}
            >
              <div className="slot-head">
                <span>{SLOT_NAME[slot]}</span>
                <span className="slot-key">{SLOT_KEY_HINT[slot]}</span>
              </div>
              {base && !base.implemented && <span className="tag future">未实现为槽位</span>}
              {base?.implemented && (
                <span className="dim" style={{ fontSize: 11 }}>
                  冷却 {base.cooldown} 秒 · 最多叠 {base.maxSchools} 派
                </span>
              )}

              {list.length === 0 && unknown.length === 0 && <div className="dim" style={{ fontSize: 11 }}>空</div>}

              {list.map((t, i) => (
                <div
                  key={t.id}
                  className={`chip ${t.school === 'returnEdge' ? 're' : t.school === 'thunder' ? 'th' : 'la'}`}
                  draggable
                  onDragStart={() => setDrag({ techniqueId: t.id, fromSlot: slot })}
                  onDragEnd={() => {
                    setDrag(null);
                    setOverSlot(null);
                  }}
                  title={`${t.name}（${t.id}）\n拖到其他槽位可跨槽移动`}
                >
                  <span className="ellipsis grow">
                    {i === 0 && <span className="dim">主 </span>}
                    {t.name}
                  </span>
                  <span className="x" onClick={() => unequip(t.id, slot)} title="卸下">
                    ✕
                  </span>
                </div>
              ))}

              {unknown.map((id) => (
                <div className="chip" key={id} style={{ borderLeft: '3px solid var(--err)' }}>
                  <span className="ellipsis grow">{id}（不存在）</span>
                  <span className="x" onClick={() => unequip(id, slot)}>
                    ✕
                  </span>
                </div>
              ))}

              {list.length > 1 && (
                <div className="dim" style={{ fontSize: 11 }}>
                  组合：{list.map((t) => SCHOOL_NAME[t.school]).join(' · ')}
                </div>
              )}
            </div>
          );
        })}
      </div>

      <div className="row wrap" style={{ margin: '12px 0 8px' }}>
        <span className="muted">交换槽位：</span>
        {ACTION_SLOTS.slice(0, 4).map((a, i) =>
          ACTION_SLOTS.slice(i + 1, 4).map((b) => (
            <button key={`${a}-${b}`} className="small" onClick={() => swapSlots(a, b)}>
              {SLOT_NAME[a]} ⇄ {SLOT_NAME[b]}
            </button>
          )),
        )}
        <span className="grow" />
        <button
          className="small danger"
          onClick={() =>
            setSlots({ light: [], heavy: [], dash: [], flying: [], ult: [] }, '清空全部槽位')
          }
        >
          清空全部
        </button>
      </div>

      <Panel
        title={`剑诀库（${pool.length} / ${techniques.length}）`}
        actions={
          <div className="row">
            <input
              type="search"
              placeholder="搜索名称 / ID / 标签"
              value={poolFilter}
              onChange={(e) => setPoolFilter(e.target.value)}
              style={{ width: 170 }}
            />
            <select value={poolSchool} onChange={(e) => setPoolSchool(e.target.value)} style={{ width: 90 }}>
              <option value="all">全部门派</option>
              <option value="returnEdge">回锋</option>
              <option value="thunder">鸣雷</option>
              <option value="lantern">燃灯</option>
            </select>
          </div>
        }
      >
        {pool.length === 0 ? (
          <Empty>没有匹配的剑诀。</Empty>
        ) : (
          <div style={{ maxHeight: 280, overflowY: 'auto' }}>
            <table className="data">
              <thead>
                <tr>
                  <th>名称</th>
                  <th style={{ width: 110 }}>门派</th>
                  <th style={{ width: 130 }}>适用槽位</th>
                  <th style={{ width: 70 }}>状态</th>
                </tr>
              </thead>
              <tbody>
                {pool.map((t) => (
                  <tr
                    key={t.id}
                    draggable
                    onDragStart={() => setDrag({ techniqueId: t.id, fromSlot: null })}
                    onDragEnd={() => {
                      setDrag(null);
                      setOverSlot(null);
                    }}
                    style={{ cursor: 'grab', opacity: equipped.has(t.id) ? 0.5 : 1 }}
                    title="拖到上方动作槽装配"
                  >
                    <td>
                      {t.name}
                      {equipped.has(t.id) && <span className="dim"> · 已装配</span>}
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
                      <span className="tag-list">
                        {t.slots.map((s) => (
                          <Tag key={s}>{SLOT_NAME[s]}</Tag>
                        ))}
                      </span>
                    </td>
                    <td>
                      <span className={`tag ${t.status === 'candidate' ? 'cand' : t.status === 'implemented' ? 'impl' : 'future'}`}>
                        {t.status === 'candidate' ? '候选' : t.status === 'implemented' ? '已实现' : '未来'}
                      </span>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Panel>
    </div>
  );
}
