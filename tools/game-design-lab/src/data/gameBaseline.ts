/**
 * 当前游戏（lingguan-ink）已实现事实基线。
 *
 * 所有数值均从 lingguan-ink/Code/*.cs 人工提取，文件与行号见 source 字段。
 * 基线提交：4e40441（rebuild/ink-prototype，2026-12-17）。
 * 行号对应 4e40441；旧基线 4aacd37 的行号已全部重新定位。
 * 本文件是只读参考，工作台不会写入游戏工程。
 * 候选设计不得覆盖这里的已实现数值；编辑器里改动的是候选层。
 */

import type { ActionSlot, School } from '../types/domain';

export const BASELINE_COMMIT = '4e40441';
export const BASELINE_BRANCH = 'rebuild/ink-prototype';
export const BASELINE_DATE = '2026-12-17';

export interface SourceRef {
  file: string;
  lines: string;
  note?: string;
}

/** 动作槽实现状态。 */
export interface SlotBaseline {
  slot: ActionSlot;
  implemented: boolean;
  /** 是否可装配多枚剑诀 / 多门派。 */
  stackable: boolean;
  maxSchools: number;
  keyHint: string;
  cooldown: number;
  note: string;
  source: SourceRef;
}

export const SLOT_BASELINE: SlotBaseline[] = [
  {
    slot: 'light',
    implemented: true,
    stackable: true,
    maxSchools: 3,
    keyHint: '左键 / J',
    cooldown: 0.2,
    note: '四段连斩，冷却按段位 0.20 / 0.24 / 0.19 / 0.36 秒。第四斩触发组合技判定。自动连斩默认开启。',
    source: { file: 'CombatSimulation.cs', lines: '563-693' },
  },
  {
    slot: 'heavy',
    implemented: true,
    stackable: true,
    maxSchools: 3,
    keyHint: '右键 / K',
    cooldown: 2.2,
    note: '劈出月牙剑气。装配回锋时变为双道交叉剑气（各 78% 伤害）。自动协攻可在第四斩后接续。',
    source: { file: 'CombatSimulation.cs', lines: '694-758' },
  },
  {
    slot: 'dash',
    implemented: true,
    stackable: true,
    maxSchools: 3,
    keyHint: 'Space',
    cooldown: 0.92,
    note: '闪避 0.16 秒位移、0.32 秒无敌。回锋留残影、鸣雷布三枚雷印、燃灯留火圈。',
    source: { file: 'CombatSimulation.cs', lines: '778-857' },
  },
  {
    slot: 'flying',
    implemented: true,
    stackable: true,
    maxSchools: 3,
    keyHint: 'E',
    cooldown: 2.9,
    note: '飞剑齐射。装配回锋时 8 剑，否则 5 剑。组合技要求两派同时装入本槽。',
    source: { file: 'CombatSimulation.cs', lines: '858-905' },
  },
  {
    slot: 'ult',
    implemented: false,
    stackable: false,
    maxSchools: 0,
    keyHint: 'Q',
    cooldown: 0,
    note: '绝技「万剑归宗」已实现为招式，但没有动作槽，也没有门派插槽。表现取普攻槽主门派。这是规划中的槽位，不是已实现槽位。',
    source: { file: 'CombatSimulation.cs', lines: '906-1007' },
  },
];

/** 普攻四段数值。 */
export const LIGHT_COMBO = [
  { step: 1, cooldown: 0.2, anim: 0.18, radius: 144, arcDeg: 148, damage: 24, knockback: 240 },
  { step: 2, cooldown: 0.24, anim: 0.22, radius: 154, arcDeg: 160, damage: 28, knockback: 240 },
  { step: 3, cooldown: 0.19, anim: 0.17, radius: 162, arcDeg: 175, damage: 32, knockback: 240 },
  { step: 4, cooldown: 0.36, anim: 0.34, radius: 196, arcDeg: 330, damage: 54, knockback: 460 },
] as const;

/** 门派在已实现槽位上的效果。 */
export interface SchoolSlotEffect {
  slot: ActionSlot;
  school: School;
  summary: string;
  /** 关键数值，键为说明，值为数值。 */
  numbers: Record<string, number>;
  /** 该效果是否会触发其他门派效果。 */
  canTriggerChain: boolean;
  source: SourceRef;
}

export const SCHOOL_SLOT_EFFECTS: SchoolSlotEffect[] = [
  {
    slot: 'light',
    school: 'returnEdge',
    summary: '每斩召出霜青剑影，延迟 0.11 秒复斩一次。',
    numbers: { 延迟秒: 0.11, 伤害倍率: 0.56, 范围倍率: 1.08, 击退: 150 },
    canTriggerChain: false,
    source: { file: 'CombatSimulation.cs', lines: '674, 689', note: '剑影显式 triggerChain:false' },
  },
  {
    slot: 'light',
    school: 'thunder',
    summary: '命中后向 265 像素内最近未命中目标传导 2 跳紫雷弧，并给目标打雷印。',
    numbers: { 传导跳数: 2, 传导距离: 265, 传导伤害占本次伤害: 0.48 },
    canTriggerChain: true,
    source: { file: 'CombatSimulation.cs', lines: '1115, 1286-1313' },
  },
  {
    slot: 'light',
    school: 'lantern',
    summary: '命中附加 3.2 秒业火，每 0.42 秒灼烧一次。灼烧中敌人死亡爆开火莲并回血。',
    numbers: { 灼烧时长: 3.2, 灼烧间隔: 0.42, 每跳伤害: 11, 火莲半径: 114, 火莲伤害: 36, 击杀回血: 2.5 },
    canTriggerChain: false,
    source: { file: 'CombatSimulation.cs', lines: '1109, 1229-1230, 1795' },
  },
  {
    slot: 'heavy',
    school: 'returnEdge',
    summary: '劈出双道交叉回锋月牙剑气，每道 78% 伤害。',
    numbers: { 剑气数量: 2, 单道伤害倍率: 0.78, 夹角弧度: 0.14, 剑气速度: 880, 持续秒: 0.74 },
    canTriggerChain: true,
    source: { file: 'CombatSimulation.cs', lines: '744-752, 766-770' },
  },
  {
    slot: 'heavy',
    school: 'thunder',
    summary: '剑气沿途降下落雷，命中触发传导，并引爆路径上的雷印。',
    numbers: { 落雷间隔: 0.08, 传导跳数: 2 },
    canTriggerChain: true,
    source: { file: 'CombatSimulation.cs', lines: '1423, 1440-1450' },
  },
  {
    slot: 'heavy',
    school: 'lantern',
    summary: '重劈烈焰巨弧，沿途留下灼烧火径。',
    numbers: { 范围加成: 142, 火径半径: 74, 火径持续: 1.6, 火径每跳: 16, 火径间隔: 0.36 },
    canTriggerChain: false,
    source: { file: 'CombatSimulation.cs', lines: '742, 1428-1436' },
  },
  {
    slot: 'dash',
    school: 'returnEdge',
    summary: '留下白衣残影，0.22 秒后沿闪避方向挥斩。',
    numbers: { 残影延迟: 0.22, 残影持续: 0.56, 斩击半径: 166, 斩击弧度: 280, 伤害: 44, 击退: 240 },
    canTriggerChain: true,
    source: { file: 'CombatSimulation.cs', lines: '820-836, 1586-1618', note: '同时装配鸣雷时残影可引爆雷印' },
  },
  {
    slot: 'dash',
    school: 'thunder',
    summary: '闪步沿途布下三枚雷印，敌人靠近或被剑气扫过即引爆，并可连锁引爆 195 像素内的其他雷印。',
    numbers: { 雷印数量: 3, 布设间隔: 0.055, 雷印半径: 120, 雷印伤害: 52, 存在时长: 5.2, 触发半径: 62, 连锁距离: 195 },
    canTriggerChain: true,
    source: { file: 'CombatSimulation.cs', lines: '800-815, 1342-1384, 1537-1560' },
  },
  {
    slot: 'dash',
    school: 'lantern',
    summary: '起手处留下赤焰火圈，焚敌并在玩家处于圈内时回血。',
    numbers: { 火圈半径: 140, 持续秒: 3.2, 每跳伤害: 20, 跳数间隔: 0.36, 圈内每跳回血: 2.5 },
    canTriggerChain: false,
    source: { file: 'CombatSimulation.cs', lines: '844-856, 1561-1585' },
  },
  {
    slot: 'flying',
    school: 'returnEdge',
    summary: '八道青虹穿刺，穿透次数提高到 4，单剑伤害降低。',
    numbers: { 飞剑数量: 8, 单剑伤害: 28, 穿透: 4 },
    canTriggerChain: true,
    source: { file: 'CombatSimulation.cs', lines: '866, 895-896' },
  },
  {
    slot: 'flying',
    school: 'thunder',
    summary: '飞剑命中触发链式落雷传导。',
    numbers: { 飞剑数量: 5, 单剑伤害: 36, 穿透: 3, 传导跳数: 2 },
    canTriggerChain: true,
    source: { file: 'CombatSimulation.cs', lines: '866, 895-896, 1475-1536' },
  },
  {
    slot: 'flying',
    school: 'lantern',
    summary: '飞剑每次命中都爆裂为赤焰火莲。',
    numbers: { 飞剑数量: 5, 单剑伤害: 36, 穿透: 3, 火莲半径: 88, 火莲伤害: 24 },
    canTriggerChain: false,
    source: { file: 'CombatSimulation.cs', lines: '1523' },
  },
];

/** 已实现组合技。 */
export interface FormationBaseline {
  key: 'net' | 'garden' | 'fault';
  name: string;
  schools: School[];
  shape: string;
  radius: number;
  damage: number;
  pulses: number;
  pulseInterval: number;
  castTime: number;
  totalDuration: number;
  cooldown: number;
  recursive: boolean;
  source: SourceRef;
}

export const FORMATION_BASELINE: FormationBaseline[] = [
  {
    key: 'net',
    name: '九霄雷剑',
    schools: ['returnEdge', 'thunder'],
    shape: '由外向内收束的电网',
    radius: 208,
    damage: 88,
    pulses: 1,
    pulseInterval: 0.64,
    castTime: 0.38,
    totalDuration: 1.4,
    cooldown: 3.6,
    recursive: false,
    source: { file: 'InkTechniques.cs', lines: '7-60, 316-350' },
  },
  {
    key: 'garden',
    name: '焚天剑阵',
    schools: ['returnEdge', 'lantern'],
    shape: '固定阵地，阵内反复燃起莲瓣',
    radius: 164,
    damage: 23,
    pulses: 5,
    pulseInterval: 0.48,
    castTime: 0.38,
    totalDuration: 2.68,
    cooldown: 3.6,
    recursive: false,
    source: { file: 'InkTechniques.cs', lines: '7-60, 350-380' },
  },
  {
    key: 'fault',
    name: '天雷地火',
    schools: ['thunder', 'lantern'],
    shape: '沿出剑方向逐段炸开的直线火柱',
    radius: 88,
    damage: 86,
    pulses: 4,
    pulseInterval: 0.24,
    castTime: 0.38,
    totalDuration: 1.48,
    cooldown: 3.6,
    recursive: false,
    source: { file: 'InkTechniques.cs', lines: '7-60, 350-380' },
  },
];

/** 已实现敌人。 */
export interface EnemyBaseline {
  kind: 'wisp' | 'charger' | 'brute' | 'boss';
  name: string;
  tier: 'normal' | 'elite' | 'boss';
  hp: number;
  speed: number;
  speedNote?: string;
  radius: number;
  knockbackResist: number;
  staggerSeconds: number;
  xpOrbs: number;
  xpValue: number;
  intentGain: number;
  attackSummary: string;
  attackNumbers: Record<string, number>;
  source: SourceRef;
}

export const ENEMY_BASELINE: EnemyBaseline[] = [
  {
    kind: 'wisp',
    name: '墨煞小妖',
    tier: 'normal',
    hp: 38,
    speed: 152,
    speedNote: '152 + 随机 0~34',
    radius: 17,
    knockbackResist: 1,
    staggerSeconds: 0.14,
    xpOrbs: 1,
    xpValue: 4.2,
    intentGain: 3.2,
    attackSummary: '接触伤害，无预警。',
    attackNumbers: { 接触距离: 35, 伤害: 8, 攻击间隔: 0.95, 初始冷却: 0.8 },
    source: { file: 'CombatSimulation.cs', lines: '1728-1770, 1771-1903' },
  },
  {
    kind: 'charger',
    name: '血锋妖卒',
    tier: 'normal',
    hp: 68,
    speed: 195,
    radius: 21,
    knockbackResist: 1,
    staggerSeconds: 0.14,
    xpOrbs: 2,
    xpValue: 4.2,
    intentGain: 5.5,
    attackSummary: '红线预警后直线突刺。',
    attackNumbers: { 预警秒: 0.52, 突刺秒: 0.28, 突刺速度: 680, 伤害: 14, 攻击间隔: 2.4, 触发最小距离: 110, 触发最大距离: 340 },
    source: { file: 'CombatSimulation.cs', lines: '1728-1770, 1771-1903, 1904-1986' },
  },
  {
    kind: 'brute',
    name: '镇关魔傀',
    tier: 'elite',
    hp: 240,
    speed: 112,
    radius: 35,
    knockbackResist: 0.28,
    staggerSeconds: 0.05,
    xpOrbs: 5,
    xpValue: 6.5,
    intentGain: 12,
    attackSummary: '红圈预警后重锤砸地。',
    attackNumbers: { 预警秒: 0.68, 砸地半径: 128, 伤害: 20, 攻击间隔: 2.8, 触发距离: 130 },
    source: { file: 'CombatSimulation.cs', lines: '1728-1770, 1771-1903, 1904-1986' },
  },
  {
    kind: 'boss',
    name: '墨渊镇关将',
    tier: 'boss',
    hp: 1650,
    speed: 142,
    radius: 48,
    knockbackResist: 0.08,
    staggerSeconds: 0,
    xpOrbs: 14,
    xpValue: 4.2,
    intentGain: 40,
    attackSummary: '三种招式：长枪冲锋、震地大环、三/五向刀扇。生命低于 50% 进入狂暴。',
    attackNumbers: {
      预警秒常态: 0.78,
      预警秒狂暴: 0.62,
      攻击间隔常态: 2.05,
      攻击间隔狂暴: 1.55,
      冲锋秒: 0.36,
      冲锋速度: 820,
      冲锋伤害: 22,
      震地半径: 195,
      震地伤害: 24,
      刀扇数量常态: 3,
      刀扇数量狂暴: 5,
      刀扇速度: 490,
      刀扇伤害: 16,
      刀扇持续: 1.6,
    },
    source: { file: 'CombatSimulation.cs', lines: '1669-1701, 1771-1903, 1904-1986' },
  },
];

/** 主角基线。 */
export const HERO_BASELINE = {
  maxHp: 120,
  moveSpeed: 385,
  moveSpeedWhileSwinging: 239,
  dashSpeed: 1140,
  critChance: 0.16,
  critMultiplier: 1.55,
  hurtInvuln: 0.55,
  intentStart: 55,
  intentMax: 100,
  intentPerHit: 1.4,
  intentPerHitBoss: 2.2,
  xpToNextBase: 26,
  xpToNextGrowth: 1.32,
  xpToNextFlat: 14,
  xpMagnetRadius: 215,
  xpPickupRadius: 28,
  xpAutoMagnetAfter: 6.5,
  killsToBoss: 60,
  fixedHz: 60,
  /** 4e40441 起改为 MaxCatchUpSteps = 8（旧实现为 3）。 */
  maxStepsPerFrame: 8,
  source: { file: 'CombatSimulation.cs', lines: '86-105, 422-562, 1063, 1096, 1238-1285, 2013' } as SourceRef,
};

/** 已实现怪潮导演。 */
export const HORDE_BASELINE = {
  summary: '正弦波动的目标同屏上限 + 定时刷怪包。首领战期间降低上限并保留杂兵。',
  capHigh: 52,
  capLow: 24,
  capBoss: 18,
  capBonusAfter30s: 14,
  surgeThreshold: 0.25,
  surgeDropThreshold: -0.35,
  surgePeriod: 0.28,
  packNormal: 5,
  packSurge: 9,
  packBoss: 5,
  intervalNormal: 2.35,
  intervalSurge: 1.55,
  intervalBoss: 3.2,
  chargerAfter: 8,
  bruteAfter: 16,
  maxBrutes: 2,
  spawnMinDist: 620,
  spawnMaxDist: 820,
  startPack: 14,
  source: { file: 'CombatSimulation.cs', lines: '1619-1645, 1710-1727' } as SourceRef,
};

/** 演武场预设（INK TRIAL 的 preset 编号）。 */
export const PRESET_BASELINE = [
  { preset: 1, name: '回锋', schools: ['returnEdge'] as School[], formation: null },
  { preset: 2, name: '鸣雷', schools: ['thunder'] as School[], formation: null },
  { preset: 3, name: '燃灯', schools: ['lantern'] as School[], formation: null },
  { preset: 4, name: '九霄雷剑', schools: ['returnEdge', 'thunder'] as School[], formation: 'net' as const },
  { preset: 5, name: '焚天剑阵', schools: ['returnEdge', 'lantern'] as School[], formation: 'garden' as const },
  { preset: 6, name: '天雷地火', schools: ['thunder', 'lantern'] as School[], formation: 'fault' as const },
];

/** INK TRIAL 操作策略（mode 编号）。 */
export const MODE_BASELINE = [
  { mode: 0, name: '仅连斩与固有联动', detail: '关闭自动协攻，保留第四斩阵法。无敌站桩，不移动、不闪避、不开绝技。' },
  { mode: 1, name: '开启自动协攻', detail: '自动施放飞剑与第四斩附带的重击。无敌站桩。' },
  { mode: 2, name: '脚本主动重击与飞剑', detail: '关闭自动协攻，沿当前朝向在重击与飞剑就绪时施放。无敌站桩。' },
];

/** INK TRIAL 日志字段说明（来自 InkSmoke.cs:245）。 */
export const INK_TRIAL_FIELDS = [
  { key: 'seed', type: 'number', note: '随机种子，CompareBuilds 使用 20261217~20261221。' },
  { key: 'ticks', type: 'number', note: '模拟帧数，上限 1200。' },
  { key: 'preset', type: 'number', note: '预设编号 1~6。' },
  { key: 'mode', type: 'number', note: '操作策略 0~2。' },
  { key: 'kills', type: 'number', note: '击杀数，固定敌群为 100。' },
  { key: 'seconds', type: 'number', note: '战斗秒数（world.ElapsedTime），含命中停顿。' },
  { key: 'clear', type: 'number', note: '清场秒数（Meter.ClearTime），0 表示未清场。' },
  { key: 'damage', type: 'number', note: '总有效伤害（溢出不计）。' },
  { key: 'light', type: 'number', note: '普攻伤害（含剑影），Meter.Damage[0]。' },
  { key: 'heavy', type: 'number', note: '重击施放次数（Meter.Casts[1]），不是伤害。' },
  { key: 'flying', type: 'number', note: '飞剑施放次数（Meter.Casts[3]），不是伤害。' },
];

export const INK_TRIAL_SOURCE: SourceRef = {
  file: 'InkSmoke.cs',
  lines: '167-248',
  note: 'GD.Print 输出的固定格式行，出现在 Actions 日志中。',
};

/** 当前实现中明确不存在的机制，用于标注「未来机制」。 */
export const NOT_IMPLEMENTED = [
  '绝技没有动作槽，也没有门派插槽，固定取普攻槽主门派。',
  '没有跨槽移动同一枚剑诀的独立实体，剑谱以「槽位 × 门派」为单位。',
  '没有剑诀等级、品质、进化或随机词条。',
  '没有遗物、局外解锁或挑战系统。',
  '没有区域首领以外的多地区流程。',
  '没有敌人种类扩展：只有小妖、妖卒、魔傀、首领四种。',
  '怪潮导演是固定正弦波，没有时间轴配置。',
  '组合技只有三种，入口固定在飞剑槽两派叠装。',
  '普攻空放率、冷却闲置时间不进入 INK TRIAL 日志，但已进入批量平衡输出（balance.csv 的 *_whiff / *_idle_s 列）。',
  '承伤与死亡不进入 INK TRIAL 日志，但已进入批量平衡输出（balance.csv 的 taken / end 列）。',
];

// ───────────────────────── 批量平衡输出（balance schema v2） ─────────────────────────

/**
 * 批量平衡输出的数据结构版本。
 * 来源：lingguan-ink/data-schema.json 与 InkBench.cs。
 * 这是 INK TRIAL 之外第二套真实数据出口，字段比 INK TRIAL 多得多。
 */
export const BALANCE_SCHEMA_VERSION = 2;

/** balance.csv 的完整列顺序（InkBench.WriteCsv）。 */
export const BALANCE_CSV_COLUMNS = [
  'schema', 'id', 'seed', 'preset', 'scene', 'fixture', 'strategy', 'aim', 'success',
  'frames', 'combat_s', 'hitstop_s', 'end', 'kills', 'peak', 'damage', 'taken',
  'light_damage', 'indirect_damage', 'light_casts', 'heavy_casts', 'flying_casts',
  'light_auto', 'heavy_auto', 'flying_auto', 'light_whiff', 'heavy_whiff', 'flying_whiff',
  'heavy_idle_s', 'flying_idle_s', 'formation_casts', 'first_formation_s',
  'formation_gap_s', 'formation_gaps', 'proj_peak', 'fx_peak',
] as const;

export const BALANCE_SOURCE: SourceRef = {
  file: 'InkBench.cs',
  lines: '118-131',
  note: 'WriteCsv 写出的列顺序；语义见 lingguan-ink/data-schema.json。',
};

export const BALANCE_SCHEMA_SOURCE: SourceRef = {
  file: 'data-schema.json',
  lines: '1-43',
  note: 'schema_version 2 的文件清单、单位、结局与策略说明。',
};

/** 输出文件清单。 */
export const BALANCE_FILES: Record<string, string> = {
  'balance.csv': '每场战斗一行。schema 1 用 0 表示「没有发生」；schema 2 留空，JSON 中为 null。',
  'balance-summary.json': '比率与清场时间分位数。null 表示该样本没有对应事件。',
  'balance-example.json': '同一批次中的一行真实数据，键名带单位。',
  'balance-summary.txt': '保留简短比率，供旧的文本检查仍能找到文件。',
  'anomalies.json': 'ID 唯一且数值有限时为空数组。',
  'run-manifest.json': '谁跑了这批，以及包含哪些种子、场景与策略。',
  'benchmark.json': '无头战斗计时。mode 为 clear、pressure 或 extreme。',
  'benchmark-summary.json': '跨重复批次的按数量汇总。这不是帧率。',
};

/** 字段单位与语义。 */
export const BALANCE_UNITS: Record<string, string> = {
  combat_s: '战斗时钟秒数，不含暂停与命中停顿。',
  hitstop_s: '采样到的逻辑帧中花在命中停顿上的秒数。',
  frames: '实际运行的逻辑步数，不是渲染帧。',
  observe_frames: '逻辑步数上限 720，即含命中停顿 12 秒。',
  damage: '有效生命移除量，溢出不计。',
  taken: '主角损失的生命。',
  whiff: '未命中数 / 完成的施放次数。该技能从未施放时为空或 null；0 表示施放且命中。',
  idle_s: '技能处于就绪但未施放的秒数，包含没有目标的时间。',
  first_formation_s: '到第一次组合技的战斗秒数。没有发动则为 null。',
  formation_gap_s: '组合技之间的平均秒数。发动少于两次则为 null。',
};

/** 结局类型。 */
export const BALANCE_ENDS: Record<string, string> = {
  clear: '固定敌群被全部击杀。',
  boss: '首领死亡且主角未死。',
  survived: '生存场景到达上限且主角存活。',
  death: '主角生命降到 0。',
  timeout: '到达上限但没有达成场景的成功条件。',
};

/** 操作策略。 */
export const BALANCE_STRATEGIES: Record<string, string> = {
  slash: '基线。自动连斩，协攻关闭，不手动施放。',
  assist: '相对 slash 只改协攻。',
  cast: '相对 slash 只改手动重击与飞剑。瞄准为当前朝向。',
  preempt: '相对 assist 只改手动重击与飞剑。瞄准最近敌人。',
  face: '相对 preempt 只改瞄准。瞄准保持当前朝向。',
  dense: '相对 preempt 只改瞄准。瞄准局部密度而不是敌群间隙。',
  gather: '相对 assist 只改移动。',
  dodge: '相对 assist 只改闪避。',
  heavy: '相对 slash 的消融实验。关闭普攻，重击与飞剑手动。不是单变量对照。',
};

// ───────────────────────── 时钟与输入（4e40441 新增） ─────────────────────────

/**
 * 模拟时钟与输入边沿统计。
 * 4e40441 把 Step(float) 改为 Step(double)，并新增一整套时钟记账与输入边沿锁存。
 * 这些字段进入 benchmark.json，不进入 INK TRIAL。
 */
export const CLOCK_BASELINE = {
  fixedHz: 60,
  maxCatchUpSteps: 8,
  fields: {
    PresentedTime: '呈现时间（墙钟）。',
    ScaledTime: '缩放后的时间（演武场慢放时为 0.25 倍）。',
    DiscardedTime: '因暂停而丢弃的积压时间。',
    HitstopTime: '命中停顿累计。',
    PausedTime: '暂停累计。',
    SettledTime: '结算累计。',
    LogicTicks: '实际运行的逻辑步数。',
    CatchUpDrops: '补帧被丢弃的次数。',
    Rejoins: '脱战敌人重新入场的次数。',
    SampledEdges: '采样到的输入边沿数。',
    ConsumedEdges: '被消费的输入边沿数。',
    LostEdges: '丢失的输入边沿数。',
  },
  note: '边沿在「渲染帧没有运行逻辑帧」时依然保留，下一个逻辑帧各消费一次。',
  source: { file: 'CombatSimulation.cs', lines: '31-54, 177-240' } as SourceRef,
};

/** BattleMeter 在 4e40441 新增的组合技计时字段。 */
export const METER_FORMATION_BASELINE = {
  fields: {
    FirstFormation: '第一次组合技发动的战斗时间，未发动为 -1。',
    FormationGaps: '组合技间隔的采样次数。',
    FormationGapSum: '组合技间隔累计秒数。',
  },
  note: '这些字段进入 balance.csv 的 first_formation_s / formation_gap_s / formation_gaps 列，仍不进入 INK TRIAL 日志。',
  source: { file: 'InkTechniques.cs', lines: '82-90, 316-330' } as SourceRef,
};

/** 演武场敌群类型（4e40441 新增 6 / 7 / 8 / 9）。 */
export const LAB_PACK_BASELINE = {
  kinds: {
    '0': '近距环形（150 起）。',
    '1': '远距环形（520 起）。',
    '2': '含魔傀。',
    '3': '小妖 / 妖卒 / 魔傀混合。',
    '4': '带增援。',
    '5': '召唤首领。',
    '6': '等角分布的环形小妖（新增）。',
    '7': '线性排列的小妖（新增）。',
    '8': '带 StandOff 标记的固定距离小妖（新增，仅演武场夹具）。',
    '9': '每 5 只含 1 只魔傀的混合（新增）。',
  },
  note: 'StandOff 是演武场夹具标记，正式刷怪不会设置。',
  source: { file: 'InkTechniques.cs', lines: '253-290' } as SourceRef,
};
