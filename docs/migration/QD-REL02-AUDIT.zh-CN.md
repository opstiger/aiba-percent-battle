# QD-06 · QA-02 / REL-02 提审文档审计

- **日期**：2026-12-05
- **任务 / 执行人**：QD-06（自 QD-04/QD-03 延伸的同类只读审计）/ QoderCN；验收人 Codex
- **代码基准**：`4adf9d1`（PR #21 合入后，候选 `1.0.10 (20)`）
- **网页参照**：`71d3509`（`v2.49.16`）
- **范围**：只读核对 `REL-02` 物料包、`QA-02` 报告、版本规则与隐私/图标/权限的源码事实。**不改代码、不改资产、不改既有文档**；结论按「事实 / 文档缺口 / 待确认」分开。
- **负责人口径**：提审物料与文案归 TT/Tiger；版本与隐私实现归 Codex；场地与截图归 AGY。

---

## 一、结论速览

| 级别 | 数量 | 项目 |
| --- | ---: | --- |
| **P1 · 提审阻塞** | 2 | 缺少隐私政策 / 支持网址；截图尺寸不是 App Store 可用规格 |
| **P2 · 文档或物料需更正** | 4 | REL-02 目标版本过期；权限文案与实际实现不符；QA-02 无候选版本/机型锚点；导出合规未登记 |
| **P3 · 建议或待确认** | 4 | Info.plist 仅英文权限文案；Unity Analytics 模块是否初始化；正式排行榜开启后隐私标签复评；14/15 球场口径、构建产物归档 |
| **已核对通过** | 4 | 1024 图标不透明；图标映射；隐私清单内容；版本号在工程与 CHANGELOG 一致 |

> 本清单只给建议与待确认项，不改变任何任务状态。P1 是否在首发前处理由 Tiger 拍板。

---

## 二、逐项核对

| # | 项目 | 期望 | 现状与证据 | 结论 | 建议 / 待确认 | 负责人 |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | 工程版本 | `1.0.10 (20)` | `UnityProject/ProjectSettings/ProjectSettings.asset:150` `bundleVersion: 1.0.10`；`:177` `iPhone: 20`；`CHANGELOG.md:5` 顶部为 1.0.10（20） | **通过** | 无 | Codex |
| 2 | REL-02 目标版本 | 与当前候选一致 | `docs/REL-02-appstore-submission-kit.zh-CN.md:3` 仍写 `1.0.0 (13)`；更新说明也只写 `v1.0.0` | **文档缺口 P2** | 把目标版本与更新说明升到 `1.0.10 (20)`，并补 1.0.4–1.0.10 的玩法变化摘要 | TT |
| 3 | 1024 营销图标 | 1024×1024，无透明像素 | `UnityProject/Assets/AiBA/Content/AppIcon_1024.png`：`sips` 1024×1024；Alpha 通道极值 `(255,255)`，全不透明 | **通过** | REL-02 写「无透明通道」，实际是「有 Alpha 通道但全不透明」，表述可微调 | TT |
| 4 | 图标进包映射 | 各尺寸都指向正确贴图 | `ProjectSettings.asset:301` `m_BuildTargetIcons` 128 使用 guid `44feb166…`（即 `AppIcon_1024.png`）；iPhone 180/120/167… 使用 guid `952cdc8c…`（`UnityProject/Assets/AiBA/Platform/Icons/AppIcon.png`，同为 1024 源图） | **通过** | Archive 后抽查 `Assets.car` 内图标非空 | Codex |
| 5 | 隐私清单内容 | 不追踪、不收集、声明实际用到的 Required Reason API | `UnityProject/Assets/Plugins/iOS/PrivacyInfo.xcprivacy`：`NSPrivacyTracking=false`、无 TrackingDomains、无 CollectedDataTypes；声明 `UserDefaults CA92.1`、`FileTimestamp C617.1` | **通过** | 若后续新增原生 API 或 SDK，需同步清单 | Codex |
| 6 | 隐私清单进包 | Archive 产物内保留 | 清单位于 `Assets/Plugins/iOS/`；本仓库不跟踪 `UnityProject/Builds/`（`git ls-files UnityProject/Builds` 为空），无法从源码判定包内结构 | **待 Archive 验证** | Archive 后确认主 App 或 `UnityFramework.framework` 内存在该清单，且 App Store Connect 校验无隐私警告 | Codex |
| 7 | 权限文案 | 与实际调用一致 | 仅 `UnityProject/Assets/AiBA/Platform/Editor/IosPoseBuildSettings.cs:26` 写入 `NSCameraUsageDescription`。体感使用原始 `CMMotion`（无需 `NSMotionUsageDescription`）；回放分享走 `UIActivityViewController`（`UnityProject/Assets/Plugins/iOS/AibaReplayWriter.mm:226`），不直接写相册，无需 `NSPhotoLibraryAddUsageDescription` | **文档缺口 P2** | REL-02 `:16` 的「Camera / Motion / Photo Library」与实际不符；改为「Camera；Motion 与保存分享无需额外权限键」 | TT |
| 8 | 权限本地化 | 中文商店展示中文文案 | 仓库内无 `InfoPlist.strings`（`find` 无结果） | **建议 P3** | 可选：补 `zh-Hans` 的相机权限说明；不阻塞提审 | TT |
| 9 | 第三方追踪 SDK | 无追踪 | `Assets` 脚本未发现 Analytics/Sentry/AppsFlyer 等调用；`UnityProject/Packages/manifest.json:26` 仅内置 `com.unity.modules.unityanalytics` 模块 | **待确认 P3** | 确认该内置模块在 iOS 包内未初始化、未上报；如已剔除可写明 | Codex |
| 10 | 排行榜数据与隐私标签 | 不上传可识别个人数据，或标签如实声明 | `RunRecordSubmission` 仅含跑分、命中、控制方式、环境、单次幂等键（`UnityProject/Assets/AiBA/Runtime/PersistenceLeaderboardContract.cs:27`），无设备号/账号；Release 下 `LocalWorkerUrl` 为空（`:83`），默认落到 Sandbox 且 `isTestBuild=true`，正式服务需显式注册（`:105`） | **待确认 P3** | 若 Tiger 开启正式排行榜，需复评 App Privacy「Gameplay Content」等标签；当前默认不联网，空标签自洽 | Tiger / Codex |
| 11 | QA-02 报告锚点 | 能对应到具体候选与设备 | `docs/QA-02-soak-benchmark-report.zh-CN.md:3-5` 有执行时间与 Unity `6000.3.29f1`，但无候选版本/提交 SHA、机型与 iOS 版本 | **文档缺口 P2** | 报告头补「候选 1.0.10 (20) / `4adf9d1`」及测试机型；后续每轮追加 | AGY / TT |
| 12 | 提审截图 | App Store 接受的分辨率 | `REL-02:41` 索引的 6 张图位于 `artifacts/web-vs-unity/`，实测 1280×720；这是验收对照图，不是商店截图规格 | **P1** | 用真机或指定模拟器重拍 6.9"/6.5" 等必填尺寸；索引改名为「验收对照图」，另建商店截图目录 | AGY / TT |
| 13 | 隐私政策 / 支持网址 | App Store Connect 必填 | 全仓未检索到隐私政策或支持页 URL（`docs/` 与 `src/` 均无） | **P1** | 首发前必须提供可公开访问的隐私政策与支持网址；无收集也要有政策页 | Tiger |
| 14 | 导出合规 | 明确加密使用情况 | 未发现 `ITSAppUsesNonExemptEncryption` 或提审问答记录 | **建议 P2** | 在 App Store Connect 回答出口合规（仅 HTTPS 通常选豁免），或在构建流程登记该键 | Codex / Tiger |
| 15 | 两端版本规则 | Unity 改动不强制网页升版 | `scripts/governance.js` 的 `check-ios` 对 `UnityProject/` 改动跳过网页版本门槛；`docs/migration/IOS-G5-INTEGRATION.zh-CN.md:18` 已说明；CI `ios-integration.yml:28` 使用 `check-ios`；`pr-governance.yml` 只对 `main` 生效 | **通过（实现）** | `docs/IOS_UNITY_MIGRATION_BACKLOG.zh-CN.md:233` 仍写「网页版本检查仍将 Unity 路径计为网页运行时」，属过期描述，建议删除或改写 | Codex |
| 16 | 商店文案口径 | 数字与清单一致 | REL-02 写「15 座球场 · 33 名球员」；REL-01 `:21` 为 15 场地、`:22` 为 33 名球员（11 写实 + 17 经典/WNBA + 5 封面），一致；但 REL-01 `:98` 更衣室写「14 座活跃球场」 | **待确认 P3** | 确认 14 与 15 的差异（是否有 1 座非活跃/变体），避免商店与功能描述冲突 | Codex |
| 17 | 验收产物归档 | 可追溯 | REL-02 引用的 6 张图与日志均在 `artifacts/`（忽略目录），本机存在但未随仓库版本归档 | **建议 P3** | 发包时把截图与 QA 报告按候选版本归档到发布记录 | TT |

---

## 三、P1 两项展开

1. **隐私政策 / 支持网址缺失**：App Store Connect 对所有 App 都要求隐私政策 URL（即使不收集数据），另需支持网址。当前仓库没有任何可用链接，属提审硬缺口。
2. **截图规格不符**：现有 1280×720 是对照验收图。App Store 需按设备档位提供截图（如 6.9"、6.5"、5.5" 或 iPad 对应尺寸）。需真机/模拟器重拍，并与界面语言、商店文案一致。

---

## 四、未核实项

- Archive 后隐私清单、图标、权限是否在包内生效：需要一次真实 Xcode Archive 与 App Store Connect 校验。
- 正式排行榜是否在首发开启：决定 App Privacy 标签与网络说明，由 Tiger 确认。
- 14/15 球场口径差异：需 Codex 确认是否有意省略某座变体。
- 商店截图与隐私政策的上线时间：不在本仓库范围内，未核实。

---

**本审计只新增本文档。结论供 Codex / TT 抽查与排期，不改变任何任务状态。**
