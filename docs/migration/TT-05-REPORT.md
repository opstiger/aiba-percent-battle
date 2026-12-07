# TT-05 完成报告 · 百分大战可见 AI 对手同场投篮演出

- 任务：TT-05（P0，Day-2 队列第 3 项）
- 执行：Muse (tt)，2026-12-07 08:09–08:35 CST
- 授权：虎哥 2026-12-07 07:35 亲口确认 Wave 3–6 全做 + Day-2 新队列
- 基准：冻结 Web v2.49.16（`71d3509`）：`src/modes/percent-battle/opponent.js`（379 行）、`spots.js`、`state.js`、`src/presentation/battle.js`、`src/data/game-config.js`、`src/config.js`
- 状态：已写完并取回验证。**未在 Unity 里编译过**（VM 上无 Unity、无 C# 编译器），待 Codex / AGY 在 Unity 里编译验证、挂接场景、双人同场截图。

## 1. 交付文件

| 文件 | 字节数 | md5（取回副本实测） |
|---|---|---|
| `UnityProject/Assets/AiBA/Gameplay/PercentBattleOpponentRules.cs`（新建，394 行） | 18,588 | `9a06cf2d20284b1ab687120d879947b8` |
| `UnityProject/Assets/AiBA/Gameplay/PercentBattleOpponentRules.cs.meta`（新建，GUID `d61f94c6a85340f2bc08a6d8294cd0dd`） | 59 | `5f9e6b220320e6f854eae9748e147469` |
| `UnityProject/Assets/AiBA/Presentation/PercentBattleOpponentVisualController.cs`（新建，633 行） | 28,916 | `5222f54e9ae9332cbaeafffef3c3f4a4` |
| `UnityProject/Assets/AiBA/Presentation/PercentBattleOpponentVisualController.cs.meta`（新建，GUID `5950eb35e1e742b8b64da950ebcaf1d3`） | 59 | `929adde4eec157442caa47e0dd2a34ef` |
| `UnityProject/Assets/AiBA/Gameplay/ClassicRackRush.cs`（接线改动，33,722 → 35,752 字节） | 35,752 | 取回核对，见 §4 |
| `UnityProject/Assets/AiBA/Bootstrap/RackRushSession.cs`（透传，5,576 → 6,018 字节） | 6,018 | 取回核对，见 §4 |

- `.meta` 格式照 `ThreePointTournamentBracket.cs.meta`（`fileFormatVersion: 2` + GUID，无尾换行）。
- 自查：两份新文件括号/方括号全部配平（规则 40/40、控制器 71/71；改后两份旧文件亦配平 111/111、13/13）。

## 2. 布局说明——为什么是两个文件，不在 Gameplay/ 放 MonoBehaviour

任务书说“参考 ThreePointTournamentBracket.cs 在 Assets/AiBA/Gameplay/”，但 `AiBA.Gameplay.asmdef` 只引用 `AiBA.Contracts` 且 `noEngineReferences: true`——MonoBehaviour 在 Gameplay/ 里根本编译不过。按仓库既有分层（规则放 Gameplay、场景 MonoBehaviour 放 Presentation，如 `TrainingGymSpotSynchronizer`）：

- **规则核 `Gameplay/PercentBattleOpponentRules.cs`**（`AiBA.Gameplay`，零 UnityEngine）：Web 对手决策数学 1:1 + `PercentBattleOpponentPlanner`（对手自有点位账本与选点）。
- **视觉驱动 `Presentation/PercentBattleOpponentVisualController.cs`**（`AiBA.Presentation`，该程序集已引用 Contracts/Gameplay/Runtime/Bootstrap）：MonoBehaviour 状态机 + 角色克隆 + 篮球飞行。

## 3. 与 Web 的逐项对照（opponent.js）

| 项 | Web（冻结 v2.49.16） | Unity 本任务实现 | 出处 |
|---|---|---|---|
| 目标/点位 | 先到 100 分；8 点位（5×3 分、2×5 分彩球、1×10 分中场） | `BattleTarget=100`；复用 `PercentBattleSpots`（已与 Web 1:1） | game-config.js:30/56-64 |
| 出手节奏 | 走位 → 接传球 → 蓄力 → 出手 → 落地 → 冷却 → 选点 | `Walk → Receive → Load → Land → Cool`，同名阶段 | opponent.js `updOppShooter` |
| 站位 | 与玩家同点位、绕篮筐等半径弧线、弧长间距 1.25m、优先往中线侧 | `ArcSpotPosition`（`atan2` + `dTheta=1.25/R`，两侧都试、出界夹回） | opponent.js `oppSpotPos` |
| 防重叠 | 与玩家 < 1.58m 时 5 个方向候选、就近避让 | `SeparateFromPlayer`（away/side/-side/toHoop/-toHoop × 1.92m，同款排序） | opponent.js `avoidPlayerOverlap` |
| 点位配额/冷却 | 普通 5 球、彩球 1 球、中场 1 球；冷却 2.1s / 10s / 7.2s；无点位时等 0.38s | `SpotQuota` / `SpotCooldownSeconds` / `EmptyWaitSeconds`，账本在 `PercentBattleOpponentPlanner`（对手自有，不动玩家库存） | opponent.js `oppSpotQuota/Cooldown/MarkSpotUse` |
| 选点 | 需要大分（差 10 分内赢或落后 15+）则 36% 抢中场；近点优先（彩球 -0.1、中场 -0.18、随机 ±0.18）；16% 取次近点 | `PickSpot`，RNG 掷骰顺序与 Web 一致（每点 1 次 → 中场 36% → 次近 16%），同种子可复现 Web 选点 | opponent.js `oppPickSpot` |
| 命中率 | `aiProb(r)=clamp(0.36+(r-85)*0.02+DIFFS.ai, 0.2, 0.78)`；普通 `clamp(p*0.58+0.1, 0.28, 0.6)`、中场 `clamp(p*0.22+0.03, 0.08, 0.22)` | `AiProbability` / `MakeChance`，同式 | replay.js:153、opponent.js `oppFireBall` |
| 蓄力时长 | `clamp((0.9-DIFFS.ai*0.5)/speed, 0.5, 1.08)` | `ShootDurationSeconds`，同式 | opponent.js `oppBeginLoad` |
| 飞行时间 | `shotFlightTime(0.78+dist*0.062)` × 弧线系数 `clamp(1+(arc-1)*(deep?0.72:1), 0.9, 1.16)` | `FlightSeconds`，同式 | config.js:250 |
| 弹道 | `v=(target-start)/tf`，`vy+=4.9*tf`（g=9.8）；进：篮心 ±0.03/±0.04；不进：±0.27/±0.14 | `BallisticVelocity` / `AimTarget`，同式；控制器按 `p0+v0*t-4.9t²` 逐帧采样 | opponent.js `oppFireBall` |
| 走位/传球/落地 | 走 3.4m/s（0.35–1.6s）；传球 `clamp(.3+dist*.045, .42, .78)`、弧高 `sin(kπ)*0.65`；落地 air 0.26/0.34s + land 0.30s | `WalkDurationSeconds` / `PassDurationSeconds` / `AirDurationSeconds` / `LandDurationSeconds`，同式 | opponent.js |
| 冷却 | `clamp(0.5-(r-85)*0.01, 0.25, 0.55)+rnd(0,0.2)`，强制移动时 `max(0.2, base*0.55)` | `CoolDurationSeconds`，同式 | opponent.js land 末尾 |
| 玩家换点 | 玩家换点位时对手重算本站弧位（>0.08m 才走） | `RepositionForPlayer`（复用 `session.ActiveSpotIndex` 变化检测） | opponent.js `oppRepositionForPlayer` |
| 10 分机会 | 拿球即认领（`battleClaimSuperChance("opp")`），命中才消耗连中计数 | 控制器在超远点位传球前调 `TryClaimOpponentSuperChance()`；无库存则重选点 | spots.js / opponent.js `oppBeginPass` |
| 记分 | `G.battleOppScore += val`；到 100 终场 | `ReportOpponentShotResult` 在球进筐瞬间调用（见 §4） | opponent.js `oppScore` |

Python 复算核对（默认对手 Durant 95 分、Normal 难度）：`aiProb=0.56`（与旧模拟的固定 95 分基准一致）、普通命中 0.4248、中场命中 0.1532、蓄力 0.918s、弧顶飞行 1.349s、弧顶弧位 (-1.245, -0.148)、冷却基准 0.4s。

## 4. 与现有 Unity 流程的接线点

**现状（改前）**：`ClassicRackRush.AdvanceBattleOpponent()`（:645-696）是纯数字跳分——每 162 ticks（Normal，2.7s）掷一次，按固定 95 分算命中率，直接改 `OpponentScore`，没有任何可见角色与篮球。HUD 只读 `session.OpponentScore`。

**接线改动（最小、可逆、默认关闭）**：

1. `ClassicRackRush.cs`（+2,030 字节）：
   - 新增 `public bool OpponentVisualDriven { get; set; }`（默认 false）。
   - Tick 里 `AdvanceBattleOpponent()` 改为 `if (!OpponentVisualDriven) AdvanceBattleOpponent();`（:360 已核对在位）。
   - 新增 `TryClaimOpponentSuperChance()`（拿球即认领中场机会，无库存返回 false）。
   - 新增 `ReportOpponentShotResult(spotIndex, made)`（命中分支与旧模拟逐行同款：加分、连中、里程碑、到 100 终场 `FinishSingleStageRun(passed: false)`；打铁只记点位）。
2. `RackRushSession.cs`（+442 字节）：上述三项的透传（`OpponentVisualDriven` 属性 + 两个方法）。
3. 控制器在百分大战开局时置 `session.OpponentVisualDriven = true`，离场/暂停/终场时复位为 false；`RackRushSession` 重建 `match` 也不怕——控制器每帧在开局状态下重申该标志。

**比分规则本身未改**：加分、连中、里程碑、终场判定仍走 `ClassicRackRush` 既有路径；控制器只决定“何时出手、从哪投、进没进”，并把结果报回去。旧模拟的掷骰频率（2.7s/次）被可见演出节奏（走位+传球+蓄力+飞行+落地+冷却，约 3.5s/次，与 Web 一致）取代，对手得分 pace 会略降——这是 Web 式演出的固有代价，不是 bug。

**角色与篮球复用（未自造角色系统）**：

- 对手角色 = 克隆 `TrainingGymShooterAnimator` 所在的玩家角色 GameObject（同一 Mixamo 骨架 + `AvatarShotMotionController` 程序化投篮动作，ISSUE-01 既定路线），删掉克隆体上的 `TrainingGymShooterAnimator`（不跟玩家走），按 `LegendRosterCatalog` 身高缩放（如 Durant 2.08m / 1.84m ≈ 1.13 倍）；`SetOpponentLegend(id)` 供未来选对手 UI（F15）调用，默认 `durant`（95 分，与旧模拟固定值一致）。
- 投篮姿态 = `AvatarShotMotionController.EvaluatePhase`：走位/冷却用 `Catch` 待机，蓄力用 `Charge`（Web 蓄力时长驱动），落地用 `FollowThrough → Land`（Web air/land 时长驱动）；`controlBallVisibility:false`，持球显隐由控制器自己管（`AvatarBodyProfile.heldBall`，缺失时用 `BasketballFactory` 现场建一个）。
- 篮球 = `BasketballFactory.Apply` 的独立 GameObject（`VisualDiameter` 0.2496m）：传球段走 Web 弧线（`sin(kπ)*0.65`），飞行段走 Web 解析弹道；进筐后继续下落 0.3s 消失，打铁后触地反弹（`vy*=-0.45`、水平 `*0.78`）直至 Web 的 1.6s 球寿命。
- 传球来源：边线假定点（对手身侧 1.6m、身后 1.0m、高 1.25m）。Web 有专职传球手 `oppPasser`，Unity 场景里只有玩家传球手 Qingzi——不挪用她，专职对手传球手留给 Codex/AGY 后续加。

## 5. 已知取舍与后续（Codex/AGY）

1. **走位无跑步循环**：走位段用 `Catch` 待机姿态平移（脚会轻微滑动）。`AvatarShotMotionController.Backstep` 是后撤步单步，不是前行跑循环；Web 的 `poseRunCycle` 在 Unity 没有对应接线。AGY 拥有共享投篮动作模块，后续可把跑循环接进来。
2. **对手球衣未换色**：克隆体与玩家同模型同材质，仅身高不同。`LegendRosterCatalog` 有各球星 `PrimaryHex` 等配色，但角色材质布局未确认，不猜——球衣换色/名牌由 Codex/AGY 在确认材质后做。
3. **对手命中无音效/观众反应**：控制器暴露 `OpponentShotResolved` 事件（点位、命中、分值）与公开状态（`OpponentName/Rating/Phase/ShotsTaken/Makes`），供 HUD/音频/观众反应接线；命中音效与人群反应归 TT-12 / `TrainingGymAudioHaptics` 侧（本任务不擅自碰音频管线）。
4. **Web 的小 quirks 已记录未照搬**：
   - Web 飞行时间与蓄力时长用的是 `G.myStar || OPP.o`（玩家球星优先）；Unity 用对手自己的 roster profile（Durant speed 0.98 / arc 1.06）。
   - Unity 玩家球飞行时间有额外 ×1.10（`ThreePointSpots.FlightSecondsFor`）；对手球按 Web 原式，比玩家球快 10%——两边对齐由 Codex/AGY 定。
   - Web `flow` 风格决定 airDur 0.34 还是 0.26；roster 里无 flow 字段，默认 0.26。
5. **未声称事项**：未在 Unity 里编译过；未挂接场景（控制器需 Codex/AGY 加到 TrainingGym 场景的活动 GameObject 上，如 `TrainingGymHudPlaceholder` 旁边）；未拍双人同场截图；未 git 提交。

## 6. Codex / AGY 接下来要做的事

1. Unity 内编译，确认零报错（新文件在 `AiBA.Gameplay` 与 `AiBA.Presentation` 既有 asmdef 引用内，无需改 asmdef；`Gameplay` 仍无 UnityEngine 引用）。
2. 把 `PercentBattleOpponentVisualController` 挂到 TrainingGym 场景（任意活动 GameObject），开一局百分大战，确认对手在 4 号点位现身、走位/接球/蓄力/出手/落地完整走一遍。
3. 双人同场实拍截图（任务书要求）：玩家与对手同框、对手出手瞬间、球在飞行弧线上。
4. 确认 `OpponentScore` 只在球进筐瞬间跳分（不再是无形跳分），到 100 终场正常；确认切回其他模式后旧模拟恢复（`OpponentVisualDriven` 默认 false）。
5. 通过后 git commit 六个文件（4 个新文件 + `ClassicRackRush.cs` + `RackRushSession.cs`，含两个 `.meta`）。
