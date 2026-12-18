import React, { useMemo } from 'react';
import { useLab } from '../store/useLab';
import type { ModuleKey } from '../App';
import { validateConfig } from '../lib/validation';
import { analyzeTriggerGraph } from '../lib/triggerGraph';
import { detectAnomalies } from '../lib/anomaly';
import { BASELINE_COMMIT, BASELINE_BRANCH, BASELINE_DATE, NOT_IMPLEMENTED } from '../data/gameBaseline';
import { RARITY_NAME, SCHOOL_NAME, TIER_NAME } from '../types/domain';
import { Callout, Panel, Stat, StatRow, Tag } from '../components/ui';
import { SCHOOL_COLOR, EChart, CHART_BASE, AXIS_LINE, AXIS_LABEL } from '../components/EChart';

export function OverviewModule({ onNavigate }: { onNavigate: (m: ModuleKey) => void }) {
  const config = useLab((s) => s.config);
  const trials = useLab((s) => s.trials);
  const batches = useLab((s) => s.batches);
  const editLog = useLab((s) => s.editLog);

  const validation = useMemo(() => validateConfig(config), [config]);
  const graph = useMemo(() => analyzeTriggerGraph(config.techniques, config.combos), [config]);
  const anomalies = useMemo(() => detectAnomalies(trials), [trials]);

  const rarityCounts = useMemo(() => {
    const map = new Map<string, number>();
    for (const t of config.techniques) map.set(t.rarity, (map.get(t.rarity) ?? 0) + 1);
    return map;
  }, [config.techniques]);

  const schoolCounts = useMemo(() => {
    const map: Record<string, number> = { returnEdge: 0, thunder: 0, lantern: 0 };
    for (const t of config.techniques) {
      for (const s of t.schools) map[s] = (map[s] ?? 0) + 1;
    }
    return map;
  }, [config.techniques]);

  const tierCounts = useMemo(() => {
    const map: Record<string, number> = { normal: 0, elite: 0, boss: 0 };
    for (const e of config.enemies) map[e.tier] = (map[e.tier] ?? 0) + 1;
    return map;
  }, [config.enemies]);

  const schools = new Set(config.techniques.flatMap((t) => t.schools));
  const dangerousCycles = graph.cycles.filter((c) => c.risk === 'dangerous');
  const boundedCycles = graph.cycles.filter((c) => c.risk === 'bounded');
  const safeCycles = graph.cycles.filter((c) => c.risk === 'safe');

  const realTrials = trials.filter((t) => !t.isFixture);
  const fixtureTrials = trials.filter((t) => t.isFixture);

  const schoolChart = useMemo(
    () => ({
      ...CHART_BASE,
      tooltip: { ...CHART_BASE.tooltip, trigger: 'item' as const },
      series: [
        {
          type: 'pie' as const,
          radius: ['46%', '72%'],
          center: ['50%', '52%'],
          avoidLabelOverlap: true,
          itemStyle: { borderColor: '#121821', borderWidth: 2 },
          label: { color: '#a9b6c7', fontSize: 11, formatter: '{b} {c}' },
          labelLine: { lineStyle: { color: '#3d4b60' } },
          data: [
            { name: SCHOOL_NAME.returnEdge, value: schoolCounts.returnEdge, itemStyle: { color: SCHOOL_COLOR.returnEdge } },
            { name: SCHOOL_NAME.thunder, value: schoolCounts.thunder, itemStyle: { color: SCHOOL_COLOR.thunder } },
            { name: SCHOOL_NAME.lantern, value: schoolCounts.lantern, itemStyle: { color: SCHOOL_COLOR.lantern } },
          ],
        },
      ],
    }),
    [schoolCounts],
  );

  const rarityChart = useMemo(() => {
    const order = ['basic', 'advanced', 'dual', 'triple'] as const;
    return {
      ...CHART_BASE,
      grid: { left: 58, right: 20, top: 14, bottom: 26 },
      tooltip: { ...CHART_BASE.tooltip, trigger: 'axis' as const },
      xAxis: { type: 'value' as const, axisLine: AXIS_LINE, axisLabel: AXIS_LABEL, splitLine: { lineStyle: { color: '#232d3c' } } },
      yAxis: {
        type: 'category' as const,
        data: order.map((r) => RARITY_NAME[r]),
        axisLine: AXIS_LINE,
        axisLabel: AXIS_LABEL,
      },
      series: [
        {
          type: 'bar' as const,
          barWidth: 16,
          data: order.map((r) => rarityCounts.get(r) ?? 0),
          itemStyle: { color: '#7fb4d9', borderRadius: [0, 3, 3, 0] },
          label: { show: true, position: 'right' as const, color: '#a9b6c7', fontSize: 11 },
        },
      ],
    };
  }, [rarityCounts]);

  return (
    <div>
      <div className="page-head">
        <div>
          <h1>项目总览</h1>
          <p className="desc">
            以下数字全部来自工作台内的实际配置与实际导入结果，没有生成任何演示数据。
            游戏基线为 <span className="mono">{BASELINE_BRANCH}</span> 分支的{' '}
            <span className="mono">{BASELINE_COMMIT}</span>（{BASELINE_DATE}）。
          </p>
        </div>
      </div>

      <StatRow>
        <Stat label="剑诀总数" value={config.techniques.length} note={`基础 ${rarityCounts.get('basic') ?? 0} · 进阶 ${rarityCounts.get('advanced') ?? 0}`} />
        <Stat label="门派" value={schools.size} note="回锋 / 鸣雷 / 燃灯" />
        <Stat label="组合技" value={config.combos.length} note={`双派 ${rarityCounts.get('dual') ?? 0} · 三派 ${rarityCounts.get('triple') ?? 0}`} />
        <Stat label="敌人种类" value={config.enemies.length} note={`普通 ${tierCounts.normal} · 精英 ${tierCounts.elite} · 首领 ${tierCounts.boss}`} />
        <Stat label="怪潮方案" value={config.timelines.length} note="候选时间轴" />
        <Stat label="构筑方案" value={config.builds.length} note="候选构筑" />
        <Stat label="已导入模拟局数" value={realTrials.length} note={fixtureTrials.length > 0 ? `另有 ${fixtureTrials.length} 条测试夹具` : `${batches.length} 个批次`} />
        <Stat label="配置问题" value={validation.errorCount + validation.warningCount} note={`错误 ${validation.errorCount} · 警告 ${validation.warningCount}`} />
      </StatRow>

      {fixtureTrials.length > 0 && (
        <Callout kind="warn">
          <strong>当前包含 {fixtureTrials.length} 条测试夹具数据。</strong>
          夹具用于验证分析工具本身，不是真实游戏运行结果，不能用于设计结论。
        </Callout>
      )}

      <div className="section-title">内容分布</div>
      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(300px, 1fr))', gap: 12 }}>
        <Panel title="门派分布（按剑诀归属，含组合技重复计数）">
          {config.techniques.length > 0 ? (
            <EChart option={schoolChart} height={210} />
          ) : (
            <div className="empty">暂无剑诀</div>
          )}
        </Panel>
        <Panel title="品质分布">
          {config.techniques.length > 0 ? (
            <EChart option={rarityChart} height={210} />
          ) : (
            <div className="empty">暂无剑诀</div>
          )}
        </Panel>
      </div>

      <div className="section-title">触发链健康度</div>
      <Panel title="循环触发分析">
        <div className="row wrap" style={{ gap: 14 }}>
          <div>
            <span className="tag err">危险循环 {dangerousCycles.length}</span>
          </div>
          <div>
            <span className="tag warn">受限循环 {boundedCycles.length}</span>
          </div>
          <div>
            <span className="tag ok">合法循环 {safeCycles.length}</span>
          </div>
          <div>
            <span className="tag warn">无上限复制 {graph.unboundedCopy.length}</span>
          </div>
          <div>
            <span className="tag err">条件不可满足 {graph.unsatisfiable.length}</span>
          </div>
          <div>
            <span className="tag info">不可达节点 {graph.unreachable.length}</span>
          </div>
        </div>
        <div className="muted" style={{ marginTop: 8, fontSize: 12 }}>
          有冷却、次数限制或消耗约束的循环是合法设计，不会被简单禁止。
          只有环上没有任何约束的循环才标记为危险。
        </div>
        {dangerousCycles.length > 0 && (
          <div style={{ marginTop: 10 }}>
            {dangerousCycles.slice(0, 6).map((c, i) => (
              <div className="callout err" key={i}>
                <strong>{c.labels.join(' → ')}</strong>
                <div>{c.explanation}</div>
                <div className="dim">建议：{c.hint}</div>
              </div>
            ))}
          </div>
        )}
      </Panel>

      <div className="section-title">当前配置存在的问题</div>
      <Panel
        title={`共 ${validation.issues.length} 条`}
        actions={
          <button className="small" onClick={() => onNavigate('config')}>
            查看全部
          </button>
        }
      >
        {validation.issues.length === 0 ? (
          <div className="empty">没有发现问题。</div>
        ) : (
          validation.issues.slice(0, 12).map((i) => (
            <div className="issue" key={i.id}>
              <span className={`tag ${i.severity === 'error' ? 'err' : i.severity === 'warning' ? 'warn' : 'info'}`}>
                {i.severity === 'error' ? '错误' : i.severity === 'warning' ? '警告' : '提示'}
              </span>
              <div>
                <div className="msg">{i.message}</div>
                <div className="hint">建议：{i.hint}</div>
              </div>
            </div>
          ))
        )}
        {validation.issues.length > 12 && (
          <div className="dim" style={{ paddingTop: 6 }}>
            仅显示前 12 条，共 {validation.issues.length} 条。底部校验面板可筛选全部。
          </div>
        )}
      </Panel>

      {anomalies.anomalies.length > 0 && (
        <>
          <div className="section-title">导入数据的异常检测</div>
          <Panel
            title={`${anomalies.anomalies.length} 条`}
            actions={
              <button className="small" onClick={() => onNavigate('analytics')}>
                前往分析中心
              </button>
            }
          >
            {anomalies.anomalies.slice(0, 6).map((a) => (
              <div className="issue" key={a.id}>
                <span className={`tag ${a.severity === 'high' ? 'err' : a.severity === 'medium' ? 'warn' : 'info'}`}>
                  {a.severity === 'high' ? '高' : a.severity === 'medium' ? '中' : '低'}
                </span>
                <div>
                  <div className="msg">{a.title}</div>
                  <div className="hint">{a.detail}</div>
                  <div className="meta">样本 {a.sampleSize} · {a.method}</div>
                </div>
              </div>
            ))}
          </Panel>
        </>
      )}

      <div className="section-title">快速进入</div>
      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(220px, 1fr))', gap: 8 }}>
        {(
          [
            ['techniques', '剑谱与技能设计器', `${config.techniques.length} 张剑诀 · 触发链与进化`],
            ['builds', '构筑实验室', `${config.builds.length} 套构筑 · 对照与随机生成`],
            ['enemies', '敌人设计器', `${config.enemies.length} 种敌人 · 攻击范围预览`],
            ['waves', '怪潮时间轴', `${config.timelines.length} 套方案 · 积压风险`],
            ['analytics', '战斗数据分析', `${realTrials.length} 局已导入 · 分位数与异常`],
            ['models', '数值模型实验室', '积压 / 感知 / 节奏 / 蒙特卡洛'],
            ['config', '配置管理', '导入导出 · 差异比较 · 备份恢复'],
            ['baseline', '已实现基线', '当前游戏真实数值与来源'],
          ] as [ModuleKey, string, string][]
        ).map(([key, title, desc]) => (
          <button
            key={key}
            onClick={() => onNavigate(key)}
            style={{
              display: 'block',
              textAlign: 'left',
              padding: '10px 12px',
              height: 'auto',
              whiteSpace: 'normal',
            }}
          >
            <div style={{ fontWeight: 600, color: 'var(--text-1)' }}>{title}</div>
            <div className="dim" style={{ fontSize: 11, marginTop: 2 }}>
              {desc}
            </div>
          </button>
        ))}
      </div>

      <div className="section-title">最近编辑记录</div>
      <Panel title={`${editLog.length} 条`}>
        {editLog.length === 0 ? (
          <div className="empty">还没有编辑记录。</div>
        ) : (
          <table className="data">
            <thead>
              <tr>
                <th style={{ width: 140 }}>时间</th>
                <th style={{ width: 70 }}>模块</th>
                <th style={{ width: 70 }}>操作</th>
                <th>说明</th>
              </tr>
            </thead>
            <tbody>
              {editLog.slice(0, 20).map((e) => (
                <tr key={e.id}>
                  <td className="num">{new Date(e.at).toLocaleString('zh-CN')}</td>
                  <td>{e.module}</td>
                  <td>
                    <Tag>{e.action}</Tag>
                  </td>
                  <td>{e.summary}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </Panel>

      <div className="section-title">当前游戏尚未实现的内容</div>
      <Panel title="来自 lingguan-ink 代码的事实">
        <ul style={{ margin: 0, paddingLeft: 18, color: 'var(--text-2)' }}>
          {NOT_IMPLEMENTED.map((x, i) => (
            <li key={i} style={{ marginBottom: 3 }}>
              {x}
            </li>
          ))}
        </ul>
        <div className="muted" style={{ marginTop: 8 }}>
          工作台里的候选设计不会覆盖这些事实。接入游戏前需要独立任务。
        </div>
      </Panel>
    </div>
  );
}

export { TIER_NAME };
