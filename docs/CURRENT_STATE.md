# aiBA 当前项目状态

更新于 2026-12-01。可公开的协作基线。历史本地交接继续留在被 Git 忽略的 `docs/PROJECT_STATE.md`。

| 项目 | 当前基线 |
| --- | --- |
| 仓库和主线 | [opstiger/aiba-percent-battle](https://github.com/opstiger/aiba-percent-battle)，`main` |
| 本次盘点基准 | [`be00e2c`](https://github.com/opstiger/aiba-percent-battle/commit/be00e2c9ff84f86cf9e2ce83170c59770a9107fe) |
| 游戏版本 | 盘点时线上为 `v2.47.19`。本次协作 PR 准备 `v2.47.20`，补记七个已上线且沿用旧标识的提交，见 [changelog](../CHANGELOG.md)。 |
| 正式入口 | [index.html](../index.html)。[入口清单](HTML_ENTRIES.md) 记录查看器、实验页和历史快照。 |
| 部署 | README 登记 [Vercel](https://aiba-percent-battle.vercel.app/) 和 [GitHub Pages](https://opstiger.github.io/aiba-percent-battle/)。两个公开首页的 HTML 指纹均与盘点提交一致。新版本合并后再核对实际部署和资源。 |

## 当前待办和归口

- **协作上线** · 技术负责人维护 [协作规范](COLLABORATION.md)、[美术指南](AESTHETICS_AND_CRAFT_GUIDE.md) 和 PR 检查。
- **首个真实试点** · 选择下一项场地改动，走设计稿、比赛机位样片、资产与性能预算、合并和发版，再依据结果启用必需检查。
- **版本补账** · `v2.47.20` 合并部署后，校对两个生产地址、版本与提交，登记 tag 和回滚点。
- **旧入口** · 按 [入口清单](HTML_ENTRIES.md) 做独立清理 PR，留存有依赖的工具与分享路径。

每次发布或接手改动时，更新表中已核实的基线和当前待办。代码主线、托管构建和真人或真机验收各自记录结果。
