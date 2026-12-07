# TT-07 完成报告 · 全景投篮停稳举手要球手势与队友传球演出

- 任务：TT-07（P1，Day-2 队列第 5 项）
- 执行：Muse (tt)，2026-12-07 08:33–09:00 CST（侦察 08:33，落盘与取回验证约 09:00 前后）
- 授权：虎哥 2026-12-07 07:35 亲口确认 Wave 3–6 全做 + Day-2 新队列
- 基准：冻结 Web v2.49.16（`71d3509`）：`src/modes/panoramic.js`（22,737 字节）、`src/vision.js`（62,210 字节）、`src/rendering/motion.js`（136,261 字节）、`src/modes/rack-rush.js`、`src/gameplay/shots.js`、`src/config.js`
- 状态：已写完并取回验证。**未在 Unity 里编译过**（VM 上无 Unity、无 C# 编译器），待 Codex / AGY 在 Unity 里编译验证、挂接场景、要球与传球流程实拍图。

**修正（2026-12-07，TT-10 交叉核对发现）**：接球高度 1.30m 的推导用了错误的 EYE≈1.6m；Web 实际 EYE=1.78（`src/data/game-config.js:18`），故 EYE−.3=1.48m。`PanoramicCallForBallRules.CatchHeightMeters` 已改为 1.48，测试断言同步改（弧顶接球点 (0, 1.48, 0.20)、左底角 (-7.4421, 1.48, -6.0878)，中途高度 1.685m）；Web 真值随 eyeDip/jump 变化（motion.js:1999–2001），1.48 是直立静止参考值；有 heldBall 锚点时控制器仍优先用锚点。本报告下文的 1.30 均以此为准修正。

## 1. 交付文件

| 文件 | 字节数 | md5（取回副本实测） |
|---|---|---|
| `UnityProject/Assets/AiBA/Gameplay/PanoramicCallForBallRules.cs`（新建，259 行） | 11,929 | `56d67f1c69d51b077f40d98447801b4c` |
| `UnityProject/Assets/AiBA/Gameplay/PanoramicCallForBallRules.cs.meta`（新建，GUID `393e728fa7864a6c8063d04edece78ca`） | 59 | `d901d196e27a33abc7e784b63e915ced` |
| `UnityProject/Assets/AiBA/Presentation/PanoramicCallForBallController.cs`（新建，617 行） | 23,881 | `77cc12799988408b56d359c4e40efced` |
| `UnityProject/Assets/AiBA/Presentation/PanoramicCallForBallController.cs.meta`（新建，GUID `514f107c37b143219cd3fd2831e513ea`） | 59 | `94e91443e01a03e9eb94089cfc01d5d9` |
| `UnityProject/Assets/AiBA/Tests/Integration/Editor/PanoramicCallForBallCheck.cs`（新建，296 行） | 18,810 | `be6cecb8ce2f7dead615c7d8ad107ece` |
| `UnityProject/Assets/AiBA/Tests/Integration/Editor/PanoramicCallForBallCheck.cs.meta`（新建，GUID `26b76d3db87d4eaa88ea703f809e3aef`） | 59 | `948d5068c9db7ecd9471200548659baa` |
| `UnityProject/Assets/AiBA/Gameplay/ClassicRackRush.cs`（接线改动，35,907 → 37,779 字节，+1,872） | 37,779 | `bea968ffd2622551f6e96e2888dd6af9`（取回核对，见 §4） |
| `UnityProject/Assets/AiBA/Bootstrap/RackRushSession.cs`（透传，6,174 → 6,676 字节，+502） | 6,676 | `f5ee2216f410f2b3364b53a3651a86cd`（取回核对，见 §4） |

- `.meta` 格式照 `ThreePointTournamentBracket.cs.meta`（`fileFormatVersion: 2` + GUID，无尾换行）。
- 自查：三份新文件括号全部配平（规则 18/18、控制器 60/60、测试 24/24）；改后两份旧文件亦配平（ClassicRackRush、RackRushSession）；规则文件零 `using UnityEngine`（`AiBA.Gameplay` 仍无引擎引用）。

## 2. 布局说明——为什么是两个文件，不在 Gameplay/ 放 MonoBehaviour

与 TT-05/TT-06 同款分层（`AiBA.Gameplay.asmdef` 只引用 `AiBA.Contracts` 且 `noEngineReferences: true`——MonoBehaviour 在 Gameplay/ 里根本编译不过）：

- **规则核 `Gameplay/PanoramicCallForBallRules.cs`**（`AiBA.Gameplay`，纯规则，无 UnityEngine）：要球手势判定（call line、240ms 保持机、280ms 姿态间隔）、停稳计时、传球飞行/弧高、接球点与传球者点、传球插值。
- **演出驱动 `Presentation/PanoramicCallForBallController.cs`**（`AiBA.Presentation`，该程序集已引用 Contracts/Gameplay/Runtime/Bootstrap）：MonoBehaviour 状态机 + 传球演出（`BasketballFactory` 的球）+ IMGUI 引导行与「要球」热区按钮（与 `TrainingGymHudPlaceholder` / TT-06 同款 `PhoneMenu` 样式）。
- **测试 `Tests/Integration/Editor/PanoramicCallForBallCheck.cs`**：仓库现有写法（静态 `Run()` + `Require()` + `Debug.Log PASS` 的 headless editor check，与 TT-03/TT-04 的 Check 文件同款），无 NUnit（仓库里本就没有 NUnit 测试）。

## 3. 与 Web 的逐项对照（panoramic.js / vision.js / motion.js）

| 项 | Web（冻结 v2.49.16） | Unity 本任务实现 | 出处 |
|---|---|---|---|
| 停稳判定 | `visionStationary()`：active && panoramic && running && !paused && !moving && !walking && stillTime ≥ 0.16 | `SettleTimer`：走位时清零，静止累积、上限 0.16（`GestureSettleSeconds`）；控制器另要求 `!Charging && !BallInFlight && !ReleasePending` 才可要球 | panoramic.js `updatePanoramic`；vision.js `visionStationary` |
| 走位判定 | `\|diff\| > .012 rad && speedRad > .08` | `IsWalking(diff, dt)` 逐字对应 | panoramic.js `updatePanoramic` |
| 要球手势 | `callLine = noseY + bodyH * .045`；`raised = (左腕 y <= callLine) \|\| (右腕 y <= callLine)`（MediaPipe 腕点 15/16，visibility ≥ .50） | `CallLineY` / `IsHandRaised` 逐字对应；单手即满足 | vision.js `visionPanoramicPose` |
| 持续保持 | `VISION_PANO_CALL_MS = 240`（手持续举起 240ms）；`VISION_PANO_MAX_POSE_GAP_MS = 280`（姿态帧间隔超 280ms 则保持计时重启）；只有 `requestPass()` 成功才清零 | `CallForBallHold` 状态机逐字对应（`Update` 返回 true 的那帧才发球；发球成功后控制器才 `Reset()`） | vision.js `advanceVisionGesture` |
| 发球前置 | `requestPass()` 要求 waitingForCall + visionStationary + VISION.enabled + !orientationBlocked，然后 `serveNextBall()` → `readyBall()` → `startPass()` | 控制器 `TryStartPass()` 同前置（停稳 + 无蓄力/飞行/释放延迟 + 未暂停）；体感未就绪时自动回落到点按 | panoramic.js `requestPass` / `queueNextBall` |
| 触控要球 | 触控态 `queueNextBall()` 直接发球（无体感时立即发） | **与 Web 有一处任务书要求的差异**：任务书定的是「触控态提供一键要球热区」，Unity 触控态要点「要球」按钮才发球，且同样要求先停稳（见 §5.1） | 任务书；panoramic.js `queueNextBall` |
| 传球飞行 | `passFlightSeconds(dist) = clamp(.3 + dist * .045, .4, .75)` | `PassFlightSeconds` 逐字对应 | motion.js `startPass` |
| 传球弧线 | `lerpVectors(from, to, k)` + `y += sin(kπ) * (from.y >= 1.6 ? .16 : .32)` | `PassPosition` 逐字对应（`PassArcHeightMeters` 同阈值） | motion.js `updPass` |
| 接球点 | `passCatchPointAt` = pos − facingDir * .25，y = EYE + eyeDip + jump − .3 | `CatchPoint`：身后 0.25m、高度锁 1.30m（Web EYE 是遗留全局量、约 1.6m，故 EYE − .3 = 1.30；Unity 无 EYE 常量，见 §5.4）。控制器有 `heldBall` 锚点时优先用锚点位置 | motion.js `passCatchPointAt` |
| 传球者 | 传球手世界坐标，无手时回落 `V3(passer.x, 1.25, passer.z)` | `PasserPoint`：球员外侧 1.6m、身后 1.0m、高 1.25m（TT-05 假设点惯例；Unity 场景暂无传球手角色，见 §5.3） | motion.js `startPass` |
| 传球目标跟随 | `pass.to.set(P.pos)`——目标每帧跟玩家走 | 控制器飞行中每帧用 `CurrentCatchPoint()` 重算目标点 | panoramic.js `updatePanoramic` |
| 接球才可投 | 到达后 `G.canShoot = true` + 接球音 + 震动 8ms | 控制器只在传球到达、且 `ServePanoramicBall()` 成功后才进 `Caught`（`HasHeldBall` 为真 → `CanShoot` 为真）；音效与震动留给 TT-03/TT-12（事件已留出） | motion.js `updPass` |
| 接球后锁定 | 停稳后举手要球、接球后站位锁定（Web 全景投篮是停稳—要球—接球—蓄力的定点流程） | `PanoramicStationLocked`：接球时置真、球离手时清零；锁定期间 `Advance()` 跳过 `panoramic.Step()`，弧角冻结 | panoramic.js 全流程 |
| 下一球 | 投篮后 `afterPlayerLands(220ms, queueNextBall)` | 控制器 `Caught` 态在飞行结束（`BallInFlight` 由真变假）后等 0.22s 再回 `AwaitingCall` | shots.js 全景分支 |
| 全景投篮计分 | rack null、deep null、super false、money false、val 3、ball `(shotIdx)%5`；连中 ≥3 显示 `🔥 xN` | 未改：引擎全景投篮本就走这条路（`ClassicRackRush` 全景分支）；控制器不碰计分 | panoramic.js；shots.js |
| 引导文案 | awaiting 时 "停稳 · 单手举到脸侧要球"（体感）/ "正在启动体感"；passing "接球中"；canShoot "停稳 · 双手合到腰前蓄力" | 控制器 `GuideText` 照录（体感未就绪时 "体感未就绪 · 点「要球」"；触控态 "先停稳，再点「要球」" / "点「要球」让队友传球"；保持进行中附加 `x%` 进度） | panoramic.js；vision.js :573-574 |

Python 复算核对：callLine 0.24215（noseY .23、bodyH .27）；飞行 0m→0.4s、2m→0.4s、5m→0.525s、12m→0.75s；弧顶接球点 (0, 1.30, 0.20)、传球者点 (0, 1.25, 2.55)；左底角（球员 (-7.2, -6.15)）接球点 (-7.4421, 1.30, -6.0878)、传球者点 (-9.7182, 1.25, -5.5030)，两点距 2.3505m → 飞行 0.4058s；弧步进 0.02094 rad/tick（72°/s ÷ 60），21.5 tick 走到 0.45 rad。

## 4. 与现有 Unity 流程的接线点

**现状（改前）**：`GameModeKind.Panoramic = 5` 已存在；`ClassicRackRush` 已托管 `PanoramicArcController panoramic`（`Panoramic` 属性）、在 `Advance()` 里按 tick 步进、`ActiveOrigin` 取 `panoramic.CurrentOrigin()`、`HasHeldBall` 含全景、无计时（TargetScore 0）。但：**没有传球系统**（全文件 grep "pass" 只命中记分结果的 passed）；**没有举手检测**（`VisionStateModel.LatestSkeleton` 是 12 个归一化 2D 上身/手臂点，布局未在仓库里写明；`VisionGuideController.SetHands` 只有两只手的位置、无鼻/肩数据，Web 的 callLine 无法直接算）；**没有陀螺仪→弧角的输入源**（`IosMotionInput.cs` 无全景/陀螺馈送；未找到 `FeedHeadingRadians` 的调用方）。

**接线改动（最小、可逆，全部默认关闭——不挂控制器时全景行为与改前完全一致）**：

1. `ClassicRackRush.cs`（+1,872 字节）：新增 `PanoramicCallForBallDriven`（默认 false，:175 起）与 `PanoramicStationLocked`（默认 false）；新增 `ServePanoramicBall()`（:579 起，逐字镜像通用自动发球条件：Panoramic && !finished && !held && pending==null && simTick>=nextPickup && RackStock>0，太早返回 false）；`Advance()` 里弧步进改为 `mode == Panoramic && !PanoramicStationLocked`（:374）；通用自动发球改为 `... && !PanoramicCallForBallDriven`（:475）；`BeginLevel()` 末尾改为 `if (!PanoramicCallForBallDriven) TakeBall()`（:569）；`Reset()` 里 `PanoramicStationLocked = false`（:527；driven 标志按 TT-05 惯例由控制器每帧重申，Reset 不动它）。
2. `RackRushSession.cs`（+502 字节）：`PanoramicCallForBallDriven` / `PanoramicStationLocked` / `ServePanoramicBall()` 三处透传（:68–71，TT-05/TT-06 同款写法）。

**控制器状态机（`CallPhase`）**：`Idle → AwaitingCall → Passing → Caught`。

- 布防：每帧读 `driver.Session`（session 重建也不怕）；`IsInMenu`、非全景模式或 runId==0 时撤防（撤防时两标志清 false）；全景局开局（runId 变化）即 `BeginRun`——若已有球在手视为已接球并锁定（覆盖先挂载后开局与中途挂载两种顺序），若正在飞行则等飞行结束再排队，缺一不可；布防后每帧重申 `PanoramicCallForBallDriven = true`（TT-05 同款）。
- 要球：体感态每帧读身体帧（见 §5.2）调 `CallForBallHold`，240ms 保持完成即发球；触控态点「要球」按钮（`RequestPassByTap()` 公开方法，HUD 也可调）。发球前置：停稳（`SettleTimer` ≥ 0.16s，由弧角变化判定走位）+ 无蓄力/飞行/释放延迟 + 未暂停。
- 传球：`BasketballFactory.Apply` 生成的球（`VisualDiameter` 0.2496m）从 `PasserPoint` 飞向 `CurrentCatchPoint()`，每帧按 `PassPosition` 采样 + 自旋（`rotation.x -= dt*10`），目标点每帧跟玩家；到达时调 `ServePanoramicBall()`——太早（取球延迟未到）则 1s 内重试，到期仍失败则回 `AwaitingCall`（重试路径见 §7 修复记录）。
- 接球锁定：到达即 `Caught` + `PanoramicStationLocked = true`；`Caught` 态每帧用 `session.HasHeldBall` 跟随锁（球在手即锁，球离手即解）；飞行结束 0.22s 后回 `AwaitingCall` 排下一球。
- 暂停：暂停时 `Update` 提前返回，传球飞行与保持计时都冻结（Web `PAUSE.on` 提前返回同款）。
- 事件：`BallCalled` / `BallCaught` 已留出（无音频，TT-05/TT-06 惯例，音频归 TT-03/TT-12）。

**投篮与记分未改**：接球后的投篮仍走 `ClassicRackRush` 既有全景路径（`TrainingGymShooterAnimator` 的 Catch/Charge/Release/FollowThrough/Land 各阶段）；控制器只管要球、传球、锁定，不改记分与投篮。

## 5. 已知取舍与后续（Codex/AGY）

1. **触控与 Web 有一处任务书要求的差异**：Web 触控态立即发球；任务书定的是「触控态提供一键要球热区」，Unity 触控态要点「要球」按钮才发球，且同样要求先停稳。已在 §3 表内与控制器注释写明。
2. **视觉手势目前不可用，直到 Codex 确认 12 点骨架布局**：`VisionStateModel.LatestSkeleton` 的 12 点布局在仓库里没有写明，控制器 `SkeletonMap` 默认全部 −1（未映射），此时 `VisionGestureAvailable = false`，自动回落到点按要球；**不要猜下标**。Codex/AGY 确认布局后填 `SkeletonMap`（鼻/左右肩/左右髋/左右腕 7 个下标），或由原生桥接方直接设 `VisionFrameSource` 喂 `PanoramicBodyFrame`。骨架适配器按 Web 公式换算（肩宽取 max(肩宽, 髋宽*0.85, 0.12)；bodyH clamp 到 [.16, .5]，与 vision.js 同款）。
3. **无传球队友角色**：Unity 场景里暂无传球手（Web 有 passer.g），传球从假设的边线点发出（`PasserPoint`：外侧 1.6m、身后 1.0m、高 1.25m）；未来挂真实传球手时直接接管该点即可，规则不用改。
4. **接球高度 1.30m 是锁定值**：Web 的 EYE 是遗留全局量（约 1.6m），Unity 无此常量，故锁 `EYE − .3 = 1.30m`；球员 `AvatarBodyProfile.heldBall` 锚点存在时控制器优先用锚点位置（球落点即手中位置）。
5. **区域标签阈值差异是既有移植问题，本次未动**：`PanoramicArcController.ZoneLabel()` 用 −60/−22/22/60（英文），Web 用 −58/−20/20/58——改前就存在，不是 TT-07 的范围。
6. **引导行与按钮位置是按 HUD 布局估的**：引导行在 `safeGui.y + 200*scale`（TT-06 同款位置），按钮在底部上方 190*scale，未经真机核对——截图后如有重叠请 Codex/AGY 调整 y。
7. **传球与接球无音效/人群反应**：`BallCalled` / `BallCaught` 事件已留出，音频接线归 TT-03/TT-12 侧；V3 引擎未接线（MARVIS-22 P0），本任务不擅自碰音频管线。
8. **未声称事项**：未在 Unity 里编译过；未挂接场景（控制器需 Codex/AGY 加到 TrainingGym 场景的活动 GameObject 上，如 `TrainingGymHudPlaceholder` 旁边）；未拍要球/传球实拍图；未 git 提交。

## 6. Codex / AGY 接下来要做的事

1. Unity 内编译，确认零报错（新文件在 `AiBA.Gameplay` 与 `AiBA.Presentation` 既有 asmdef 引用内，无需改 asmdef；`Gameplay` 仍无引擎引用；Check 文件在 `Tests/Integration/Editor` 既有 asmdef 引用内——该 asmdef 已引用 Contracts/Bootstrap/Runtime/Gameplay/Presentation）。
2. 跑 `PanoramicCallForBallCheck.Run()`（9 个 Verify 方法），确认 `[AiBA][TT-07] PASS ...` 日志。
3. 把 `PanoramicCallForBallController` 挂到 TrainingGym 场景（任意活动 GameObject）；确认 12 点骨架布局并填 `SkeletonMap`（或接 `VisionFrameSource`），否则视觉手势一直不可用、只能点按要球。
4. 真机验证全流程：走位 → 停稳 → 单手举到脸侧保持 240ms（引导行进度 0→100%）→ 传球飞入怀中 → 接球后站位锁定（走位不再动弧角）→ 投篮 → 落地 0.22s 后再次要球；触控态点「要球」按钮同样流程；暂停时传球与计时冻结；退出到菜单后标志清零、重进全景重新布防。
5. 实拍图（任务书要求）：要球等待（引导行 + 「要球」按钮可见）、传球飞行中、接球锁定后各一张；体感态与触控态各一套。
6. 通过后 git commit 八个文件（6 个新文件含 3 个 `.meta` + `ClassicRackRush.cs` + `RackRushSession.cs`）。

## 7. 自查记录

- 回读验证：八个文件均从 Mac 取回，字节数与 md5 与写入时一致（§1）；六处改动均在取回副本中核对在位（`PanoramicCallForBallDriven` / `PanoramicStationLocked` 在 ClassicRackRush.cs:175–192；`ServePanoramicBall()` :579–594；`Advance()` 两处门控 :374/:475；`Reset()` 清锁 :527；`BeginLevel()` 门控 :569；透传在 RackRushSession.cs:68–71）。写入前 Mac 曾离线约 40 分钟（08:08–08:47），写入与取回均在重连后完成。
- 结构自查（Python）：新文件括号/圆括号全平衡（规则 18/18、控制器 60/60、测试 24/24）；改后旧文件亦平衡；规则文件零 `using UnityEngine`。
- 逻辑复算：Python 复算 callLine、飞行时间表、接球/传球点（弧顶 + 左底角）、弧步进；Check 的 9 个 Verify 方法覆盖常量、手势、保持机（240ms 触发、280ms 间隔重启、放手清零）、飞行、弧高、接球/传球点、静止计时与走位判定、规则门控（无标志旧行为、BeginLevel 跳过首发、太早拒发、180 tick 后仍无自动发球、站位锁冻结/恢复弧角、Reset 清锁、非全景拒发）、session 透传。
- 修复记录：控制器初版 `ArrivePass` 重试路径有 bug——发球太早重试时传球球体已销毁，下一帧 `UpdatePassing` 会误判为丢球、直接回 `AwaitingCall`；已用 `retryingServe` 状态修复（重试时留在 `Passing` 态继续调 `ArrivePass`），修复后重新取回核对 md5（控制器 `77cc1279…` 为修复后版本）。
- 未改：`TASKS-FOR-TT.md` 与总表（主 agent 统一写）；未碰 `AvatarShotMotionController.cs`、场馆预制体、`TrainingGymHudPlaceholder.cs`、`GameModeRules.cs`、`AGENTS.md`（只读）。
