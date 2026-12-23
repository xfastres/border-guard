# 失落灵关 · 一局

独立的 3～5 分钟 Arena 实验。选择一把剑，在妖潮中走位、领悟和夺取基石。战斗时间到 2 分 30 秒，镇关墨王入场。本目录可独立构建和试玩，不依赖战役私有资源包。

## 开始

用 **Godot 4.7.2 .NET** 和 **.NET 8 SDK** 打开这个目录的 `project.godot`，构建后按 F5。主场景是 `scenes/world/Arena.tscn`，已包含这轮试玩所需的贴图。无需运行 `art_src/build_art.py`，它依赖未恢复的原画，还会覆盖当前地面。

| 操作 | 按键 |
|---|---|
| 选剑、领悟 | 鼠标点击或数字 1～5 |
| 移动、瞄准 | WASD 或方向键、鼠标 |
| 连斩、应对 | 按住左键或 J，右键或 K |
| 闪避、剑技、爆发 | 空格、E、剑意满后 Q |
| 自动出剑、暂停 | Tab、Esc |
| 再来一局、换剑、剑悟录 | 暂停或结算后 R、C、G；局中 R/C/X 需二次确认 |

选牌或基石界面也可按 Esc 暂停，返回后保留原选项。基石可以放弃，改为普通三选一，不会强制接受另一项代价。

先从断岳或回锋起步。每次结算解锁一把新剑，直到集齐五把。通关当前最高难度后解锁下一关，择剑页用左右键选关。普通游戏记录保存在 `user://arena_record.json`，下方自动测试使用临时记录。

## 验证与回放

在本目录运行，以下 `godot` 指 .NET 版可执行文件。

```sh
dotnet build LingguanArena.csproj
godot --headless --import
godot --headless -- --arena-smoke
godot --headless -- --arena-balance --tier=0 --pilots=AMS --reps=3
godot --headless -- --arena-balance --tier=5 --pilots=M --reps=3
# 同种子构筑对照：不选卡 / 随机 / 本命 / 联动
# picks=none|random|style|synergy；fresh=1 表示每局使用真正的新存档
# 示例：
godot --headless -- --arena-balance --tier=0 --pilots=M --reps=5 --picks=none
godot --headless -- --arena-balance --tier=0 --pilots=M --reps=5 --picks=synergy --fresh=1
godot -- --arena-film --tier=0 --pilot=M --style=0 --rep=0 --from=150
```

每个 `RUN` 记录对应一局。将它的 `tier`、`pilot`、`style`、`rep` 带入最后一条命令即可回看。剑式编号 0～4 依次为回锋、鸣雷、燃灯、玄冰、断岳。`--from` 是要跳到的战斗秒数，快进时保留真实血量，已经战败则停在结算。需要导出时，在 `--` 前加 `--write-movie boss.avi --fixed-fps 24 --quit-after 240`，可录制 10 秒。

[第二轮改动与实测](notes/arena-round2.md) · [中断恢复范围](RECOVERY.md) · [第一轮方案原文](notes/2026-12-23-arena-first-round.md)
