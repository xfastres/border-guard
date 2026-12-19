import React, { useMemo, useState } from 'react';
import type { ValidationIssue } from '../types/domain';
import type { ValidationResult } from '../lib/validation';
import type { PageKey } from '../lib/nav';
import { Segmented, Empty } from './ui';

const SCOPE_LABEL: Record<ValidationIssue['scope'], string> = {
  technique: '剑诀',
  combo: '组合技',
  build: '构筑',
  enemy: '敌人',
  wave: '怪潮',
  config: '配置',
};

const SEVERITY_LABEL: Record<ValidationIssue['severity'], string> = {
  error: '错误',
  warning: '警告',
  info: '提示',
};

const SCOPE_TO_PAGE: Record<ValidationIssue['scope'], PageKey> = {
  technique: 'tech-list',
  combo: 'tech-combos',
  build: 'tech-builds',
  enemy: 'enemy-list',
  wave: 'wave-editor',
  config: 'more-config',
};

export function ValidationPanel({
  result,
  onNavigate,
}: {
  result: ValidationResult;
  onNavigate?: (p: PageKey) => void;
}) {
  const [severity, setSeverity] = useState<'all' | ValidationIssue['severity']>('all');
  const [scope, setScope] = useState<'all' | ValidationIssue['scope']>('all');
  const [onlyCurrent, setOnlyCurrent] = useState(false);

  const filtered = useMemo(() => {
    return result.issues.filter((i) => {
      if (severity !== 'all' && i.severity !== severity) return false;
      if (scope !== 'all' && i.scope !== scope) return false;
      if (onlyCurrent && i.severity === 'info') return false;
      return true;
    });
  }, [result.issues, severity, scope, onlyCurrent]);

  const scopes: ValidationIssue['scope'][] = ['technique', 'combo', 'build', 'enemy', 'wave', 'config'];

  return (
    <div>
      <div className="row wrap" style={{ marginBottom: 8 }}>
        <Segmented
          value={severity}
          onChange={setSeverity}
          options={[
            { value: 'all', label: `全部 ${result.issues.length}` },
            { value: 'error', label: `错误 ${result.errorCount}` },
            { value: 'warning', label: `警告 ${result.warningCount}` },
            { value: 'info', label: `提示 ${result.infoCount}` },
          ]}
        />
        <select
          value={scope}
          onChange={(e) => setScope(e.target.value as typeof scope)}
          style={{ width: 110 }}
        >
          <option value="all">全部模块</option>
          {scopes.map((s) => (
            <option key={s} value={s}>
              {SCOPE_LABEL[s]}（{result.byScope[s].length}）
            </option>
          ))}
        </select>
        <label className="row" style={{ margin: 0, gap: 4 }}>
          <input type="checkbox" checked={onlyCurrent} onChange={(e) => setOnlyCurrent(e.target.checked)} />
          <span>隐藏提示</span>
        </label>
        <span className="grow" />
        <span className="dim">显示 {filtered.length} 条</span>
      </div>

      {filtered.length === 0 ? (
        <Empty>当前筛选条件下没有问题。</Empty>
      ) : (
        filtered.slice(0, 300).map((i) => (
          <div className="issue" key={i.id}>
            <span
              className={`tag ${i.severity === 'error' ? 'err' : i.severity === 'warning' ? 'warn' : 'info'}`}
              style={{ alignSelf: 'start' }}
            >
              {SEVERITY_LABEL[i.severity]}
            </span>
            <div>
              <div className="msg">
                <span className="dim">[{SCOPE_LABEL[i.scope]}]</span> {i.message}
              </div>
              <div className="hint">建议：{i.hint}</div>
              <div className="meta">
                {i.rule} · {i.targetId}
                {onNavigate && (
                  <>
                    {' · '}
                    <a
                      href="#/"
                      onClick={(e) => {
                        e.preventDefault();
                        onNavigate(SCOPE_TO_PAGE[i.scope]);
                      }}
                    >
                      前往
                    </a>
                  </>
                )}
              </div>
            </div>
          </div>
        ))
      )}
      {filtered.length > 300 && (
        <div className="dim" style={{ padding: '6px 0' }}>
          仅显示前 300 条，共 {filtered.length} 条。请用筛选缩小范围。
        </div>
      )}
    </div>
  );
}
