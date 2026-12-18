import React, { useEffect, useMemo, useState } from 'react';
import { useLab } from './store/useLab';
import { validateConfig } from './lib/validation';
import { NAV, navOf, navOfPage, pageDef, type NavKey, type PageKey } from './lib/nav';
import { HomePage } from './modules/Home';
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
import { Modal, CodeBlock } from './components/ui';

/** 首次使用引导的完成状态。 */
const ONBOARDING_KEY = 'lingguan-lab-onboarding-done';

export function App() {
  const [page, setPage] = useState<PageKey>('home');
  const [focusId, setFocusId] = useState<string | undefined>(undefined);
  const [showShortcuts, setShowShortcuts] = useState(false);
  const [bootError, setBootError] = useState<string | null>(null);
  const [showOnboarding, setShowOnboarding] = useState(false);

  const hydrated = useLab((s) => s.hydrated);
  const config = useLab((s) => s.config);
  const dirty = useLab((s) => s.dirty);
  const savedAt = useLab((s) => s.savedAt);
  const hydrate = useLab((s) => s.hydrate);
  const save = useLab((s) => s.save);
  const undo = useLab((s) => s.undo);
  const redo = useLab((s) => s.redo);
  const canUndo = useLab((s) => s.undoStack.length > 0);
  const canRedo = useLab((s) => s.redoStack.length > 0);
  const replaceConfig = useLab((s) => s.replaceConfig);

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

  // 首次使用引导：只在从未完成过时展示，可以跳过。
  useEffect(() => {
    if (!hydrated) return;
    try {
      if (!localStorage.getItem(ONBOARDING_KEY)) setShowOnboarding(true);
    } catch {
      // localStorage 不可用时不弹引导
    }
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
  const currentNav = navOf(navOfPage(page));
  const currentPageDef = pageDef(page);

  const go = (next: PageKey, id?: string) => {
    setPage(next);
    setFocusId(id);
  };

  const dismissOnboarding = () => {
    setShowOnboarding(false);
    try {
      localStorage.setItem(ONBOARDING_KEY, '1');
    } catch {
      // 忽略
    }
  };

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

  const navIssueCount = (key: NavKey): number => {
    if (key === 'techniques') {
      return validation.byScope.technique.filter((i) => i.severity === 'error').length;
    }
    if (key === 'enemies') {
      return (
        validation.byScope.enemy.filter((i) => i.severity === 'error').length +
        validation.byScope.wave.filter((i) => i.severity === 'error').length
      );
    }
    if (key === 'more') return validation.byScope.config.filter((i) => i.severity === 'error').length;
    return 0;
  };

  return (
    <div className="app">
      <header className="topbar">
        <button className="brand" onClick={() => go('home')} title="回到首页">
          <span className="brand-name">失落灵关</span>
          <span className="brand-sub">设计工作台</span>
        </button>

        <nav className="primary-nav">
          {NAV.map((n) => {
            const errCount = navIssueCount(n.key);
            return (
              <button
                key={n.key}
                className={`primary-nav-item${currentNav.key === n.key ? ' active' : ''}`}
                onClick={() => go(n.defaultPage)}
                title={n.tagline}
              >
                {n.label}
                {errCount > 0 && <span className="nav-dot" title={`${errCount} 个错误`} />}
              </button>
            );
          })}
        </nav>

        <span className="topbar-spacer" />

        <div className="topbar-group">
          <button onClick={undo} disabled={!canUndo} title="撤销 (Ctrl+Z)">
            撤销
          </button>
          <button onClick={redo} disabled={!canRedo} title="重做 (Ctrl+Shift+Z)">
            重做
          </button>
          <button
            className={dirty ? 'primary' : ''}
            onClick={() => save().catch(() => undefined)}
            title="保存到本地 (Ctrl+S)"
          >
            {dirty ? '保存 *' : '已保存'}
          </button>
          <button className="ghost" onClick={() => setShowShortcuts(true)} title="快捷键 (?)">
            ?
          </button>
        </div>

        <span className="muted nowrap save-status">
          {savedAt ? `上次保存 ${new Date(savedAt).toLocaleTimeString('zh-CN')}` : '尚未保存'}
        </span>
      </header>

      <div className="app-body">
        <main className="workspace-main no-side">
          {/* 二级标签页：只有多于一个标签页的入口才显示 */}
          {currentNav.pages.length > 1 && (
            <div className="subnav">
              {currentNav.pages.map((p) => (
                <button
                  key={p.key}
                  className={`subnav-item${page === p.key ? ' active' : ''}`}
                  onClick={() => go(p.key)}
                  title={p.hint}
                >
                  {p.label}
                </button>
              ))}
              <span className="subnav-hint">{currentPageDef.hint}</span>
            </div>
          )}

          <div className="center">
            {page === 'home' && <HomePage onGo={go} />}
            {page === 'tech-list' && <TechniquesModule initialTab="list" focusId={focusId} />}
            {page === 'tech-builds' && <BuildLabModule focusId={focusId} />}
            {page === 'tech-combos' && <TechniquesModule initialTab="combos" focusId={focusId} />}
            {page === 'tech-evolution' && <TechniquesModule initialTab="linkage" focusId={focusId} />}
            {page === 'enemy-list' && <EnemiesModule filterTier="non-boss" focusId={focusId} />}
            {page === 'enemy-boss' && <EnemiesModule filterTier="boss" focusId={focusId} />}
            {page === 'wave-editor' && <WavesModule focusId={focusId} />}
            {page === 'ana-conclusions' && <AnalyticsModule initialTab="conclusions" />}
            {page === 'ana-import' && <AnalyticsModule initialTab="import" />}
            {page === 'ana-compare' && <AnalyticsModule initialTab="compare" />}
            {page === 'ana-anomalies' && <AnalyticsModule initialTab="anomalies" />}
            {page === 'ana-detail' && <AnalyticsModule initialTab="detail" />}
            {page === 'more-models' && <ModelsModule />}
            {page === 'more-baseline' && <BaselineModule />}
            {page === 'more-config' && <ConfigModule initialTab="validation" />}
            {page === 'more-backup' && <ConfigModule initialTab="backup" />}
            {page === 'more-settings' && <ConfigModule initialTab="settings" />}
          </div>
        </main>
      </div>

      {showOnboarding && (
        <Modal title="欢迎使用设计工作台" onClose={dismissOnboarding}>
          <p style={{ marginTop: 0 }}>
            这个工具帮你设计游戏内容、看懂测试结果。不需要先读说明书，按下面三步走一遍就会了。
          </p>
          <ol className="onboarding-steps">
            <li>
              <strong>设计一张剑诀</strong>
              <div className="muted">选择门派 → 选择机制 → 修改参数 → 观察预览 → 保存</div>
            </li>
            <li>
              <strong>搭配一套剑谱</strong>
              <div className="muted">装配剑诀 → 激活组合 → 观察构筑变化 → 保存构筑</div>
            </li>
            <li>
              <strong>分析一次战斗结果</strong>
              <div className="muted">导入数据 → 查看结论 → 比较构筑 → 查看依据</div>
            </li>
          </ol>
          <p className="muted">
            每一步在页面上都有对应的按钮，随时可以跳过。随时可以在「更多工具 → 设置」里重新打开这份引导。
          </p>
          <div className="row" style={{ justifyContent: 'flex-end', marginTop: 12 }}>
            <button onClick={dismissOnboarding}>先看看</button>
            <button
              className="primary"
              onClick={() => {
                dismissOnboarding();
                go('tech-list');
              }}
            >
              从设计剑诀开始
            </button>
          </div>
        </Modal>
      )}

      {showShortcuts && (
        <Modal title="快捷键" onClose={() => setShowShortcuts(false)}>
          <CodeBlock
            text={`Ctrl + Z          撤销
Ctrl + Shift + Z    重做
Ctrl + Y            重做
Ctrl + S            保存到本地
?                  打开 / 关闭本窗口`}
          />
          <p className="muted" style={{ marginTop: 10 }}>
            所有数据保存在浏览器本地（IndexedDB），不上传任何服务器。「保存」只在本地生效，不会写入游戏工程。
            基线提交：{BASELINE_COMMIT}。
          </p>
        </Modal>
      )}
    </div>
  );
}
