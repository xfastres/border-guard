/**
 * 战斗数据分析。
 *
 * 设计原则（来自 Owner 的反馈「不能要求用户先理解一堆统计图表」）：
 *   - 没有数据时：只展示一句引导和一个导入按钮，不展示空图表。
 *   - 有数据时：第一层只回答五个问题，条件不充分就明说。
 *   - 详细统计（分位数、置信区间、原始数据）收进「详细数据」标签页。
 *   - 每张图表都有中文标题、单位、样本量、适用条件和简明解读。
 */

import React, { useMemo, useState } from 'react';
import type { ImportBatch, TrialRecord } from '../types/domain';
import { useLab } from '../store/useLab';
import { parseAny, toCsv, type FieldMapping } from '../lib/parsers';
import { detectAnomalies, ANOMALY_NAME } from '../lib/anomaly';
import { deriveConclusions, presetStats, strategyStats, type Conclusion } from '../lib/conclusions';
import {
  goalSummary,
  isComparableForTimeRanking,
  metricDef,
  METRICS,
  validValues,
  validityBreakdown,
  describeValidity,
  type MetricKey,
} from '../lib/metrics';
import { buildPairs, DIMENSION_LABEL, type CompareDimension } from '../lib/pairing';
import { bootstrapCI, histogram, pairedCompare, summarize } from '../lib/stats';
import {
  Callout,
  ConfirmDialog,
  Empty,
  Modal,
  Panel,
  Stat,
  StatRow,
  Tag,
  downloadText,
} from '../components/ui';
import { AXIS_LABEL, AXIS_LINE, CHART_BASE, EChart, SERIES_COLORS, SPLIT_LINE } from '../components/EChart';
import { TermHelp } from '../components/TermHelp';

type Tab = 'conclusions' | 'import' | 'compare' | 'anomalies' | 'detail';

const fmt = (v: number, digits = 2): string => (Number.isFinite(v) ? v.toFixed(digits) : '—');
const pct = (v: number): string => (Number.isFinite(v) ? `${(v * 100).toFixed(1)}%` : '—');

export function AnalyticsModule({ initialTab = 'conclusions' }: { initialTab?: Tab } = {}) {
  const trials = useLab((s) => s.trials);
  const batches = useLab((s) => s.batches);
  const addImport = useLab((s) => s.addImport);
  const removeBatch = useLab((s) => s.removeBatch);
  const clearAllTrials = useLab((s) => s.clearAllTrials);
  const markFixture = useLab((s) => s.markFixture);

  const [activeTab, setActiveTab] = useState<Tab>(initialTab);
  const [showImport, setShowImport] = useState(false);
  const [confirmClear, setConfirmClear] = useState(false);
  const [lastFailures, setLastFailures] = useState<{ line: number; text: string; reason: string }[]>([]);
  const [importNotice, setImportNotice] = useState<string | null>(null);

  const fixtureCount = trials.filter((t) => t.isFixture).length;

  const handleFiles = async (files: FileList | null, isFixture: boolean) => {
    if (!files) return;
    let imported = 0;
    let failed = 0;
    const notices: string[] = [];
    for (const file of Array.from(files)) {
      try {
        const text = await file.text();
        const result = parseAny(text, file.name, { isFixture });
        if (result.records.length === 0) {
          failed++;
          const reason = result.batch.warnings[0] ?? '没有找到可导入的战斗记录';
          notices.push(`${file.name}：${reason}`);
          continue;
        }
        addImport(result.batch, result.records);
        imported += result.records.length;
        setLastFailures(result.failures);
        if (result.batch.warnings.length > 0) {
          notices.push(`${file.name}：${result.batch.warnings.slice(0, 2).join('；')}`);
        }
      } catch (e) {
        failed++;
        notices.push(`${file.name}：读取失败（${(e as Error).message}）`);
      }
    }
    setImportNotice(
      [
        imported > 0 ? `成功导入 ${imported} 条记录。` : '',
        failed > 0 ? `${failed} 个文件没有导入。` : '',
        ...notices,
      ]
        .filter(Boolean)
        .join(' '),
    );
    if (imported > 0) setActiveTab('conclusions');
  };

  /* ───── 没有数据时的引导 ───── */
  if (trials.length === 0) {
    return (
      <div className="analytics-empty">
        <h1>战斗分析</h1>
        <p className="lead">导入一次战斗测试结果，看看不同流派的表现。</p>
        <button className="primary large" onClick={() => setShowImport(true)}>
          导入测试结果
        </button>
        <p className="muted" style={{ marginTop: 16 }}>
          支持的文件：批量平衡输出（balance.csv）、INK TRIAL 日志（.log）、CSV、JSON。
          文件来自游戏的自动化测试，在 GitHub Actions 的构建产物里可以下载。
        </p>
        {importNotice && <Callout kind="warn">{importNotice}</Callout>}
        {showImport && <ImportDialog onClose={() => setShowImport(false)} onFiles={handleFiles} />}
      </div>
    );
  }

  return (
    <div>
      {fixtureCount > 0 && (
        <Callout kind="warn">
          <strong>当前包含 {fixtureCount} 条测试夹具数据。</strong>
          夹具用于验证分析工具本身，<strong>不是真实游戏运行结果</strong>，不能用于设计结论。
          <button className="small" style={{ marginLeft: 8 }} onClick={() => markFixture(false)}>
            全部标记为真实数据
          </button>
        </Callout>
      )}

      {importNotice && (
        <Callout kind={importNotice.includes('没有导入') ? 'warn' : 'ok'}>{importNotice}</Callout>
      )}

      {activeTab === 'conclusions' && <ConclusionsTab records={trials} onGo={setActiveTab} />}
      {activeTab === 'import' && (
        <ImportTab
          batches={batches}
          trials={trials}
          onImport={() => setShowImport(true)}
          onRemove={removeBatch}
          onClear={() => setConfirmClear(true)}
          lastFailures={lastFailures}
        />
      )}
      {activeTab === 'compare' && <CompareTab records={trials} />}
      {activeTab === 'anomalies' && <AnomaliesTab records={trials} />}
      {activeTab === 'detail' && <DetailTab records={trials} />}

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

/* ───────────────────────── 结论（默认页） ───────────────────────── */

function ConclusionsTab({ records, onGo }: { records: TrialRecord[]; onGo: (t: Tab) => void }) {
  const conclusions = useMemo(() => deriveConclusions(records), [records]);
  const goals = useMemo(() => goalSummary(records), [records]);
  const presets = useMemo(() => presetStats(records), [records]);
  const strategies = useMemo(() => strategyStats(records), [records]);

  const presetChart = useMemo(() => {
    const rows = presets.filter((p) => p.successN > 0);
    if (rows.length < 2) return null;
    return {
      ...CHART_BASE,
      grid: { left: 56, right: 18, top: 34, bottom: 48 },
      tooltip: { ...CHART_BASE.tooltip, trigger: 'axis' as const },
      xAxis: {
        type: 'category' as const,
        data: rows.map((r) => r.name),
        axisLine: AXIS_LINE,
        axisLabel: { ...AXIS_LABEL, fontSize: 11 },
      },
      yAxis: {
        type: 'value' as const,
        name: '秒（越低越好）',
        axisLine: AXIS_LINE,
        axisLabel: AXIS_LABEL,
        splitLine: SPLIT_LINE,
      },
      series: [
        {
          name: '平均清场时间',
          type: 'bar' as const,
          barWidth: 28,
          data: rows.map((r) => Number(r.meanTime.toFixed(2))),
          itemStyle: { color: SERIES_COLORS[0], borderRadius: [3, 3, 0, 0] },
        },
      ],
    };
  }, [presets]);

  const strategyChart = useMemo(() => {
    const rows = strategies.filter((s) => s.n > 0);
    if (rows.length < 2) return null;
    return {
      ...CHART_BASE,
      grid: { left: 56, right: 18, top: 34, bottom: 48 },
      tooltip: { ...CHART_BASE.tooltip, trigger: 'axis' as const },
      xAxis: {
        type: 'category' as const,
        data: rows.map((r) => r.name),
        axisLine: AXIS_LINE,
        axisLabel: { ...AXIS_LABEL, fontSize: 11, rotate: rows.length > 5 ? 20 : 0 },
      },
      yAxis: {
        type: 'value' as const,
        name: '成功率（越高越好）',
        axisLine: AXIS_LINE,
        axisLabel: {
          ...AXIS_LABEL,
          formatter: (v: number) => `${Math.round(v * 100)}%`,
        },
        splitLine: SPLIT_LINE,
      },
      series: [
        {
          name: '清场成功率',
          type: 'bar' as const,
          barWidth: 28,
          data: rows.map((r) => Number(r.successRate.toFixed(4))),
          itemStyle: { color: SERIES_COLORS[4], borderRadius: [3, 3, 0, 0] },
        },
      ],
    };
  }, [strategies]);

  return (
    <div>
      <div className="page-head">
        <div>
          <h1>分析结论</h1>
          <p className="desc">先看结论。每条结论下面都有依据、样本量和适用条件。</p>
        </div>
      </div>

      <StatRow>
        <Stat label="总对局数" value={records.length} />
        <Stat
          label="清场成功率"
          value={pct(goals.clear.successRate)}
          note={`${goals.clear.successN} / ${goals.clear.n} 局`}
        />
        <Stat
          label="首领击杀率"
          value={goals.boss.n > 0 ? pct(goals.boss.successRate) : '无样本'}
          note={goals.boss.n > 0 ? `${goals.boss.successN} / ${goals.boss.n} 局` : '缺少首领场景'}
        />
        <Stat
          label="生存成功率"
          value={goals.survive.n > 0 ? pct(goals.survive.successRate) : '无样本'}
          note={goals.survive.n > 0 ? `${goals.survive.successN} / ${goals.survive.n} 局` : '缺少生存场景'}
        />
        <Stat label="阵亡率" value={pct(goals.deathRate)} />
        <Stat label="超时率" value={pct(goals.timeoutRate)} />
      </StatRow>

      <div className="conclusion-list">
        {conclusions.map((c) => (
          <ConclusionCard key={c.id} c={c} onGo={onGo} />
        ))}
      </div>

      <div className="chart-pair">
        {presetChart && (
          <Panel title="构筑表现对比">
            <EChart option={presetChart} height={230} />
            <p className="chart-note">
              只统计清场成功的对局，共 {presets.reduce((s, p) => s + p.successN, 0)} 局。
              失败的局不参与用时计算。柱子越矮说明清场越快。
            </p>
          </Panel>
        )}
        {strategyChart && (
          <Panel title="操作策略对比">
            <EChart option={strategyChart} height={230} />
            <p className="chart-note">
              共 {strategies.reduce((s, p) => s + p.n, 0)} 局。柱子越高说明成功率越高。
            </p>
          </Panel>
        )}
      </div>
    </div>
  );
}

function ConclusionCard({ c, onGo }: { c: Conclusion; onGo: (t: Tab) => void }) {
  const [showBasis, setShowBasis] = useState(false);
  const kindLabel = c.kind === 'answer' ? '有结论' : c.kind === 'warning' ? '需注意' : '数据不足';
  return (
    <div className={`conclusion ${c.kind}`}>
      <div className="conclusion-head">
        <span className="conclusion-q">{c.question}</span>
        <Tag kind={c.kind === 'answer' ? 'ok' : c.kind === 'warning' ? 'warn' : ''}>{kindLabel}</Tag>
      </div>
      <div className="conclusion-a">{c.answer}</div>
      <div className="conclusion-meta">
        样本 {c.sampleSize} 局 · {c.conditions}
      </div>

      {showBasis && (
        <div className="conclusion-basis">
          <div>{c.basis}</div>
          {c.suggestions.length > 0 && (
            <div style={{ marginTop: 6 }}>
              <strong>建议进一步测试：</strong>
              <ul>
                {c.suggestions.map((s, i) => (
                  <li key={i}>{s}</li>
                ))}
              </ul>
            </div>
          )}
        </div>
      )}

      <div className="conclusion-actions">
        <button className="small ghost" onClick={() => setShowBasis((v) => !v)}>
          {showBasis ? '收起依据' : '查看依据'}
        </button>
        {c.links.map((l) => (
          <button key={l.target} className="small ghost" onClick={() => onGo(l.target)}>
            {l.label}
          </button>
        ))}
      </div>
    </div>
  );
}

/* ───────────────────────── 构筑对比 ───────────────────────── */

function CompareTab({ records }: { records: TrialRecord[] }) {
  const [dimension, setDimension] = useState<CompareDimension>('preset');
  const [metric, setMetric] = useState<MetricKey>('clear');
  const [groupA, setGroupA] = useState<string>('');
  const [groupB, setGroupB] = useState<string>('');

  const groups = useMemo(() => {
    const map = new Map<string, TrialRecord[]>();
    for (const r of records) {
      let key: string;
      switch (dimension) {
        case 'preset':
          key = String(r.preset);
          break;
        case 'strategy':
          key = r.strategy ?? r.modeName;
          break;
        case 'version':
          key = r.dataVersion;
          break;
        case 'scene':
          key = r.scene ?? r.packLabel;
          break;
      }
      const list = map.get(key);
      if (list) list.push(r);
      else map.set(key, [r]);
    }
    return map;
  }, [records, dimension]);

  const labelOf = (key: string): string => {
    if (dimension === 'preset') {
      const sample = groups.get(key)?.[0];
      return sample ? `${key} ${sample.presetName}` : key;
    }
    return key;
  };

  const keys = Array.from(groups.keys()).sort();

  const result = useMemo(() => {
    if (!groupA || !groupB || groupA === groupB) return null;
    const a = groups.get(groupA) ?? [];
    const b = groups.get(groupB) ?? [];
    return buildPairs(a, b, metric, dimension);
  }, [groups, groupA, groupB, metric, dimension]);

  const cmp = useMemo(() => {
    if (!result || !result.usable) return null;
    return pairedCompare(result.a, result.b, {
      lowerIsBetter: metricDef(metric).lowerIsBetter,
      seed: 20261218,
    });
  }, [result, metric]);

  return (
    <div>
      <div className="page-head">
        <div>
          <h1>构筑对比</h1>
          <p className="desc">
            在相同实验条件下比较两组设计。只有随机种子、场景等条件都一致时，差异才可能来自设计本身。
          </p>
        </div>
      </div>

      <Panel title="比较设置">
        <div className="form-grid">
          <label className="field">
            <span className="field-label">比较什么</span>
            <select
              value={dimension}
              onChange={(e) => {
                setDimension(e.target.value as CompareDimension);
                setGroupA('');
                setGroupB('');
              }}
            >
              {(Object.keys(DIMENSION_LABEL) as CompareDimension[]).map((d) => (
                <option key={d} value={d}>{DIMENSION_LABEL[d]}</option>
              ))}
            </select>
          </label>
          <label className="field">
            <span className="field-label">比较指标</span>
            <select value={metric} onChange={(e) => setMetric(e.target.value as MetricKey)}>
              {METRICS.map((m) => (
                <option key={m.key} value={m.key}>{m.label}</option>
              ))}
            </select>
          </label>
          <label className="field">
            <span className="field-label">A 组</span>
            <select value={groupA} onChange={(e) => setGroupA(e.target.value)}>
              <option value="">请选择</option>
              {keys.map((k) => (
                <option key={k} value={k}>{labelOf(k)}</option>
              ))}
            </select>
          </label>
          <label className="field">
            <span className="field-label">B 组</span>
            <select value={groupB} onChange={(e) => setGroupB(e.target.value)}>
              <option value="">请选择</option>
              {keys.map((k) => (
                <option key={k} value={k}>{labelOf(k)}</option>
              ))}
            </select>
          </label>
        </div>

        {result && (
          <Callout kind="info">
            <strong>当前比较条件：</strong>
            {result.conditions.join('、')}，只让{DIMENSION_LABEL[dimension].replace('不同', '')}不同。
            <div style={{ marginTop: 4 }}>{result.plan.rationale}</div>
          </Callout>
        )}
      </Panel>

      {!groupA || !groupB ? (
        <Empty>选择 A 组和 B 组后显示比较结果。</Empty>
      ) : groupA === groupB ? (
        <Empty>A 组和 B 组不能相同。</Empty>
      ) : !result ? null : (
        <>
          <StatRow>
            <Stat label="A 组原始样本" value={result.rawA} />
            <Stat label="B 组原始样本" value={result.rawB} />
            <Stat
              label={<TermHelp term="pairing" label="有效配对" />}
              value={result.pairs}
              note="双方条件完全一致的样本对"
            />
            <Stat label="A 组未配对" value={result.unpairedA} />
            <Stat label="B 组未配对" value={result.unpairedB} />
            <Stat label="重复样本排除" value={result.duplicateExcluded} />
          </StatRow>

          {result.exclusions.length > 0 && (
            <Panel title="排除原因">
              <table className="data">
                <thead>
                  <tr>
                    <th>原因</th>
                    <th className="num">数量</th>
                  </tr>
                </thead>
                <tbody>
                  {result.exclusions.map((e, i) => (
                    <tr key={i}>
                      <td>{e.reason}</td>
                      <td className="num">{e.count}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </Panel>
          )}

          {(result.duplicatesA.length > 0 || result.duplicatesB.length > 0) && (
            <Callout kind="warn">
              <strong>发现重复样本。</strong>
              同一实验条件运行了多次，无法确定该用哪一条，这些样本已全部排除。
              {result.duplicatesA.length > 0 && <div>A 组：{result.duplicatesA.length} 组重复</div>}
              {result.duplicatesB.length > 0 && <div>B 组：{result.duplicatesB.length} 组重复</div>}
            </Callout>
          )}

          {result.selectionBias && (
            <Callout kind="warn">
              <strong>
                <TermHelp term="selectionbias" label="选择性偏差" />：
              </strong>
              {result.selectionBias}
            </Callout>
          )}

          {!result.usable ? (
            <Callout kind="err">
              <strong>无法进行比较。</strong>
              {result.unusableReason}
            </Callout>
          ) : cmp ? (
            <Panel title="配对比较结果">
              <StatRow>
                <Stat label="配对样本" value={cmp.n} />
                <Stat
                  label="平均差值"
                  value={fmt(cmp.meanDiff)}
                  note={`A − B（${metricDef(metric).unit}）`}
                />
                <Stat
                  label="95% 置信区间"
                  value={`[${fmt(cmp.ci.lower)}, ${fmt(cmp.ci.upper)}]`}
                  note={cmp.ci.lower > 0 || cmp.ci.upper < 0 ? '不跨 0，差异可靠' : '跨过 0，差异可能只是波动'}
                />
                <Stat
                  label={cmp.lowerIsBetter ? 'A 更快' : 'A 更高'}
                  value={cmp.aBetter}
                  note={`B ${cmp.lowerIsBetter ? '更快' : '更高'} ${cmp.bBetter} · 持平 ${cmp.ties}`}
                />
              </StatRow>
              <p className="muted">
                配对能消除种子之间的差异。置信区间用自助法（{cmp.ci.resamples} 次重采样）计算，
                因为清场时间分布通常偏态，正态假设不可靠。区间跨过 0 说明差异可能只是随机波动。
              </p>
            </Panel>
          ) : null}
        </>
      )}
    </div>
  );
}

/* ───────────────────────── 异常样本 ───────────────────────── */

function AnomaliesTab({ records }: { records: TrialRecord[] }) {
  const report = useMemo(() => detectAnomalies(records), [records]);
  return (
    <div>
      <div className="page-head">
        <div>
          <h1>异常样本</h1>
          <p className="desc">自动检测到的可疑情况。每条都写明样本量、条件、方法和可能的偏差。</p>
        </div>
      </div>
      <p className="muted">{report.dataNote}</p>
      {report.anomalies.length === 0 ? (
        <Empty>当前数据没有检测到异常。</Empty>
      ) : (
        report.anomalies.map((a) => (
          <div
            key={a.id}
            className={`callout ${a.severity === 'high' ? 'err' : a.severity === 'medium' ? 'warn' : 'info'}`}
          >
            <div className="row wrap">
              <span className={`tag ${a.severity === 'high' ? 'err' : a.severity === 'medium' ? 'warn' : 'info'}`}>
                {a.severity === 'high' ? '高' : a.severity === 'medium' ? '中' : '低'}
              </span>
              <span className="tag">{ANOMALY_NAME[a.kind]}</span>
              <strong>{a.title}</strong>
            </div>
            <div style={{ marginTop: 4 }}>{a.detail}</div>
            <div className="dim" style={{ marginTop: 4, fontSize: 12 }}>
              <div>样本数量：{a.sampleSize}</div>
              <div>测试条件：{a.conditions}</div>
              <div>统计方法：{a.method}</div>
              <div>可能的偏差：{a.bias}</div>
            </div>
          </div>
        ))
      )}
    </div>
  );
}

/* ───────────────────────── 详细数据（专家用） ───────────────────────── */

function DetailTab({ records }: { records: TrialRecord[] }) {
  const [metric, setMetric] = useState<MetricKey>('clear');
  const [sceneFilter, setSceneFilter] = useState('all');
  const [showRaw, setShowRaw] = useState(false);

  const scenes = useMemo(() => Array.from(new Set(records.map((r) => r.scene ?? r.packLabel))).sort(), [records]);
  const filtered = useMemo(
    () => (sceneFilter === 'all' ? records : records.filter((r) => (r.scene ?? r.packLabel) === sceneFilter)),
    [records, sceneFilter],
  );

  const def = metricDef(metric);
  const values = useMemo(() => validValues(filtered, metric), [filtered, metric]);
  const summary = useMemo(() => summarize(values), [values]);
  const breakdown = useMemo(() => validityBreakdown(filtered, metric), [filtered, metric]);
  const ci = useMemo(() => bootstrapCI(values, { resamples: 2000, seed: 20261218 }), [values]);

  const histChart = useMemo(() => {
    const bins = histogram(values, 14);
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
      yAxis: {
        type: 'value' as const,
        name: '对局数',
        axisLine: AXIS_LINE,
        axisLabel: AXIS_LABEL,
        splitLine: SPLIT_LINE,
      },
      series: [
        {
          type: 'bar' as const,
          barWidth: '82%',
          data: bins.map((b) => b.count),
          itemStyle: { color: '#7fb4d9', borderRadius: [3, 3, 0, 0] },
        },
      ],
    };
  }, [values]);

  const comparable = isComparableForTimeRanking(filtered);

  return (
    <div>
      <div className="page-head">
        <div>
          <h1>详细数据</h1>
          <p className="desc">分位数、标准差、置信区间与原始记录。给需要核对数字的人看。</p>
        </div>
        <div className="actions">
          <button onClick={() => downloadText('trials.csv', toCsv(records), 'text/csv;charset=utf-8')}>导出 CSV</button>
          <button onClick={() => downloadText('trials.json', JSON.stringify(records, null, 2))}>导出 JSON</button>
        </div>
      </div>

      <Panel title="筛选">
        <div className="form-grid">
          <label className="field">
            <span className="field-label">指标</span>
            <select value={metric} onChange={(e) => setMetric(e.target.value as MetricKey)}>
              {METRICS.map((m) => (
                <option key={m.key} value={m.key}>{m.label}</option>
              ))}
            </select>
          </label>
          <label className="field">
            <span className="field-label">场景</span>
            <select value={sceneFilter} onChange={(e) => setSceneFilter(e.target.value)}>
              <option value="all">全部（{scenes.length}）</option>
              {scenes.map((s) => (
                <option key={s} value={s}>{s}</option>
              ))}
            </select>
          </label>
        </div>
        <p className="muted" style={{ marginTop: 8 }}>{def.plain}</p>
      </Panel>

      {!comparable && metric === 'clear' && (
        <Callout kind="warn">
          <strong>当前筛选范围混合了不同类型的场景。</strong>
          首领战的「击杀用时」和生存战的「存活时长」与清场时间不是一回事，
          混在一起统计没有意义。请在上方按场景筛选。
        </Callout>
      )}

      <Callout kind="info">{describeValidity(breakdown, metric)}</Callout>

      <StatRow>
        <Stat label="有效样本" value={summary.n} note={`共 ${filtered.length} 局`} />
        <Stat label={<TermHelp term="median" label="中位数" />} value={fmt(summary.p50)} />
        <Stat label="均值" value={fmt(summary.mean)} note={def.unit} />
        <Stat label={<TermHelp term="std" label="波动大小" />} value={fmt(summary.std)} />
        <Stat label={<TermHelp term="p95" label="P95" />} value={fmt(summary.p95)} />
        <Stat label={<TermHelp term="p99" label="P99" />} value={fmt(summary.p99)} />
        <Stat label="最小" value={fmt(summary.min)} />
        <Stat label="最大" value={fmt(summary.max)} />
        <Stat
          label={<TermHelp term="ci" label="95% 置信区间" />}
          value={`[${fmt(ci.lower)}, ${fmt(ci.upper)}]`}
          note="自助法"
        />
      </StatRow>

      {summary.n < 20 && (
        <Callout kind="warn">
          有效样本只有 {summary.n} 个。P95 / P99 在样本量小于 20 时不可靠，请结合样本数判断。
        </Callout>
      )}

      {histChart && (
        <Panel title={`${def.label}分布`}>
          <EChart option={histChart} height={240} />
        </Panel>
      )}

      <Panel title="原始记录">
        <button className="small" onClick={() => setShowRaw((v) => !v)}>
          {showRaw ? '收起' : `展开前 ${Math.min(filtered.length, 200)} 条记录`}
        </button>
        {showRaw && (
          <div style={{ overflowX: 'auto', marginTop: 8 }}>
            <table className="data">
              <thead>
                <tr>
                  <th>种子</th>
                  <th>构筑</th>
                  <th>策略</th>
                  <th>场景</th>
                  <th>结局</th>
                  <th className="num">战斗秒数</th>
                  <th className="num">清场秒数</th>
                  <th className="num">击杀</th>
                  <th className="num">伤害</th>
                  <th className="num">承伤</th>
                </tr>
              </thead>
              <tbody>
                {filtered.slice(0, 200).map((r, i) => (
                  <tr key={i}>
                    <td className="num">{r.seed}</td>
                    <td>{r.presetName}</td>
                    <td>{r.strategy ?? r.modeName}</td>
                    <td>{r.scene ?? r.packLabel}</td>
                    <td>{r.end ?? (r.clear > 0 ? 'clear' : '未知')}</td>
                    <td className="num">{fmt(r.seconds)}</td>
                    <td className="num">{r.clear > 0 ? fmt(r.clear) : '—'}</td>
                    <td className="num">{r.kills}</td>
                    <td className="num">{fmt(r.damage, 0)}</td>
                    <td className="num">{typeof r.taken === 'number' ? fmt(r.taken, 0) : '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
            {filtered.length > 200 && (
              <p className="dim">只显示前 200 条，共 {filtered.length} 条。导出 CSV 可查看全部。</p>
            )}
          </div>
        )}
      </Panel>
    </div>
  );
}

/* ───────────────────────── 数据导入 ───────────────────────── */

function ImportTab({
  batches,
  trials,
  onImport,
  onRemove,
  onClear,
  lastFailures,
}: {
  batches: ImportBatch[];
  trials: TrialRecord[];
  onImport: () => void;
  onRemove: (id: string) => void;
  onClear: () => void;
  lastFailures: { line: number; text: string; reason: string }[];
}) {
  return (
    <div>
      <div className="page-head">
        <div>
          <h1>数据导入</h1>
          <p className="desc">已导入 {trials.length} 条记录，来自 {batches.length} 个批次。</p>
        </div>
        <div className="actions">
          <button className="primary" onClick={onImport}>导入测试结果</button>
          <button className="danger" onClick={onClear}>清空全部数据</button>
        </div>
      </div>

      <Panel title={`导入批次（${batches.length}）`} tight>
        <table className="data">
          <thead>
            <tr>
              <th>文件</th>
              <th>格式</th>
              <th>游戏提交</th>
              <th>运行编号</th>
              <th className="num">记录</th>
              <th className="num">失败行</th>
              <th>类型</th>
              <th>导入时间</th>
              <th>操作</th>
            </tr>
          </thead>
          <tbody>
            {batches.map((b) => (
              <tr key={b.id}>
                <td className="ellipsis" style={{ maxWidth: 240 }} title={b.fileName}>{b.fileName}</td>
                <td>{b.format}</td>
                <td className="mono">{b.runIdentity?.gameCommit?.slice(0, 7) ?? '未知'}</td>
                <td className="mono">{b.runIdentity?.actionsRunId ?? '—'}</td>
                <td className="num">{b.recordCount}</td>
                <td className="num">{b.errorLines}</td>
                <td>{b.isFixture ? <span className="tag warn">测试数据</span> : <span className="tag ok">真实</span>}</td>
                <td className="num">{new Date(b.importedAt).toLocaleString('zh-CN')}</td>
                <td>
                  <button className="small ghost" onClick={() => onRemove(b.id)}>移除</button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </Panel>

      {lastFailures.length > 0 && (
        <Panel title={`最近一次导入的失败行（${lastFailures.length}）`}>
          <div className="muted" style={{ marginBottom: 6 }}>这些行被跳过，其余数据正常导入。</div>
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
    </div>
  );
}

/* ───────────────────────── 导入对话框 ───────────────────────── */

function ImportDialog({
  onClose,
  onFiles,
}: {
  onClose: () => void;
  onFiles: (files: FileList | null, isFixture: boolean) => void;
}) {
  const [isFixture, setIsFixture] = useState(false);
  const [dragging, setDragging] = useState(false);

  return (
    <Modal title="导入战斗数据" onClose={onClose} footer={<button onClick={onClose}>关闭</button>}>
      <p style={{ marginTop: 0 }}>
        支持<strong>批量平衡输出</strong>（balance.csv）、<strong>INK TRIAL 日志</strong>（.log / .txt）、
        <strong>CSV</strong>、<strong>JSON</strong>。格式会自动识别。
      </p>

      <div
        className={`dropzone${dragging ? ' active' : ''}`}
        onDragOver={(e) => {
          e.preventDefault();
          setDragging(true);
        }}
        onDragLeave={() => setDragging(false)}
        onDrop={(e) => {
          e.preventDefault();
          setDragging(false);
          onFiles(e.dataTransfer.files, isFixture);
          onClose();
        }}
      >
        <p>把文件拖到这里</p>
        <label className="btn primary">
          或者选择文件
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

      <label className="row" style={{ margin: '12px 0 0' }}>
        <input type="checkbox" checked={isFixture} onChange={(e) => setIsFixture(e.target.checked)} />
        <span>这是测试夹具数据（不是真实游戏运行结果）</span>
      </label>
      <div className="hint">
        勾选后，导入的数据会在所有页面标注为「测试数据」，不会被当作真实结果使用。
      </div>

      <Callout kind="info">
        <strong>怎么拿到这些文件？</strong>
        游戏的自动化测试会在 GitHub Actions 里产出 <span className="mono">balance.csv</span>。
        在仓库的 Actions 页面找到带 <span className="mono">[ink-balance]</span> 的运行，
        下载名为 <span className="mono">ink-balance</span> 的构建产物即可。
      </Callout>
    </Modal>
  );
}

export type { FieldMapping };
