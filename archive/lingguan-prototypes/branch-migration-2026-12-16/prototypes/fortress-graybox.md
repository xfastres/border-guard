# Stage 2 · 边境要塞灰盒验收

Stage 2 从 R3 的 `d3c95ab78502f66b2583ddf737b275beb0c78c90` 开始。预览使用 30°、65 档的 R3 投影和 W5 练习战，主角与 Boss 继续按原脚底深度计算尺寸和排序。原灰盒可以用 `--space-graybox=22 --space-framing=65` 启动。

```powershell
.\scripts\godot.cmd --path godot --resolution 1600x900 -- --fortress-graybox
```

## 场景结构与修改文件

| 地带 | 场景文件 | 运行时结构 |
| --- | --- | --- |
| 左侧中景 | `godot/art/fortress/paifang.tscn`、`hall.tscn` | 三开间牌坊由四根柱子、横梁、分层屋檐与石台基组成。配殿在左后方，屋檐与牌坊交叠。 |
| 中央中景 | `court_approach.tscn`、`ramparts.tscn` | 10 级石阶与两侧阶梯形挡石抬升至门楼平台。西侧堡体、门楼翼墙、东侧折墙和退后的外墙构成几段不同朝向的防线。 |
| 远景和右缘 | `lookout.tscn`、`mountain_skyline.tscn`、`east_cliff_grove.tscn` | 三组远处建筑沿不同距离布置。起伏山脊在后，多面岩崖和高低不同的几何松树收住右缘。 |
| 几何与装配 | `fortress.tscn`、四个 `.obj` 及其导入配置 | 父场景引用可单独放置的构件。翘檐、山脊、崖体和树冠为可复用网格。 |
| 运行入口 | `fortress_graybox.gd`、`projected_scenery.gd`、`godot/art/arena.gd`、`godot/interface/game.gd` | 静态网格按 R3 投影绘入现有 2D 战场，再绘制战斗人物。进场时预计算投影和重叠面的深度顺序。原有重试能回到 Stage 2。 |
| 验证 | `godot/tests/fortress_graybox_test.gd`、对应 Godot UID | 检查阶梯、占地、取景、走位对照和实机取证。 |

建筑网格的水平占地位于 960×600 战斗平面之外。编辑器场景的物理碰撞体数量为 0。前景沿用 R3 的整片灰盒地面与透视，地面延伸至画外。

## 画面对照

| 参考构图要素 | Stage 2 的实际取舍 |
| --- | --- |
| 左侧大牌坊和建筑入口 | 左偏后放三开间入口，保留正面开口和右侧立面。基座收在广场边缘，前景有更长的完整走位距离。 |
| 台阶向远处延伸 | 将中央台阶做成一条明确的上行轴线，顶端接门楼与两翼城墙。 |
| 墙体、远处楼阁和山形错落 | 用折墙形成墙角和前后层次。主楼阁靠右后，辅助楼阁和侧殿从墙背露出不同高度。 |
| 右侧山崖和树林 | 山崖在画面右后方立起，树群把崖脚和广场边缘接起来。右侧围合收在战斗平面外。 |

本表依据本轮给出的参考图布局描述。原始图片的完整像素未能读取，逐图核对留待画面验收。当前画面使用灰盒色块和几何轮廓。最右侧远景体块的露出范围，以及左侧入口在实战中是否有足够的视觉分量，待制作人试玩确认。

## Godot 实机证据

| 文件 | 内容 |
| --- | --- |
| [A · 整体战场](fortress-evidence/BG-Stage2-A-Battlefield.png) | 1600×900。用 R3 的对照站位拍摄。 |
| [B · 建筑空间](fortress-evidence/BG-Stage2-B-Architecture.png) | 实机视口裁切，聚焦牌坊、台阶和墙体转角。 |
| [C · 远景层次](fortress-evidence/BG-Stage2-C-Distance.png) | 实机视口裁切，聚焦楼阁、山脊、崖体和树群。 |
| [D · 玩家活动](fortress-evidence/BG-Stage2-D-Player-Movement.png) | 1600×900。W5 连续输入期间抓帧，保留游戏 HUD。 |
| [W5 连续移动录屏](fortress-evidence/BG-Stage2-Playthrough.mp4) | Godot Movie Maker 录制，1600×900、30 FPS、9.07 秒，重放普通方向输入。 |

## 验证结果

- R3 实机回归重测 57、65、70 三档取景。65 档实测主角 200 px、Boss 376 px，Stage 2 对照图测得同样高度。两张对照图从第 350 像素行至底边完全一致。
- 同种子和同键位的 W5 走位回放持续 9 秒，主角累计移动约 1703 世界单位，6 段输入都有位移。R3 与 Stage 2 的位置、血量、护盾、击杀和敌人状态一致。
- Stage 2 的实机首领交错验证中，主角位于 Boss 后方的 26 帧均能看到遮挡提示，另有 48 帧判定主角在前方。
- 原生 R3、要塞测试、W5 样板、战役、战斗、神通、构筑路线、客户端输入和烟测均通过。战斗回归为 99 项断言。

## 复现取证

```powershell
.\scripts\godot.cmd --path godot --resolution 1600x900 --script res://tests/fortress_graybox_test.gd -- --capture
.\scripts\godot.cmd --path godot --resolution 1600x900 --script res://tests/fortress_graybox_test.gd -- --occlude
.\scripts\godot.cmd --path godot --resolution 1600x900 --script res://tests/space_graybox_test.gd -- --capture
```

截图写入 `godot/build/evidence/fortress/`。录像使用同一测试入口的 `--record`，以 Movie Maker 的 30 FPS 输出，每帧推进两个 60 Hz 战斗步。
