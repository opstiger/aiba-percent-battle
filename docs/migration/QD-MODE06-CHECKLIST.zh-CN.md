# QD-03 绝杀时刻逐关验收卡

- **日期**：2026-12-05
- **任务 / 执行人**：QD-03 / QoderCN；验收人 Codex
- **代码基准**：`5bedbc8bc228ca32a2f4483c47585514130cecc8`（PR #18，`1.0.9 (19)`）
- **网页基准**：`71d350909d13859c5ad2626d4e6cedce5ad33c3c`（`v2.49.16`）
- **用途**：Codex/Tiger 拿本表按步骤走关，逐条记录。玩法修改归 Codex；角色与场地实现归 AGY。
- **证据标记**：
  - **现有自动化证据**：`LastShotRulesCheck` 或已记录的 Play Mode 结果。
  - **待真机 / 待逐关画面对照**：本卡不替负责人结项。
  - 源码发现与画面实测分开写；未知项写「待查」。

---

## 一、共用操作（只写一次）

### 1. 进入与切关

- **进入 Last Shot**：开始菜单选 Last Shot → `Start Last Shot 5v5`。Start 命令走 `BeginDailyChallenge()`，固定进入**当日挑战**（4 个每日关卡按 UTC 日期轮转），不是菜单里预选的关。
  - Unity：`TrainingGymRackRushDriver.cs:194`，`LastShotLiveController.cs:150`。
  - 网页：`src/modes/last-shot/config.js:321`（`DAILY` 4 关）、`:333`（UTC 轮转）。
- **切到指定关**：进入对局后用左上 `Stage N/5` 按钮循环 `AllChallenges`，会重开该关。切关会把当前正式尝试结算为 abandon；之后的尝试是练习，不计当日成绩。
  - Unity：`TrainingGymHudPlaceholder.cs:238`，`LastShotLiveController.cs:134`。
- **Off-ball 不进每日轮转**：`AllChallenges` 有 5 关，`DAILY` 只有前 4 关。`ls-offball` 需要用 Stage 按钮切到 `5/5`，或测试入口 `BeginPractice(4)`。
  - Unity：`LastShotSession.cs:238`、`:246`。
- **重试**：暂停或结算页 `Retry Run` → `BeginPractice(当前关)`，时钟、比分、犯规与罚球状态重置。
  - Unity：`TrainingGymRackRushDriver.cs:136`。
- **退出**：`Quit to Menu` 清空当前对局；正式尝试未完成会结算为 abandon。

### 2. 输入（触控 / 体感）

- **蓄力**：按住蓄力，条走到 **67–82%**（74 ± 7.5）松手；提前/过晚松手会改判。
  - Unity：`TrainingGymHudPlaceholder.cs:319`，`LastShotSession.cs:374`。
- **取消**：暂停会先取消蓄力再冻结时钟。
  - Unity：`TrainingGymRackRushDriver.cs:215`。
- **体感**：沿用 G4 固定黄/绿区。双手在下方黄区停留后蓄力，任一手进入上方绿区出手；Last Shot 使用同一套 `RackRushCommand`。
- **Off-ball**：肩部横移控制球员横向位置；双手举过肩 ≥ 65 ms 要球，球飞行 0.48 s 后进入接球投篮；出手点取玩家当前站位。
  - Unity：`LastShotLiveController.cs:266`、`LastShotSession.cs:338`。
  - 网页：`src/modes/last-shot/offball.js:145`。

### 3. 判罚与结算规则

- **所有剧情出手按三分计**；目标分 = 客队分 − 主队分 + 1。
  - Unity：`LastShotRules.cs:143`、`:151`。
- **普通投篮**：命中 +3；未命中 0。
- **投篮犯规**：
  - 非 and-one：3 次罚球；and-one：命中后 1 次加罚。
  - 罚球停表；罚球期间可正常蓄力/出手。
  - Unity：`LastShotSession.cs:402`、`:460`。
- **结果判定**（`LastShotRules.Resolve`）：
  - 得分 ≥ 目标分 → `MadeAndWon`（GAME WINNER）。
  - 得分 = 目标分 − 1 且 > 0 → `Overtime`（TIE GAME · OVERTIME）。
  - 得分 0 → `Missed`。
  - 传球被断 → `Intercepted`；未在蜂鸣前出手 → `Timeout`。
  - Unity：`LastShotRules.cs:159`。
- **压哨**：蜂鸣前已松手，球继续飞行并有效；未松手直接进 `BuzzerExpired`。
  - Unity：`LastShotSession.cs:381`、`:512`。
- **T-Mac**：每段按 3 / 4（3+1）/ 3 / 3 计；只有全部命中并完成第 2 段加罚，才会 68:76 → 81:80。
  - Unity：`LastShotSession.cs:254`，`LastShotTmacCampaign.cs:216`。

### 4. 结果页、回放与暂停

- **结果标题**：`GAME WINNER!` / `PASS INTERCEPTED` / `TIE GAME · OVERTIME` / `BUZZER EXPIRED` / `LAST SHOT COMPLETE`。
  - Unity：`TrainingGymHudPlaceholder.cs:474`。
- **回放**：结算后可 `Replay Last Shot`，按原出手轨迹重播；Last Shot 不启用摄像小窗合成。
  - Unity：`LastShotLiveController.cs:213`、`TrainingGymRackRushDriver.cs:50`。
- **暂停**：时钟冻结、蓄力取消；恢复后继续；重试重置整关。

### 5. 每关的判定口径

- 「通过」需同时满足：**比分/结算符合本表预期** + **该行人工画面点无阻塞性异常**。
- 结算不符：先记为源码/规则发现（附两端行号），不要直接改代码。
- 画面不符：记为画面实测，附机位、时间戳、截图路径；角色/场地问题归 AGY，玩法调用归 Codex。

---

## 二、五个入口（`LastShotSession.AllChallenges` 顺序）

| # | 入口（ChallengeId） | 开始条件 | 关键操作 | 预期比分 / 结算 | 最需人工看的一个画面点 | 两端参考 | 证据状态 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | THE LAST SHOT（`ls-tribute-finals`） | 85:86，7.0 s；传球在 4.6 s，接球后约 2.4 s 出手窗；右侧 45°（Spot 3） | 等核心分球 → 接球蓄力到 67–82% → 松手；可暂停/重试 | 命中 3 分 → **88:86 GAME WINNER**；未中 → LAST SHOT COMPLETE；蜂鸣未出手 → BUZZER EXPIRED；犯规罚球 1 中 → 86:86 加时，2 中以上 → 胜 | 核心被包夹后分球到右侧 45°，**接球瞬间双手与球贴合、防守人是否挡住篮筐视线** | 网页 `config.js:19`；Unity `LastShotSession.cs:217`、`LastShotChoreographyData.cs` `ls-tribute-finals` | 规则/比分：现有自动化证据（`LastShotRulesCheck.cs:132`）；画面：待逐关画面对照；真机：待真机 |
| 2 | GAME SEVEN（`ls-game-seven`） | 98:100，6.4 s；传球在 4.2 s；弧顶（Spot 2） | 接球 → 蓄力 → 松手；目标 3 分 | 命中 → **101:100 GAME WINNER**；未中 → 失手；犯规 2 罚全中 → 100:100 加时（已有自动证据）；3 罚全中或 3+1 → 胜 | 弧顶接球时**正面防守人是否压住视线/挡篮筐**，以及接球脚步不滑 | 网页 `config.js:79`；Unity `LastShotSession.cs:221` | 规则：现有自动化证据（`:135`）；画面：待逐关画面对照；真机：待真机 |
| 3 | CORNER BURIED（`ls-corner-buried`） | 104:104，5.4 s；传球在 3.6 s；左底角（Spot 0） | 接球 → 蓄力 → 松手；目标 1 分 | 命中 → **107:104 GAME WINNER**；未中 → 失手；犯规 1 罚命中 → 胜（自动证据）；没有加时路径 | 左底角**双脚与边线距离**、接球后篮筐/篮板是否被防守人或支架遮挡 | 网页 `config.js:125`；Unity `LastShotSession.cs:225` | 规则：现有自动化证据（`:138`）；画面：待逐关画面对照；真机：待真机 |
| 4 | T-MAC 35s（`ls-tmac-35s`） | 68:76，39.0 s 起，四段自动推进（见下表） | 每段接球/运球后蓄力 → 67–82% 松手；第 2 段命中后完成加罚 | 全中 → **81:80 Won**；任一段未中 → Missed；蜂鸣未出手 → TimedOut | **第 2 段 3+1：命中 → 犯规吹停 → 加罚**的连续性，以及加罚前后比分 74:78 → 75:78 | 网页 `config.js:171`（四段 `:171`–`:253`，配置 `:262`）；Unity `LastShotTmacCampaign.cs:60`、测试 `LastShotRulesCheck.cs:506` | 规则/比分：现有自动化证据（81:80，`:554`）；画面：待逐关画面对照；真机：待真机 |
| 5 | 弱侧的十二秒（`ls-offball`） | 98:100，12.0 s；开局 LivePlay 等待玩家要球；体感横移可用 | 肩部横移摆脱 → 双手举过肩要球 → 传球 0.48 s → 接球蓄力 → 松手 | 命中 → **101:100 GAME WINNER**；传球被断 → PASS INTERCEPTED；蜂鸣前没要球/没出手 → BUZZER EXPIRED；无犯规路径 | **双手举过肩 → 传球线路 → 接球**这一段：防守人拦截边界是否和画面一致，接球点是否在玩家脚下 | 网页 `config.js:308`、`offball.js:145`；Unity `LastShotSession.cs:338`、`LastShotLiveController.cs:266` | 规则：现有自动化证据（`LastShotRulesCheck.cs:82`）；体感/画面：待真机；真机：待真机 |

> 说明：表中「犯规」为随机分支，不要求每次走关都触发；触发时按对应罚球数核对结算即可。得分显示以 HUD `主队:客队` 为准。

---

## 三、T-Mac 四段细分

| 段 | 时钟与窗口 | 开始与关键操作 | 预期比分 / 结算 | 最需人工看的画面点 | 两端参考 |
| --- | --- | --- | --- | --- | --- |
| 1 · 绕掩护接球干拔 | 39.0 s 起；Live 4.8 s，传球 2.2 s；过场后 31.0 s | 无球反跑 → 接球 → 蓄力 → 松手 | 命中 3 分 → **71:76**；过场对手 +2 → **71:78**；未中 → 结束 | 反跑接球点、起跳与球手贴合；替补席/观众演出是否抢镜 | 网页 `config.js:171`；Unity `LastShotTmacCampaign.cs:62`；测试 `:517` |
| 2 · 运球借掩护 3+1 | 31.0 s 起；Live 6.7 s；过场后 16.0 s | 自主运球 → 蓄力 → 松手；命中后等犯规吹停 → 加罚（停表） | 命中 3 分 → **74:78**；加罚命中 → **75:78**；过场对手 +2 → **75:80**；投篮未中或加罚未中 → 结束 | **犯规吹停 → 罚球站位 → 加罚入网**的连续性；比分在罚球前后不应跳变 | 网页 `config.js:197`；Unity `:63`；测试 `:531` |
| 3 · 运球迎射三分 | 16.0 s 起；Live 4.8 s；过场后 7.5 s | 接球/运球 → 蓄力 → 松手 | 命中 3 分 → **78:80**；抢断过场对手 +0；未中 → 结束 | 抢断演出与下一段球权衔接；过场结束后球员站位是否复位 | 网页 `config.js:219`；Unity `:64`；测试 `:548` |
| 4 · 抢断一条龙绝杀 | 7.5 s 起；Live 5.8 s；结束 0.0 s | 运球推进 → 蓄力 → 松手 | 命中 3 分 → **81:80 Won**；未中/蜂鸣未出手 → 结束 | **压哨灯亮与球入网的先后**；81:80 结果面前后镜头是否穿帮 | 网页 `config.js:241`；Unity `:65`；测试 `:554` |

> T-Mac 每一段都要求「松手发生在该段窗口/比赛钟归零之前」；第 4 段结束后才进最终结算。

---

## 四、源码发现（与画面实测分开记录）

1. **Start 固定进当日挑战**：菜单里的 `Stage` 按钮只在进对局后出现；Start 走 `BeginDailyChallenge()`，不会接着菜单索引。要打指定关，先 Start 当日，再用场内 Stage 切换（会放弃当日正式成绩）。待 Codex 确认是否符合预期。
   - `TrainingGymRackRushDriver.cs:193`、`LastShotLiveController.cs:134`。
2. **Off-ball 依赖体感**：没有有效 `LastShotOffBallSample` 时，`Update()` 在 LivePlay / CatchAndShoot 直接 return，比赛钟不前进，也不会自动传球或超时。触控单玩 Off-ball 会停住；自动测试是直接调 `ReceiveOffBallPass`，不覆盖这条路径。待真机确认是否要有触控兜底提示。
   - `LastShotLiveController.cs:352`；测试 `LastShotRulesCheck.cs:82`。
3. **种子口径不同**：Unity `BeginChallenge` 用 `DateTime.UtcNow.Ticks` 播种，网页每日挑战用 `hashSeed(date|challengeId)`。同一关每次进入的犯规/干扰随机分支可能不同；本卡只要求固定**输入**，不要求固定**结果**。是否需要对齐种子待 Codex 确认。
   - `LastShotLiveController.cs:170`；网页 `config.js:441`。
4. **T-Mac 第 2 段起手即进入可投状态**：`SelfDribble=true` 时直接进 `CatchAndShoot`，没有等待运球动作完成；网页有自主运球推进演出。属于画面待对照项，不是规则错误。
   - `LastShotTmacCampaign.cs:113`、`:285`；网页 `config.js:196`。
5. **罚球数**：Unity 普通犯规 3 罚、and-one 1 罚；本卡按 Unity 规则写预期。网页端是否同口径由 Codex 在同轮对照时确认。

---

## 五、走关记录模板

```text
关卡 / 段：
版本与构建源：1.0.9 (19) / 5bedbc8
设备与系统：
输入方式：触控 / 体感
开始时钟与操作：
实际比分与结算：
是否符合预期：
人工画面点：
截图/录屏路径：
源码发现（如有）：
未执行项：
```

**本卡结论：规则与比分大部分已有自动化证据；逐关画面与真机仍待执行。本卡不改变任何任务状态，由 Codex 按链接抽查后确认。**
