# 历史归档

当前开发线在仓库根的 [`lingguan/`](../lingguan/README.md)。本目录只保存历史内容，按产品与类型分类，文件均保留，未删除。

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
