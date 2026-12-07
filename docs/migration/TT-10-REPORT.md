# TT-10 报告：投篮物理甜区 1000 球蒙特卡洛 1:1 对齐

- 任务：Wave 9 第 1 项 TT-10，新建 `ShotPhysicsParityAuditTests.cs`，验证甜区内（`|power - ideal| <= zone*0.5`）100% 空心必进、外缘颠筐概率与 Web 一致、7 馆无误判，附绿灯测试日志。
- Agent：Muse（tt）/ Model：Muse Spark / 2026-12-07。
- 状态：**代码与报告已落位 Mac 并逐字节核实；未编译、未跑测试**——tt 无法在 Mac 上跑 Unity 编译与 EditMode 测试，也未 git 提交。编译、跑测试、截图、提交由 Codex/AGY 做（见 §6）。

## 交付物

| 文件 | 字节数 | md5 |
|---|---|---|
| `UnityProject/Assets/AiBA/Tests/Integration/Editor/ShotPhysicsParityAuditTests.cs` | 18,950 | `5825f99aa70dc05b1fb481d2d521cf26` |
| `UnityProject/Assets/AiBA/Tests/Integration/Editor/ShotPhysicsParityAuditTests.cs.meta` | 59 | `535c22df5bf885cac916a393bbb54fd7` |

- `.meta` guid：`0f341e72defe40148a5e7e74e5e650a4`（新生成，与 `CourtPhysicsModifiers.cs.meta` 同格式：`fileFormatVersion: 2` + guid，无尾换行）。
- 核实方式：写完后从 Mac 取回两个文件，`cmp` + md5 与 VM 原件逐字节一致（TT-05 的教训：upload 失败就是没写上，本次已实测取回核实）。
- 语法自查：括号配平（`{}` 23/23、`()` 186/186、`[]` 1/1），279 行；16 个 oracle 断言点已用 Python 镜像复算全部通过。VM 无 C# 编译器，未做编译。
- 文件/类名说明：任务书指定 `ShotPhysicsParityAuditTests.cs`，类名同名、静态 `Run()` 入口，沿用仓库 headless check 写法（静态 `Run()` + `Require()` + `Debug.Log PASS`，无 NUnit），但**不是**惯用的 `*Check` 后缀——若 Codex 的检查运行器按 `*Check` 枚举，需手动调用 `ShotPhysicsParityAuditTests.Run()`。

## 1. Web 侧模型（逐字对齐，冻结基线 v2.49.16，`71d3509`）

### 1.1 判定入口：默认走 legacy outcome table，不是物理模拟

`src/gameplay/shots.js:460`：`if (physicsShotsOn() || ((extreme || cosmic) && globalThis.AIBABallPhysics))` 才走物理路径；`physicsShotsOn()`（shots.js:279）=`!!(AIBABallPhysics && physicsModeRequested())`，而 `physicsModeRequested()` 要求 URL 带 `?physics=real`。**普通投篮默认走 legacy table**，物理路径只在显式 opt-in 或极端/宇宙球时接管。因此本次对齐的参照系是 legacy table，`src/gameplay/ball-physics.js` 只作参照，不作判定标准。

### 1.2 `releaseShot` legacy table（shots.js:395–437）

```
ideal = weatherAdjustedIdeal(shot, true)          // 含天气修正 + 每球噪声
zone  = playerSweetZone()                          // DIFFS[diff].zone * 球员 window，练习/教程 x1.5
err   = power - ideal;  a = |err|;  r = aibaRoll()
latErr = tiltDeg()*DIFFS[G.diff].latK + faceAim + aibaRollRange(-0.035, 0.035);  al = |latErr|
a <= zone*0.5        -> swish
a >  zone*1.8        -> miss
否则 near (a<=zone):  pRattle=0.5,  pRattleOut=0.7
     far  (a<=zone*1.8): pRattle=0.15, pRattleOut=0.4
     saveChance = err>0 ? 0.15 : DIFFS[G.diff].underSave;  pSave = pRattleOut + saveChance
     r<pRattle -> rattle;  r<pRattleOut -> rattleout;  r<pSave -> err>0?bank:rattle;  否则 rimout
横向降级（outcome != miss 时）：
     al>0.3 -> miss； al>0.2 -> rimout（已是 rimout 的不动）；
     al>0.12 且 swish -> r<0.5?rattle:rattleout； al>0.12 且 bank -> rattleout
命中 = swish / rattle / bank；未中 = rattleout / rimout / miss
perfect = a <= zone*0.5（与 swish 同一行）
```

常量（`src/config.js` / `src/gameplay/game-config.js`）：`IDEAL=74`、`IDEAL_DEEP=86`、`IDEAL_HALF=94`；`shotIdeal`：super→94，deep→86，其余 74。DIFFS：easy zone 11 / fill 80 / latK 0.012 / underSave 0.16；normal 5.5 / 95 / 0.02 / 0.10；hard 3.2 / 110 / 0.028 / 0。**注意：shots.js:419 的注释写 underSave easy .22 是旧值，代码是 0.16，以代码为准。** SHOT_PROFILES window：curry 1.1、korver 1.12（最宽）、j23 0.94（所列最窄）、durant 1.06、默认 1.0（star30）。

### 1.3 天气与 7 馆

`weatherAdjustedIdeal`（environments.js:691–695）：`clamp(shotIdeal + mod.idealBias + noise, 0, 99)`，noise 仅在 `withNoise` 时取 `rnd(noiseMin, noiseMax)`——用的是 `Math.random` 系 `rnd`，**不可复现**（不是 `aibaRoll`）。`WEATHER_SHOT_MODIFIERS`（config.js:41）：none/sunny/snow 全为 `{0,0,0}`；只有 rain 是 `{bias +3.5, noise [-1,1.5)}`。7 个主馆（indoor、theater90s、lunarCrater = none；flowerCourt、walkingCastle、rainforest = sunny；christmasEve = snow）**全部零修正**，只有不在 7 馆内的 rainyCourt 会动 ideal。`shot-physics.js` 只有时间参数（peak = `clamp(ideal/max(1,rate)+.08,.68,1.24)`、land = peak+.36、auto = land-.07、late-shot 折扣），不管命中判定。

### 1.4 随机源

`aibaRoll` = mulberry32 `[0,1)`，`?seed=N` 可复现（rng.js）。`aibaGauss()`（shots.js:298）= Box-Muller：`sqrt(-2*ln(a))*cos(2πb)`，a、b 各取一次 `aibaRoll()`。

## 2. Python 复算（关键概率点）

| 难度 | sweet \|u\|≤0.5 | near 0.5–1.0 | far 1.0–1.8 | out >1.8 | 4 带均值（250/带） |
|---|---|---|---|---|---|
| easy（underSave .16） | 1.000 | 0.655 | 0.305 | 0.000 | 0.4900 |
| **normal（.10）** | **1.000** | **0.625** | **0.275** | **0.000** | **0.4750** |
| hard（0） | 1.000 | 0.575 | 0.225 | 0.000 | 0.4500 |

- near/far 值为正负 err 的均值（over 侧 save 0.15，under 侧 save = underSave）。例 normal near：over 0.5+0.15=0.65，under 0.5+0.10=0.60，均值 0.625；far：over 0.15+0.15=0.30，under 0.15+0.10=0.25，均值 0.275。
- `GetBalance` 48 样本均衡目标（launcher 内部把物理命中率向该值看齐，见 §3）：easy 0.6296、**normal 0.6146**、hard 0.5896（样本格为 σ∈{0.7,1.5} × 24 分位点，见 `IndoorShotLauncher.CreateSamples`）。
- 二项 95% CI 半宽（n=250/带）：near ±0.060、far ±0.055——Check 容差 ±0.08 覆盖两者并留均衡余量。
- Unity out 带 luck 救援期望：|u|~U(1.8,2.5] 时约 **0.043**（Web 为 0.000），见 §4 第 3 条。

## 3. Unity 侧实现（已核对文件）

### 3.1 驱动设定：Curry / Normal / 弧顶，全部与 Web 逐字对齐

`TrainingGymRackRushDriver.Awake`（`Assets/AiBA/Bootstrap/TrainingGymRackRushDriver.cs:121–125`，注释写明 "frozen indoor Classic sample at the top of the key uses Curry on Normal"）：

```
origin  = (0, 2.52, -0.37)
seconds = (0.78 + (origin.z - HoopCenter.z) * 0.062) * 1.10   // HoopCenter.z = -8（TrainingGymConfig.cs），dist 7.63
        = (0.78 + 7.63*0.062) * 1.10 = 1.378366s
shotSettings = new RackRushShotSettings(origin, seconds, 74, 95 * 1.13, 5.5 * 1.10)
```

- ideal 74 = Web `IDEAL` ✓；zone `5.5*1.10 = 6.05` = DIFFS normal zone 5.5 × Curry window 1.1 ✓；flight 秒公式与 Web `0.78+dist*0.062` 相同，再乘 Curry arc 1.1（`shotFlightTime`，config.js:252，`1+(arc-1)`，钳在 [0.9,1.16]）✓；origin y=2.52 为出手高度，z=-0.37（球员站在架前 0.32m，不是架位 -0.05）✓。`TrainingGymConfig.Racks` 五个点与 Web `RACKS` 逐字一致（弧顶 (0,0,-0.05) 等）；`HoopCenter=(0,3.05,-8)` ✓；`ReferenceEyeHeight=1.78` ✓（见 §4 第 8 条）。
- 另：`ChargeRate = 95*1.13 = 107.35`——95 是 DIFFS normal fill，1.13 是 Unity 侧未注释的系数（只影响蓄力速度，不影响命中判定；见 §4 第 7 条附带）。
- `ClassicRackRush.CurrentIdealPower`（ClassicRackRush.cs:304）= `ActiveIdealPower`（:307–311）=`physicsProfile.EffectiveIdealPower(settings.IdealPower, 0.5, false)`；`CurrentSweetZone`（:305）=`settings.SweetZone * gearSweetMultiplier * ClutchFactor`，默认 gear 1.0、clutch 0 → 6.05。`SetGearModifiers` 注释写明 "Mirrors the frozen web gear.mods()"——gear/clutch 是 Web 也有的机制，不是 Unity 自创。

### 3.2 随机源与出手段顺序：与 Web 同构

- `ShotRandom`（`Assets/AiBA/Gameplay/ShotRandom.cs`，778 字节）是 mulberry32 的逐字移植（常量 `0x6D2B79F5` 与混合步骤与 rng.js 相同），`Gaussian()` 与 Web `aibaGauss()` 同为 Box-Muller（`max(Roll(),1e-9)`，两次 Roll）✓。
- `ClassicRackRush.Launch`（:772–806）出手段顺序：legacy `Roll()`（丢弃）→ lateral `Roll()` → `Gaussian()`（两次）→ luck `Roll()`；`powerError = (next.Power - ideal) / Max(.5, CurrentSweetZone)`（:784）即 Web 的 `u`。Check 按同一顺序取数，oracle 与物理用同一球的同一 `r`/lateral 做配对比较。
- 结算：`Launch` 后 `ball = IndoorBallFlight.Simulate(origin, velocity, spin)`，`points = shot.Ball.Made ? Value : 0`，发布 `ShotResolved`（:390–412）。驱动层只认 made 布尔值，不分 swish/rattle/bank。

### 3.3 投篮器与飞行模拟

- `IndoorShotLauncher.Launch(origin, seconds, error, lateral, noise, luck, difficulty, meter)`（`Assets/AiBA/Gameplay/IndoorShotLauncher.cs`）：`Depth()` 把 `|error|` 整形——`|u|≤0.5` 时 `shaped = magnitude*0.12`（Assist=.12，把小误差压到 ~2cm 级深度差，这是甜区空心的机制）；over 斜率 `LongScale=.38`，under 斜率 normal/easy `.18`、hard `.22`；噪声项 `noise*0.05*jitterWeight`，甜区内 jitterWeight=0.12 → 噪声深度抖动仅 ~6mm；`Velocity()` 把 lateral 以 `angle = lateral*.9/水平距离` 旋转瞄准向量；luck 救援（见 §4.3）。`GetBalance` 对 48 样本格做 6 轮二分，在 [.15,3.0] 内找 balance，使物理命中率等于 Web 表在该样本格上的聚合目标（normal 0.6146）——**均衡是聚合的，不是逐带的**，逐带偏差正是 Check 要量的东西。
- `IndoorBallFlight.Simulate(origin, velocity, spin)`（`Assets/AiBA/Gameplay/IndoorBallFlight.cs`，480Hz，g=9.8，BallRadius .16，RimRadius .30，RimTube .035，RimHeight 3.05，RimZ -8）：`ShotOutcome {Swish, RattleIn, Bank, RimOut, Air}`，`Made = Swish||RattleIn||Bank`；篮筐平面下穿且半径 < 0.265、再落到 RimHeight-0.42 以下即命中；boardHits>0 → Bank，rimHits>0 → RattleIn，否则 Swish；未中且有筐/板接触 → RimOut，否则 Air。几何常量与 Web 一致（Web BALL_RADIUS .16、RIM_RADIUS .30、HOOP y 3.05、nearHoopZ -8）。
- `CourtPhysicsModifiers`（`Assets/AiBA/Gameplay/CourtPhysicsModifiers.cs`，3,307 字节）：`ForVenueId`——indoor/theater90s→IndoorStandard；rainyCourt→KyotoRain；christmasEve/arcticSnow→WinterSnow；lunarCrater→LunarStandard；其余默认 OutdoorSunnyHardRim。`EffectiveIdealPower(base, unitRandom01, withNoise)` = `clamp(base+bias+noise,0,99)`，与 `weatherAdjustedIdeal` 同构。

## 4. 测试文件设计

入口 `ShotPhysicsParityAuditTests.Run()`，分 7 节，全部用驱动真实设定（Curry/Normal/室内弧顶：origin (0,2.52,-0.37)，flight 1.378366s，ideal 74，zone 6.05），一个 `ShotRandom(20261207)` 种子流贯穿 4 个带：

| 节 | 内容 | 断言 |
|---|---|---|
| 驱动设定 | `TrainingGymConfig.HoopCenter.z=-8`；flight 秒 1.378366；构造 `ClassicRackRush`，`CurrentIdealPower==74`、`CurrentSweetZone==6.05` | 精确值（1e-9/1e-6） |
| 7 馆 | 7 馆 `EffectiveIdealPower(74, 0.5, false)==74.0`，且 `withNoise=true` 仍为 74.0；rainyCourt 对照 77.5，噪声上下界 76.5/79.0；天气种 indoor None、flowerCourt Sunny（默认）、lunarCrater LunarVacuum；flight 系数 indoor 1.0、rain 1.03 | 精确值 |
| sweet 带 250 球 | \|u\|~U[0,0.5]，真实 lateral/noise/luck 抽数 | Unity 命中 250/250；Swish ≥85%；oracle 命中 250/250 |
| near 带 250 球 | \|u\|~U(0.5,1.0]，随机正负 | \|Unity-0.625\|≤0.08 且 \|Unity-oracle\|≤0.08 |
| far 带 250 球 | \|u\|~U(1.0,1.8] | \|Unity-0.275\|≤0.08 且 \|Unity-oracle\|≤0.08 |
| out 带 250 球 | \|u\|~U(1.8,2.5] | Unity ≤0.08；oracle 0/250 |
| 横向降级 | 完美力量、noise=0、luck=null：lat 0→Swish；0.15/0.25→非 Swish；0.35 只记录；0.45→未中；另 5 条 oracle 降级表精确断言 | 见表中说明 |
| 难度 oracle | 边界 \|u\|=0.5（swish，含）、\|u\|=1.8（仍 far 带）、\|u\|>1.8（miss）；Easy/Hard under-save 点查（r=0.75 时 easy rattle / hard rimout；over r=0.75 bank；far 带 r=0.1/0.2/0.45 点查） | 精确 outcome 字符串 |

- 共 **1000 次物理模拟**（4 带 × 250），另加确定性横向/场馆/驱动检查（不计入 1000）。`Run()` 成功时打印逐带日志 + 一行 `[AiBA][TT-10] PASS ...`，即绿灯日志；任一 `Require` 失败抛 `InvalidOperationException("[AiBA][TT-10] ...")`。
- 性能说明：`GetCalibration`（40 轮黄金分割）与 `GetBalance`（6 轮 × 48 样本）按 (origin, seconds) 缓存，同一 launcher 实例只算一次，1000 球在编辑器内为秒级。
- 未覆盖（有意）：`ShotMeter` 超/欠充 shaping 分支（`Launch` 的 meter 参数传 null）、gear/clutch（默认 1.0）；`ThreePointSpots` 各点几何未单测（用驱动的 classic 设定代替）。

## 5. 发现的不一致（文件 + 行号）

按影响排序。**没有一处是 Check 能直接修的**——测试文件只验证、不改玩法规则；以下全部待 Codex/AGY 定夺。

1. **RimRestitutionScale / IsOutdoorHardRim 是死数据**（P1）。`CourtPhysicsModifiers.cs` 给室外/雨/雪/月球设了 rim 系数 1.12–1.18 与 `IsOutdoorHardRim=true`，但 `IndoorShotLauncher.cs` 与 `IndoorBallFlight.cs` 全文无任何引用，模拟用的是固定回弹（.32–.68）；`ClassicRackRush.cs` 只在 :299–302 用了 `FlightTimeMultiplier`，从未读 rim 系数。等于：7 馆宣称的"硬筐"差异在实际投篮中不存在。Web 侧也没有 rim 回弹系数——Web 的筐感是 `?rim=firm/soft` 预设 + equalize 保命中率（shots.js:282–295）。需 Codex/AGY 决定：是把系数接入模拟，还是删掉这组 profile 字段。
2. **`CourtPhysicsModifiers.cs` 头注释"Exact code-level 1:1 port of WEATHER_SHOT_MODIFIERS"言过其实**。天气部分（bias/noise）确为 1:1；`IsOutdoorHardRim`、`FlightTimeMultiplier`、`RimRestitutionScale`、`LunarVacuum` 在 Web 的 `WEATHER_SHOT_MODIFIERS` 里都不存在；Web 月球天气是 `none`，`LunarVacuum` 是 Unity 自创种；默认落到 Sunny 的 fallback 也无 Web 对应物。建议改注释为"天气 1:1 + Unity 扩展"，免得后人误读为全量 1:1。
3. **Unity luck 救援会救回 Web 判 miss 的球**（设计如此，但要认账）。`IndoorShotLauncher.Depth()`：`|u|>1` 且 `luck < 0.25*taper` 时把 magnitude 拉回 [0.8,1.05]，taper 在 |u|≤1.8 时为 1、到 2.2 衰到 0。|u|∈(1.8,2.5] 的期望命中约 0.043，Web 为 0.000。Check 的 out 带断言放宽到 ≤0.08 正是为此留的口子；若产品要求 out 带严格 0%，需改 `LuckChance`/taper，而不是改测试。
4. **雨天噪声从未接入**。`ClassicRackRush.ActiveIdealPower`（ClassicRackRush.cs:307–311）调 `EffectiveIdealPower(..., 0.5, false)`——`withNoise=false` 写死，雨天 ideal 恒为 74+3.5=77.5，Web 则是每球 `74+3.5+U(-1,1.5)`。7 主馆不受影响（noise 皆为 0），只影响 rainyCourt。若要 1:1，需把 `withNoise=true` 与一个随机源接进来（Web 用不可复现的 `Math.random`，Unity 的 `EffectiveIdealPower` 接受调用方传入的 unit random——种子化后反而比 Web 更可复现）。
5. **欠充阈值不一致**。`IndoorShotLauncher.Launch` 的 meter 分支用 `power < ideal*.65` 做速度衰减（另有 `1.25*over²` 的超充深度项）；Web 的 extreme 判定是 `power < ideal*.55`（shots.js:457），且 legacy 表里没有这两项 shaping——它们只在物理路径里有意义。阈值 0.65 vs 0.55、以及超充项，属物理路径调参与 legacy 表之间的未对齐，需 Codex 确认取哪边。
6. **横向误差：Web 是离散降级表，Unity 是连续物理**。Web：al>0.12/0.2/0.3 三档跳变（shots.js:425–433）；Unity：`Velocity()` 把 lateral 转成角度（`lateral*.9/水平距离`），入筐点连续偏移，Swish→RattleIn→RimOut 渐变。方向一致、机制不同，阈值点对不上是正常的——Check 只断言物理行为（0 干净、0.15/0.25 蹭筐、0.45 不进），不强求 0.12/0.2/0.3 精确对应。
7. **均衡是聚合的，不是逐带的**。`GetBalance` 只保证 48 样本格上的总命中率等于 Web 表聚合目标（normal 0.6146），不保证 near/far 各带分别对上。逐带偏差（尤其 far 带）是 Check 的主测项，跑完绿灯日志才能见分晓。
8. **TT-07 的 EYE 交叉核对项**。`TrainingGymConfig.ReferenceEyeHeight=1.78` 与 Web `EYE=1.78` 一致，则 catch 高度 `EYE-0.3=1.48`，不是 TT-07 报告里的 1.30m（那会对应 EYE≈1.6）。`PanoramicCallForBallRules.CatchHeightMeters` 在 TT-07 Check 里断言为 1.30——请 Codex/AGY 核对该常量到底取自哪条 Web 规则（TT-10 未动它，只记一笔）。
9. **先前 4 个 Check 文件不在 Mac 的 Tests 目录里**（2026-12-07 约 10:00 CST 现场列目录核实）。`AiBAVenueAudioEngineV3Check.cs`、`ThreePointTournamentBracketCheck.cs`、`PanoramicCallForBallCheck.cs`、`AiBAIosHapticsCheck.cs` 在 `Tests/Integration/Editor/`、`Tests/Gameplay/`、`Tests/Presentation/Editor/` 均不存在（Integration/Editor 共 26 项已数完）；VM 的 `~/workspace/aiba-tt-wave2/` 里有它们的副本。请 Codex 确认是被移动/删除了，还是当初根本没落到 Mac——若是后者，Day-2 的"已核实"需要重审。本次 TT-10 的两个文件已用取回 md5 实测落位，不受此影响。
10. **未定位的 Web 符号**（外围，不阻塞）：`tiltDeg()` 与 `playerPowerSweetBand()` 在 shots.js、config.js、game-config.js、rng.js、environments.js、game-flow.js、state.js、foundation.js、reaction.js、shot-motion.js、vision.js、runtime.js、setup.js、panels.js、index.html 中均未找到定义——前者只影响 latErr 的输入，后者只影响 overcharge/cosmic 判定，均不进入命中判定主表，故记为未定位、不猜测。`RackRushNotice` 的定义文件未定位（不在 RackRushSession.cs；应在 AiBA.Contracts 内）——本次 Check 直接驱动 launcher+sim，不依赖它；TT-11 报告称 notice 只有 made/points，swish 与 rim-in 无法区分，该结论与本次核对的驱动结算（只认 made 布尔值）一致。

## 6. Codex / AGY 接下来要做的事

1. **Unity 编译**：`ShotPhysicsParityAuditTests.cs` 未编译过（tt 无 Unity 环境）。若报 CS0102 之类，请在 Mac 上跑批处理编译定位——本次文件内无重复成员/类型（静态类 + 唯一类名），但引用的 API（`TrainingGymConfig.HoopCenter`、`ClassicRackRush` 构造、`IndoorBallFlight.Simulate`、`ShotRandom.Gaussian`）以编译为准。
2. **跑测试拿绿灯**：编辑器内调 `AiBA.Tests.Integration.ShotPhysicsParityAuditTests.Run()`，把完整 `Debug.Log` 贴回收件箱（逐带命中率 + oracle 对比 + 7 馆行 + PASS 行）。重点看 far 带（Web 0.275）与 out 带（luck 救援实测值），以及 sweet 带 Swish 占比是否 ≥85%。
3. **7 馆实拍**：Check 只验了 ideal 数值（7 馆全为 74.0）；飞行时间系数（雨 1.03、雪 1.02）与 rim 系数（死数据，§5.1）需真机/编辑器实拍确认手感差异是否存在。
4. **git commit**：测试文件 + 本报告（`docs/migration/TT-10-REPORT.md`）一起提交；注意类名不是 `*Check` 后缀，若检查运行器按后缀枚举需手动注册。
5. **定夺 §5 的 1、4、5 条**：rim 系数接不接入模拟；雨天噪声接不接通；meter 欠充阈值 0.65 还是 0.55。以及 §5.9：先前 4 个 Check 文件的去向。
6. **不做的事**：不要为让测试变绿而改 `Tolerance`、改样本数或改 oracle 常量；绿灯日志里的数字本身就是结论。

## 7. 预期绿灯日志（跑测试后应得的格式）

```
[AiBA][TT-10] driver settings: ideal 74, zone 6.05, flight 1.378366s, origin (0, 2.52, -0.37)
[AiBA][TT-10] venues: all 7 main venues ideal 74.0 (bias 0, noise 0); rainyCourt control 77.5; RimRestitutionScale is profile data only (launcher/sim do not read it)
[AiBA][TT-10] sweet |u|<=0.5: Unity made 250/250 (1.000), swish N/250, Web oracle made 250/250
[AiBA][TT-10] near 0.5<|u|<=1.0: Unity made N/250, swish N/250, Web oracle made N/250, Web table 0.625
[AiBA][TT-10] far 1.0<|u|<=1.8: Unity made N/250, swish N/250, Web oracle made N/250, Web table 0.275
[AiBA][TT-10] out 1.8<|u|<=2.5: Unity made N/250, swish N/250, Web oracle made 0/250 (Web table 0.000; Unity luck rescue expects ~0.04)
[AiBA][TT-10] lateral (perfect power): 0.00 Swish, 0.15 <kind>, 0.25 <kind>, 0.35 <kind> (log only; Web says miss), 0.45 <kind>
[AiBA][TT-10] difficulty oracle: boundaries + Easy/Hard under-save spot-checks pass
[AiBA][TT-10] PASS ShotPhysicsParityAuditTests: 1000-ball Monte Carlo (250/band) + lateral + 7 venues + driver settings, all within tolerance of the frozen web legacy table
```

## 附录：对齐点总表

| 项目 | Web | Unity | 结论 |
|---|---|---|---|
| 判定参照系 | legacy table（默认）；物理仅 `?physics=real`/extreme/cosmic | launcher + 物理模拟 | Unity 用物理复现 legacy 表的聚合命中率，逐带待测 |
| ideal（弧顶） | 74 | 74（驱动写死） | ✓ |
| zone（Normal/Curry） | 5.5 × 1.1 = 6.05 | 5.5 × 1.10 = 6.05 | ✓ |
| flight 秒 | (0.78+dist×0.062)×arc | 同式，1.378366s | ✓ |
| 随机源 | mulberry32 + Box-Muller | `ShotRandom` 逐字移植 | ✓ |
| 出手段顺序 | r → lateral → gauss → luck（物理路径） | 同序（ClassicRackRush.Launch） | ✓ |
| sweet 带 | 100% swish | 100% 命中（Swish 占比待跑测，断言 ≥85%） | 待跑测 |
| near/far 带 | 0.625 / 0.275 | 均衡聚合 0.6146，逐带待跑测（容差 ±0.08） | 待跑测 |
| out 带 | 0.000 | luck 救援期望 ~0.043 | 设计差异，已留容差 |
| 横向 | 离散降级 0.12/0.2/0.3 | 连续角度偏移 | 机制不同，方向一致 |
| 7 馆 ideal | 全 74.0（仅雨 +3.5） | 全 74.0（雨对照 77.5） | ✓（数值层） |
| rim 系数 | 无（`?rim=` 预设 + equalize） | 1.12–1.18 死数据 | ✗ 见 §5.1 |
| 雨天噪声 | 每球 U(-1,1.5)（Math.random） | withNoise=false，未接入 | ✗ 见 §5.4 |
| 欠充阈值 | extreme < ideal×0.55 | meter 分支 < ideal×0.65 | ✗ 见 §5.5 |
