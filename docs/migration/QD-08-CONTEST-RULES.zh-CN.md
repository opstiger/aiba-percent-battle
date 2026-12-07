# QD-08 · 三分大赛淘汰赛规则静态复核

- **任务** 从原收件箱三分赛复核任务（临时编号 QD-06）接续，统一编号 QD-08。
- **状态** 2026-12-06 静态核对完成，待 Codex 验收。未运行 Unity、未改产品代码、未提交；本文件为交付报告，提交方式由 Codex 决定（待代提交）。
- **基准** 冻结网页 `71d3509`（`v2.49.16`）；iOS 候选 `eabca3e`（`1.0.12 (22)`，PR #24）。
- **取码说明** 本地 `ios-version` worktree 无 `eabca3e` 对象，按 `artifacts/mode06-tmac-story` 副本读取该提交。副本 HEAD `81efac4` 相对候选在三个审查文件上只增加取球 / 球体表现与场地接线（`ClassicRackRush` 取球动画、driver 球体缩放），未改本报告所列规则符号；行号均按 `eabca3e` 记录。
- **方法** 只读源码。表中「源码可确认」为本机静态阅读结论；「Unity 测试验证」引用 Codex 于 2026-12-05 执行的日志与测试，均由 Codex 执行，我未运行 Unity。
- **署名** Agent: QoderCN / Model: Qoder。

## 结论摘要

默认路径下，iOS 已按冻结网页复刻：2/3 名 AI 半决赛对手、玩家排除、前 2 晋级、玩家同分优先、决赛 AI 命中率与计分结构、突然死亡单球位置与 3 分计分、场次内最多 3 轮决胜。需要 Codex 决策或复核的有四项：

1. **难度未接线（规则差异）**：锦标赛 AI 难度在 driver 固定为 Normal，网页按 Easy/Normal/Hard 改变 AI 命中率。
2. **决胜轮数跨场次累计（规则差异）**：网页 `G.tiebreakN` 从不在开局重置；iOS 每场清零、最多 3 轮。连续开新赛时两边行为不同。
3. **中途退出后开新赛可能抛异常（风险）**：暂停 → Quit to Menu → 开始菜单 Start 的路径会触发 `ConfigureContestTieBreak` 守卫异常；现有 P0 审计未覆盖。
4. **同分对手排序（低风险）**：网页比较器对对手-对手同分不构成一致序；iOS 稳定排序。只影响榜单显示与同分决赛对手身份，不改变玩家晋级。

## 一、半决赛：对手数量与排名

| 项目 | 网页（`71d3509`） | iOS（`eabca3e`） | 源码可确认 | Unity 测试验证（Codex 执行） |
| --- | --- | --- | --- | --- |
| 对手数量 | `src/ui/pregame.js:74` `count=Math.max(seededRandom()<.5?2:3,chosen.length)`；`:75` 取前 count 个；`:80` 共 3–4 人 | `ContestTournamentSession.cs:72` `random.Roll()<.5?2:3`；`:73-76` 生成对应人数 | 默认路径一致。差异：网页可带入预选对手 `AIBAOpponentSelect.picks`（`src/ui/pregame.js:59`）；iOS 无此入口，直接洗全池（`:63-70`） | `Core03ModesCheck.cs:505` 断言 2 或 3 名 AI；`tournament-core-only.log:344` PASS |
| 玩家排除 | 以 `G.myStar` 为玩家（`src/ui/pregame.js:48`），从对手池剔除 | `ContestTournamentSession.cs:63-65` 按 `playerId` 排除；driver 默认 `"curry"`，开局可由名册改写（`TrainingGymRackRushDriver.cs:22`、`:46-49`） | 一致；iOS 排除依据字符串 Id，大小写不敏感 | `Core03ModesCheck.cs:506-507` 断言对手不含玩家且得分 0..40 |
| 排名与晋级 | `src/modes/contest.js:170-175` 按分数降序；`:173` `myRank<2` 晋级；前 2 标「· 晋级」 | `ContestTournamentSession.cs:93-99` 按分数降序；`:100-103` 名次 ≥2 淘汰；`BuildSemifinalTable`（`:192-202`）前 2 标晋级 | 一致 | `Core03ModesCheck.cs:508-510`（40 分晋级）；`AibaP0ModesAudit.cs:112-116`（正式场景 27 球、40 分、晋级决赛） |
| 同分排序 | `src/modes/contest.js:172` `b.s-a.s||(a.me?-1:1)`：玩家与对手同分时玩家在前 | `ContestTournamentSession.cs:96-97` `OrderByDescending(Score).ThenByDescending(Player)`：玩家在前 | 玩家优先一致。低风险：网页比较器对「对手-对手」同分返回 1，不构成一致序，排序依赖 JS 引擎实现；iOS 为稳定排序，保留洗牌顺序。只影响榜单显示次序及同分对手中谁成为决赛对手，不改变玩家晋级判定 | 无专门用例；`Core03ModesCheck.cs:505-510` 间接覆盖 |
| 决赛对手选取 | `src/modes/contest.js:178` 前 2 名中第一个非玩家 | `ContestTournamentSession.cs:105-106` `rows.Take(2).FirstOrDefault(!Player)` | 一致 | `Core03ModesCheck.cs:509-510` 断言决赛对手非空 |

## 二、决赛 AI：命中率与计分

| 项目 | 网页（`71d3509`） | iOS（`eabca3e`） | 源码可确认 | Unity 测试验证（Codex 执行） |
| --- | --- | --- | --- | --- |
| 命中率公式 | `src/presentation/replay.js:153` `clamp(0.36+(r-85)*.02+DIFFS[G.diff].ai, .2, .78)` | `ContestTournamentSession.cs:206`、`:221-226` 同式，Easy `-.085` / Normal `0` / Hard `+.055` | 公式与难度系数一致 | 无直接概率断言；`Core03ModesCheck.cs:506-507` 限定 AI 得分 0..40 |
| 难度输入 | 难度由 `G.diff` 决定（`src/config.js:5-7`） | driver 固定 `ShotDifficulty.Normal`（`TrainingGymRackRushDriver.cs:154`；`RackRushSession` 同在 `TrainingGymRackRushDriver.cs:105` 构造 Normal） | **差异**：iOS 目前没有把难度选择接入锦标赛；即使 UI 选了 Easy/Hard，AI 概率与计分仍按 Normal。属接入缺口，不是公式错误 | 无；现有测试只用 Normal |
| 计分结构 | `src/presentation/cinematics.js:125-141` `genAIRun`：5 架 × 5 球，第 5 球 2 分，货币架 2 分，第 1/2 架后各 1 记深远 3 分；`src/modes/contest.js:149-160` `simAI` 同结构 | `ContestTournamentSession.cs:207-218`：5 架 × 5 球，`ball==4` 2 分，`rack==moneyRack` 2 分，`rack` 1/2 后深远 `p*.82` 计 3 分 | 一致 | `Core03ModesCheck.cs:506-507` 得分上限 40；`tournament-audit-graphics.log:471` 记录决算比分 |
| 货币架抽取 | 实况 AI `genAIRun` 用 `seededRandom()*5`（0..4，`src/presentation/cinematics.js:126`）；`simAI` 用 `[0,2,4]`（`src/modes/contest.js:150`） | `ContestTournamentSession.cs:207` `{0,2,4}` | 实现差异、总分分布等价：货币架多出的 2 分只作用于该架前 4 球（第 5 球本就 2 分），期望与分布不随架号变化 | 无 |
| 决赛比分结算 | `src/modes/contest.js:200-202` 玩家 `G.finalScore` 对 AI `aiScore`：大于夺冠、小于亚军、相等进加赛 | `ContestTournamentSession.cs:122-131` 同判定；双方分数 `Clamp(0,40)` | 一致；iOS 额外做 0..40 防御性截断（网页自然上限 40） | `Core03ModesCheck.cs:512-513`（40:39 夺冠）、`:577-582`（39:40 亚军） |
| 结算时机与随机流 | 实况模式在 AI 回合用 `seededRandom` 即时生成并直播（`src/presentation/cinematics.js:166-201`） | driver 在玩家该轮结束回调 `CompleteRound` 内预演 AI（`TrainingGymRackRushDriver.cs:304-310`），独立确定性 RNG | 分布等价；数值与出手顺序解耦。属实现差异，不改变胜负规则 | `tournament-audit-graphics.log:471`「player 40, AI 27, Champion」、`:484` PASS |

## 三、突然死亡

| 项目 | 网页（`71d3509`） | iOS（`eabca3e`） | 源码可确认 | Unity 测试验证（Codex 执行） |
| --- | --- | --- | --- | --- |
| 单球位置 | `src/modes/contest.js:210` 每轮 `Math.random()<.5?0:1`；`src/data/game-config.js:26` 深远点 `(-3.7,0,0.95)` / `(3.7,0,0.95)` | `ContestTournamentSession.cs:143` 轮前 `random.Roll()<.5?5:6`；`GameModeRules.cs:52-53` 深远点 `(-3.70,2.52,0.95)` / `(3.70,2.52,0.95)`；`ClassicRackRush.cs:264-265`、`:496` 使用该点 | x/z 一致；y 差异为 iOS 全点位统一以 2.52 作为出手原点高度（`GameModeRules.cs:88-92` 五个普通点同为 2.52），非单点特例 | `tournament-audit-graphics.log:445/458` 记录第 11/17 球 Left/Right Deep 于 `(±3.7,0.95)`（Codex 执行） |
| 每轮重抽 | `doTiebreak` 每轮重新 `Math.random`（`src/modes/contest.js:210`） | 仅在 `AdvanceToTiebreak → Tiebreak` 时重抽（`ContestTournamentSession.cs:140-146`）；driver 在 `AdvanceContestTournament` 下发（`TrainingGymRackRushDriver.cs:162-169`） | 一致（每轮加赛前重抽） | `Core03ModesCheck.cs:519-528` 断言使用所选深远点、IdealPower 86 |
| 计分 | 1 球，命中 3 分（`src/modes/contest.js:210` `val:3`） | `ClassicRackRush.cs:581` 深远球计 3；`:176` 尝试上限 1；`:539` 该轮仅 1 球 | 一致。注意 `PercentBattleSpots` 标 5 分（`GameModeRules.cs:52-53`）只是该点位在百分比对战的标价，库内按 `IsContestDeepShot` 覆盖为 3 分 | `Core03ModesCheck.cs:526-543`：单球命中 3 分结束；`AibaP0ModesAudit.cs:125` 断言 `Attempts==1` |
| AI 命中 | `src/modes/contest.js:218` `Math.random()<aiProb(finalist.r)*.85` | `ContestTournamentSession.cs:230` `clamp(...)*.85` | 一致 | `Core03ModesCheck.cs:544-545`（玩家命中胜）、`:547-554`（对手命中负） |
| 最多轮数 | `src/modes/contest.js:204` 每轮 `G.tiebreakN++`；`:224` 第 3 轮仍未分胜负即判冠军（双方同进/同失也算） | `ContestTournamentSession.cs:235-239` `TiebreakRound>=3` 判冠军并置 `WonByThreeTiebreaks` | 场次内一致（最多 3 轮，三连平判冠军）。**跨场次不一致，见四.2** | `Core03ModesCheck.cs:556-575` 三轮连平夺冠 |
| 胜负判定 | `src/modes/contest.js:222-225` 仅玩家中→冠军，仅对手中→亚军，否则继续或三轮判冠 | `ContestTournamentSession.cs:233-240` 同 | 一致 | 同上 |

## 四、新赛状态与风险

1. **每场重置（两边一致的部分）**：iOS `Start()` 重置 `Stage`、`TiebreakRound`、最近决胜标记与比分（`ContestTournamentSession.cs:77-82`）；driver 每次「New Tournament」都新建会话（`TrainingGymRackRushDriver.cs:151-160`）。网页在 `pickDiff` 重置 `stage/stats/semiDone/finalDone`（`src/ui/pregame.js:77`），`beginStage` 再重置出场与 `semiDone/finalDone`（`src/modes/contest.js:24`）。
2. **差异 · 决胜轮数跨场次累计（网页）vs 每场清零（iOS）**：冻结网页的 `G.tiebreakN` 只在 `src/core/state.js:10` 初始化为 0，全仓仅 `src/modes/contest.js:204/221/224` 使用，**开局新赛不重置**。同一会话内连续开新赛时，上一场打过的决胜轮数会继续累计：例如上一场用满 3 轮后，新赛第一次平局在 `startTiebreak` 加到 4，决胜一球若仍未分胜负即直接判冠（`src/modes/contest.js:224`）。iOS 每场从 `TiebreakRound=0` 起算，固定最多 3 轮。**需 Codex 决定保留 iOS 的每场重置，还是按冻结网页复刻累计行为。**
3. **风险 · 中途退出后无法开新赛**：`QuitToMenu` 只调用 `session.Leave()`（`TrainingGymRackRushDriver.cs:187-196`、`RackRushSession.cs:124-128`），不结束当前 run；随后从开始菜单进入 `StartNewContestTournament` 会先执行 `session.ConfigureContestTieBreak(false)`（`TrainingGymRackRushDriver.cs:157`），而 `ClassicRackRush.ConfigureContestTieBreak` 在 `runId != 0 && !finished` 时抛 `InvalidOperationException`（`ClassicRackRush.cs:229-235`）。UI 路径可达：暂停面板「Quit to Menu」（`TrainingGymHudPlaceholder.cs:474-477`）→ 开始菜单 Start（`:460-462`）。Codex 的 P0 审计只在结果页调用「New Tournament」（`AibaP0ModesAudit.cs:137`），未覆盖中途退出场景。建议真机或 Play Mode 复现确认。
4. **风险 · 难度未接线**：driver 固定 Normal（见二），网页 Easy/Hard 会改变 AI 命中率；若产品要求难度可选，需要后续接入，当前不构成公式错误。
5. **风险 · 分数截断**：iOS 在 `CompleteRound` / `CompleteFinalRound` 将玩家与 AI 分数截到 0..40（`ContestTournamentSession.cs:87`、`:126-127`），网页依赖自然上限 40。正常玩法下无差异；仅在异常高分时隐藏问题。

## 五、未核实项

- 未运行 Unity Play Mode / EditMode 之外的任何执行，未上真机，未做画面或逐关对照；本报告全部为源码静态结论。
- 「Unity 测试验证」列的日志与用例均由 Codex 执行：`tournament-core-only.log`（Unity 6000.3.29f1，2026-12-05T14:53:01Z 批次，`:344` PASS）与 `tournament-audit-graphics.log`（`:445/458/471/484`）；我仅阅读日志，未复跑。
- 网页在带预选对手时对手数量可能超过 3 人（`count=Math.max(..., chosen.length)`），iOS 无预选入口；未核对预选 UI 的实际上限。
- 沙盒随机流的具体数值（iOS `ShotRandom(seed^0x6A09E667)`，`ContestTournamentSession.cs:62`）未与网页 `seededRandom` 逐次比对；只核对了分布与规则，不比同一 seed 的逐球一致。
- 总表提到本地验收候选 `fd42b8d`（1.0.12 (22) 的回归修复提交）；本任务按派单只读 `eabca3e`，未核对 `fd42b8d` 的差异。
- 玩法取舍（是否保留 iOS 每场 3 轮、是否修复中途退出）由 Codex 决定；本结果不改变任务状态。
