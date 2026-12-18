# 失落灵关 · 刀风与关鼓

运行时用 `TopDown/Score.gd`。43 个单声道 24 kHz、PCM16 素材和各自的 `.wav.import` 要一起保留（`compress/mode=0`）。导出依赖由 `preload` 声明；本目录有 `.gdignore`，不进游戏包，不需要安装 Python 来玩。

- `edge/draw` 只起风、布、蓄力；`whiff` 仅回风。确实命中后，`hit/metal` 分别触发轻斩或重击/第三斩的主体。由当刻 `hit.tag` 分辨犬、甲、鬼将、灯，叠加皮肉、铁片或符音；重击再加落地碎屑。一击多目标只选一个主要接触面，鬼将优先。`ward/bolt/ash` 跟随当刻状态。
- `threat` 起手和 `slam` 释放依扇扫、冲锋、环震、跃击成对；`wound` 只在真的掉血时单独响。危险提示不排队。起手时仅压低背景及辅助纹理，不压制命中主体。
- 风声 14 秒，弓弦、疏拨和低鼓 24 秒，错开循环。常用刀风、接触、伤声有 2–4 个变体，相邻不重复；音高用独立随机源。14 声部上限，优先留预警、释放与受伤；敌人拥挤时同类杂音限流。
- `Game.advance` 传 `world` 作为 `play_block` 第四个参数；暂停、菜单仍用简短调用。每 60 Hz 一块双声道 400 帧，实机播放器与录制同源。

## 来源和再制

曲子、鼓、风、金属共振、低频和大部分冲击声由本项目离线合成。五段衣料/金属细节用 [Kenney RPG Audio](https://kenney.nl/assets/rpg-audio)（[CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/)），经切片、调速、滤波后叠入部分音效。原始 OGG 来自[固定镜像](https://github.com/GeorgeQLe/assets-sfx-combat/tree/9662dc1bed3b06ae753045915f9accfac044c7ce/assets/kenney/rpg-audio/Audio)，见 `KenneyRPG/index.json` 的逐项路径、提交、Git blob 和 SHA-256。CC0 指上述输入，并非给整个项目另定许可。运行时逐项用途、输入和校验值见 `TopDown/assets/audio-manifest.json`。

在 `lingguan/` 内运行，输出目录必须是一个空白临时路径，不要覆盖工作树：

```sh
python3 TopDown/authoring/sound/ForgePass.py /tmp/lingguan-audio-check/audio
diff -u TopDown/assets/audio-manifest.json /tmp/lingguan-audio-check/audio-manifest.json
godot --headless --path . --import
godot --headless --path . --script res://TopDown/tests/score_mix.gd
```

已比对环境：Python 3.12.16、NumPy 2.3.5、SciPy 1.17.0、FFmpeg 7.1.6、Godot 4.7.2。跨解码器版本可能有末位差异；游戏只加载已烘焙素材。
