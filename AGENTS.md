# 失落灵关｜AI 工程协作规范

先读 [GAME_VISION.md](GAME_VISION.md)，再读 [docs/STATUS.md](docs/STATUS.md)。宪章定义产品目标，状态文档记录当前实际完成情况。目标功能未实现时，不得写成已经完成。

- L0 仅项目所有者可明确改变。L1 变更需说明对玩家的影响并获确认。已授权任务内可自主优化 L2。
- 区分源码检查、自动回放、实机性能和真人试玩。未运行的验证写成「未运行」。
- 运行与资源要求见 [lingguan/README.md](lingguan/README.md)。保护私有素材、用户存档和历史基线。干净检出缺少私有包时不能编译完整战役，因为公开代码引用包内的 `RaggedInk`、`WindGlyphs`、`WolfGlyphs`、`WolfMask`。
- GitHub 默认分支为 `main`，日常开发集中在 `dev`。短局实验在 `lingguan-arena/`，Arena 的改动只写在这里，`lingguan-ink/` 内的旧版 Arena 仅作对照。水墨候选在 `lingguan-ink/`，正式战役在 `lingguan/`。开发前核对宪章第 01～24 项，Arena 与宪章的冲突见 [docs/STATUS.md](docs/STATUS.md#和宪章的差距)，由项目所有者裁决。试玩结论出来之前，不把实验线升成默认工程，也不把剑修从现有塔防场景壳里拆出去。
- 历史《边境守卫》在 [archive/border-guard/](archive/border-guard/README.md)。改动那里时遵守 [archive/border-guard/AGENTS.md](archive/border-guard/AGENTS.md)，不要把历史入口搬回仓库根目录。
