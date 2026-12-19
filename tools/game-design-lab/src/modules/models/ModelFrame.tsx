/**
 * 数值模型的教学化外壳。
 *
 * 任务要求的顺序：
 *   1. 这个模型解决什么问题？
 *   2. 用游戏中的例子解释。
 *   3. 提供可以调整的参数。
 *   4. 实时显示结果。
 *   5. 解释为什么出现这个结果。
 *   6. 说明实际游戏中如何验证。
 *   7. 展开查看完整公式和限制。
 *
 * 做法：在现有模型外面包一层教学引导，不改动模型本身的计算。
 */

import React, { useState } from 'react';

export interface ModelTeaching {
  /** 1. 解决什么问题 */
  problem: string;
  /** 2. 游戏中的例子 */
  example: string;
  /** 5. 为什么出现这个结果 */
  whyItHappens: string;
  /** 6. 实际游戏中如何验证 */
  howToVerify: string;
  /** 7. 完整公式与限制（折叠） */
  formula: string;
  limits: string[];
}

export function ModelFrame({
  title,
  teaching,
  children,
}: {
  title: string;
  teaching: ModelTeaching;
  children: React.ReactNode;
}) {
  const [showFormula, setShowFormula] = useState(false);

  return (
    <div className="model-frame">
      <h2 className="model-title">{title}</h2>

      {/* 1. 解决什么问题 */}
      <section className="teach-step">
        <div className="teach-num">1</div>
        <div className="teach-body">
          <div className="teach-q">这个模型解决什么问题？</div>
          <div className="teach-a">{teaching.problem}</div>
        </div>
      </section>

      {/* 2. 游戏中的例子 */}
      <section className="teach-step">
        <div className="teach-num">2</div>
        <div className="teach-body">
          <div className="teach-q">用游戏里的例子说</div>
          <div className="teach-a">{teaching.example}</div>
        </div>
      </section>

      {/* 3 + 4. 参数与结果 */}
      <section className="teach-step">
        <div className="teach-num">3</div>
        <div className="teach-body">
          <div className="teach-q">拖动下面的参数，看结果怎么变</div>
          <div className="teach-a">{children}</div>
        </div>
      </section>

      {/* 5. 为什么 */}
      <section className="teach-step">
        <div className="teach-num">4</div>
        <div className="teach-body">
          <div className="teach-q">为什么会出现这个结果？</div>
          <div className="teach-a">{teaching.whyItHappens}</div>
        </div>
      </section>

      {/* 6. 如何验证 */}
      <section className="teach-step">
        <div className="teach-num">5</div>
        <div className="teach-body">
          <div className="teach-q">在游戏里怎么验证？</div>
          <div className="teach-a">{teaching.howToVerify}</div>
        </div>
      </section>

      {/* 7. 公式与限制 */}
      <section className="teach-step">
        <div className="teach-num">6</div>
        <div className="teach-body">
          <button className="small ghost" onClick={() => setShowFormula((v) => !v)}>
            {showFormula ? '收起完整公式与限制' : '展开完整公式与限制'}
          </button>
          {showFormula && (
            <div className="teach-formula">
              <div className="teach-label">计算方式</div>
              <pre className="mono">{teaching.formula}</pre>
              <div className="teach-label" style={{ marginTop: 10 }}>这个模型忽略了什么</div>
              <ul>
                {teaching.limits.map((l, i) => (
                  <li key={i}>{l}</li>
                ))}
              </ul>
            </div>
          )}
        </div>
      </section>
    </div>
  );
}

/** 四套模型的教学文案。 */
export const TEACHING = {
  backlog: {
    problem:
      '怪物出得比玩家杀得快时，场上会越积越多。这个模型帮你提前看出「哪一段时间会失控」，不用真的跑一遍才知道。',
    example:
      '如果每秒出现 20 只怪，而玩家每秒只能击杀 15 只，那么每秒会多出 5 只。假设没有其他移除机制，60 秒后会额外积压 300 只。',
    whyItHappens:
      '入场速度持续大于击杀速度时，存活数量会一路上升。两者相等时保持不变，入场小于击杀时积压会慢慢消化。曲线往上翘说明这一段的压力在累积。',
    howToVerify:
      '在游戏里跑这一段时间，观察场上敌人数量是否真的持续上升。如果模型预测会积压但实际没有，说明你的范围攻击或怪物容量上限比模型假设的更强，需要把参数调高再算一次。',
    formula:
      '每一步：\n  入场数 = 该时刻各片段的 (每次数量 ÷ 刷怪间隔) 之和\n  击杀数 = min(存活数, 每秒击杀数 × 成长系数 × 波动)\n  存活数 = 上一步存活数 + 入场数 − 击杀数\n  同屏上限：存活数不超过 aliveBudget（可关闭）',
    limits: [
      '忽略了范围攻击的反馈：敌人越密集，范围伤害越高，击杀速度会跟着涨。',
      '假设玩家站在原地不动，没有走位和聚怪。',
      '同屏上限只是简单封顶，没有模拟怪物容量满了之后的行为。',
      '击杀速度用固定成长曲线加随机波动，不是真实玩家的操作曲线。',
    ],
  },
  growth: {
    problem:
      '攻击力提升了，玩家却常常感觉不到。这个模型帮你理解「为什么数值涨了，体感却没变」。',
    example:
      '敌人有 100 血，你的普攻打 34，需要 3 次。升级后打 37，还是 3 次。攻击力涨了 10%，清怪效率完全没变。',
    whyItHappens:
      '清怪效率取决于「需要打几次」，而不是攻击力本身。当攻击力的提升没有跨过「少打一次」的门槛时，效率没有任何变化。这就是为什么小幅提升常常没有体感。',
    howToVerify:
      '在游戏里实际打同一批怪，数一数升级前后各需要几次。如果次数没变，说明这次升级对清怪效率确实没有帮助。',
    formula:
      '需要攻击次数 = ceil(敌人生命 ÷ 单次伤害)\n清怪效率变化 = (升级前次数 − 升级后次数) ÷ 升级前次数\n攻击次数变化率 = (升级后伤害 − 升级前伤害) ÷ 升级前伤害',
    limits: [
      '只算单次伤害，没有考虑暴击、技能连携和范围伤害。',
      '假设敌人生命固定，没有考虑精英和首领。',
      '「体感」还受动画时长、击退、怪物移动速度影响，这个模型完全没有涉及。',
      '不主张任何通用的感知阈值，只提出候选假设。',
    ],
  },
  pacing: {
    problem:
      '一场战斗什么时候该紧、什么时候该松。这个模型帮你把「压力曲线」画出来，看清楚哪里是高峰、哪里是喘息。',
    example:
      '开局 30 秒让玩家熟悉操作（低压），随后 1 分钟逐渐加压（成长），第 2 分钟到高峰（高压），之后给 20 秒喘息，再进入下一轮。',
    whyItHappens:
      '压力是「同一时刻涌入的敌人数量」和「玩家当前能力」的比值。持续高压之后给一段低压，玩家才能消化刚才学到的东西；一直高压会让玩家疲劳，一直低压会让玩家无聊。',
    howToVerify:
      '让真人试玩这一段，问两个问题：刚才哪一段最紧张？哪一段觉得无聊？真人感受和曲线对不上的地方就是需要调整的地方。',
    formula:
      '压力值 = 该时刻入场速度 ÷ 该时刻击杀能力\n阶段占比 = 各阶段时长 ÷ 总时长\n积累压力 = 压力值超过阈值的时间累计',
    limits: [
      '压力只是数量比值，不代表玩家实际感受。',
      '不声称可以通过公式计算玩家是否进入心流。',
      '没有考虑玩家的成长、构筑变化和技能解锁。',
      '「高峰」「喘息」的划分是候选设计，不是验证过的规律。',
    ],
  },
  montecarlo: {
    problem:
      '只跑一局得到的结论可能完全是运气。这个模型用同一组数据重复抽样，让你看到「跑 10 局和跑 600 局，结论差多少」。',
    example:
      '只跑 1 局，A 构筑比 B 快 2 秒。跑 100 局后发现两者平均只差 0.1 秒，而且这个差异可能只是随机波动。',
    whyItHappens:
      '每一局的结果都带随机性（敌人位置、暴击、怪物走位）。样本少时，个别极端局会主导平均值。样本增加后，极端值被平均掉，真实差异才显现出来。',
    howToVerify:
      '把同一份数据分别按 10 局、50 局、100 局、600 局抽样，看均值和区间怎么变。如果区间在样本增加后明显收窄，说明原来的结论不可靠。',
    formula:
      '从已有记录中有放回地抽取 N 条，计算均值、中位数与分位数。\n重复若干轮得到均值的分布，取其 2.5% 与 97.5% 分位作为区间。',
    limits: [
      '这是对已有数据的重抽样，不是重新跑游戏模拟。',
      '数据不足时不会伪造模拟结果，只会如实说明样本不够。',
      '抽样假设各局独立，实际游戏里同一局内的多次事件并不独立。',
    ],
  },
} satisfies Record<string, ModelTeaching>;
