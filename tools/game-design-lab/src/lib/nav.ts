/**
 * 一级导航与页内标签页的定义。
 *
 * 设计目标（来自 Owner 的原话「画面东西太多了，我都不知道怎么看，怎么用」）：
 *   过去九个模块平铺在一级导航，第一次打开时不知道该点哪里。
 *   现在整合成五个一级入口，每个入口对应一件明确的事：
 *     首页         — 我现在可以做什么
 *     剑谱         — 设计剑诀与搭配构筑
 *     敌人与怪潮   — 设计敌人与波次
 *     战斗分析     — 导入数据看懂结果
 *     更多工具     — 专业能力与系统设置
 *
 * 做法不是删除功能，而是把不常用的复杂度收进二级标签页与「更多工具」。
 */

export type NavKey = 'home' | 'techniques' | 'enemies' | 'analytics' | 'more';

/** 页内标签页的标识。全局唯一。 */
export type PageKey =
  | 'home'
  // 剑谱
  | 'tech-list'
  | 'tech-builds'
  | 'tech-combos'
  | 'tech-evolution'
  // 敌人与怪潮
  | 'enemy-list'
  | 'enemy-boss'
  | 'wave-editor'
  // 战斗分析
  | 'ana-import'
  | 'ana-conclusions'
  | 'ana-compare'
  | 'ana-anomalies'
  | 'ana-detail'
  // 更多工具
  | 'more-models'
  | 'more-baseline'
  | 'more-config'
  | 'more-backup'
  | 'more-settings';

export interface PageDef {
  key: PageKey;
  label: string;
  /** 一句话说明这个标签页做什么。 */
  hint: string;
}

export interface NavDef {
  key: NavKey;
  label: string;
  /** 这个入口是做什么的，显示在首页快速开始里。 */
  tagline: string;
  /** 默认打开的标签页。 */
  defaultPage: PageKey;
  pages: PageDef[];
}

export const NAV: NavDef[] = [
  {
    key: 'home',
    label: '首页',
    tagline: '从这里开始',
    defaultPage: 'home',
    pages: [{ key: 'home', label: '首页', hint: '快速开始、继续上次工作、需要关注的问题' }],
  },
  {
    key: 'techniques',
    label: '剑谱',
    tagline: '设计剑诀、搭配构筑',
    defaultPage: 'tech-list',
    pages: [
      { key: 'tech-list', label: '我的剑诀', hint: '查看、新建和修改单张剑诀' },
      { key: 'tech-builds', label: '构筑搭配', hint: '把剑诀装进五个动作槽，查看联动效果' },
      { key: 'tech-combos', label: '组合技', hint: '两派或三派同时出现时触发的招式' },
      { key: 'tech-evolution', label: '进化关系', hint: '剑诀之间的进阶路径' },
    ],
  },
  {
    key: 'enemies',
    label: '敌人与怪潮',
    tagline: '设计敌人、设计波次',
    defaultPage: 'enemy-list',
    pages: [
      { key: 'enemy-list', label: '敌人管理', hint: '普通敌人与精英的属性和行为' },
      { key: 'enemy-boss', label: '首领设计', hint: '首领的阶段与技能' },
      { key: 'wave-editor', label: '怪潮编辑', hint: '在时间轴上安排什么时候出现什么敌人' },
    ],
  },
  {
    key: 'analytics',
    label: '战斗分析',
    tagline: '导入测试结果，看懂区别',
    defaultPage: 'ana-conclusions',
    pages: [
      { key: 'ana-conclusions', label: '分析结论', hint: '先看结论：哪套构筑最好、主动操作有没有收益' },
      { key: 'ana-import', label: '数据导入', hint: '导入战斗测试结果' },
      { key: 'ana-compare', label: '构筑对比', hint: '在相同条件下比较两套设计' },
      { key: 'ana-anomalies', label: '异常样本', hint: '检测到的异常与可疑数据' },
      { key: 'ana-detail', label: '详细数据', hint: '分位数、置信区间与原始记录' },
    ],
  },
  {
    key: 'more',
    label: '更多工具',
    tagline: '数值模型、基线、备份',
    defaultPage: 'more-models',
    pages: [
      { key: 'more-models', label: '数值模型', hint: '用可拖动的例子理解积压、成长和节奏' },
      { key: 'more-baseline', label: '游戏基线', hint: '当前游戏里已经实现的真实数值' },
      { key: 'more-config', label: '原始配置', hint: '配置校验结果与 JSON' },
      { key: 'more-backup', label: '备份恢复', hint: '导出备份、恢复工作台' },
      { key: 'more-settings', label: '设置', hint: '新手引导、术语表、快捷键' },
    ],
  },
];

export function navOf(key: NavKey): NavDef {
  const n = NAV.find((x) => x.key === key);
  if (!n) throw new Error(`未知导航：${key}`);
  return n;
}

export function pageDef(key: PageKey): PageDef {
  for (const n of NAV) {
    const p = n.pages.find((x) => x.key === key);
    if (p) return p;
  }
  throw new Error(`未知页面：${key}`);
}

/** 页面属于哪个一级导航。 */
export function navOfPage(key: PageKey): NavKey {
  for (const n of NAV) {
    if (n.pages.some((p) => p.key === key)) return n.key;
  }
  return 'home';
}
