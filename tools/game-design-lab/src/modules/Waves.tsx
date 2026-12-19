import React, { useEffect, useMemo, useRef, useState } from 'react';
import type { WaveSegment, WaveTimeline } from '../types/domain';
import { DIRECTION_NAME, PHASE_NAME } from '../types/domain';
import { HORDE_BASELINE } from '../data/gameBaseline';
import { useLab } from '../store/useLab';
import { simulateBacklog, DEFAULT_BACKLOG_PARAMS } from '../lib/models';
import { formatClock, uid } from '../lib/util';
import {
  Callout,
  ConfirmDialog,
  Empty,
  Panel,
  SearchBox,
  StatusTag,
  Tag,
  downloadText,
} from '../components/ui';
import { AXIS_LABEL, AXIS_LINE, CHART_BASE, EChart, SPLIT_LINE } from '../components/EChart';

const PHASES = Object.keys(PHASE_NAME) as WaveSegment['phase'][];
const DIRECTIONS = Object.keys(DIRECTION_NAME) as WaveSegment['direction'][];

const PHASE_COLOR: Record<WaveSegment['phase'], string> = {
  establish: '#566375',
  growth: '#6fbf8b',
  ramp: '#d9a441',
  breakthrough: '#b89cff',
  peak: '#e06c6c',
  breather: '#7fb4d9',
  ramp2: '#f0a04b',
  boss: '#e06c6c',
  settle: '#6fbf8b',
};

function emptyTimeline(): WaveTimeline {
  return {
    id: uid('wave'),
    name: '新时间轴',
    status: 'candidate',
    duration: 360,
    aliveBudget: 60,
    segments: [],
    events: [],
    summary: '',
    notes: '',
  };
}

type DragMode = 'move' | 'start' | 'end';

export function WavesModule({ focusId }: { focusId?: string } = {}) {
  const config = useLab((s) => s.config);
  const upsertTimeline = useLab((s) => s.upsertTimeline);
  const deleteTimeline = useLab((s) => s.deleteTimeline);
  const duplicateTimeline = useLab((s) => s.duplicateTimeline);

  const [selectedId, setSelectedId] = useState<string | null>(focusId ?? config.timelines[0]?.id ?? null);
  const [selectedSegId, setSelectedSegId] = useState<string | null>(null);
  const [query, setQuery] = useState('');
  const [confirmDelete, setConfirmDelete] = useState<string | null>(null);
  const [killRate, setKillRate] = useState(DEFAULT_BACKLOG_PARAMS.killRate);
  const [growth, setGrowth] = useState(DEFAULT_BACKLOG_PARAMS.killRateGrowth);
  const [jitter, setJitter] = useState(DEFAULT_BACKLOG_PARAMS.killRateJitter);
  const [enforceBudget, setEnforceBudget] = useState(true);

  /** 预览游标（秒）。播放时自动推进。 */
  const [playhead, setPlayhead] = useState(0);
  const [playing, setPlaying] = useState(false);

  const trackRef = useRef<HTMLDivElement>(null);
  const dragRef = useRef<{
    segId: string;
    mode: DragMode;
    startX: number;
    origStart: number;
    origEnd: number;
  } | null>(null);

  const selected = useMemo(
    () => config.timelines.find((t) => t.id === selectedId) ?? null,
    [config.timelines, selectedId],
  );

  const filtered = useMemo(() => {
    const q = query.trim().toLowerCase();
    return config.timelines.filter((t) => !q || t.name.toLowerCase().includes(q) || t.id.toLowerCase().includes(q));
  }, [config.timelines, query]);

  const selectedSeg = selected?.segments.find((s) => s.id === selectedSegId) ?? null;

  /** 播放预览：到结尾自动停。 */
  useEffect(() => {
    if (!playing || !selected) return;
    const total = selected.duration;
    const timer = window.setInterval(() => {
      setPlayhead((t) => {
        if (t >= total) {
          setPlaying(false);
          return total;
        }
        return Math.min(total, t + total / 120);
      });
    }, 50);
    return () => window.clearInterval(timer);
  }, [playing, selected]);

  const enemyById = useMemo(() => new Map(config.enemies.map((e) => [e.id, e])), [config.enemies]);

  const backlog = useMemo(
    () =>
      selected
        ? simulateBacklog(selected, {
            killRate,
            killRateGrowth: growth,
            killRateJitter: jitter,
            aliveBudget: selected.aliveBudget,
            enforceBudget,
          })
        : null,
    [selected, killRate, growth, jitter, enforceBudget],
  );

  /** 游标所在时刻的现场快照：这一刻谁在刷、场上多少只、压力多大。 */
  const snapshot = useMemo(() => {
    if (!selected || !backlog || backlog.points.length === 0) return null;
    const t = Math.max(0, Math.min(selected.duration, playhead));
    const point = backlog.points.reduce((best, p) =>
      Math.abs(p.time - t) < Math.abs(best.time - t) ? p : best,
    );
    const active = selected.segments.filter((s) => t >= s.startTime && t < s.endTime);
    const events = selected.events.filter((e) => Math.abs(e.time - t) < Math.max(2, selected.duration / 100));
    return { t, point, active, events };
  }, [selected, backlog, playhead]);

  const update = (patch: Partial<WaveTimeline>) => {
    if (!selected) return;
    upsertTimeline({ ...selected, ...patch });
  };

  const updateSeg = (id: string, patch: Partial<WaveSegment>) => {
    if (!selected) return;
    upsertTimeline({
      ...selected,
      segments: selected.segments.map((s) => (s.id === id ? { ...s, ...patch } : s)),
    });
  };

  const addSegment = () => {
    if (!selected) return;
    const seg: WaveSegment = {
      id: uid('seg'),
      label: '新片段',
      startTime: 0,
      endTime: Math.min(60, selected.duration),
      enemyId: config.enemies[0]?.id ?? '',
      packSize: 5,
      interval: 2.35,
      direction: 'ring',
      spawnDistance: 700,
      aliveCap: selected.aliveBudget,
      pressure: 0.5,
      phase: 'establish',
      notes: '',
    };
    upsertTimeline({ ...selected, segments: [...selected.segments, seg] }, '添加刷怪片段');
    setSelectedSegId(seg.id);
  };

  const copySegment = (id: string) => {
    if (!selected) return;
    const src = selected.segments.find((s) => s.id === id);
    if (!src) return;
    const len = src.endTime - src.startTime;
    const start = Math.min(src.endTime, selected.duration - len);
    const copy: WaveSegment = {
      ...src,
      id: uid('seg'),
      label: `${src.label}（副本）`,
      startTime: Math.max(0, start),
      endTime: Math.max(0, start) + len,
    };
    upsertTimeline({ ...selected, segments: [...selected.segments, copy] }, `复制片段「${src.label}」`);
    setSelectedSegId(copy.id);
  };

  const removeSegment = (id: string) => {
    if (!selected) return;
    upsertTimeline({ ...selected, segments: selected.segments.filter((s) => s.id !== id) }, '删除片段');
    if (selectedSegId === id) setSelectedSegId(null);
  };

  /* ───── 拖拽 ───── */
  const beginDrag = (e: React.MouseEvent, seg: WaveSegment, mode: DragMode) => {
    e.preventDefault();
    e.stopPropagation();
    dragRef.current = {
      segId: seg.id,
      mode,
      startX: e.clientX,
      origStart: seg.startTime,
      origEnd: seg.endTime,
    };
    const onMove = (ev: MouseEvent) => {
      const d = dragRef.current;
      if (!d || !selected || !trackRef.current) return;
      const width = trackRef.current.getBoundingClientRect().width;
      const dt = ((ev.clientX - d.startX) / width) * selected.duration;
      if (d.mode === 'move') {
        const len = d.origEnd - d.origStart;
        const start = Math.max(0, Math.min(selected.duration - len, d.origStart + dt));
        updateSeg(d.segId, { startTime: Math.round(start), endTime: Math.round(start + len) });
      } else if (d.mode === 'start') {
        const start = Math.max(0, Math.min(d.origEnd - 1, d.origStart + dt));
        updateSeg(d.segId, { startTime: Math.round(start) });
      } else {
        const end = Math.min(selected.duration, Math.max(d.origStart + 1, d.origEnd + dt));
        updateSeg(d.segId, { endTime: Math.round(end) });
      }
    };
    const onUp = () => {
      dragRef.current = null;
      window.removeEventListener('mousemove', onMove);
      window.removeEventListener('mouseup', onUp);
    };
    window.addEventListener('mousemove', onMove);
    window.addEventListener('mouseup', onUp);
  };

  /* ───── 统计 ───── */
  const perMinute = useMemo(() => {
    if (!selected) return [];
    const minutes = Math.ceil(selected.duration / 60);
    const out: { minute: number; entered: number; byEnemy: Record<string, number> }[] = [];
    for (let m = 0; m < minutes; m++) {
      const byEnemy: Record<string, number> = {};
      let entered = 0;
      for (const seg of selected.segments) {
        const from = Math.max(seg.startTime, m * 60);
        const to = Math.min(seg.endTime, (m + 1) * 60);
        if (to <= from) continue;
        const n = ((to - from) / seg.interval) * seg.packSize;
        entered += n;
        byEnemy[seg.enemyId] = (byEnemy[seg.enemyId] ?? 0) + n;
      }
      out.push({ minute: m, entered, byEnemy });
    }
    return out;
  }, [selected]);

  const composition = useMemo(() => {
    if (!selected) return [];
    const map = new Map<string, number>();
    let total = 0;
    for (const seg of selected.segments) {
      const n = ((seg.endTime - seg.startTime) / seg.interval) * seg.packSize;
      map.set(seg.enemyId, (map.get(seg.enemyId) ?? 0) + n);
      total += n;
    }
    return Array.from(map.entries())
      .map(([id, n]) => ({ id, name: enemyById.get(id)?.name ?? id, count: n, share: total > 0 ? n / total : 0 }))
      .sort((a, b) => b.count - a.count);
  }, [selected, enemyById]);

  const killDemand = useMemo(() => {
    if (!selected) return 0;
    let total = 0;
    for (const seg of selected.segments) {
      const enemy = enemyById.get(seg.enemyId);
      const hp = enemy?.hp ?? 50;
      const n = ((seg.endTime - seg.startTime) / seg.interval) * seg.packSize;
      total += n * hp;
    }
    return total;
  }, [selected, enemyById]);

  const timelineChart = useMemo(() => {
    if (!selected || !backlog) return null;
    const times = backlog.points.map((p) => p.time);
    return {
      ...CHART_BASE,
      grid: { left: 52, right: 52, top: 34, bottom: 34 },
      tooltip: { ...CHART_BASE.tooltip, trigger: 'axis' as const },
      legend: { ...CHART_BASE.legend, data: ['存活数', '入场速率', '击杀速率'] },
      xAxis: {
        type: 'category' as const,
        data: times.map((t) => formatClock(t)),
        axisLine: AXIS_LINE,
        axisLabel: { ...AXIS_LABEL, interval: Math.max(1, Math.floor(times.length / 12)) },
      },
      yAxis: [
        { type: 'value' as const, name: '数量', axisLine: AXIS_LINE, axisLabel: AXIS_LABEL, splitLine: SPLIT_LINE },
        { type: 'value' as const, name: '每秒', axisLine: AXIS_LINE, axisLabel: AXIS_LABEL, splitLine: { show: false } },
      ],
      series: [
        {
          name: '存活数',
          type: 'line' as const,
          data: backlog.points.map((p) => Number(p.alive.toFixed(1))),
          areaStyle: { color: 'rgba(127,180,217,0.15)' },
          lineStyle: { color: '#7fb4d9', width: 1.5 },
          itemStyle: { color: '#7fb4d9' },
          symbol: 'none' as const,
        },
        {
          name: '入场速率',
          type: 'line' as const,
          yAxisIndex: 1,
          data: backlog.points.map((p) => Number(p.arrivalRate.toFixed(2))),
          lineStyle: { color: '#f0a04b', width: 1.2, type: 'dashed' as const },
          itemStyle: { color: '#f0a04b' },
          symbol: 'none' as const,
        },
        {
          name: '击杀速率',
          type: 'line' as const,
          yAxisIndex: 1,
          data: backlog.points.map((p) => Number(p.killRate.toFixed(2))),
          lineStyle: { color: '#6fbf8b', width: 1.2, type: 'dashed' as const },
          itemStyle: { color: '#6fbf8b' },
          symbol: 'none' as const,
        },
      ],
    };
  }, [selected, backlog]);

  const perMinuteChart = useMemo(() => {
    if (perMinute.length === 0) return null;
    return {
      ...CHART_BASE,
      grid: { left: 52, right: 18, top: 26, bottom: 30 },
      tooltip: { ...CHART_BASE.tooltip, trigger: 'axis' as const },
      xAxis: {
        type: 'category' as const,
        data: perMinute.map((p) => `第${p.minute + 1}分`),
        axisLine: AXIS_LINE,
        axisLabel: AXIS_LABEL,
      },
      yAxis: { type: 'value' as const, name: '入场数', axisLine: AXIS_LINE, axisLabel: AXIS_LABEL, splitLine: SPLIT_LINE },
      series: [
        {
          type: 'bar' as const,
          barWidth: 18,
          data: perMinute.map((p) => Number(p.entered.toFixed(1))),
          itemStyle: { color: '#7fd6cf', borderRadius: [3, 3, 0, 0] },
        },
      ],
    };
  }, [perMinute]);

  return (
    <div>
      <div className="page-head">
        <div>
          <h1>怪潮时间轴编辑器</h1>
          <p className="desc">
            候选时间轴，<strong>不是</strong>当前游戏的怪潮。当前游戏使用固定正弦波的怪潮导演（见「已实现基线」）。
            时间长度仅作为候选实验条件，不修改产品宪章。
          </p>
        </div>
        <div className="actions">
          <button
            className="primary"
            onClick={() => {
              const t = emptyTimeline();
              upsertTimeline(t, `新建时间轴「${t.name}」`);
              setSelectedId(t.id);
            }}
          >
            + 新建时间轴
          </button>
        </div>
      </div>

      <div style={{ display: 'grid', gridTemplateColumns: '240px 1fr', gap: 12, alignItems: 'start' }}>
        <Panel title={`时间轴（${filtered.length} / ${config.timelines.length}）`} tight>
          <div style={{ padding: '8px 10px', borderBottom: '1px solid var(--line-1)' }}>
            <SearchBox value={query} onChange={setQuery} placeholder="搜索时间轴" />
          </div>
          {filtered.length === 0 ? (
            <Empty>没有时间轴。</Empty>
          ) : (
            filtered.map((t) => (
              <div
                key={t.id}
                onClick={() => {
                  setSelectedId(t.id);
                  setSelectedSegId(null);
                }}
                style={{
                  padding: '8px 10px',
                  borderBottom: '1px solid var(--line-1)',
                  cursor: 'pointer',
                  background: t.id === selectedId ? 'var(--accent-bg)' : undefined,
                }}
              >
                <div className="row">
                  <span className="grow ellipsis" style={{ fontWeight: t.id === selectedId ? 600 : 400 }}>
                    {t.name}
                  </span>
                  <span className="dim num" style={{ fontSize: 11 }}>
                    {formatClock(t.duration)}
                  </span>
                </div>
                <div className="id">{t.id}</div>
                <div className="row" style={{ marginTop: 4, gap: 3 }} onClick={(e) => e.stopPropagation()}>
                  <span className="dim" style={{ fontSize: 11 }}>{t.segments.length} 片段</span>
                  <span className="grow" />
                  <button className="small ghost" onClick={() => duplicateTimeline(t.id)}>复制</button>
                  <button className="small ghost" onClick={() => setConfirmDelete(t.id)}>删除</button>
                </div>
              </div>
            ))
          )}
        </Panel>

        {/* 时间轴是主要工作区：基本信息通过 CSS order 排到最后，不改动 JSX 结构。 */}
        <div className="wave-main">
          {selected ? (
            <>
              <Panel
                title="基本信息"
                className="wave-basic"
                actions={
                  <div className="row">
                    <StatusTag status={selected.status} />
                    <button className="small" onClick={() => downloadText(`timeline-${selected.id}.json`, JSON.stringify(selected, null, 2))}>
                      导出
                    </button>
                  </div>
                }
              >
                <div className="form-grid">
                  <div className="field">
                    <label>名称</label>
                    <input value={selected.name} onChange={(e) => update({ name: e.target.value })} />
                  </div>
                  <div className="field">
                    <label>总时长（秒）</label>
                    <input
                      type="number"
                      className={selected.duration > 0 ? '' : 'invalid'}
                      value={selected.duration}
                      onChange={(e) => update({ duration: Number(e.target.value) })}
                    />
                    <div className="hint">当前 {formatClock(selected.duration)}</div>
                  </div>
                  <div className="field">
                    <label>同屏活跃敌人预算</label>
                    <input
                      type="number"
                      className={selected.aliveBudget > 0 ? '' : 'invalid'}
                      value={selected.aliveBudget}
                      onChange={(e) => update({ aliveBudget: Number(e.target.value) })}
                    />
                    <div className="hint">
                      参考已实现：高峰 {HORDE_BASELINE.capHigh}、低谷 {HORDE_BASELINE.capLow}、首领战 {HORDE_BASELINE.capBoss}。
                    </div>
                  </div>
                  <div className="field">
                    <label>ID</label>
                    <input value={selected.id} readOnly className="mono" />
                  </div>
                  <div className="field full">
                    <label>设计意图</label>
                    <textarea value={selected.summary} onChange={(e) => update({ summary: e.target.value })} />
                  </div>
                  <div className="field full">
                    <label>备注</label>
                    <textarea value={selected.notes} onChange={(e) => update({ notes: e.target.value })} />
                  </div>
                </div>
              </Panel>

              <Panel
                title={`时间轴（${selected.segments.length} 个片段）`}
                actions={
                  <button className="small primary" onClick={addSegment}>
                    + 添加片段
                  </button>
                }
              >
                <div className="muted" style={{ marginBottom: 8, fontSize: 11 }}>
                  拖拽片段主体可移动；拖左右边缘可缩放。点击片段选中后在下方编辑。
                </div>

                {/* 播放控制与时间游标 */}
                <div className="wave-player">
                  <button
                    className="small"
                    onClick={() => {
                      if (playhead >= selected.duration) setPlayhead(0);
                      setPlaying((v) => !v);
                    }}
                  >
                    {playing ? '暂停' : '播放'}
                  </button>
                  <button
                    className="small ghost"
                    onClick={() => {
                      setPlaying(false);
                      setPlayhead(0);
                    }}
                  >
                    回到开头
                  </button>
                  <input
                    type="range"
                    min={0}
                    max={selected.duration}
                    step={selected.duration / 400}
                    value={playhead}
                    onChange={(e) => {
                      setPlaying(false);
                      setPlayhead(Number(e.target.value));
                    }}
                    className="wave-scrub"
                    aria-label="时间游标"
                  />
                  <span className="wave-clock">
                    {formatClock(playhead)} / {formatClock(selected.duration)}
                  </span>
                </div>

                {/* 游标所在时刻的现场 */}
                {snapshot && (
                  <div className="wave-snapshot">
                    <div className="wave-snap-item wide">
                      <span className="k">正在出现</span>
                      <span className="v">
                        {snapshot.active.length === 0
                          ? '没有敌人'
                          : snapshot.active
                              .map((s) => {
                                const e = enemyById.get(s.enemyId);
                                return `${e?.name ?? s.enemyId} ×${s.packSize}（每 ${s.interval} 秒）`;
                              })
                              .join('、')}
                      </span>
                    </div>
                    <div className="wave-snap-item">
                      <span className="k">预估存活</span>
                      <span className="v">{snapshot.point.alive.toFixed(0)} 只</span>
                    </div>
                    <div className="wave-snap-item">
                      <span className="k">每秒入场</span>
                      <span className="v">{snapshot.point.arrivalRate.toFixed(2)} 只</span>
                    </div>
                    <div className="wave-snap-item">
                      <span className="k">每秒击杀</span>
                      <span className="v">{snapshot.point.killRate.toFixed(2)} 只</span>
                    </div>
                    {snapshot.events.length > 0 && (
                      <div className="wave-snap-item">
                        <span className="k">事件</span>
                        <span className="v">{snapshot.events.map((e) => e.label).join('、')}</span>
                      </div>
                    )}
                  </div>
                )}

                {/* 阶段背景 */}
                <div
                  ref={trackRef}
                  style={{
                    position: 'relative',
                    height: Math.max(120, selected.segments.length * 26 + 40),
                    background: 'var(--bg-0)',
                    border: '1px solid var(--line-1)',
                    borderRadius: 4,
                    userSelect: 'none',
                  }}
                >
                  {/* 时间游标 */}
                  <div
                    className="wave-playhead"
                    style={{ left: `${(playhead / selected.duration) * 100}%` }}
                    aria-hidden
                  />
                  {/* 时间刻度 */}
                  {Array.from({ length: Math.ceil(selected.duration / 60) + 1 }).map((_, i) => {
                    const t = i * 60;
                    if (t > selected.duration) return null;
                    return (
                      <div
                        key={i}
                        style={{
                          position: 'absolute',
                          left: `${(t / selected.duration) * 100}%`,
                          top: 0,
                          bottom: 0,
                          borderLeft: '1px dashed var(--line-1)',
                          paddingLeft: 3,
                          fontSize: 10,
                          color: 'var(--text-4)',
                        }}
                      >
                        {formatClock(t)}
                      </div>
                    );
                  })}

                  {selected.segments.map((seg, i) => {
                    const left = (seg.startTime / selected.duration) * 100;
                    const width = ((seg.endTime - seg.startTime) / selected.duration) * 100;
                    const enemy = enemyById.get(seg.enemyId);
                    return (
                      <div
                        key={seg.id}
                        onMouseDown={(e) => beginDrag(e, seg, 'move')}
                        onClick={() => setSelectedSegId(seg.id)}
                        style={{
                          position: 'absolute',
                          left: `${left}%`,
                          width: `${Math.max(0.5, width)}%`,
                          top: 22 + i * 26,
                          height: 20,
                          background: PHASE_COLOR[seg.phase],
                          opacity: seg.id === selectedSegId ? 1 : 0.72,
                          borderRadius: 3,
                          border: seg.id === selectedSegId ? '1px solid #fff' : '1px solid rgba(0,0,0,0.3)',
                          cursor: 'move',
                          display: 'flex',
                          alignItems: 'center',
                          padding: '0 6px',
                          fontSize: 10,
                          color: '#0d1117',
                          overflow: 'hidden',
                          whiteSpace: 'nowrap',
                        }}
                        title={`${seg.label}\n${enemy?.name ?? seg.enemyId} × ${seg.packSize} / ${seg.interval}s\n${formatClock(seg.startTime)} ~ ${formatClock(seg.endTime)}\n阶段：${PHASE_NAME[seg.phase]}`}
                      >
                        <span
                          onMouseDown={(e) => beginDrag(e, seg, 'start')}
                          style={{ position: 'absolute', left: 0, top: 0, bottom: 0, width: 5, cursor: 'ew-resize' }}
                        />
                        {seg.label} · {enemy?.name ?? seg.enemyId}
                        <span
                          onMouseDown={(e) => beginDrag(e, seg, 'end')}
                          style={{ position: 'absolute', right: 0, top: 0, bottom: 0, width: 5, cursor: 'ew-resize' }}
                        />
                      </div>
                    );
                  })}

                  {/* 事件标记 */}
                  {selected.events.map((ev) => (
                    <div
                      key={ev.id}
                      style={{
                        position: 'absolute',
                        left: `${(ev.time / selected.duration) * 100}%`,
                        bottom: 2,
                        width: 2,
                        height: 16,
                        background: ev.kind === 'boss' ? '#e06c6c' : ev.kind === 'elite' ? '#d9a441' : '#7fb4d9',
                      }}
                      title={`${ev.label} @ ${formatClock(ev.time)}`}
                    />
                  ))}
                </div>

                <div className="row wrap" style={{ marginTop: 8, gap: 10 }}>
                  {PHASES.map((p) => (
                    <span key={p} className="row" style={{ gap: 4 }}>
                      <span style={{ width: 10, height: 10, background: PHASE_COLOR[p], borderRadius: 2, display: 'inline-block' }} />
                      <span className="dim" style={{ fontSize: 11 }}>{PHASE_NAME[p]}</span>
                    </span>
                  ))}
                </div>
              </Panel>

              {selectedSeg && (
                <Panel
                  title={`片段：${selectedSeg.label}`}
                  actions={
                    <div className="row">
                      <button className="small" onClick={() => copySegment(selectedSeg.id)}>复制</button>
                      <button className="small danger" onClick={() => removeSegment(selectedSeg.id)}>删除</button>
                    </div>
                  }
                >
                  <div className="form-grid">
                    <div className="field">
                      <label>标签</label>
                      <input value={selectedSeg.label} onChange={(e) => updateSeg(selectedSeg.id, { label: e.target.value })} />
                    </div>
                    <div className="field">
                      <label>敌人</label>
                      <select value={selectedSeg.enemyId} onChange={(e) => updateSeg(selectedSeg.id, { enemyId: e.target.value })}>
                        {config.enemies.map((en) => (
                          <option key={en.id} value={en.id}>
                            {en.name}（{en.id}）
                          </option>
                        ))}
                      </select>
                    </div>
                    <div className="field">
                      <label>开始时间（秒）</label>
                      <input type="number" value={selectedSeg.startTime} onChange={(e) => updateSeg(selectedSeg.id, { startTime: Number(e.target.value) })} />
                    </div>
                    <div className="field">
                      <label>结束时间（秒）</label>
                      <input type="number" value={selectedSeg.endTime} onChange={(e) => updateSeg(selectedSeg.id, { endTime: Number(e.target.value) })} />
                    </div>
                    <div className="field">
                      <label>刷怪数量</label>
                      <input type="number" className={selectedSeg.packSize > 0 ? '' : 'invalid'} value={selectedSeg.packSize} onChange={(e) => updateSeg(selectedSeg.id, { packSize: Number(e.target.value) })} />
                    </div>
                    <div className="field">
                      <label>刷怪间隔（秒）</label>
                      <input type="number" step="0.05" className={selectedSeg.interval > 0 ? '' : 'invalid'} value={selectedSeg.interval} onChange={(e) => updateSeg(selectedSeg.id, { interval: Number(e.target.value) })} />
                    </div>
                    <div className="field">
                      <label>出生方向</label>
                      <select value={selectedSeg.direction} onChange={(e) => updateSeg(selectedSeg.id, { direction: e.target.value as WaveSegment['direction'] })}>
                        {DIRECTIONS.map((d) => (
                          <option key={d} value={d}>
                            {DIRECTION_NAME[d]}
                          </option>
                        ))}
                      </select>
                    </div>
                    <div className="field">
                      <label>出生距离（像素）</label>
                      <input type="number" value={selectedSeg.spawnDistance} onChange={(e) => updateSeg(selectedSeg.id, { spawnDistance: Number(e.target.value) })} />
                      <div className="hint">参考已实现：{HORDE_BASELINE.spawnMinDist}~{HORDE_BASELINE.spawnMaxDist}。</div>
                    </div>
                    <div className="field">
                      <label>同屏存活上限</label>
                      <input type="number" className={selectedSeg.aliveCap > 0 ? '' : 'invalid'} value={selectedSeg.aliveCap} onChange={(e) => updateSeg(selectedSeg.id, { aliveCap: Number(e.target.value) })} />
                    </div>
                    <div className="field">
                      <label>压力权重 0~1</label>
                      <input type="number" step="0.05" min={0} max={1} value={selectedSeg.pressure} onChange={(e) => updateSeg(selectedSeg.id, { pressure: Number(e.target.value) })} />
                    </div>
                    <div className="field full">
                      <label>阶段</label>
                      <div className="row wrap">
                        {PHASES.map((p) => (
                          <button
                            key={p}
                            className={`small${selectedSeg.phase === p ? ' active' : ''}`}
                            onClick={() => updateSeg(selectedSeg.id, { phase: p })}
                          >
                            {PHASE_NAME[p]}
                          </button>
                        ))}
                      </div>
                    </div>
                    <div className="field full">
                      <label>备注</label>
                      <textarea value={selectedSeg.notes} onChange={(e) => updateSeg(selectedSeg.id, { notes: e.target.value })} />
                    </div>
                  </div>
                </Panel>
              )}

              <Panel
                title={`特殊事件（${selected.events.length}）`}
                actions={
                  <button
                    className="small primary"
                    onClick={() =>
                      update({
                        events: [
                          ...selected.events,
                          { id: uid('ev'), time: 0, kind: 'elite', label: '新事件', notes: '' },
                        ],
                      })
                    }
                  >
                    + 添加事件
                  </button>
                }
                tight
              >
                {selected.events.length === 0 ? (
                  <Empty>没有特殊事件。</Empty>
                ) : (
                  <table className="data">
                    <thead>
                      <tr>
                        <th style={{ width: 110 }}>时间</th>
                        <th style={{ width: 90 }}>类型</th>
                        <th>标签</th>
                        <th style={{ width: 160 }}>关联敌人</th>
                        <th>备注</th>
                        <th style={{ width: 60 }}>操作</th>
                      </tr>
                    </thead>
                    <tbody>
                      {selected.events.map((ev) => (
                        <tr key={ev.id}>
                          <td>
                            <input
                              type="number"
                              value={ev.time}
                              onChange={(e) =>
                                update({ events: selected.events.map((x) => (x.id === ev.id ? { ...x, time: Number(e.target.value) } : x)) })
                              }
                            />
                          </td>
                          <td>
                            <select
                              value={ev.kind}
                              onChange={(e) =>
                                update({ events: selected.events.map((x) => (x.id === ev.id ? { ...x, kind: e.target.value as typeof ev.kind } : x)) })
                              }
                            >
                              <option value="elite">精英</option>
                              <option value="boss">首领</option>
                              <option value="breather">喘息</option>
                              <option value="drop">掉落</option>
                              <option value="shrine">奇遇</option>
                              <option value="note">备注</option>
                            </select>
                          </td>
                          <td>
                            <input
                              value={ev.label}
                              onChange={(e) =>
                                update({ events: selected.events.map((x) => (x.id === ev.id ? { ...x, label: e.target.value } : x)) })
                              }
                            />
                          </td>
                          <td>
                            <select
                              value={ev.enemyId ?? ''}
                              onChange={(e) =>
                                update({
                                  events: selected.events.map((x) => (x.id === ev.id ? { ...x, enemyId: e.target.value || undefined } : x)),
                                })
                              }
                            >
                              <option value="">无</option>
                              {config.enemies.map((en) => (
                                <option key={en.id} value={en.id}>
                                  {en.name}
                                </option>
                              ))}
                            </select>
                          </td>
                          <td>
                            <input
                              value={ev.notes}
                              onChange={(e) =>
                                update({ events: selected.events.map((x) => (x.id === ev.id ? { ...x, notes: e.target.value } : x)) })
                              }
                            />
                          </td>
                          <td>
                            <button
                              className="small ghost"
                              onClick={() => update({ events: selected.events.filter((x) => x.id !== ev.id) })}
                            >
                              删除
                            </button>
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                )}
              </Panel>

              <div className="section-title">怪潮分析</div>

              <Panel title="积压模型参数">
                <div className="form-grid">
                  <div className="field">
                    <label>玩家清怪能力（每秒击杀）</label>
                    <input type="number" step="0.5" value={killRate} onChange={(e) => setKillRate(Number(e.target.value))} />
                  </div>
                  <div className="field">
                    <label>能力成长（每秒增量）</label>
                    <input type="number" step="0.005" value={growth} onChange={(e) => setGrowth(Number(e.target.value))} />
                  </div>
                  <div className="field">
                    <label>能力波动 0~1</label>
                    <input type="number" step="0.05" min={0} max={1} value={jitter} onChange={(e) => setJitter(Number(e.target.value))} />
                  </div>
                  <div className="field">
                    <label>容量约束</label>
                    <label className="row" style={{ margin: 0 }}>
                      <input type="checkbox" checked={enforceBudget} onChange={(e) => setEnforceBudget(e.target.checked)} />
                      <span style={{ color: 'var(--text-1)' }}>超预算的入场被阻塞</span>
                    </label>
                    <div className="hint">关闭后可以观察失控积压。</div>
                  </div>
                </div>
              </Panel>

              {backlog && (
                <>
                  <div className="stat-row" style={{ marginBottom: 12 }}>
                    <div className="stat">
                      <div className="k">存活峰值</div>
                      <div className="v">{backlog.peakAlive.toFixed(1)}</div>
                      <div className="n">@ {formatClock(backlog.peakTime)}</div>
                    </div>
                    <div className="stat">
                      <div className="k">高压累计</div>
                      <div className="v">{backlog.highPressureSeconds.toFixed(0)}s</div>
                      <div className="n">存活 ≥ 预算 80%</div>
                    </div>
                    <div className="stat">
                      <div className="k">被阻塞入场</div>
                      <div className="v">{backlog.totalBlocked.toFixed(0)}</div>
                      <div className="n">总入场 {backlog.totalEntered.toFixed(0)}</div>
                    </div>
                    <div className="stat">
                      <div className="k">估计击杀需求</div>
                      <div className="v">{(killDemand / 1000).toFixed(1)}k</div>
                      <div className="n">总生命值</div>
                    </div>
                    <div className="stat">
                      <div className="k">稳态</div>
                      <div className="v" style={{ fontSize: 15 }}>
                        {backlog.stability === 'diverging' ? '发散' : backlog.stability === 'converging' ? '收敛' : '稳定'}
                      </div>
                      <div className="n">后段入场 vs 击杀</div>
                    </div>
                    <div className="stat">
                      <div className="k">积压风险</div>
                      <div className="v" style={{ fontSize: 15 }}>
                        <span className={`tag ${backlog.riskLevel === 'high' ? 'err' : backlog.riskLevel === 'medium' ? 'warn' : 'ok'}`}>
                          {backlog.riskLevel === 'high' ? '高' : backlog.riskLevel === 'medium' ? '中' : '低'}
                        </span>
                      </div>
                      <div className="n">模型估算</div>
                    </div>
                  </div>

                  {backlog.warnings.map((w, i) => (
                    <Callout kind="warn" key={i}>{w}</Callout>
                  ))}

                  {timelineChart && (
                    <Panel title="存活 / 入场 / 击杀曲线">
                      <EChart option={timelineChart} height={280} />
                      <div className="muted" style={{ fontSize: 11 }}>
                        这是<strong>模型估算</strong>，不是实机测量。计算方式与假设见「数值模型」模块。
                      </div>
                    </Panel>
                  )}

                  {perMinuteChart && (
                    <Panel title="每分钟入场敌人数">
                      <EChart option={perMinuteChart} height={220} />
                    </Panel>
                  )}

                  <Panel title="敌人组成比例">
                    {composition.length === 0 ? (
                      <Empty>没有片段。</Empty>
                    ) : (
                      <table className="data">
                        <thead>
                          <tr>
                            <th>敌人</th>
                            <th className="num">预计入场</th>
                            <th className="num">占比</th>
                            <th style={{ width: 200 }}>比例</th>
                          </tr>
                        </thead>
                        <tbody>
                          {composition.map((c) => (
                            <tr key={c.id}>
                              <td>{c.name}</td>
                              <td className="num">{c.count.toFixed(0)}</td>
                              <td className="num">{(c.share * 100).toFixed(1)}%</td>
                              <td>
                                <div className="bar-track">
                                  <div className="bar-fill" style={{ width: `${c.share * 100}%` }} />
                                </div>
                              </td>
                            </tr>
                          ))}
                        </tbody>
                      </table>
                    )}
                  </Panel>

                  <Panel title="模型的假设与限制">
                    <ul style={{ margin: 0, paddingLeft: 18, color: 'var(--text-2)', fontSize: 12 }}>
                      {backlog.assumptions.map((a, i) => (
                        <li key={i} style={{ marginBottom: 3 }}>{a}</li>
                      ))}
                    </ul>
                  </Panel>
                </>
              )}

              <Panel title="精英与首领分布">
                {selected.events.filter((e) => e.kind === 'elite' || e.kind === 'boss').length === 0 ? (
                  <Empty>没有标记精英或首领事件。</Empty>
                ) : (
                  <div className="tag-list">
                    {selected.events
                      .filter((e) => e.kind === 'elite' || e.kind === 'boss')
                      .sort((a, b) => a.time - b.time)
                      .map((e) => (
                        <Tag key={e.id} kind={e.kind === 'boss' ? 'err' : 'warn'}>
                          {formatClock(e.time)} {e.label}
                        </Tag>
                      ))}
                  </div>
                )}
              </Panel>
            </>
          ) : (
            <Empty>选择或新建一条时间轴。</Empty>
          )}
        </div>
      </div>

      {confirmDelete && (
        <ConfirmDialog
          title="删除时间轴"
          message={`确定删除时间轴「${config.timelines.find((t) => t.id === confirmDelete)?.name}」？可以用撤销恢复。`}
          confirmLabel="删除"
          onConfirm={() => {
            deleteTimeline(confirmDelete);
            if (selectedId === confirmDelete) setSelectedId(null);
            setConfirmDelete(null);
          }}
          onCancel={() => setConfirmDelete(null)}
        />
      )}
    </div>
  );
}
