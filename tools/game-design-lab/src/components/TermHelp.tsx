/**
 * 术语解释入口。
 *
 * 在需要的位置显示一个问号，点击后展示：这是什么、为什么重要、怎样判断、一个游戏例子。
 */

import React, { useState } from 'react';
import { TERMS } from '../lib/glossary';

export function TermHelp({ term, label }: { term: string; label?: React.ReactNode }) {
  const [open, setOpen] = useState(false);
  const t = TERMS[term];
  if (!t) return <>{label}</>;

  return (
    <span className="term-help">
      {label !== undefined && <span className="term-label">{label}</span>}
      <button
        type="button"
        className="term-q"
        onClick={(e) => {
          e.stopPropagation();
          setOpen((v) => !v);
        }}
        aria-label={`解释「${t.plain}」`}
        title={`什么是${t.plain}？`}
      >
        ?
      </button>
      {open && (
        <div className="term-pop" onClick={(e) => e.stopPropagation()}>
          <div className="term-pop-head">
            <strong>{t.plain}</strong>
            {t.technical && t.technical !== t.plain && <span className="term-tech">{t.technical}</span>}
            <button type="button" className="term-close" onClick={() => setOpen(false)} aria-label="关闭">
              ×
            </button>
          </div>
          <dl className="term-dl">
            <dt>这是什么</dt>
            <dd>{t.what}</dd>
            <dt>为什么重要</dt>
            <dd>{t.why}</dd>
            <dt>怎样判断</dt>
            <dd>{t.howToJudge}</dd>
            <dt>游戏里的例子</dt>
            <dd>{t.example}</dd>
          </dl>
        </div>
      )}
    </span>
  );
}

/** 术语表页：列出全部术语。 */
export function GlossaryList() {
  const list = Object.values(TERMS);
  return (
    <div className="glossary">
      {list.map((t) => (
        <div key={t.key} className="glossary-item">
          <div className="glossary-head">
            <strong>{t.plain}</strong>
            {t.technical && t.technical !== t.plain && <span className="term-tech">{t.technical}</span>}
          </div>
          <dl className="term-dl">
            <dt>这是什么</dt>
            <dd>{t.what}</dd>
            <dt>为什么重要</dt>
            <dd>{t.why}</dd>
            <dt>怎样判断</dt>
            <dd>{t.howToJudge}</dd>
            <dt>游戏里的例子</dt>
            <dd>{t.example}</dd>
          </dl>
        </div>
      ))}
    </div>
  );
}
