# 失落灵关 · 血月天关 W1–W5

解压完整发行包，保留程序、PCK 和 data 文件夹在一起。Windows 启动 Lingguan.exe，Linux 启动 Lingguan.x86_64。中文显示依赖系统中文字体。

**先按 1 建引雷塔，Enter 开战。** 在阵楼附近挥剑，拦截冲向下方青色关印的赤甲兵。躲开红色预警，剑修或关印归零即失败。

- WASD 移动，指针瞄准，左键/J 可按住连攻，T 切换自动普攻，右键/K 重击，空格闪避，E 万剑。
- 布阵时点击阵位或按 Tab 切换，1/2/3 建造，原位同键进化。引雷塔响应重击，照影台复制范围斩，熔火炉点燃并累计爆破。进入约 6.5 米范围才联动。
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

Main.tscn 可移动角色和阵位，选中根节点调整速度、经济、联动半径、首领生命及 Waves 顺序。双击 Scenes/Pass.tscn 调整场景、光源与 Camera，选择 Camera 的预览查看构图。Scenes/Hud.tscn 在 2D 视图编辑，可临时显示 Options、Draft、Fight。Data/Light、Heavy 调整时序与命中效果，Data/W1–W5 调整敌群。F5 试玩。--verify 通过独立临时存档在固定步长下驱动战斗，跳过音画。图形参数 -- --showcase 会运行独立 W5 短镜头，保存 user://lightning.png 和 user://battle.png 后退出。

## 血月天关美术版

打开 Scenes/Pass.tscn 可分别选中关楼、天桥、石阶、旗帜、火盆和栏杆，选中 Camera 打开预览。Court 的材质参数 Rain 调整湿度，旗帜的 Silk 材质参数 Wind 控制风动。火盆的 Warmth 控制亮度和闪烁，复制整个火盆节点即可保留光照联动。Scenes/Actor.tscn 根节点的 Fire Bounce 调整角色受火光影响的强度。

旧版要塞和道具保留在工程中，主战场改用 art/Citadel 下的原生网格。地砖、技能图标和沿用的角色、妖魔、远景、阵楼为本项目生成的图像。角色采用关键姿态和程序化动作。音效由程序合成。商业发行前需复核素材权利及平台要求。引擎 https://godotengine.org/license/
