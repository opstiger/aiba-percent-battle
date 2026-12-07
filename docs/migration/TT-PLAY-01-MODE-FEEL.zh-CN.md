# TT-PLAY-01 · 三个主模式的手感口径对照短表

- 基准：Web 冻结基线 `71d3509`（v2.49.16）
- Agent: Muse (tt) / Model: Muse Spark
- 日期：2026-12-06
- 说明：Unity 侧为 Mac 本地检出常量；29 = `81efac4`（1.0.19，总表 2026-12-06 19:2x 更新），本文 Unity 侧与 81efac4 是否一致请 Codex 核对。Unity 的甜区/蓄力速率是构造注入的 `RackRushShotSettings`，本组文件未给出具体数值，只对照公式与结构。
- 范围：投篮机（Rack Rush，含经典闯关与 SPEED 100）、百分竞速（Percent Battle）、三分赛（Contest）。共用投篮逻辑见 `shots.js`。

## 0. 共用底数（Web，三模式通用）

| 项目 | Web 数值 | 出处 |
|---|---|---|
| 理想力度（普通 / 深远 / 中场） | 74 / 86 / 94 | `game-config.js:38` |
| 甜区半宽 zone = 难度 zone × 球员 window（练习 ×1.5） | 见 §1 | `game-config.js:114-117` |
| 蓄力速率 rate = 难度 fill × 球员 speed × (1−0.12×wetness) | 见 §1 | `game-config.js:118-121` |
| 甜区时刻 peak = ideal / rate + 0.08（秒） | 见 §1 | `shot-physics.js:8-12` |
| 落地 = peak + 0.36；自动出手 auto = land − 0.07 = peak + 0.29 | 见 §1 | `shot-physics.js:8-12` |
| 完美（空心）\|err\| ≤ zone×0.5；近圈 \|err\| ≤ zone；远圈 \|err\| ≤ zone×1.8；之外 miss | `shots.js:411-412`、`shots.js:492` | |
| 甜区内圈显示 = ideal ± zone×0.5；外圈 = ideal ± zone | `shots.js:153-156` | |
| 物理模式误差归一 u = err / max(0.5, zone)，完美 \|u\| ≤ 0.5 | `shots.js:378-392`、`shots.js:498` | |
| 雨天理想力度 +3.5（`weatherAdjustedIdeal` 定义未在冻结文件集中找到） | `config.js:52-55` | |

注：TT-AVA-04 的 0.859s / 0.769s 与上式一致：全明星难度 star30（speed 1）peak = 74/95 + 0.08 = 0.859s；curry（speed 1.13）peak = 74/107.35 + 0.08 = 0.769s。flow 曲线只改动作时序，不改 peak / 自动出手判定（`shot-physics.js:21-33`）。

## 1. 甜区

### 1.1 Web：难度 × 球员 profile

| 难度 | zone（半宽，力度点） | fill（蓄力速率） | 出处 |
|---|---|---|---|
| 新秀 easy | 11 | 80 | `config.js:5` |
| 全明星 normal | 5.5 | 95 | `config.js:6` |
| 名人堂 hard | 3.2 | 110 | `config.js:7` |

球员 window / speed 乘数（`config.js:87-110`）：默认 profile speed 1、window 1；star30 未列入 `SHOT_PROFILES`，取默认（speed 1、window 1）；curry speed 1.13、window 1.1；korver window 1.12 最大、v15 window 0.92 最小。

全明星难度、普通球（ideal 74）换算成时间：

| 球员 | zone | 甜区（力度） | 完美区（力度） | 甜区时刻 peak | 甜区半宽（时间） | 完美半宽（时间） |
|---|---|---|---|---|---|---|
| star30（默认） | 5.5 | 68.5–79.5 | 71.25–76.75 | 0.859s | ±0.058s | ±0.029s |
| curry | 6.05 | 67.95–80.05 | 70.98–77.03 | 0.769s | ±0.056s | ±0.028s |

深远球（ideal 86）、中场球（ideal 94）的 peak：star30 为 0.985s / 1.069s；curry 为 0.881s / 0.956s。甜区半宽（时间）= zone / rate，不随 ideal 变。

### 1.2 三模式甜区差异（Web）

| 模式 | 甜区定义 | 各点位 / 决胜球差异 |
|---|---|---|
| 投篮机 | 与上表相同；甜区只由难度 × 球员 profile 决定 | 无点位差异（单点投篮）。最后 10 秒只加分，不改甜区（`rack-rush.js:355`） |
| 百分竞速 | 与上表相同 | 点位只改 ideal：普通点 74、彩球点 86、中场 94（`game-config.js:62-71`），zone 公式不变；深远/中场球 peak 更晚（§1.1） |
| 三分赛 | 与上表相同 | 各架 ideal 相同（普通 74）；深远球 ideal 86（`game-config.js:38`、`shots.js:120-130`）；决胜球为深远三分，ideal 86（`contest.js:207`）。花球架只改分值（2 分），不改甜区（`shots.js:120-130`） |

### 1.3 Unity 本地检出对照

| 项目 | Unity 本地检出 | 与 Web 的差异 |
|---|---|---|
| 理想力度 | 百分竞速各点 74 / 86 / 94，与 Web 一致（`GameModeRules.cs:40-57`）；其余模式用注入的 `settings.IdealPower`（`ClassicRackRush.cs:258-262`），本组文件无数值 | 百分竞速一致；其余模式无法逐项核对 |
| 甜区半宽 / 蓄力速率 | 注入的 `settings.SweetZone` / `settings.ChargeRate`（`ClassicRackRush.cs:11-13`），本组文件无数值 | 无法逐项核对，需 Codex 给注入值 |
| 误差归一 | powerError = (Power − ideal) / max(0.5, SweetZone)（`ClassicRackRush.cs:687`） | 与 Web u 公式一致 |
| 完美带 | `IndoorShotLauncher.cs` 以 \|error\| ≤ 0.5 为 Assist 带（`IndoorShotLauncher.cs:125-135`），与 Web \|err\| ≤ zone×0.5 同阈值；Assist 0.12 / LongScale 0.38 / Jitter 0.05 / LuckChance 0.25 与 Web `ball-physics.js:497-502` 一致 | 一致 |
| 场地修正 | `ActiveIdealPower` 经 `physicsProfile.EffectiveIdealPower` 调整（`ClassicRackRush.cs:258-262`）；飞行时间 × `FlightTimeMultiplier`（`ClassicRackRush.cs:252-256`），数值未在本组文件给出 | Web 无场地 ideal 修正（只有天气 +3.5）；Unity 多一层场地修正，需核对具体系数 |
| 飞行时间 | (0.78 + dist×0.062) × 1.10，固定（`GameModeRules.cs:103-110`） | Web 按球员弧线缩放 ×0.90–1.16（`config.js:252-258`）：star30（arc 1）Web ×1.0，Unity ×1.10；curry（arc 1.1）两者均为 ×1.10。**除 curry 外，Unity 球飞得比 Web 慢 10%** |
| 甜区时刻 / 自动出手 | 本组文件无 peak / auto-release 对等物 | **Unity 无甜区时刻与自动出手概念**（见 §2.3） |

## 2. 输入起止

### 2.1 Web（三模式共用 `startCharge` / `doRelease`，`shots.js:219-248`）

| 环节 | 规则 | 出处 |
|---|---|---|
| 开始蓄力条件 | 须 `G.canShoot`（球已到手）、未在蓄力、未走动、无 cutAway / battleCut；百分竞速还须当前点位有库存；上一球仍在飞（cosmic）时拒绝 | `shots.js:219-225` |
| 能否提前按 | 不能。`canShoot` 在出手后即置 false（`shots.js:522-556`），须等补球完成（`readyBall` → `startPass`）后才可再按；`startPass` / `walkTo` 定义未在冻结文件集中找到 | `shots.js:558-568` |
| 松手判定 | 松手即 `doRelease`，当场结算，无补按、无二次蓄力 | `shots.js:239-248` |
| 按住不放 | 顶点后继续蓄力会累积 late，`releasePower` 对顶点后新增力度打折（`shot-physics.js:120-126`）；按到 auto 时刻自动出手：star30 全明星 1.149s、curry 1.059s（peak + 0.29，与 100/rate + 0.09 取大者） | `shot-physics.js:117` |
| 超蓄 | 力度超过 `playerPowerSweetBand().end` 判 overcharged；连续 5 次触发宇宙弧线（`playerPowerSweetBand` 定义未在冻结文件集中找到） | `shots.js:452-455` |
| 横向误差 | 倾斜 + 手抖；\|lat\| > 0.12 降级 swish，> 0.2 降级为 rimout，> 0.3 直接 miss | `shots.js:405-410` |

### 2.2 三模式输入差异（Web）

| 模式 | 计时 / 犯规 | 超时处理 |
|---|---|---|
| 投篮机 | 闯关 30/35/40/40/45/30s（`config.js:10-16`）；SPEED 100 不限时、净计时冲 100 分 | 时间到且在蓄力 → 自动出手 `doRelease(true)`（`rack-rush.js:416-420`）；否则等最后一球飞完结算（`rack-rush.js:424`） |
| 百分竞速 | 无计时，先到 100 分胜；净计时只作成绩 | 无超时犯规 |
| 三分赛 | 单轮 70s（`contest.js:80`）；70s 内投完 27 球 | 计时归零后的结算触发在主循环，未在冻结文件集中找到；`endRound` 本身见 `contest.js:126-145` |

### 2.3 Unity 本地检出对照

| 项目 | Unity 本地检出 | 与 Web 的差异 |
|---|---|---|
| 开始蓄力 | `BeginCharge` 须 `CanShoot`（有球在手、未暂停、未蓄力）（`ClassicRackRush.cs:190`、`288-290`） | 条件基本一致（Unity 无走动 / cutAway 概念） |
| 松手 | `Release` 后 6 tick（0.1s）才真正发射（`ReleaseDelayTicks = 6`，`ClassicRackRush.cs:80`、`551`） | **Web 松手当帧结算；Unity 松手后有 0.1s 延迟** |
| 取消蓄力 | `CancelCharge`：蓄力中可取消，不出手、不耗球（`ClassicRackRush.cs:295-296`） | **Web 无取消操作**，只能等自动出手或松手 |
| 按住不放 | 无自动出手；`Power` 封顶 100，可一直按住（`ClassicRackRush.cs:192`） | **Web 按到 peak+0.29s 强制自动出手；Unity 可按住满条等蜂鸣器** |
| 顶点后打折 | 本组文件无 `releasePower` 对等物 | Web 有 late 折扣，Unity 无 |
| 超蓄 / 宇宙弧线 | 本组文件无 overcharge / cosmic 概念（`IndoorShotLauncher.cs:68-72` 只有超蓄加深落点） | Web 有，Unity 无 |
| 超时 | 蜂鸣器时若在蓄力 → `QueueRelease`（`ClassicRackRush.cs:330-335`） | 与 Web 投篮机一致 |
| 投篮条隐藏 | 经典闯关与 Web 一致（L1/L2 全显；L3 10s 后藏；L4 第 5 球后藏，`ClassicRackRush.cs:178-185`）；**SPEED 100 与百分竞速在 Unity 恒显示** | **Web：SPEED 100 第 3 球后隐藏（`rack-rush.js:376-383`）；百分竞速前 5 球后隐藏（`shots.js:147` 提示文案，`barHiddenFor` 定义未在冻结文件集中找到）。Unity 这两处未隐藏** |

## 3. 补球时点

### 3.1 Web

| 模式 | 下一球到手 | 最快出手间隔 | 出处 |
|---|---|---|---|
| 投篮机 | 助理供球：出手后 `readyIn = max(0.06, feed − expectedCharge − RACK_PICKUP_SECONDS)` 秒后 `readyBall()`，还须上一球已落地且身体已平衡（`shots.js:545-546`、`rack-rush.js:397-407`）；`feed` 按关卡 1.35 → 0.90s（`config.js:10-16`）；SPEED 100 feed 按难度 1.16 / 1.06 / 0.96（`shots.js:544`）。`RACK_PICKUP_SECONDS` 定义未在冻结文件集中找到，若取 Unity 的 0.64s，则全明星 star30 L1 的 readyIn 为 0.06s（下限值） | 约 0.06s（下限）+ 落地等待；供球动画本身约 1.22s（`rack-rush.js:198-232`），回球滚动 1.7s（`rack-rush.js:136-152`） | |
| 百分竞速 | 出手后落地等待 260ms → `readyBall()`（`shots.js:530-536`）；普通点每点 5 球库存，打空后 10s 恢复（`game-config.js:43-50`、`percent-spots.js:41-49`）；彩球点每点 1 球，10s 恢复；中场 10 分须等节点触发 | 库存充足时约 0.26s + 传球动画（`startPass` 定义未在冻结文件集中找到，时长未知）；点位打空 → 自动换最近可用点（`percent-spots.js:112-121`），换点须走路（`walkTo` 定义未在冻结文件集中找到） | |
| 三分赛 | 同点下一球：落地等待 260ms 后 `readyBall()`；换架：落地等待 200ms 后 `walkTo` 走过去再 `readyBall()`（`shots.js:555-556`）；27 球顺序固定：5 架 × 5 球 + 2 颗深远球（第 1、2 架后各 1 颗，`shots.js:120-130`） | 同架约 0.26s + 传球动画；换架另加走路时间（时长未在冻结文件集中找到） | |

### 3.2 百分竞速 AI 对手节奏（Web，是否影响我方补球）

- **不影响我方补球**：对手是独立状态机（`percent-opponent.js`），我方补球只走自己的 `readyBall` / 库存逻辑。
- 对手单球周期：传球 0.42–0.78s（`percent-opponent.js:150-153`）＋ 蓄力 `shootDur = clamp((0.9 − 难度 ai×0.5) / 球员 speed, 0.5, 1.08)`（全明星 star30 为 0.9s，`percent-opponent.js:165-168`）＋ 落地约 0.58s（`percent-opponent.js:330-336`）＋ 冷却 0.25–0.75s（`percent-opponent.js:337-340`），换点另加走路 0.35–1.6s（`percent-opponent.js:293-299`）。合计约 2.1–3.0s/球（不换点）。
- 对手点位配额：普通点 5 球、彩球点 1 球、中场 1 球；冷却：普通 2.1s、彩球 10s、中场 7.2s（`percent-opponent.js:128-137`）；无球可投时等 0.38s（`OPP_SPOT_EMPTY_WAIT`，`game-config.js:47`）。
- 对手命中率：`aiProb(r)` 定义未在冻结文件集中找到，无法核对数值；中场命中率约为普通点的 22%（`percent-opponent.js:219-222`）。

### 3.3 Unity 本地检出对照

| 项目 | Unity 本地检出 | 与 Web 的差异 |
|---|---|---|
| 投篮机补球 | `nextPickup = 释放 tick + (max(0.06, feed − ideal/rate − 0.64) + 0.64)s`（`ClassicRackRush.cs:705-707`）；架上 ≤3 球时每 74 tick（1.23s）补一颗，另加 14 tick（0.23s）助理复位（`ClassicRackRush.cs:83-84`、`434-439`） | 公式结构与 Web 相同（若 Web `RACK_PICKUP_SECONDS` = 0.64 则数值一致，待核对）；Unity 的 1.23s 补架间隔与 Web 1.22s 供球动画基本一致 |
| 关卡间隔 | `BetweenLevelsTicks = 258`（4.3s）（`ClassicRackRush.cs:85`） | Web 关卡间隔为结算面板 1.45s（`rack-rush.js:440-445`）；**Unity 关间 4.3s，比 Web 长约 2.85s** |
| SPEED 100 上限 | 300s 封顶（`Speed100MaxTicks`，`ClassicRackRush.cs:87`） | Web SPEED 100 无时间上限 |
| 百分竞速补球 | 同投篮机公式（取 L1 feed 1.35s），全明星 star30 约 0.70s；库存与 Web 一致：普通 5 球、彩球 1 球、10s 恢复（`ClassicRackRush.cs:92`、`562-570`）；中场球拿球即消耗 `SuperStock`（`ClassicRackRush.cs:417-419`） | Web 百分竞速补球为落地 260ms + 传球动画（时长未知）；Unity 为固定约 0.70s。机制不同，需实测对齐 |
| 三分赛补球与换架 | 无走路：架空即换下一架并立即 `TakeBall()`（`ClassicRackRush.cs:421-432`）；总球数 **25**（`ContestTotalBalls`，`ClassicRackRush.cs:89`） | **Web 27 球（含 2 颗深远球）；Unity 25 球，无深远球**。Web 换架要走路，Unity 瞬切 |
| 三分赛花球架 | 固定第 3 架（`ContestMoneyRack = 3`，`ClassicRackRush.cs:90`）；每架第 5 球也是花球（`ClassicRackRush.cs:548-549`） | Web 花球架随机（种子决定，`contest.js:79`）；其余规则一致（整架花球 + 每架第 5 球花球） |
| 三分赛晋级线 | `LevelTarget = 20`，得分 ≥20 算通过（`ClassicRackRush.cs:175-176`） | Web 三分赛无分数通过线，半决赛前 2 晋级（`contest.js:196-201`） |
| AI 对手节奏 | 固定间隔：新秀 195 tick（3.25s）、全明星 162 tick（2.7s）、名人堂 132 tick（2.2s）（`ClassicRackRush.cs:636-644`）；命中率基数 0.56（全明星），深远 ×0.64、中场 ×0.34（`ClassicRackRush.cs:654-668`） | Web 为传球 + 蓄力 + 落地 + 冷却的分段动画（约 2.1–3.0s/球）；Unity 为固定间隔抽象。节拍接近，机制不同；Web 对手命中率 `aiProb` 未在冻结文件集中找到，无法逐项核对 |

## 4. 最关键的差异（请 Codex 核对）

1. **三分赛球数与深远球缺失**：Web 27 球（含 2 颗 ideal 86 的深远球）；Unity 本地检出 25 球、无深远球，且花球架固定为第 3 架（Web 随机）。若 29 构建沿用此检出，三分赛的手感与得分结构与 Web 不一致。
2. **输入没有自动出手与取消的不对称**：Web 按住到 peak+0.29s 强制自动出手、无取消；Unity 无自动出手、但有 `CancelCharge` 取消蓄力，另加 0.1s 松手延迟。长按与取消的手感口径完全不同。
3. **SPEED 100 / 百分竞速的投篮条**：Web 在第 3 球 / 前 5 球后隐藏投篮条；Unity 本地检出恒显示。
4. **飞行时间 ×1.10**：Unity 固定 ×1.10；Web 按球员弧线 ×0.90–1.16，star30 等默认弧线球员在 Unity 飞得慢 10%。

## 5. 未在冻结文件集中找到（未猜测）

- `weatherAdjustedIdeal`、`barHiddenFor`、`playerPowerSweetBand`、`RACK_PICKUP_SECONDS`、`startPass`、`walkTo`、`aiProb` 的定义；`SHOT_FLOW_*` 常量与 `shotFlowJump` 的定义；三分赛 70s 计时归零的触发位置；百分竞速传球动画时长；Unity `RackRushShotSettings` 的注入数值、`VenuePhysicsProfile`（`FlightTimeMultiplier` / `EffectiveIdealPower`）的具体系数。
