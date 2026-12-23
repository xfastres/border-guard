# 当前状态

2026-12-19。完成情况以实机为准。本文只记录仓库里实际有什么，以及下一步做什么。

## 文档各自负责什么

| 文件 | 职责 |
|---|---|
| [GAME_VISION.md](../GAME_VISION.md) | 产品最终要做成什么样 |
| [README.md](../README.md) | 从哪里启动、目录怎么找 |
| [AGENTS.md](../AGENTS.md) | AI 协作时哪些决定不能擅自做 |
| 本文 | 现在做到哪、下一步是什么 |
| [archive/](../archive/README.md) | 历史工程和旧说明 |

## 工程

| 位置 | 职责 | 现在的处理 |
|---|---|---|
| `main` / `dev` 的 `lingguan/` | 同一份源码。默认入口 `FrostRoad.tscn` 继承 `Main.tscn`，用 `FrostRoad` 开关进入剑修战役 | 保留。它是三地三十战、雪关十战、存档和成长的现有实现 |
| `dev` 的 [lingguan-ink/](../lingguan-ink/README.md) | 水墨候选，含初始剑式、升级三选一、五槽剑谱、连续妖潮、剑风与结算 | 优先试玩。试玩通过前不升成默认工程 |
| [设计工作台](../tools/game-design-lab/README.md) | 本地编辑候选内容、分析战斗记录 | 参考数据锁定在 `4e40441`，不自动同步游戏 |
| [雪渡与轻重派生](../archive/README.md) | 单敌对练和另一套轻重攻击规则 | 仅存档，不参与当前战斗 |
| `archive/border-guard/` | 网页 v0.60 与旧 Godot 桌面版 | 保持归档 |
| `archive/lingguan-prototypes/` | 更早的灵关样板 | 保持归档 |

`lingguan/` 的正式开局会在准备塔防波次之前返回剑修流程，但场景、`Game` 类和大量分支仍留在旧塔防壳上。试玩结论出来之前不拆这层壳。

## 和宪章的差距

宪章要大地图连续妖潮、每槽多诀且跨派组合、Q 主动绝技。当前 `lingguan/` 仍是分组遭遇、固定入页、条件触发绝技。这些目标都还没实现。

[lingguan-production.md](lingguan-production.md) 描述的是三地战役切片。[quality-plan/night-report.md](quality-plan/night-report.md) 是雪关十战的验证记录。

## 运行

干净的公开检出不能编译完整战役。公开代码引用私有包里的 `RaggedInk`、`WindGlyphs`、`WolfGlyphs`、`WolfMask`。安装方式见 [lingguan/README.md](../lingguan/README.md)。

## 下一步

V1.3 设计已确认 **B/C/D、B/B/A/B**，2026-12-20 按审查建议补充确认十七项细则：全自动保留为成型例外、局外成长服务剑修本人、回锋剑数下放 L2、指挥限方向与收束、槽位三层、保底优先级、身法底线、四派底线三派、短测作为接入门槛、V1.2 候选档不迁移（[明细](ink-bcd-review.md#6-补充确认2026-12-20)）。V1.3 以 `codex/lingguan-ink-v12` 成果为开发基础。所有者反馈 V1.2 实机存在双线注意力与空匣停火问题，HTML 驻留飞剑补丁仍未解决。候选工程运行行为仍为 V1.2。详见[交付范围](ink-delivery.md)及[四派验证计划](ink-bcd-review.md)。

候选任务分支已经实现四派的左右键、身法、剑技、爆发及隔离换形。没有接入正式流程；验证证据和仍待试玩项目见下方。

## V1.2 任务分支复验（2026-12-20）

仅在候选分支 codex/lingguan-ink-v12 完成 R11–R19 开发、自测、总控全局检查、六组换岗独立验证和返工；R20 只追加冷页定位和未采纳的性能试验。[启动、改动与验收矩阵](../lingguan-ink/V12.md#r19)。同种子站桩与成型自动分别验证；剑谱探索性试装的 P1 已独立关闭。

已查实际 Godot 正常入口到 15 潮、结算、实证谱复练和再出发，并复跑 82 条输入脚本。首次开谱与首次写档仍可能有一次性卡顿；Windows 图形、原生帧率、声音/画面观感和真人试玩未运行。不合入 main/dev，不打包，不改变正式入口。

**R21 第二轮系统验收：** [六项修复、换岗复验和证据](../lingguan-ink/V12.md#r21)。补入空匣反击提示、推荐格排除、屏外妖潮提示、键盘选式、续档教学和试剑鼠标退出；交叉发现锁定项焦点后返工，通过最终入口和 82 条无头路线回归。真实 Windows 音画、原生帧率和真人首局仍未验。

## V1.3 隔离试玩分支

四派的 Godot 隔离短测位于 `codex/lingguan-ink-v13-playtest`，从 `993201a` 开发。具体入口、单焦点测试与证据见 [V1.3 试玩和验收](../lingguan-ink/V13-PLAYTEST.md)。没有接入正式抽取、完整历练、局外成长或 V1.2 候选档。暂未运行真人黑白辨识、Windows 实机和原生帧率验收。

## 中断会话恢复的 Arena 短局

2026-12-23。从一次没有推送的会话里，把 Arena 第一轮可恢复的源码放回 `lingguan-arena/`。这是实验工程，不是默认入口，也还没有真人试玩结论。`lingguan-ink/` 仍保留 v13 原文件。恢复范围、替身贴图和未完成项见 [lingguan-arena/RECOVERY.md](../lingguan-arena/RECOVERY.md)。本次恢复跑过编译和无头 smoke；自动平衡回放、实机性能和真人试玩未运行。

## Arena 第二轮短局实验

`codex/arena-round2` 从恢复提交 `0b0c931` 接续。修复全屏遮挡、冲锋预警和灯鬼自爆，调整高难度经验、双魔将奖励与墨王攻防。五派合计 60 局自动回放，普通难度走位加闪避通关 15/15，最高难度 10/15。没有切换默认入口。见[独立工程启动说明](../lingguan-arena/README.md)和[样本及局限](../lingguan-arena/notes/arena-round2.md)。
