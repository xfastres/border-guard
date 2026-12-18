# 失落灵关 · 源码审查版

本目录是新战役源码，**不含仅供私下验机的项目图集、骨骼与音频**。没有持有者提供的配套 ZIP 无法启动，不要将此检出当公开试玩。已获授权的人按下列命令把私有原件装到**新检出**，不给 Git 添加这些资源，也不会自动联网。私有 ZIP 放在项目目录外。

```sh
cd lingguan
python3 tools/install_runtime.py /path/to/Lingguan-owner-runtime.zip
# Windows 若无 python3，可用 py -3 tools/install_runtime.py <ZIP 路径>
# 不传 ZIP 时，只检查是否已齐全，不改文件。
```

校验通过后再导入 Godot 4.7.2 **.NET**，不要提前用编辑器打开资源未齐的目录。


俯视角动作肉鸽。正式入口是 `FrostRoad.tscn`，它继承旧 `Main.tscn`，再用开关进入剑修战役，不是独立的新场景生命周期。战役目前接有三地三十战、局内构筑和跨局传承。本目录是开发源码，编译和脚本回放不代表画面、手感或发行验收通过。和产品宪章的差距见 [STATUS.md](../docs/STATUS.md)。仓库根的《边境守卫》历史工程已归档到 [`archive/border-guard/`](../archive/border-guard/README.md)。

## 起局

用 **Godot 4.7.2 .NET** 导入本目录的 `project.godot`，安装 **.NET 8 SDK**，按 F5 运行主场景。编辑器及 SDK 缺失或版本不符时不要用普通 Godot 灰色运行按钮代替。导出版须解压整个目录，保留程序、游戏数据和 .NET 运行文件；Windows 启动 `Lingguan.exe`，Linux 启动 `Lingguan.x86_64`。

- WASD 移动。J／左键四连，K／右键重击，Space 闪步，E 万剑。T 切换自动连击，F3 切换伤害数字。
- 路口用 F 或 Enter 接敌。首战后按 1／2／3 或点击拿第一枚玉佩；普通战后 F 看剑诀，Enter 免费歇脚赶路。十战关底领奖后亲自走出关口。见 [剑路、剑诀与余烬](BUILD-ROUTES.md)。
- Esc 暂停、查看已学剑诀及设置。F11 切换全屏。正常退出会保留上一驿印的构筑与进度，本战从安全点重来；R 需要确认才放弃当前旅程。不要为了更新删掉用户存档目录。

## 雪关十战切片

正式入口不换场景。在现有运行命令的 `--` 后加入 `--snow-campaign`，从雪桥哨一路到霜关内门；过关或败北结算，Enter 重开。未传标志仍是三地三十战，不覆盖原战役：旧驿印、余烬与雪关分开。雪关使用 `lingguan-snow-road-1.sav` 和 `lingguan-snow-lineage-v1.txt`，退出后从最近一次已提交的驿印续玩，不保留进行中敌人的血量。

雪关按键不变：J／左键四连，K／右键重击，Space 闪步，E 飞剑；绝技由当局剑谱在相应动作命中时触发，不是另一个热键。第五战后可买诀或歇脚，第六战到砚池上／下两印按 F 择路，第八战后可免费升一诀或休息。十战切片不是三地发行版。

## 构建与验证

在本目录用 Python 3 调同版 Godot .NET。手动设置 `GODOT_MONO` 或 `DOTNET_ROOT` 时要指向各自可执行文件、安装目录；普通 Godot 不支持。

```sh
dotnet build Lingguan.csproj
python3 verify-campaign.py check --out ../campaign-check
```

首次还原使用 NuGet 或编辑器内的配套离线源。验证命令隔离本机存档；它跑旧短战回归、30 战状态和存档检查、三个流派与低特效的正式开局。30 战状态检查会以夹具跳过部分战斗，不是通关录像。带可用图形输出的机器才运行：

```sh
python3 verify-campaign.py film --school storm --compare --out ../campaign-film
```

实机录制与实时帧时间是两项证据；容器的 60 FPS 不能证明设备上不卡顿。固定步长、裁切和低特效都不允许改变战斗判定。若需改中文文案，按 [字体许可](art/Frost/OFL.txt) 使用 `python3 tools/ui_font.py` 验字，不能依赖测试机装了中文字体。


此精简树的验机范围仅为 FrostRoad 战役和 `--road-check`，未启用的旧十六帧和八向动作样板已归档，不支持 `--sword-tape`。如果与旧版并列保存，可把本项目放到任意新目录；不得覆盖旧 `lingguan`、存档或发行包。
