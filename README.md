# 失落灵关

当前仓库保存俯视角动作割草的开发源码。产品方向见 [GAME_VISION.md](GAME_VISION.md)，实际完成情况见 [docs/STATUS.md](docs/STATUS.md)，源码与运行要求见 [lingguan/README.md](lingguan/README.md)。

- **战役试玩**　使用获授权的完整试玩包，解压整个目录后在 Windows 启动 `Lingguan.exe`，Linux 启动 `Lingguan.x86_64`。仓库源码和私有资源包都不能单独试玩。
- **战役开发**　按 [接入说明](lingguan/README.md) 安装私有资源包（overlay，不提交到 Git），再用 Godot 4.7.2 .NET 和 .NET 8 SDK 打开 `lingguan/project.godot`。按 F5 运行 `FrostRoad.tscn`。
- **Arena 短局试玩**　在 `dev` 用 Godot 4.7.2 .NET 打开 [lingguan-arena/](lingguan-arena/README.md) 的 `project.godot`，构建后按 F5。约 3 分钟一局，无需私有包。
- **水墨试玩**　在 `dev` 检出 [lingguan-ink/](lingguan-ink/README.md)，进入该目录运行 `dotnet build LingguanInk.csproj`，再用 Godot 4.7.2 .NET 打开该目录的 `project.godot`。F5 进入 V1.2 洞府与御剑，此工程无需旧战役私有包。
- **分支**　`main` 保留现有基线，日常开发用 `dev`。Arena、水墨候选与旧战役是三个独立工程，前两个只在 `dev`。

## 项目目录

| 目录 / 文件 | 用途 |
|---|---|
| [`tools/game-design-lab/`](tools/game-design-lab/README.md) | 独立设计工作台。Windows 双击 `start.bat`，Linux 和 macOS 运行 `./start.sh` |
| [`lingguan-arena/`](lingguan-arena/README.md) | 约 3 分钟一局的短局实验，建议优先试玩 |
| [`lingguan-ink/`](lingguan-ink/README.md) | 水墨割草候选，含 V1.2 洞府与御剑、V1.3 四派短测 |
| [`lingguan/`](lingguan/README.md) | 《失落灵关》当前开发源码，不含私有资源 |
| [`GAME_VISION.md`](GAME_VISION.md) | 产品方向宪章 |
| [`docs/STATUS.md`](docs/STATUS.md) | 当前做到哪、下一步试什么 |
| [`docs/lingguan-production.md`](docs/lingguan-production.md) | 三地战役切片，不是产品宪章 |
| [`docs/quality-plan/night-report.md`](docs/quality-plan/night-report.md) | 雪关十战开发验证记录 |
| [`docs/reference/`](docs/reference/) | 愿景对标与竞品研究 |
| [`archive/`](archive/README.md) | 历史项目归档，按产品与类型分类 |
| [`CONTEXT.md`](CONTEXT.md) | 战斗与成长用词 |
| [`AGENTS.md`](AGENTS.md) | 工程协作规范 |

《边境守卫》网页 v0.60、Godot 桌面版和更早的 HTML 试玩已归入 [`archive/border-guard/`](archive/border-guard/README.md)，不是《失落灵关》的入口。水墨构建与回归在 `dev` 的相关文件变更后运行。
