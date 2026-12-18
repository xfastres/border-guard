# 《边境守卫》C# 与视觉升级 · 第一个可试玩里程碑

## 分支与基线

| 项目 | 实际记录 |
| --- | --- |
| 新分支 | `feat/godot-csharp-visual-overhaul` |
| 创建时间 | 2026-12-03 16:20:35（北京时间） |
| 基线 | `feat/godot-stage2-fortress-graybox`，`6cef8183768fa45e7ce85b40bbfc4625bfe77dff` |
| R3 定稿 | `d3c95ab78502f66b2583ddf737b275beb0c78c90`，是基线的直接父提交 |
| 核对结果 | 原工作区和 Stage 2 检出均干净。GitHub 返回的 Stage 2 分支 HEAD 与本地一致。 |
| 本地 Git | 原工作区的元数据写入受限，Stage 2 的远程 fetch 被网络阻断。新分支位于独立的稀疏检出，沿用 Stage 2 本地保有的源码与历史对象。 |
| 提交 | `1a64880` 工程基础、`e74b3c5` 要塞视觉、`187d98f` 安全通道。本报告提交补齐验证和导出入口。 |

原 `main` 与 Stage 2 分支仍可用于对照。新分支提交留在本地。

## 玩家现在能看到什么

- 普通战役 W1–W10 使用 R3 斜俯视关隘。主菜单的「关隘试战 · 视觉样板」可直达独立的 W5。牌坊、石阶、城墙、楼阁、山形和树群来自 Stage 2 场景。以仓库的 `art_src/references/arena-concept.png` 核对冷色石材。程序制作的可平铺石材随战斗平面透视，石砌结构和屋面共用材质纹理并设有各自的映射。远景的明度和颜色随距离改变。
- 剑修、妖兵、狼和镇关妖将使用工程已有的分离图像和多姿态资源。脚底仍跟随战斗坐标，近处人物变大，前排可以挡住身后人物。场景接触和人物阴影落在地面，攻击预警继续从实际命中区域生成。模型替换与动画细化仍是后续美术工作，山林和木构细节保留早期造型。
- W10 和 W20 胜利后，原结算、突破和备战先完成。整备页出现「前往下一区域」。用 WASD 或方向键从当前战场位置走过北侧通道，进入下一战场南侧时关门。通道只处理移动，下一波沿用同一份构筑、资源、生命和护盾。冷却继续沿用原有的新波次初始化。
- 通道以连续坐标连接战区入口。第二区域和第三区域的战斗仍采用现有竞技场资源，两处区域主题与正式环境待后续制作。通道只支持键盘，交互提示使用现有按键说明。

## 工程迁移审计

`project.godot` 的主场景是 `main.tscn`，根节点挂 `interface/game.gd`。该节点创建 Arena、音效与 HUD 并连接窗口焦点、尺寸及按钮事件。工程没有 Autoload。场景用 `.tscn` 组合，建筑网格用 `.obj` 资源导入。Windows 预设为 x86‑64，EXE 与 PCK 分开。

本轮加入目标 `net8.0` 的 `BorderGuard.csproj`，对齐 Godot 4.7.2 .NET。首个 C# 模块 `managed/FortressProjection.cs` 移植同一套 R3 投影、地面拾取和尺度计算。启用 `--fortress-art --managed-projection` 后，关隘运行时会尝试挂载它。自动测试验证节点绑定和信号，并在三档取景、五个战场点和三档高度对照原公式。当前机器缺 .NET SDK 与 Godot .NET 编辑器，这条路径尚未通过编译或实机测试，因此保留 GDScript 投影入口。

仍有 55 个 GDScript 文件，其中 38 个参与运行游戏。其余为 14 个场景测试、战斗断言和模拟各 1 个，以及导出许可工具 1 个。

| 模块 | 仍保留的脚本及原因 |
| --- | --- |
| 数据与练习 | `domain/catalog.gd`、`practice/presets.gd`、`practice/training.gd`。先建立数据对照，再替换消费者。 |
| 运行上下文与装备 | `campaign_state.gd` 持有随机流、存档及跨波状态，`inventory.gd` 处理装备和交易，`hero_stats.gd` 汇总属性，`campaign.gd` 管理波次、奖励与突破。迁移需要保留状态交接、存档读取及随机数顺序。 |
| 战斗 | `battle.gd`、`wave_plan.gd`、`enemy_ai.gd`、`hero_attacks.gd`、`skill_forms.gd`、`elemental_hooks.gd`、`build_routes.gd`、`breaker.gd`、`combat_data.gd`。这些通过状态和字典接口互相调用，迁移需验证伤害、刷怪、首领阶段和奖励交接。 |
| 表现 | `art/` 下 14 个脚本，包括 Arena、R3 投影、人物贴图、技能表现、音效及各战场的绘制脚本。先验证投影挂载，再逐步替换读取战斗状态的组件。 |
| 界面 | `interface/` 下 8 个脚本，包括启动、整备、存档交互、战报、关隘 HUD 和安全通道。依赖战役与战斗接口，保留原调用路径。 |

`scripts/export-godot-data.mjs` 读取网页 `src/data`，展开函数计算结果后生成 `catalog.gd`。`scripts/export-godot-practice.mjs` 运行网页的真实练习预设并生成 `presets.gd`。下一步可以从同一 JavaScript 来源并行导出 JSON，先逐条对照 168 套预设，再迁移数据加载、随机流以及战役和战斗。这样可以确认 C# 客户端加载的是同一套数值。

## 实测记录

| 验证 | 结果 |
| --- | --- |
| 源码资源导入、客户端节点、战斗入口 | Godot 4.7.2 Standard 导入通过。鼠标、键盘、商店、战斗、设置、结算及 W1、W30 启动烟测通过。 |
| 战役业务 | 原战役、W10 技能形态、构筑路线、W29 倒计时和 W30 机制回归通过。战斗为 99 项断言。 |
| 两次区域切换 | 覆盖 W10/W20 奖励阻塞、单向步行、城门关闭、跨区位置和状态、W20 失败结束。 |
| 数据对照 | 168 套练习配置、147 套装备灵印、3,949 项检查通过。由现有 JavaScript 验证脚本生成数据，Godot 单独运行对照测试。 |
| R3 与 W5 | 原 R3、Stage 2、W5 表现和 153 项美术管线检查通过。同一组 W5 输入下，更新前后的移动、生命、护盾、击杀和敌人状态一致。 |
| 画面与视频 | 实机 1600×900 和 1920×1080。Boss 截图由战斗 AI 实际生成预警。移动视频由 Godot Movie Maker 录制，1280×800、30 FPS、约 9.07 秒。 |
| Windows 预览 | 标准 Windows EXE 导出缺少匹配模板。PCK 导出成功，预览启动程序调用本机已安装的 Godot 4.7.2，通过无窗口和实际窗口启动。随包附带的备用引擎在受限进程中返回 DLL 初始化失败。 |
| C# 发布 | `dotnet build` 返回未安装 SDK。`.NET` 节点运行、对照测试和正式 x64 导出待同版本 .NET 编辑器、SDK 及 .NET 模板就绪。 |

图形压测使用 Windows、GTX 1060 3 GB、OpenGL Compatibility、1600×900、145 敌同屏，预热 60 步后取 300 个样本，关闭垂直同步。两轮都使用同一固定压测，单位为毫秒。

| 场景 | 战斗 CPU 中位 / p95 | 帧间隔中位 / p95 |
| --- | ---: | ---: |
| Stage 2 灰盒 | 4.20 / 8.21 | 143.68 / 180.56 |
| 新要塞画面 | 4.23 / 7.90 | 43.01 / 59.09 |

43.01 ms 的中位帧间隔约为 23 FPS。高密度压力下仍未达到 60 FPS。优先继续测量大量敌人绘制及绘制指令重建的耗时。战役回归使用测试入口和节点场景，完整一局的自然试玩仍待进行。

## 复现

```powershell
.\scripts\godot.cmd --path godot -- --fortress-art
.\scripts\godot.cmd --headless --path godot --script res://tests/region_passage_test.gd
.\scripts\godot.cmd --path godot --resolution 1600x900 --script res://tests/fortress_art_test.gd -- --capture
.\scripts\godot.cmd --path godot --fullscreen --resolution 1920x1080 --script res://tests/fortress_art_test.gd -- --capture
.\scripts\godot.cmd --disable-vsync --path godot --resolution 1600x900 --script res://tests/density.gd -- --fortress-art
.\scripts\export-godot-dotnet-windows.ps1 -Godot 'C:\path\to\Godot_v4.7.2-stable_mono_win64_console.exe'
```

截图写入 `godot/build/evidence/fortress-art/`。Windows 预览位于 `release/BorderGuard-Windows-Preview.zip`，解压后使用 `Play-Border-Guard.cmd`。
