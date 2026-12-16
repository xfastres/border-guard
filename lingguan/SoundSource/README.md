# 霜关 / 近身声部

本层为此项目新写。没有采样包、网络素材、第三方录音或旧分支声音。
生成脚本见 `SoundSource/forge.py`。在安装 NumPy / SciPy 的独立工作目录运行：

    python3 SoundSource/forge.py ../new-audio

脚本拒绝覆盖已有目录。默认 24000 Hz / 单声道 / 16 位。正式原件在
`art/InkSound/assets`，以其 manifest 的文件 SHA-256 为准。不同 SciPy 实现
中的浮点误差可能改变末位，不自动替换游戏原件。每个 WAV 的 Godot 导入
`compress/mode=0`，仅环境 `court` 开启正向循环。`SoundSource` 不参与导出。

- 正式关卡按实际动画 `draw` 出声，四段分别为 `cross/rise/fold/drop`，命中干声为
  `hide/turn/thrum/finish`，单独重击是 `press/heavy`。回切 `fold` 从细高的边线往腰侧
  收成偏低、短的布响，`thrum` 是无长高频尾的贴身撞击，只有实击才有。两项附加在原 19 个
  乐句末端以维持原伪随机种子；四个脚步声是独立的 `Tread` 声部。
- 旧三段测试场保留 `cross/rise/drop` 与 `hide/turn/finish`，不加载也不触发这两个新增声部。
- 正式关卡由 `StrikeMixer.cs` 在载入时预混五种命中 × 三种材质，挥空与命中各保留
  一个近战声部。一次出手打中多名目标也只发一次命中声。鬼将版本把 `scale` 的 27 ms
  甲响和短促的阻尼余音混在同一条声音里，杂兵及空挥不叠甲。三击回切普通命中 87 ms，
  甲响版保留至 170 ms。玉佩借用滤过的 `turn`，受伤改用 `StrikeVoices.cs` 的布响与呼气。
  这些处理不改原件，预警、技能和脚步保持独立声部。
- `dodge/rain` 是主动技能，`hurt` 只在扣血时响。`veil` 表示主动免伤。
- `arc/disc` 是鬼将两种预备，`sweep/slam` 为释放，`claw` 是近身小怪动作。
  同步多敌只对辅助音做最短间隔，绝不拿这个限流决定命中。
- `court` 是连续院风和远鼓声床，尚非完整配乐。

Melavonmen 按路径与 SHA 复核音频清单。其通用清单为单对象文件要求
`sprites=1`，WAV 会得到“不认识栅格格式”的提示。另用独立 PCM 验证和 Godot
资源读取核采样数、格式及环境循环。C# 的实际出声、混音、电平与画面同步须由
同版游戏录屏和设备试听确认，不能用源码或音色试听代替。
