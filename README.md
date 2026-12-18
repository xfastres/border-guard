# 失落灵关

当前开发线是俯视角动作割草。产品方向见 [GAME_VISION.md](GAME_VISION.md)，源码与运行要求见 [lingguan/README.md](lingguan/README.md)。

- **试玩**：使用获授权的完整试玩包，解压整个目录后在 Windows 启动 `Lingguan.exe`，Linux 启动 `Lingguan.x86_64`。仓库源码和私有资源包都不能单独试玩。
- **开发**：按 [接入说明](lingguan/README.md) 安装私有资源包（overlay，不提交到 Git），再用 Godot 4.7.2 .NET 和 .NET 8 SDK 打开 `lingguan/project.godot`。按 F5 运行 `FrostRoad.tscn`。

## 项目目录

| 目录 / 文件 | 用途 |
|---|---|
| [`lingguan/`](lingguan/README.md) | 《失落灵关》当前开发源码，不含私有资源 |
| [`GAME_VISION.md`](GAME_VISION.md) | 产品方向宪章 |
| [`docs/`](docs/) | 当前开发线文档与对标研究 |
| [`archive/`](archive/README.md) | 历史项目归档，按产品与类型分类 |
| [`AGENTS.md`](AGENTS.md) | 工程协作规范 |

`godot/` 桌面版和网页 v0.60 已归入 `archive/border-guard/`，不是《失落灵关》的入口。
