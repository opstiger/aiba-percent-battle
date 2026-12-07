# TT-06 完成报告 · 自由练习 3 球热身流程与「开始比赛 →」衔接面板

- 任务：TT-06（P0，Day-2 队列第 4 项）
- 执行：Muse (tt)，2026-12-07 08:24–08:50 CST
- 授权：虎哥 2026-12-07 07:35 亲口确认 Wave 3–6 全做 + Day-2 新队列
- 基准：冻结 Web v2.49.16（`71d3509`）：`src/modes/practice.js`（4,033 字节）、`src/data/game-config.js`（RACKS）、`src/i18n.js`
- 状态：已写完并取回验证。**未在 Unity 里编译过**（VM 上无 Unity、无 C# 编译器），待 Codex / AGY 在 Unity 里编译验证、挂接场景、热身流程实拍图。

## 1. 交付文件

| 文件 | 字节数 | md5（取回副本实测） |
|---|---|---|
| `UnityProject/Assets/AiBA/Gameplay/PracticeWarmupRules.cs`（新建，70 行） | 3,499 | `5b1d3e6bc9f8936a309b1ab1a0fb265b` |
| `UnityProject/Assets/AiBA/Gameplay/PracticeWarmupRules.cs.meta`（新建，GUID `f68f83375a0f4f058f8abccd3077fb83`） | 59 | `adde6a4aa5de083aef6efb7df41bbda9` |
| `UnityProject/Assets/AiBA/Presentation/PracticeWarmupFlowController.cs`（新建，292 行） | 11,479 | `bd986ca3fc632b744b792626b8eddc99` |
| `UnityProject/Assets/AiBA/Presentation/PracticeWarmupFlowController.cs.meta`（新建，GUID `f4da7ccfd0574de0b9ec05d588fc028e`） | 59 | `473184007812549c2ed0d721a5cd82ab` |
| `UnityProject/Assets/AiBA/Gameplay/ClassicRackRush.cs`（接线改动，35,752 → 35,907 字节） | 35,907 | 取回核对，见 §4 |
| `UnityProject/Assets/AiBA/Bootstrap/RackRushSession.cs`（透传，6,018 → 6,174 字节） | 6,174 | 取回核对，见 §4 |
| `UnityProject/Assets/AiBA/Runtime/AiBALocalization.cs`（增补 6 键，55 → 61 键，6,329 → 6,924 字节） | 6,924 | 取回核对，见 §4 |

- `.meta` 格式照 `ThreePointTournamentBracket.cs.meta`（`fileFormatVersion: 2` + GUID，无尾换行）。
- 自查：两份新文件括号全部配平（规则 4/4、控制器 30/30）；改后三份旧文件亦配平（ClassicRackRush 111/111、RackRushSession 13/13、AiBALocalization 73/73）；规则文件零 `using UnityEngine`（`AiBA.Gameplay` 仍无引擎引用）。

## 2. 布局说明——为什么是两个文件，不在 Gameplay/ 放 MonoBehaviour

与 TT-05 同款分层（`AiBA.Gameplay.asmdef` 只引用 `AiBA.Contracts` 且 `noEngineReferences: true`——MonoBehaviour 在 Gameplay/ 里根本编译不过）：

- **规则核 `Gameplay/PracticeWarmupRules.cs`**（`AiBA.Gameplay`，静态纯规则）：3 球常量、结束判定谓词、结算面板文案（中文原文 + `practice.*` 键名）。
- **流程驱动 `Presentation/PracticeWarmupFlowController.cs`**（`AiBA.Presentation`，该程序集已引用 Contracts/Gameplay/Runtime/Bootstrap）：MonoBehaviour 状态机 + IMGUI 结算面板（与 `TrainingGymHudPlaceholder` 同款 `PhoneMenu` 样式）。

## 3. 与 Web 的逐项对照（practice.js）

| 项 | Web（冻结 v2.49.16） | Unity 本任务实现 | 出处 |
|---|---|---|---|
| 球数/球架 | 3 球，全部 rack 2，每球 1 分，无花球、无深远 | `TotalBalls=3`、`WarmupSpotIndex=2`（弧顶）、`PointsPerMake=1`；引擎 FreePractice 本来就每中 1 分、永无花球 | practice.js `G.seq`；ClassicRackRush :566/:577 |
| 点位 | RACKS[2]（中架弧顶），面向篮筐 | 复用引擎默认：`Reset` 时非大赛模式 `ActiveSpotIndex` 本来就是 2，无需另设点位 | ClassicRackRush :509 |
| 无计时·无计分 | HUD 计时 "热身"、分数 "-" | 控制器暴露 `TimerDisplayText="热身"`、`ScoreDisplayText="-"` 供 HUD 读取（Unity HUD 的 FreePractice 本来就显示 "FREE" 与 `Makes/Attempts`，改字面由 Codex/AGY 在 HUD 侧接） | practice.js startPractice HUD 行 |
| 结束判定 | `shotIdx>=3 && balls.length===0 && !charging && !passing` | `PracticeWarmupRules.IsComplete(Attempts, BallInFlight, Charging, ReleasePending)`，四腿逐字对应；Unity FreePractice 无传球环节，passing 腿恒真（未设参数，已在注释写明） | practice.js updatePractice |
| 结算标题 | `热身结束 · {made}/3` | `PanelTitle(makes)` 同式，`practice.title` 键 | practice.js endPractice |
| 结算文案 | made>=2 → "手感不错,上场吧!"；否则 "找到节奏了吗?顶点出手是关键" | `PanelNote` 同阈值（`GoodFeelThreshold=2`），`practice.note_good` / `practice.note_rhythm` 键 | practice.js endPractice |
| 开始比赛 | 金色按钮 → `hidePanel(); beginStage()` | `BeginFormalMatch()`：`driver.QuitToMenu()` → `driver.SelectMode(FormalMode)` → `driver.StartInteractiveRun()`，全部是 driver 现成公开 API | practice.js endPractice |
| 再来 3 球 | 小按钮 → `startPractice()` | `RetryWarmup()`：`driver.RetryInteractiveRun()`，新 runId 触发重新布防，又是 3 球 | practice.js endPractice |
| 热身引导 | 开场 toast "热身 · 按住蓄力,顶点出手!"（#ffd23f） | 热身进行中控制器自绘一行金色指引（`PhoneMenu.Gold`，与 Web toast 同色），文案走 `practice.guidance` 键 | practice.js startPractice |
| 倾角校准 | 入场调 `calibrateTilt()`（注释：热身就该和正式一致） | 控制器入场触发 `TiltCalibrationRequested` 事件；Unity 暂无倾角校准器（TT-16 待建），无订阅方时什么都不做 | practice.js startPractice |
| 场馆音 | 入场 `enterArenaAudio(.72)`，结束/退出 `leaveArenaAudio()` | 不碰音频管线：控制器暴露 `WarmupEntered` / `WarmupEnded` 事件供音频侧挂（V3 引擎未接线，见 MARVIS-22 P0） | practice.js |
| 开场演出 | 城堡/花田专场 intro，否则 1.4s glide + 相机 (0,9,6)→篮筐 | 不重做：场景已有场馆 intro（NIGHT-08 等），热身只管流程状态 | practice.js startPractice |
| 花球架随机 | 入场 `G.moneyRack = random 0-4`（热身球用不上，留给随后正式局） | 未动：Unity 大赛花球架固定为 3、无深远球是 TT-04 §5.1 已登记的缺口，归 TT-08 | practice.js startPractice |

Python 复算核对（结束判定真值表，7 组）：0 球/2 球不结束；第 3 球飞行中、释放延迟中、正在蓄力第 4 球均不结束；第 3 球落定且干净才结束；Attempts 超 3 防守性通过。面板文案：0–1 球为找节奏句，2–3 球为手感不错句。

## 4. 与现有 Unity 流程的接线点

**现状（改前）**：`GameModeKind.FreePractice = 3` 是无限自由投篮——无计时、无球数上限、无结算（`ClassicRackRush` :350/:413 明确跳过 FreePractice 的超时结算；`TakeBall` 自动补球）。Web 的练习模式本身就是热身（3 球即结算），Unity 侧缺的正是这层流程。

**接线改动（最小、可逆）**：

1. `ClassicRackRush.cs`（+155 字节）：`public bool Charging => charging;`（:203，CanShoot 旁）。TT-05 同款一行透传。
2. `RackRushSession.cs`（+156 字节）：`public bool Charging => active && match.Charging;`（:67）。
3. `AiBALocalization.cs`（+595 字节，55 → 61 键）：新增 `practice.title` / `practice.note_good` / `practice.note_rhythm` / `practice.start_match` / `practice.retry` / `practice.guidance`（中文照录 Web 原文；英文为新译，需 Codex 或母语者复核——与 TT-04 §5.3 同款待复核项）。控制器用 `T(key)` 解析，键缺失时回落到规则文件里的中文原文（`T()` 缺键返回键本身，控制器据此判断回落）。

**控制器状态机（`WarmupPhase`）**：`Idle → Shooting → Ended`。

- 布防：每帧读 `driver.Session`（session 重建也不怕）；`IsInMenu` 或 runId==0 时撤防；FreePractice 局开局（runId 变化）即 `BeginWarmup`，触发 `WarmupEntered` + `TiltCalibrationRequested`。挂载本组件即启用热身——不挂则 FreePractice 保持原样无限练习。
- 轮询：每帧以 `session.Attempts / Makes / BallInFlight / Charging / ReleasePending` 调 `IsComplete`（不订阅 Notice，避免 session 重建漏订）。
- 结束：`EndWarmup` 先快照面板数据（`Makes` / 标题 / 文案），再调 `session.Leave()` 冻结本局——对应 Web `state="roundend"`，面板弹出后玩家不能再投第 4 球；随后触发 `WarmupEnded`。`Leave()` 不影响重开：`RetryInteractiveRun` 与 `BeginFormalMatch` 都是新 runId。
- 正式赛去向：`FormalMode` 属性默认 `RackRushClassic`；控制器会记住最近一次见到的非练习模式（如刚退出的百分大战），优先回那个模式；菜单也可在热身开始前直接设置 `FormalMode`。
- 结算面板：控制器 `OnGUI` 自绘（与 HUD 同款 `PhoneMenu.Scale` / `ButtonStyle` / `Button` / `Panel` 配色）：居中面板 + 金色顶条，标题 22*scale、文案 15*scale，金色主按钮「开始比赛 →」（primary）、次按钮「再来 3 球」。暂停时不绘制（暂停弹窗盖住屏幕时按钮不可点）。

**比分规则本身未改**：热身球仍走 `ClassicRackRush` 既有路径（每中 1 分、无花球）；控制器只数球、判结束、弹面板，不改记分与投篮。

## 5. 已知取舍与后续（Codex/AGY）

1. **热身引导只画了一行字**：Web 开场是一次性 toast + 1.4s glide/专场 intro；Unity 场景已有场馆 intro，控制器只在热身进行中画一行金色指引（`safeGui.y + 200*scale`，在现有 HUD 顶栏下方）。位置是按 HUD 布局估的，未经真机核对——截图后如有重叠请 Codex/AGY 调整 y。
2. **HUD 的 "FREE" 与 `Makes/Attempts` 未改**：Web 热身 HUD 显示 "热身" 与 "-"。控制器已暴露 `TimerDisplayText` / `ScoreDisplayText`，但改 HUD 字面要动 `TrainingGymHudPlaceholder`，本次未动——由 Codex/AGY 在 HUD 侧接这两个属性，或确认保持现状。
3. **热身无音效/人群反应**：`WarmupEntered` / `WarmupEnded` 事件已留出，音频接线归 TT-03/TT-12 侧；V3 引擎未接线（MARVIS-22 P0），本任务不擅自碰音频管线。
4. **花球架随机未做**：Web 入场随机的 `moneyRack` 是给随后正式局用的，Unity 大赛侧固定 3、无深远球，归 TT-08。
5. **未声称事项**：未在 Unity 里编译过；未挂接场景（控制器需 Codex/AGY 加到 TrainingGym 场景的活动 GameObject 上，如 `TrainingGymHudPlaceholder` 旁边）；未拍热身流程实拍图；未 git 提交。

## 6. Codex / AGY 接下来要做的事

1. Unity 内编译，确认零报错（新文件在 `AiBA.Gameplay` 与 `AiBA.Presentation` 既有 asmdef 引用内，无需改 asmdef；`Gameplay` 仍无引擎引用；`Charging` 两处透传无新引用）。
2. 把 `PracticeWarmupFlowController` 挂到 TrainingGym 场景（任意活动 GameObject），进自由练习打 3 球，确认：开场金色指引出现、第 3 球落定后结算面板弹出（标题 `热身结束 · x/3`、文案按 2 球阈值切换）、面板弹出后不能再投第 4 球。
3. 热身流程实拍图（任务书要求）：热身进行中（指引行可见）、结算面板（2/3 与 1/3 各一张，文案不同）。
4. 点「开始比赛 →」确认进入正式赛（默认 RackRushClassic；从百分大战退回再进热身时应回百分大战）；点「再来 3 球」确认又是新 3 球；确认不挂本组件时自由练习保持原样无限投篮。
5. 复核 §4 新增的 6 个 `practice.*` 英文翻译。
6. 通过后 git commit 七个文件（4 个新文件 + `ClassicRackRush.cs` + `RackRushSession.cs` + `AiBALocalization.cs`，含两个 `.meta`）。

## 7. 自查记录

- 回读验证：七个文件均从 Mac 取回，字节数与 md5 与写入时一致（§1）；三处改动均在取回副本中核对在位（`Charging` 在 ClassicRackRush.cs:203、RackRushSession.cs:67；`practice.*` 6 键，表内共 61 键无重名）。
- 结构自查（Python）：新文件括号/圆括号全平衡（规则 4/4、控制器 30/30）；改后旧文件亦平衡；规则文件零 `using UnityEngine`。
- 逻辑复算：结束判定真值表 7 组全过；面板文案 0–3 球逐项核对。
- 未改：`TASKS-FOR-TT.md` 与总表（主 agent 统一写）；未碰 `AvatarShotMotionController.cs`、场馆预制体、`TrainingGymHudPlaceholder.cs`、`GameModeRules.cs`、`AGENTS.md`（只读）。
