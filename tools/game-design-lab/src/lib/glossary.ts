/**
 * 统一术语解释。
 *
 * 任务要求：
 *   - 默认尽可能使用通俗中文。
 *   - 每个专业概念在需要的位置提供问号或解释入口。
 *   - 点击后展示：这是什么、为什么重要、怎样判断、一个具体游戏例子。
 *   - 禁止用另一个更加复杂的术语解释当前术语。
 */

export interface Term {
  key: string;
  /** 界面上显示的通俗说法。 */
  plain: string;
  /** 专业说法（括号里补充，不作为主标题）。 */
  technical: string;
  /** 这是什么。 */
  what: string;
  /** 为什么重要。 */
  why: string;
  /** 怎样判断。 */
  howToJudge: string;
  /** 一个具体游戏例子。 */
  example: string;
}

export const TERMS: Record<string, Term> = {
  dps: {
    key: 'dps',
    plain: '每秒有效伤害',
    technical: 'DPS',
    what: '平均每秒能打掉敌人多少生命值。',
    why: '用来比较不同构筑的输出能力。数值高说明打得快。',
    howToJudge: '同样条件下数值越高越好。但要注意它只反映输出，不反映生存和容错。',
    example: '一套构筑每秒打 500 血，另一套每秒打 400 血。清理同样 100 只怪，前者通常更快。',
  },
  p95: {
    key: 'p95',
    plain: '95% 的对局不超过这个值',
    technical: 'P95',
    what: '把全部对局从快到慢排队，排在前 95% 位置的那个数。',
    why: '平均值会被少数极端情况拉偏，P95 能告诉你「大多数时候有多慢」。',
    howToJudge: 'P95 比平均值大很多，说明结果不稳定，偶尔会特别慢。样本少于 20 局时不可靠。',
    example: '清场时间平均 5 秒，P95 是 12 秒。说明大多数局 5 秒左右，但有 5% 的局要 12 秒以上。',
  },
  p99: {
    key: 'p99',
    plain: '99% 的对局不超过这个值',
    technical: 'P99',
    what: '把全部对局排队，排在前 99% 位置的那个数。',
    why: '用来发现最坏情况。如果 P99 比 P95 大很多，说明有极少数对局出现了严重问题。',
    howToJudge: '样本少于 100 局时基本不可靠，不要用它下结论。',
    example: 'P99 是 30 秒而 P95 只有 12 秒，说明有个别对局卡了很久，需要查原因。',
  },
  median: {
    key: 'median',
    plain: '中位数',
    technical: 'P50',
    what: '把全部对局排队，正中间那个数。一半对局比它快，一半比它慢。',
    why: '比平均值更不容易被极端情况影响，更接近「典型的一局」。',
    howToJudge: '中位数和平均值差很多，说明分布不均匀，有极端值。',
    example: '10 局里有 9 局是 5 秒，1 局是 50 秒。平均值是 9.5 秒，中位数是 5 秒。中位数更能代表常态。',
  },
  std: {
    key: 'std',
    plain: '波动大小',
    technical: '标准差',
    what: '各局结果偏离平均值的程度。数值越大说明忽快忽慢。',
    why: '稳定的构筑更容易预测，玩家体验也更一致。',
    howToJudge: '和平均值一起看。波动大于平均值的一半，说明结果很不稳定。',
    example: '平均 5 秒、波动 0.5 秒，说明每次都差不多。平均 5 秒、波动 4 秒，说明时快时慢。',
  },
  ci: {
    key: 'ci',
    plain: '这个差异有多可信',
    technical: '置信区间',
    what: '一个范围。如果它不包含 0，说明差异很可能是真实的；如果包含 0，差异可能只是随机波动。',
    why: '只跑几局得到的差异可能只是运气。置信区间帮你判断这个差异值不值得相信。',
    howToJudge: '区间很宽说明数据不够；区间跨过 0 说明差异不可靠。增加测试局数能收窄区间。',
    example: '手动操作比自动快 0.02 秒，区间是 [-0.5, 0.5]。它跨过了 0，说明这 0.02 秒可能只是偶然。',
  },
  seed: {
    key: 'seed',
    plain: '随机种子',
    technical: 'seed',
    what: '一个编号，用来让随机事件（敌人位置、暴击等）按完全相同的方式发生。',
    why: '相同种子下重复测试，差异就只可能来自你的改动，而不是运气。',
    howToJudge: '比较两组结果时，必须保证种子相同，否则结论不可信。',
    example: '用种子 20261217 跑两次，敌人站位完全一样。把构筑换成另一套再跑，差异就是构筑造成的。',
  },
  pairing: {
    key: 'pairing',
    plain: '配对样本',
    technical: 'paired samples',
    what: '在完全相同的实验条件下（相同种子、场景、构筑等）分别跑两组设计，然后一对一比较。',
    why: '消除了「运气差异」，剩下的差异才可能来自设计本身。',
    howToJudge: '配对数越多结论越可靠。配对数少于 2 时无法比较。',
    example: '同一个种子、同一个场景，A 构筑 5 秒、B 构筑 6 秒。这两个数可以直接相减，得到 1 秒的差异。',
  },
  cooldown: {
    key: 'cooldown',
    plain: '内置冷却',
    technical: 'internal cooldown',
    what: '触发一次后，至少要等这么久才能再次触发。',
    why: '防止技能在一次出招里反复触发，避免伤害无限叠加。',
    howToJudge: '能互相触发的两个技能，至少要有一个带内置冷却，否则有失控风险。',
    example: '落雷触发后冷却 0.5 秒。那么即使连续命中，也只会每 0.5 秒落一次雷。',
  },
  triggerchain: {
    key: 'triggerchain',
    plain: '触发链',
    technical: 'trigger chain',
    what: '一张剑诀触发另一张，另一张又触发第三张，形成的一串连锁。',
    why: '触发链越长，伤害叠得越高，也越容易失控。',
    howToJudge: '检查链条里是否有循环（回到起点）。有循环就必须有冷却或触发上限。',
    example: '普攻命中 → 产生剑影 → 剑影命中 → 召唤落雷 → 落雷又触发普攻特效。这是一条五环链。',
  },
  effectivedamage: {
    key: 'effectivedamage',
    plain: '有效伤害',
    technical: 'effective damage',
    what: '实际打掉的生命值。打死一只怪时溢出的部分不算。',
    why: '溢出伤害不带来任何收益，统计时必须排除，否则会高估输出。',
    howToJudge: '同样条件下有效伤害越高越好。',
    example: '怪只剩 10 血，你打了 100 伤害。有效伤害是 10，不是 100。',
  },
  whiff: {
    key: 'whiff',
    plain: '空放率',
    technical: 'whiff rate',
    what: '放出技能但没打中敌人的比例。',
    why: '空放意味着这次出招浪费了，还可能让你陷入危险。',
    howToJudge: '越低越好。注意：技能从未施放时没有空放率，不要当成 0。',
    example: '放了 10 次重击，3 次没打中，空放率就是 30%。',
  },
  backlog: {
    key: 'backlog',
    plain: '敌人积压',
    technical: 'backlog',
    what: '场上敌人越打越多，玩家来不及清理的现象。',
    why: '积压失控时玩家会被淹没，是最常见的失败原因。',
    howToJudge: '每秒出怪数持续大于每秒击杀数就会积压。观察存活数量是否一路上升。',
    example: '每秒出 20 只、每秒只能杀 15 只，60 秒后会多出 300 只。',
  },
  successrate: {
    key: 'successrate',
    plain: '成功率',
    technical: 'success rate',
    what: '达成场景目标的局数占总局数的比例。',
    why: '衡量一套设计有多稳。',
    howToJudge: '不同类型的场景要分开算。清场、首领、生存是三回事，不能混在一起。',
    example: '100 局里清场成功 87 局，清场成功率就是 87%。',
  },
  selectionbias: {
    key: 'selectionbias',
    plain: '选择性偏差',
    technical: 'selection bias',
    what: '只统计了某一类对局（通常是成功的），导致结论不能推广到全部情况。',
    why: '会让你高估一套设计的实际表现。',
    howToJudge: '看到「只统计成功的局」就要警惕：这时比较的是成功局之间的快慢，不是整体强弱。',
    example: '只统计清场成功的局，得出 A 比 B 快 2 秒。但 A 经常失败，B 很少失败。实际 B 更稳。',
  },
  preset: {
    key: 'preset',
    plain: '构筑',
    technical: 'preset',
    what: '一套预先搭配好的剑诀组合，代表一种打法流派。',
    why: '用来比较不同打法在同样条件下的表现。',
    howToJudge: '比较构筑时必须保持种子、场景、操作策略一致。',
    example: '「九霄雷剑」是回锋加鸣雷的组合，「焚天剑阵」是回锋加燃灯的组合。',
  },
  strategy: {
    key: 'strategy',
    plain: '操作策略',
    technical: 'strategy',
    what: '玩家怎么操作：是否手动放技能、怎么瞄准、怎么走位。',
    why: '同一个构筑，不同操作方式结果差别很大。',
    howToJudge: '比较操作策略时必须保持构筑和种子一致。',
    example: '「slash」是纯自动连斩不手动放技能，「cast」是手动放重击和飞剑。',
  },
  fixture: {
    key: 'fixture',
    plain: '测试夹具',
    technical: 'fixture',
    what: '为了验证工具本身而造的测试数据，不是真实游戏运行结果。',
    why: '把测试数据当成真实结果会得出错误结论。',
    howToJudge: '界面上标了「测试数据」的就不能用它做设计决策。',
    example: '演武场里摆成一条直线的敌人阵型，是用来测某个机制的，不是正式关卡。',
  },
  theoretical: {
    key: 'theoretical',
    plain: '理论估算',
    technical: 'theoretical estimate',
    what: '按公式算出来的数，不是实际跑出来的结果。',
    why: '理论值可以快速比较设计，但不代表实机表现。',
    howToJudge: '看到「理论估算」标记就说明这个数只供参考，需要用真实模拟验证。',
    example: '按伤害倍率算出来每秒 500 伤害，但实际打起来敌人会走位、会死，实际可能只有 300。',
  },
};

/** 术语的中文名（用于把专业词替换成通俗说法）。 */
export function plainName(key: string): string {
  return TERMS[key]?.plain ?? key;
}

/** 术语的技术名。 */
export function technicalName(key: string): string {
  return TERMS[key]?.technical ?? '';
}
