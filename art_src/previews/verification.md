# Vertical Slice 首版样图验收

五张生产卡包含七个 Godot 部件，由六张运行 PNG 承载。相机卡和七张母版均由 OpenAI 内置的 `image_gen.imagegen` 分别生成。工具返回值没有披露后端模型名、修订号或种子。调用时附带的参考图及其 SHA-256 记录在 [资产清单](../../ASSET_MANIFEST.json) 和 [相机卡配方](../style_bible/camera.recipe.json)。

| 部件 | 运行 PNG | 尺寸 | 透明帧锚点 |
|---|---|---|---|
| 斗笠剑修 | `actors/hero/chr_hero_sheet_albedo.png` | 1024×328 | (80, 136) |
| 疾风魔狼 | `actors/enemies/chr_wolf_sheet_albedo.png` | 528×396 | (64, 108) |
| 熔岩巨魔 | `actors/bosses/chr_boss1_sheet_albedo.png` | 1560×780 | (128, 216) |
| 天雷电弧、命中火花 | `vfx/atlas_thunder.png` | 384×172 | (16, 32) → (240, 32)，(48, 72) |
| 石台地板 | `environment/env_floor.png` | 1920×1200 | — |
| 远景天幕 | `environment/env_far.png` | 1440×900 | — |

运行 PNG 路径以 `godot/assets/` 为起点。两张环境图为不透明 RGB，其余为直通 alpha RGBA。逐像素核对了 10 个帧区域、2 px gutter、PNG 尺寸、空白 alpha、支撑点和雷光触点，并在黑、白和石台色底上目检轮廓。每个角色的状态剪辑复用同一张净化基础姿势，各有独立源文件和图集区。命中火花在其原有效果寿命内保持单帧。

## Godot 4.7.2 验证

- 六张 PNG 均以 Lossless 导入。透明图启用了 `fix_alpha_border`，直通 alpha，无 mipmaps。
- `art_pipeline_test.gd` 在 headless 和 GL Compatibility 窗口各通过 141 项检查。`--legacy-art` headless 路径通过 98 项。种子 1337、2026、9527 在 W5 分别逐步匹配 1,106、1,199、1,133 步，三组均比较到胜利结算。
- 原有七项测试通过。战斗断言 99 项，流派断言 8 项，另有战役、技能形态、原生控件、Smoke 和练习预设。Node 包装器在当前环境直接启动 Godot 时返回 EPERM，使用同一 JS 生成逻辑写出参考数据，再由 `scripts/godot.cmd` 运行 `preset_parity.gd`，通过 168 个预设、3,949 项检查。
- Godot 启动时报告 Windows 根证书存储读取错误。资源导入和资源校验通过。
- 两张图均来自 RTX 4070 Laptop GPU 上的 1440×900 主场景视口，种子 2026。使用 W1 天雷标准练习逐波推进。[W1 16.62 秒](slice_w1_preview.png) 为剑修与天雷，[W5 3.67 秒](slice_w5_boss_preview.png) 包含两只魔狼、熔岩巨魔、天雷和预警。

## 145 敌压力对照

Godot 4.7.2 GL Compatibility，RTX 4070 Laptop GPU，驱动 591.86。每档运行 `density.gd` 三对，交替先后顺序，预热 60 步后取 300 步。下表为整帧间隔，单位 ms。完整进程日志保存在本工作区 `.planning/vertical-slice/logs/`。

| 窗口 | 旧画法 P95（三轮） | 样图 P95（三轮） |
|---|---|---|
| 1440×900 | 16.091 / 15.984 / 14.941 | 16.904 / 16.894 / 17.516 |
| 默认 1152×720 | 15.030 / 15.821 / 15.286 | 17.194 / 18.932 / 16.324 |

两档样图 P95 均超出旧画法三轮的波动区间，V1.1 性能门槛待通过。独立渲染 CPU/GPU、Draw Calls、显存采集及发布目标机型验证未运行。授权状态为 `pending`。
