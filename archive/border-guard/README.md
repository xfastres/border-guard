# 边境守卫 · 历史工程

本目录是《边境守卫》的完整历史工程。网页 v0.60、Godot 桌面版、旧 HTML 试玩和配套文档都在这里。当前仓库开发线是根目录的《失落灵关》。

在本目录执行网页命令：

```sh
npm ci
npm run dev
npm run build
npm run test:unit
npm run test:integration
npm run test:arch
npm run test:baseline
```

- 冻结原版：`Border-Guard-v0.60.html`，对照副本：`baselines/Border-Guard-v0.60-before-modular.html`
- 模块化源码：`src/`、`balance/`、`index.html`
- 桌面版：`godot/project.godot`，导出脚本 `scripts/export-godot-windows.ps1`
- 旧 HTML：`html/Border-Guard-v0.17.html` … `html/Border-Guard-v0.52.html`
- 文档：`docs/`、`html-docs/`
- 交接说明：[docs/PROJECT_HANDOFF.md](docs/PROJECT_HANDOFF.md)
- 网页工程约束：[AGENTS.md](AGENTS.md)

构建产物输出到本目录下的 `dist/` 与 `release/`，不入库。旧路径对照见 [archive/README.md](../README.md)。
