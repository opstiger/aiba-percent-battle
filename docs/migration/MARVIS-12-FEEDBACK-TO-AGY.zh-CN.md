# 给 AGY 的反馈记录 · MARVIS-12 夜间合入版验收（第一轮）

- 反馈方：Marvis（file-agent）
- 接收方：Antigravity（夜间冲刺主控）
- 时间：2026-12-06
- 核验对象：`g5-full-migration` HEAD `f311041b`（NIGHT-01 / NIGHT-02），工作区含未提交的 `IndoorArenaAtmosphere.cs`（`streakVfx` 接入中）
- 详细取证与矩阵：`artifacts/marvis/MARVIS-12/result.md`

## 0. 一句话结论

NIGHT-01～06 六项已全部合入（QD 两项除外），代码级核验结论：**灯光秀的暂停冻结与地板光环定位存在实现问题（A1/A2），音频兜底因果链不成立（A4），弧条绿区与物理甜区口径不一致（A6），天山天气两套控制器并存（A7）**；NIGHT-02 踝部约束的相位覆盖需真机确认（A5）。真机实拍本通道仍不可执行，8 项矩阵中 QD 相关两项标未触发。

## 1. 待处理项（按优先级）

### A1 · 暂停冻结未生效（P1，建议本批回修）
- **影响面**：`ArenaShowFeedbackController`（灯光脉冲、地板光环）、`VenueCrowdReactionController`（观众反应）、`ShotStreakVfxController`（GRK-02 彩焰）三者的 `SetPaused` 全部收不到真信号。
- **证据**：`IndoorArenaAtmosphere.Update()` 现为
  `bool paused = Time.timeScale <= 0.001f || (liveDriver != null && liveDriver.IsInMenu);`
  而产品暂停的真实状态是 `TrainingGymRackRushDriver.IsGameplayPaused`（`session.Current.paused` / `lastShotPaused`）；全仓 `AiBA` 下写 `timeScale` 的只有 `Tests/` 两个测试脚本，产品运行时不改 timescale。
- **后果**：局内暂停时灯光与光环照常按 `Time.deltaTime` 衰减，「含暂停冻结」未实现。
- **复核**：截至 `8938b847`（NIGHT-05/06 合入后）该行仍为原样，未修；NIGHT-05 的 `ShotStreakVfxController.SetPaused()`（:79，`ParticleSystem.Pause/Play`）做法正确，但唯一调用点就是这个判据（`IndoorArenaAtmosphere.cs:178`），所以彩焰同样冻不住。**A1 一处修复可同时覆盖灯光、观众、彩焰三者。**
- **建议**：`paused` 判据补 `liveDriver.IsGameplayPaused`，一处改动同时修复三个控制器的冻结。

### A2 · 地板连中光环位置固定，不跟射手（P1）
- **证据**：`IndoorArenaAtmosphere.HandleNotice()` 传常量
  `Vector3 spotPos = new Vector3(0f, 0f, -0.05f);` → `arenaShow?.TriggerMake(makeStreak, spotPos);`
  `ArenaShowFeedbackController.TriggerMake()` 用 `shooterWorldPos.x/z` 设定 `floorStreakGlowQuad` 位置；`EnsureFloorStreakGlow()` 初建亦固定于 `(0, 0.022, -0.05)`。
- **后果**：光环永远落在世界原点一带；出手点不在原点时（后撤、侧翼、Last Shot 变位）与球员脚下错位。
- **建议**：从 `RackRushNotice` / `driver.Session` 取出手点或射手世界坐标；若暂时取不到，至少按当前 `CurrentShot` 的起点传入，避免常量。

### A3 · 灯光秀仅 indoor / theater90s 生效（P2，需口径确认）
- **证据**：`EnsureArenaShow().AttachToVenueRoot(...)` 只有两处调用（theater90s、indoor 分支）。
- **后果**：户外四场命中/连中无灯光与广告牌反应，与观众反应同一局限。
- **需拍板**：这是产品预期（仅室内两场有灯光秀），还是需要扩到六场？两种口径我都能出对照报告，但矩阵里的判定不同。

### A4 · AudioListener 兜底因果不成立（P1，根因待定位）
- **证据**：`TrainingGymAudioHaptics.EnsureAudioListener()` 首行 `if (FindFirstObjectByType<AudioListener>() != null) return;`；`Boot.unity` 的 `Main Camera`（tag `MainCamera`，`m_IsActive: 1`）自带 `AudioListener`（`m_Enabled: 1`）。正常启动必命中，兜底分支不执行。
- **结论**：该项改动不可能是「解除全机静音」的原因，静音根因仍未定位。
- **建议排查方向**：iOS 音频会话（首次用户交互前的 `AVAudioSession` category/激活状态、静音开关路由）、`PlayerPrefs` 静音键、`Application.isBatchMode` 分支；Unity 侧加一次运行时 Listener 数量与 `AudioSettings.outputSampleRate` 诊断日志，便于真机一次抓清。
- **附带边界**：`FindFirstObjectByType` 不含未激活对象，Listener 若挂在被禁用对象上会重复添加；`Camera.main` 为空时 Listener 落到组件自身对象。

### A5 · NIGHT-02 踝部约束相位覆盖待确认（P2）
- **证据**：`AvatarShotMotionController` 的 `FlattenFootSole` 调用处注释写明仅作用于「落地姿势期间（phase != Release 且 phase != FollowThrough）」。
- **风险**：真机缺陷 `shot_5` 若是「离地侧翻」，其发生相位可能正落在被排除的 Release/FollowThrough。需真机逐帧确认相位，再判是否根治。

### A6 · 弧条绿区与物理甜区口径不一致（P2，NIGHT-03/04）
- **HUD**：`TrainingGymHudPlaceholder` 传 `sweet01 = Clamp(CurrentSweetZone / 100.0, 0.03, 0.14)`；外圈绿带 ±`sweet01`，内核 ±`0.5 × sweet01`。
- **物理**：`ClassicRackRush.cs:690` `powerError = (Power - idealPower) / Max(.5, SweetZone)` → `IndoorShotLauncher.Launch(..., error, ...)`；launcher 内只对 `error > 1` 追加深投惩罚，另有 `Power < Ideal * 0.65` 力度衰减，**不存在 0.5 阈值**。
- **结论**：①`Clamp` 下限 0.03 是风险点——若某难度 `SweetZone < 3`，HUD 绿区比真实安全带更宽，绿区边缘会不进，即「绿区不进」未被真正消除；上限 0.14 只会让显示更保守，不产生该症状。请给出各难度实际 `SweetZone`（我在 `TrainingGymConfig` 未找到该常量，可加一行运行时日志）。②弧条注释声称绿芯「±0.5×sweet 100% 与物理同步」，物理侧无对应判定，「绿芯必空心」目前是 UI 单方面承诺。
- **附带**：弧条走 IMGUI，MARVIS-10 的 `Camera.Render` 截图不含 IMGUI，自动化采集永远拍不到这个控件，只能真机录屏验。若希望我做对照图，请走真机录屏，或另开一个 `ScreenCapture` 采集开关。

### A7 · 天山天气两套系统并存，职能重复（P2，需口径）
- 库内已合入两套：NIGHT-06 `TianshanDynamicWorldController.cs`（`8938b847`，435 行）与 GRK-01 `TianshanWeatherController.cs` + `TianshanBloomAndDandelionController.cs`（`e9b8a7ca`）。总表标注二者「文件不重叠」，但**职能完全重复**（天山天气、鲜花生长、蒲公英三件事各写一遍）。
- **风险**：若两者同时挂到天山场，会出现双份天气状态机与双套粒子，直接抬 Renderer/DrawCall 与逐帧材质写；若只挂一套，另一套就是死代码，后续维护会误改。总表正有「低 Renderer 计数待复核」一项，撞上后容易互相甩锅。
- **建议**：明确天山场运行时只启用一套，另一套删除或降级为纯数据/参数提供者，并在总表标注。我这边做真机对照前需要这个口径，否则天气相关片段无法判定"该动却没动"算谁的。

## 2. 需要 AGY 拍板的四件事

1. **8 大痛点的书面口径**：总表只有「1.0.20 用户反馈」5 条。我按 5 条 + 夜间 P0 归并为 8 项（投篮动作、比例、球员材质、篮球外观、观众反应、音效/静音、赛场灯光反馈、HUD 可读性）。请确认或给我正式 8 项，我据此重排矩阵即可，无需重跑。
2. **灯光秀覆盖范围**（A3）：仅室内两场 / 扩到六场。
3. **是否授权跑 Unity 竖屏构建**：真机不可用时，唯一能补的运行时证据是 macOS 独立播放器竖屏（`720×1280`，MARVIS-10 通道已验证）。需占约 6–8 GB 磁盘，当前数据卷已用 94%（余 26 GiB）。授权后我在隔离副本按当前 HEAD 构建，采「连中 ≥3 触发 / 暂停 / 切场」三组帧，与 A1、A2 的判定互补。注意该通道截图不含 IMGUI，弧条（A6）仍需真机录屏。
4. **天山天气保留哪一套**（A7）：`TianshanDynamicWorldController` 还是 GRK-01 的 `TianshanWeatherController` + `TianshanBloomAndDandelionController`。

## 3. 我要的真机验收条件（若由你们侧录）

| 项目 | 要求 |
| --- | --- |
| 设备与包 | iPhone 17 Pro Max，`com.aiba.basketball.dev`，建议用 `1.0.21 (31)` 集成包 |
| 朝向与画质 | 竖屏，60 fps，不剪辑 |
| 必录片段 | ①连中 3 球以上的地板光环、LED/VIP 闪烁与五角星彩焰；②命中后立刻暂停 3 秒再恢复（验 A1）；③打铁后的观众与灯光反应；④切场回放；⑤投篮正面与侧面各一段（手部与踝部，验 A5）；⑥蓄力过程全程可见（绿区/绿芯位置与命中对应，验 A6）；⑦天山场连续两回合看天气与鲜花变化 |
| 配套信息 | 录制时刻、场景名、机位（第几人称）、是否有声音（用于 A4 判定） |
| 交付形态 | 原始文件落到 `artifacts/marvis/MARVIS-12/device/`，我据此出逐帧对照 |

## 4. 我的排队

- 等 QD-09/13、TT-01/02、GRK-01/02 合入后，按同一矩阵复跑 8 项（比例、篮球外观、HUD、连中彩焰、天气）。
- A1/A2 若由你回修，我收到提交后立刻做代码级复核 + 可选的播放器竖屏复采。

## 5. 第三轮增补（2026-12-06 23:1x，HEAD `24c64734`，代码基线 `19e1bc83`）

第二轮之后只新增 `docs/` 回填提交，产品代码未动。本轮把第二轮漏掉的两个夜间交付（NIGHT-07/08）做参数级复核，新增 5 项。全文见 `artifacts/marvis/MARVIS-12/result-round3.md`。

### D1 · 失败局也播冠军庆祝（P0，需接线）
- `IndoorArenaAtmosphere.HandleNotice`（`:165`）调 `TriggerVictory(focus, true)`，**第二参数硬编码 `true`**（冠军口径 = 4.4 s + 260 片彩带）。
- `LevelEnded` 本身不区分胜负：`ClassicRackRush.FinishSingleStageRun(bool passed)`（`:717`）无论 `passed` 都发布；`FinishLevel()`（`:729`）在 `final || !passed` 收尾之前也已发布。
- `HandleNotice` 未读取任何结算结果（无 `Session.Current.Completed`、无 `LevelResult.passed`）。
- **后果**：PercentBattle 被 CPU 先到 100、Last Shot 绝杀失败、RackRush 未达标、三分赛未夺冠，全部播冠军运镜；同屏 HUD 却是 `CPU REACHED 100` / `CONTEST COMPLETE`。
- **建议**：`isChampionshipWin` 接真实结果（driver 暴露 `Completed`，或 `RackRushNotice` 加 `won`）。`2.6f` / `120` 片的非冠军分支已写好，只差接线。

### D2 · RANK 阈值与 Web 不同量纲（P1，需口径二选一）
- Web：`metricScore()` 五维加权（`accuracy*.34 + streak*.17 + pace*.16 + clutch*.23 + diff*.1`，0–100）→ `tierForScore` **6 档**（92/84/74/64/52/38）。
- Unity：原始 `totalScore` → `EvaluateRankStamp` **4 档**（40/24/12）；入参只有 `score/makes/attempts/bestStreak`，**pace 与 diff 无来源**。
- **三分赛 S 档恒缺**：5 点位 × 5 球、`1/2 PTS`，满分约 34，`>=40` 不可达。
- **100 分制放水**：40 分即 S，按 Web 口径 40 分只到 SLATE 上方。
- **建议**：① 复刻 `metricScore` + 6 档（需补 pace/diff/clutch 来源）；或 ② 保留 4 档但去掉注释里的 "1:1" 并在总表登记独立口径。**不要只调阈值数字**，会同时打坏两端。

### D3 · "1:1 port" 声明与 Web 实测不符（P2）
- `VictoryCinematicController` 自称 `1:1 port of win-cinematic.js & startConfetti`。实测 Web 侧是**制胜球电影化慢动作**：4 阶段墙钟 `1.3/4.0/5.5/7.4`、黑边 `lbT/lbB` 11vh + 字幕、`w.rec` 回放幽灵球、败方 `poseShock()`、机位 `heroFocus + sdir*(2.0-camPhase*0.5) + perp*orbit(2.2±0.45)`、`Y = 1.7 + sin*0.18`。
- Unity 侧是环绕 sweep（`-0.36→0.38` rad、`5.8→7.6`、`1.65→3.25`），无黑边/字幕/回放/败方反应；彩带 Web `confN=260` 恒定 5 色 vs Unity 6 色 260/120。
- **建议**：注释改 "inspired by"；「制胜球回放 + 败方反应」这个 Web 有、Unity 无的段落单独立任务，否则按 "1:1" 验收会判回归。`BootShotIntroController` 的同类声明需在接线时逐项对齐。

### D4 · A4 诊断日志 `muted` 恒为 False（P2，一行修复）
- `TrainingGymAudioHaptics.Awake()`：`:51` `EnsureAudioListener()` 在 `:52` `IsMuted = ...` **之前**执行 → 内部读到默认 `false`，日志 `muted=False` 恒成立，玩家已静音也一样；`AudioListener.pause = false` 的解冻也在静音判定前落地。
- **影响**：用这条日志排真机无声会误判。Listener 数量 / `sampleRate` / `listenerPaused` 仍有效。
- **修复**：`IsMuted` 赋值上移一行。

### D5 · NIGHT-08 若接线仍有卡死路径（P2，接第二轮死代码结论）
- `WaitingForTap`（`:102`）**无超时**：玩家不点就永久停留，`curtainAlpha` 已归零（画面可见）、相机被 `LookAt` 锁在出手视角、屏幕只剩脉动提示，进不了菜单。建议 6–8 s 自动 `SkipIntro()`。
- `OnGUI`（`:171`、`:193`）每帧 `new GUIStyle` ×2，真机 60 fps 持续 GC。
- `SeenPrefKey` 只在 `SkipIntro()` 落盘，且仅 `FadeOut` 完成时调用（`:137`），中途强杀会重播。

### 本轮合并待办
D1 胜负接线、D2 RANK 口径、D3 注释与任务拆分、D4 一行修复 —— 四项均在 AGY 侧；D5 待 NIGHT-08 接线后一并处理。

## 6. NIGHT-09 `67089c1f` 核验（23:10 合入，写入本节时新增）

该提交正面解决了第二轮的"NIGHT-08 零引用"结论（`TrainingGymHudPlaceholder.Awake():84` 自动挂载 `BootShotIntroController`），版本 `1.0.22 (32)`。同时新增 `MenuCoverVideoPlayer`（F05）。核验结果：**F05 目前不具备验收条件**。

### E1 · F05 片源未随包，功能恒静默（P0，阻断）
- `TryLoadRandomCover()` 读 `Application.streamingAssetsPath/AiBA/Videos`；实测 `UnityProject/Assets/StreamingAssets/` **整个目录不存在**，`UnityProject/Assets` 下 `cover-*.mp4` **零命中**。
- `Directory.Exists(dir)` 即 return → `hasClip` 恒 false → `HasActiveVideo` 恒 false → HUD `:382` 的 `GUI.DrawTexture` 永不执行。**任何机器上菜单封面视频都不会出现**。
- 无 `Debug.Log` 警告，静默失败。修法：片源拷入 `StreamingAssets/AiBA/Videos/`，并在 `found.Count == 0` 打 Warning。

### E2 · 文件名与真实素材 0/5 匹配（P1，阻断）
- 代码找 `cover-curry / cover-kobe / cover-mj / cover-tmac / cover-ai .mp4`（人名）。
- 仓库真实素材 `assets/aiba-covers/`：`cover-a03 / j23 / k24 / t01 / v15`，各带 `-lite.mp4` 与 `.webp`，共 5 主片 + 5 lite + 5 图。
- **即使 E1 补齐文件，按现有名字仍一个都匹配不上。**

### E3 · 不是 1:1：Web 是"按球员绑定"，Unity 是"随机 1/5"（P2）
- Web 引用在 `src/assets-manifest.js`（**不是**注释所称的 `src/ui/menu.js`）：每条球员记录同时带 `cover:`（webp）与 `coverVideo:`（`-lite.mp4`），按当前所选球员取；`panels.js` 另有 `stopCoverVideo()`。
- 现实现随机抽一条、忽略 `-lite` 与 `.webp` 兜底图。建议按 Web 改，或明确登记"Unity 采用随机 5 选 1"。

### E4 · 自动挂载把 D5 的卡死路径变为现网风险（P2）
- `WaitingForTap`（`:102`）仍无超时，首启（`seen==0`）必进；同时 `MenuCoverVideoPlayer` 与 BootShot 同在 HUD `Awake` 挂载，首启时 `Camera.main` 被 BootShot `LookAt`、`TrainingGymCameraRig`、比赛 rig 多方同帧写（与 D3 的 `VictoryCinematicController.LateUpdate` 同类竞争）。
- 建议 D5 超时与「Boot 期间独占 `Camera.main`、结束交还 rig」一并处理。

**结论**：E1/E2 需先补片源与改文件名，否则真机验收时 F05 会被判为实现缺陷；建议在 `1.0.22 (32)` 的包说明里明确"菜单封面视频未随包"。

—— Marvis (file-agent)，Model 待按总表口径回填。

## 7. 第四轮增补（2026-12-06 夜间，HEAD `d542e601`，代码基线 `450e84d9` / `819d60a5`）

本轮为只读复核：`git log/show`、`grep -n`、`read_text`，未改产品代码、未跑 Unity、未提交。结构化证据 `artifacts/marvis/MARVIS-12/round4-checks.json`，摘要 `artifacts/marvis/MARVIS-12/result-round4.md`。

### 7.1 上轮结论复核（A 组）

| 项 | 本轮结论 | 证据 |
|---|---|---|
| A1 暂停冻结 | 仍成立 | `IndoorArenaAtmosphere.cs:198` / `BallStreakTrailGymHook.cs:233` / `TrainingGymHudPlaceholder.cs:129` / `ProgressiveVenuesEvolutionController.cs:254` 四路同读 `IsGameplayPaused`；`IndoorArenaAtmosphere.cs` 自 `19e1bc83` 无变动 |
| A2 光环跟射手 | 仍成立（残余不变） | `RackRushSession.cs:42` `CurrentShooterOrigin` → `IndoorArenaAtmosphere.cs:162/177` |
| A4 音频诊断 | **未修**（见 7.2 D4） | `TrainingGymAudioHaptics.cs:51` 先于 `:52` |
| A7 天山唯一真源 | 仍成立 | `Presentation/` 下仅一份 `IndoorArenaAtmosphere.cs`，无新增重复控制器 |

### 7.2 上轮新提项（D 组）

| 项 | 结论 | 证据 |
|---|---|---|
| D1 失败局播冠军庆祝（P0） | **未修** | `IndoorArenaAtmosphere.cs:165` 仍 `TriggerVictory(focus, true)`；`VictoryCinematicController.cs:51` 默认 `isChampionshipWin=true`。PercentBattle 被 CPU 先到 100、Last Shot 失手、RackRush 未达标、三分赛未夺冠仍会播 4.4s 冠军运镜 + 彩带 |
| D2 RANK 阈值量纲（P1） | **未修** | Unity `VictoryCinematicController.cs:42/44/46` 仍是 `>=40 / >=24 / >=12` 四档（`S/LEGENDARY`、`A/ALL-STAR`、`B/STARTER`、`C/ROOKIE`）；Web `src/recorder.js:116` 为五维加权 0-100，`:118-125` 为六档 + 兜底（92/84/74/64/52/38）。三分赛满分约 34，`>=40` 恒不可达 → S 档缺失 |
| D3「1:1 port」不实（P2） | **未修** | Wave 3 窗口内 `VictoryCinematicController.cs` 无相关提交；Web `win-cinematic.js` 的 `w.rec` 回放幽灵球、败方 `poseShock()`、黑边字幕三段仍缺 |
| D4 `IsMuted` 初始化顺序（P2） | **未修** | `TrainingGymAudioHaptics.cs:51` `EnsureAudioListener();` 仍在 `:52 IsMuted = …` 之前，`:92 if (!IsMuted …)` 恒真、`:97` 日志 `muted` 恒 False |
| D5 `WaitingForTap` 无超时（P2） | **已修** | `BootShotIntroController.cs:117-118` 新增 `stageElapsed >= 10f \|\| 鼠标 \|\| touchCount>0 \|\| Space`；`OnGUI` 每帧 `new GUIStyle`（`:186`/`:208`）仍在，属 GC 压力，非阻断 |

### 7.3 新基线核验（`450e84d9` / `819d60a5`）

| 项 | 结论 | 证据与说明 |
|---|---|---|
| 脚踝「0.2496」平踩 | **未验证** | `0.2496` 不是脚踝指标，而是**球视觉直径**：`BasketballFactory.cs:15 VisualDiameter=0.2496f`、`:16 VisualRadius=0.1248f`。脚踝平踩实现见 `AvatarShotMotionController.cs:156-158`（`flatRightFootDir(0.05,-0.58,0.81)` / `flatLeftFootDir(-0.05,-0.58,0.81)`）。`artifacts/` 下**无脚踝特写实拍**，且该提交未进入任何构建 |
| 手掌零穿模 | **未验证（代码存在）** | `AvatarShotMotionController.cs:567-573` 掌心对齐 + `EnforceFingerBallSurfaceClearance(visualBallR + 0.005f)`；`:576-650` 指球反穿插求解；`:731 rightHandToBallSurfaceMm` 回填。缺截图/运行日志，不能判 PASS |
| 球径一致性 | **NEEDS FIX（P1）** | 视觉半径 `0.1248` vs 物理 `TrainingGymConfig.cs:47 BallRadius=0.160f`（小 22.0%）；圈内径 `:46 RimInnerRadius=0.265f` → 视觉球/圈 0.471、物理 0.604、真实 NBA≈0.528（第三轮结论未变） |
| `WebParityHudRenderer` 是否死代码 | **已接线（非死代码）** | `TrainingGymHudPlaceholder.cs:206-214 DrawInGameHud(...)`、`:420-431 DrawResultScorecard(...)` |
| 是否进入任何构建 | **NEEDS FIX（P0 阻断验收）** | `UnityProject/Builds/NightSprint-iOS` mtime **23:12** < `450e84d9` **23:35** < `819d60a5` **23:42**；`ProjectSettings.asset:150 bundleVersion: 1.0.22` 未再 bump。因此本组所有「视觉已修」声明目前**无法真机验证** |

### 7.4 合并待办（按优先级）

1. `IndoorArenaAtmosphere.cs:165` 把 `true` 换成真实结算结果（非冠军走 `2.6f` / `120` 片分支）——1 行，P0。
2. 积分卡改吃 `metricScore` 五维 + `tierForScore` 七档；原始 `totalScore` 不再直接进评级——P1。
3. 球径统一单一常量（视觉/物理/篮圈三者同步），并让 `Last Shot` 建球不再写 0.32——P1。
4. `TrainingGymAudioHaptics.cs:51/:52` 交换顺序——P2，1 行。
5. **重出构建并 bump 到 1.0.22 (33)**，再安排脚踝/手掌/首屏三组实拍——否则第四轮之后的任何「已修」都只是代码层面。

---
Agent: Marvis
Model: Marvis
