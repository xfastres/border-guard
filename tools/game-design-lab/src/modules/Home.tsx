/**
 * 首页。
 *
 * 只回答一个问题：「我现在可以做什么？」
 *
 * 刻意不展示的东西（这些在「更多工具」里仍然可以看）：
 *   原始 JSON、Schema 版本、大量字段计数、全部配置校验结果、
 *   大段工程说明、复杂统计图表、文件路径与源码行号。
 */

import React, { useMemo } from 'react';
import { useLab } from '../store/useLab';
import type { PageKey } from '../lib/nav';
import { deriveAttention, deriveRecent, MAX_ATTENTION } from '../lib/attention';

interface Props {
  onGo: (page: PageKey, targetId?: string) => void;
}

interface QuickStart {
  key: string;
  title: string;
  desc: string;
  action: string;
  target: PageKey;
}

/** 四个主要入口。 */
const QUICK_START: QuickStart[] = [
  {
    key: 'technique',
    title: '设计一张剑诀',
    desc: '改变普通攻击、闪避、飞剑或重击的效果。',
    action: '开始设计',
    target: 'tech-list',
  },
  {
    key: 'build',
    title: '搭配一套剑谱',
    desc: '把剑诀装进五个动作槽，看它们怎么互相配合。',
    action: '开始搭配',
    target: 'tech-builds',
  },
  {
    key: 'wave',
    title: '设计一波妖潮',
    desc: '在时间轴上安排什么时候出现什么敌人。',
    action: '开始设计',
    target: 'wave-editor',
  },
  {
    key: 'analysis',
    title: '分析战斗数据',
    desc: '导入测试结果，看不同流派之间的区别。',
    action: '导入数据',
    target: 'ana-import',
  },
];

export function HomePage({ onGo }: Props) {
  const config = useLab((s) => s.config);
  const trials = useLab((s) => s.trials);
  const batches = useLab((s) => s.batches);

  const attention = useMemo(() => deriveAttention(config, trials, batches), [config, trials, batches]);
  const recent = useMemo(() => deriveRecent(config, 4), [config]);

  const kindLabel = { technique: '剑诀', build: '构筑', wave: '怪潮', enemy: '敌人' };

  return (
    <div className="home">
      <header className="home-head">
        <h1>失落灵关 · 设计工作台</h1>
        <p>选一件事开始。不确定从哪开始，就先看下面的「值得关注的问题」。</p>
      </header>

      {/* 快速开始 */}
      <section className="home-section">
        <h2>快速开始</h2>
        <div className="quick-grid">
          {QUICK_START.map((q) => (
            <button key={q.key} className="quick-card" onClick={() => onGo(q.target)}>
              <span className="quick-title">{q.title}</span>
              <span className="quick-desc">{q.desc}</span>
              <span className="quick-action">{q.action} →</span>
            </button>
          ))}
        </div>
      </section>

      {/* 需要关注的问题 */}
      <section className="home-section">
        <h2>
          当前值得关注的问题
          {attention.length > 0 && <span className="count">{attention.length}</span>}
        </h2>
        {attention.length === 0 ? (
          <p className="home-calm">目前没有发现需要立刻处理的问题。</p>
        ) : (
          <div className="attention-list">
            {attention.map((a) => (
              <div key={a.id} className={`attention-item ${a.severity}`}>
                <div className="attention-body">
                  <div className="attention-title">{a.title}</div>
                  <div className="attention-why">{a.why}</div>
                </div>
                <button className="attention-action" onClick={() => onGo(a.target, a.targetId)}>
                  {a.actionLabel}
                </button>
              </div>
            ))}
            {attention.length === MAX_ATTENTION && (
              <p className="home-more">
                还有其他校验提示。完整结果在「更多工具 → 原始配置」。
              </p>
            )}
          </div>
        )}
      </section>

      {/* 继续上次工作 */}
      {recent.length > 0 && (
        <section className="home-section">
          <h2>继续上次工作</h2>
          <div className="recent-list">
            {recent.map((r) => (
              <button key={r.id} className="recent-item" onClick={() => onGo(r.target, r.targetId)}>
                <span className="recent-kind">{kindLabel[r.kind]}</span>
                <span className="recent-name">{r.name}</span>
                <span className="recent-summary">{r.summary}</span>
              </button>
            ))}
          </div>
        </section>
      )}
    </div>
  );
}
