---
AIGC:
    Label: "1"
    ContentProducer: 001191440300708461136T1XGW3
    ProduceID: 1e448e7f8af5c12bcad3967c3c98efa7_147d0d74f19b11f189f7525400f8a581
    ReservedCode1: kVY5tLfFTNbzZMPAD1YSg0Sta8E265NJGZQ5T/kVfHz3Bg3s9WuSnIyTwTTIFWDn7l0YtetYW34j4q1wC07aDPiRa7pH5u8kTcMZ+EyDx5jAqrRXWvAk1BLUhDG7j/O4WIK+ac/LYoZrDzutJb2HZDwB6IG+NF+z8u465sGxS4Qsgb5F+HeBkjDz8uw=
    ContentPropagator: 001191440300708461136T1XGW3
    PropagateID: 1e448e7f8af5c12bcad3967c3c98efa7_147d0d74f19b11f189f7525400f8a581
    ReservedCode2: kVY5tLfFTNbzZMPAD1YSg0Sta8E265NJGZQ5T/kVfHz3Bg3s9WuSnIyTwTTIFWDn7l0YtetYW34j4q1wC07aDPiRa7pH5u8kTcMZ+EyDx5jAqrRXWvAk1BLUhDG7j/O4WIK+ac/LYoZrDzutJb2HZDwB6IG+NF+z8u465sGxS4Qsgb5F+HeBkjDz8uw=
---

# MARVIS-19 · 月球 (`lunarCrater`) & 圣诞 (`christmasEve`) 奇观演进与物理重力审计

> Agent: Marvis · Model: Marvis · 2026-12-07 Asia/Shanghai
> 分支 `g5-full-migration` · 只读代码复核，未改产品代码、未提交、未跑构建
> 代码基线：GRK-09 `f980a6f9`（已提交）；GRK-10 `ChristmasWestieAndTreeController.cs` / `Grk10ChristmasWestieVerify.cs`（仅 `git add`，**未提交**）
> Web 冻结版 `71d3509` / v2.49.16

## 结论

**NEEDS FIX（P0 × 1，P1 × 2，P2 × 2）** —— 控制器接线本身成立，但「日食」在真机比赛中不会发生，月球「1/6G 抛物线」在球体上不成立且与 Web 口径分叉，圣诞无任何实拍证据。

## 一、P0-1 · GRK-03 场馆演进在运行时无驱动源，月球日食/着陆器任务永不触发

| 事实 | 证据 |
| --- | --- |
| 进度唯一写入口 | `VenuePresetManager.cs:212 ApplyScoreProgression(float)` → `:222/:224/:231/:237/:242/:249` 逐个转发 `SetShotProgress(t)` |
| 该入口的调用方 | **仅** `Content/Editor/Grk03ProgressiveVenuesVerify.cs:115 mgr.ApplyScoreProgression(0.72f)`；运行时代码零调用（`grep -rn "SetShotProgress(" --include=*.cs` 排除 Editor/Tests 后只剩定义与 VenuePresetManager 内部转发） |
| 结果 | `ProgressiveVenuesEvolutionController.targetProgress` 恒 0（`ResetStateOnly()` 置 0），`progress` 经 `StepTime` SmoothDamp 恒 0 |
| 月球日食 | `:757 EclipseAmount = Smoothstep(0, 0.42f, 0.74f)` → **恒 0**；`LunarCraterWonderController.cs:313 eclipseRead = progressive.EclipseAmount` 也恒 0 → 玉兔光晕/地球高度日食调制整条失效 |
| 月球着陆器任务 | `ProgressiveVenuesEvolutionController.cs:238-244`：`missionTime` 需 `progress >= 0.24f || makesProxy >= 3` 才启动；`makesProxy` 仅由 `SetShotProgress` 提升 → **永不启动** |
| 圣诞暖灯树分级 | `ChristmasStages`（`:35`）按 `progress` 取档，`progress` 恒 0 → stage 恒首档；仅 `christmasDay += dt/62`（`:238`）自动升，故 `ChristmasNight` 仍能走高 |

**为什么这是 P0**：GRK-09 verify-log 的 `COMPOSE GRK-03 eclipseAmount=0.957`、`artifacts/grk-09/lunar-04-eclipse-compose.png` 都是在 Editor 里 `ApplyScoreProgression(0.72f)` 强推出来的，**真机一回合不会出现**。按 0 号铁律，该证据属假阳性。

**修法建议（供 Codex/AGY 定口径）**：在 `TrainingGymRackRushDriver` 的 `NoticePublished`（`ShotResolved` / `RunEnded`）里按 Web `world-wonders.js` 的真实公式喂 `ApplyScoreProgression(score01)`，或让 `ProgressiveVenuesEvolutionController` 自行订阅并计算 `makes/attempts`；不要只在 verify 里推。

## 二、P1-2 · 月球 1/6G 只作用于月尘粒子，球体仍是 1G，且 Unity 多出 Web 没有的 1.55× 飞行时间与 −6 功率偏置

| 项 | Web `71d3509` | Unity 现实现 |
| --- | --- | --- |
| 球体重力 | `src/gameplay/ball-physics.js:18 const G=9.8`，全馆共用，`:298-299 s.vy -= G*DT` 无场馆分支 | `Gameplay/IndoorBallFlight.cs:79 Gravity = 9.8`、`IndoorShotLauncher` 同常量 → **重力与 Web 一致，此项不算偏差** |
| 场馆级飞行时间 | 无（`git grep lunarCrater 71d3509 -- src` 无 flight/power/bias/gravity 命中） | `CourtPhysicsModifiers.LunarLowGravity.FlightTimeMultiplier = 1.55`，经 `ClassicRackRush.cs:274 ActiveFlightSeconds` 真实乘入 → 月球每次出手飞行时长 **+55%** |
| 场馆级功率偏置 | 无 | `IdealPowerBias = -6.0`，经 `ClassicRackRush.cs:280 EffectiveIdealPower`（`v = base + bias + noise`）真实生效 → 理想功率 **−6 点** |
| 1/6G 声明 | 月尘/静电属渲染层 | `LunarCraterWonderController.cs:423 main.gravityModifier = 0.166f`（月尘）、`:388 = 0.02f`（静电浮尘）——**1/6G 仅在此处成立** |
| `GravityScale = 0.165` | — | 全仓消费者只有 `CourtPhysicsModifiers.cs` 自身 + `Core03ModesCheck.cs:201` + `Qa02SoakBenchmarkCheck.cs:77`，**运行时零消费，属死参数** |

**判定**：交接文档「1/6G 抛物线」的表述不成立（球体是 1G，与 Web 相同）；真正的 Web 偏差是 Unity 额外加的 `1.55×` 飞行时间与 `−6` 功率偏置，会让月球甜区位置、出手手感与 Web `71d3509` 明显不同。需口径二选一：① 对齐 Web，删掉月球 `FlightTimeMultiplier/IdealPowerBias` 与死参数；② 保留低重力手感，则 Web 侧必须同步，且 `GravityScale` 必须真正接进 `IndoorBallFlight`。

## 三、P1-3 · GRK-10（圣诞）零实拍证据，且代码未提交

| 项 | 事实 |
| --- | --- |
| 证据目录 | 文档 `docs/migration/GRK-10-CHRISTMAS-WESTIE-TREE.zh-CN.md` 声称 `artifacts/grk-10/` 含 `00-westie-run.png`…`06-gifts-bounce.png` 等 7 张 720×1280 —— **`ls artifacts/grk-10` → No such file or directory，目录根本不存在** |
| 提交状态 | `git status --porcelain`：`A  Presentation/ChristmasWestieAndTreeController.cs`、`A  Content/Editor/Grk10ChristmasWestieVerify.cs`（仅 staged，**未进任何 commit**） |
| 构建状态 | 最新构建 `Builds/NightSprint-iOS` 时间 2026-12-06 23:12:59，早于 GRK-09 `f980a6f9` 与 GRK-10 工作区 → 两馆新内容**均不在任何构建里** |

**判定**：无实拍截图 + 未提交，按 0 号铁律不能给通过结论。

## 四、代码级通过项（成立，但不计真机通过）

1. **自动挂载与门控（GRK-09）**：`LunarCraterWonderController` `RuntimeInitializeOnLoadMethod(AfterSceneLoad)` + `FindFirstObjectByType` 单例守卫（`:126`）；`VenuePresetManager.cs:100 ActiveVenue = preset` 在 `ApplyVenue` 内先赋值，`:3810-3822` APlus 分支 `Resources.Load("AiBA/Venues/lunarCrater/lunarCrater_APlus")` 成功后 `:3821-3822 AttachProgressiveEvolution(VenuePresetKind.LunarCrater)` 再 `return` → GRK-03 在 APlus 早退路径**确有挂载**（与 GRK-03 文档 PIT-04 说明一致）。
2. **暂停门控**：GRK-09 `:306 paused = liveDriver.IsGameplayPaused || liveDriver.IsInMenu`；GRK-10 `:321` 同源；GRK-03 `:257-262` 同源；三者 `SetPaused` 切换一致。
3. **切场显隐**：GRK-09 `:275/:285/:290`、GRK-10 `:256-262/:300/:305` 均为 venue 变化时 `root.SetActive(false/true)`，宿主自身 DontDestroyOnLoad 不随 `ClearCustomVenue` 销毁，切场无残留 GameObject（粒子未逐个 Clear，属 P3 观察项）。
4. **事件接线**：GRK-10 `:1061 subscribedSession.NoticePublished += HandleNotice`，`:1095 notice.kind == RackRushEvent.RunEnded` 重置；GRK-09 打铁落尘读 `Session.CurrentShooterOrigin`（PIT-03 合规）；爆发粒子 `startColor` 用 `Color32`（PIT-01 合规）。
5. **GRK-09 证据真实存在**：`artifacts/grk-09/` 6 张 `lunar-0*.png` 实测 720×1280，`verify-log.txt` smoke **8/8**、`AuroraCurtainCount=2`、`AuroraStrength=0.92 streak=5`、`CAPTURE lunar load=APlus:...hare=True earth=True`；但**均为 Editor batchmode 采集，非真机**。

## 五、P2 级

- **P2-4 双飘雪叠层**：GRK-03 `ProgressiveVenuesEvolutionController.SnowFlakeCount = 420` 与其 `BuildChristmasFx` 雪系统未关，GRK-10 自建柔雪 `maxParticles=900 / rateOverTime=55`（`:686/:694`），两套各自按 night/pulse 调强度、无互斥开关 → 圣诞雪量不确定、移动端粒子预算叠加。
- **P2-5 玉兔/西高地/暖屋均为程序化代理**：Web `assets/lunar/jade-rabbit.glb`、`assets/christmas/coy-westie.glb`、`lodge-and-sleigh.glb` 均未接入；Web 西高地 `christmas-westie.js:107-119` 是 3 条 Catmull-Rom 路线 + 速度 `2.15–2.65 m/s` 的 run/idle/sniff/cheer 状态机，Unity 侧为胶囊狗代理。

## 六、附带核查（不在本项范围，仅记录）

`Presentation/AiBALocker3DPreviewRig.cs`（QD-17，未跟踪/staged）在 GRK-09 文档里被记为 `Color`→`uint` 参数错误。静态复核**未复现**：`:453 CreateLight(string, Vector3, uint, float, float)`，调用 `:423-425` 传 `0xfff2df` 等 uint 字面量，`light.color = Hex(color)` 中 `Hex(uint) → Color` 合法。是否可编译仍未验证（本轮未跑 Unity 编译，遵磁盘红线）。

## 七、验收清单

| 验收点 | 结果 |
| --- | --- |
| 月球 APlus 路径挂 GRK-03 | ✅ 成立（`:3821-3822`） |
| 月球 1/6G 抛物线 | ❌ 球体 1G（与 Web 同步），Unity 另有 1.55×/−6 偏置，`GravityScale` 死参数 |
| 月球日食 | ❌ 运行时 `EclipseAmount` 恒 0（P0-1） |
| 月球玉兔 | ⚠️ 状态机与门控成立，代理非 GLB，无真机 |
| 圣诞飘雪 | ⚠️ 与 GRK-03 叠层，无实拍 |
| 圣诞西高地小狗 | ⚠️ 代理 + streak 欢呼接线成立，无实拍 |
| 圣诞暖灯树 | ❌ stage 恒首档（progress 恒 0），仅 `ChristmasNight` 自动升 |
| 实拍截图（7 馆铁律） | ❌ 圣诞 0 张；月球 6 张为 Editor 采集 |

## 八、给 AGY 主控的高危摘要

1. **P0**：`ApplyScoreProgression` 无运行时调用者 → 月球日食、着陆器任务、圣诞暖灯树分级全部停在 0 档；GRK-09/GRK-03 verify 用 Editor 强推 0.72 出图，真机不可复现。请指定 progress 唯一真源（建议 `RackRushSession.NoticePublished`）。
2. **P1**：月球低重力口径分叉 —— Web `G=9.8` 无场馆偏置，Unity 加了 `1.55×` 飞行时间与 `−6` 功率；`GravityScale=0.165` 无消费者。请拍板「删偏置对齐 Web」或「Web 同步低重力」。
3. **P1**：GRK-10 零实拍、未提交、未入构建 —— 不可判通过。
*（内容由AI生成，仅供参考）*
