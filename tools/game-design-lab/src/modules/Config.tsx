import React, { useMemo, useState } from 'react';
import type { LabConfig } from '../types/domain';
import { useLab, diffConfigs, SCHEMA_VERSION } from '../store/useLab';
import { validateConfig } from '../lib/validation';
import { seedConfig } from '../data/seed';
import { deepClone } from '../lib/util';
import { BASELINE_BRANCH, BASELINE_COMMIT, NOT_IMPLEMENTED } from '../data/gameBaseline';
import {
  buildFullBackup,
  checkBackup,
  countsOf,
  restorePayloadOf,
  type BackupCheck,
} from '../lib/backup';
import { GlossaryList } from '../components/TermHelp';
import {
  Callout,
  CodeBlock,
  ConfirmDialog,
  Empty,
  Panel,
  Stat,
  StatRow,
  Tag,
  downloadText,
} from '../components/ui';

export function ConfigModule({
  initialTab = 'validation',
}: {
  /** 打开哪个分区：校验结果 / 备份恢复 / 设置。 */
  initialTab?: 'validation' | 'backup' | 'settings';
} = {}) {
  const config = useLab((s) => s.config);
  const trials = useLab((s) => s.trials);
  const batches = useLab((s) => s.batches);
  const editLog = useLab((s) => s.editLog);
  const replaceConfig = useLab((s) => s.replaceConfig);
  const restoreFull = useLab((s) => s.restoreFull);
  const restorePoints = useLab((s) => s.restorePoints);
  const createRestorePoint = useLab((s) => s.createRestorePoint);
  const applyRestorePoint = useLab((s) => s.applyRestorePoint);
  const removeRestorePoint = useLab((s) => s.removeRestorePoint);
  const snapshot = useLab((s) => s.snapshot);
  const save = useLab((s) => s.save);

  const [activeTab, setActiveTab] = useState<'validation' | 'backup' | 'settings'>(initialTab);

  const [compareSnapshot, setCompareSnapshot] = useState<LabConfig | null>(null);
  const [compareLabel, setCompareLabel] = useState('');
  const [importError, setImportError] = useState<string | null>(null);
  const [importHint, setImportHint] = useState<string | null>(null);
  /** 待确认的恢复操作。校验通过后才会有值。 */
  const [pendingRestore, setPendingRestore] = useState<{ check: BackupCheck; mode: 'config' | 'full'; fileName: string } | null>(null);
  const [confirmRestore, setConfirmRestore] = useState(false);
  const [showJson, setShowJson] = useState(false);

  const validation = useMemo(() => validateConfig(config), [config]);

  const statusCounts = useMemo(() => {
    const c = { implemented: 0, candidate: 0, future: 0 };
    for (const t of config.techniques) c[t.status]++;
    for (const e of config.enemies) c[e.status]++;
    for (const b of config.builds) c[b.status]++;
    for (const tl of config.timelines) c[tl.status]++;
    return c;
  }, [config]);

  const diff = useMemo(
    () => (compareSnapshot ? diffConfigs(compareSnapshot, config) : null),
    [compareSnapshot, config],
  );

  const handleExport = () => {
    const payload = {
      schemaVersion: SCHEMA_VERSION,
      exportedAt: new Date().toISOString(),
      baseline: { branch: BASELINE_BRANCH, commit: BASELINE_COMMIT },
      config: snapshot(),
    };
    downloadText(`lingguan-lab-config-v${config.configVersion}.json`, JSON.stringify(payload, null, 2));
  };

  const handleExportFull = () => {
    // 完整备份必须包含导入的战斗数据与批次，否则恢复后战斗分析会是空的。
    const payload = buildFullBackup({ config: snapshot(), trials, batches, editLog });
    downloadText(`lingguan-lab-full-backup-${Date.now()}.json`, JSON.stringify(payload, null, 2));
  };

  /** 读取并校验备份文件。校验不通过时当前工作台完全不受影响。 */
  const handleBackupFile = async (file: File, mode: 'config' | 'full' | 'compare') => {
    setImportError(null);
    setImportHint(null);
    try {
      const text = await file.text();
      const check = checkBackup(text);
      if (!check.ok) {
        setImportError(`无法使用「${file.name}」：${check.reason}`);
        setImportHint(check.hint);
        return;
      }
      if (mode === 'compare') {
        setCompareSnapshot(check.backup.config);
        setCompareLabel(file.name);
        return;
      }
      // 校验通过，进入确认对话框：展示将被覆盖的数量。
      setPendingRestore({ check, mode, fileName: file.name });
    } catch (e) {
      setImportError(`读取「${file.name}」失败：${(e as Error).message}`);
      setImportHint('当前工作台没有被修改。');
    }
  };

  const handleImport = async (file: File, mode: 'replace' | 'compare') => {
    await handleBackupFile(file, mode === 'compare' ? 'compare' : 'config');
  };

  /** 执行恢复。两种操作区别明确：只换配置，或连同战斗数据一起换。 */
  const doRestore = async () => {
    if (!pendingRestore) return;
    const { check, mode, fileName } = pendingRestore;
    if (!check.ok) return;
    if (mode === 'full') {
      restoreFull(restorePayloadOf(check.backup), `从 ${fileName} 恢复完整工作台`);
    } else {
      replaceConfig(check.backup.config, `从 ${fileName} 恢复设计配置`);
    }
    setPendingRestore(null);
    await save();
  };

  const handleRestoreDefaults = () => {
    replaceConfig(seedConfig(), '恢复全部初始候选内容');
    setConfirmRestore(false);
    setCompareSnapshot(null);
  };

  const currentCounts = useMemo(() => countsOf(config, trials, batches), [config, trials, batches]);

  return (
    <div>
      <div className="page-head">
        <div>
          <h1>
            {activeTab === 'validation'
              ? '原始配置与校验'
              : activeTab === 'backup'
                ? '备份与恢复'
                : '设置'}
          </h1>
          <p className="desc">
            {activeTab === 'validation'
              ? '完整的配置校验结果、内容成熟度与导出。'
              : activeTab === 'backup'
                ? '导出备份、恢复工作台、管理可恢复快照。'
                : '新手引导、术语表与快捷键。'}
          </p>
        </div>
      </div>

      {activeTab === 'settings' && (
        <>
          <Panel title="新手引导">
            <div className="muted" style={{ marginBottom: 8 }}>
              首次使用时会自动展示一份三步引导。看完之后可以在这里重新打开。
            </div>
            <button
              onClick={() => {
                try {
                  localStorage.removeItem('lingguan-lab-onboarding-done');
                } catch {
                  // 忽略
                }
                window.dispatchEvent(new CustomEvent('lingguan-lab:show-onboarding'));
              }}
            >
              重新打开新手引导
            </button>
          </Panel>

          <Panel title="术语表">
            <div className="muted" style={{ marginBottom: 10 }}>
              工作台里的专业概念都在这里。每个概念都配了「这是什么、为什么重要、怎样判断、游戏里的例子」。
              页面上带问号的地方也可以直接点开看。
            </div>
            <GlossaryList />
          </Panel>

          <Panel title="快捷键">
            <CodeBlock
              text={`Ctrl + Z          撤销
Ctrl + Shift + Z    重做
Ctrl + Y            重做
Ctrl + S            保存到本地
?                  打开快捷键窗口`}
            />
          </Panel>

          <Panel title="数据存储">
            <p className="muted" style={{ marginTop: 0 }}>
              所有数据保存在浏览器本地（IndexedDB），不上传任何服务器，不调用任何外部接口。
              「保存」只在本地生效，<strong>不会写入游戏工程</strong>。
            </p>
            <div className="row wrap">
              <button onClick={() => save().catch(() => undefined)}>立即保存到本地</button>
            </div>
          </Panel>
        </>
      )}

      {activeTab !== 'settings' && (
        <>
          <Callout kind="warn">
            <strong>本工作台不会写入游戏工程。</strong>
            导出的 JSON 是标准格式，供未来独立任务接入 Godot。
            当前游戏的接入尚未完成，<strong>不要把候选设计当作已接入内容</strong>。
          </Callout>
        </>
      )}

      {activeTab === 'validation' && (
        <>
          <StatRow>
            <Stat label="配置版本" value={`v${config.configVersion}`} note={config.updatedAt ? new Date(config.updatedAt).toLocaleString('zh-CN') : '—'} />
            <Stat label="数据结构版本" value={SCHEMA_VERSION} />
            <Stat label="剑诀" value={config.techniques.length} />
            <Stat label="组合技" value={config.combos.length} />
            <Stat label="构筑" value={config.builds.length} />
            <Stat label="敌人" value={config.enemies.length} />
            <Stat label="怪潮" value={config.timelines.length} />
            <Stat label="校验" value={validation.errorCount + validation.warningCount} note={`错误 ${validation.errorCount} · 警告 ${validation.warningCount}`} />
          </StatRow>

          <div className="row wrap" style={{ marginBottom: 12 }}>
            <button onClick={handleExport}>导出设计配置</button>
            <button onClick={() => setShowJson((v) => !v)}>{showJson ? '隐藏 JSON' : '查看配置 JSON'}</button>
          </div>
        </>
      )}

      {activeTab === 'validation' && (
        <>
      <Panel title="内容成熟度区分">
        <div className="row wrap" style={{ gap: 16 }}>
          <div>
            <span className="tag impl">已实现</span>
            <span className="num" style={{ marginLeft: 6 }}>{statusCounts.implemented}</span>
            <div className="dim" style={{ fontSize: 11 }}>与当前游戏代码一致</div>
          </div>
          <div>
            <span className="tag cand">候选设计</span>
            <span className="num" style={{ marginLeft: 6 }}>{statusCounts.candidate}</span>
            <div className="dim" style={{ fontSize: 11 }}>本工作台提出，尚未接入</div>
          </div>
          <div>
            <span className="tag future">未来机制</span>
            <span className="num" style={{ marginLeft: 6 }}>{statusCounts.future}</span>
            <div className="dim" style={{ fontSize: 11 }}>当前游戏机制无法映射</div>
          </div>
        </div>
        <div className="section-title">当前游戏尚未实现、无法映射的机制</div>
        <ul style={{ margin: 0, paddingLeft: 18, color: 'var(--text-2)', fontSize: 12 }}>
          {NOT_IMPLEMENTED.map((x, i) => (
            <li key={i} style={{ marginBottom: 3 }}>{x}</li>
          ))}
        </ul>
      </Panel>

      <Panel title="配置合法性检查">
        {validation.issues.length === 0 ? (
          <Empty>配置完全合法。</Empty>
        ) : (
          <>
            <div className="row wrap" style={{ marginBottom: 8 }}>
              <span className="tag err">错误 {validation.errorCount}</span>
              <span className="tag warn">警告 {validation.warningCount}</span>
              <span className="tag info">提示 {validation.infoCount}</span>
            </div>
            {Object.entries(validation.byScope).map(([scope, list]) =>
              list.length === 0 ? null : (
                <div key={scope} style={{ marginBottom: 10 }}>
                  <div className="section-title" style={{ marginTop: 4 }}>
                    {scope === 'technique'
                      ? '剑诀'
                      : scope === 'combo'
                        ? '组合技'
                        : scope === 'build'
                          ? '构筑'
                          : scope === 'enemy'
                            ? '敌人'
                            : scope === 'wave'
                              ? '怪潮'
                              : '配置'}
                    （{list.length}）
                  </div>
                  {list.slice(0, 25).map((i) => (
                    <div className="issue" key={i.id}>
                      <span className={`tag ${i.severity === 'error' ? 'err' : i.severity === 'warning' ? 'warn' : 'info'}`}>
                        {i.severity === 'error' ? '错误' : i.severity === 'warning' ? '警告' : '提示'}
                      </span>
                      <div>
                        <div className="msg">{i.message}</div>
                        <div className="hint">建议：{i.hint}</div>
                        <div className="meta">{i.rule} · {i.targetId}</div>
                      </div>
                    </div>
                  ))}
                  {list.length > 25 && <div className="dim">仅显示前 25 条，共 {list.length} 条。</div>}
                </div>
              ),
            )}
          </>
        )}
      </Panel>

      <Panel title="导入与差异比较">
        <div className="row wrap" style={{ marginBottom: 10 }}>
          <label className="btn">
            导入并替换当前配置
            <input
              type="file"
              accept=".json"
              style={{ display: 'none' }}
              onChange={(e) => {
                const f = e.target.files?.[0];
                if (f) handleImport(f, 'replace');
                e.target.value = '';
              }}
            />
          </label>
          <label className="btn">
            导入作为比较基准
            <input
              type="file"
              accept=".json"
              style={{ display: 'none' }}
              onChange={(e) => {
                const f = e.target.files?.[0];
                if (f) handleImport(f, 'compare');
                e.target.value = '';
              }}
            />
          </label>
          <button onClick={() => setCompareSnapshot(seedConfig())} disabled={compareSnapshot !== null}>
            与初始候选内容比较
          </button>
          {compareSnapshot && (
            <button className="ghost" onClick={() => setCompareSnapshot(null)}>
              清除基准
            </button>
          )}
        </div>

        {importError && <Callout kind="err">{importError}</Callout>}

        {diff ? (
          <>
            <div className="row wrap" style={{ marginBottom: 8 }}>
              <span className="muted">基准：{compareLabel || '初始候选内容'}</span>
              <span className="tag ok">新增 {diff.added}</span>
              <span className="tag err">删除 {diff.removed}</span>
              <span className="tag warn">修改 {diff.modified}</span>
            </div>
            {diff.entries.length === 0 ? (
              <Empty>与基准完全一致，没有差异。</Empty>
            ) : (
              <div style={{ maxHeight: 400, overflowY: 'auto' }}>
                <table className="data">
                  <thead>
                    <tr>
                      <th style={{ width: 70 }}>类型</th>
                      <th style={{ width: 200 }}>对象</th>
                      <th style={{ width: 70 }}>变化</th>
                      <th>字段差异</th>
                    </tr>
                  </thead>
                  <tbody>
                    {diff.entries.slice(0, 200).map((e) => (
                      <tr key={`${e.kind}-${e.id}`}>
                        <td>
                          <Tag>
                            {e.kind === 'technique'
                              ? '剑诀'
                              : e.kind === 'combo'
                                ? '组合技'
                                : e.kind === 'build'
                                  ? '构筑'
                                  : e.kind === 'enemy'
                                    ? '敌人'
                                    : '怪潮'}
                          </Tag>
                        </td>
                        <td>
                          {e.name}
                          <div className="id">{e.id}</div>
                        </td>
                        <td>
                          <span className={`tag ${e.change === 'added' ? 'ok' : e.change === 'removed' ? 'err' : 'warn'}`}>
                            {e.change === 'added' ? '新增' : e.change === 'removed' ? '删除' : '修改'}
                          </span>
                        </td>
                        <td>
                          {e.fields.length === 0 ? (
                            <span className="dim">—</span>
                          ) : (
                            <div className="tag-list">
                              {e.fields.slice(0, 12).map((f) => (
                                <span className="tag" key={f.field}>
                                  {f.field}
                                </span>
                              ))}
                              {e.fields.length > 12 && <span className="dim">+{e.fields.length - 12}</span>}
                            </div>
                          )}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </>
        ) : (
          <Empty>选择一个比较基准后显示差异。</Empty>
        )}
      </Panel>
        </>
      )}

      {activeTab === 'backup' && (
        <>
      <Panel title="备份与恢复">
        <div className="muted" style={{ marginBottom: 10 }}>
          工作台内容自动保存在浏览器本地（IndexedDB）。备份文件包含全部剑诀、组合技、敌人、构筑、怪潮，
          以及已导入的战斗数据和批次信息。
        </div>

        <div className="section-title">导出</div>
        <div className="row wrap" style={{ marginBottom: 12 }}>
          <button className="primary" onClick={handleExportFull}>
            导出完整备份（含战斗数据）
          </button>
          <button onClick={handleExport}>仅导出设计配置</button>
          <button onClick={() => save().catch(() => undefined)}>立即保存到本地</button>
        </div>

        <div className="section-title">恢复</div>
        <div className="muted" style={{ marginBottom: 8 }}>
          两种操作的区别：<strong>仅恢复设计配置</strong>只替换剑诀、敌人、构筑和怪潮，保留你已导入的战斗数据；
          <strong>恢复完整工作台</strong>会把战斗数据也换成备份里的内容。恢复前会显示将被覆盖的数量，并自动建立快照。
        </div>
        <div className="row wrap" style={{ marginBottom: 12 }}>
          <label className="btn">
            恢复完整工作台
            <input
              type="file"
              accept=".json"
              style={{ display: 'none' }}
              onChange={(e) => {
                const f = e.target.files?.[0];
                if (f) handleBackupFile(f, 'full');
                e.target.value = '';
              }}
            />
          </label>
          <label className="btn">
            仅恢复设计配置
            <input
              type="file"
              accept=".json"
              style={{ display: 'none' }}
              onChange={(e) => {
                const f = e.target.files?.[0];
                if (f) handleBackupFile(f, 'config');
                e.target.value = '';
              }}
            />
          </label>
          <button onClick={() => createRestorePoint(`手动快照 ${new Date().toLocaleTimeString('zh-CN')}`)}>
            建立可恢复快照
          </button>
          <button className="danger" onClick={() => setConfirmRestore(true)}>
            恢复为初始候选内容
          </button>
        </div>

        {importError && (
          <Callout kind="err">
            <div>{importError}</div>
            {importHint && <div style={{ marginTop: 4 }}>{importHint}</div>}
          </Callout>
        )}

        <div className="section-title">可恢复快照（最近 {restorePoints.length} 份）</div>
        {restorePoints.length === 0 ? (
          <Empty>还没有快照。执行恢复操作时会自动建立一份，也可以手动建立。</Empty>
        ) : (
          <table className="data">
            <thead>
              <tr>
                <th>快照</th>
                <th className="num">剑诀</th>
                <th className="num">敌人</th>
                <th className="num">构筑</th>
                <th className="num">怪潮</th>
                <th className="num">战斗数据</th>
                <th style={{ width: 150 }}>建立时间</th>
                <th style={{ width: 130 }}>操作</th>
              </tr>
            </thead>
            <tbody>
              {restorePoints.map((p) => (
                <tr key={p.id}>
                  <td>{p.label}</td>
                  <td className="num">{p.counts.techniques}</td>
                  <td className="num">{p.counts.enemies}</td>
                  <td className="num">{p.counts.builds}</td>
                  <td className="num">{p.counts.timelines}</td>
                  <td className="num">{p.counts.trials}</td>
                  <td className="num">{new Date(p.at).toLocaleString('zh-CN')}</td>
                  <td>
                    <button className="small" onClick={() => applyRestorePoint(p.id)}>恢复</button>
                    <button className="small ghost" onClick={() => removeRestorePoint(p.id)}>删除</button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </Panel>
        </>
      )}

      {activeTab === 'validation' && (
        <>
      <Panel title="与 Godot 对接的最小接口说明">
        <div className="muted" style={{ marginBottom: 8 }}>
          以下是<strong>未来独立任务</strong>接入时需要的最小信息。本轮不实现接入，也不创建虚假的完成状态。
        </div>
        <table className="data">
          <thead>
            <tr>
              <th style={{ width: 150 }}>导出内容</th>
              <th style={{ width: 200 }}>JSON 路径</th>
              <th>游戏侧需要的最小改动</th>
            </tr>
          </thead>
          <tbody>
            <tr>
              <td>剑诀</td>
              <td className="mono">config.techniques[]</td>
              <td>
                当前剑谱以「槽位 × 门派」为单位（<span className="mono">SwordManual</span>）。
                接入候选剑诀需要先引入「剑诀 ID + 槽位 + 等级」的数据结构。
              </td>
            </tr>
            <tr>
              <td>组合技</td>
              <td className="mono">config.combos[]</td>
              <td>
                当前只有三种组合技（<span className="mono">Technique</span> 枚举），
                入口固定在飞剑槽两派叠装。新增组合技需要扩展枚举与入口规则。
              </td>
            </tr>
            <tr>
              <td>敌人</td>
              <td className="mono">config.enemies[]</td>
              <td>
                当前只有四种敌人（<span className="mono">EnemyKind</span> 枚举），
                数值写在 <span className="mono">CreateEnemy</span> 里。新增敌人需要扩展枚举与行为分支。
              </td>
            </tr>
            <tr>
              <td>怪潮</td>
              <td className="mono">config.timelines[]</td>
              <td>
                当前怪潮导演是固定正弦波（<span className="mono">UpdateHordeDirector</span>），
                没有时间轴配置。需要新增时间轴数据结构与驱动逻辑。
              </td>
            </tr>
            <tr>
              <td>构筑</td>
              <td className="mono">config.builds[]</td>
              <td>
                仅工作台使用。游戏侧目前没有构筑预设的持久化结构。
              </td>
            </tr>
          </tbody>
        </table>
        <Callout kind="info">
          导出文件包含 <span className="mono">schemaVersion</span> 与基线提交号，
          接入时应先校验 <span className="mono">schemaVersion</span> 再读取内容。
        </Callout>
      </Panel>

      {showJson && (
        <Panel title="当前配置 JSON">
          <CodeBlock text={JSON.stringify(snapshot(), null, 2)} maxHeight={420} />
        </Panel>
      )}
        </>
      )}

      {pendingRestore && pendingRestore.check.ok && (
        <ConfirmDialog
          title={pendingRestore.mode === 'full' ? '恢复完整工作台' : '仅恢复设计配置'}
          message={
            <>
              <div>
                来自 <strong>{pendingRestore.fileName}</strong>
                {pendingRestore.check.backup.exportedAt && `（导出于 ${new Date(pendingRestore.check.backup.exportedAt).toLocaleString('zh-CN')}）`}
              </div>

              <div className="section-title" style={{ marginTop: 10 }}>将被覆盖的内容</div>
              <table className="data">
                <thead>
                  <tr>
                    <th>内容</th>
                    <th className="num">当前</th>
                    <th className="num">备份中</th>
                  </tr>
                </thead>
                <tbody>
                  <tr>
                    <td>剑诀</td>
                    <td className="num">{currentCounts.techniques}</td>
                    <td className="num">{pendingRestore.check.counts.techniques}</td>
                  </tr>
                  <tr>
                    <td>组合技</td>
                    <td className="num">{currentCounts.combos}</td>
                    <td className="num">{pendingRestore.check.counts.combos}</td>
                  </tr>
                  <tr>
                    <td>敌人</td>
                    <td className="num">{currentCounts.enemies}</td>
                    <td className="num">{pendingRestore.check.counts.enemies}</td>
                  </tr>
                  <tr>
                    <td>构筑</td>
                    <td className="num">{currentCounts.builds}</td>
                    <td className="num">{pendingRestore.check.counts.builds}</td>
                  </tr>
                  <tr>
                    <td>怪潮</td>
                    <td className="num">{currentCounts.timelines}</td>
                    <td className="num">{pendingRestore.check.counts.timelines}</td>
                  </tr>
                  <tr>
                    <td>战斗数据</td>
                    <td className="num">{currentCounts.trials}</td>
                    <td className="num">
                      {pendingRestore.mode === 'full' ? pendingRestore.check.counts.trials : `${currentCounts.trials}（保持不变）`}
                    </td>
                  </tr>
                  <tr>
                    <td>导入批次</td>
                    <td className="num">{currentCounts.batches}</td>
                    <td className="num">
                      {pendingRestore.mode === 'full' ? pendingRestore.check.counts.batches : `${currentCounts.batches}（保持不变）`}
                    </td>
                  </tr>
                </tbody>
              </table>

              {pendingRestore.check.warnings.length > 0 && (
                <Callout kind="warn">
                  {pendingRestore.check.warnings.map((w, i) => (
                    <div key={i}>{w}</div>
                  ))}
                </Callout>
              )}

              <Callout kind="info">
                恢复前会自动建立一份可恢复快照。恢复后如果结果不对，可以在「可恢复快照」里回到现在这个状态。
              </Callout>
            </>
          }
          confirmLabel={pendingRestore.mode === 'full' ? '恢复完整工作台' : '仅恢复设计配置'}
          onConfirm={doRestore}
          onCancel={() => setPendingRestore(null)}
        />
      )}

      {confirmRestore && (
        <ConfirmDialog
          title="恢复为初始候选内容"
          message={
            <>
              这会把剑诀、组合技、构筑、敌人和怪潮<strong>全部</strong>恢复为初始候选内容。
              <div className="muted" style={{ marginTop: 6 }}>
                导入的模拟数据不受影响。当前修改会丢失，但可以用撤销恢复。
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

export { deepClone };
