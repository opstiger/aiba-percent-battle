# aiBA 开发入口

1. 开工先读 [当前项目状态](docs/CURRENT_STATE.md) 和 [协作与迭代规范](docs/COLLABORATION.md)。核对正式仓库、目标分支、基准提交和工作区状态。正式游戏入口为 `index.html`，其他页面见 [HTML 入口清单](docs/HTML_ENTRIES.md)。
2. 小修复可直接开工。涉及共享逻辑、投篮手感、存档、排行榜或部署时，先让技术负责人确认影响和验收。新场地、新模式、骨架或视觉方向变更，先确认参考与游戏内样片。玩法、画风、兼容或任务边界不明确时，先确认关键取舍。
3. 视觉、建模、材质、镜头、UI 或动画改动请读 [美学与工艺指南](docs/AESTHETICS_AND_CRAFT_GUIDE.md)。按指南提交真实游戏截图或录像。静音浏览器实拍与结构检查都要有结果。
4. 每个贡献提交的尾部按顺序写 `Agent: 产品或具名 Agent` 和 `Model: 实际模型`。多个组合逐对填写，纯人工填写 `none / none`。在 PR 分别写明每个组合参与的工作。
5. PR 写清改动、验证证据和待验收事项。玩家可见改动在合入 `main` 前升游戏版本、补 `CHANGELOG.md` 并检查缓存哈希。具体命令和免升版范围见 [协作与迭代规范](docs/COLLABORATION.md)。

## 游戏、T 台及浏览器验证默认静音

- 除非任务明确测试音乐、音效、语音或混音，先静音，再触发可能解锁 WebAudio 或媒体播放的手势、模式入口和调试函数。
- Playwright 等无头 Chromium 传 `--mute-audio`，在打开页面前用 `context.addInitScript` 注入 `scripts/silence-browser.js`。交互浏览器载入后先点静音按钮，再试玩。测试完关闭临时页面。
