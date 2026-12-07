# TT-19 报告：S10-3 全量中英 i18n 零漏译巡检

**任务**：大包 C 第 3 小时 / Wave 9（S10-3）——消灭 UI 里残余的英文，让 `AiBALocalization` 覆盖全量。
**文件**：`UnityProject/Assets/AiBA/Runtime/AiBALocalization.cs`（tt 独占文件域；只改了这一个文件）
**日期**：2026-12-07
**状态**：✅ 已完成并落位 Mac（取回核实通过）

## 1. 结论

- **改动**：61 键 → **576 键**（**+515 新键**，**4 键修正**）；文件 6,924 → **54,017 字节**，628 → 669 行。
- **核实**（取回 + md5，不只信写入返回）：
  - 动手前先取回 Mac 版：md5 `37e867b1f648949f1f3a3046dd4f22ca`（6,924 字节，61 键，TT-06 状态），与 VM 副本一致，无漂移。
  - 写入后取回：Mac 文件 md5 **`d29c189669c990aa2772674494fd3a7f`**，54,017 字节，**与 VM 文件逐字节一致**，576 键全唯一；大括号 714/714、圆括号 602/602 配平；逐行引号配对检查通过。
  - 写入文件带 macOS 隔离标志（quarantined=true，与之前所有 .cs 写入一致，对源码无影响）。
- **不声称的事**：未跑 Unity 编译、未跑 EditMode 测试（VM 上无法跑）、未 git 提交。编译 / 提交 / 场景挂载 / 真机验证由 AGY 负责（用户 2026-12-07 11:48 决定，已写入 `TASKS-FOR-AGY.md`）。
- **新译待复核**：515 个新键中 **229 个带 `// 新译 zh`（60）或 `// 新英译`（169）标记**——中文或英文是 tt 新译的，须 Codex 逐项确认；其余 286 个未标记键的中英文均来自 Web `src/i18n.js` 或 Unity 代码原文。

## 2. 改动统计

### 2.1 四处修正（Web 原文为准）

| 键 | 改前 | 改后 | 依据 |
|---|---|---|---|
| `mode.classic` | 经典架次挑战 / Rack Rush Classic | **投篮机挑战 / Rack Rush** | Web `投篮机挑战 → Rack Rush`（i18n.js）；全 UI 显示的都是「投篮机挑战」，表里旧值与显示、与 Web 都不符 |
| `mode.speed100` | 极速100分 / Speed 100 | **百分竞速 / Speed 100** | Web `百分竞速 → Speed 100`；HUD 标题栏、排行榜、HUD 模式卡都显示「百分竞速」 |
| `mode.contest` | 经典三分大赛 / 3PT Contest | **三分大赛 / 3PT Contest** | Web `三分大赛 → 3PT Contest`；全 UI 显示「三分大赛」 |
| `mode.lastshot` | 绝杀时刻 / The Last Shot | 绝杀时刻 / **Clutch Shot** | Web `绝杀时刻 → Clutch Shot` |

### 2.2 新增 515 键（按组）

| 组 | 新增 | 内容来源 |
|---|---|---|
| `spot.*` | 8 | `GameModeRules.cs` 的 5 个架点 + 3 个大战点；中文/英文以 Web `BATTLE_SPOTS`（game-config.js:56-65）与 i18n.js 为准 |
| `cam.*` | 8 | HUD 三处机位名（第一人称/球员跟随/转播视角/环绕视角/正面视角/侧翼视角/过肩视角/视角） |
| `menu.*` | 73 | 主菜单抽屉 + FormalMenu（难度/更衣室/装备工坊/赛场/自建球员） |
| `pause.*` | 20 | `AiBAPausePanelController.cs` 全部文案 |
| `score.*` | 26 | 结算卡：今天**全英文**的标题行与分数行（见 §3.2） |
| `board.*` | 23 | `AiBALeaderboardPanelController.cs` 排行榜 |
| `pano.*` | 9 | `PanoramicCallForBallController.cs` 要球全流程（今天全中文、无英文） |
| `replay.*` | 3 | `AiBAReplayCinemaHud.cs` 回放 |
| `rank.*` | 7 | `VictoryCinematicController.cs` 七档段位名 |
| `post.*` | 4 | `WebParityHudRenderer.cs` 赛后金句（标题 + S/A/B 三档） |
| `hud.*`（新增） | 33 | HUD 提示语、点位行、对战比分、计时、机位等 |
| `venue.short_*` | 7 | 7 大主打球馆简称（NBA 球馆/复古球馆/月球陨石坑/天山鲜花球馆/哈尔的移动城堡/热带雨林球馆/圣诞球馆） |
| `venue.desc_*` | 7 | FormalMenu :844-850 的 7 条球馆描述 |
| `gear.*` | 56 | 装备工坊：5 分类 + 6 属性 + 7 加成词 + 10 风味词 + 28 件装备名 |
| `locker.*` | 61 | 自建球员：8 球衣配色 + 4 肤色 + 4 发色 + 3 上衣（+描述）+ 8 发型 + 5 头部（+描述）+ 4 投篮模板 ×5 字段 |
| `roster.*` | 39 | 球员册：N-24 三件套 + 16 名经典球员简介与投篮标签 + 5 封面传奇（标签 + 封面传奇前缀） |
| `onboard.*` | 11 | `AiBAModeInfoAndOnboardUI.cs` 模式卡与引导语 |
| `pregame.*` | 47 | `AiBAPregameCardController.cs` 赛前卡：对位介绍、6 条垃圾话、选对手、规则说明 |
| `share.*` | 21 | `ShareCardPosterGenerator.cs` 战报海报：7 称号 + 5 维度 + 文案 |
| `guide.*` | 17 | `VisionGuideController.cs` 体感引导（摄像头/校准/蓄力/出手区） |
| `phase.*` | 13 | `LastShotPhase` 13 个枚举值（HUD 标题栏今天直接显示枚举英文名） |
| `lastshot.*` | 10 | 5 个绝杀剧本的标题 + 副标题（`LastShotSession.cs:217-235`） |
| `pops.*` | 2 | `WebParityMatchPopsController.cs` 赛点横幅 |
| `intro.*` | 2 | `BootShotIntroController.cs` 开场引导 |
| `export.*` | 7 | `ReplayOverlayCompositor.cs` 视频导出报错（今天全英文） |
| `practice.*` | 1 | `practice.timer`（「热身」，Web 有 `热身 → Warm-up`；见 §4.3） |
| **合计** | **515** | |

### 2.3 翻译来源口径（每键可查）

- **Web `src/i18n.js` 有的**：中文取 DICT 的 key、英文取 DICT 的 value（原样）。共核对约 200 条中文串，命中约 130 条；gear/locker/roster 大量条目都在 Web（它们是 Web `src/avatar-customizer.js`、`src/config.js`、`src/data/*` 的移植）。
- **代码里已有 zh/en 对的**：照抄代码原文（英文全大写照抄，如 `GAME PAUSED`、`RACK RUSH` 的键内英文保持原样，不做大小写美容）。
- **只有一侧的**：缺的一侧由 tt 新译，文件内标 `// 新译 zh` 或 `// 新英译`，本报告 §6 列出待 Codex 确认的清单口径。
- **英文以 Web 原文为准**：凡 Web 与代码英文不一致，取 Web（如 `talk_3`、`talk_5`、模式名、排行榜表头等，见 §5）。

## 3. 核心发现

### 3.1 「Top of Key」溯源（任务点名的问题）

- 源头在 `GameModeRules.cs`：`ThreePointSpots.All`（:86-92）与 `PercentBattleSpots.All`（:48-53）的 5/8 个点位 Label 全是英文：`Left Corner / Left Wing / Top of Key / Right Wing / Right Corner`（大战另有 `Left Deep 5PT / Right Deep 5PT / Halfcourt 10PT`）。
- 同一套英文还出现在 `PanoramicArcController.ZoneLabel()`（:148-156，按角度返回 `Left Corner / Left Wing / Top of Key / Right Wing / Right Corner`）。
- 显示链：`ClassicRackRush.cs:159-161` 全景模式 `ActiveSpotLabel = ZoneLabel()`；其余模式走 `ThreePointSpots.LabelFor()` / `PercentBattleSpots.Get().Label`。
- **Web 的正解**：`src/i18n.js:404` 弧顶 → `Top of arc`（不是 `Top of Key`）；`src/data/game-config.js:56-65` BATTLE_SPOTS 五点中文是 左底角 / 左侧 45° / 弧顶 / 右侧 45° / 右底角，深远点是 左彩球点 / 右彩球点，中场是 `中场 LOGO 超远`（`HALFCOURT.n`，game-config.js:27）。
- **键**：`spot.*` 8 键已补（`spot.top = 弧顶 / Top of arc`）。注意：EN 模式下点位名将从 `Top of Key` 变为 Web 的 `Top of arc`（见 §5）。
- 另：`WebParityHudRenderer.cs:778-786` 已有一套点位 id→中文映射（弧顶/左侧底角/右侧底角/左侧 45°/右侧 45°/中场 logo），接线时应统一改走 `T("spot.*")`，不要留两套映射。

### 3.2 结算卡今天是全英文（最大的残余英文簇）

`TrainingGymHudPlaceholder.cs:384-414` 的结算标题与分数行**没有任何语言分支**，中英文模式下都显示英文：`RANK {rank} · 100 PTS CLEAR! / BATTLE VICTORY! / CPU REACHED 100 / CONTEST WINNER / GAME WINNER! / PASS INTERCEPTED / TIE GAME · OVERTIME / BUZZER EXPIRED / LAST SHOT COMPLETE / LEVEL CLEAR / RUN COMPLETE`，以及 `Best: … PTS · Score synced.`、`Final Score: YOU … : … CPU (…s)`、`Made: … / … (…%)`、`Replay Shot`、`Retry Score Sync`、`Last Shot complete`。已全部补 `score.*` 键（中文为新译，标 `// 新译 zh`）。

### 3.3 架构发现：表在，但 UI 基本不用 `T(key)`

- 10 个 UI 文件里只有 `PracticeWarmupFlowController.cs:287` 一处调 `T(key)`（TT-06 的 `Localize(key, fallback)` 设计）。
- 主导机制是各文件自带的内联 zh/en 对：`AiBAFormalMenuController.cs:104-105` 的 `L(zh, en)`、`AiBALeaderboardPanelController.cs:69` 与 `AiBAPausePanelController.cs:62` 的 `Zh` 布尔、`TrainingGymHudPlaceholder.cs` 的 `AiBALocalization.Current` 三元、`AiBAPregameCardController.cs` 的 `L(zh, en)`。
- **后果**：表从 61 键扩到 576 键只是第一步；不把调用点换成 `T(key)`，界面一个字都不会变。接线工作量在各文件主人手里（见 §7）。另有两处今天**绕过表**的显示：`PracticeWarmupRules.cs:43` 的 `TimerZh = "热身"` 被 `TimerDisplayText` 直接返回（未走 `Localize`，且 Rules 文件里没有 `TimerKey` 常量）；`TrainingGymHudPlaceholder.cs:200` 直接显示 `LastShotPhase` 枚举名（`LivePlay`、`CatchAndShoot`……），已补 `phase.*` 13 键，需调用点做枚举→键映射。

### 3.4 模式名有三套中文（需统一）

- Speed100：表旧值「极速100分」／HUD 与排行榜「百分竞速」／Web「百分竞速」。已按 Web 统一为「百分竞速」；`AiBAFormalMenuController.cs:913` 的「极速100分」需随接线统一。
- Rack Rush：表旧值「经典架次挑战」／菜单与 HUD「投篮机挑战」／排行榜行「投篮机闯关」。已按 Web 统一为「投篮机挑战」；排行榜行名因字面不同另立 `board.mode_rackrush`（「投篮机闯关」）。
- 绝杀时刻英文三 variant：FormalMenu :931 `The Last Shot`、:918 `LAST SHOT 5v5`、Web `Clutch Shot`。键取 Web 的 `Clutch Shot`。
- 「自由练习」与「全景投篮」在 Web i18n.js 里查无条目，键沿用代码原文（中文）与代码英文（`Free Practice` / `Panoramic 360`），未标新译（它们是既有显示文本，不是新译）。

### 3.5 其它核实过的点

- `RackRushSession.cs` 已搬到 `UnityProject/Assets/AiBA/Bootstrap/RackRushSession.cs`（6,676 字节，旧 `Gameplay/` 路径不存在）；该文件无任何字面量（会话类）。
- `WebExactMainMenuDrawer.cs:206`：练习卡片的 mode id 写的是 `"contest"`（疑似从三分卡片复制粘贴遗留），未改（不是 tt 的文件），请 Codex 确认。
- `venue.short_*` 与 `venue.desc_*` 的 7 个球馆与 15 个 `venue.*` 键的对应关系未在代码里明确（选择器只列 7 个主打球馆，顺序见 `WebParityHudRenderer.cs:792-798`），接线时由 Codex 确认映射。
- 赛后金句的 Web 来源未定位：`WebParityHudRenderer.cs:546-548` 的三句（`手感发烫，今晚这座球馆属于你。` 等）不在 `src/i18n.js`、不在 `src/data/dialogue.js`，Web 侧来源未找到（疑似 recorder.js）；按代码原文补 `post.*` 键，英文新译。
- `AiBAPausePanelController.cs:127` 的进度行含富文本标签（`<b><color=#FFD23F>`），`pause.progress` 键值原样保留了标签。
- `HotHandAndHeroMoments.cs:63-72` 已在用 `hero.*` 键（表是通的，接线范例）。

## 4. 扫描范围（32 个文件，全部提过字面量）

| 文件 | 大小 | 结论 |
|---|---|---|
| `Presentation/TrainingGymHudPlaceholder.cs` | 36,385 | 主 HUD + 结算卡；残余英文最大头（§3.2） |
| `Presentation/WebExactMainMenuDrawer.cs` | 28,653 | 主菜单抽屉 |
| `Presentation/WebParityHudRenderer.cs` | 42,222 | HUD 渲染器 + 赛后金句 + 球馆选择器 |
| `Presentation/AiBAFormalMenuController.cs` | 55,351 | 正式菜单：难度/更衣室/装备工坊/赛场/自建球员 |
| `Presentation/AiBALeaderboardPanelController.cs` | 29,019 | 排行榜 |
| `Presentation/AiBAPausePanelController.cs` | 17,063 | 暂停面板 |
| `Presentation/AiBAReplayCinemaHud.cs` | 7,785 | 回放 |
| `Presentation/VictoryCinematicController.cs` | 7,754 | 段位结算 |
| `Presentation/PracticeWarmupFlowController.cs` | 11,479 | 热身流程（已用 `T(key)`，TT-06） |
| `Presentation/PanoramicCallForBallController.cs` | 23,881 | 全景要球（全中文） |
| `Presentation/AiBAGearEquipController.cs` | 50,441 | 装备工坊 28 件 |
| `Presentation/AiBALocker3DPreviewRig.cs` | 32,515 | 自建球员选项库 |
| `Presentation/LockerRoomCustomizer.cs` | 3,545 | 8 个球鞋配色（专有名词，见 §6.4） |
| `Presentation/AiBAModeInfoAndOnboardUI.cs` | 26,072 | 模式卡 + 引导 |
| `Presentation/AiBAPregameCardController.cs` | 39,776 | 赛前卡 + 选对手 + 规则 |
| `Presentation/WebParityMatchPopsController.cs` | 40,870 | 赛点横幅（仅 1 条中文） |
| `Presentation/ShareCardPosterGenerator.cs` | 17,040 | 战报海报 |
| `Presentation/VisionGuideController.cs` | 23,645 | 体感引导 |
| `Presentation/BootShotIntroController.cs` | 12,665 | 开场引导 |
| `Presentation/ReplayOverlayCompositor.cs` | 13,770 | 视频导出报错（全英文） |
| `Presentation/PlayerArcPowerMeter.cs` | 12,373 | 无字面量 |
| `Presentation/PlayerRosterSwitcher.cs` | 4,663 | 名单标签（专有名词，见 §6.4） |
| `Presentation/RackRushAssistantVisual.cs` | 6,919 | 仅骨骼名与开发日志 |
| `Presentation/ArenaBillboardAndBeamShowController.cs` | 37,987 | 仅内部 id 与 shader 参数 |
| `Presentation/ArenaShowFeedbackController.cs` | 12,237 | 仅内部 id |
| `Presentation/HeroMomentScreenFxController.cs` | 33,460 | 仅内部 id |
| `Presentation/VenueCrowdReactionController.cs` | 8,929 | 无字面量 |
| `Presentation/PercentBattleOpponentVisualController.cs` | 28,870 | 仅 `Durant`（专有名词） |
| `Presentation/BallRackStockVisual.cs` | 7,293 | 仅内部 id |
| `Presentation/AiBAGlassUiKit.cs` | 8,324 | 无字面量 |
| `Presentation/VenueRunProgress.cs` | 1,902 | 无字面量 |
| `Presentation/MenuCoverVideoPlayer.cs` | 2,888 | 无字面量 |
| `Gameplay/GameModeRules.cs` | 3,935 | **点位 Label 源头**（§3.1） |
| `Gameplay/PanoramicArcController.cs` | 6,180 | `ZoneLabel()` 英文点位名（§3.1） |
| `Gameplay/ClassicRackRush.cs` | 37,779 | 仅 2 条内部字符串 |
| `Gameplay/LastShotSession.cs` | 24,185 | 5 个绝杀剧本标题/副标题 + `LastShotPhase` 枚举 |
| `Gameplay/LastShotRules.cs` | 8,324 | 仅 2 条英文异常信息（开发侧） |
| `Gameplay/LastShotTmacCampaign.cs` | 13,235 | 无显示文案 |
| `Gameplay/LastShotChoreographyData.cs` | 12,278 | 仅内部 id |
| `Gameplay/LastShotContest.cs` | 3,978 | 无中文串 |
| `Gameplay/HotHandAndHeroMoments.cs` | 3,253 | 已在用 `hero.*` 键 |
| `Gameplay/PracticeWarmupRules.cs` | 3,499 | 热身文案源头（含 `TimerZh`，见 §3.3） |
| `Gameplay/LegendRosterCatalog.cs` | 8,954 | 球员册（简介与投篮标签） |
| `Gameplay/ILastShotLiveController.cs` | 1,799 | 无字面量 |
| `Bootstrap/RackRushSession.cs` | 6,676 | 无字面量 |
| `Bootstrap/TrainingGymRackRushDriver.cs` | 18,958 | 无点位/文案定义 |
| Web `src/i18n.js` | 92,992 | 翻译权威来源（DICT 约 200 条中文串逐条核对） |
| Web `src/data/game-config.js` | — | `BATTLE_SPOTS` / `HALFCOURT.n`（§3.1） |
| Web `src/data/dialogue.js` | 2,355 | 仅中文台词库（TT-12 的源，不属本次接线范围） |

未扫（见 §8）：以视觉特效为主的 Presentation 文件（圣诞/雨林/天山/月球/城堡/球场氛围、灯光、粒子、纹理等约 40 个）及少量规则/物理/音频文件；它们按文件名与结构判断不含 UI 文案，建议接线时由 Codex/AGY 顺带确认。

## 5. EN 模式下显示将变化的键（Web 原文优先导致）

按任务口径「英文是 Web 原文」，以下键的英文与代码当前英文**不一致**，接线后 EN 显示会变（中文显示不变或按表修正）。Codex 复核时重点看这张表：

| 键 | 代码当前英文 | 键的英文（Web） |
|---|---|---|
| `spot.top` | `Top of Key` | `Top of arc` |
| `mode.classic` | `Rack Rush Classic` | `Rack Rush`（中文同步改为「投篮机挑战」） |
| `mode.lastshot` | `The Last Shot` | `Clutch Shot` |
| `cam.broadcast` | 代码两处写「广播视角」 | 键中文取 Web「转播视角」/ `Broadcast cam` |
| `menu.difficulty*` | `DIFFICULTY / ROOKIE / ALL-STAR / HALL OF FAME` | `Choose difficulty / Rookie / All-Star / Hall of Fame` |
| `menu.jersey_color` 等 12 个更衣室标签 | `JERSEY COLOR / TOP STYLE / SHOT TEMPLATE / HEAD LOOK / SKIN TONE / HAIR / HAIR COLOR / SNEAKERS / SPEED / AIM / ARC / OVR` | `Jersey colors / Top style / Shot template / Headwear / Skin tone / Hair / Hair color / Shoes / Shot speed / Aim / Arc / Overall` |
| `menu.no_gear` / `menu.set_active` | `NO GEAR / EMPTY`、`SET` | `Not equipped`、`Active` |
| `menu.select_court` / `menu.custom_player` / `menu.confirm_starter` | `SELECT COURT`、`CUSTOM PLAYER BUILDER`、`CONFIRM STARTER ›` | `Choose court`、`Custom Player Workshop`、`Confirm starter ›` |
| `menu.reset_defaults` / `menu.reset` | `RESET DEFAULTS` / `RESET` | `Reset to default`（Web 的「恢复默认」条目） |
| `menu.back` / `menu.change` / `menu.open` / `menu.not_created` / `menu.now` / `menu.save_look` / `menu.look_saved` / `menu.locker_top` / `menu.locker_head` / `menu.locker_number` / `menu.locker_title` / `menu.gear_lab` | 全大写形式 | Web/句首大写形式（`Back`、`Change ›`、`Open ›`、`Not created`、`Current`、`Save look`、`Look saved`、`Top`、`Head`、`Number`、`Pre-game locker room`、`Gear Lab`） |
| `pregame.talk_3` | `Go home and train ten more years, block boy.` | `Go home and practice ten more years, blockhead.` |
| `pregame.talk_5` | `Hear the crowd chanting my name?` | `Hear whose name they're chanting?` |
| `pregame.random_one` / `pregame.random_23` | `One random rival every run` / `2-3 random rivals every run` | `A random rival from the pool each game` / `2–3 random rivals each game` |
| `pregame.order_live` | `Shooting order is drawn at random · rivals shoot live` | `Shooting order drawn at random · opponent plays live` |
| `board.*` 表头类 | `GLOBAL LEADERBOARD / ALL TIME / TODAY / PLAYER / MAKES / QUEUED OFFLINE / AWAITING GLOBAL RANK / 3PT CONTEST CLOUD BOARD COMING SOON / TOUCH` 等全大写 | Web 句首大写（`Global leaderboard / Global all-time / Today / Player / Makes / Queued offline / Waiting for global rank / 3PT cloud board coming soon / Touch`） |
| `score.made_label` | `MADE` | `Makes`（Web 的「命中」条目） |
| `gear.stat_cost` / `gear.stat_recovery` | `COST` / `RECOVERY` | `Efficiency` / `Regen`（Web） |
| `rank.*` | `LEGENDARY · 传奇` 等中英混排 | 字母与名拆开：段位字母不变 + `T("rank.*")` |
| 双语混排字面量（`命中 MADE`、`得分 PTS`、`百分竞速 · SPEED 100` 等约 20 处） | 中英同时显示 | 接线后单语显示（中文模式只显中文，英文模式只显英文） |

## 6. 仍残留的硬编码英文清单（交给各文件主人）

**说明**：tt 只改了 `AiBALocalization.cs`，以下文件一行未动。每一项的「建议键」都已在表里，接线即把字面量换成 `T("键")`（带 `{0}` 的用 `string.Format(T("键"), …)`；`L(zh, en)` 的调用点直接换成 `T("键")`）。

### 6.1 点位名（源头文件，最高优先）

| 文件:行 | 原文 | 建议键 |
|---|---|---|
| `Gameplay/GameModeRules.cs:48-53` | `PercentBattleSpots.All` 8 个 Label（`Left Corner / Left Wing / Top of Key / Right Wing / Right Corner / Left Deep 5PT / Right Deep 5PT / Halfcourt 10PT`） | `spot.left_corner / spot.left_wing / spot.top / spot.right_wing / spot.right_corner / spot.left_deep / spot.right_deep / spot.halfcourt`（Label 字段改为 `T("spot.*")` 或调用点映射） |
| `Gameplay/GameModeRules.cs:86-92` | `ThreePointSpots.All` 5 个 Label（同上前 5 个） | 同上 |
| `Gameplay/PanoramicArcController.cs:148-156` | `ZoneLabel()` 返回的 5 个英文点位名 | 同上 |
| `Gameplay/LastShotSession.cs:200`（标题栏） | `{Phase} · {clock}s` 直接显示 `LastShotPhase` 枚举英文名 | `phase.*`（调用点做枚举→键映射） |

### 6.2 主 HUD 与结算卡（`Presentation/TrainingGymHudPlaceholder.cs`）

| 行 | 原文 | 建议键 |
|---|---|---|
| :182-190 | 标题栏 7 行（`百分竞速 · SPEED 100` / `百分大战 · BATTLE` / `三分大赛 · {spot}/5` / `自由练习 · PRACTICE` / `全景投篮 · {angle}°` / `绝杀时刻 · LAST SHOT` / `投篮机挑战 · 第 {level} 关`） | `mode.*` + `hud.level_suffix`（去掉后缀的英文部分） |
| :188 | `{ActiveChallengeTitle} · {Home}:{Away}` | `lastshot.title_*` |
| :194 | `目标 {levelTarget} 分 · 3/4 分球` | `hud.target` |
| :195-198 | `{SpotLabel} · {Points} 分` + ` · 10分开放!` / ` · {Attempts}/25` / ` · 连中 {streak}` / ` · 增益 {Gain}x` | `hud.spot_open` / —（纯数字，无键）/ `hud.spot_streak` / `hud.spot_gain` |
| :200 | `{Phase} · {clock:F2}s` | `phase.*` |
| :201 | `5v5 关键球绝杀` | `hud.lastshot_5v5` |
| :202 | `本关 {levelScore} / {levelTarget} 分` | `hud.level_score` |
| :205 | `FREE`（自由练习/全景计时位） | `hud.timer_free` |
| :214 | `命中 MADE` / `得分 PTS` | `score.made_label` / `score.pts_label` |
| :217 | `弧顶`（session 为空时的默认值） | `spot.top` |
| :220-223 | 机位名 `第一人称 / 广播视角 / 过肩视角 / 视角` | `cam.first_person / cam.broadcast / cam.over_shoulder / cam.default` |
| :227-235 | 底部提示 6 条（传球被断/横移要球/按住蓄力/等待供球/蓄力%/双手举入黄框） | `hud.intercepted / hud.guide_move / hud.guide_charge / hud.waiting_ball / hud.charging / hud.guide_yellow` |
| :266 | `切换点位` | `hud.next_spot`（既有键） |
| :272 | `🔥 中场10分` | `hud.halfcourt_10` |
| :277 | `0° 归零` | `hud.reset_angle` |
| :295 | `剧本 {i}/5` | `hud.script` |
| :384-393 | 结算标题 13 种（§3.2 全英文） | `score.head_*` + `score.rank_line` |
| :397-414 | `Best: … PTS · Score synced.` / `Score: … PTS · Time: …s` / `Final Score: YOU … : … CPU (…s)` / `Score: … / 34 PTS (Target …)` / `Final Score: … : … · …s` / `Last Shot complete` / `Final Score: … PTS (Target …)` / `Made: … / … (…%)` | `score.best / score.summary_line / score.final / score.summary_target / score.final_lastshot / score.last_shot_done / score.final_target / score.made_line` |
| :417 | `Replay Shot` | `score.replay_shot` |
| :426 | `Retry Score Sync` | `score.retry_sync` |
| :428 | `再来一局` | `hud.retry`（既有键） |
| :434 | `返回封面` | `menu.back_home` |
| :437-441 | 模式卡 `SPEED 100 · 百分竞速` 等 5 行（中英混排） | `mode.*` |
| :462-470 | 模式名 7 行（含 :465 `练习模式`） | `mode.*`（`:465` 用 `hud.practice_alt`，并建议统一为 `mode.practice` 的「自由练习」） |
| :476-477 | `你 {you} : {opp} 对手` / `YOU {you} : {opp} RIVAL` | `hud.battle_line` |
| :480 | `热身中` / `WARMING UP` | `hud.warmup` |
| :482-483 | `命中 {Makes}/{Attempts} · {SpotLabel}` / `MADE …` | `hud.made_spot` |
| :484-487 | `{total} 分 · {timer} 秒` / `{total} 分 · L{level}` | `hud.score_pts` / `hud.score_level` |
| :491-498 | 机位列表 6 项（`第一人称/1ST PERSON`、`球员跟随/FOLLOW CAM`、`转播视角/BROADCAST`、`环绕视角/ORBIT`、`正面视角/FRONT`、`侧翼视角/SIDE CLEAR`） | `cam.*` |

### 6.3 主菜单与 HUD 渲染器

**`Presentation/WebExactMainMenuDrawer.cs`**：:74 `静音/声音` → `menu.mute/menu.sound`；:77 `中/EN` → `menu.language_toggle`；:80 `球馆` → `menu.venue`；:86 `球员` → `menu.player`；:104 `aiBA 百分大战` → `menu.title`；:112 slogan → `menu.slogan`；:126 `PLAYER` → `menu.player`；:128 `取个球场名` → `menu.enter_nickname`；:133 `昵称` → `menu.nickname`；:144 `上场` → `menu.start`；:167 `街机闯关` → `menu.tag_arcade`；:169 `投篮机挑战` → `mode.classic`；:171 描述 → `menu.mode_rackrush_desc`；:180 `RACK RUSH` → `mode.classic`；:182 `开始闯关 »` → `menu.start_challenge`；:192 `PERCENT/百分大战/先到 100` → `mode.battle/board.sub_first_to_100`；:195 `CLASSIC/三分大赛/70 秒挑战` → `mode.contest/menu.tag_70s`；:200 `DAILY/绝杀时刻/每天一次` → `mode.lastshot/board.sub_daily`；:204 `PRACTICE/自由练习/五点热身` → `mode.practice/menu.tag_warmup`；:215-221 `PANORAMIC · 云台环绕/全景投篮` → `mode.panoramic`；:223 手机云台说明 → `menu.pano_hint`；:235/241/243 `GLOBAL 全球排行榜 >` → `board.title`。

**`Presentation/WebParityHudRenderer.cs`**：:181-183 `你 {my} / VS / {opp} 对手` → `hud.battle_you/hud.battle_rival`；:278 `★ 英雄时刻 HERO BALL` → `hud.hero_ball`；:302 机位 `第一人称/1P、广播视角/TV、3P` → `cam.*`（`1P/TV/3P` 为缩写显示，无键，见 §6.4）；:309 `静/音` 单字开关（见 §6.4）；:394 `落后 {diff} 分/平分 · 绝杀一投/反超领先！` → `hud.behind/hud.tied/hud.lead`；:498 `RANK {rankLetter} · {rankTitle}` → `score.rank_line`；:507 `命中 MADE/命中率 FG%/最高连中` → `score.made_label/hud.accuracy（既有）/hud.best_streak`；:546 `POST GAME CODE` → `post.title`；:547-548 三句金句 → `post.s/post.a/post.b`；:613 slogan → `menu.slogan`；:624-641 模式卡 → 同抽屉（`menu.*` + `mode.*`，:626 短描述用 `menu.mode_rackrush_desc_short`）；:665-666 `PANORAMIC · 云台环绕/全景投篮 · 自由走位` → `mode.panoramic/menu.pano_free`；:672 `自由练习` → `mode.practice`；:727 `选择主打球馆 (7 大球场)` → `hud.venue_pick`；:729 `完成` → `hud.done`；:778-786 点位 id 映射 → `spot.*`；:792-798 7 球馆简称 → `venue.short_*`。

### 6.4 其余文件（按文件列）

- **`AiBAFormalMenuController.cs`**：全部 `L(zh, en)` 换 `T("键")`——:243 难度 → `menu.difficulty`；:247-249 三档难度名+描述 → `menu.difficulty_*/menu.diff_*_desc`；:278/:352 更衣室标题 → `menu.locker_title`；:282/:296/:319 `更换 ›` → `menu.change`；:289/:690 装备工坊 → `menu.gear_lab`；:291/:733 `未装备` → `menu.no_gear`；:315 `赛场 COURT` → `menu.court_section`；:317 `NBA 球馆` → `venue.short_indoor`；:353 阵容提示 → `menu.locker_hint`；:368 `当前` → `menu.now`；:376/:433 `自建球员工坊` → `menu.custom_player`；:378 `未创建` → `menu.not_created`；:381 `进入 ›` → `menu.open`；:417 `确认上场 ›` → `menu.confirm_starter`；:435 拖动提示 → `menu.drag_orbit`；:455 `复位` → `menu.reset`；:458 双击复位 → `menu.drag_reset`；:465-468 五项属性 → `menu.shot_speed/menu.aim/menu.sweet_zone/menu.arc/menu.overall`；:470 `上衣/头部` → `menu.locker_top/menu.locker_head`；:484 `昵称` → `menu.nickname`；:486 `号码` → `menu.locker_number`；:506 `球衣配色` → `menu.jersey_color`；:513 `上衣款式` → `menu.top_style`；:520 `投篮模板` → `menu.shot_template`；:528 `头部造型` → `menu.head_look`；:535 `肤色` → `menu.skin_tone`；:542 `发型` → `menu.hair`；:549 `发色` → `menu.hair_color`；:556 `球鞋配色` → `menu.sneakers`；:565-566 工坊说明 → `menu.gear_note`；:571 `保存外观` → `menu.save_look`；:574 `外观已保存` → `menu.look_saved`；:577 `恢复默认` → `menu.reset`；:582 `返回` → `menu.back`；:691-692 工坊提示 → `menu.gear_hint`；:697 `未装备 · 无加成` → `menu.no_gear_bonus`；:761 `生效中` → `menu.active_status`；:762 `生效` → `menu.set_active`；:771-772 精力说明 → `menu.stamina_note`；:776/:838 `‹ 返回难度` → `menu.back_difficulty`；:788-793 六项属性（投速/准星/关键/精力/节能/回复）→ `gear.stat_*`；:801 `选择赛场` → `menu.select_court`；:802 场景说明 → `menu.court_note`；:844-850 七条球馆描述 → `venue.desc_*`；:893 `Bench` → `menu.bench`；:896 `标准出手` → `menu.shot_standard`；:913-919 模式名 → `mode.*`（修正后）；:921 `开始 {mode} »` → `menu.start_mode`；:926-932 英文模式名 → `mode.*` 英文（注意 §5 的 `Rack Rush` 与 `Clutch Shot` 变化）。
- **`AiBALeaderboardPanelController.cs`**：:58-62 五行模式行 → `mode.*` + `board.mode_rackrush/board.sub_*/board.metric_*`；:108/:159 `全球排行榜` → `board.title`；:165-166 总榜/今日榜 → `board.all_time/board.today`；:183 `返回封面` → `menu.back_home`；:200 今日全球记录/全球总榜 → `board.today_global/board.all_time`；:217 `玩家` → `board.player`；:219 `命中` → `board.made`；:227 云端榜稍后接入 → `board.coming_soon`；:268/:442 `未命名球员` → `board.unnamed`；:298 `已进入离线队列` → `board.offline_queued`；:299 自动补交 → `board.auto_retry`；:305 全球排名 → `board.global_rank`；:312 `等待全球排名` → `board.awaiting_rank`；:320 `GLOBAL RANK` → `board.global_rank`（同键）；:450-451 难度名 → `menu.difficulty_*`；:452 `触屏控制` → `board.touch`。
- **`AiBAPausePanelController.cs`**：:104 标题 → `pause.title`；:127 进度 → `pause.progress`；:133 提示 → `pause.hint`；:138 `视角 · ` → `pause.camera`；:142 `声音 · ` → `pause.sound`、`开启声音/静音` → `menu.unmute/menu.mute`；:148 `▶ 继续比赛` → `pause.resume`；:156/:202 `⚙ 游戏设置` → `pause.settings`；:164 `↻ 重开当前模式` → `pause.restart`；:172 `⌂ 返回首页` → `pause.home`；:199 `暂停中 · 比赛时钟已冻结` → `pause.frozen`；:208 `视角机位：` → `pause.camera_label`；:213 `游戏声音：/已静音/开启中` → `pause.audio_label/pause.muted/pause.audio_on`；:220 帧率上限 → `pause.fps`；:230 `渲染分辨率：/省电 75%/高清 100%` → `pause.resolution/pause.eco/pause.native`；:240 界面语言 → `pause.language`；:245 `恢复默认设置` → `menu.reset_defaults`；:255 `← 返回暂停菜单` → `pause.back`。
- **`AiBAReplayCinemaHud.cs`**：:12 `机位 1 · 侧翼跟踪` → `replay.cam`；:104-105 `● REPLAY 精彩回放` → `replay.title`；:149-150 `跳过 ≫` → `replay.skip`。
- **`VictoryCinematicController.cs`**：:52-58 七档 `S+ LEGENDARY · 传奇` 等 → `rank.*`（字母保留，名换 `T("rank.*")`）。
- **`PanoramicCallForBallController.cs`**：:5/:14 `要球` → `pano.call`；:258 `要球 →` → `pano.call_button`；:569 `接球中` → `pano.catching`；:571 → `pano.set_ready`；:576 → `pano.not_ready`；:578 → `pano.raise_hand`；:579 → `pano.move_call`；:584 → `pano.tap_call` / `pano.stop_first`。
- **`PracticeWarmupFlowController.cs`**：已用 `practice.*`；:90 `热身`（计时位）→ 新键 `practice.timer`（`TimerDisplayText` 今天直接返回 `TimerZh`，未走 `Localize`）。
- **`AiBAGearEquipController.cs`**：:107-111 五分类 → `gear.cat_*`；:123-124 六属性 → `gear.stat_*`；:198 `未装备` → `menu.no_gear`；:477-524 28 件装备名 → `gear.item_*`，加成描述由 `gear.bonus_*` + `gear.flavor_*` + 数值拼装（不要再把整句写死）。
- **`AiBALocker3DPreviewRig.cs`**：:25/:202/:266 `自建球员` → `locker.custom_player`；:108-115 8 球衣配色 → `locker.jersey_*`；:120-123 4 肤色 → `locker.skin_*`；:128-131 4 发色 → `locker.haircolor_*`；:136-138 3 上衣+描述 → `locker.top_*`；:143-150 8 发型 → `locker.hair_*`；:155-159 5 头部+描述 → `locker.head_*`；:164-167 4 投篮模板（名/单字/描述/称号/弧线名）→ `locker.shot_*`。
- **`AiBAModeInfoAndOnboardUI.cs`**：:212 `返回封面` → `menu.back_home`；:226 `百分大战 100` → `onboard.battle_title`；:227 `开始百分大战` → `onboard.start_battle`；:244 `RACK RUSH · 投篮机挑战` → `mode.classic`；:245 `选择投篮机玩法` → `onboard.rackrush_pick`；:262 `每日挑战 · 绝杀时刻` → `onboard.daily_title`；:263 `进入今日挑战` → `onboard.enter_daily`；:280 `全景投篮 · 云台环绕` → `onboard.pano_title`；:281 `进入全景投篮` → `onboard.enter_pano`；:300 `三分挑战` → `onboard.contest_title`；:301 `开始三分挑战` → `onboard.start_contest`；:348 `按住屏幕蓄力 · 松开出手` → `onboard.hint_charge`；:370 `投篮机连续供球 · 跟上节奏连续出手` → `onboard.hint_rackrush`。
- **`AiBAPregameCardController.cs`**：:12/:688 `对位介绍` → `pregame.card_intro`；:40-51 6 条垃圾话 → `pregame.talk_1..6`；:137 `最多指定 3 名对手` → `pregame.max_rivals`；:156 `对手已锁定/已切回随机对手` → `pregame.rivals_locked/pregame.back_random`；:354 `随机对手` → `pregame.random_rival`；:358-364 随机/已指定描述 → `pregame.random_one/pregame.random_23/pregame.picked_1v1/pregame.picked_n/pregame.picked_3`；:368 `换对手 ›` → `pregame.change_rival`；:400 `选择对手` → `pregame.pick_rival`；:402-404 选对手说明 → `pregame.pick_battle/pregame.pick_contest`；:420 `对手 {i+1}` → `pregame.rival_n`；:423 `随机` → `pregame.random`；:451 `确认对手` → `pregame.confirm_rival`；:456 `全部随机` → `pregame.all_random`；:458 `返回设置` → `pregame.back_settings`；:492 `你的球员` → `pregame.your_player`；:519/:535 先到 → `pregame.first_to_win/pregame.first_to`；:547 `三分能力` → `pregame.rating_3pt`；:549 `投速` → `menu.shot_speed`；:551 `甜区` → `pregame.sweet_zone`；:561 `篮球可碰撞` → `pregame.ball_collide`；:577 `查看完整规则` → `pregame.view_rules`；:585-595 四条规则 → `pregame.rule_meter/pregame.rule_meter_n/pregame.rule_battle/pregame.rule_spots/pregame.rule_collide`；:616 `开战!` → `pregame.start_battle`；:691 像素之夜 → `pregame.pixel_night`；:695 抽签直播 → `pregame.order_live`；:713 `出手顺序 · 随机抽签` → `pregame.order_draw`；:727 `你` → `pregame.you`；:737 `热身练习 (3球)` → `pregame.warmup`；:743 `直接开赛 →` → `pregame.start_now`；:761 `你 (YOU)  #号` → `pregame.you_line`；:767 `三分能力 {Rating}` → `pregame.rating_3pt_n`；:770 `{DisplayName} · {ShotProfile.Label} · 弧线 {Arc}%` 中的 `弧线` → `menu.arc`。
- **`WebParityMatchPopsController.cs`**：:476 `MATCH POINT PHASE` → `pops.match_point`；:477-478 `FINAL RUN / 最后冲刺` → `pops.final_run`。另：Toast 文案是外部传入的 `toastText` 变量，本次未定位其来源，请主人确认。
- **`ShareCardPosterGenerator.cs`**：:29-34 7 个称号 → `share.title_*`；:132 `aiBA 百分大战` → `menu.title`；:135 `{ModeTitle} · {VenueName}` → `mode.*` + `venue.*` 拼装；:143 `RANK {RankLetter} · {RankTitle}` → `score.rank_line`；:147-151 5 个维度 → `share.stat_*`；:155 `射手身份` → `share.shooter_id`；:156 `投篮命中` → `share.makes`；:157 `最高连中` → `hud.best_streak`；:158 `官方认证` → `share.official`、`1080×1920 战报` → `share.poster_size`；:164 `本场称号 · 「{stTitle}」` → `share.title_line`；:167 `下一场，换你接管最后一投。` → `share.next_game`；:171 `战报已生成 · 1080×1920 PNG` → `share.generated`；:172 `战报已保存 ({file}) · 发到朋友圈吧!` → `share.saved`；:178 `关闭战报` → `share.close`。
- **`VisionGuideController.cs`**：:81/:347 `Switched to Touch · Hold screen to shoot / 已切回触屏 · 按住屏幕蓄力出手` → `guide.touch_switched`；:148 `Motion Camera` → `guide.motion_camera`；:150/:293/:328/:385 `Use Touch` → `guide.use_touch`；:236 `等待启动…` → `guide.waiting_start`；:237/:318 `摄像头权限未开 / Camera access off` → `guide.cam_off`；:238 `目标脱离画面` → `guide.target_lost`；:239 `举手校准中…` → `guide.calibrating`；:242 `蓄力中 · 保持动作` → `guide.charging`；:243 `已出手!` → `guide.released`；:244 `请举起双手` → `guide.raise_hands`；:265/:323 `打开设置 / Open Settings` → `guide.open_settings`；:320 摄像头帮助句 → `guide.cam_help`；:372 `Release zone` → `guide.release_zone`；:373 `Charge zone` → `guide.charge_zone`；:378 `Uncover camera, show hands, or use Touch.` → `guide.uncover`；:380 `Lift either hand into green.` → `guide.lift_green`；:381 `Hold both hands in yellow.` → `guide.hold_yellow`。
- **`BootShotIntroController.cs`**：:12/:301 `跳过` → `intro.skip`；:287 `按住或点击投出这一球` → `intro.shoot_hint`。
- **`ReplayOverlayCompositor.cs`**：7 条导出报错 → `export.*`（`:43 Replay is unavailable. / :49 Unable to start video export. / :123 Replay frame {i+1} could not be exported. / :139 Video encoder timed out at frame {i+1}. / :154 Audio encoder timed out at frame {i+1}. / :169 Unable to finish the video. / :179 The video took too long to finish.`）。
- **`LastShotSession.cs`**：:217-235 五个剧本标题/副标题 → `lastshot.title_*/lastshot.sub_*`；`LastShotPhase` 13 值 → `phase.*`。
- **`LegendRosterCatalog.cs`**：简介 → `roster.desc_*`；投篮标签 → `roster.shot_*`（`极速出手` 复用 `locker.shot_speed_label`，`标准出手` 复用 `menu.shot_standard`）；封面五星的 `封面传奇 · …` 用 `roster.cover_legend` + `roster.shot_*` 拼装；球员名本身是专有名词，不建键。

### 6.5 故意不建键的（专有名词 / 数据 / 内部串）

- **专有名词**：球鞋配色 8 个（`Bred 23 / Showtime Gold / Tiffany Mint / Triple White / Royal Dubs / Vice Flamingo / Cyber Lime / Stealth Carbon`，`LockerRoomCustomizer.cs`）；球员名（`斯蒂芬·库里` 等、`Durant`、`TigerBro` 默认昵称）；名单切换标签（`Star #30 (Warriors)` 等，`PlayerRosterSwitcher.cs:27-37`）；排行榜演示行假名与分数（`Mamba24 / AirJiang / 三分雨…`，`AiBALeaderboardPanelController.cs:339-389`）；`24 号 · 黑曼巴` 等封面星标签。
- **数据**：`装备工坊 28 件`（件数写死，`AiBAFormalMenuController.cs:293`——件数变了要改代码，建议主人改成数字拼装）；`#{JerseyNumber}`、`{Stars} {Rating} OVR` 中的数字与 `OVR` 缩写；`aiba_*` PlayerPrefs 键；`wave1-` / `Wave-1 avatar`（`AiBAFormalMenuController.cs:894`，建议键 `menu.avatar_wave1`，中文新译，留待主人决定）。
- **缩写/符号**：`1P / TV / 3P`（机位缩写，`WebParityHudRenderer.cs:302`）；`静/音`（单字开关，`:309`）；`SPD / 准 / AIM`（属性缩写，`AiBAFormalMenuController.cs:524`）；`STYLE`（:470 小标题）；`SET`（:262 `✓/SET` 徽章，建议键 `menu.set_badge`，中文取 `✓`）；`Ⅱ` 暂停符、`✓`、`‹`、`›`、`#`、`-`、`—` 等字形；`BAL / MSK / CAP / SUN / FUN`（头部装扮内部代号）。
- **内部串**：骨骼名（`Left / Right / Spine / Arm / ForeArm / Hand`）、shader 参数、GameObject 名、开发日志（`[QD-16]…`、`[QD-17]…`、`[GRK-31]…`）、`LastShotRules.cs:85/:146` 两条英文异常信息（开发侧，不面向玩家）。

## 7. Codex / AGY 接下来要做的事

1. **编译**：在 Mac 上跑 Unity 编译（`AiBALocalization.cs` 只是加表、改 4 个值，无逻辑改动；但 576 键的大表必须过一次编译）。编译/提交/场景挂载/真机验证由 **AGY** 负责（用户 2026-12-07 11:48 决定）。
2. **逐项确认新译**：229 个带 `// 新译 zh`（60）或 `// 新英译`（169）标记的键——中文或英文是 tt 新译的。重点看：`score.*` 23 个键的中文（13 条结算标题等）、`pano.*` 8 个键的英文、`export.*` 7 个键的中文、`phase.*` 13 个键的中文、`gear.*` 35 个键的英文（装备名/加成词/风味词）、`locker.*` 14 个键的英文、`roster.*` 12 个键的英文（11 条非 Web 球员简介 + `cover_legend`）、`post.*` 3 句金句的英文与 1 句中文。确认后把标记去掉（或改掉译法）。
3. **把硬编码串换成 `T(key)` 调用**：按 §6 的清单，逐文件替换。注意三处不只是换字面量：
   - `GameModeRules.cs` 的点位 Label：建议 Label 字段直接存键名（如 `spot.top`），调用点用 `T(label)`，不要留 `ZoneLabel()` 的英文分支；
   - `TrainingGymHudPlaceholder.cs:200` 的 `LastShotPhase` 显示：枚举→`phase.*` 映射；
   - `PracticeWarmupRules.cs`：补 `TimerKey = "practice.timer"` 常量，`TimerDisplayText` 改走 `Localize(TimerKey, TimerZh)`（今天直接返回中文原文）。
   - 模式名统一：`AiBAFormalMenuController.cs:913` 的「极速100分」→ `T("mode.speed100")`（「百分竞速」）；排行榜 `board.mode_rackrush`（「投篮机闯关」）与 `mode.classic`（「投篮机挑战」）是否统一，由 Codex 定。
   - `venue.short_*` 与 15 个 `venue.*` 的映射确认（§3.5）。
   - `WebParityHudRenderer.cs:778-786` 的点位 id 映射改走 `T("spot.*")`，删掉第二套映射。
   - `WebExactMainMenuDrawer.cs:206` 练习卡片 mode id `"contest"` 的疑似复制粘贴问题，请 Codex 确认。
4. **git 提交**：`AiBALocalization.cs` + 各文件的接线改动分别提交（小步提交；按 Codex 审计新规：小改动可先交）。
5. **真机验收**：切英文后逐屏检查主菜单 / HUD / 结算卡 / 排行榜 / 暂停 / 更衣室 / 装备工坊 / 赛前卡 / 战报海报，确认无残余英文、无空文案（`T(key)` 查无键时返回键名本身，漏接线会在界面上直接暴露为 `spot.top` 这类键名——这是好事，验收时一眼可见）。

## 8. 未扫文件（接线时顺带确认）

- **Presentation 约 40 个视觉特效文件**：圣诞/雨林/天山/月球/城堡/球场氛围、灯光、粒子、纹理、倒影、 crowd、旗帜、烟雾等控制器（如 `ChristmasWestieAndTreeController.cs`、`IndoorArenaAtmosphere.cs`、`CourtTextureGenerator.cs`、`VenuePresetManager.cs` 258KB 等）。按文件名与结构判断不含 UI 文案，但未逐文件提字面量。
- **其余 Gameplay/Bootstrap/Contracts**：`CourtPhysicsModifiers.cs`、`IndoorBallFlight.cs`、`IndoorShotLauncher.cs`、`LastShotDefensiveTracking.cs`、`ShotRandom.cs`、`AiBAIosHapticsRules.cs`、`TrainingGymSpotSynchronizer.cs`（已 grep，仅 2 处 `ActiveSpotLabel` 引用）、`TrainingGymAudioHaptics.cs`、`AiBAIosHapticsEngine.cs`、`VenueAudioProfile.cs`、`VenueDeviceBudgetMonitor.cs`、`AiBAFilmicGrade.cs`、各 `*AssemblyMarker.cs`。其中 `LastShotRules.cs` 已确认仅 2 条英文异常信息（开发侧）。
- **TT-12 的范围**：`src/data/dialogue.js` 的台词库接入（解说台词、连中 3/5/8 句）是 TT-12 的任务，不属本次；但 `AiBAPregameCardController.cs` 的 6 条垃圾话（`pregame.talk_1..6`）是 Unity 侧独立文案，已补键（与 dialogue.js 无重叠，Web i18n.js 里 6 条全有，英文 2 条取 Web 而非代码原文，见 §5）。

## 9. 未做的事与核实细节

- **没改任何其它文件**：只动了 `AiBALocalization.cs`。所有其它文件的硬编码串只列清单，未动手。
- **没声称编译通过、没跑过测试、没 git 提交**：VM 上无法跑 Unity 编译与 EditMode 测试；提交与真机验证待 AGY/Codex 在 Mac 上做。
- **生成方式**：新表由脚本（`/tmp/i18n-scan/gen.py`）从 Mac 取回的 61 键原表生成——先解析原表、应用 4 处修正、再按组追加 515 键；校验：键唯一（576/576）、大括号 714/714、圆括号 602/602、逐行引号配对、键名无重复。生成器与扫描脚本在 `/tmp/i18n-scan/`（`gen.py`、`extract.py`、`lookup*.py`、`all*.txt` 提词结果）。
- **核实链**：Mac 原表 md5 `37e867b1f648949f1f3a3046dd4f22ca`（6,924 字节）→ 写入后取回 md5 **`d29c189669c990aa2772674494fd3a7f`**（54,017 字节），逐字节一致。中间曾有一次 536 键版本已上 Mac，后因补 `practice.timer` 与 `roster.*` 39 键重新生成并覆盖，最终以 576 键版本为准。
- **文件位置**：Mac `ios-version/UnityProject/Assets/AiBA/Runtime/AiBALocalization.cs`；VM `~/workspace/aiba-tt-wave2/AiBALocalization.cs`；本报告 VM `~/workspace/aiba-tt-wave2/TT-19-REPORT.md`（主 agent 同步到 Mac `docs/migration/`）。

---
*TT-19 完。表已就位（576 键，取回核实通过）；界面一个字都还没变——变不变在接线（§7）。*
