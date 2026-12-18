import React, { useEffect, useMemo, useState } from 'react';
import { useLab } from './store/useLab';
import { validateConfig } from './lib/validation';
import { OverviewModule } from './modules/Overview';
import { TechniquesModule } from './modules/Techniques';
import { BuildLabModule } from './modules/BuildLab';
import { EnemiesModule } from './modules/Enemies';
import { WavesModule } from './modules/Waves';
import { AnalyticsModule } from './modules/Analytics';
import { ModelsModule } from './modules/Models';
import { ConfigModule } from './modules/Config';
import { BaselineModule } from './modules/Baseline';
import { seedConfig } from './data/seed';
import { BASELINE_COMMIT } from './data/gameBaseline';
import { ValidationPanel } from './components/ValidationPanel';
import { Modal, CodeBlock } from './components/ui';

export type ModuleKey =
  | 'overview'
  | 'techniques'
  | 'builds'
  | 'enemies'
  | 'waves'
  | 'analytics'
  | 'models'
  | 'config'
  | 'baseline';

const NAV: { key: ModuleKey; label: string; group: string }[] = [
  { key: 'overview', label: '项目总览', group: '总览' },
  { key: 'baseline', label: '已实现基线', group: '总览' },
  { key: 'techniques', label: '剑谱与技能', group: '设计' },
  { key: 'builds', label: '构筑实验室', group: '设计' },
  { key: 'enemies', label: '敌人设计', group: '设计' },
  { key: 'waves', label: '怪潮时间轴', group: '设计' },
  { key: 'analytics', label: '战斗数据分析', group: '数据' },
  { key: 'models', label: '数值模型', group: '数据' },
  { key: 'config', label: '配置管理', group: '系统' },
];

export function App() {
  const [module, setModule] = useState<ModuleKey>('overview');
  const [bottomOpen, setBottomOpen] = useState(true);
  const [showShortcuts, setShowShortcuts] = useState(false);
  const [bootError, setBootError] = useState<string | null>(null);

  const hydrated = useLab((s) => s.hydrated);
  const config = useLab((s) => s.config);
  const trials = useLab((s) => s.trials);
  const dirty = useLab((s) => s.dirty);
  const savedAt = useLab((s) => s.savedAt);
  const hydrate = useLab((s) => s.hydrate);
  const save = useLab((s) => s.save);
  const undo = useLab((s) => s.undo);
  const redo = useLab((s) => s.redo);
  const canUndo = useLab((s) => s.undoStack.length > 0);
  const canRedo = useLab((s) => s.redoStack.length > 0);
  const replaceConfig = useLab((s) => s.replaceConfig);
  const editLog = useLab((s) => s.editLog);

  useEffect(() => {
    hydrate().catch((e) => setBootError(String(e)));
  }, [hydrate]);

  // 首次加载：若存储为空则载入初始候选内容
  useEffect(() => {
    if (!hydrated) return;
    if (config.techniques.length === 0 && config.enemies.length === 0 && config.timelines.length === 0) {
      try {
        replaceConfig(seedConfig(), '载入初始候选内容');
      } catch (e) {
        setBootError(`载入初始内容失败：${String(e)}`);
      }
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [hydrated]);

  // 未保存提示
  useEffect(() => {
    const handler = (e: BeforeUnloadEvent) => {
      if (dirty) {
        e.preventDefault();
        e.returnValue = '';
      }
    };
    window.addEventListener('beforeunload', handler);
    return () => window.removeEventListener('beforeunload', handler);
  }, [dirty]);

  // 全局快捷键
  useEffect(() => {
    const handler = (e: KeyboardEvent) => {
      const target = e.target as HTMLElement | null;
      const inInput =
        target && (target.tagName === 'INPUT' || target.tagName === 'TEXTAREA' || target.tagName === 'SELECT');
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'z' && !inInput) {
        e.preventDefault();
        if (e.shiftKey) redo();
        else undo();
      } else if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'y' && !inInput) {
        e.preventDefault();
        redo();
      } else if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 's') {
        e.preventDefault();
        save().catch(() => undefined);
      } else if (e.key === '?' && !inInput) {
        setShowShortcuts((v) => !v);
      }
    };
    window.addEventListener('keydown', handler);
    return () => window.removeEventListener('keydown', handler);
  }, [undo, redo, save]);

  const validation = useMemo(() => validateConfig(config), [config]);

  const counts: Record<ModuleKey, number | undefined> = {
    overview: undefined,
    baseline: undefined,
    techniques: config.techniques.length,
    builds: config.builds.length,
    enemies: config.enemies.length,
    waves: config.timelines.length,
    analytics: trials.length,
    models: undefined,
    config: undefined,
  };

  const issueCountFor = (key: ModuleKey): 'err' | 'warn' | null => {
    const scopeMap: Partial<Record<ModuleKey, (typeof validation.byScope)[keyof typeof validation.byScope]>> = {
      techniques: validation.byScope.technique,
      builds: validation.byScope.build,
      enemies: validation.byScope.enemy,
      waves: validation.byScope.wave,
      config: validation.byScope.config,
    };
    const list = scopeMap[key];
    if (!list || list.length === 0) return null;
    if (list.some((i) => i.severity === 'error')) return 'err';
    if (list.some((i) => i.severity === 'warning')) return 'warn';
    return null;
  };

  const groups = Array.from(new Set(NAV.map((n) => n.group)));

  if (!hydrated) {
    return (
      <div className="app">
        <div className="center">
          <div className="empty">正在载入本地数据…</div>
        </div>
      </div>
    );
  }

  if (bootError) {
    return (
      <div className="app">
        <div className="center">
          <div className="callout err">
            <strong>启动失败</strong>
            <div style={{ marginTop: 6 }}>{bootError}</div>
          </div>
        </div>
      </div>
    );
  }

  const noSide = module === 'overview' || module === 'analytics' || module === 'models' || module === 'config' || module === 'baseline';

  return (
    <div className="app">
      <header className="topbar">
        <div className="topbar-title">
          <span>失落灵关</span>
          <span className="sub">游戏设计工作台</span>
        </div>

        <span className="tag cand" title={`当前游戏基线提交 ${BASELINE_COMMIT}`}>
          基线 {BASELINE_COMMIT}
        </span>

        <span className="topbar-spacer" />

        <div className="topbar-group">
          <button onClick={undo} disabled={!canUndo} title="撤销 (Ctrl+Z)">
            撤销
          </button>
          <button onClick={redo} disabled={!canRedo} title="重做 (Ctrl+Shift+Z)">
            重做
          </button>
          <button className={dirty ? 'primary' : ''} onClick={() => save().catch(() => undefined)} title="保存到本地 (Ctrl+S)">
            {dirty ? '保存 *' : '已保存'}
          </button>
          <button className="ghost" onClick={() => setShowShortcuts(true)} title="快捷键 (?)">
            ?
          </button>
        </div>

        <span className="muted nowrap" style={{ fontSize: 11 }}>
          {savedAt ? `上次保存 ${new Date(savedAt).toLocaleTimeString('zh-CN')}` : '尚未保存'}
          {editLog.length > 0 && ` · ${editLog.length} 条编辑记录`}
        </span>
      </header>

      <div className="app-body">
        <nav className="nav">
          {groups.map((g) => (
            <React.Fragment key={g}>
              <div className="nav-section">{g}</div>
              {NAV.filter((n) => n.group === g).map((n) => {
                const dot = issueCountFor(n.key);
                return (
                  <button
                    key={n.key}
                    className={`nav-item${module === n.key ? ' active' : ''}`}
                    onClick={() => setModule(n.key)}
                  >
                    <span>{n.label}</span>
                    {dot ? (
                      <span className={`dot ${dot}`} title={dot === 'err' ? '存在错误' : '存在警告'} />
                    ) : counts[n.key] !== undefined ? (
                      <span className="badge">{counts[n.key]}</span>
                    ) : null}
                  </button>
                );
              })}
            </React.Fragment>
          ))}
          <div style={{ flex: 1 }} />
          <div className="nav-section">状态</div>
          <div style={{ padding: '4px 9px', fontSize: 11, color: 'var(--text-3)' }}>
            <div>错误 {validation.errorCount}</div>
            <div>警告 {validation.warningCount}</div>
            <div>提示 {validation.infoCount}</div>
          </div>
        </nav>

        <div className="workspace">
          <div className={`workspace-main${noSide ? ' no-side' : ''}`}>
            <div className="center">
              {module === 'overview' && <OverviewModule onNavigate={setModule} />}
              {module === 'baseline' && <BaselineModule />}
              {module === 'techniques' && <TechniquesModule />}
              {module === 'builds' && <BuildLabModule />}
              {module === 'enemies' && <EnemiesModule />}
              {module === 'waves' && <WavesModule />}
              {module === 'analytics' && <AnalyticsModule />}
              {module === 'models' && <ModelsModule />}
              {module === 'config' && <ConfigModule />}
            </div>
          </div>

          <div className={`bottom${bottomOpen ? '' : ' collapsed'}`}>
            <div className="bottom-head">
              <button className="ghost small" onClick={() => setBottomOpen((v) => !v)}>
                {bottomOpen ? '▾' : '▸'} 校验结果
              </button>
              <span className="tag err">错误 {validation.errorCount}</span>
              <span className="tag warn">警告 {validation.warningCount}</span>
              <span className="tag info">提示 {validation.infoCount}</span>
              <span className="grow" />
              <span className="dim">配置版本 v{config.configVersion}</span>
            </div>
            {bottomOpen && (
              <div className="bottom-body">
                <ValidationPanel result={validation} onNavigate={setModule} />
              </div>
            )}
          </div>
        </div>
      </div>

      {showShortcuts && (
        <Modal title="快捷键与说明" onClose={() => setShowShortcuts(false)}>
          <CodeBlock
            text={`Ctrl + Z          撤销
Ctrl + Shift + Z    重做
Ctrl + Y            重做
Ctrl + S            保存到本地
?                  打开 / 关闭本窗口

所有数据保存在浏览器本地（IndexedDB），不上传任何服务器。
「保存」只在本地生效，不会写入游戏工程。`}
          />
        </Modal>
      )}
    </div>
  );
}
