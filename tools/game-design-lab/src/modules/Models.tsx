import React, { useMemo, useState } from 'react';
import type { GrowthSnapshot } from '../lib/models';
import {
  DEFAULT_BACKLOG_PARAMS,
  DEFAULT_MONTE_CARLO_PARAMS,
  DEFAULT_PACING_PARAMS,
  analyzeGrowth,
  analyzeMonteCarlo,
  analyzePacing,
  simulateBacklog,
} from '../lib/models';
import { useLab } from '../store/useLab';
import { formatClock } from '../lib/util';
import { Callout, Empty, Field, Panel, Stat, StatRow, Tag } from '../components/ui';
import { AXIS_LABEL, AXIS_LINE, CHART_BASE, EChart, SERIES_COLORS, SPLIT_LINE } from '../components/EChart';
import { ModelFrame, TEACHING } from './models/ModelFrame';

type Tab = 'backlog' | 'growth' | 'pacing' | 'montecarlo';

const DEFAULT_BEFORE: GrowthSnapshot = {
  label: '升级前',
  hitsToKill: 2,
  targetsPerAttack: 3,
  clearTime: 5.1,
  range: 154,
  attackRate: 4.04,
  visualChange: 0,
};

const DEFAULT_AFTER: GrowthSnapshot = {
  label: '升级后',
  hitsToKill: 1,
  targetsPerAttack: 5,
  clearTime: 4.2,
  range: 172,
  attackRate: 4.04,
  visualChange: 2,
};

export function ModelsModule() {
  const [tab, setTab] = useState<Tab>('backlog');

  return (
    <div>
      <div className="page-head">
        <div>
          <h1>数值模型</h1>
          <p className="desc">
            用可以拖动的例子理解积压、成长和节奏。每套模型先说清楚它解决什么问题，再给参数，最后公开公式和它忽略了什么。
            <strong>模型不能替代实机性能和真人试玩。</strong>
          </p>
        </div>
        <div className="actions">
          <button className={tab === 'backlog' ? 'active' : ''} onClick={() => setTab('backlog')}>
            怪物积压
          </button>
          <button className={tab === 'growth' ? 'active' : ''} onClick={() => setTab('growth')}>
            成长感知
          </button>
          <button className={tab === 'pacing' ? 'active' : ''} onClick={() => setTab('pacing')}>
            战斗节奏
          </button>
          <button className={tab === 'montecarlo' ? 'active' : ''} onClick={() => setTab('montecarlo')}>
            蒙特卡洛
          </button>
        </div>
      </div>

      {tab === 'backlog' && (
        <ModelFrame title="怪物积压" teaching={TEACHING.backlog}>
          <BacklogModel />
        </ModelFrame>
      )}
      {tab === 'growth' && (
        <ModelFrame title="成长感知" teaching={TEACHING.growth}>
          <GrowthModel />
        </ModelFrame>
      )}
      {tab === 'pacing' && (
        <ModelFrame title="战斗节奏" teaching={TEACHING.pacing}>
          <PacingModel />
        </ModelFrame>
      )}
      {tab === 'montecarlo' && (
        <ModelFrame title="蒙特卡洛" teaching={TEACHING.montecarlo}>
          <MonteCarloModel />
        </ModelFrame>
      )}
    </div>
  );
}

/* ───── 14.1 怪潮积压模型 ───── */
function BacklogModel() {
  const timelines = useLab((s) => s.config.timelines);
  const [timelineId, setTimelineId] = useState<string>(timelines[0]?.id ?? '');
  const [params, setParams] = useState(DEFAULT_BACKLOG_PARAMS);

  const timeline = timelines.find((t) => t.id === timelineId) ?? timelines[0] ?? null;

  const result = useMemo(
    () => (timeline ? simulateBacklog(timeline, { ...params, aliveBudget: timeline.aliveBudget }) : null),
    [timeline, params],
  );

  const chart = useMemo(() => {
    if (!result) return null;
    const pts = result.points;
    return {
      ...CHART_BASE,
      grid: { left: 56, right: 56, top: 34, bottom: 34 },
      tooltip: { ...CHART_BASE.tooltip, trigger: 'axis' as const },
      legend: { ...CHART_BASE.legend, data: ['存活数', '入场速率', '击杀速率', '被阻塞'] },
      xAxis: {
        type: 'category' as const,
        data: pts.map((p) => formatClock(p.time)),
        axisLine: AXIS_LINE,
        axisLabel: { ...AXIS_LABEL, interval: Math.max(1, Math.floor(pts.length / 12)) },
      },
      yAxis: [
        { type: 'value' as const, name: '数量', axisLine: AXIS_LINE, axisLabel: AXIS_LABEL, splitLine: SPLIT_LINE },
        { type: 'value' as const, name: '每秒', axisLine: AXIS_LINE, axisLabel: AXIS_LABEL, splitLine: { show: false } },
      ],
      series: [
        {
          name: '存活数',
          type: 'line' as const,
          data: pts.map((p) => Number(p.alive.toFixed(1))),
          areaStyle: { color: 'rgba(127,180,217,0.15)' },
          lineStyle: { color: '#7fb4d9', width: 1.6 },
          itemStyle: { color: '#7fb4d9' },
          symbol: 'none' as const,
        },
        {
          name: '入场速率',
          type: 'line' as const,
          yAxisIndex: 1,
          data: pts.map((p) => Number(p.arrivalRate.toFixed(2))),
          lineStyle: { color: '#f0a04b', width: 1.2, type: 'dashed' as const },
          itemStyle: { color: '#f0a04b' },
          symbol: 'none' as const,
        },
        {
          name: '击杀速率',
          type: 'line' as const,
          yAxisIndex: 1,
          data: pts.map((p) => Number(p.killRate.toFixed(2))),
          lineStyle: { color: '#6fbf8b', width: 1.2, type: 'dashed' as const },
          itemStyle: { color: '#6fbf8b' },
          symbol: 'none' as const,
        },
        {
          name: '被阻塞',
          type: 'bar' as const,
          data: pts.map((p) => Number(p.blocked.toFixed(1))),
          itemStyle: { color: 'rgba(224,108,108,0.5)' },
        },
      ],
    };
  }, [result]);

  return (
    <div>
      <Callout kind="info">
        <strong>参考排队论与流量守恒，但不套用标准排队模型。</strong>
        游戏是非稳态的：入场速率与击杀速率都随时间变化，容量有限，范围攻击让击杀速率与敌人密度相关。
      </Callout>

      <Panel title="参数">
        <div className="form-grid">
          <Field label="时间轴">
            <select value={timeline?.id ?? ''} onChange={(e) => setTimelineId(e.target.value)}>
              {timelines.length === 0 && <option value="">（没有时间轴）</option>}
              {timelines.map((t) => (
                <option key={t.id} value={t.id}>
                  {t.name}（{formatClock(t.duration)}）
                </option>
              ))}
            </select>
          </Field>
          <Field label="玩家清怪能力（每秒击杀）">
            <input type="number" step="0.5" value={params.killRate} onChange={(e) => setParams({ ...params, killRate: Number(e.target.value) })} />
          </Field>
          <Field label="能力成长（每秒增量）" hint="线性成长：能力 = 基础 ×（1 + 成长 × 时间）">
            <input type="number" step="0.005" value={params.killRateGrowth} onChange={(e) => setParams({ ...params, killRateGrowth: Number(e.target.value) })} />
          </Field>
          <Field label="能力波动 0~1" hint="模拟玩家状态起伏。">
            <input type="number" step="0.05" min={0} max={1} value={params.killRateJitter} onChange={(e) => setParams({ ...params, killRateJitter: Number(e.target.value) })} />
          </Field>
          <Field label="其他移除（每秒）" hint="脱战、被地形吞没等。">
            <input type="number" step="0.05" value={params.otherRemovalRate} onChange={(e) => setParams({ ...params, otherRemovalRate: Number(e.target.value) })} />
          </Field>
          <Field label="范围攻击覆盖上限" hint="0 表示不限制。设置后击杀速率受「覆盖数 × 出招频率」约束。">
            <input type="number" step="1" value={params.aoeCoverage} onChange={(e) => setParams({ ...params, aoeCoverage: Number(e.target.value) })} />
          </Field>
          <Field label="模拟步长（秒）">
            <input type="number" step="0.05" value={params.dt} onChange={(e) => setParams({ ...params, dt: Number(e.target.value) })} />
          </Field>
          <Field label="随机种子" hint="相同种子结果可复现。">
            <input type="number" value={params.seed} onChange={(e) => setParams({ ...params, seed: Number(e.target.value) })} />
          </Field>
          <Field label="容量约束" full>
            <label className="row" style={{ margin: 0 }}>
              <input type="checkbox" checked={params.enforceBudget} onChange={(e) => setParams({ ...params, enforceBudget: e.target.checked })} />
              <span style={{ color: 'var(--text-1)' }}>超出同屏预算的入场被阻塞</span>
            </label>
            <div className="hint">关闭后可以观察失控积压。</div>
          </Field>
        </div>
      </Panel>

      {!timeline || !result ? (
        <Empty>请先在「怪潮时间轴」模块创建一条时间轴。</Empty>
      ) : (
        <>
          {result.warnings.map((w, i) => (
            <Callout kind="warn" key={i}>{w}</Callout>
          ))}

          <StatRow>
            <Stat label="存活峰值" value={result.peakAlive.toFixed(1)} note={`@ ${formatClock(result.peakTime)}`} />
            <Stat label="高压累计" value={`${result.highPressureSeconds.toFixed(0)}s`} note="存活 ≥ 预算 80%" />
            <Stat label="总入场" value={result.totalEntered.toFixed(0)} />
            <Stat label="总击杀" value={result.totalKilled.toFixed(0)} />
            <Stat label="被阻塞" value={result.totalBlocked.toFixed(0)} />
            <Stat
              label="稳态"
              value={result.stability === 'diverging' ? '发散' : result.stability === 'converging' ? '收敛' : '稳定'}
              note="后段入场 vs 击杀"
            />
            <Stat
              label="积压风险"
              value={
                <span className={`tag ${result.riskLevel === 'high' ? 'err' : result.riskLevel === 'medium' ? 'warn' : 'ok'}`}>
                  {result.riskLevel === 'high' ? '高' : result.riskLevel === 'medium' ? '中' : '低'}
                </span>
              }
              note="模型估算"
            />
          </StatRow>

          {chart && (
            <Panel title="积压趋势">
              <EChart option={chart} height={300} />
            </Panel>
          )}

          <Panel title="计算方式与假设">
            <ul style={{ margin: 0, paddingLeft: 18, color: 'var(--text-2)', fontSize: 12 }}>
              {result.assumptions.map((a, i) => (
                <li key={i} style={{ marginBottom: 4 }}>{a}</li>
              ))}
            </ul>
          </Panel>
        </>
      )}
    </div>
  );
}

/* ───── 14.2 成长感知模型 ───── */
function GrowthModel() {
  const [before, setBefore] = useState<GrowthSnapshot>(DEFAULT_BEFORE);
  const [after, setAfter] = useState<GrowthSnapshot>(DEFAULT_AFTER);
  const [weberThreshold, setWeberThreshold] = useState(0.15);

  const result = useMemo(
    () => analyzeGrowth(before, after, { weberThreshold }),
    [before, after, weberThreshold],
  );

  const chart = useMemo(() => {
    if (result.metrics.length === 0) return null;
    return {
      ...CHART_BASE,
      grid: { left: 130, right: 40, top: 30, bottom: 30 },
      tooltip: {
        ...CHART_BASE.tooltip,
        trigger: 'axis' as const,
        formatter: (params: unknown) => {
          const p = (params as { dataIndex: number }[])[0];
          const m = result.metrics[p.dataIndex];
          return `${m.label}<br/>升级前 ${m.before} → 升级后 ${m.after}<br/>韦伯分数 ${(m.weberFraction * 100).toFixed(1)}%`;
        },
      },
      xAxis: {
        type: 'value' as const,
        axisLine: AXIS_LINE,
        axisLabel: { ...AXIS_LABEL, formatter: '{value}%' },
        splitLine: SPLIT_LINE,
      },
      yAxis: {
        type: 'category' as const,
        data: result.metrics.map((m) => m.label),
        axisLine: AXIS_LINE,
        axisLabel: AXIS_LABEL,
      },
      series: [
        {
          type: 'bar' as const,
          barWidth: 14,
          data: result.metrics.map((m) => Number((Math.abs(m.weberFraction) * 100).toFixed(2))),
          itemStyle: {
            color: (p: { dataIndex: number }) =>
              result.metrics[p.dataIndex].candidateNoticeable ? '#6fbf8b' : '#566375',
            borderRadius: [0, 3, 3, 0],
          },
          label: {
            show: true,
            position: 'right' as const,
            color: '#a9b6c7',
            fontSize: 11,
            formatter: '{c}%',
          },
        },
      ],
    };
  }, [result]);

  const SNAPSHOT_FIELDS: { key: keyof GrowthSnapshot; label: string; unit: string }[] = [
    { key: 'hitsToKill', label: '击杀所需攻击次数', unit: '次' },
    { key: 'targetsPerAttack', label: '一次攻击覆盖目标数', unit: '个' },
    { key: 'clearTime', label: '清场时间', unit: '秒' },
    { key: 'range', label: '技能作用范围', unit: '像素' },
    { key: 'attackRate', label: '攻击频率', unit: '次/秒' },
    { key: 'visualChange', label: '技能表现变化等级', unit: '0~3' },
  ];

  return (
    <div>
      <Callout kind="warn">
        <strong>本模型只能提出候选假设。</strong>
        韦伯定律与费希纳定律来自心理物理学实验，不能直接套用到游戏手感。
        这里<strong>不给出所有玩家通用的固定感知阈值</strong>。是否真的「有感」必须由真人试玩确认。
      </Callout>

      <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 12 }}>
        {[
          { snap: before, set: setBefore, title: '升级前' },
          { snap: after, set: setAfter, title: '升级后' },
        ].map(({ snap, set, title }) => (
          <Panel key={title} title={title}>
            <div className="form-grid">
              {SNAPSHOT_FIELDS.map((f) => (
                <Field key={f.key} label={`${f.label}（${f.unit}）`}>
                  <input
                    type="number"
                    step="0.1"
                    value={snap[f.key] as number}
                    onChange={(e) => set({ ...snap, [f.key]: Number(e.target.value) })}
                  />
                </Field>
              ))}
            </div>
          </Panel>
        ))}
      </div>

      <Panel title="候选假设参数">
        <Field
          label="「可能可察觉」的韦伯分数阈值"
          hint="这是可调的候选假设，不是经过验证的通用阈值。调高会更保守。"
        >
          <input
            type="number"
            step="0.01"
            min={0}
            max={1}
            value={weberThreshold}
            onChange={(e) => setWeberThreshold(Number(e.target.value))}
          />
        </Field>
      </Panel>

      <Panel title="对比结果">
        <table className="data">
          <thead>
            <tr>
              <th>指标</th>
              <th className="num">升级前</th>
              <th className="num">升级后</th>
              <th className="num">绝对差</th>
              <th className="num">韦伯分数</th>
              <th className="num">费希纳差值</th>
              <th style={{ width: 110 }}>候选判断</th>
              <th>说明</th>
            </tr>
          </thead>
          <tbody>
            {result.metrics.map((m) => (
              <tr key={m.key}>
                <td>{m.label}</td>
                <td className="num">{m.before}</td>
                <td className="num">{m.after}</td>
                <td className="num">{m.delta > 0 ? `+${m.delta.toFixed(2)}` : m.delta.toFixed(2)}</td>
                <td className="num">{Number.isFinite(m.weberFraction) ? `${(m.weberFraction * 100).toFixed(1)}%` : '—'}</td>
                <td className="num">{Number.isFinite(m.fechnerDelta) ? m.fechnerDelta.toFixed(3) : '—'}</td>
                <td>
                  {m.candidateNoticeable ? (
                    <span className="tag ok">可能可察觉</span>
                  ) : (
                    <span className="tag">可能难以察觉</span>
                  )}
                </td>
                <td className="muted">{m.note}</td>
              </tr>
            ))}
          </tbody>
        </table>
        <div className="muted" style={{ marginTop: 8, fontSize: 11 }}>
          「候选判断」只表示相对变化幅度是否超过当前设定的假设阈值，<strong>不表示玩家一定能感知到</strong>。
        </div>
      </Panel>

      {chart && (
        <Panel title="相对变化幅度">
          <EChart option={chart} height={Math.max(200, result.metrics.length * 32 + 60)} />
        </Panel>
      )}

      <StatRow>
        <Stat label="综合感知量" value={result.totalFechner.toFixed(3)} note="各指标费希纳差值绝对值之和" />
        <Stat
          label="最显著指标"
          value={result.strongest ? result.strongest.label : '—'}
          note={result.strongest ? `韦伯分数 ${(result.strongest.weberFraction * 100).toFixed(1)}%` : ''}
        />
      </StatRow>

      <Panel title="计算方式与假设">
        <ul style={{ margin: 0, paddingLeft: 18, color: 'var(--text-2)', fontSize: 12 }}>
          {result.assumptions.map((a, i) => (
            <li key={i} style={{ marginBottom: 4 }}>{a}</li>
          ))}
        </ul>
      </Panel>

      <Panel title="限制">
        <ul style={{ margin: 0, paddingLeft: 18, color: 'var(--warn)', fontSize: 12 }}>
          {result.caveats.map((a, i) => (
            <li key={i} style={{ marginBottom: 4 }}>{a}</li>
          ))}
        </ul>
      </Panel>
    </div>
  );
}

/* ───── 14.3 战斗压力与节奏模型 ───── */
function PacingModel() {
  const timelines = useLab((s) => s.config.timelines);
  const enemies = useLab((s) => s.config.enemies);
  const [timelineId, setTimelineId] = useState<string>(timelines[0]?.id ?? '');
  const [params, setParams] = useState(DEFAULT_PACING_PARAMS);

  const timeline = timelines.find((t) => t.id === timelineId) ?? timelines[0] ?? null;

  const result = useMemo(
    () => (timeline ? analyzePacing(timeline, enemies, params) : null),
    [timeline, enemies, params],
  );

  const chart = useMemo(() => {
    if (!result) return null;
    const pts = result.points;
    return {
      ...CHART_BASE,
      grid: { left: 52, right: 52, top: 34, bottom: 34 },
      tooltip: { ...CHART_BASE.tooltip, trigger: 'axis' as const },
      legend: { ...CHART_BASE.legend, data: ['压力指数', '怪潮强度', '可移动空间', '承伤'] },
      xAxis: {
        type: 'category' as const,
        data: pts.map((p) => formatClock(p.time)),
        axisLine: AXIS_LINE,
        axisLabel: { ...AXIS_LABEL, interval: Math.max(1, Math.floor(pts.length / 12)) },
      },
      yAxis: [
        { type: 'value' as const, name: '指数 / 比例', max: 1, axisLine: AXIS_LINE, axisLabel: AXIS_LABEL, splitLine: SPLIT_LINE },
        { type: 'value' as const, name: '强度 / 承伤', axisLine: AXIS_LINE, axisLabel: AXIS_LABEL, splitLine: { show: false } },
      ],
      series: [
        {
          name: '压力指数',
          type: 'line' as const,
          data: pts.map((p) => Number(p.pressure.toFixed(3))),
          areaStyle: { color: 'rgba(224,108,108,0.14)' },
          lineStyle: { color: '#e06c6c', width: 1.8 },
          itemStyle: { color: '#e06c6c' },
          symbol: 'none' as const,
        },
        {
          name: '可移动空间',
          type: 'line' as const,
          data: pts.map((p) => Number(p.freeSpace.toFixed(3))),
          lineStyle: { color: '#7fb4d9', width: 1.3 },
          itemStyle: { color: '#7fb4d9' },
          symbol: 'none' as const,
        },
        {
          name: '怪潮强度',
          type: 'line' as const,
          yAxisIndex: 1,
          data: pts.map((p) => Number(p.intensity.toFixed(2))),
          lineStyle: { color: '#f0a04b', width: 1.2, type: 'dashed' as const },
          itemStyle: { color: '#f0a04b' },
          symbol: 'none' as const,
        },
        {
          name: '承伤',
          type: 'line' as const,
          yAxisIndex: 1,
          data: pts.map((p) => Number(p.damageTaken.toFixed(2))),
          lineStyle: { color: '#b89cff', width: 1.2, type: 'dashed' as const },
          itemStyle: { color: '#b89cff' },
          symbol: 'none' as const,
        },
      ],
    };
  }, [result]);

  return (
    <div>
      <Callout kind="warn">
        <strong>不使用任何未经核实的「固定心流时长规律」。</strong>
        本模型用于比较不同节奏曲线的形状，不能替代真人试玩对节奏的判断。
      </Callout>

      <Panel title="参数">
        <div className="form-grid">
          <Field label="时间轴">
            <select value={timeline?.id ?? ''} onChange={(e) => setTimelineId(e.target.value)}>
              {timelines.length === 0 && <option value="">（没有时间轴）</option>}
              {timelines.map((t) => (
                <option key={t.id} value={t.id}>
                  {t.name}（{formatClock(t.duration)}）
                </option>
              ))}
            </select>
          </Field>
          <Field label="玩家输出能力（DPS）">
            <input type="number" value={params.playerDps} onChange={(e) => setParams({ ...params, playerDps: Number(e.target.value) })} />
          </Field>
          <Field label="玩家每秒可承受伤害">
            <input type="number" value={params.sustainPerSecond} onChange={(e) => setParams({ ...params, sustainPerSecond: Number(e.target.value) })} />
          </Field>
          <Field label="场地半径（像素）">
            <input type="number" value={params.arenaRadius} onChange={(e) => setParams({ ...params, arenaRadius: Number(e.target.value) })} />
          </Field>
          <Field label="玩家移动速度">
            <input type="number" value={params.moveSpeed} onChange={(e) => setParams({ ...params, moveSpeed: Number(e.target.value) })} />
            <div className="hint">已实现主角移动速度 385。</div>
          </Field>
          <Field label="玩家占位半径">
            <input type="number" value={params.heroRadius} onChange={(e) => setParams({ ...params, heroRadius: Number(e.target.value) })} />
          </Field>
        </div>
      </Panel>

      {!timeline || !result ? (
        <Empty>请先创建一条时间轴。</Empty>
      ) : (
        <>
          <StatRow>
            <Stat label="压力峰值" value={result.peakPressure.toFixed(2)} note={`@ ${formatClock(result.peakTime)}`} />
            <Stat label="喘息总时长" value={`${result.breatherSeconds}s`} note={`占 ${((result.breatherSeconds / timeline.duration) * 100).toFixed(0)}%`} />
            <Stat label="增压段" value={result.rampCount} />
            <Stat label="回落段" value={result.fallCount} />
          </StatRow>

          <Callout kind="info">
            <strong>曲线形状：</strong>{result.shape}
          </Callout>

          {chart && (
            <Panel title="压力与节奏曲线">
              <EChart option={chart} height={300} />
            </Panel>
          )}

          <Panel title="阶段分布">
            <div className="tag-list">
              {Array.from(new Set(result.points.map((p) => p.phase))).map((ph) => {
                const count = result.points.filter((p) => p.phase === ph).length;
                return (
                  <Tag key={ph}>
                    {ph} · {count}s
                  </Tag>
                );
              })}
            </div>
          </Panel>

          <Panel title="计算方式与假设">
            <ul style={{ margin: 0, paddingLeft: 18, color: 'var(--text-2)', fontSize: 12 }}>
              {result.assumptions.map((a, i) => (
                <li key={i} style={{ marginBottom: 4 }}>{a}</li>
              ))}
            </ul>
          </Panel>

          <Panel title="限制">
            <ul style={{ margin: 0, paddingLeft: 18, color: 'var(--warn)', fontSize: 12 }}>
              {result.caveats.map((a, i) => (
                <li key={i} style={{ marginBottom: 4 }}>{a}</li>
              ))}
            </ul>
          </Panel>
        </>
      )}
    </div>
  );
}

/* ───── 14.4 蒙特卡洛分析 ───── */
function MonteCarloModel() {
  const trials = useLab((s) => s.trials);
  const [params, setParams] = useState(DEFAULT_MONTE_CARLO_PARAMS);
  const [includeUncleared, setIncludeUncleared] = useState(false);

  const usable = useMemo(
    () => (includeUncleared ? trials : trials.filter((r) => r.clear > 0)),
    [trials, includeUncleared],
  );

  const result = useMemo(() => analyzeMonteCarlo(usable, { params }), [usable, params]);

  const chart = useMemo(() => {
    if (result.groups.length === 0) return null;
    return {
      ...CHART_BASE,
      grid: { left: 56, right: 18, top: 30, bottom: 46 },
      tooltip: { ...CHART_BASE.tooltip, trigger: 'axis' as const },
      legend: { ...CHART_BASE.legend, data: ['均值', '中位数', '最小', '最大'] },
      xAxis: {
        type: 'category' as const,
        data: result.groups.map((g) => String(g.seed)),
        axisLine: AXIS_LINE,
        axisLabel: { ...AXIS_LABEL, rotate: 20, fontSize: 10 },
      },
      yAxis: { type: 'value' as const, name: '秒', axisLine: AXIS_LINE, axisLabel: AXIS_LABEL, splitLine: SPLIT_LINE },
      series: [
        { name: '均值', type: 'bar' as const, barWidth: 12, data: result.groups.map((g) => round(g.mean)), itemStyle: { color: SERIES_COLORS[0] } },
        { name: '中位数', type: 'bar' as const, barWidth: 12, data: result.groups.map((g) => round(g.median)), itemStyle: { color: SERIES_COLORS[1] } },
        { name: '最小', type: 'bar' as const, barWidth: 12, data: result.groups.map((g) => round(g.min)), itemStyle: { color: SERIES_COLORS[4] } },
        { name: '最大', type: 'bar' as const, barWidth: 12, data: result.groups.map((g) => round(g.max)), itemStyle: { color: SERIES_COLORS[5] } },
      ],
    };
  }, [result]);

  return (
    <div>
      <Callout kind="warn">
        <strong>本模型不生成任何战斗结果。</strong>
        它只读取真实导入的模拟记录。如果当前没有导入数据，这里不会有任何结论。
      </Callout>

      {trials.some((t) => t.isFixture) && (
        <Callout kind="warn">
          当前数据包含<strong>测试夹具</strong>。夹具不是真实游戏运行结果，结论不能用于设计决策。
        </Callout>
      )}

      <Panel title="参数">
        <div className="form-grid">
          <Field label="自助重采样次数">
            <input type="number" step="100" value={params.resamples} onChange={(e) => setParams({ ...params, resamples: Number(e.target.value) })} />
          </Field>
          <Field label="置信水平">
            <input type="number" step="0.01" min={0.5} max={0.999} value={params.level} onChange={(e) => setParams({ ...params, level: Number(e.target.value) })} />
          </Field>
          <Field label="随机种子" hint="相同种子结果可复现。">
            <input type="number" value={params.seed} onChange={(e) => setParams({ ...params, seed: Number(e.target.value) })} />
          </Field>
          <Field label="未清场记录">
            <label className="row" style={{ margin: 0 }}>
              <input type="checkbox" checked={includeUncleared} onChange={(e) => setIncludeUncleared(e.target.checked)} />
              <span style={{ color: 'var(--text-1)' }}>纳入未清场记录（按战斗秒数计）</span>
            </label>
            <div className="hint">纳入后会系统性拉高均值与分位数。</div>
          </Field>
        </div>
      </Panel>

      {usable.length === 0 ? (
        <Empty>
          没有可分析的记录。请先到「战斗数据分析」导入模拟日志。
          <div style={{ marginTop: 8 }}>本模型不会用随机生成的虚假战斗结果代替游戏模拟。</div>
        </Empty>
      ) : (
        <>
          <StatRow>
            <Stat label="样本" value={result.overall.n} />
            <Stat label="均值" value={round(result.overall.mean)} note="秒" />
            <Stat label="中位数" value={round(result.overall.median)} />
            <Stat label="标准差" value={round(result.overall.std)} />
            <Stat label="P95" value={round(result.overall.p95)} />
            <Stat label="P99" value={round(result.overall.p99)} />
            <Stat
              label={`${(params.level * 100).toFixed(0)}% 置信区间`}
              value={`[${round(result.overall.ciLower)}, ${round(result.overall.ciUpper)}]`}
              note={`自助法 ${params.resamples} 次`}
            />
            <Stat
              label="变异系数"
              value={Number.isFinite(result.coefficientOfVariation) ? result.coefficientOfVariation.toFixed(3) : '—'}
              note={
                result.stability === 'stable' ? '稳定' : result.stability === 'moderate' ? '一般' : '波动大'
              }
            />
          </StatRow>

          {chart && (
            <Panel title="多随机种子对比">
              <EChart option={chart} height={260} />
            </Panel>
          )}

          <Panel title="按种子分组">
            <table className="data">
              <thead>
                <tr>
                  <th className="num">种子</th>
                  <th className="num">样本</th>
                  <th className="num">均值</th>
                  <th className="num">中位数</th>
                  <th className="num">最小</th>
                  <th className="num">最大</th>
                  <th className="num">成功率</th>
                  <th className="num">修正 Z</th>
                  <th>异常</th>
                </tr>
              </thead>
              <tbody>
                {result.groups.map((g) => (
                  <tr key={g.seed}>
                    <td className="num">{g.seed}</td>
                    <td className="num">{g.n}</td>
                    <td className="num">{round(g.mean)}</td>
                    <td className="num">{round(g.median)}</td>
                    <td className="num">{round(g.min)}</td>
                    <td className="num">{round(g.max)}</td>
                    <td className="num">{(g.successRate * 100).toFixed(0)}%</td>
                    <td className="num">{g.modifiedZ.toFixed(2)}</td>
                    <td>{g.isOutlier ? <span className="tag err">异常种子</span> : <span className="tag ok">正常</span>}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </Panel>

          {result.extremeFailures.length > 0 && (
            <Panel title={`极端失败情况（${result.extremeFailures.length}）`}>
              <table className="data">
                <thead>
                  <tr>
                    <th className="num">种子</th>
                    <th className="num">预设</th>
                    <th className="num">策略</th>
                    <th>原因</th>
                  </tr>
                </thead>
                <tbody>
                  {result.extremeFailures.slice(0, 40).map((f, i) => (
                    <tr key={i}>
                      <td className="num">{f.seed}</td>
                      <td className="num">{f.preset}</td>
                      <td className="num">{f.mode}</td>
                      <td className="muted">{f.reason}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </Panel>
          )}

          <Panel title="计算方式与假设">
            <ul style={{ margin: 0, paddingLeft: 18, color: 'var(--text-2)', fontSize: 12 }}>
              {result.assumptions.map((a, i) => (
                <li key={i} style={{ marginBottom: 4 }}>{a}</li>
              ))}
            </ul>
          </Panel>

          <Panel title="限制">
            <ul style={{ margin: 0, paddingLeft: 18, color: 'var(--warn)', fontSize: 12 }}>
              {result.caveats.map((a, i) => (
                <li key={i} style={{ marginBottom: 4 }}>{a}</li>
              ))}
            </ul>
          </Panel>
        </>
      )}
    </div>
  );
}

function round(v: number): number {
  return Number.isFinite(v) ? Math.round(v * 100) / 100 : 0;
}
