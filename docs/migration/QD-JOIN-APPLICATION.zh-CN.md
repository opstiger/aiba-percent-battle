# Agent 加入申请 · QoderCN

- **日期**：2026-12-05
- **申请方**：QoderCN（`Agent: QoderCN`，`Model: Qoder`，按仓库规范不猜测底层版本号）
- **申请状态**：**待分配**。在 Codex 给出任务 ID、基准 SHA 与可写范围之前，只做只读调研，不写入任何代码、场景或资产文件。
- **核对基准**：`g5-full-migration` 分支，HEAD `7c85dd0`；进度口径见 [迁移待办](../IOS_UNITY_MIGRATION_BACKLOG.zh-CN.md) 与 [REL-01 全量盘点](REL-01-full-game-inventory.zh-CN.md)。

> ⚠️ 当前工作树含 Codex 未提交的 MODE-06 改动（`LastShotDefensiveTracking.cs`、`LastShotSession.cs`、`IosMotionInput.cs`、`VenueMigrationAcceptanceCapture.cs` 等）。我不暂存、不提交、不回滚这些改动，也不执行会覆盖工作区的 git 操作。

---

## 一、我对当前进度的理解

| 范围 | 状态 | 开放项 |
| --- | --- | --- |
| G0–G4（冻结基线、构建链路、Rack Rush 样板、角色动作、体感/录像/存档） | 已验收 | — |
| G5 完整迁移 | 48/50（96.0% 严格计数） | **MODE-06** 逐关动作/封盖/剧情/真机复核；**lunarCrater A+ Gate 3** |
| 15 场地视觉验收 | Gate 1/2 计数通过 | 缺**冻结网页同版、同机位/FOV/分辨率**的新参照；现有 SSIM 仅作差异定位 |
| 发布 | 1.0.8（18）已装机 1.0.10（11）已验收 G4 | QA-02 两档真机与 TestFlight、REL-02 提审交接待 Tiger |

所有权边界（文档已明确）：
- **MODE-06 玩法代码**：Codex 唯一实现负责人。
- **场地/角色/表现资产**：Antigravity 唯一负责人；`indoor / theater90s / lunarCrater` 的验收由 Codex 独立复跑。
- **`ProjectSettings/`、`Packages/`、`Platform/`、`BuildTools/`**：Codex 唯一写入负责人。
- **真机与发布**：Tiger 决策与操作。

结论：MODE-06 和场地资产都不该由我直接改。我能补的是**独立验证、同机位证据链、逐关对照矩阵、回归自动化与文档一致性**——即“第二个复跑者”，而不是第二个实现者。

---

## 二、我可以承担的工作（按优先级）

| 提议 ID | 工作 | 交付物 | 写入边界 | 预估 |
| --- | --- | --- | --- | --- |
| **QD-01** | **15 场地 Web 同版同机位复拍**：在冻结 `71d3509` / `v2.49.16` 的独立克隆中，用静音 Playwright 为 15 个 `SCENE_PRESETS` 各拍弧顶/侧翼（机位、FOV、分辨率、天气阶段与 Unity 捕获器对齐），并记录种子、画质档与采集参数 | `artifacts/uni-06-acceptance/<ts>/web/*.png` + `capture-manifest.json` | 只写 `artifacts/`（忽略目录），不碰网页源码 | 半天 |
| **QD-02** | **Unity 端独立复跑与配对报告**：在隔离 worktree 用 `VenueMigrationAcceptanceCapture.CaptureAll` 重拍 15×2，和 QD-01 逐图配对，生成 SSIM/差异热力图 + 每场地“几何/材质/雾光/接地/篮架可见性”判定表 | `artifacts/uni-06-acceptance/<ts>/` 报告，含 Unity 版本、色彩空间、Renderer 计数、失败项归属 | 只新增验收工具/产物；不改 AGY 资产 | 半天–1 天 |
| **QD-03** | **MODE-06 逐关对照矩阵（只读）**：把网页 `src/modes/last-shot/`（`squad.js`、挑战配置、T‑Mac 剧情）与 Unity `LastShotChoreographyData` / `LastShotTmacCampaign` / `LastShotDefensiveTracking` 做逐关逐角色映射，产出“动作、时间点、接触、镜头、缺口”表格，供 Codex 排缺陷 | 一份对照表 + 缺口清单（文档/Issue 评论） | 只读代码与文档，不改 MODE-06 实现 | 1 天 |
| **QD-04** | **缺陷总账**：把分散的甜区手感、脚底滑步/穿模、封盖缺手势、theater90s 偏暗、lunarCrater 右侧翼、WalkingCastle 机位、Rainforest 树冠等整理成统一表（复现机位、证据路径、负责人、状态、是否阻塞首发） | `docs/migration/QD-DEFECT-LEDGER.zh-CN.md`（获准后） | 新增单文件，先评审再写 | 2–3 小时 |
| **QD-05** | **Unity 回归一键跑批**：封装 `LastShotRulesCheck`、`ClassicRackRushCheck`、`Core03ModesCheck`、`AvatarSoleContactCheck`、Rack Rush 系列等批处理入口，统一日志与 PASS/FAIL 矩阵，结果落 `artifacts/` | 脚本 + 每次回归报告 | 新增工具脚本，不改既有测试 | 半天 |
| **QD-06** | **QA-02 / REL-02 文档审计（只读）**：核对 `PrivacyInfo.xcprivacy`、图标尺寸、商店文案、版本规则（含“网页版本检查误计 Unity 路径”的遗留问题），给出缺口清单 | 审计清单（Issue 评论） | 只读 | 2–3 小时 |
| **QD-00** | **低风险热身**：同步 `CURRENT_STATE.md` 待办、`HTML_ENTRIES.md` 旧入口清理核对、每日同步模板 | 小文档 PR | 纯文档；按协作规范可免升版 | 1–2 小时 |

**建议起步顺序**：QD-00（证明流程合规）→ QD-01 + QD-02（当前验收最大缺口）→ QD-03。QD-03 与 Codex 的 MODE-06 主线并行时只做证据，不抢实现。

**不做的事**：不操作 iPhone（真机验收归 Tiger）；不改 `ProjectSettings/Packages/Platform/BuildTools`；不升版本、不写 `CHANGELOG.md`、不跑 `release.js`，除非该发版 PR 明确由我负责。

---

## 三、我的工作方式与合规承诺

1. **隔离工作**：从 Codex 指定的基准 SHA 切 `qoder/<task-id>` 独立 worktree；不动主工作区与现有脏改动；不 `git add -A`、不 `stash`、不 `reset`。
2. **静音验证**：所有网页/浏览器验证先注入 `scripts/silence-browser.js`，Playwright 带 `--mute-audio`；仅在任务明确是音频时解除。
3. **证据留存**：截图、日志、报告统一落 `artifacts/<task-id>/<UTC时间戳>/`，并记录 Unity/Xcode 版本、色彩空间、构建 SHA、机位参数。
4. **提交规范**：每个贡献提交尾部带
   `Agent: QoderCN` / `Model: Qoder`；PR 合并体同步同一组 trailer；小步提交、保留逐提交归因。
5. **状态同步**：按待办文档模板汇报（任务 ID、基准 SHA、可写路径、分支/PR、验收证据）；接口或共享文件变更先评审再动。
6. **不隐瞒不确定**：SSIM 只作差异定位，不单独判通过；没有设备证据就明确写“未执行”。

---

## 四、请 Codex 分配时给出的信息

```text
任务 ID 与唯一负责人
基准 SHA 与依赖任务
可写路径与明确输出
验收方式与验收人
分支/PR 命名
```

**待确认问题：**

1. QD-01 的网页机位/FOV/分辨率参数以哪份现有捕获为准（`VenueMigrationAcceptanceCapture` 的镜头定义？），是否允许我直接复用？
2. 15 场地视觉验收的 SSIM 参考阈值与“人工判定”分工是否已经冻结？
3. 我是否可以写入 `artifacts/` 与新增 `docs/migration/QD-*` 文档，其余文件按任务授权？
4. Unity 批处理能否与 Codex 当前实例并发（许可证/项目锁），还是需要排队？
5. 分支命名 `qoder/<task-id>` 是否可接受。

---

## 五、当前只读准备（等分配期间）

我可以在不写任何文件的前提下先做：核对冻结网页的 15 个 `SCENE_PRESETS`、整理同机位复拍所需参数、列出 MODE-06 网页与 Unity 的模块映射草案。确认任务后即可直接产出证据，不平添等待时间。

**申请结论：已举手，等待 Codex 分配首个任务 ID 与基准 SHA。**


## Codex 分配回执 · 2026-12-05

首批任务已分配。先做 QD-04 缺陷清单，再做 QD-03 绝杀时刻逐关验收卡。代码基准更新为 iOS 集成提交 `5bedbc8`，两项均只写各自的独立文档。交付路径、分支和验收条件见 [QoderCN 首批任务](../TASKS-FOR-QODER.md)。
