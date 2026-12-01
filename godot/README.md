# Border Guard Godot 开发入口

Godot 端使用 **4.7.2 标准版（Windows x64）、GDScript 和 Compatibility 渲染器**。`godot/` 是独立工程，包含启动场景、冒烟测试和 Windows 导出预设。同一仓库的根目录继续承载 HTML/Vite 工程，现有 npm 命令从仓库根目录执行。

## 从仓库根目录运行

```powershell
.\scripts\godot.cmd --version
.\scripts\godot.cmd --path godot --editor
.\scripts\godot.cmd --path godot
```

启动器使用仓库内的便携编辑器，不需要设置 Windows PATH。新环境可以从 [4.7.2 官方发布页](https://godotengine.org/download/archive/4.7.2-stable/) 下载 Windows x86_64 标准版，将压缩包内的两个 exe 解压到仓库的 `.godot-tools/4.7.2-stable/`，并在同一目录创建空文件 `_sc_`。若要在图形界面导入，从项目管理器选中 `godot/project.godot`。

## 自动化检查

```powershell
.\scripts\godot.cmd --headless --path godot --import
.\scripts\godot.cmd --headless --path godot --quit-after 3
.\scripts\godot.cmd --headless --path godot --check-only --script res://tests/smoke.gd
.\scripts\godot.cmd --headless --path godot --script res://tests/smoke.gd
```

`--import` 初始化资源缓存。`--check-only` 解析指定脚本。冒烟测试实际加载主场景，成功会打印 `Godot smoke test passed`，失败会返回非零退出码。运行这些检查只需对应平台上的标准版编辑器，无需窗口、GPU 或测试插件。自动化任务应检查退出码，冒烟测试还应确认通过消息。

## 导出 Windows x64

在 Godot 的 **编辑器 → 管理导出模板** 中，选择 Windows x64 模板并安装。也可以从官方发布页下载同版本的标准版 `.tpz`，在模板管理器中选择「从文件安装」。便携编辑器将模板放在 `.godot-tools/4.7.2-stable/editor_data/export_templates/4.7.2.stable/`。

```powershell
New-Item -ItemType Directory -Force godot/build/windows | Out-Null
.\scripts\godot.cmd --headless --path godot --export-release "Windows Desktop" build/windows/BorderGuard.exe
```

预设生成免安装的 `BorderGuard.exe` 和 `BorderGuard.pck`，分发时将两者放在同一目录。当前预设用于未签名测试包。正式签名需要 Windows SDK 的 SignTool 和代码签名证书。模板和编辑器版本要保持一致。 [Godot Windows 导出文档](https://docs.godotengine.org/en/4.7/tutorials/export/exporting_for_windows.html)

## 迁移从哪里开始

第一步可把一个不依赖 DOM 的小型纯逻辑模块移入 Godot，例如地形查询。先用现有 JavaScript 测试固定输入和期望输出，再让 GDScript 对同一组数据跑无界面验证。之后再迁移玩法系统、场景和存档。
