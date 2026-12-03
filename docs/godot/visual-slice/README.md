# 残关夜守

从 `c45598e` 的 Godot 2.5D 桌面工程切出。主菜单选择「关隘试战 · 视觉样板」进入第 5 波，胜败后都可重试。也能以 `-- --visual-slice` 参数直接启动。

| 操作 | 按键 |
|---|---|
| 走位 | WASD、方向键或左键指路 |
| 冲刺 | E 或空格 |
| 爆发 | R |
| 暂停、全屏 | Esc、F11 |
| 剑气 | 自动释放，技能按钮可查看说明 |

## 本次实现

- 月下关隘场景含石台、台阶、残墙、旗帜、灯火、青灰远山和流雾，战场边缘使用低对比度角标。
- 剑修共四个姿势，待机、跑动、挥剑和冲刺。青白弧光来自运行中的剑气投射物。
- 妖兵、妖狼和镇关妖将共用原生战斗 AI。第 5 波的远程、爆弹与重型敌人复用妖兵剪影，以色调和体型区分。
- 红色扇形由妖将近身预警产生，预警和实际命中使用同一个扇形参数。扇形沿用原攻击的伤害、蓄力时间和覆盖面积。仅试战的这项预警改变形状。
- 沿用打击飘字、火花和受击反馈，首领受到较重伤害时暂停模拟约 40 毫秒。暂停菜单可切换精简特效。
- HUD 显示波次、用时、击退数、头像、当前气血与护盾、首领血条，以及剑气、冲刺、爆发。

试战使用现有第 7 波标准风系配装和固定种子 2026，实际加载第 5 波刷怪表。试战没有传承读写。原生战役入口仍使用原来的 30 波配置，装备、神通与奖励仍走原生代码。

## 新增资源

| 文件 | 内容与来源 |
|---|---|
| `godot/assets/visual_slice/moonpass.png` | 1536 × 1024 原创 AI 关隘底图，含山峰、云雾、灯火和破碎城墙 |
| `godot/assets/visual_slice/actors.png` | 1536 × 1024 原创 AI 透明图集，含剑修四姿势、妖兵、妖狼、妖将常态与蓄力 |
| `godot/assets/visual_slice/skills.svg` | 手制剑气、冲刺和爆发图标 |
| `godot/art/visual_slice_art.gd` | 脚底锚点、蓝白剑气、雾气与火光、扇形预警和命中停顿 |
| `godot/interface/visual_slice_hud.gd` | 实战 HUD，使用实际战斗数据、冷却和原生操作回调 |

## 运行与截图

[下载 Windows x64 试玩包](https://github.com/xfastres/border-guard/actions/runs/47013627857/artifacts/15674128750)。整包解压后双击 `Play-Visual-Slice.cmd`，或打开 `BorderGuard.exe` 从主菜单进入试战。

- [挥剑与群敌围攻 · 1440 × 900](w5-sword-strike.png)
- [镇关妖将扇形蓄力 · 1440 × 900](w5-general-sweep.png)

在仓库根目录打开 `godot/project.godot`，导入后运行主场景。以下命令沿用仓库 Godot 启动脚本。

```powershell
.\scripts\godot.cmd --headless --path godot --import
.\scripts\godot.cmd --headless --path godot --script res://tests/visual_slice_test.gd
.\scripts\godot.cmd --path godot --resolution 1440x900 --script res://tests/visual_slice_test.gd -- --capture
```

抓帧来自实时游戏视口，输出到 `godot/build/evidence/`。截图包含挥剑与群敌、妖将扇形蓄力两个时刻。

## 验证记录

Godot 4.7.2 通过原生 30 波流程、战斗、神通、路线、贴图导入、客户端启动与第 5 波样板检查。第 5 波验证了正常刷怪、剑气施放、冲刺、爆发、扇形边界及练习存档隔离。两张图片来自同一版游戏视口。Windows x64 已导出，检查了可执行文件、PCK、启动脚本和许可文件。Linux 图形抓帧进程退出时报告两个对象释放警告。Windows 本机交互和最新参考图的逐项对照待验证。[运行记录](https://github.com/xfastres/border-guard/actions/runs/47013627857)

## 待试玩验证

首轮采用单姿势切换和程序过渡，尚未做连续逐帧走跑或专属受击动作。远景与旗帜为绘制层，雾气和灯光有动态。待试玩确认混战时剑修脚点、妖狼跳扑和红色扇形是否仍然容易看清，再完善挥剑命中帧与妖将蓄力到落刀的动作衔接。
