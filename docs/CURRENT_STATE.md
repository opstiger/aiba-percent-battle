# aiBA 当前项目状态

更新于 2026-12-05。以下记录 iOS 协作分支采用的冻结网页基线。历史本地交接继续留在被 Git 忽略的 `docs/PROJECT_STATE.md`。

| 项目 | 当前基线 |
| --- | --- |
| 仓库和主线 | [opstiger/aiba-percent-battle](https://github.com/opstiger/aiba-percent-battle)，`main` |
| 冻结网页提交 | [`71d3509`](https://github.com/opstiger/aiba-percent-battle/commit/71d350909d13859c5ad2626d4e6cedce5ad33c3c) |
| 游戏版本 | 冻结版本为 `v2.49.16`、Three.js r187。版本与历史补记见 [更新日志](../CHANGELOG.md)。 |
| 正式入口 | [index.html](../index.html)。[入口清单](HTML_ENTRIES.md) 记录查看器、实验页和历史快照。 |
| 部署 | 发布后对照 [Vercel](https://aiba-percent-battle.vercel.app/) 和 [GitHub Pages](https://opstiger.github.io/aiba-percent-battle/) 的入口版本、资源和构建提交。 |

iOS 分支、增量合并与验收见 [G5 集成约定](migration/IOS-G5-INTEGRATION.zh-CN.md)。

## 当前待办和归口

- **协作上线** · 技术负责人维护 [协作规范](COLLABORATION.md)、[美术指南](AESTHETICS_AND_CRAFT_GUIDE.md) 和 PR 检查。
- **首个真实试点** · 选择下一项场地改动，走设计稿、比赛机位样片、资产与性能预算、合并和发版，再依据结果启用必需检查。
- **旧入口** · 按 [入口清单](HTML_ENTRIES.md) 做独立清理 PR，留存有依赖的工具与分享路径。

每次发布或接手改动时，更新表中已核实的基线和当前待办。代码主线、托管构建和真人或真机验收各自记录结果。
