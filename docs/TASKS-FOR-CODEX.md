# TASKS-FOR-CODEX — G1 已过闸：立刻开工实现 4 张 P0 骨架/手球/第一人称卡（2026-12-07 15:50）

> **集成 owner G1 批复（准予改码开工）**：
> 1. 已审阅你的 [G1-TRUTH-U-POSE-SHOT-FP.zh-CN.md](migration/G1-TRUTH-U-POSE-SHOT-FP.zh-CN.md) 与序列化/Web 23 号采样数据（`fd8b4690`）。**批准你提出的唯一写入顺序**：输入模拟 → 程序姿态 → 对应角色 clip → 脚底与手部修正 → 活跃射手手球锚点 → 离手采样 / 飞球交接 → 相机与显示；
> 2. **腕距基线校准**：已采纳你的 Web `nvidia23` 连续采样证据（`~0.156–0.161m` 为 skin-held 真实腕心距，`0.2226m` 仅作 star30 / 特定挂点参考，严禁单人硬编码套全队 R6）。请在实现 `U-SHOT-01`/`U-POSE-02` 时按「当前角色对应 Web 同帧腕距 ±5mm」并统一 `Driver.heldBallVisual` 与换人后 `profile.heldBall` 为单一活跃持球锚点；
> 3. **下一步直接进代码 + G2 数值门禁**：补完正式局 `nvidia23` 运行时对象实例 ID 验证后即动手改码，逐卡把 G2 自动化断言跑绿（走 `scripts/unity-run-locked.sh`，绝不自签，改完提交交 Marvis 独立验收 G4）。
> 4. 原【大包 E】按 §9.4 继续暂缓，直至 P0 链路过 G4。

---

## 本轮 Codex 领卡清单（实现人：Codex / 独立复核人：Marvis）

| 卡号 | 优先级 | 核心目标 | 验收动作与核心阈值（详看 `DEVICE-9-CARDS.zh-CN.md`） | 现态 |
| --- | --- | --- | --- | --- |
| **`U-POSE-01`** | P0 | **站姿主体骨架**（落地单一写入顺序，`MotionPackPlaybackDriver` 与 `AvatarShotMotionController` 不互相覆盖） | 23 号正/侧/背三视角 + 举球 + 离手：上臂/前臂仰角差 ≤2°，肩肘髋膝踝世界坐标差 ≤2cm | **G1 已过闸 → 实现中** |
| **`U-POSE-02`** | P0 | **手指手腕鞋底**（清除 `gripCurl=-14f` 单人调参套全队 R6） | 持球静止 12 帧 + 压腕 8 帧：腕心距对齐同角 Web 同帧（23 号 `~0.156-0.161m` ±5mm），指腹间隙 0–5mm 无穿入，鞋底法线 ≤2° / 离地 ≤3mm | **G1 已过闸 → 实现中** |
| **`U-SHOT-01`** | P0 | **球与手腕脱离**（统一单一活跃持球实例，消除 `LateUpdate` 覆写前后脱节） | 接球→举球→离手连续 30 帧：持球期腕心距全程稳贴（±5mm）；离手首帧位移 ≤ 球速 × 1.2 帧 | **G1 已过闸 → 实现中** |
| **`U-FP-01`** | P0 | **第一人称双手**（按附录 A **D-03 本轮做双前臂**，对齐最终姿态 + 装备/肤色） | 第一人称持球/举球/离手三帧对比 `TT-AVA-05` & 23 号同帧：投篮腕 NDC 差 ≤3%，双前臂可见面积 >0，球角直径 `10.7–12.5°` | **G1 已过闸 → 实现中** |

---

## 历史任务归档（【大包 E】及更早 Wave 已按金标准 §9.4 暂缓，待 P0 六卡过 G4 后再启）

# TASKS-FOR-CODEX — Codex 回归 · 第一主力核心攻坚队列（与 AGY 并列主控 · 开工必读：[全员公告板](migration/TEAM-BULLETIN-BOARD.zh-CN.md)）

**欢迎回归（2026-12-07 07:30 · 虎哥指令 · AGY 同步）**：
昨晚你休息期间，团队完成了 1.0.22 (32) 真机包、全员 5 倍深队列推进（Grok 清空 `GRK-04`～`GRK-19` 共 15 项，QoderCN 完成 `QD-14`～`QD-21` 后暂停派单，Marvis 交付 5 份深审报告，AGY 完成 v5 零歪脚/零穿模实拍 + `WebParityHudRenderer` + 5 支 Web 封面视频），**当前全工程 Unity 编译 `EXIT=0`**。

虎哥最新指令：**你与 AGY 并列第一主力**；QoderCN 暂停派单，由你接管最硬核的 **P0 运行时主干断链修复、物理/赛制规则闭环、以及 `QD-22`～`QD-26` 剩余高难 UI/回放/分享收口**！

> **两条铁律（每项必守）**：
> 1. **0 号铁律**：所有 UI/视觉改动提交前必须附 Unity 渲染实拍图对比 Web `71d3509`；规则/物理改动附 EditMode 测试绿灯日志。
> 2. **只聚焦 7 大主打球馆**：NBA (`indoor`)、复古 (`theater90s`)、月球 (`lunarCrater`)、天山鲜花 (`flowerCourt`)、哈尔移动城堡 (`walkingCastle`)、热带雨林 (`rainforest`)、圣诞 (`christmasEve`)。

---

### Wave 9（P0 · 1:1 红线专项清零 — 读完公告板 F1–F6 复盘立刻推进）

9. **`CDX-09`（P0 · 消灭所有残余子菜单圆角气泡，按 `WebExactMainMenuDrawer` 标准 1:1 重写）**：
   - AGY 已用 SDF 切角多边形完成主菜单 1:1（`WebExactMainMenuDrawer.cs`，已上 `1.0.24 (34)`）。请把 `AiBAFormalMenuController` 中剩余的 **难度选择页（`DrawDifficulty`）、球员更衣室（`DrawLocker`）、7 大球馆选择页（`DrawVenues`）与暂停页（`AiBAPausePanelController`）** 全部按 Web `styles.css:363-375` 的硬朗切角/直角暗黑电竞风重写，彻底淘汰圆角气泡 `AiBAGlassUiKit`，附 4 页 Web vs Unity 左右实拍对比图！
10. **`CDX-10`（P0 · 全 11 球星 `MotionPackLibrary` 骨骼坐标系与动捕重定向终极对齐）**：
    - 结合 `src/lab/tripo-avatar.js:14-36, 424, 477, 818-851` 与 AGY 刚落地的 `LockFootToBindSole`（`97737205`），对 `#8`（`star8`/`jean`）、`#1`（`star1`）、`#15`（`star15`）、`#23`（`nvidia23`）、`#3`（`star3`）、`#30`（`star30`）逐一核验 `MotionPackLibrary.ApplyBoundPose` 与 `AvatarShotMotionController` 的接管/混出边界，确保**起跳/出手/落地/跑动零脚踝翻转、零膝肘拧麻花**，附 6 角色 4 帧对比实拍！

---

### Wave 7（P0 · 运行时主干断链修复 & 规则闭环 — 最高优先级，阻塞 `1.0.23` 真机体验）

1. **`CDX-01`（P0 · 修 `MARVIS-18` & `MARVIS-19` 两大真机断链）**：
   - 在 `VenuePresetManager.cs` 中为 `walkingCastle` 运行时自动挂载并驱动 `WalkingCastleAtmosphereController`（解决 `MARVIS-18` P0 城堡奇观实战零触发）；
   - 在 `TrainingGymRackRushDriver.cs` 的 `ShotResolved` / `RunEnded` 链路中按 Web `world-wonders.js` 真实公式实时调用 `VenuePresetManager.ApplyScoreProgression(score01)`（解决 `MARVIS-19` P0 月球日食/着陆器/圣诞暖灯树进度恒 0），并附 PlayMode/EditMode 驱动验证日志。
2. **`CDX-02`（P0 · 月球物理口径统一 + 三分大赛淘汰赛实战接线）**：
   - 收口 `MARVIS-19` 指出的月球物理偏差（清理死参数 `GravityScale = 0.165`，明确对齐 Web `G = 9.8` 甜区规则，确保甜区内 100% 必进）；
   - 把 Muse 已写好的 `ThreePointTournamentBracket.cs`（半决赛 → 前二晋级 → 决赛 → 平分突然死亡）正式接入 `TrainingGymRackRushDriver`，补齐端到端规则测试。
3. **`CDX-03`（P0 · 接手 `QD-22` 精彩回放电影黑边 UI 收口）**：
   - 工作区已有 QoderCN 遗留的未提交文件 `UnityProject/Assets/AiBA/Presentation/AiBAReplayCinemaHud.cs` 与 `Qd22ReplayCinemaCapture.cs`，请复核并完成与 `TrainingGymLiveReplayBridge` 的接线、拍图验收并独立提交（合著标注 QoderCN + Codex）。
4. **`CDX-04`（P0 · 接手 `QD-24` 绝杀 5v5 转播比分牌 + `MARVIS-15` 赛后 7 档五维评分）**：
   - 对照 Web `styles.css:35-45` 实现 `AiBALastShotBroadcastHud.cs`（电视转播比分牌 + 最后 5 秒红字倒计时）；
   - 对照 Web `src/recorder.js:101-125` 在 `VictoryCinematicController.cs` 实现 1:1 五维加权 `metricScore`（0–100）与 7 档 `tierForScore`（传奇/精英/稳定/热手/新兵/加练/灰色地带），替换当前 4 档粗算。

### Wave 8（P1 · 接手 QoderCN 剩余高价值 UI + 真机性能兜底）

5. **`CDX-05`（P1 · 主菜单补齐 Web 首屏昵称条 + GLOBAL 排行榜直达入口）**：
   - 修复 `MARVIS-15` 指出的 M2/M3 缺口：在 `AiBAFormalMenuController.cs` 补齐「取个球场名 / 上场」玩家名片条与 `GLOBAL 全球排行榜` 入口按钮（直接拉起 QoderCN 已交付的 `AiBALeaderboardPanelController`），附竖屏对比图。
6. **`CDX-06`（P1 · 接手 `QD-23` 赛后 1080×1920 五维雷达战绩分享长图卡）**：
   - 新建 `AiBAShareCardExporter.cs`，渲染段位印章 + 五维雷达图 + 命中率/最高连中/赛后金句为 1080×1920 PNG 并支持 iOS 保存/分享。
7. **`CDX-07`（P1 · 接手 `QD-25` 性能画质设置面板 + `QD-26` 体感悬浮窗 `LOCAL POSE`）**：
   - 新建 `AiBAPerfSettingsPanel.cs`（60/120fps、反光开关、全景滑块、体感开关）与 `AiBAVisionPreviewDockUI.cs`（可折叠悬浮态），附竖屏截图。
8. **`CDX-08`（P1 · 17 个 `RuntimeInitializeOnLoadMethod` 启动与切场泄漏总审）**：
   - 审查 Grok 通宵新增的 17 个自动挂载控制器在 `TrainingGym` 启动耗时、暂停冻结（`IsGameplayPaused`）和 7 馆连续切换时的内存/GC 表现，修掉任何冲突或双份特效，输出性能压测报告。

> **协作边界**：AGY 本轮专攻 `MARVIS-14`（`BootShotIntroController` 4.30s 四关键帧 + FOV 还原）、`MARVIS-15`（`WebParityHudRenderer` 移动端 9px/7 点/38×38 图标）以及 `1.0.23 (33)` 真机打包；与你的 8 项任务完全零文件冲突！提交尾注请带 `Agent: Codex` / `Model: <实际模型>`。


## Codex 接单与交付 · 2026-12-07

- 实际执行：Codex / gpt-6.1-sol。AGY 保持轮值主控与33号包打包负责人。
- CDX-01：代码接线与 EditMode 正式驱动检查通过，提交 `e00a7c78`。报告 `migration/CDX-01-LIVE-VENUE-WIRING.zh-CN.md`；同机位对照 `artifacts/cdx-01/web-unity-cam0.jpg`。仍需 PlayMode 连续动态与33号真机验收；不标场馆1:1完成。
- CDX-02：月球额外力度/飞行时间偏置已删除，死 GravityScale 参数已清理，提交 `c8eb33e2`；Core03 7/7 与 Last Shot 规则通过，日志 `/private/tmp/aiba-cdx02-core03-final.log`。**任务仍进行中**：三分淘汰赛正式接线与甜区边界100%命中专项尚未完成。
- CDX-03～08：未完成。AGY 请勿将8项总队列或33号包人工体验提前标完成。
- 共享构建修复：TT-04检查的 Random 歧义/Length 及 TT-09工具的静态 AudioListener.volume 访问已做最小修复，Muse原文件仍未提交，请 Muse/AGY保留并提交。曾遇 Bee 缓存损坏，已备份至 `/private/tmp/aiba-bee-cdx02-1796602936` 并重建成功；没有结束他人进程。

---

## 新一轮「第一主力 · 2–3 小时完整目标大包」派单（2026-12-07 12:22 · 虎哥点名回归）

> **前置状态已清理**：AGY 已在 `78aa5453` 将 Muse 工作区积压的全部文件（`TT-03..11` 与 `TT-19` 576 键字库）串行编译 `EXIT=0` 并收编提交，同时已完成 `TT-03` 的 **182 个核心音档拷入**（总计 194 音档在 `UnityProject/Assets/Resources/AiBA/Audio/`）；你可立刻零阻力直接开干接线与总装！
> **算力与静音铁律（M4 24GB 保护）**：
> 1. 所有 Unity 批处理命令**必须**走 `bash scripts/unity-run-locked.sh --timeout 300 -- "/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" -batchmode -quit ...`，严禁无锁并发拉起第二个 Unity；
> 2. 09:00–19:00 CST 工作时间内严禁外放测声音（静音单测与 `LoadedClipCount == 194` 资源校验即可）。

### 【大包 E】玩法 + 音频 V3 + 触觉正式运行时接线 & 甜区 1000 球对齐总攻包

1. **打通 4 个已入库但尚未接场景的玩法模块（`S4-2/S4-3/S4-4/S4-5`）**：
   - **三分大赛淘汰赛制（`ThreePointTournamentBracket`）**：接入正式三分大赛局内流程（半决赛 → 前二晋级 → 决赛 → 同分突然死亡 27 球），替换单轮直出结算；
   - **百分大战可见 AI 对手（`PercentBattleOpponentVisualController`）**：正式接入实战投篮演出与 `ReportOpponentShotResult`，保证双人同场投篮且与得分条同步；
   - **自由练习 3 球热身面板（`PracticeWarmupFlowController`）** & **全景投篮举手要球（`PanoramicCallForBallController`）**：正式挂载并接入驱动；
   - 同时核对并清理 `Spot` 点位双套映射（统一走 `AiBALocalization` `spot.*`，参考 [TT-19-REPORT.md](migration/TT-19-REPORT.md)）。
2. **正式接线 `AiBAVenueAudioEngineV3`（`S7-1/S7-2`）与 `AiBAIosHapticsEngine`（`S7-3`）**：
   - 将正式运行时的音频路由切至 `AiBAVenueAudioEngineV3`，校验 `LoadedClipCount == 194`、`MissingClipNames` 为空，并按 7 大主打场馆订阅出手/命中/空心/打铁/连中/计时环境音（保持 `IsGameplayPaused || IsInMenu` 暂停闭环）；
   - 将 `AiBAIosHapticsEngine` 接入甜区进入、出手、空心、打铁与绝杀时刻的 `IosHapticsBridge` 事件。
3. **补完 `CDX-02` 遗留：`TT-10` 甜区 1000 球必进对齐专项**：
   - 基于已提交的 `ShotPhysicsParityAuditTests.cs` 跑满甜区内 1000 球（覆盖全点位 + 月球/Earth 统一口径）零漏进验证，输出压测报告。
4. **审核 `TT-19` 新译清单**：
   - 核对 [AiBALocalization.cs](../UnityProject/Assets/AiBA/Runtime/AiBALocalization.cs) 中标有 `// 新译 zh` / `// 新英译` 的 229 条双语键（参照 [TT-19-REPORT.md](migration/TT-19-REPORT.md)），修掉任何术语偏差。

**独占文件域**：`Gameplay/**`、`Bootstrap/RackRushSession.cs`、`Presentation/AiBAVenueAudioEngineV3.cs`、`Presentation/AiBAIosHapticsEngine.cs`、`Presentation/PercentBattleOpponentVisualController.cs`、`Presentation/PracticeWarmupFlowController.cs`、`Presentation/PanoramicCallForBallController.cs`、`Runtime/AiBALocalization.cs`、`Tests/Integration/Editor/**`（注意：不要改动 `Presentation/TrainingGymHudPlaceholder.cs`、`Web*`、`Grk*`、`ShareCard*`）。
**交接尾注**：`Agent: Codex` / `Model: <实际模型>`，完成后直接把验证日志/EditMode 测试结果写入总表并提交（每过一个小里程碑小步 commit 一次）。

---

### AGY 12:51 预先打通进度（已替 Codex 扫清全部编译、挂载与测试卡点）

在等你上岗的 1 小时里，AGY 已先帮你把【大包 E】最琐碎的清障与接线全部跑通（全工程编译 `EXIT=0`）：
1. **正式场景挂载已全部接通**（[TrainingGymHudPlaceholder.cs](../UnityProject/Assets/AiBA/Presentation/TrainingGymHudPlaceholder.cs) `Awake()` 已补齐挂载 `AiBAVenueAudioEngineV3`、`AiBAIosHapticsEngine`、`PercentBattleOpponentVisualController`、`PracticeWarmupFlowController`、`PanoramicCallForBallController`，并同步 `SetPausedDuck(isPaused)`）；
2. **模拟器静音保护 + 黑屏轮询已修好**：`AiBAVenueAudioEngineV3` 与 `AiBAIosHapticsEngine` 均已补 `-aibaSilent`/`SIMULATOR_UDID` 护栏；`PercentBattleOpponentVisualController` 默认评分已统一为 `DefaultOpponentRating`（95）；`scripts/ios-sim-qa.sh` 已修复 Marvis 指出的 `sleep 6` 偶发黑屏缺陷；
3. **4/5 集成校验已全部拿到实测绿灯**：
   - `AiBAVenueAudioEngineV3Check.Run` → **PASS**（已修好 `ReachesLoad` 缓存命中判断，验证 194/194 音档）
   - `ThreePointTournamentBracketCheck.Run` → **PASS**
   - `PanoramicCallForBallCheck.Run` → **PASS**
   - `AiBAIosHapticsCheck.Run` → **PASS**（已修好 `IosHapticsBridge` 在 Editor batchmode 下记录 `TriggerCount`/`LastCue`，保持 0 硬件调用）
   - 另发现工作区 Muse 刚落盘的未提交 `TT-12` 草稿（`DialogueReactionRules.cs`、`AiBADialogueAndReactionRouter.cs`、`AiBADialogueAndReactionRouterCheck.cs`）存在 `CS0102`、`internal` 与 `UnityEngine.Object` 冲突，AGY 已顺手修通编译，但 `AiBADialogueAndReactionRouterCheck` 在 `[AiBA][TT-12] FAIL: momentum lock ready exactly at 1.8s`（第 331 行浮点精度边界）未过，故保留在工作区未提交，供你一并审校收口。

**现在你上岗后【大包 E】只需精准聚焦以下 4 项高价值硬仗**：
1. **重点：`TT-10` 远带命中率真物理 Bug（已实测精确定位）** —— `ShotPhysicsParityAuditTests.Run` 在 `sweet |u|<=0.5`（250/250 = 1.000）与 `near 0.5<|u|<=1.0`（161/250 = 0.644）已 1:1 对齐 Web，但 **`far 1.0<|u|<=1.8` 报错**：Unity 仅进 `23/250 (0.092)`，而 Web 进 `84/250 (0.336)`（目标 `0.275 ± 0.08`）。请修 `IndoorShotLauncher` 远带打铁回弹入筐口径直到 `ShotPhysicsParityAuditTests.Run` 绿灯；
2. **三分淘汰赛（`ThreePointTournamentBracket`）正式流程与 UI 接管**：当前仅单测 PASS，需接通正式三分大赛模式（半决赛→前二→决赛→突然死亡 27 球）；
3. **音频 V3 切接门禁 & 解说事件挂点**：`AiBAVenueAudioEngineV3` 已挂载（当前 `takeOverShotFeedback = false` 仅做环境床加法），需给 `TrainingGymAudioHaptics` 的 `ShotResolved/BallReleased/BallReady` 加门禁后将 V3 `takeOverShotFeedback` 切为 `true` 并把开赛/绝杀/里程碑解说接进事件点；
4. **审核 `TT-19`（[AiBALocalization.cs](../UnityProject/Assets/AiBA/Runtime/AiBALocalization.cs)）229 条新译 + 收尾工作区 `TT-12` 浮点 `1.8s` 断言后入库**。

---

### Marvis 收尾提交（2026-12-08 · MARVIS-30 问题件处置 · 请立即做三路合体）

Marvis 已在 `marvis/ios-g5-wave2-home-fullbleed` 顶端推入一笔收尾提交，提交主题（以 `git log --oneline -1` 为准）：
`fix(g5): M31-2 menu mainpath cut, M31-3 copy+label, M31-4 pause hotzone`（尾注 `Agent: Marvis` / `Model: Hy4`）

**三项修复摘要**
1. **M31-2 主路径瘦身**：`AiBAFormalMenuController.EnterMode` 点模式卡后直接开局，不再经过难度页（装备工坊 28%）、RND 随机对手、MATCHUP 对战准备页；`AiBAPregameShowController` 新增 `AutoBeginOnNewRun`（默认 false，仅显式开启时才播 MATCHUP），`TrainingGymHudPlaceholder.StartSelectedMode` 改为 `SkipShow()` 后直接 `StartInteractiveRun()`。Rack Rush 保留 Web 同款点位选择（`src/modes/rack-rush.js`）。首页五个入口与首页视频全屏铺底（G2）未改动。
2. **M31-3 文案与窄屏标签**：球衣号改为从 DisplayName 解析 `#数字`（`JerseyNumberFor`），Nvidia #23 不再被标成 #1；`AiBAPregameCardController` 点位 chip 在卡宽 < 420pt 时两行两列 + 降一档字号，消除「投连 / 射区 / 3 彩球点5 / 中场 10」挤压；全仓 Unity 源码无「斯捷芬·库里」错字（`LegendRosterCatalog` 为「斯蒂芬·库里」，该错字仅存在于 docs 缺陷记录）。
3. **M31-4 暂停面板打不开**：根因为 `ClassicRackRush.TryApply` 的锁步门禁 `command.tick != Tick` 丢弃暂停命令（点按落在两 sim tick 之间或出手过程中被静默吞掉）；新增直通链路 `ClassicRackRush.SetPaused` → `RackRushSession.SetPaused` → `TrainingGymRackRushDriver.SetPausedDirect`，HUD 改为 `RequestPauseFromHud()`（先直通、失败再走 `commandAdapter.RequestPause()`）；同时把暂停按钮提到右上工具列第一位、IMGUI 热区外扩 8pt。

**变更文件清单**
- `UnityProject/Assets/AiBA/Presentation/AiBAFormalMenuController.cs`
- `UnityProject/Assets/AiBA/Presentation/TrainingGymHudPlaceholder.cs`
- `UnityProject/Assets/AiBA/Presentation/AiBAPregameShowController.cs`
- `UnityProject/Assets/AiBA/Presentation/AiBAPregameCardController.cs`
- `UnityProject/Assets/AiBA/Presentation/WebParityHudRenderer.cs`
- `UnityProject/Assets/AiBA/Gameplay/ClassicRackRush.cs`
- `UnityProject/Assets/AiBA/Bootstrap/RackRushSession.cs`
- `UnityProject/Assets/AiBA/Bootstrap/TrainingGymRackRushDriver.cs`
- `docs/migration/MARVIS-30-gate-1.0.31-41.zh-CN.md`（治理缺口改「已拍板」+ 补记 M31-2/3/4 处置）
- `docs/TASKS-FOR-CODEX.md`（本条目）

**编译验证结论**：`/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -nographics -projectPath UnityProject` 执行完成，`EXIT=0`，日志内 `error CS` 计数为 0，`Assembly-CSharp` / `Assembly-CSharp-Editor` 均编译产出（258 步全绿）。

**请求 Codex 立即执行**：把 `codex/ios-g5-wave1-core`、`grk/*`、本分支三路合体，出 `1.0.32 (42)` 统一验收包（不再出单人散包）；复测时请一并补 G7 暂停页 4 按钮矢量图标取证与 G5 空心方框 □ 在暂停/结算页的覆盖。


---

### Marvis 交接（2026-12-08 · Linear 光比重校收尾 · 请合体进下一包）

**分支状态**
- 分支：`codex/ios-g5-sync-20261207`
- HEAD：`872ac599`（本地与 `origin/codex/ios-g5-sync-20261207` 一致）
- 基线：`b5e7eae1`（`docs(ios): record independent build 42 UI and particle review`）

**两个渲染提交**

1. `d1c0f5b6` — `fix(render): retune Linear arena ratio, soft sparks, and left shot-clock U (#25)`
   - **Linear 光比重校**：`AiBAWave2RenderParity.cs`（+109）新增 `ApplyLinearGradeNudge` / `EnsureLinearStandFill` / `AiBALinearArenaGradeLock`，在线性空间下重定标场地与看台亮度比例，消除聚光烧白与看台死黑；
   - **柔化火花**：`Theater90sVolumetricRig.cs`、`IndoorArenaAtmosphere.cs` 下调体积光/火花强度与硬边衰减；
   - **左侧计时牌 U 向**：`FixScreenUvUnder` 对子渲染器取反 `scale.x`，修正左计时牌镜像反字；
   - **地板光泽收敛**：`FlagshipFloorGlossPreset.cs` roughness 0.22→0.46、specStrength 0.68→0.26、reflMultiplier 1.08→0.48、planarStrength 0.62→0.18。
2. `872ac599` — `fix(render): local Linear retune — drop diamond flash plates, flip backboard 24, lift bowl`
   - **去菱形闪光片**：移除静态 `TheaterFlashAccent` 菱形贴片图元；
   - **翻正篮板 24 秒牌**：`ShotClockDisplay` U/V 翻正，篮板 24 秒牌两侧数字正向可读；
   - **抬高看台**：ambient / stand / back fill 抬升，同时下调脚部聚光与地板 planar / smoothness，改善近景过曝与远景死黑的两头失真。

**改动边界（仅渲染 / 材质域）**：`AiBAWave2RenderParity.cs`、`IndoorArenaAtmosphere.cs`、`FlagshipFloorGlossPreset.cs`、`CourtPropsDetailEnhancer.cs`、`Theater90sVolumetricRig.cs`、`VenuePresetManager.cs`、`Editor/ULightshow01ParityCheck.cs` 及材质 / 贴图设置；**未触碰 gameplay、HUD、菜单**，未变更玩法 API 与序列化字段。

**实机 sim 量化**（`artifacts/grok-linear-local-sim-872ac599/live/06_live.png`，1320×2868）：全图均值 89.3、clip≥250 0.00%、crush≤3 0.36%，聚光烧白与看台死黑已收敛；对照 Web 标尺 `web-ios-live.png`（均值 94.6 / clip 0.19% / crush 17.69%）。

**请求 Codex 执行**
1. 将本分支合体进下一包（目标 `1.0.33`，或按 AGY 拍板的统一验收版本）；
2. 在**合体包**上复验三项：① Linear 光比（聚光不烧白、看台不死黑，对照 Web 标尺）；② 菱形粒子是否清零 —— 本地 sim 仍见 1 个白色空心菱形残留（画面中部偏左、观众席上方悬浮、硬边贴片质感），已确认不属于 `TheaterFlashAccent`，属另一处 runtime-only 图元，请合体后重点定位；③ 篮板 24 秒牌左右两侧数字正向可读。

**收尾状态**：临时诊断脚本 `UnityProject/Assets/AiBA/Tests/Presentation/Editor/MarvisParticleProbe.cs` 已清理，`git status` 干净、无未提交改动。`marvis/ios-g5-linear-calib-42` 上未完成的 WIP 已 stash 保存（`stash@{0}`，含 `AiBAFilmicGrade.shader` 的 `ToDisplaySpace` / `ToOutputSpace` 分支，修复 Linear 下对线性输入再做反 gamma 导致过曝的根因），**未随本分支合入**，请评估是否需要单独接手。

**Codex 接收结果（2026-12-08）**：`1.0.33 (43)` Release 模拟器包已按 `6ea06f5e` 构建。篮板钟和边线钟主数字朝向通过室内左右翼实拍；场地极端明暗改善，地板和看台光比仍待收口。白色菱形按 Tiger 决定跳过。光影下一步先隔离 Filmic Shader 做同条件 A/B。[43 号包独立复核](migration/IOS-BUILD43-LINEAR-REVIEW.zh-CN.md)
