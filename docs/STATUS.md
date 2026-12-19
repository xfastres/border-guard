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

2026-12-19 已确认[御剑首版交付范围](ink-delivery.md)。以下试玩项适用于旧水墨基线。V1.2 的新五槽、成型全自动、战后选择、无强制锁血、双成长与洞府为待开发目标，直接按 20～30 分钟完整局验收。此次文档提交未改变运行入口、玩法或存档。

先用 `dev` 的 `lingguan-ink/` 连续试玩约十分钟，只看五件事：松开按键后挥剑是否仍舒服，普攻能清怪时是否还想用重击和飞剑，换诀后打法是否明显变化，三个流派能否靠画面分辨，死后是否想换一套剑谱再来。通过后再决定哪个工程继续投入。

## V1.2 任务分支初检

仅 `codex/lingguan-ink-v12` 上的水墨候选实现见 [启动、玩法和验证](../lingguan-ink/V12.md)。不改变 `main` / `dev` 的正式工程或原入口。这里的通过项是源码构建和 Godot 无头自动检查，不是图形帧率、真人或发布验收。
