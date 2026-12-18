# 旧分支迁移索引（2026-12-16）

正式项目是 `lingguan/` 的 Godot C# 版本。本目录仅保存已在远程公开的原创开发参考；源码副本以 `.txt` 结尾，不参与项目构建。不是对旧分支的合并，不会切换项目入口或发布未验收构建。

- **当时约定**：整理当日现行开发在 `dev`，`main` 不因本次整理而改动。现在 `main` 已与 `dev` 同步。
- **2D 俯视样板**：保留战役结构、关间进出、敌群间距、预警和音频设计参考。GDScript 是参考，不替换 C#。
- **C# 旧霜关**：保留窗口失焦、战斗契约、节奏与 HUD 参考，移植时按当前输入与判定重写，不整合旧塔防入口。
- **更早的 Web、Hex 与旧 Godot 项目**：保留独立可用的原型、投影算法、编译导出参考和关键设计记录，不进入正式场景。五条老 Godot 分支是一条递进链，应从最后一条取同路径的最新实现。
- **不迁入**：第三方拆包素材、编译产物、展示视频、私有验收包及未授权资产。下面的源提交记录便于在整理前定位；仅凭 SHA 不等于做过可验证的完整备份。

## 已保存的原文件

| 保存路径 | 来源 | Git blob SHA |
| --- | --- | --- |
| [prototypes/web-polish-report.md](prototypes/web-polish-report.md) | `codex/claude-gameplay-art-layout` / `docs/v030-polish-report.md` | `cb66ead0a93606d8cbab9590188f70127ba4d9be` |
| [prototypes/hex-world-visual-notes.md](prototypes/hex-world-visual-notes.md) | `redesign/hex-world-foundation` / `docs/redesign/hex-world-v0.2-visual-notes.md` | `1b585c4049d03567bdd63ff5a3cc19bc9332740d` |
| [prototypes/godot-csharp-visual-overhaul.md](prototypes/godot-csharp-visual-overhaul.md) | `feat/godot-csharp-visual-overhaul` / `docs/godot/csharp-visual-overhaul.md` | `e0dbb88f6215d1fc9fcc3f9cd8cb21e8ff17edd9` |
| [prototypes/fortress-graybox.md](prototypes/fortress-graybox.md) | `feat/godot-csharp-visual-overhaul` / `docs/godot/fortress-graybox.md` | `95569add66ee15a7a8cf7435f8e2fa0ea3be2f5b` |
| [prototypes/night-pass-art.md](prototypes/night-pass-art.md) | `feat/godot-csharp-visual-overhaul` / `docs/godot/visual-slice/night-pass-art.md` | `da90aa07712c0406a5ed613529db4842feb907c8` |
| [frost-polish/Contracts.cs.txt](frost-polish/Contracts.cs.txt) | `review/lingguan-frost-polish` / `lingguan/Checks/Contracts.cs` | `67d225b8b4f46810164c572d55f40461e7a78ec8` |
| [frost-polish/Pacing.cs.txt](frost-polish/Pacing.cs.txt) | `review/lingguan-frost-polish` / `lingguan/Checks/Pacing.cs` | `c7d1ee31dc239e8faa91d7cb605f94ba43c82a57` |
| [frost-polish/Round1.md](frost-polish/Round1.md) | `review/lingguan-frost-polish` / `lingguan/Review/Round1.md` | `c3ce0b6903743db58e31368af41b68ae0830589b` |
| [topdown/chapters.gd.txt](topdown/chapters.gd.txt) | `review/lingguan-topdown` / `lingguan/TopDown/tests/chapters.gd` | `df2758020c2421c1c0084bf752050f9456e8b133` |
| [topdown/telegraph.gd.txt](topdown/telegraph.gd.txt) | `review/lingguan-topdown` / `lingguan/TopDown/tests/telegraph.gd` | `d1cbb86800566dcb281cdd4298627ae9dda4ba6a` |
| [topdown/formation.gd.txt](topdown/formation.gd.txt) | `review/lingguan-topdown` / `lingguan/TopDown/tests/formation.gd` | `907e4d8b9d659d7fa10f7c975a341189f9061fb3` |
| [topdown/route_timing.gd.txt](topdown/route_timing.gd.txt) | `review/lingguan-topdown` / `lingguan/TopDown/tests/route_timing.gd` | `25b0927b1903c94366cfbdfb3949feaa71f199b8` |
| [topdown/audio-provenance.md](topdown/audio-provenance.md) | `review/lingguan-topdown` / `lingguan/TopDown/authoring/sound/README.md` | `3c8d8b1aa6676bdf5edfa065233146758a6c1cd0` |
| [prototypes/hex-world-v0.2.html.txt](prototypes/hex-world-v0.2.html.txt) | `redesign/hex-world-foundation` / `prototypes/hex-world-v0.2.html` | `5d8091c50952272e37f630e8a7c15863453e50bf` |
| [prototypes/FortressProjection.cs.txt](prototypes/FortressProjection.cs.txt) | `feat/godot-csharp-visual-overhaul` / `godot/managed/FortressProjection.cs` | `182e356e98bd8fba9d91329ad6ffc8256bd6a8b0` |
| [prototypes/export-godot-dotnet-windows.ps1.txt](prototypes/export-godot-dotnet-windows.ps1.txt) | `feat/godot-csharp-visual-overhaul` / `scripts/export-godot-dotnet-windows.ps1` | `4e78a5ee4640b295d631b4e071b7882d02286944` |
| [frost-polish/Interaction.cs.txt](frost-polish/Interaction.cs.txt) | `review/lingguan-frost-polish` / `lingguan/Code/Interaction.cs` | `6ac94eeb968c1679e30da5ef5fd39e5eca8d3276` |
| [frost-polish/Threats.cs.txt](frost-polish/Threats.cs.txt) | `review/lingguan-frost-polish` / `lingguan/Code/Threats.cs` | `6abcad3ceae6ac029dab5cdd9960aaddbec680a1` |
| [frost-polish/HudFeedback.cs.txt](frost-polish/HudFeedback.cs.txt) | `review/lingguan-frost-polish` / `lingguan/Code/HudFeedback.cs` | `2e967465dfaeb885a0319ed6364ea911248e1e04` |
| [topdown/Chapter.gd.txt](topdown/Chapter.gd.txt) | `review/lingguan-topdown` / `lingguan/TopDown/Chapter.gd` | `cae62abd116067d37aaf4aff4a47a569ac2cf2f7` |
| [topdown/Footwork.gd.txt](topdown/Footwork.gd.txt) | `review/lingguan-topdown` / `lingguan/TopDown/Footwork.gd` | `70077a80bbe042023fc6c46741df047cb33720aa` |
| [topdown/Effects.gd.txt](topdown/Effects.gd.txt) | `review/lingguan-topdown` / `lingguan/TopDown/Effects.gd` | `207a3e5c82bbd3e01949100a232f895eda07fe7e` |

## 盘点时的原分支指针

- `codex/claude-gameplay-art-layout`: `d8b1062665fb1301b7c4c6e2a7a29d57e528be66`
- `feat/godot-2d-night-pass-art`: `53b428f245dbf2e7bad1bfdcb3d1d67930598a1d`
- `feat/godot-2d-visual-slice`: `7c0a47ebc002d38ae3a799375bbea613eed92593`
- `feat/godot-csharp-visual-overhaul`: `193021e3be0f79d7811b51124fff5097f57727f1`
- `feat/godot-stage1-space-graybox`: `d3c95ab78502f66b2583ddf737b275beb0c78c90`
- `feat/godot-stage2-fortress-graybox`: `6cef8183768fa45e7ce85b40bbfc4625bfe77dff`
- `redesign/hex-world-foundation`: `6080fe7279c96d5b08aa9edf45d9df797d75fbd5`
- `review/lingguan-frost-polish`: `d7adb413cfa932a047f7c09ffb6a28feb1d74893`
- `review/lingguan-topdown`: `b1b0f0b62e68a361b7033f298a691f6e8f84e34a`
