# 当前状态

2026-12-23。完成情况以实机为准。本文只记录仓库里实际有什么，以及下一步做什么。

## 文档各自负责什么

| 文件 | 职责 |
|---|---|
| [GAME_VISION.md](../GAME_VISION.md) | 产品最终要做成什么样 |
| [README.md](../README.md) | 从哪里启动、目录怎么找 |
| [AGENTS.md](../AGENTS.md) | AI 协作时哪些决定不能擅自做 |
| [CONTEXT.md](../CONTEXT.md) | 战斗与成长用词 |
| 本文 | 现在做到哪、下一步是什么 |
| [archive/](../archive/README.md) | 历史工程和旧说明 |

## 工程

远端只有 `main` 和 `dev`。`main` 只含 `lingguan/`，下表其余工程都在 `dev`。

| 位置 | 内容 | 现在的处理 |
|---|---|---|
| [lingguan-arena/](../lingguan-arena/README.md) | 约 3 分钟一局的短局实验。五把剑、六种敌人、墨王决战、剑悟录和六档难度 | 建议优先试玩。不是默认入口，没有真人试玩结论 |
| [lingguan-ink/](../lingguan-ink/README.md) | F5 进入 [V1.2](../lingguan-ink/V12.md)：洞府、御剑、15 潮。`V13Playtest.tscn` 是 [V1.3 四派短测](../lingguan-ink/V13-PLAYTEST.md)。另有旧版 `Arena.tscn` 和 `FunSandbox.tscn` | 保留作对照。Arena 的后续改动只在 `lingguan-arena/` |
| [lingguan/](../lingguan/README.md) | 三地三十战、雪关十战、存档和成长。`main` 与 `dev` 源码相同 | 保留，仍是默认工程 |
| [设计工作台](../tools/game-design-lab/README.md) | 本地编辑候选内容、分析战斗记录 | 参考数据锁定在 `4e40441`，不自动同步游戏 |
| [archive/](../archive/README.md) | 《边境守卫》、早期灵关样板、雪渡与轻重派生 | 保持归档 |

旧文档提到的 `codex/lingguan-ink-v12`、`codex/lingguan-ink-v13-playtest`、`codex/arena-round2` 和 `cursor/recover-arena-session-b219` 在远端已不存在，V1.2、V1.3 和 Arena 的成果都在 `dev`。

`lingguan/` 的正式开局会在准备塔防波次之前返回剑修流程，但场景、`Game` 类和大量分支仍留在旧塔防壳上。试玩结论出来之前不拆这层壳。

## 和宪章的差距

[恢复的会话记录](../lingguan-arena/notes/2026-12-23-arena-first-round.md)写明，所有者同意首版先只做 3～5 分钟一局的 Arena，放下双成长和洞府。宪章 V1.3 尚未据此修改，以下冲突等所有者确认。

| 宪章 V1.3 | `lingguan-arena/` 现状 |
|---|---|
| 单局 20～30 分钟，短局不作为交付 | 约 3 分钟一局 |
| 双成长与洞府是首版支柱 | 都没有。跨局只保留解锁、难度、纪录和剑悟录 |
| 五槽剑谱，自由装卸、换位、跨派搭配 | 升级三选一，选后叠加，不能装卸 |
| 至少一条可击败首领的全自动构筑 | 只自动出剑的脚本 0/15 通关 |
| 常规首领允许秒杀 | 首领对短时间内的连续伤害递减，防止秒杀 |
| 战中不领奖，波末自选 | 升级立即弹出三选一 |
| 目标四派，玄冰后续评估 | 五派，含玄冰 |

`lingguan/` 仍是分组遭遇、固定入页、条件触发绝技，没有连续妖潮和自由剑谱。[lingguan-production.md](lingguan-production.md) 描述三地战役切片，[quality-plan/night-report.md](quality-plan/night-report.md) 是雪关十战的验证记录。

## 验证到哪一步

| 工程 | 自动检查 | 未运行 |
|---|---|---|
| Arena | 2026-12-23 在 Windows 上用 `1c3fc2a` 的代码构建，0 警告 0 错误，`--arena-smoke` 通过，并重跑平衡回放。[数据与局限](../lingguan-arena/notes/arena-round2.md) | 真人试玩、实机帧率。没有 CI 覆盖 |
| V1.2 | 模块检查、15 潮回放、82 局玩家脚本。[记录](../lingguan-ink/V12.md) | Windows 图形、原生帧率、真人试玩 |
| V1.3 四派 | 固定敌群与三潮换形回放。[记录](../lingguan-ink/V13-PLAYTEST.md) | 黑白辨识、Windows 实机、真人试玩 |

所有者反馈 V1.2 实机存在双线注意力与空匣停火问题。

## 已知的画面问题

2026-12-23 查看 Arena 实际画面与素材所得，尚未修改。

- 主角是细致的动漫画法，普通敌人与魔将是几何色块，首领和场景又是另外两种厚涂，画风不统一。
- 主角在 900 像素高的画面里只有约 85 像素高，石板和灯柱相对人物过大。
- 主角每个朝向 4 张走路图。攻击只画了正面和侧面，向上攻击借用侧面图。待机和闪避各是一张走路图，没有受击和倒地动作。
- 出剑动画期间移动速度降到 38%，按住左键时大部分时间处于这个状态。
- 地面由一张图镜像平铺，能看出重复的对称污渍。

## 运行

`lingguan-arena/` 和 `lingguan-ink/` 不需要私有包。`lingguan/` 的干净检出不能编译，公开代码引用私有包里的 `RaggedInk`、`WindGlyphs`、`WolfGlyphs`、`WolfMask`，安装方式见 [lingguan/README.md](../lingguan/README.md)。

## 下一步

1. 所有者试玩 Arena，记录是否想马上再来一局。
2. 所有者确认是否按 Arena 修改宪章。V1.3 原有的四派验证与完整局要求见[验证计划](ink-bcd-review.md)和[交付单](ink-delivery.md)，确认前继续有效。
3. 按上面的画面问题先做一小段样板，认可后再批量替换素材。
