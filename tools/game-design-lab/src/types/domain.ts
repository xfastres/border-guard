/**
 * 《失落灵关》游戏设计工作台 —— 领域模型
 *
 * 约定：
 * - `implemented` 表示当前 lingguan-ink 代码里真实存在的行为，来源见 src/data/gameBaseline.ts。
 * - `candidate` 表示本工作台提出的候选设计，尚未接入游戏。
 * - `future` 表示当前游戏机制无法映射的未来机制。
 * 任何数值结论都必须带 status 标记，禁止把候选设计写成已实现。
 */

/** 门派。三个初始门派为 L1 冻结方向。 */
export type School = 'returnEdge' | 'thunder' | 'lantern';

export const SCHOOLS: School[] = ['returnEdge', 'thunder', 'lantern'];

export const SCHOOL_NAME: Record<School, string> = {
  returnEdge: '回锋',
  thunder: '鸣雷',
  lantern: '燃灯',
};

/** 动作槽。Ult（绝技）在当前代码里没有门派插槽，属于规划槽位。 */
export type ActionSlot = 'light' | 'heavy' | 'dash' | 'flying' | 'ult';

export const ACTION_SLOTS: ActionSlot[] = ['light', 'heavy', 'dash', 'flying', 'ult'];

export const SLOT_NAME: Record<ActionSlot, string> = {
  light: '普攻',
  heavy: '重击',
  dash: '闪避',
  flying: '飞剑',
  ult: '绝技',
};

export const SLOT_KEY_HINT: Record<ActionSlot, string> = {
  light: '左键 / J',
  heavy: '右键 / K',
  dash: 'Space',
  flying: 'E',
  ult: 'Q',
};

/** 内容成熟度。 */
export type ContentStatus = 'implemented' | 'candidate' | 'future';

export const STATUS_NAME: Record<ContentStatus, string> = {
  implemented: '已实现',
  candidate: '候选设计',
  future: '未来机制',
};

/** 剑诀品质。 */
export type Rarity = 'basic' | 'advanced' | 'dual' | 'triple';

export const RARITY_NAME: Record<Rarity, string> = {
  basic: '基础',
  advanced: '进阶',
  dual: '双派组合技',
  triple: '三派组合技',
};

/**
 * 机制原型。决定编辑器展示哪些数值字段，
 * 避免把所有技能塞进同一张固定表单。
 */
export type Archetype =
  | 'echo'      // 复制 / 残影复刻
  | 'chase'     // 追击 / 回返
  | 'chain'     // 传导 / 弹射
  | 'charge'    // 积蓄 / 引爆
  | 'burn'      // 点燃 / 持续伤害
  | 'spread'    // 扩散 / 蔓延
  | 'zone'      // 驻留区域
  | 'sustain'   // 续航 / 恢复
  | 'control'   // 控制 / 击退 / 减速
  | 'buff'      // 增益 / 成长
  | 'summon'    // 协攻单位
  | 'convert';  // 转化 / 改写规则

export const ARCHETYPE_NAME: Record<Archetype, string> = {
  echo: '复制残影',
  chase: '追击回返',
  chain: '传导弹射',
  charge: '积蓄引爆',
  burn: '点燃持续',
  spread: '扩散蔓延',
  zone: '驻留区域',
  sustain: '续航恢复',
  control: '控制位移',
  buff: '增益成长',
  summon: '协攻单位',
  convert: '规则转化',
};

/** 触发事件。 */
export type TriggerEvent =
  | 'onCast'          // 该槽位出招
  | 'onHit'           // 命中敌人
  | 'onFinisher'      // 普攻第四斩
  | 'onKill'          // 击杀敌人
  | 'onCrit'          // 暴击
  | 'onDashStart'     // 闪避起手
  | 'onDashEnd'       // 闪避落点
  | 'onDodge'         // 闪避成功穿过攻击
  | 'onProjectileHit' // 投射物命中
  | 'onPierce'        // 投射物穿透
  | 'onUlt'           // 绝技释放
  | 'onHurt'          // 自身受伤
  | 'onLowHp'         // 生命低于阈值
  | 'onMarked'        // 目标带雷印
  | 'onBurning'       // 目标灼烧中
  | 'onPeriodic'      // 周期触发
  | 'onFormation'     // 组合技释放
  | 'onEnemyEnter';   // 敌人进入范围

export const TRIGGER_NAME: Record<TriggerEvent, string> = {
  onCast: '出招时',
  onHit: '命中时',
  onFinisher: '第四斩',
  onKill: '击杀时',
  onCrit: '暴击时',
  onDashStart: '闪避起手',
  onDashEnd: '闪避落点',
  onDodge: '闪避成功',
  onProjectileHit: '投射物命中',
  onPierce: '投射物穿透',
  onUlt: '绝技释放',
  onHurt: '自身受伤',
  onLowHp: '生命危急',
  onMarked: '目标带雷印',
  onBurning: '目标灼烧中',
  onPeriodic: '周期触发',
  onFormation: '组合技释放',
  onEnemyEnter: '敌人进入范围',
};

/** 触发条件（可叠加）。 */
export type TriggerCondition =
  | 'always'
  | 'targetBurning'
  | 'targetMarked'
  | 'targetCountAtLeast'
  | 'withinRange'
  | 'selfHpBelow'
  | 'intentFull'
  | 'cooldownReady'
  | 'stacksFull'
  | 'isEliteOrBoss'
  | 'afterDodge'
  | 'comboReady';

export const CONDITION_NAME: Record<TriggerCondition, string> = {
  always: '无条件',
  targetBurning: '目标灼烧中',
  targetMarked: '目标带雷印',
  targetCountAtLeast: '范围内目标数达标',
  withinRange: '目标在指定距离内',
  selfHpBelow: '自身生命低于阈值',
  intentFull: '剑意已满',
  cooldownReady: '内置冷却就绪',
  stacksFull: '叠加层数已满',
  isEliteOrBoss: '目标是精英或首领',
  afterDodge: '刚完成闪避',
  comboReady: '组合技就绪',
};

/** 视觉表现的结构化描述，供预览与导出使用。 */
export interface VisualSpec {
  /** 主色来源门派；为空表示中性色。 */
  tintSchool?: School;
  /** 运动形态，决定辨识度。 */
  motion:
    | 'crescent'   // 月牙剑气
    | 'afterimage' // 残影
    | 'bolt'       // 折线雷弧
    | 'pillar'     // 落雷 / 火柱
    | 'petal'      // 莲瓣绽放
    | 'ring'       // 环状收束 / 扩散
    | 'fan'        // 扇形齐射
    | 'trail'      // 轨迹拖尾
    | 'sigil'      // 符印
    | 'none';
  /** 一句话演出描述。 */
  description: string;
  /** 是否会遮挡主角或预警。 */
  occludesHero: boolean;
}

export const MOTION_NAME: Record<VisualSpec['motion'], string> = {
  crescent: '月牙剑气',
  afterimage: '残影',
  bolt: '折线雷弧',
  pillar: '落雷火柱',
  petal: '莲瓣绽放',
  ring: '环状收束',
  fan: '扇形齐射',
  trail: '轨迹拖尾',
  sigil: '符印',
  none: '无独立演出',
};

/** 循环约束。用于区分合法循环与无限触发。 */
export interface LoopGuard {
  /** 内置冷却（秒）。0 表示无冷却。 */
  cooldown: number;
  /** 单次出招内最多触发次数。0 表示不限。 */
  maxPerCast: number;
  /** 每次触发是否消耗资源（剑意 / 层数 / 充能）。 */
  consumesResource: boolean;
  /** 被触发方是否允许再触发来源方（默认不允许）。 */
  allowBackEdge: boolean;
}

/** 剑诀。 */
export interface Technique {
  id: string;
  name: string;
  /** 所属门派。组合技用 schools 表达多派。 */
  school: School;
  schools: School[];
  rarity: Rarity;
  /** 等级（1 起）。 */
  level: number;
  status: ContentStatus;
  archetype: Archetype;
  /** 允许装配的动作槽。空数组表示尚未指定。 */
  slots: ActionSlot[];
  triggerEvent: TriggerEvent;
  triggerCondition: TriggerCondition;
  /** 触发概率 0~1。 */
  triggerChance: number;
  loopGuard: LoopGuard;
  /** 伤害倍率（相对槽位基础伤害）。 */
  damageMult: number;
  /** 固定基础伤害（不随槽位）。0 表示沿用倍率。 */
  baseDamage: number;
  /** 持续时间（秒）。 */
  duration: number;
  /** 作用范围（像素，与游戏内单位一致）。 */
  range: number;
  /** 攻击数量（投射物 / 剑影 / 雷印数）。 */
  attackCount: number;
  /** 单次最多命中目标数。0 表示不限。 */
  maxTargets: number;
  /** 最大叠加层数。0 表示不可叠加。 */
  maxStacks: number;
  /** 穿透次数。 */
  pierce: number;
  /** 弹射 / 传导跳数。 */
  bounces: number;
  /** 生效次数（区域跳数 / 脉冲数）。 */
  pulses: number;
  /** 进化条件（引用其他剑诀 ID）。 */
  evolvesTo: string[];
  /** 进化前置（引用其他剑诀 ID）。 */
  evolvesFrom: string[];
  /** 组合条件：需要同时装备的剑诀 ID。 */
  comboRequires: string[];
  /** 冲突剑诀 ID。 */
  conflictsWith: string[];
  /** 该剑诀会触发哪些剑诀（联动下游）。 */
  triggers: string[];
  /** 标签，用于筛选与构筑检索。 */
  tags: string[];
  visual: VisualSpec;
  /** 音效描述。 */
  audio: string;
  /** 玩家可见描述。 */
  description: string;
  /** 设计目的。 */
  designIntent: string;
  /** 风险说明。 */
  risks: string;
  /** 六个设计问题的回答。 */
  answers: {
    behaviorChange: string;   // 改变了玩家什么行为
    whyChoose: string;        // 为什么愿意选它
    howToObserve: string;     // 怎样观察到生效
    synergy: string;          // 与什么技能协同
    weakness: string;         // 弱点和限制
    balanceRisk: string;      // 潜在平衡问题
  };
  /** 备注 / 溯源。 */
  notes: string;
}

/** 组合技解锁条件。 */
export interface ComboDefinition {
  id: string;
  name: string;
  schools: School[];
  /** 需要在哪些槽位同时出现这些门派。 */
  requiredSlots: ActionSlot[];
  status: ContentStatus;
  /** 触发入口描述。 */
  entry: string;
  /** 先兆。 */
  telegraph: string;
  /** 命中时机。 */
  impact: string;
  /** 收尾。 */
  finisher: string;
  /** 战术用途。 */
  tacticalUse: string;
  /** 空间形态。 */
  shape: 'ring' | 'line' | 'zone' | 'fan' | 'net';
  radius: number;
  length: number;
  /** 数值。 */
  damage: number;
  pulses: number;
  pulseInterval: number;
  cooldown: number;
  /** 是否允许被其他技能递归触发。 */
  recursive: boolean;
  techniques: string[];
  notes: string;
}

/** 构筑。 */
export interface Build {
  id: string;
  name: string;
  status: ContentStatus;
  /** 每个槽位装配的剑诀 ID（有序，第一枚为主）。 */
  slots: Record<ActionSlot, string[]>;
  /** 标签。 */
  tags: string[];
  /** 一句话核心思路。 */
  summary: string;
  /** 打法描述。 */
  playstyle: string;
  /** 关键操作。 */
  keyActions: string;
  /** 弱点。 */
  weaknesses: string;
  /** 备注。 */
  notes: string;
}

/** 敌人类型。 */
export type EnemyTier = 'normal' | 'elite' | 'boss';

export const TIER_NAME: Record<EnemyTier, string> = {
  normal: '普通',
  elite: '精英',
  boss: '首领',
};

/** 战术职责。 */
export type TacticalRole =
  | 'fodder'      // 基础潮兵
  | 'chaser'      // 快速追击
  | 'blocker'     // 重甲阻挡
  | 'charger'     // 冲锋突破
  | 'ranged'      // 远程压制
  | 'zone'        // 区域封锁
  | 'bomber'      // 自爆逼位
  | 'summoner'    // 召唤支援
  | 'guardian'    // 保护其他敌人
  | 'disruptor';  // 干扰玩家行动

export const ROLE_NAME: Record<TacticalRole, string> = {
  fodder: '基础潮兵',
  chaser: '快速追击',
  blocker: '重甲阻挡',
  charger: '冲锋突破',
  ranged: '远程压制',
  zone: '区域封锁',
  bomber: '自爆逼位',
  summoner: '召唤支援',
  guardian: '保护友军',
  disruptor: '干扰行动',
};

/** 敌人攻击方式。 */
export type AttackKind =
  | 'contact'   // 接触伤害
  | 'charge'    // 直线冲锋
  | 'slam'      // 圆形范围
  | 'shot'      // 单发弹
  | 'fan'       // 扇形齐射
  | 'ring'      // 环形收束
  | 'line'      // 直线贯穿
  | 'explode'   // 自爆
  | 'summon'    // 召唤
  | 'buff'      // 增益友军
  | 'pull';     // 拉拽

export const ATTACK_NAME: Record<AttackKind, string> = {
  contact: '接触伤害',
  charge: '直线冲锋',
  slam: '圆形重击',
  shot: '单发弹',
  fan: '扇形齐射',
  ring: '环形收束',
  line: '直线贯穿',
  explode: '自爆',
  summon: '召唤',
  buff: '增益友军',
  pull: '拉拽',
};

/** 敌人行为状态。 */
export type BehaviorState =
  | 'approach'
  | 'windup'
  | 'attack'
  | 'recover'
  | 'stagger'
  | 'retreat'
  | 'support'
  | 'dead';

export const BEHAVIOR_NAME: Record<BehaviorState, string> = {
  approach: '接近',
  windup: '前摇预警',
  attack: '出招',
  recover: '后摇恢复',
  stagger: '受击硬直',
  retreat: '后撤',
  support: '支援友军',
  dead: '死亡',
};

/** 敌人技能。 */
export interface EnemySkill {
  id: string;
  name: string;
  kind: AttackKind;
  /** 前摇（秒）。 */
  windup: number;
  /** 预警时间（秒）。 */
  telegraph: number;
  /** 判定持续（秒）。 */
  active: number;
  /** 后摇（秒）。 */
  recover: number;
  /** 冷却（秒）。 */
  cooldown: number;
  /** 伤害。 */
  damage: number;
  /** 范围 / 半径（像素）。 */
  range: number;
  /** 角度（度），用于扇形。 */
  arcDeg: number;
  /** 触发距离条件。 */
  minRange: number;
  maxRange: number;
  /** 描述。 */
  description: string;
  /** 预警形状。 */
  shape: 'circle' | 'fan' | 'line' | 'ring' | 'point';
}

/** 敌人。 */
export interface Enemy {
  id: string;
  name: string;
  tier: EnemyTier;
  roles: TacticalRole[];
  status: ContentStatus;
  hp: number;
  speed: number;
  radius: number;
  /** 接触 / 主攻击距离。 */
  attackRange: number;
  attackDamage: number;
  attackInterval: number;
  windup: number;
  recover: number;
  telegraph: number;
  /** 追击范围（超出则脱战或重定位）。 */
  chaseRange: number;
  /** 转向能力 0~1。1 表示可瞬间转向。 */
  turnRate: number;
  /** 击退抗性 0~1。 */
  knockbackResist: number;
  /** 硬直抗性 0~1。 */
  staggerResist: number;
  /** 行为状态机。 */
  states: BehaviorState[];
  skills: EnemySkill[];
  /** 出现条件。 */
  spawnCondition: string;
  /** 最早出现时间（秒）。 */
  earliestTime: number;
  /** 掉落经验球数量。 */
  xpOrbs: number;
  /** 单个经验球价值。 */
  xpValue: number;
  /** 击杀获得的剑意。 */
  intentGain: number;
  /** 视觉辨识特征。 */
  silhouette: string;
  /** 玩家应对方式。 */
  counterplay: string;
  /** 战术职责回答。 */
  answers: {
    whyNeeded: string;      // 为什么需要这种敌人
    whatProblem: string;    // 解决什么玩法问题
    howToRead: string;      // 如何提前识别危险
    howToCounter: string;   // 如何反制
    goodWith: string;       // 应与哪些敌人组合
    unfairWith: string;     // 哪些组合容易不公平
  };
  /** Boss 转阶段。 */
  phases: BossPhase[];
  notes: string;
}

/** Boss 阶段。 */
export interface BossPhase {
  id: string;
  name: string;
  /** 进入该阶段的生命比例阈值（0~1）。 */
  hpThreshold: number;
  /** 该阶段可用技能 ID。 */
  skills: string[];
  /** 攻击间隔倍率。 */
  intervalMult: number;
  /** 预警时间倍率。 */
  telegraphMult: number;
  /** 阶段描述。 */
  description: string;
}

/** 出生方向。 */
export type SpawnDirection = 'ring' | 'north' | 'south' | 'east' | 'west' | 'aim' | 'flank';

export const DIRECTION_NAME: Record<SpawnDirection, string> = {
  ring: '环形包围',
  north: '北侧',
  south: '南侧',
  east: '东侧',
  west: '西侧',
  aim: '朝向一侧',
  flank: '两翼',
};

/** 怪潮片段。 */
export interface WaveSegment {
  id: string;
  label: string;
  startTime: number;
  endTime: number;
  enemyId: string;
  /** 每次刷怪数量。 */
  packSize: number;
  /** 刷怪间隔（秒）。 */
  interval: number;
  direction: SpawnDirection;
  /** 出生距离（像素）。 */
  spawnDistance: number;
  /** 该片段同屏存活上限。 */
  aliveCap: number;
  /** 压力权重 0~1，用于节奏曲线。 */
  pressure: number;
  /** 阶段标签。 */
  phase:
    | 'establish'  // 建立战斗体验
    | 'growth'     // 成长
    | 'ramp'       // 增压
    | 'breakthrough' // 构筑质变
    | 'peak'       // 高峰
    | 'breather'   // 喘息
    | 'ramp2'      // 再次增压
    | 'boss'       // 首领
    | 'settle';    // 结算
  /** 备注。 */
  notes: string;
}

export const PHASE_NAME: Record<WaveSegment['phase'], string> = {
  establish: '建立战斗体验',
  growth: '成长',
  ramp: '增压',
  breakthrough: '构筑质变',
  peak: '高峰',
  breather: '喘息',
  ramp2: '再次增压',
  boss: '首领与结算',
  settle: '结算',
};

/** 怪潮方案。 */
export interface WaveTimeline {
  id: string;
  name: string;
  status: ContentStatus;
  /** 总时长（秒）。 */
  duration: number;
  /** 同屏活跃敌人预算。 */
  aliveBudget: number;
  segments: WaveSegment[];
  /** 特殊事件。 */
  events: WaveEvent[];
  summary: string;
  notes: string;
}

/** 特殊事件。 */
export interface WaveEvent {
  id: string;
  time: number;
  kind: 'elite' | 'boss' | 'breather' | 'drop' | 'shrine' | 'note';
  label: string;
  enemyId?: string;
  notes: string;
}

/** 单局模拟记录（统一后的中间格式）。 */
export interface TrialRecord {
  /** 数据来源标识。 */
  source: string;
  /** 数据版本（commit SHA 或文件指纹）。 */
  dataVersion: string;
  /** 游戏版本。 */
  gameVersion: string;
  /** 随机种子。 */
  seed: number;
  /** 预设编号（1~6）。 */
  preset: number;
  /** 预设名称。 */
  presetName: string;
  /** 操作策略编号。 */
  mode: number;
  /** 操作策略名称。 */
  modeName: string;
  /** 模拟帧数。 */
  ticks: number;
  /** 击杀数。 */
  kills: number;
  /** 战斗秒数（含命中停顿）。 */
  seconds: number;
  /** 清场秒数，0 表示未清场。 */
  clear: number;
  /** 总有效伤害。 */
  damage: number;
  /** 普攻伤害（含剑影）。 */
  lightDamage: number;
  /** 重击施放次数。 */
  heavyCasts: number;
  /** 飞剑施放次数。 */
  flyingCasts: number;
  /** 敌群规模。 */
  packSize: number;
  /** 敌群描述。 */
  packLabel: string;
  /** 门派（由预设推导）。 */
  schools: School[];
  /** 未知字段原样保留。 */
  extra: Record<string, string | number>;
  /** 导入时间戳。 */
  importedAt: number;
  /** 是否测试夹具数据。 */
  isFixture: boolean;

  // ── 批量平衡输出专用字段；INK TRIAL 记录没有这些字段 ──
  /** 数据形态。缺省视为 INK TRIAL。 */
  shape?: 'ink-trial' | 'balance-v2' | 'balance-v3';
  /** 战斗唯一 ID（seed:preset:scene:strategy）。 */
  fightId?: string;
  /** 场景 ID。 */
  scene?: string;
  /**
   * 操作策略 ID。
   * schema 2/3 是字符串（slash / assist / cast / preempt / face / dense / gather / dodge / heavy）；
   * INK TRIAL 没有这个字段，用 mode 编号表示。
   */
  strategy?: string;
  /** 瞄准方式。 */
  aim?: string;
  /**
   * 战斗结局：clear / boss / survived / death / timeout。
   * INK TRIAL 没有这个字段，由 clear 是否大于 0 推导（只可能是 clear 或 unknown）。
   */
  end?: string;
  /**
   * 场景的成功条件：clear / boss / survive。
   * 这是「这一局的胜利标准」，与 end（实际发生了什么）是两件事。
   * 缺失时按 clear 处理（INK TRIAL 的固定敌群）。
   */
  success?: string;
  /** 实际运行的逻辑步数。 */
  frames?: number;
  /** 命中停顿秒数。 */
  hitstopSeconds?: number;
  /** 主角承伤。 */
  taken?: number;
  /** 间接伤害。schema 2 专有；schema 3 已拆分为独立伤害列，此字段不再出现。 */
  indirectDamage?: number;
  /** 普攻施放次数。 */
  lightCasts?: number;
  /** 自动施放次数。 */
  lightAuto?: number;
  heavyAuto?: number;
  flyingAuto?: number;
  /** 组合技发动次数。 */
  formations?: number;
  formationGaps?: number;
  /** 第一次组合技的战斗秒数；未发动为 undefined（不是 0）。 */
  firstFormation?: number;
  /** 组合技平均间隔；发动少于两次为 undefined。 */
  formationGap?: number;
  /** 空放率（未命中 / 完成施放）。技能从未施放时为 undefined，0 表示施放且全中。 */
  lightWhiff?: number;
  heavyWhiff?: number;
  flyingWhiff?: number;
  /** 技能就绪但未施放的秒数。 */
  heavyIdle?: number;
  flyingIdle?: number;
  /** 同屏敌人峰值。 */
  peak?: number;
  projPeak?: number;
  fxPeak?: number;

  /**
   * schema 3 的十三个伤害来源列。
   * schema 3 移除了 indirect_damage（它把重击、飞剑、组合技、灼烧等全部混在一起），
   * 改为每个命中来源一列，十三列之和等于 damage。
   * schema 2 的记录没有这些字段。
   */
  damageChannels?: Partial<Record<DamageChannel, number>>;
  /** schema 3 的自动施放伤害（damage_* 中由自动施放造成的部分）。 */
  autoChannels?: Partial<Record<'light' | 'heavy' | 'flying', number>>;

  /** balance.csv 的原始列值，用于无损导出。 */
  balanceRaw?: Record<string, string>;
}

/**
 * schema 3 的十三个伤害来源。
 * 顺序与 InkBench.WriteCsv 的 damage_* 列一致。
 */
export const DAMAGE_CHANNELS = [
  'light',
  'heavy',
  'dash',
  'flying',
  'ult',
  'net',
  'garden',
  'fault',
  'chain',
  'echo',
  'burn',
  'ring',
  'lotus',
] as const;

export type DamageChannel = (typeof DAMAGE_CHANNELS)[number];

export const DAMAGE_CHANNEL_NAME: Record<DamageChannel, string> = {
  light: '普攻',
  heavy: '重击',
  dash: '闪避',
  flying: '飞剑',
  ult: '绝技',
  net: '九霄雷剑',
  garden: '焚天剑阵',
  fault: '天雷地火',
  chain: '连锁闪电',
  echo: '剑影',
  burn: '灼烧',
  ring: '火环',
  lotus: '火莲',
};

/** 导入批次。 */
export interface ImportBatch {
  id: string;
  fileName: string;
  importedAt: number;
  /**
   * 数据版本（兼容旧字段）。
   * 新代码应使用 runIdentity 里的分项，不要把不同含义的版本混成一个字符串。
   */
  dataVersion: string;
  /** 游戏版本（兼容旧字段）。新代码应使用 runIdentity.gameCommit。 */
  gameVersion: string;
  /** 这一批的运行身份，各项分开记录，互不混淆。 */
  runIdentity: RunIdentity;
  recordCount: number;
  /** 解析过程中的警告。 */
  warnings: string[];
  /** 解析失败的行数。 */
  errorLines: number;
  /** 是否测试数据。 */
  isFixture: boolean;
  /** 格式。 */
  format: 'ink-trial-log' | 'csv' | 'json' | 'jsonl';
}

/**
 * 运行身份：把过去混在一个「版本」字符串里的东西拆开。
 *
 * 这些是不同的事实，任何一项都不能冒充另一项：
 * - gameCommit：游戏仓库的提交 SHA（40 位十六进制）。
 * - actionsRunId：GitHub Actions 的运行编号（一串十进制数字，例如 50204349908）。
 * - dataSchemaVersion：批量平衡输出的 schema 版本（2 / 3）。
 * - godotVersion：Godot 引擎版本（4.7.2）。
 * - buildVersion：构建版本号（目前游戏侧没有输出）。
 * - batchRunId：批次自己的运行 ID（run-manifest.json 的 run_id）。
 * - createdAt：批次生成时间（run-manifest.json 的 created_at）。
 *
 * 无法识别时一律是 undefined，界面显示「未知」，禁止猜测。
 */
export interface RunIdentity {
  gameCommit?: string;
  actionsRunId?: string;
  dataSchemaVersion?: number;
  godotVersion?: string;
  buildVersion?: string;
  batchRunId?: string;
  createdAt?: string;
  /** 模拟帧率（逻辑步每秒）。 */
  simulationRate?: number;
  /** 逻辑步数上限。 */
  observeFrames?: number;
  /** 是否 mini 批次。 */
  mini?: boolean;
}

/** 战斗结局。 */
export type FightEnd = 'clear' | 'boss' | 'survived' | 'death' | 'timeout';

export const FIGHT_ENDS: FightEnd[] = ['clear', 'boss', 'survived', 'death', 'timeout'];

export const END_NAME: Record<FightEnd, string> = {
  clear: '清场',
  boss: '击杀首领',
  survived: '存活',
  death: '阵亡',
  timeout: '超时',
};

/**
 * 场景目标：这一局的胜利标准。
 * 与 FightEnd（实际发生了什么）是两件事：一局 boss 场景的结局可能是 timeout，
 * 它的目标是 boss。
 */
export type SceneGoal = 'clear' | 'boss' | 'survive';

export const SCENE_GOALS: SceneGoal[] = ['clear', 'boss', 'survive'];

export const GOAL_NAME: Record<SceneGoal, string> = {
  clear: '清场',
  boss: '击杀首领',
  survive: '生存',
};

/** 场景目标对应的成功结局。 */
export const GOAL_SUCCESS_END: Record<SceneGoal, FightEnd> = {
  clear: 'clear',
  boss: 'boss',
  survive: 'survived',
};

/**
 * 哪些场景属于哪个目标（data-schema.json 的 goals 段）。
 * 用于在缺少 success 列时按场景名推断目标。
 */
export const SCENE_GOAL_BY_NAME: Record<string, SceneGoal> = {
  dense: 'clear',
  spread: 'clear',
  tough: 'clear',
  mixed: 'clear',
  surround: 'clear',
  column: 'clear',
  ranged: 'clear',
  elite: 'clear',
  boss: 'boss',
  trickle: 'survive',
};

/** 校验问题。 */
export interface ValidationIssue {
  id: string;
  severity: 'error' | 'warning' | 'info';
  /** 所属模块。 */
  scope: 'technique' | 'combo' | 'build' | 'enemy' | 'wave' | 'config';
  /** 关联对象 ID。 */
  targetId: string;
  /** 规则代号。 */
  rule: string;
  message: string;
  /** 修复建议。 */
  hint: string;
}

/** 编辑记录。 */
export interface EditLogEntry {
  id: string;
  at: number;
  module: string;
  action: string;
  targetId: string;
  summary: string;
}

/** 完整配置包。 */
export interface LabConfig {
  schemaVersion: number;
  /** 配置版本号（每次保存递增）。 */
  configVersion: number;
  updatedAt: number;
  techniques: Technique[];
  combos: ComboDefinition[];
  builds: Build[];
  enemies: Enemy[];
  timelines: WaveTimeline[];
}
