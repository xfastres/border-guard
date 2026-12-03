# 边境守卫 · Godot 开发与交接

Windows 客户端在仓库根目录的 `release/windows/BorderGuard.exe`。分发时使用 `release/BorderGuard-Windows-x64.zip`，解压后保留同目录的 PCK。游戏采用 Godot 4.7.2 Standard、GDScript 和 Compatibility 渲染器。玩家操作和存档位置见 [PLAY.txt](PLAY.txt)。

## 试玩、调试与导出

以下命令在仓库根目录执行。便携引擎和对应 x64 模板已经就绪。

```powershell
.\scripts\godot.cmd --path godot
.\scripts\godot.cmd --path godot --editor
.\scripts\godot.cmd --path godot -- --seed=1337
.\scripts\godot.cmd --path godot -- --practice=30/fire/strong
.\scripts\export-godot-windows.ps1
```

普通启动进入主菜单，固定种子进入择取神通，阶段练习直接进入指定波次的整备页。练习模式隔离传承读写。Windows 导出脚本生成客户端、PCK、引擎许可、试玩说明和 ZIP。新机器可从 [Godot 4.7.2 发布页](https://godotengine.org/download/archive/4.7.2-stable/) 获取相同版本，或直接用项目管理器打开 `godot/project.godot`。

## 关隘试战

主菜单选「关隘试战 · 视觉样板」，或运行 `.\scripts\godot.cmd --path godot -- --visual-slice`。新检出可先在 Godot 编辑器打开工程导入贴图。WASD 或方向键走位，E / 空格冲刺，R 爆发，剑气自动出手。试战从第 5 波开始并在这一波结算，支持重试。试战成绩不进入传承。

[本轮美术资源、接入情况与验证](../docs/godot/visual-slice/night-pass-art.md) · [第一轮样板记录](../docs/godot/visual-slice/README.md)

## 阶段一 · 镜头与空间灰盒

```powershell
.\scripts\godot.cmd --path godot --resolution 1600x900 -- --space-graybox=22
.\scripts\godot.cmd --headless --path godot --script res://tests/space_graybox_test.gd
.\scripts\godot.cmd --path godot --resolution 1600x900 --script res://tests/space_graybox_test.gd -- --capture
```

首条命令进入可操作的 W5 试战，参数可选 `20`、`22`、`25`，对应主角起始时占画面高度的比例。三档共用 30° 视觉俯角和 16:9 战场。脚下圆盘按原战斗接触半径投影，角色仍使用 WASD、方向键或左键移动。

第三条命令把三档截图写入 `godot/build/evidence/`。截图使用同一组测试站位，主角脚底在画面 36% / 75% 处，Boss 在右侧且占画面高度 40%。试玩沿用真实 W5 刷怪和结算。回放模式为同一测试脚本的 `-- --walk` 参数，每张录制帧推进两个 60 Hz 战斗步，配合 Godot Movie Maker 的 30 FPS 录制。

## 从玩法找到实现

| 维护内容 | 网页对照 | 原生入口 |
|---|---|---|
| 静态数值、神通、装备、路线 | `src/data` | `domain/catalog.gd` |
| 局外传承与存档兼容 | `systems/meta` | `domain/campaign_state.gd` |
| 商店、行囊、主辅印、强化与转印 | `systems/economy`、`systems/equipment` | `domain/inventory.gd` |
| 波后结算、突破、天命与最终整备 | `systems/run`、`systems/progression` | `domain/campaign.gd` |
| 属性、套装、词条与共鸣 | `systems/hero/stats.js` | `domain/hero_stats.gd` |
| 刷怪、敌方 AI、首领机制 | `systems/run/waves.js`、`systems/combat` | `combat/wave_plan.gd`、`combat/enemy_ai.gd` |
| 移动、拾取、伤害、英雄技能 | `systems/hero`、`systems/combat` | `combat/battle.gd`、`combat/hero_attacks.gd`、`combat/skill_forms.gd` |
| 命中附魔、条件流派与二破 | `systems/combat/hooks.js`、`build-effects.js` | `combat/elemental_hooks.gd`、`build_routes.gd`、`breaker.gd` |
| 场景、HUD、输入、装备对比、存档对话框 | `src/ui` | `main.tscn`、`interface/` |
| 战场、角色、粒子与音效 | `ui/canvas`、`ui/vfx`、`ui/audio` | `art/` |
| 阶段练习与数值模拟 | `src/debug/presets.js`、`scripts/simulate-balance.mjs` | `practice/`、`combat/simulate_campaign.gd` |

## 协作约定

- HTML 参照来自本地 `55ad6f0` 的模块化游戏。入口是 `index.html → src/main.js → bootBrowserGame`。根目录冻结 HTML、历史设计和当前玩法各自保留。修改本分支 Godot 游戏前先阅读仓库根的 AGENTS.md。
- 共享数据由 `node scripts/export-godot-data.mjs` 生成，阶段练习由 `node scripts/export-godot-practice.mjs` 调用网页的真实预设生成器生成。修改内容源后运行生成器并审阅差异。原生客户端离线运行，不依赖 Node 或浏览器。
- Campaign 持有跨波资源和选择，Battle 持有本波敌人、位置、生命、冷却和掉落。界面通过 `actions()/act()` 交易。波内用 `take_live_rewards()/collect_live()` 交接增量，结算用 `report()/collect_battle()` 领取尾差。两侧在交接处同步随机流，奖励只发一次。
- 碰撞与技能规则在物理步推进。渲染只读取战场快照；新增效果不要在绘制函数里发奖、攻击或消耗玩法随机数。高密度压测使用 145 敌同屏。
- 正式存档使用 `user://border_guard_meta_v1.json`；测试设 `save_path=""` 或使用独立目录。导入外部存档须经界面确认。阶段练习结果和自动化测试结果都不计入玩家传承。
- 正式内容与调试脚本分目录。发布前用真实客户端验证一次输入，更新迁移验收记录，按阶段提交。Windows 二进制与本机日志位于忽略目录，代码和文本证据进入 Git。

## 复现验证

```powershell
node scripts/verify-godot-parity.mjs
.\scripts\godot.cmd --headless --path godot --script res://tests/campaign_test.gd
.\scripts\godot.cmd --headless --path godot --script res://combat/test_battle.gd
.\scripts\godot.cmd --headless --path godot --script res://tests/skill_forms_test.gd
.\scripts\godot.cmd --headless --path godot --script res://tests/build_routes_test.gd
.\scripts\godot.cmd --headless --path godot --script res://tests/client.gd
.\scripts\godot.cmd --headless --path godot --script res://tests/smoke.gd
.\scripts\godot.cmd --path godot --resolution 1440x900 --script res://tests/smoke.gd -- --capture
.\scripts\godot.cmd --path godot --resolution 1440x900 --script res://tests/density.gd
.\scripts\godot.cmd --headless --path godot --script res://combat/simulate_campaign.gd -- 1337 firewave
pwsh -NoProfile -File scripts/test-godot-client.ps1
```

截图输出至 `godot/build/evidence/`。自然战役模拟使用正常购物、奖励选择与走位，输出每波耗时、击杀、属性和失败原因。领域回归测试可以直接推进里程碑以隔离规则。两类结果在[迁移验收记录](../docs/godot/migration.md)中分别列出。
