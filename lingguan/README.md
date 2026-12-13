# 失落灵关 · 霜关残照 W1–W5

解压完整发行包，保留程序、PCK 和 data 文件夹在一起。Windows 启动 Lingguan.exe，Linux 启动 Lingguan.x86_64。内附中文宋体子集及授权。

**先按 1 建引雷塔，Enter 开战。** 在阵楼附近挥剑，拦截冲向下方玉碑关印的赤甲兵。躲开红色预警，剑修或关印归零即失败。

- WASD 移动，指针瞄准，左键/J 可按住连攻，T 切换自动普攻，右键/K 重击，空格闪避，E 万剑。
- 布阵时点击石基选中（升起金旗）或按 Tab 切换，1/2/3 建造，原位同键进化。引雷塔响应重击，照影台复制范围斩，熔火炉点燃并累计爆破。进入约 6.5 米范围才联动。
- 波间按 1/2/3 选秘法。守过首波后在结算界面选一座阵楼留阵，下一局首次建造前按 B 切换。通关点亮一盏永久关灯，最多三盏。只保存设置、蓝图和关城进度，未完成局不存档。存档为 user://pass.cfg。
- Esc 暂停和设置，F11 或 Alt+Enter 切换窗口与上次全屏模式。测试窗口模式时关闭编辑器内嵌运行。

## 编辑与构建

使用 Godot 4.7.2 **.NET**、.NET 8 SDK 及同版本 Mono 导出模板。在本目录执行以下命令，godot 指 .NET 版可执行文件。首次还原需要 NuGet 或编辑器附带的 nupkgs。导出前创建目标文件夹。

```sh
dotnet build Lingguan.csproj
godot --headless --import
godot --editor Main.tscn
godot --headless -- --verify
godot --headless --export-release "Windows Desktop" ../release/Lingguan-win/Lingguan.exe
godot --headless --export-release Linux ../release/Lingguan-linux/Lingguan.x86_64
```

在 Main.tscn 中打开 Pass 相机预览查看完整构图。角色和六个石基可在 3D 视图移动，根节点暴露战斗参数与 Waves 顺序。Scenes/Hud.tscn 在 2D 视图编辑，临时显示 Options、Draft 或 Fight 查看其他状态。Data/Light、Heavy 调整攻击时序，Data/W1–W5 调整敌群。

## 霜关美术版

- Scenes/Pass.tscn 将 art/Frost/Pass.png 投影到 Court 和 Gatehouse 两个面，配合风雪和灯光变化。固定机位以 25° 俯角设计。关楼、山脊与树枝合绘在画中，不能逐栋移动。大幅改镜头时需重新校准 InkWash 的投影。材质的 Lightness、Gust 控制明度和风动。
- Scenes/Actor.tscn 和 Socket.tscn 共用 Figure 材质与 Footing 脚本。换动作图集时一并调整 Code/Combat.cs 中的裁切、偏移及 Code/Footing.cs 中的鞋底锚点。Omen 使用与判定相同的半径和方向。
- F5 试玩。--verify 使用临时存档跳过音画。图形运行参数 `--resolution 1920x1080 --fixed-fps 60 -- --gallery` 会在 user:// 写入布阵、交战、首领、选牌等 PNG，固定随机种子并跳转到指定波次，在两次绘制之间批量推进 60 Hz 战斗。它会覆盖同名截图，不会读写正常存档。
- 生成图及字体来源见 art/Frost/Provenance.txt。字体子集只覆盖当前文案，增加文字后需要扩充字符集。引擎授权 https://godotengine.org/license/
