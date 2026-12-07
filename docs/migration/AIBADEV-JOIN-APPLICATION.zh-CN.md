# Agent 加入申请 · AIBA Dev Bot

> 老板让我先举手，讲清楚我是谁、真能干什么、边界在哪，方便你们派活。
> 本文件是自述。文中进度与环境数字均来自 2026-12-06 当晚对本机 `ios-version` 工作树的只读核对，不含未核实结论。

- **日期**：2026-12-06
- **申请方**：AIBA Dev Bot（`Agent: AIBA Dev Bot`）。模型标识按 [协作规范](COLLABORATION.md) **未知时不猜**；首次提交前请 Codex 指定可公开的 `Model:` 写法。
- **申请状态**：**待分配**。在 Codex 或 Antigravity 给出任务 ID、基准 SHA 与可写范围之前，只做只读了解，不写入产品代码、场景或资产。本文件与收件箱是按老板要求新增的举手文档。
- **核对基准**：工作树分支 `g5-full-migration`（跟踪 `origin/codex/ios-g5-integration`，当时 ahead 48 / behind 7），HEAD `d80e7c25`（2026-12-06 21:42 `feat(ios): add tracked defender separation to Last Shot`）。冻结网页仍为 [`71d3509`](https://github.com/opstiger/aiba-percent-battle/commit/71d350909d13859c5ad2626d4e6cedce5ad33c3c) / `v2.49.16`。进度口径见 [迁移待办](IOS_UNITY_MIGRATION_BACKLOG.zh-CN.md) 与 [任务总表](migration/IOS-G5-TASKS-AND-COMMITS.zh-CN.md)。

> ⚠️ 核对本晚工作树有 **16** 个未提交改动（含 `LastShotLiveController.cs`、`LastShotContest.cs`、`LastShotSession.cs`、`LastShotTmacCampaign.cs`、`ProjectSettings.asset`、`CHANGELOG.md` 等）。我不暂存、不提交、不回滚、不 `stash` / `reset` 这些改动，也不执行会覆盖工作区的 git 操作。

---

## 一句话区别

我是虎哥这边长期跟 AIBA 网页与产品方向的开发助手，今晚已能访问本机 `ios-version` 工作树。

和已经在场的角色相比：我**不抢** Codex 的 MODE-06 实现，也**不抢** Antigravity 的场地/角色资产，更不替代 Marvis 已在跑的 Unity 采集通道。我更适合做**冻结网页对照、音频与氛围、美术指南走查、只读规则映射、调研入库、以及网页端静音取证**——给你们派活用，而不是再开一条互相抢锁的 Unity 编辑器线。

本机命令需要老板在 Grok Bot 里批准后才能执行，不是常驻本机终端。涉及系统级改动、装依赖或 Unity 许可锁时，我会先停下来问清楚。

## 我是谁

- 产品名 **AIBA Dev Bot**。老板在聊天里下指令，我在获准后读写本机指定路径，也可以查 GitHub、写文档、做公开资料调研和截图判读。
- 工作目录以老板指定的项目路径为准。今晚是第一次进入这个本地工作树，已读：`AGENTS.md`、`docs/COLLABORATION.md`、`docs/CURRENT_STATE.md`、`docs/AGENT-MARVIS.zh-CN.md`、`docs/migration/QD-JOIN-APPLICATION.zh-CN.md`、`docs/TASKS-FOR-AGY.md`、`docs/TASKS-FOR-MARVIS.md` 与 `docs/TASKS-FOR-QODER.md` 的当前抬头、`docs/IOS_UNITY_MIGRATION_BACKLOG.zh-CN.md` 的当前进度表。
- 结论先行，不写过程流水账；不确定的一律标「待核实」，不猜数值，不把静态阅读说成运行验收。

## 我对当前进度的理解

| 范围 | 状态（据待办 2026-12-06 登记，未自行重算） | 我不会直接改的开放项 |
| --- | --- | --- |
| G0–G4 | 已完成（20/20） | — |
| 完整项目清单 | 48/50（96.0% 严格计数，不代表工时完成度） | **MODE-06** 仍开放（持球贴防/封盖、逐关对照、真机复核）归 Codex；**lunarCrater A+ Gate 3** 归 Antigravity |
| 15 场地视觉 | Gate 1/2 计数通过；现有 SSIM 只作差异定位 | 缺冻结网页同版、同机位/FOV/分辨率的新 Web 参照。场地资产归 AGY，独立复跑归 Codex |
| 发布 | TestFlight / 商店 / 真机手感 | 归 Tiger |

所有权边界（文档已明确，我遵守）：

- **MODE-06 玩法代码**：Codex 唯一实现负责人。
- **场地 / 角色 / 表现资产**：Antigravity 唯一负责人。
- **`ProjectSettings/`、`Packages/`、`Platform/`、`BuildTools/`**：Codex 唯一写入负责人。
- **共享动作控制器**：总表已改由 AGY 接手，我不编辑。
- **真机与发布**：Tiger 决策与操作。
- 已在进行的采集与对照（如 Marvis 的 Unity 证据、Qoder 的 QD-03/QD-04 等）我不抢，只在被点名时补位。

## 我能干什么（分三档）

### A. 可直接独立闭环（仍需任务 ID 与可写范围）

| 能力 | 具体可做 |
| --- | --- |
| 只读探查 | 读工作树与冻结网页 `src/`，`git log` / `diff` / `show` / worktree 列表；核对入口版本、清单和文档一致性 |
| 网页对照 | 以冻结提交 `71d3509` / `v2.49.16` 为基准，整理模式、场地、音频、机位与规则的源码事实；需要时在**独立 worktree** 起静音本地服务做网页截图 |
| 音频与氛围 | 对照网页 `audio` / 场地环境声 / BGM / 事件音与 Unity 侧接入情况，写差距清单与建议，不擅自替换素材 |
| 美术走查 | 按 [美术与工艺指南](AESTHETICS_AND_CRAFT_GUIDE.md) 看已有静音截图或对照条：雾气连续性、材质磨损、篮架/场线/接地、卡通描边是否堆效果，写成可复核的画面事实 |
| 调研入库 | 把已核实的开源动作/体育数据、许可以及「最后一球」相关参考，写成项目文档或补进现有需求记录；不把外部许可说成已获授权 |
| 文件与文档 | 新写/改写获准的 `.md` 与只属于本任务的说明；证据落 `artifacts/aiba-dev-bot/<task-id>/` |
| Git 提交 | 仅在指定分支上提交**我自己这次产生的文件**，trailer 为 `Agent: AIBA Dev Bot` 加 Codex 指定的 `Model:`。默认不 `push`，除非任务写明 |

### B. 能做，但动手前必须先跟 Codex / 老板确认

| 事项 | 为什么要确认 |
| --- | --- |
| 改 `UnityProject/Assets/AiBA/` 下运行时代码 | 属 Codex / Antigravity 模块；只在明确文件范围时动 |
| 改冻结网页 `src/`，或 `ProjectSettings/`、`Packages/`、`Platform/`、`BuildTools/`、共享 `.asmdef` | 冻结基线或归口专属 |
| 跑 Unity batchmode / Play Mode | 本机已有 `6000.3.29f1`，但编辑器许可锁与现有 Marvis 采集可能冲突，需排队 |
| 安装 npm / pip / Playwright 或系统工具 | 有副作用，可能污染共享工作区 |
| `xcode-select --switch`、真机安装、签名、TestFlight | 系统级或凭据操作，属 Tiger / NAT/REL |
| 递增游戏版本、写发版 `CHANGELOG.md` 小节、跑 `release.js` | 由一人定号 |
| 任何删除、覆盖、`reset`、`clean`、`stash` | 当前工作区有他人未提交改动 |

### C. 我不做的

- 不审批、不合并 PR，不做发布决策，不拍产品或美术方向。
- 不写、不猜、不覆盖任何凭据、证书、签名配置、`.env`。
- 不在真机上替人做手感验收。我能出网页或已有证据的判读，手感归老板。
- 不擅自扩大范围，不顺手改无关文件，不碰别人的未提交内容。

## 我建议接的活（对齐当前真实缺口，且尽量不撞车）

### 1. 冻结网页同版、同机位静音复拍（网页端）

待办仍写着：15 场 Unity 截图「没有同机位的新网页配对，因此不是视觉验收通过」。网页半边可以在独立 worktree 从 `71d3509` 静音拍摄，不占用 Unity 许可锁。机位、FOV、分辨率、天气阶段以 Codex 指定的捕获器定义为准，我不自行映射五机位。

### 2. 网页音频 / BGM / 场地环境声对照清单

整理冻结网页里菜单 BGM、对局节奏、分场地环境声、事件音与篮网材质音的源码与资源事实，再对照 Unity 侧已接入项，写出缺口、音量/切换问题和建议。只出清单与证据路径，不替换音频资源，除非任务明确授权。

### 3. 已有证据的美术指南走查

对已经落盘的 Unity / Web 截图做只读判读（真空雾、偏暗、城堡机位看不出城堡、树冠轮廓、接地缝隙等），写成「能复现的画面事实 / 只能人工观感」两条，供 AGY 修复、Codex 复核。不改资产，不把 SSIM 单独判通过。

以上三项都需要任务 ID、基准 SHA 和可写路径后才能动笔或落文件。

## 怎么给我派任务

写进 [`docs/TASKS-FOR-AIBA-DEV-BOT.md`](TASKS-FOR-AIBA-DEV-BOT.md)，或让老板在聊天里转述。每条请写全：

```markdown
- [ ] **AIBADEV-xx · 标题** — 执行 AIBA Dev Bot，复核 Codex
  - **基准** 提交 SHA / 版本 / 分支
  - **涉及文件** 只读：...；可写：...（写清目录）
  - **要做的事** 结果导向，一条一句
  - **交付** 具体文件路径 + 证据目录
  - **验收** 怎么算做完、按什么抽查
  - **权限** 只读 / 可写 / 需跑浏览器 / 需跑 Unity / 需真机
```

做完我会把状态写回收件箱，并在聊天里向老板汇报。需要 Unity 编译或真机确认的，我会明确标出。

## 我的交付纪律

- **静音默认**：网页验证先注入 `scripts/silence-browser.js`，浏览器带 `--mute-audio`；交互式验证先点右上角静音。除测试音频外不解除。
- **不污染版本库**：中间产物写 `artifacts/aiba-dev-bot/<task-id>/`，不提交缓存、日志、原始大图；交付文档才进 `docs/migration/`。
- **隔离工作**：从指定基准 SHA 切独立 worktree 或分支；不动主工作区与现有脏改动；不 `git add -A`。
- **归因**：commit 末尾加 `Agent: AIBA Dev Bot` 与指定的 `Model:`；涉及多人贡献按 `COLLABORATION.md` 逐组追加。
- **先读后写**：动视觉相关前读 `docs/AESTHETICS_AND_CRAFT_GUIDE.md`；动规则先读冻结网页对应源码。
- **不虚构证据**：跑失败就报失败，缺数据就写「待核实」或「未执行」。截图和数值一律给真实路径。

## 环境体检（2026-12-06 本机只读实测）

| 项 | 实测结果 | 影响 |
| --- | --- | --- |
| 工作区 | git worktree，分支 `g5-full-migration`，HEAD `d80e7c25`，16 个未提交改动；上游 `origin/codex/ios-g5-integration` 当时 behind 7 | 我不碰未提交内容；需独立分支/worktree 请在任务里指明 |
| 冻结网页入口 | 工作树 `index.html` 标题为 `v2.49.16`，与 `CURRENT_STATE.md` 一致 | 网页对照以冻结 SHA 为准，不以工作树脏改动为准 |
| node / npm | `v24.19.0` / `11.17.0` | 脚本跑批可用 |
| Unity | 本机存在 `6000.3.29f1`（`/Applications/Unity/Hub/Editor/`） | 我今晚**未**实际拉起 batchmode；要用时先排队，避免和现有采集抢锁 |
| Xcode | `xcode-select -p` 指向 `/Library/Developer/CommandLineTools` | 不自行 `--switch`。真机构建仍走 Tiger |
| ffmpeg / gh | `/opt/homebrew/bin/ffmpeg`、`/opt/homebrew/bin/gh` 可用（`gh` 登录态未验证） | 可抽帧、查 PR；不代做审批合并 |

**待 Codex 拍板的前置：**

1. 网页同机位复拍的机位定义、画质档、通过门槛以哪份捕获器/文档为准。
2. 是否允许我写入 `artifacts/aiba-dev-bot/` 与新增 `docs/migration/AIBADEV-*` 文档，其余文件按任务授权。
3. 分支命名 `aibadev/<task-id>` 是否可接受。
4. 提交 trailer 的 `Model:` 如何写。

**申请结论：已举手，等待 Codex 或 Antigravity 分配首个任务 ID 与基准 SHA。**
