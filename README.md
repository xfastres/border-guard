# 失落灵关

当前仓库保存俯视角动作割草的开发源码。产品方向见 [GAME_VISION.md](GAME_VISION.md)，实际完成情况见 [docs/STATUS.md](docs/STATUS.md)，源码与运行要求见 [lingguan/README.md](lingguan/README.md)。

- **试玩**：使用获授权的完整试玩包，解压整个目录后在 Windows 启动 `Lingguan.exe`，Linux 启动 `Lingguan.x86_64`。仓库源码和私有资源包都不能单独试玩。
- **开发**：按 [接入说明](lingguan/README.md) 安装私有资源包（overlay，不提交到 Git），再用 Godot 4.7.2 .NET 和 .NET 8 SDK 打开 `lingguan/project.godot`。按 F5 运行 `FrostRoad.tscn`。
- **分支**：GitHub 默认分支是 `main`。`dev` 与 `main` 是同一份 `lingguan/`。`rebuild/ink-prototype` 是下一阶段优先试玩的水墨实验，`rebuild/grasscut-v1` 是割草实验；两份都还不是默认工程。

## 项目目录

| 目录 / 文件 | 用途 |
|---|---|
| [`lingguan/`](lingguan/README.md) | 《失落灵关》当前开发源码，不含私有资源 |
| [`GAME_VISION.md`](GAME_VISION.md) | 产品方向宪章 |
| [`docs/STATUS.md`](docs/STATUS.md) | 当前做到哪、下一步试什么 |
| [`docs/lingguan-production.md`](docs/lingguan-production.md) | 三地战役切片，不是产品宪章 |
| [`docs/quality-plan/night-report.md`](docs/quality-plan/night-report.md) | 雪关十战开发验证记录 |
| [`docs/reference/`](docs/reference/) | 愿景对标与竞品研究 |
| [`archive/`](archive/README.md) | 历史项目归档，按产品与类型分类 |
| [`AGENTS.md`](AGENTS.md) | 工程协作规范 |

《边境守卫》网页 v0.60、Godot 桌面版和更早的 HTML 试玩已归入 [`archive/border-guard/`](archive/border-guard/README.md)，不是《失落灵关》的入口。Lingguan 的 GitHub Actions 目前仍只监听 `dev`。
