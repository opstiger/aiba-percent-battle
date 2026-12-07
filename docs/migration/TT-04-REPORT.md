# TT-04 完成报告 · 三分大赛完整赛制与全量中英 i18n

- 任务：TT-04（P0，Wave 2）
- 执行：Muse (tt)，2026-12-06 23:09–23:40 CST
- 授权：虎哥 2026-12-06 23:07 明确授权——分配给 tt 且目前没人做的待办，动手写代码
- 基准：冻结 Web v2.49.16（`71d3509`）：`src/modes/contest.js`、`src/gameplay/shots.js`（buildSeq）、`src/config.js`（SCENE_PRESETS）、`src/i18n.js`（93KB，1,498 行）
- 状态：已写完并回读验证。**未在 Unity 里编译过**（VM 上无 Unity、无 C# 编译器），待 Codex / AGY 在 Unity 里编译验证。

## 1. 交付文件

| 文件 | 字节数 | md5（取回副本实测） |
|---|---|---|
| `UnityProject/Assets/AiBA/Gameplay/ThreePointTournamentBracket.cs`（新建） | 31,740 | `4681a5a9b9b555fb7e4d81802eecdc10` |
| `UnityProject/Assets/AiBA/Gameplay/ThreePointTournamentBracket.cs.meta`（新建） | 59 | `115827c16becc92cd53fbdb2ad283e53` |
| `UnityProject/Assets/AiBA/Runtime/AiBALocalization.cs`（增补，3,218 → 6,329 字节） | 6,329 | `0afc1afa6f5e9cd27fad909502e351a7` |

- `.meta` 格式照 `PlayerArcPowerMeter.cs.meta`（`fileFormatVersion: 2` + GUID，无尾换行），GUID 为新生成的 `3d7d211f2463493681162789db4f39db`。
- 未碰：`AvatarShotMotionController.cs`、场馆预制体、`GameModeRules.cs`、`ClassicRackRush.cs`、`LastShotContest.cs`、`AGENTS.md`（只读）。未改 `TASKS-FOR-TT.md` 与总表（主 agent 统一写）。

## 2. 关键设计（3 条）

1. **纯规则状态机，与射击解耦**：`ThreePointTournamentBracket`（`AiBA.Gameplay` 命名空间，与同目录文件一致）是 `sealed class`，只用 `System` / `System.Collections.Generic`，**不依赖 UnityEngine**，不碰输入、动画、音频与投篮。调用方用 `BeginEntrantRound()` 拿到的 27 球序列 + 花球架驱动 `ClassicRackRush`（`GameModeKind.ThreePointContest`）打 live 轮，再用 `RecordRoundResult()` 回填；AI 轮由 `SimulateAiEntrantRound()` 就地模拟。阶段：`SemiFinal → Final → SuddenDeath → Complete`。
2. **27 球序列按 Web buildSeq 写死为常量并注释来源**：5 架 × 5 球，花球 = 整架花球架 + 每架第 5 球（共 9 颗花球），深远球在第 2 架后（deep 0）与第 3 架后（deep 1），顺序下标为深远 0 在 10、深远 1 在 16；分值普通 1 / 花球 2 / 深远 3，满分 40；每轮 70 秒。`BuildRoundSequence(moneyRack)` 为公开静态方法，Python 复算验证：27 球、总分 40、9 颗花球、深远下标 10/16，与 Web 一致。
3. **事件沿用 ClassicRackRush 的约定，不另起一套**：`Notices`（`IReadOnlyList<TournamentNotice>`，append-only + 自增 sequence）供 HUD/结算轮询，与 `ClassicRackRush.Notices` 同构；另在同一 `Publish` 路径上加了一个 `Action<TournamentNotice> NoticePublished` 推送事件（同一批 notice、同一批 kind，不是第二套系统）。晋级、平分、突然死亡等判定全部有公开 API：`BeginTournament / BeginEntrantRound / SimulateAiEntrantRound / RecordRoundResult / BeginFinal / BeginSuddenDeathRound / ResolveSuddenDeathRound / SimulateSuddenDeathAiMake`，以及 `Standings / ScoreOf / HasRecordedScore / Finalist / Outcome / WonBySuddenDeathMarathon`。

## 3. AiBALocalization.cs 增补键表（33 个：15 场馆 + 18 赛制）

来源标注：✅ = `src/i18n.js` 原文照录；🆕 = i18n.js 无此条，按既有风格新译；⚠️ = 见第 5 节未解决问题。

### 3.1 场馆名 `venue.<presetId>`（preset id 与 `src/config.js` SCENE_PRESETS 一一对应，共 15 个）

| 键 | 中文 | 英文 | 来源 |
|---|---|---|---|
| `venue.indoor` | 室内经典 | Classic indoor | ✅ i18n L330（后者生效；L82 另有 "Indoor classic"，见 §5.4） |
| `venue.theater90s` | 复古剧院 · 90s 转播 | Retro Theater · '90s Broadcast | 🆕 |
| `venue.outdoorSunny` | 霓虹 · 罪城街区 | Neon · Vice Block | ✅ i18n L1244 |
| `venue.rainyCourt` | 雨天 · 京都雨巷 | Rainy Day · Kyoto Rain Alley | 🆕 |
| `venue.flowerCourt` | 鲜花 · 天山草甸 | Flowers · Tian Shan Meadow | ✅ i18n L86 |
| `venue.walkingCastle` | 风行 · 哈尔的移动城堡 | Windswept · Howl's Moving Castle | ✅ i18n L87 |
| `venue.rainforest` | 热带雨林 · 森林峡谷 | Tropical Rainforest · Forest Gorge | ✅ i18n L91 |
| `venue.medCliff` | 午后 · 洛杉矶海崖 | Afternoon · LA Sea Cliff | 🆕 |
| `venue.shonanCoast` | 夏末 · 湘南海岸 | Late Summer · Shonan Coast | 🆕 |
| `venue.beachSunset` | 夕阳 · 罪城海滩 | Sunset · Vice Beach | ✅ i18n L1248 |
| `venue.christmasEve` | 圣诞 · 雪松平安夜 | Christmas · Cedar Christmas Eve | 🆕 |
| `venue.arcticSnow` | 极光 · 雪原冰湖 | Aurora · Snowfield Ice Lake | 🆕 |
| `venue.spanishQuarter` | 红土 · 西班牙老街 | Terracotta · Spanish Old Town | 🆕 |
| `venue.lunarCrater` | 静海 · 月球陨石坑 | Tranquility · Lunar Crater | 🆕 |
| `venue.tokyoRooftop` | 东京 · 摩天楼顶夜场 | Tokyo · Rooftop Night Court | 🆕 |

### 3.2 赛制文案 `contest.*`（18 个，全部 ✅ 取自 i18n.js，冠军/亚军两条取自 contest.js 面板硬编码原文）

| 键 | 中文 | 英文 | i18n.js 行 |
|---|---|---|---|
| `contest.semifinal` | 半决赛 | Semifinal | L524 |
| `contest.final` | 决赛 | Final | L524 |
| `contest.board` | 半决赛榜单 | Semifinal board | L870 |
| `contest.advance_top2` | 前 2 名晋级决赛 | Top 2 advance to the final | L390 |
| `contest.advance` | 晋级决赛！ | Through to the final! | L872 |
| `contest.to_final` | 进入决赛 🏆 | To the final 🏆 | L874 |
| `contest.order_semi` | 半决赛出场顺序： | Semifinal shooting order: | L391 |
| `contest.order_final` | 决赛出场顺序： | Final shooting order: | L391 |
| `contest.order_redraw` | 出手顺序重新抽签 · 决赛分数定冠军 | Order redrawn — final score decides the champion | L744 |
| `contest.sudden_death` | 突然死亡决胜 | Sudden death | L529 |
| `contest.sudden_death_shot` | 突然死亡决胜球 · 各投 1 记深远三分 | Sudden death · one deep three each | L526 |
| `contest.tied` | 平分！突然死亡加赛！ | Tied — sudden death! | L876 |
| `contest.champion` | aiBA 冠军诞生！ | CYBER COURT CHAMPION | contest.js champion() 面板 |
| `contest.runner_up` | 亚军 · 虽败犹荣 | Runner-up · Well Played | contest.js runnerUp() 面板（英文为新译） |
| `contest.rules` | 经典三分赛规则： | Classic 3PT contest rules: | L679 |
| `contest.round_70s` | 70 秒投完 5 个球架+2 个深远彩球 | 70 seconds, 5 racks + 2 deep color balls | L682/684 |
| `contest.semi_over` | 半决赛结束 | Semifinal over | L715 |
| `contest.final_over` | 决赛结束 | Final over | L715 |

增补后表内共 55 个键，无重名（脚本核对过）。新增中文全部用常用字；**中文缺字 □ 是字体资源覆盖问题，字符串表修不了**，归 TT-01 / Codex 的字体资产侧（见 §5.6）。

## 4. 与 Web 的逐项对照表

| 项 | Web（冻结 v2.49.16） | Unity 本任务实现 | 出处 |
|---|---|---|---|
| 阶段 | `semi` → `final` → 平分 `tiebreak` | `TournamentStage.SemiFinal → Final → SuddenDeath → Complete` | contest.js `G.stage` / `stageDone` / `finalResult` |
| 参赛人数 | 玩家 + 最多 3 名对手（没选满随机补位），共 4 人 | `BeginTournament` 要求玩家 + 1–3 对手（共 2–4 人），恰 1 名 `IsPlayer` | opponent-select.js / i18n L327 |
| 出场顺序 | 每阶段开始洗牌 | `DrawTurnOrder()`（Fisher-Yates，种子随机源）；决赛重抽 | contest.js `beginStage` / `goFinal` |
| 每轮球数 | 27 球：5 架×5 球 + 2 深远 | `TotalBalls = 27`，`BuildRoundSequence()` 逐字复刻 buildSeq | shots.js:121-132 |
| 球序 | 架 0–4 顺序；深远 0 在第 2 架后、深远 1 在第 3 架后 | 序列下标：深远 0 = 10，深远 1 = 16 | shots.js buildSeq |
| 分值 | 普通 1 / 花球 2 / 深远 3；满分 40 | 常量 `RegularBallPoints=1 / MoneyBallPoints=2 / DeepBallPoints=3 / MaxScore=40` | shots.js buildSeq；i18n L682 |
| 花球规则 | 整架花球架全为花球 + 每架第 5 球为花球 | 同上（`rack == moneyRack \|\| ball == 4`） | shots.js:125 |
| 花球架 | 玩家每轮均匀随机 0–4（seededRandom） | `RollMoneyRack()` 均匀 0–4 | contest.js `startRound` |
| AI 花球架 | 随机取 {0, 2, 4} | `RollAiMoneyRack()` 取 {0, 2, 4} | contest.js `simAI` |
| 轮时 | 70 秒 | `RoundSeconds = 70` | contest.js `G.timer=70` |
| AI 模拟 | 每架 5 球按概率命中，花球/末球 2 分；深远在架 1、2 后，命中率 ×0.82，3 分 | `SimulateAiRound()` 同构，返回含分架 breakdown 的 `TournamentRoundResult` | contest.js `simAI` |
| 晋级 | 半决赛榜单按分降序，前 2 晋级；同分玩家优先 | `ComputeStandings()`：分降序 → 玩家优先 → 原始序号；`Advanced = Rank <= 2` | contest.js `showBracket`（`b.s-a.s\|\|(a.me?-1:1)`，`myRank<2`） |
| 决赛对手 | 另一名晋级者 | `Finalist` / `FinalistIndex` | contest.js `showBracket`（`G.finalist`） |
| 决赛 | 双方各再打一轮完整 27 球，分数定冠军 | `BeginFinal()` 重置决赛分、重抽顺序；两轮打完自动裁决 | contest.js `goFinal` / `beginFinal` / `finalResult` |
| 平分 | 决赛平分进突然死亡 | `FinalDecided` 后平分 → `Stage=SuddenDeath` | contest.js `finalResult` / `startTiebreak` |
| 突然死亡 | 各投 1 记深远三分（3 分），玩家先手；玩家中+对手铁=夺冠，反之亚军；都中/都铁再来一球；第 3 轮仍平分玩家险胜 | `BeginSuddenDeathRound()`（深远点 0/1 随机）+ `ResolveSuddenDeathRound(playerMade, aiMade)`；第 3 轮平分置 `WonBySuddenDeathMarathon=true` 并判冠军 | contest.js `startTiebreak` / `doTiebreak` / `tiebreakResolve` |
| AI 突然死亡命中率 | `aiProb(r) * 0.85` | `SimulateSuddenDeathAiMake()`：`rand < p * 0.85` | contest.js `tiebreakResolve` |
| 倒计时 | 3-2-1-GO，每步 750ms | 未实现（表现层，见 §5.8） | contest.js `countdown` |
| 赛制文案 | i18n.js 词典 | `contest.*` 18 键（§3.2） | i18n.js |
| 场馆名 | SCENE_PRESETS 15 个 | `venue.*` 15 键（§3.1） | config.js:19-36 |

## 5. 未解决的问题（待 Codex / AGY / 后续任务）

1. **Unity 现有三分模式是 25 球，与 Web 的 27 球不一致**：`ClassicRackRush` 的 `ThreePointContest` 模式用 `ContestTotalBalls = 25`、花球架固定为 3、无深远球（`ClassicRackRush.cs:89-90, 379, 410-412, 536`）。本 bracket 按 Web 实现了 27 球序列并通过 `TournamentRoundConfig.Sequence` 交给射手，但射手侧要真正发深远球（deep spot 0/1、3 分）还需一次接线改动——否则 bracket 发出的深远球无人执行。建议后续任务：让 `ClassicRackRush` 的 contest 模式跟随 bracket 的序列（含深远球与随机花球架），或由调用方按序列驱动。
2. **AI 命中率公式 `aiProb(r)` 未移植**：Web 的 `aiProb` 在 legacy adapter 里，本次未在 `shots.js` / `rack-rush.js` / `config.js` / `game-config.js` 中找到定义。bracket 刻意不编造 rating→概率曲线——`TournamentEntrant.SkillRating` 只存 Web 的 `opponent.r`，`Simulate*` 方法要求调用方传入 make probability（即 Web `aiProb(r)` 的值）。需 Codex/AGY 从 Web 移植 `aiProb` 后接入，或另开 TT 任务。
3. **9 个场馆英文名是新译**：i18n.js 只有 6 个场馆名有英文（§3.1 标 ✅ 的），其余 9 个（theater90s、rainyCourt、medCliff、shonanCoast、christmasEve、arcticSnow、spanishQuarter、lunarCrater、tokyoRooftop）是我按既有风格（"Neon · Vice Block" 式 "X · Y"）新译的，需 Codex 或母语者复核一遍。
4. **i18n.js 里 "室内经典" 有两个英文**：L82 "Indoor classic" 与 L330 "Classic indoor"。同一对象字面量里后者生效，我取了 "Classic indoor"，并在 §3.1 注明。Web 侧如需清理重复键，顺手处理。
5. **i18n.js 里有已废弃的场馆旧名**："晴天街头"/"Sunny street"、"雨天街头"/"Rainy street"、"鲜花球场"/"Flower court"（L83-85）不在当前 SCENE_PRESETS 里，本次未采用；Web 侧可清理。
6. **中文缺字 □ 不归字符串表管**：新增字符串全部用常用字；□ 是字体资源缺字形的问题，属 TT-01 的 HUD/字体资产范围，Codex 侧确认字体覆盖。
7. **未编译验证**：VM 上没有 Unity 与 C# 编译器。已做的自查：括号/方括号/花括号三项平衡（69/221/66 组，全平衡）、命名空间 `AiBA.Gameplay` 与同目录一致、只用 `System`/`System.Collections.Generic`（无 UnityEngine 依赖）、27 球序列逻辑用 Python 复算通过、本地化表 55 键无重名。**必须由 Codex/AGY 在 Unity 里编译一次**，并确认 `AiBA.Gameplay.asmdef` 无需新增引用（本文件未引用 `AiBA.Contracts` 之外的程序集——实际只用了 System，零新增引用）。
8. **表现层不在本文件内**：3-2-1-GO 倒计时、出场顺序抽签面板、半决赛榜单 UI、冠军/亚军结算面板、彩带与胜利演出、录像/战报海报分享、难度（DIFFS）与球星风格（star style）——这些在 Web 侧由 contest.js + 表现层实现，Unity 侧需 HUD/结算调用本 bracket 的公开 API 与 `Notices` 另行接线。
9. **决赛 AI 轮的呈现方式**：Web 决赛里对手轮是播 AI 演示（`startAIShow`），不是真人打；Unity 侧 `SimulateAiEntrantRound` 只出分数与分架 breakdown，对手轮的演示画面需表现层另行处理。

## 6. 待 Codex / AGY 做的事

1. 在 Unity 里编译 `ThreePointTournamentBracket.cs` + 增补后的 `AiBALocalization.cs`，确认零报错（注意 `default` 字面量与 `?.Invoke` 要求 C# 7.1+，Unity 6000 默认满足）。
2. 按 §5.1 接线：让 contest 模式的射手跟随 bracket 的 27 球序列（含深远球与随机花球架），或确认调用方按序列驱动。
3. 移植 Web `aiProb(r)` 并接入 `SimulateAiEntrantRound` / `SimulateSuddenDeathAiMake` 的概率入参。
4. HUD/结算接线：半决赛榜单（`Standings`）、出场顺序（`TurnOrder`）、轮次配置（`TournamentRoundConfig.Sequence` / `MoneyRackIndex` / `RoundSeconds`）、冠军/亚军/淘汰（`Outcome`）、突然死亡（`SuddenDeathRound` / `WonBySuddenDeathMarathon`）；文案走 `AiBALocalization.T("venue.*")` / `T("contest.*")`。
5. 复核 §5.3 的 9 个新译场馆英文名。
6. 真机验收：一局完整半决赛 → 决赛 →（平分时）突然死亡走通，核对 27 球、花球架随机性、深远球 3 分、榜单前 2 晋级、突然死亡 3 轮封顶。

## 7. 自查记录

- 回读验证：三文件均从 Mac 取回，字节数与 md5 与写入时一致（§1）。
- 结构自查（Python）：`{}` 69/69、`()` 221/221、`[]` 66/66 平衡；687 行；无 `UnityEngine` 引用；命名空间 `AiBA.Gameplay`。
- 逻辑复算：27 球序列逐字转写验证——27 球、满分 40、9 颗花球、深远下标 10/16，与 Web `buildSeq` 一致。
- 本地化表：55 键全唯一；15 venue + 18 contest 全部在位。
- 清理：删除了两个只写不读的私有字段（`currentRoundMoneyRack` 改为 `BeginEntrantRound` 内局部变量；`semiRecorded`/`finalRecorded` 改由新增公开方法 `HasRecordedScore()` 读取），避免 CS0414 警告。
