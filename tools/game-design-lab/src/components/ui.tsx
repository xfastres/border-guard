import React, { useState } from 'react';
import type {
  ActionSlot,
  ContentStatus,
  EnemyTier,
  Rarity,
  School,
} from '../types/domain';
import {
  RARITY_NAME,
  SCHOOL_NAME,
  SLOT_NAME,
  STATUS_NAME,
  TIER_NAME,
} from '../types/domain';

/* ───── 面板 ───── */
export function Panel({
  title,
  actions,
  children,
  tight = false,
  defaultOpen = true,
  className,
}: {
  title?: React.ReactNode;
  actions?: React.ReactNode;
  children: React.ReactNode;
  tight?: boolean;
  defaultOpen?: boolean;
  /** 附加的 CSS 类名。 */
  className?: string;
}) {
  return (
    <div className={`panel${className ? ` ${className}` : ''}`}>
      {title !== undefined && (
        <div className="panel-head">
          <span>{title}</span>
          <span className="spacer" />
          {actions}
        </div>
      )}
      <div className={`panel-body${tight ? ' tight' : ''}`}>{children}</div>
    </div>
  );
}

/* ───── 折叠块 ───── */
export function Disclosure({
  title,
  children,
  defaultOpen = false,
}: {
  title: React.ReactNode;
  children: React.ReactNode;
  defaultOpen?: boolean;
}) {
  return (
    <details className="disclosure" open={defaultOpen}>
      <summary>{title}</summary>
      <div>{children}</div>
    </details>
  );
}

/* ───── 标签 ───── */
const SCHOOL_CLASS: Record<School, string> = { returnEdge: 're', thunder: 'th', lantern: 'la' };

export function SchoolTag({ school }: { school: School }) {
  return <span className={`tag ${SCHOOL_CLASS[school]}`}>{SCHOOL_NAME[school]}</span>;
}

export function SchoolTags({ schools }: { schools: readonly School[] }) {
  return (
    <span className="tag-list">
      {schools.map((s) => (
        <SchoolTag key={s} school={s} />
      ))}
    </span>
  );
}

export function StatusTag({ status }: { status: ContentStatus }) {
  const cls = status === 'implemented' ? 'impl' : status === 'candidate' ? 'cand' : 'future';
  return <span className={`tag ${cls}`}>{STATUS_NAME[status]}</span>;
}

export function RarityTag({ rarity }: { rarity: Rarity }) {
  const cls = rarity === 'basic' ? '' : rarity === 'advanced' ? 'info' : rarity === 'dual' ? 'warn' : 'err';
  return <span className={`tag ${cls}`}>{RARITY_NAME[rarity]}</span>;
}

export function SlotTag({ slot }: { slot: ActionSlot }) {
  return <span className="tag">{SLOT_NAME[slot]}</span>;
}

export function TierTag({ tier }: { tier: EnemyTier }) {
  const cls = tier === 'normal' ? '' : tier === 'elite' ? 'warn' : 'err';
  return <span className={`tag ${cls}`}>{TIER_NAME[tier]}</span>;
}

export function Tag({ children, kind }: { children: React.ReactNode; kind?: string }) {
  return <span className={`tag ${kind ?? ''}`}>{children}</span>;
}

/* ───── 统计块 ───── */
export function Stat({
  label,
  value,
  note,
}: {
  label: React.ReactNode;
  value: React.ReactNode;
  note?: React.ReactNode;
}) {
  return (
    <div className="stat">
      <div className="k">{label}</div>
      <div className="v">{value}</div>
      {note !== undefined && <div className="n">{note}</div>}
    </div>
  );
}

export function StatRow({ children }: { children: React.ReactNode }) {
  return <div className="stat-row">{children}</div>;
}

/* ───── 提示条 ───── */
export function Callout({
  kind = 'info',
  children,
}: {
  kind?: 'info' | 'warn' | 'err' | 'ok';
  children: React.ReactNode;
}) {
  return <div className={`callout ${kind}`}>{children}</div>;
}

/* ───── 空状态 ───── */
export function Empty({ children }: { children: React.ReactNode }) {
  return <div className="empty">{children}</div>;
}

/* ───── 表单字段 ───── */
export function Field({
  label,
  hint,
  error,
  full = false,
  children,
}: {
  label: React.ReactNode;
  hint?: React.ReactNode;
  error?: React.ReactNode;
  full?: boolean;
  children: React.ReactNode;
}) {
  return (
    <div className={`field${full ? ' full' : ''}`}>
      <label>{label}</label>
      {children}
      {error ? <div className="err">{error}</div> : hint ? <div className="hint">{hint}</div> : null}
    </div>
  );
}

/* ───── 数字输入 ───── */
export function NumberInput({
  value,
  onChange,
  min,
  max,
  step = 1,
  disabled,
}: {
  value: number;
  onChange: (v: number) => void;
  min?: number;
  max?: number;
  step?: number;
  disabled?: boolean;
}) {
  const invalid =
    (min !== undefined && value < min) || (max !== undefined && value > max) || !Number.isFinite(value);
  return (
    <input
      type="number"
      className={invalid ? 'invalid' : ''}
      value={Number.isFinite(value) ? value : ''}
      min={min}
      max={max}
      step={step}
      disabled={disabled}
      onChange={(e) => {
        const v = e.target.value === '' ? 0 : Number(e.target.value);
        onChange(v);
      }}
    />
  );
}

/* ───── 多选标签组 ───── */
export function MultiToggle<T extends string>({
  options,
  value,
  onChange,
  labels,
}: {
  options: readonly T[];
  value: readonly T[];
  onChange: (next: T[]) => void;
  labels?: Record<string, string>;
}) {
  const toggle = (opt: T) => {
    if (value.includes(opt)) onChange(value.filter((x) => x !== opt));
    else onChange([...value, opt]);
  };
  return (
    <div className="row wrap">
      {options.map((opt) => (
        <button
          key={opt}
          type="button"
          className={`small${value.includes(opt) ? ' active' : ''}`}
          onClick={() => toggle(opt)}
        >
          {labels?.[opt] ?? opt}
        </button>
      ))}
    </div>
  );
}

/* ───── 模态框 ───── */
export function Modal({
  title,
  children,
  onClose,
  footer,
}: {
  title: React.ReactNode;
  children: React.ReactNode;
  onClose: () => void;
  footer?: React.ReactNode;
}) {
  return (
    <div className="modal-backdrop" onMouseDown={(e) => e.target === e.currentTarget && onClose()}>
      <div className="modal" role="dialog" aria-modal="true">
        <div className="modal-head">
          <span className="grow">{title}</span>
          <button className="ghost small" onClick={onClose} aria-label="关闭">
            ✕
          </button>
        </div>
        <div className="modal-body">{children}</div>
        {footer && <div className="modal-foot">{footer}</div>}
      </div>
    </div>
  );
}

/* ───── 确认对话框 ───── */
export function ConfirmDialog({
  title,
  message,
  confirmLabel = '确认',
  danger = true,
  onConfirm,
  onCancel,
}: {
  title: string;
  message: React.ReactNode;
  confirmLabel?: string;
  danger?: boolean;
  onConfirm: () => void;
  onCancel: () => void;
}) {
  return (
    <Modal
      title={title}
      onClose={onCancel}
      footer={
        <>
          <button onClick={onCancel}>取消</button>
          <button className={danger ? 'danger' : 'primary'} onClick={onConfirm}>
            {confirmLabel}
          </button>
        </>
      }
    >
      <div>{message}</div>
    </Modal>
  );
}

/* ───── 搜索框 ───── */
export function SearchBox({
  value,
  onChange,
  placeholder = '搜索…',
}: {
  value: string;
  onChange: (v: string) => void;
  placeholder?: string;
}) {
  return (
    <div className="row" style={{ minWidth: 180 }}>
      <input
        type="search"
        value={value}
        placeholder={placeholder}
        onChange={(e) => onChange(e.target.value)}
      />
      {value && (
        <button className="ghost small" onClick={() => onChange('')} title="清空">
          ✕
        </button>
      )}
    </div>
  );
}

/* ───── 分段选择 ───── */
export function Segmented<T extends string>({
  options,
  value,
  onChange,
}: {
  options: { value: T; label: React.ReactNode }[];
  value: T;
  onChange: (v: T) => void;
}) {
  return (
    <div className="row" style={{ gap: 0 }}>
      {options.map((o, i) => (
        <button
          key={o.value}
          type="button"
          className={`small${value === o.value ? ' active' : ''}`}
          style={{
            borderRadius: i === 0 ? '4px 0 0 4px' : i === options.length - 1 ? '0 4px 4px 0' : 0,
            marginLeft: i === 0 ? 0 : -1,
          }}
          onClick={() => onChange(o.value)}
        >
          {o.label}
        </button>
      ))}
    </div>
  );
}

/* ───── 键值列表 ───── */
export function KV({ items }: { items: [React.ReactNode, React.ReactNode][] }) {
  return (
    <dl className="kv">
      {items.map(([k, v], i) => (
        <React.Fragment key={i}>
          <dt>{k}</dt>
          <dd>{v}</dd>
        </React.Fragment>
      ))}
    </dl>
  );
}

/* ───── 进度条 ───── */
export function Bar({ value, kind }: { value: number; kind?: string }) {
  const pct = Math.max(0, Math.min(1, Number.isFinite(value) ? value : 0)) * 100;
  return (
    <div className="bar-track">
      <div className={`bar-fill ${kind ?? ''}`} style={{ width: `${pct}%` }} />
    </div>
  );
}

/* ───── 可复制的代码块 ───── */
export function CodeBlock({ text, maxHeight = 260 }: { text: string; maxHeight?: number }) {
  const [copied, setCopied] = useState(false);
  return (
    <div style={{ position: 'relative' }}>
      <button
        className="small ghost"
        style={{ position: 'absolute', right: 6, top: 6 }}
        onClick={() => {
          navigator.clipboard?.writeText(text);
          setCopied(true);
          setTimeout(() => setCopied(false), 1500);
        }}
      >
        {copied ? '已复制' : '复制'}
      </button>
      <pre
        className="mono"
        style={{
          background: 'var(--bg-0)',
          border: '1px solid var(--line-1)',
          borderRadius: 4,
          padding: '8px 10px',
          margin: 0,
          maxHeight,
          overflow: 'auto',
          fontSize: 11,
          color: 'var(--text-2)',
          whiteSpace: 'pre-wrap',
          wordBreak: 'break-all',
        }}
      >
        {text}
      </pre>
    </div>
  );
}

/* ───── 文件下载 ───── */
export function downloadText(filename: string, text: string, mime = 'application/json;charset=utf-8') {
  const blob = new Blob([text], { type: mime });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = filename;
  document.body.appendChild(a);
  a.click();
  a.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

/* ───── 排序表头 ───── */
export function SortableTh<T extends string>({
  field,
  current,
  dir,
  onSort,
  children,
  className,
}: {
  field: T;
  current: T;
  dir: 'asc' | 'desc';
  onSort: (f: T) => void;
  children: React.ReactNode;
  className?: string;
}) {
  return (
    <th className={className} onClick={() => onSort(field)}>
      {children}
      {current === field && <span className="dim"> {dir === 'asc' ? '▲' : '▼'}</span>}
    </th>
  );
}

/** 简易排序 hook。 */
export function useSort<T extends string>(initial: T) {
  const [field, setField] = useState<T>(initial);
  const [dir, setDir] = useState<'asc' | 'desc'>('asc');
  const toggle = (f: T) => {
    if (f === field) setDir(dir === 'asc' ? 'desc' : 'asc');
    else {
      setField(f);
      setDir('asc');
    }
  };
  return { field, dir, toggle };
}
