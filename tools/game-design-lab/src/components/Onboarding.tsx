/**
 * 首次使用引导。
 *
 * 任务要求：
 *   - 优先建立三个真实操作任务，而不是强制阅读大段教程。
 *   - 每一步对应真实可操作控件。
 *   - 用户能够跳过和退出，能够重新开始。
 *   - 教程数据不得污染正式工作区。
 *   - 不允许通过虚假点击演示冒充实际交互。
 *
 * 做法：引导浮在页面右下角，不遮挡内容。每一步只说「现在去点哪里」，
 * 用户真的去操作后引导才推进。检测的是工作台里真实发生的变化，
 * 不是模拟点击。
 */

import React, { useEffect, useState } from 'react';
import { useLab } from '../store/useLab';
import type { PageKey } from '../lib/nav';

export interface OnboardingTask {
  id: string;
  title: string;
  /** 为什么做这一步。 */
  why: string;
  /** 现在去做什么。 */
  instruction: string;
  /** 要跳到哪个页面。 */
  target: PageKey;
  /** 完成的判定条件（读真实状态）。 */
  done: (state: OnboardingState) => boolean;
}

export interface OnboardingCounts {
  techniqueCount: number;
  buildCount: number;
  trialCount: number;
  configVersion: number;
}

export interface OnboardingState extends OnboardingCounts {
  baseline: OnboardingCounts;
}

const STORAGE_KEY = 'lingguan-lab-onboarding-done';

/** 三个真实操作任务。 */
export const TASKS: OnboardingTask[] = [
  {
    id: 'technique',
    title: '任务一：创建一张剑诀',
    why: '剑诀是改变一个动作后果的东西。先自己做一张，看看它怎么运作。',
    instruction: '点下面的按钮进入剑诀列表，点「+ 新建」，然后给它起个名字、写一句话效果，再点保存。',
    target: 'tech-list',
    done: (s) => s.techniqueCount > s.baseline.techniqueCount,
  },
  {
    id: 'build',
    title: '任务二：搭配一套剑谱',
    why: '剑诀要装进动作槽才生效。装好后可以看到哪些组合被激活了。',
    instruction: '进入「构筑搭配」，新建一套构筑，把刚才的剑诀装进一个动作槽。',
    target: 'tech-builds',
    done: (s) => s.buildCount > s.baseline.buildCount,
  },
  {
    id: 'analysis',
    title: '任务三：分析一次战斗结果',
    why: '设计好不好，要看测试数据。这一步让你看到不同设计的实际区别。',
    instruction: '进入「战斗分析」，点「导入测试结果」，选择一份 balance.csv 或日志文件。',
    target: 'ana-import',
    done: (s) => s.trialCount > s.baseline.trialCount,
  },
];

type Baseline = OnboardingCounts;

export function Onboarding({ onGo, onClose }: { onGo: (p: PageKey) => void; onClose: () => void }) {
  const config = useLab((s) => s.config);
  const trials = useLab((s) => s.trials);

  /** 任务开始时的基线。只有超过基线才算完成。 */
  const [baseline, setBaseline] = useState<Baseline | null>(null);
  const [step, setStep] = useState(0);
  const [minimized, setMinimized] = useState(false);

  const current: OnboardingCounts = {
    techniqueCount: config.techniques.length,
    buildCount: config.builds.length,
    trialCount: trials.length,
    configVersion: config.configVersion,
  };

  const state: OnboardingState = {
    ...current,
    baseline: baseline ?? current,
  };

  useEffect(() => {
    if (baseline) return;
    setBaseline({
      techniqueCount: config.techniques.length,
      buildCount: config.builds.length,
      trialCount: trials.length,
      configVersion: config.configVersion,
    });
    // 只在挂载时记录一次基线
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const task = TASKS[step];
  const done = baseline ? task.done(state) : false;
  const allDone = baseline ? TASKS.every((t) => t.done(state)) : false;

  const finish = () => {
    try {
      localStorage.setItem(STORAGE_KEY, '1');
    } catch {
      // 忽略
    }
    onClose();
  };

  const restart = () => {
    setBaseline({
      techniqueCount: config.techniques.length,
      buildCount: config.builds.length,
      trialCount: trials.length,
      configVersion: config.configVersion,
    });
    setStep(0);
  };

  if (minimized) {
    return (
      <div className="onboard-min">
        <button onClick={() => setMinimized(false)}>新手引导（{step + 1}/{TASKS.length}）</button>
        <button className="ghost" onClick={finish} title="不再显示">
          关闭
        </button>
      </div>
    );
  }

  return (
    <aside className="onboard" role="dialog" aria-label="新手引导">
      <div className="onboard-head">
        <span className="onboard-progress">
          新手引导 {step + 1} / {TASKS.length}
        </span>
        <span className="grow" />
        <button className="ghost small" onClick={() => setMinimized(true)} title="收起到角落">
          收起
        </button>
        <button className="ghost small" onClick={finish} title="跳过引导">
          跳过
        </button>
      </div>

      {allDone ? (
        <div className="onboard-body">
          <div className="onboard-title">三个任务都完成了</div>
          <p>你已经走过这个工具的核心流程：设计内容、搭配组合、用数据验证。</p>
          <div className="row" style={{ justifyContent: 'flex-end' }}>
            <button className="primary" onClick={finish}>
              完成
            </button>
          </div>
        </div>
      ) : (
        <div className="onboard-body">
          <div className="onboard-title">{task.title}</div>
          <p className="onboard-why">{task.why}</p>
          <div className="onboard-do">
            <div className="onboard-do-label">现在去做什么</div>
            <div>{task.instruction}</div>
          </div>

          {done ? (
            <div className="onboard-done">
              <span>完成了。</span>
              <button
                className="primary small"
                onClick={() => {
                  if (step < TASKS.length - 1) setStep(step + 1);
                }}
              >
                {step < TASKS.length - 1 ? '下一个任务' : '完成'}
              </button>
            </div>
          ) : (
            <div className="onboard-actions">
              <button className="primary" onClick={() => onGo(task.target)}>
                去这一步
              </button>
              <button className="ghost small" onClick={() => setStep((s) => (s + 1) % TASKS.length)}>
                先跳过这个
              </button>
            </div>
          )}

          <div className="onboard-steps">
            {TASKS.map((t, i) => (
              <button
                key={t.id}
                className={`onboard-dot${i === step ? ' active' : ''}${baseline && t.done(state) ? ' done' : ''}`}
                onClick={() => setStep(i)}
                title={t.title}
                aria-label={t.title}
              />
            ))}
            <span className="grow" />
            <button className="ghost small" onClick={restart} title="从头开始">
              重新开始
            </button>
          </div>
        </div>
      )}
    </aside>
  );
}

/** 是否需要显示引导。 */
export function shouldShowOnboarding(): boolean {
  try {
    return !localStorage.getItem(STORAGE_KEY);
  } catch {
    return false;
  }
}

/** 重新打开引导。 */
export function resetOnboarding(): void {
  try {
    localStorage.removeItem(STORAGE_KEY);
  } catch {
    // 忽略
  }
}
