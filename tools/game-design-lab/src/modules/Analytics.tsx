import React, { useMemo, useState } from 'react';
import type { ImportBatch, School, TrialRecord } from '../types/domain';
import { SCHOOL_NAME } from '../types/domain';
import { MODE_BASELINE, PRESET_BASELINE, INK_TRIAL_FIELDS } from '../data/gameBaseline';
import { useLab } from '../store/useLab';
import { parseAny, toCsv, type FieldMapping } from '../lib/parsers';
import { detectAnomalies, ANOMALY_NAME } from '../lib/anomaly';
import {
  bootstrapCI,
  groupRecords,
  histogram,
  mean,
  pairedCompare,
  quantile,
  stdDev,
  summarize,
} from '../lib/stats';
import {
  Callout,
  ConfirmDialog,
  Empty,
  Field,
  Modal,
  Panel,
  Stat,
  StatRow,
  Tag,
  downloadText,
} from '../components/ui';
import { AXIS_LABEL, AXIS_LINE, CHART_BASE, EChart, SERIES_COLORS, SPLIT_LINE } from '../components/EChart';

type MetricKey = 'clear' | 'seconds' | 'damage' | 'dps' | 'lightShare' | 'heavyCasts' | 'flyingCasts';

const METRICS: {
  key: MetricKey;
  label: string;
  unit: string;
  note: string;
  /** 数值更小是否算更好（清场时间越短越好；伤害越高越好）。 */
  lowerIsBetter: boolean;
}[] = [
  { key: 'clear', label: '清场时间', unit: '秒', note: '仅统计已清场（clear > 0）的记录。', lowerIsBetter: true },
  { key: 'seconds', label: '战斗秒数', unit: '秒', note: '含命中停顿。', lowerIsBetter: true },
  { key: 'damage', label: '总有效伤害', unit: '', note: '溢出不计。', lowerIsBetter: false },
  { key: 'dps', label: '平均 DPS', unit: '', note: '伤害 / 战斗秒数，逐条计算后取平均。', lowerIsBetter: false },
  { key: 'lightShare', label: '普攻伤害占比', unit: '', note: '普攻伤害 / 总伤害。', lowerIsBetter: false },
  { key: 'heavyCasts', label: '重击施放次数', unit: '次', note: '日志里是次数，不是伤害。', lowerIsBetter: false },
  { key: 'flyingCasts', label: '飞剑施放次数', unit: '次', note: '日志里是次数，不是伤害。', lowerIsBetter: false },
];

function metricValue(r: TrialRecord, key: MetricKey): number {
  switch (key) {
    case 'clear':
      return r.clear;
    case 'seconds':
      return r.seconds;
    case 'damage':
      return r.damage;
    case 'dps':
      return r.seconds > 0 ? r.damage / r.seconds : NaN;
    case 'lightShare':
      return r.damage > 0 ? r.lightDamage / r.damage : NaN;
    case 'heavyCasts':
      return r.heavyCasts;
    case 'flyingCasts':
      return r.flyingCasts;
  }
}

export function AnalyticsModule() {
  const trials = useLab((s) => s.trials);
  const batches = useLab((s) => s.batches);
  const addImport = useLab((s) => s.addImport);
  const removeBatch = useLab((s) => s.removeBatch);
  const clearAllTrials = useLab((s) => s.clearAllTrials);
  const markFixture = useLab((s) => s.markFixture);

  const [metric, setMetric] = useState<MetricKey>('clear');
  const [versionFilter, setVersionFilter] = useState('all');
  const [presetFilter, setPresetFilter] = useState<string>('all');
  const [schoolFilter, setSchoolFilter] = useState<'all' | School>('all');
  const [modeFilter, setModeFilter] = useState<string>('all');
  const [seedFilter, setSeedFilter] = useState<string>('all');
  const [packFilter, setPackFilter] = useState('all');
  const [minEnemies, setMinEnemies] = useState(0);
  const [maxEnemies, setMaxEnemies] = useState(0);
  const [groupBy, setGroupBy] = useState<'preset' | 'mode' | 'seed' | 'version'>('preset');
  const [compareGroups, setCompareGroups] = useState<string[]>([]);
  const [showImport, setShowImport] = useState(false);
  const [confirmClear, setConfirmClear] = useState(false);
  const [lastFailures, setLastFailures] = useState<{ line: number; text: string; reason: string }[]>([]);

  const versions = useMemo(() => Array.from(new Set(trials.map((t) => t.dataVersion))).sort(), [trials]);
  const seeds = useMemo(() => Array.from(new Set(trials.map((t) => t.seed))).sort((a, b) => a - b), [trials]);
  const packs = useMemo(() => Array.from(new Set(trials.map((t) => t.packLabel))).sort(), [trials]);

  const filtered = useMemo(() => {
    return trials.filter((r) => {
      if (versionFilter !== 'all' && r.dataVersion !== versionFilter) return false;
      if (presetFilter !== 'all' && String(r.preset) !== presetFilter) return false;
      if (schoolFilter !== 'all' && !r.schools.includes(schoolFilter)) return false;
      if (modeFilter !== 'all' && String(r.mode) !== modeFilter) return false;
      if (seedFilter !== 'all' && String(r.seed) !== seedFilter) return false;
      if (packFilter !== 'all' && r.packLabel !== packFilter) return false;
      if (minEnemies > 0 && r.packSize < minEnemies) return false;
      if (maxEnemies > 0 && r.packSize > maxEnemies) return false;
      return true;
    });
  }, [trials, versionFilter, presetFilter, schoolFilter, modeFilter, seedFilter, packFilter, minEnemies, maxEnemies]);

  const metricDef = METRICS.find((m) => m.key === metric)!;
  const metricValues = useMemo(
    () => filtered.map((r) => metricValue(r, metric)).filter((v) => Number.isFinite(v)),
    [filtered, metric],
  );
  const summary = useMemo(() => summarize(metricValues), [metricValues]);

  const groups = useMemo(() => {
    const keyFn = (r: TrialRecord) => {
      switch (groupBy) {
        case 'preset':
          return `${r.preset} ${r.presetName}`;
        case 'mode':
          return `${r.mode} ${r.modeName}`;
        case 'seed':
          return String(r.seed);
        case 'version':
          return r.dataVersion;
      }
    };
    return groupRecords(filtered, keyFn);
  }, [filtered, groupBy]);

  const groupStats = useMemo(() => {
    return Array.from(groups.entries())
      .map(([name, list]) => {
        const vals = list.map((r) => metricValue(r, metric)).filter((v) => Number.isFinite(v));
        const cleared = list.filter((r) => r.clear > 0);
        return {
          name,
          /** 该分组的记录总数（含指标缺失的记录）。 */
          totalN: list.length,
          clearedN: cleared.length,
          successRate: list.length > 0 ? cleared.length / list.length : NaN,
          // summarize 的 n 是「指标为有限值的有效样本数」，与 totalN 可能不同，不要覆盖。
          ...summarize(vals),
        };
      })
      .sort((a, b) => a.name.localeCompare(b.name, 'zh-CN'));
  }, [groups, metric]);

  const anomalies = useMemo(() => detectAnomalies(filtered), [filtered]);

  const histogramChart = useMemo(() => {
    const bins = histogram(metricValues, 14);
    if (bins.length === 0) return null;
    return {
      ...CHART_BASE,
      grid: { left: 52, right: 18, top: 26, bottom: 44 },
      tooltip: { ...CHART_BASE.tooltip, trigger: 'axis' as const },
      xAxis: {
        type: 'category' as const,
        data: bins.map((b) => b.label),
        axisLine: AXIS_LINE,
        axisLabel: { ...AXIS_LABEL, rotate: 30, fontSize: 10 },
      },
      yAxis: { type: 'value' as const, name: '记录数', axisLine: AXIS_LINE, axisLabel: AXIS_LABEL, splitLine: SPLIT_LINE },
      series: [
        {
          type: 'bar' as const,
          barWidth: '82%',
          data: bins.map((b) => b.count),
          itemStyle: { color: '#7fb4d9', borderRadius: [3, 3, 0, 0] },
        },
      ],
    };
  }, [metricValues]);

  const groupChart = useMemo(() => {
    if (groupStats.length === 0) return null;
    return {
      ...CHART_BASE,
      grid: { left: 56, right: 18, top: 34, bottom: 56 },
      tooltip: { ...CHART_BASE.tooltip, trigger: 'axis' as const },
      legend: { ...CHART_BASE.legend, data: ['均值', '中位数', 'P95'] },
      xAxis: {
        type: 'category' as const,
        data: groupStats.map((g) => g.name),
        axisLine: AXIS_LINE,
        axisLabel: { ...AXIS_LABEL, rotate: 20, fontSize: 10 },
      },
      yAxis: { type: 'value' as const, name: metricDef.unit, axisLine: AXIS_LINE, axisLabel: AXIS_LABEL, splitLine: SPLIT_LINE },
      series: [
        { name: '均值', type: 'bar' as const, barWidth: 12, data: groupStats.map((g) => round(g.mean)), itemStyle: { color: SERIES_COLORS[0] } },
        { name: '中位数', type: 'bar' as const, barWidth: 12, data: groupStats.map((g) => round(g.p50)), itemStyle: { color: SERIES_COLORS[1] } },
        { name: 'P95', type: 'bar' as const, barWidth: 12, data: groupStats.map((g) => round(g.p95)), itemStyle: { color: SERIES_COLORS[3] } },
      ],
    };
  }, [groupStats, metricDef.unit]);

  const compareResult = useMemo(() => {
    if (compareGroups.length < 2) return null;
    const selected = groupStats.filter((g) => compareGroups.includes(g.name));
    if (selected.length < 2) return null;
    const a = selected[0];
    const b = selected[1];
    // 配对：按（种子, 预设）对齐
    const listA = groups.get(a.name) ?? [];
    const listB = groups.get(b.name) ?? [];
    const key = (r: TrialRecord) => `${r.seed}|${r.preset}`;
    const mapB = new Map(listB.map((r) => [key(r), r]));
    const va: number[] = [];
    const vb: number[] = [];
    for (const r of listA) {
      const other = mapB.get(key(r));
      if (!other) continue;
      const x = metricValue(r, metric);
      const y = metricValue(other, metric);
      if (Number.isFinite(x) && Number.isFinite(y)) {
        va.push(x);
        vb.push(y);
      }
    }
    if (va.length < 2) return { a, b, paired: null };
    return {
      a,
      b,
      paired: pairedCompare(va, vb, { seed: 20261218, lowerIsBetter: metricDef.lowerIsBetter }),
    };
  }, [compareGroups, groupStats, groups, metric, metricDef.lowerIsBetter]);

  const handleFiles = async (files: FileList | null, isFixture: boolean) => {
    if (!files) return;
    for (const file of Array.from(files)) {
      try {
        const text = await file.text();
        const result = parseAny(text, file.name, { isFixture });
        addImport(result.batch, result.records);
        setLastFailures(result.failures);
      } catch (e) {
        alert(`导入 ${file.name} 失败：${(e as Error).message}`);
      }
    }
  };

  const realCount = trials.filter((t) => !t.isFixture).length;
  const fixtureCount = trials.filter((t) => t.isFixture).length;

  return (
    <div>
      <div className="page-head">
        <div>
          <h1>战斗数据分析中心</h1>
          <p className="desc">
            导入并分析批量战斗模拟数据。支持 INK TRIAL 日志、批量平衡输出（balance.csv）、CSV、JSON、JSONL。
            未知字段原样保留，缺失字段明确提示，单行错误不会导致整个导入失败。
          </p>
        </div>
        <div className="actions">
          <button className="primary" onClick={() => setShowImport(true)}>
            导入数据
          </button>
          <button disabled={trials.length === 0} onClick={() => downloadText('trials.csv', toCsv(trials), 'text/csv;charset=utf-8')}>
            导出 CSV
          </button>
          <button disabled={trials.length === 0} onClick={() => downloadText('trials.json', JSON.stringify(trials, null, 2))}>
            导出 JSON
          </button>
          <button className="danger" disabled={trials.length === 0} onClick={() => setConfirmClear(true)}>
            清空数据
          </button>
        </div>
      </div>

      {fixtureCount > 0 && (
        <Callout kind="warn">
          <strong>当前包含 {fixtureCount} 条测试夹具数据。</strong>
          夹具用于验证分析工具本身，<strong>不是真实游戏运行结果</strong>，不能用于设计结论。
          <button className="small" style={{ marginLeft: 8 }} onClick={() => markFixture(false)}>
            全部标记为真实数据
          </button>
        </Callout>
      )}

      {trials.length === 0 ? (
        <>
          <Empty>还没有导入任何数据。</Empty>
          <Panel title="INK TRIAL 日志格式">
            <div className="muted" style={{ marginBottom: 8 }}>
              当前游戏的自动测试会输出如下格式的行（来源：InkSmoke.cs:245）：
            </div>
            <pre className="mono" style={{ background: 'var(--bg-0)', padding: 8, borderRadius: 4, fontSize: 11, color: 'var(--text-2)', overflow: 'auto' }}>
              {`INK TRIAL seed=20261217 ticks=312 preset=1 mode=0 kills=100 seconds=4.63 clear=4.63 damage=5820 light=5820 heavy=0 flying=0`}
            </pre>
            <table className="data" style={{ marginTop: 8 }}>
              <thead>
                <tr>
                  <th style={{ width: 110 }}>字段</th>
                  <th>说明</th>
                </tr>
              </thead>
              <tbody>
                {INK_TRIAL_FIELDS.map((f) => (
                  <tr key={f.key}>
                    <td className="mono">{f.key}</td>
                    <td>{f.note}</td>
                  </tr>
                ))}
              </tbody>
            </table>
            <Callout kind="warn">
              <strong>注意：</strong>
              <span className="mono">heavy</span> 和 <span className="mono">flying</span> 是<strong>施放次数</strong>，不是伤害。
              只有 <span className="mono">light</span> 是伤害值。因此「各技能伤害占比」只能算到普攻这一项。
            </Callout>
          </Panel>
        </>
      ) : (
        <>
          <Panel title="筛选">
            <div className="form-grid">
              <Field label="指标">
                <select value={metric} onChange={(e) => setMetric(e.target.value as MetricKey)}>
                  {METRICS.map((m) => (
                    <option key={m.key} value={m.key}>
                      {m.label}
                    </option>
                  ))}
                </select>
              </Field>
              <Field label="分组方式">
                <select value={groupBy} onChange={(e) => setGroupBy(e.target.value as typeof groupBy)}>
                  <option value="preset">按构筑（预设）</option>
                  <option value="mode">按操作策略</option>
                  <option value="seed">按随机种子</option>
                  <option value="version">按数据版本</option>
                </select>
              </Field>
              <Field label="数据版本">
                <select value={versionFilter} onChange={(e) => setVersionFilter(e.target.value)}>
                  <option value="all">全部（{versions.length}）</option>
                  {versions.map((v) => (
                    <option key={v} value={v}>{v}</option>
                  ))}
                </select>
              </Field>
              <Field label="构筑（预设）">
                <select value={presetFilter} onChange={(e) => setPresetFilter(e.target.value)}>
                  <option value="all">全部</option>
                  {PRESET_BASELINE.map((p) => (
                    <option key={p.preset} value={String(p.preset)}>
                      {p.preset} {p.name}
                    </option>
                  ))}
                </select>
              </Field>
              <Field label="门派">
                <select value={schoolFilter} onChange={(e) => setSchoolFilter(e.target.value as typeof schoolFilter)}>
                  <option value="all">全部</option>
                  {Object.entries(SCHOOL_NAME).map(([k, v]) => (
                    <option key={k} value={k}>{v}</option>
                  ))}
                </select>
              </Field>
              <Field label="操作策略">
                <select value={modeFilter} onChange={(e) => setModeFilter(e.target.value)}>
                  <option value="all">全部</option>
                  {MODE_BASELINE.map((m) => (
                    <option key={m.mode} value={String(m.mode)}>
                      {m.mode} {m.name}
                    </option>
                  ))}
                </select>
              </Field>
              <Field label="随机种子">
                <select value={seedFilter} onChange={(e) => setSeedFilter(e.target.value)}>
                  <option value="all">全部（{seeds.length}）</option>
                  {seeds.map((s) => (
                    <option key={s} value={String(s)}>{s}</option>
                  ))}
                </select>
              </Field>
              <Field label="敌群">
                <select value={packFilter} onChange={(e) => setPackFilter(e.target.value)}>
                  <option value="all">全部</option>
                  {packs.map((p) => (
                    <option key={p} value={p}>{p}</option>
                  ))}
                </select>
              </Field>
              <Field label="敌人数下限（0 = 不限）">
                <input type="number" value={minEnemies} onChange={(e) => setMinEnemies(Number(e.target.value))} />
              </Field>
              <Field label="敌人数上限（0 = 不限）">
                <input type="number" value={maxEnemies} onChange={(e) => setMaxEnemies(Number(e.target.value))} />
              </Field>
            </div>
            <div className="row" style={{ marginTop: 8 }}>
              <span className="muted">
                筛选后 <span className="num">{filtered.length}</span> / {trials.length} 条记录
              </span>
              <span className="grow" />
              <button
                className="small ghost"
                onClick={() => {
                  setVersionFilter('all');
                  setPresetFilter('all');
                  setSchoolFilter('all');
                  setModeFilter('all');
                  setSeedFilter('all');
                  setPackFilter('all');
                  setMinEnemies(0);
                  setMaxEnemies(0);
                }}
              >
                清除筛选
              </button>
            </div>
          </Panel>

          <StatRow>
            <Stat label="记录数" value={filtered.length} note={`真实 ${realCount} · 夹具 ${fixtureCount}`} />
            <Stat label={`${metricDef.label} 均值`} value={fmt(summary.mean)} note={metricDef.unit} />
            <Stat label="中位数 P50" value={fmt(summary.p50)} />
            <Stat label="P95" value={fmt(summary.p95)} />
            <Stat label="P99" value={fmt(summary.p99)} />
            <Stat label="标准差" value={fmt(summary.std)} />
            <Stat
              label="成功率"
              value={filtered.length ? `${((filtered.filter((r) => r.clear > 0).length / filtered.length) * 100).toFixed(1)}%` : '—'}
              note="clear > 0"
            />
            <Stat
              label="平均有效伤害"
              value={fmt(mean(filtered.map((r) => r.damage)))}
            />
          </StatRow>

          <Callout kind="info">
            <strong>统计说明。</strong>样本 {summary.n} 条。指标「{metricDef.label}」：{metricDef.note}
            {anomalies.missingFields.length > 0 && ` 数据缺失：${anomalies.missingFields.join('、')}。`}
            {' '}分位数使用线性插值（与 R type 7 一致）。
          </Callout>

          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(360px, 1fr))', gap: 12 }}>
            {histogramChart && (
              <Panel title={`${metricDef.label}分布`}>
                <EChart option={histogramChart} height={240} />
              </Panel>
            )}
            {groupChart && (
              <Panel title={`按${groupBy === 'preset' ? '构筑' : groupBy === 'mode' ? '策略' : groupBy === 'seed' ? '种子' : '版本'}对照`}>
                <EChart option={groupChart} height={240} />
              </Panel>
            )}
          </div>

          <Panel title="分组统计">
            <div style={{ overflowX: 'auto' }}>
              <table className="data">
                <thead>
                  <tr>
                    <th>分组</th>
                    <th className="num">记录数</th>
                    <th className="num">有效样本</th>
                    <th className="num">已清场</th>
                    <th className="num">成功率</th>
                    <th className="num">均值</th>
                    <th className="num">标准差</th>
                    <th className="num">P50</th>
                    <th className="num">P95</th>
                    <th className="num">P99</th>
                    <th className="num">最小</th>
                    <th className="num">最大</th>
                    <th style={{ width: 70 }}>对照</th>
                  </tr>
                </thead>
                <tbody>
                  {groupStats.map((g) => (
                    <tr key={g.name}>
                      <td>{g.name}</td>
                      <td className="num">{g.totalN}</td>
                      <td className="num">{g.n}</td>
                      <td className="num">{g.clearedN}</td>
                      <td className="num">{Number.isFinite(g.successRate) ? `${(g.successRate * 100).toFixed(0)}%` : '—'}</td>
                      <td className="num">{fmt(g.mean)}</td>
                      <td className="num">{fmt(g.std)}</td>
                      <td className="num">{fmt(g.p50)}</td>
                      <td className="num">{fmt(g.p95)}</td>
                      <td className="num">{fmt(g.p99)}</td>
                      <td className="num">{fmt(g.min)}</td>
                      <td className="num">{fmt(g.max)}</td>
                      <td>
                        <input
                          type="checkbox"
                          checked={compareGroups.includes(g.name)}
                          onChange={(e) => {
                            if (e.target.checked) setCompareGroups([...compareGroups, g.name]);
                            else setCompareGroups(compareGroups.filter((x) => x !== g.name));
                          }}
                        />
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <div className="muted" style={{ marginTop: 6, fontSize: 11 }}>
              勾选两行可进行配对比较。P95 / P99 在样本量小于 20 时不可靠，请结合样本数判断。
            </div>
          </Panel>

          {compareResult && (
            <Panel title={`并排对照：${compareResult.a.name} vs ${compareResult.b.name}`}>
              {compareResult.paired ? (
                <>
                  <div className="stat-row">
                    <Stat label="配对样本" value={compareResult.paired.n} note="按（种子, 预设）对齐" />
                    <Stat label="平均差值" value={fmt(compareResult.paired.meanDiff)} note={`${compareResult.a.name} − ${compareResult.b.name}`} />
                    <Stat label="差值标准差" value={fmt(compareResult.paired.stdDiff)} />
                    <Stat
                      label="95% 置信区间"
                      value={`[${fmt(compareResult.paired.ci.lower)}, ${fmt(compareResult.paired.ci.upper)}]`}
                      note="自助法百分位"
                    />
                    <Stat
                      label={compareResult.paired.lowerIsBetter ? 'A 更快' : 'A 更高'}
                      value={compareResult.paired.aBetter}
                      note={`B ${compareResult.paired.lowerIsBetter ? '更快' : '更高'} ${compareResult.paired.bBetter} · 持平 ${compareResult.paired.ties}`}
                    />
                  </div>
                  <Callout kind="info">
                    <strong>统计方法：</strong>按（种子, 预设）配对后计算差值，置信区间使用非参数自助法
                    （{compareResult.paired.ci.resamples} 次重采样，百分位法）。
                    配对能减少种子间差异带来的噪声。
                    <div style={{ marginTop: 4 }}>
                      <strong>可能的偏差：</strong>
                      {metricDef.key === 'clear' ? '未清场记录不参与配对，可能造成选择性偏差。' : ''}
                      样本量小时置信区间会很宽。
                    </div>
                  </Callout>
                </>
              ) : (
                <Empty>两组之间没有足够的可配对样本（按种子与预设对齐后不足 2 组）。</Empty>
              )}
            </Panel>
          )}

          <Panel title="不同随机种子的结果差异">
            <SeedVariance records={filtered} />
          </Panel>

          <Panel title="组合技首次触发时间 / 承伤 / 积压">
            <div className="muted">
              {anomalies.missingFields.length === 0 ? (
                '数据中包含这些字段。'
              ) : (
                <>
                  当前数据<strong>缺少</strong>：{anomalies.missingFields.join('、')}。
                  这些指标需要游戏侧扩展日志输出后才能分析。
                  <div style={{ marginTop: 4 }}>
                    现有 INK TRIAL 日志只导出：种子、帧数、预设、策略、击杀、战斗秒数、清场秒数、总伤害、普攻伤害、重击次数、飞剑次数。
                  </div>
                </>
              )}
            </div>
          </Panel>

          <Panel title={`异常检测（${anomalies.anomalies.length}）`}>
            <div className="muted" style={{ marginBottom: 8 }}>{anomalies.dataNote}</div>
            {anomalies.anomalies.length === 0 ? (
              <Empty>当前筛选范围内没有检测到异常。</Empty>
            ) : (
              anomalies.anomalies.map((a) => (
                <div key={a.id} className={`callout ${a.severity === 'high' ? 'err' : a.severity === 'medium' ? 'warn' : 'info'}`}>
                  <div className="row wrap">
                    <span className={`tag ${a.severity === 'high' ? 'err' : a.severity === 'medium' ? 'warn' : 'info'}`}>
                      {a.severity === 'high' ? '高' : a.severity === 'medium' ? '中' : '低'}
                    </span>
                    <span className="tag">{ANOMALY_NAME[a.kind]}</span>
                    <strong>{a.title}</strong>
                  </div>
                  <div style={{ marginTop: 4 }}>{a.detail}</div>
                  <div className="dim" style={{ marginTop: 4 }}>
                    <div>样本数量：{a.sampleSize}</div>
                    <div>测试条件：{a.conditions}</div>
                    <div>数据缺失：{a.missing}</div>
                    <div>统计方法：{a.method}</div>
                    <div>可能的偏差：{a.bias}</div>
                    <div>复现条件：{a.reproduction}</div>
                  </div>
                </div>
              ))
            )}
          </Panel>

          <Panel title={`导入批次（${batches.length}）`} tight>
            <table className="data">
              <thead>
                <tr>
                  <th>文件</th>
                  <th style={{ width: 90 }}>格式</th>
                  <th style={{ width: 120 }}>数据版本</th>
                  <th className="num" style={{ width: 80 }}>记录</th>
                  <th className="num" style={{ width: 80 }}>失败行</th>
                  <th className="num" style={{ width: 80 }}>警告</th>
                  <th style={{ width: 80 }}>类型</th>
                  <th style={{ width: 150 }}>导入时间</th>
                  <th style={{ width: 70 }}>操作</th>
                </tr>
              </thead>
              <tbody>
                {batches.map((b) => (
                  <tr key={b.id}>
                    <td className="ellipsis" style={{ maxWidth: 260 }} title={b.fileName}>{b.fileName}</td>
                    <td>{b.format}</td>
                    <td className="mono">{b.dataVersion}</td>
                    <td className="num">{b.recordCount}</td>
                    <td className="num">{b.errorLines}</td>
                    <td className="num">{b.warnings.length}</td>
                    <td>{b.isFixture ? <span className="tag warn">测试数据</span> : <span className="tag ok">真实</span>}</td>
                    <td className="num">{new Date(b.importedAt).toLocaleString('zh-CN')}</td>
                    <td>
                      <button className="small ghost" onClick={() => removeBatch(b.id)}>移除</button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </Panel>

          {lastFailures.length > 0 && (
            <Panel title={`最近一次导入的失败行（${lastFailures.length}）`}>
              <div className="muted" style={{ marginBottom: 6 }}>
                这些行被跳过，其余数据正常导入。
              </div>
              {lastFailures.slice(0, 20).map((f, i) => (
                <div className="issue" key={i}>
                  <span className="tag err">行 {f.line}</span>
                  <div>
                    <div className="msg">{f.reason}</div>
                    <div className="meta">{f.text}</div>
                  </div>
                </div>
              ))}
            </Panel>
          )}
        </>
      )}

      {showImport && <ImportDialog onClose={() => setShowImport(false)} onFiles={handleFiles} />}

      {confirmClear && (
        <ConfirmDialog
          title="清空全部导入数据"
          message="这会移除所有导入的模拟记录和批次。配置内容不受影响。此操作不可撤销。"
          confirmLabel="清空"
          onConfirm={() => {
            clearAllTrials();
            setConfirmClear(false);
          }}
          onCancel={() => setConfirmClear(false)}
        />
      )}
    </div>
  );
}

function round(v: number): number {
  return Number.isFinite(v) ? Math.round(v * 100) / 100 : 0;
}

function fmt(v: number): string {
  if (!Number.isFinite(v)) return '—';
  return Math.abs(v) >= 1000 ? v.toFixed(0) : v.toFixed(2);
}

/* ───── 种子差异 ───── */
function SeedVariance({ records }: { records: TrialRecord[] }) {
  const bySeed = useMemo(() => {
    const cleared = records.filter((r) => r.clear > 0);
    const map = new Map<number, number[]>();
    for (const r of cleared) {
      const list = map.get(r.seed);
      if (list) list.push(r.clear);
      else map.set(r.seed, [r.clear]);
    }
    return Array.from(map.entries())
      .map(([seed, vals]) => ({ seed, n: vals.length, mean: mean(vals), median: quantile(vals, 0.5), std: stdDev(vals) }))
      .sort((a, b) => a.seed - b.seed);
  }, [records]);

  const chart = useMemo(() => {
    if (bySeed.length === 0) return null;
    return {
      ...CHART_BASE,
      grid: { left: 56, right: 18, top: 30, bottom: 44 },
      tooltip: { ...CHART_BASE.tooltip, trigger: 'axis' as const },
      legend: { ...CHART_BASE.legend, data: ['均值', '中位数'] },
      xAxis: {
        type: 'category' as const,
        data: bySeed.map((s) => String(s.seed)),
        axisLine: AXIS_LINE,
        axisLabel: { ...AXIS_LABEL, rotate: 20, fontSize: 10 },
      },
      yAxis: { type: 'value' as const, name: '清场秒数', axisLine: AXIS_LINE, axisLabel: AXIS_LABEL, splitLine: SPLIT_LINE },
      series: [
        { name: '均值', type: 'bar' as const, barWidth: 14, data: bySeed.map((s) => round(s.mean)), itemStyle: { color: SERIES_COLORS[0] } },
        { name: '中位数', type: 'bar' as const, barWidth: 14, data: bySeed.map((s) => round(s.median)), itemStyle: { color: SERIES_COLORS[1] } },
      ],
    };
  }, [bySeed]);

  if (bySeed.length === 0) return <Empty>没有已清场的记录。</Empty>;

  const allVals = records.filter((r) => r.clear > 0).map((r) => r.clear);
  const ci = bootstrapCI(allVals, { resamples: 2000, seed: 20261218 });

  return (
    <div>
      {chart && <EChart option={chart} height={230} />}
      <div className="stat-row" style={{ marginTop: 8 }}>
        <Stat label="种子数" value={bySeed.length} />
        <Stat label="已清场样本" value={allVals.length} />
        <Stat label="95% 置信区间" value={`[${fmt(ci.lower)}, ${fmt(ci.upper)}]`} note={`自助法 ${ci.resamples} 次`} />
      </div>
      <div className="muted" style={{ marginTop: 8, fontSize: 11 }}>
        置信区间使用非参数自助法（百分位法），因为清场时间分布通常偏态，正态假设不可靠。
        随机数种子固定为 20261218，结果可复现。
      </div>
    </div>
  );
}

/* ───── 导入对话框 ───── */
function ImportDialog({
  onClose,
  onFiles,
}: {
  onClose: () => void;
  onFiles: (files: FileList | null, isFixture: boolean) => void;
}) {
  const [isFixture, setIsFixture] = useState(false);
  const [mappingText, setMappingText] = useState('');
  const [mappingError, setMappingError] = useState<string | null>(null);

  return (
    <Modal
      title="导入战斗数据"
      onClose={onClose}
      footer={<button onClick={onClose}>关闭</button>}
    >
      <Callout kind="info">
        支持四种格式：<strong>INK TRIAL 日志</strong>（.log / .txt）、<strong>CSV</strong>、<strong>JSON</strong>、<strong>JSONL</strong>。
        格式会根据文件名和内容自动识别。
      </Callout>

      <Callout kind="ok">
        <strong>批量平衡输出（balance schema 2）可以直接导入。</strong>
        拖入 <span className="mono">balance.csv</span> 或 <span className="mono">balance-example.json</span> 即可，
        承伤、空放率、冷却闲置、首次组合技时间等字段会被识别。
        空单元格保持为「没有发生」，不会被填成 0；
        <span className="mono">fixture</span> 列为 1 的行会自动标记为夹具数据。
        汇总文件（balance-summary.json / anomalies.json / run-manifest.json）会被识别并拒绝。
      </Callout>

      <Field label="数据类型">
        <label className="row" style={{ margin: 0 }}>
          <input type="checkbox" checked={isFixture} onChange={(e) => setIsFixture(e.target.checked)} />
          <span style={{ color: 'var(--text-1)' }}>这是测试夹具数据（不是真实游戏运行结果）</span>
        </label>
        <div className="hint">
          勾选后，导入的数据会在所有页面明确标注为「测试数据」，并且不会被当作真实结果使用。
        </div>
      </Field>

      <div className="section-title">选择文件</div>
      <div className="row wrap">
        <label className="btn primary">
          选择文件导入
          <input
            type="file"
            multiple
            accept=".log,.txt,.csv,.json,.jsonl,.ndjson"
            style={{ display: 'none' }}
            onChange={(e) => {
              onFiles(e.target.files, isFixture);
              e.target.value = '';
              onClose();
            }}
          />
        </label>
      </div>

      <div className="section-title">字段映射（可选）</div>
      <Field
        label="源字段名 → 标准字段名"
        hint="每行一条，格式：源字段=标准字段。用于把自定义 CSV 表头映射到标准字段。"
        error={mappingError ?? undefined}
      >
        <textarea
          className="mono"
          placeholder={'seed_value=seed\nbuild_id=preset\nstrategy=mode'}
          value={mappingText}
          onChange={(e) => {
            setMappingText(e.target.value);
            setMappingError(null);
          }}
        />
      </Field>
      <div className="muted" style={{ fontSize: 11 }}>
        标准字段：seed、ticks、preset、mode、kills、seconds、clear、damage、light、heavy、flying、
        packSize、packLabel、gameVersion、taken、deathTime、comboFirstTime、backlogPeak。
        未识别的字段会原样保留在记录的 extra 中。
      </div>
    </Modal>
  );
}

export type { FieldMapping, ImportBatch };
