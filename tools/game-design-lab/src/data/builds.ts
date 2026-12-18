/**
 * 12 套核心候选构筑。
 *
 * 全部是候选设计（status: 'candidate'），不是已确认的正式游戏内容。
 * 每套构筑只使用适用槽位匹配的剑诀，不使用冲突剑诀。
 * 所有强度结论都是理论估算，未经真实游戏模拟。
 */

import type { Build } from '../types/domain';

export const BUILDS: Build[] = [
  {
    id: 'build-shadow-flurry',
    name: '残影连斩流',
    status: 'candidate',
    slots: {
      light: ['re-b01', 're-b08'],
      heavy: ['re-b14'],
      dash: ['re-b02'],
      flying: ['re-b07'],
      ult: [],
    },
    tags: ['回锋', '普攻', '残影', '时间差', '入门'],
    summary: '把普攻变成两段：本体先斩，剑影稍后复斩同一个扇面。',
    playstyle:
      '贴近敌群连续普攻。本体斩击先清掉前排，0.11 秒后的剑影复斩补上后排。叠痕让连续命中不断档。因为两段都打在同一个扇面，玩家要主动把敌人聚到一条线上，而不是四处追。',
    keyActions: '走位把敌人拉成一条线 → 站定连斩 → 用闪避的归位回到安全侧再继续。',
    weaknesses: '完全依赖普攻扇面，遇到重甲阻挡时输出骤降。没有任何续航，承伤全靠走位。',
    notes: '回锋入门构筑。机制全部来自已实现的普攻剑影（CombatSimulation.cs:553-575）。',
  },
  {
    id: 'build-myriad-return',
    name: '万剑回锋流',
    status: 'candidate',
    slots: {
      light: ['re-b06'],
      heavy: ['re-b03'],
      dash: ['re-a09'],
      flying: ['re-b20', 're-b13'],
      ult: [],
    },
    tags: ['回锋', '飞剑', '回返', '清场', '中距离'],
    summary: '飞剑出去还会回来，用回返路径反复切割同一片区域。',
    playstyle:
      '先用影阵把飞剑铺开，再让剑归把飞剑拉回手中，回程再打一遍。中距离作战，不需要贴身。借影换位让玩家可以穿过敌群换到另一侧，把回返路径拉长。',
    keyActions: '放飞剑 → 穿怪换位 → 让回程路径穿过密集处。',
    weaknesses: '飞剑冷却 2.9 秒，中间有明显的输出空窗。单挑首领时回返路径太短，收益低。',
    notes: '依赖当前游戏已有的飞剑追踪与穿透（CombatSimulation.cs:1359-1419）。',
  },
  {
    id: 'build-thunder-chain',
    name: '雷霆传导流',
    status: 'candidate',
    slots: {
      light: ['th-b01', 'th-a02'],
      heavy: ['th-b07'],
      dash: ['th-b10'],
      flying: ['th-b19'],
      ult: [],
    },
    tags: ['鸣雷', '传导', '多目标', '清场', '分散'],
    summary: '在分散目标之间跳跃，敌人越散越强。',
    playstyle:
      '不需要聚怪。长链让普攻命中后向 265 像素内最近目标传导，链雷留痕让带印目标继续传。玩家要做的是调整朝向，让传导链从一个敌人跳到下一个，而不是把敌人挤在一起。',
    keyActions: '站在敌群边缘 → 朝向指向最远的目标 → 让传导链横穿整片。',
    weaknesses: '敌人密集抱团时传导收益下降（最近目标太近，链短）。单挑时传导完全失效。',
    notes: '传导机制已实现（CombatSimulation.cs:1170-1196），2 跳、265 像素、48% 伤害。',
  },
  {
    id: 'build-thunder-burst',
    name: '蓄雷爆发流',
    status: 'candidate',
    slots: {
      light: ['th-b02'],
      heavy: ['th-b03', 'th-a10'],
      dash: ['th-a05'],
      flying: ['th-b05'],
      ult: [],
    },
    tags: ['鸣雷', '积蓄', '爆发', '精英', '节奏'],
    summary: '先叠雷印，再用重击一次性引爆。',
    playstyle:
      '普攻叠印，不急着引爆。等印层数够高再放重击，一次清掉整片。闪避的印爆成链让玩家可以在走位的同时引爆。节奏是「铺 → 等 → 炸」，不适合持续输出。',
    keyActions: '普攻铺印 3~5 秒 → 重击引爆 → 闪避穿过敌群再炸一次。',
    weaknesses: '有明显的蓄力空窗，期间只有普攻伤害。遇到快速追击的敌人会被打断节奏。',
    notes: '雷印引爆已实现（CombatSimulation.cs:1226-1267），但「叠层后大范围引爆」是候选机制。',
  },
  {
    id: 'build-lotus-spread',
    name: '火莲扩散流',
    status: 'candidate',
    slots: {
      light: ['la-b05'],
      heavy: ['la-b06'],
      dash: ['la-b10'],
      flying: ['la-b09', 'la-a06'],
      ult: [],
    },
    tags: ['燃灯', '火莲', '扩散', '清场', '范围'],
    summary: '火莲从中心向外绽放，占据整片区域。',
    playstyle:
      '飞剑命中即爆火莲，莲华叠绽让多朵火莲连续绽放。玩家要往敌群中心丢飞剑，而不是往边缘。闪避留下的火圈可以持续烧，站稳圈里还能回血。',
    keyActions: '对准敌群中心放飞剑 → 闪避进火圈 → 站着不动让火莲自己清场。',
    weaknesses: '火莲溅射不能点燃整张地图（已实现的约束），所以需要持续补刀。移动中收益大幅下降。',
    notes: '火莲与溅射已实现（CombatSimulation.cs:1198-1224），溅射不能独立点燃新目标。',
  },
  {
    id: 'build-sustain-burn',
    name: '持续燃烧流',
    status: 'candidate',
    slots: {
      light: ['la-b01', 'la-a05'],
      heavy: ['la-b19'],
      dash: ['la-b14'],
      flying: ['la-b18'],
      ult: [],
    },
    tags: ['燃灯', '持续', '续航', '生存', '稳态'],
    summary: '不追求爆发，靠灼烧时长和回血把战斗拖成消耗战。',
    playstyle:
      '叠焰让灼烧时间不断档，灯芯续燃保证灼烧不会提前熄灭。守灯在闪避时提供保护。打法是保持灼烧覆盖，然后专心走位躲避，不追求击杀速度。',
    keyActions: '维持灼烧覆盖 → 用闪避拉开距离 → 回到火圈里回血。',
    weaknesses: '清场速度最慢。首领战里如果有时限，输出不够。怕快速追击和自爆。',
    notes: '灼烧 3.2 秒 / 每 0.42 秒 11 伤害已实现（CombatSimulation.cs:1648-1658）。',
  },
  {
    id: 'build-nine-thunder',
    name: '九霄雷剑流',
    status: 'candidate',
    slots: {
      light: ['re-b01'],
      heavy: ['th-b03'],
      dash: ['th-b04'],
      flying: ['cb-re-th-01', 're-b07'],
      ult: [],
    },
    tags: ['回锋', '鸣雷', '组合技', '清场', '聚拢'],
    summary: '剑影铺雷印，电网向内收束，收割聚拢的怪群。',
    playstyle:
      '先用普攻剑影和闪避雷印把敌人标记，再放组合技让电网收束。电网是从外向内收的，所以要先让敌人聚在中心。适合先聚怪再收割。',
    keyActions: '聚怪 → 闪避布印 → 放组合技看电网收束。',
    weaknesses: '需要预判聚怪时机。敌人分散时电网收束的收益大幅下降。',
    notes: '已实现的九霄雷剑是半径 208、由外向内收束、伤害 88、冷却 3.6 秒。候选组合技影随雷动与它共用入口，需要互斥。',
  },
  {
    id: 'build-burning-array',
    name: '焚天剑阵流',
    status: 'candidate',
    slots: {
      light: ['la-b01'],
      heavy: ['re-b10'],
      dash: ['la-b10'],
      flying: ['cb-re-la-01', 'la-b15'],
      ult: [],
    },
    tags: ['回锋', '燃灯', '组合技', '阵地', '引怪'],
    summary: '把追兵引进固定阵地，让阵内反复燃起莲瓣。',
    playstyle:
      '先落阵，再绕着阵走，把追兵引进阵里。阵内会反复燃起莲瓣，玩家不需要自己打。这套构筑的玩法核心是「引怪」而不是「输出」。',
    keyActions: '落阵 → 绕阵走位 → 把追兵带进阵内。',
    weaknesses: '阵地是固定的，敌人不进阵就完全没有收益。首领会移动，阵地容易落空。',
    notes: '已实现的焚天剑阵是半径 164、5 次莲瓣、每次 23 伤害、冷却 3.6 秒。',
  },
  {
    id: 'build-thunder-fire',
    name: '天雷地火流',
    status: 'candidate',
    slots: {
      light: ['th-b01'],
      heavy: ['la-b03'],
      dash: ['th-b04'],
      flying: ['cb-th-la-01', 'th-b19'],
      ult: [],
    },
    tags: ['鸣雷', '燃灯', '组合技', '直线', '开路'],
    summary: '对准纵深队列，符印依次亮起，火柱逐段向前炸开。',
    playstyle:
      '专门打纵深队列。朝向对准敌人排成的直线放组合技，火柱会逐段向前炸。适合在敌人排成一列冲过来时使用。',
    keyActions: '等敌人排成纵队 → 对准方向放组合技 → 沿火柱推进。',
    weaknesses: '完全依赖朝向和队列形状。敌人散开时收益很低。',
    notes: '已实现的天雷地火是半径 88、4 段火柱、每段 86 伤害、冷却 3.6 秒。',
  },
  {
    id: 'build-tri-rotation',
    name: '三派轮转流',
    status: 'candidate',
    slots: {
      light: ['cb-tri-01'],
      heavy: ['la-b03'],
      dash: ['cb-tri-06'],
      flying: ['cb-tri-02'],
      ult: [],
    },
    tags: ['三派', '组合技', '轮转', '高上限', '后期'],
    summary: '三派同时在场，组合技按顺序轮转，每次只发动一式。',
    playstyle:
      '三派都装上，组合技会在三式之间轮转。玩家不需要记顺序，只需要保持三派都处于就绪状态。这套构筑的上限最高，但要求每派都有装备，槽位很紧张。',
    keyActions: '保持三派都就绪 → 让组合技自己轮转 → 专注走位。',
    weaknesses: '槽位被三派瓜分，每派的深度都不够。成型慢，前期很弱。',
    notes: '三派轮转已实现（InkTechniques.cs:47-57），每次只发动一式。',
  },
  {
    id: 'build-thunder-fire-cycle',
    name: '雷火轮转流',
    status: 'candidate',
    slots: {
      light: ['cb-th-la-06'],
      heavy: ['th-a10'],
      dash: ['la-a07'],
      flying: ['la-a02'],
      ult: [],
    },
    tags: ['鸣雷', '燃灯', '状态改写', '持续', '进阶'],
    summary: '雷与火交替出现，并互相改写对方的状态。',
    playstyle:
      '雷火轮转让雷印和灼烧互相转化，让两种状态不会同时断档。玩家要维持交替节奏：雷挂上 → 火接上 → 雷再挂上。节奏断了收益就掉。',
    keyActions: '交替使用雷与火 → 不要让任何一种状态断档。',
    weaknesses: '节奏要求高，断档后收益骤降。状态改写可能让叠层类剑诀永久满层，需要限制。',
    notes: '候选机制。当前游戏没有「状态互相改写」的规则。',
  },
  {
    id: 'build-sustain-guard',
    name: '守灯续航流',
    status: 'candidate',
    slots: {
      light: ['la-b11'],
      heavy: ['th-a04'],
      dash: ['la-a04', 're-a04'],
      flying: ['la-b15'],
      ult: [],
    },
    tags: ['燃灯', '回锋', '生存', '续航', '容错'],
    summary: '把回血转成护盾，用残影替身吃伤害。',
    playstyle:
      '不追求输出，追求不死。薪火护盾把回血转成护盾，影替挡刀让残影替玩家吃一次攻击。适合用来熟悉怪潮节奏，或者在高压段落保命。',
    keyActions: '保持护盾 → 危险时闪避留残影 → 让残影吃下致命一击。',
    weaknesses: '输出最低，清场最慢。有时间限制的段落会失败。',
    notes: '候选机制。当前游戏没有护盾系统，影替挡刀也没有实现。',
  },
];
