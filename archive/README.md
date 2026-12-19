# 历史归档

开发入口见[仓库首页](../README.md)。本目录只保存历史内容，按产品与类型分类，文件均保留，未删除。

## 分类

| 路径 | 内容 |
|---|---|
| [`border-guard/`](border-guard/README.md) | 《边境守卫》历史工程 |
| [`border-guard/src/`](border-guard/src/) · [`balance/`](border-guard/balance/) · [`index.html`](border-guard/index.html) | 网页 v0.60 模块化源码与数值 |
| [`border-guard/Border-Guard-v0.60.html`](border-guard/Border-Guard-v0.60.html) | 冻结原版 HTML 基线，字节未改 |
| [`border-guard/baselines/`](border-guard/baselines/) | 模块化前只读备份基线 |
| [`border-guard/godot/`](border-guard/godot/) | Godot 4.7.2 桌面版工程 |
| [`border-guard/art_src/`](border-guard/art_src/) · [`ASSET_MANIFEST.json`](border-guard/ASSET_MANIFEST.json) | 桌面版美术源文件与清单 |
| [`border-guard/html/`](border-guard/html/) | v0.17–v0.52 离线试玩 HTML |
| [`border-guard/html-docs/`](border-guard/html-docs/) | 上述 HTML 版本的说明与评审 |
| [`border-guard/docs/`](border-guard/docs/) | 网页重构、Godot 迁移、会话与设计文档 |
| [`border-guard/tests/`](border-guard/tests/) · [`scripts/`](border-guard/scripts/) | 历史测试、构建与导出脚本 |
| [`lingguan-prototypes/`](lingguan-prototypes/) | 《失落灵关》旧分支样板与参考，不参与当前构建 |

## 2026-12-19 水墨分支整理

以下两个原始提交均已作为归档合并的父提交保留。删除旧分支后仍可按提交号恢复。恢复时在仓库根目录使用独立工作树，避免覆盖当前工程。

| 实验 | 存放位置 | 保留内容 |
|---|---|---|
| 雪渡 · 缚铃 | [独立工程](lingguan-prototypes/snow-study/交付说明.md) · [原始快照](https://github.com/xfastres/border-guard/tree/7b31d45d48ab4e27e698833f6f113fb7b035b567/Snow) | 单敌对练、分件骨骼、素材与制作脚本。原分支对宪章的提案保留在原始快照中 |
| 轻重派生 | [原始工程](https://github.com/xfastres/border-guard/tree/630d76d7ceee4ffef15388c7238fdec015c1cd77/lingguan-ink) · [独有改动](https://github.com/xfastres/border-guard/compare/d81273791f8a36f650fafebc8b5b0bd41a82d5d5...630d76d7ceee4ffef15388c7238fdec015c1cd77) | 一轻追斩、两轻旋风、三轻贯穿。仅存档，当前水墨剑风与战斗参数保持原样 |

对比轻重派生时，先看 `CombatState.cs` 的 `HeavyRecovery`（0.28 秒），再看 `CombatSimulation.cs` 的 `ExecuteHeavySlash` 和 `AdvanceCyclone`。旧旋风移动 1.08 秒，每 0.18 秒至多触发一次伤害，总计最多六次。移植前需单独评估自动协攻、击中触发与首领伤害，避免把整套旧战斗逻辑覆盖到当前工程。

```bash
git worktree add --detach ../lingguan-heavy-study 630d76d7ceee4ffef15388c7238fdec015c1cd77
git worktree add --detach ../lingguan-snow-study 7b31d45d48ab4e27e698833f6f113fb7b035b567
```

## 旧路径对照

历史报告和旧说明里的路径，按下面查找：

| 旧路径 | 现路径 |
|---|---|
| 仓库根 `Border-Guard-v0.60.html` | `archive/border-guard/Border-Guard-v0.60.html` |
| `src/` `balance/` `index.html` `package.json` `vite.config.js` | `archive/border-guard/` 下同名路径 |
| `godot/` `art_src/` `ASSET_MANIFEST.json` | `archive/border-guard/` 下同名路径 |
| `tests/` `scripts/` | `archive/border-guard/` 下同名路径 |
| `archive/versions/` | `archive/border-guard/html/` |
| `archive/docs/` | `archive/border-guard/html-docs/` |
| `archive/baselines/` | `archive/border-guard/baselines/` |
| `docs/architecture/` `docs/godot/` `docs/v0.60-review/` `docs/sessions/` `docs/PROJECT_HANDOFF.md` | `archive/border-guard/docs/` 下对应路径 |
| `docs/reference/branch-migration-2026-12-16/` | `archive/lingguan-prototypes/branch-migration-2026-12-16/` |

历史阶段报告保留当时写法，不逐份改写。复跑命令以 `archive/border-guard/` 为工作目录。

## 如何运行历史工程

网页与桌面命令在 `archive/border-guard/` 下执行，见 [border-guard/README.md](border-guard/README.md)。
