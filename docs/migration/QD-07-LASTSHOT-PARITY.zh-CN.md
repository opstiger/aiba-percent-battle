# QD-07 · Last Shot 网页 1:1 复刻缺口审计

- **日期**：2026-12-05
- **任务 / 执行人**：QD-07（自 QD-04 / QD-03 / QD-06 延伸的同类只读审计）/ QoderCN；验收人 Codex
- **代码基准**：`4adf9d1`（PR #21 合入后，候选 `1.0.10 (20)`）
- **网页参照**：`71d3509`（`v2.49.16`）
- **范围**：只读对照冻结网页 `src/modes/last-shot/` 与 Unity `LastShot*`、HUD、音频/动作接线；只记录缺口，不改代码、资产与既有文档。
- **口径**：玩法与规则归 Codex，场景 / HUD / 角色表现归 AGY；本审计不改变 REL-01、缺陷表或任务状态。
- **证据分级**：标注「代码事实」的条目为本次逐行核对；「待真机」「待逐画面」为需要设备或同机位确认的条目。

---

## 一、结论速览

| 级别 | 数量 | 项目 |
| --- | ---: | --- |
| **P1 · 玩法 / 系统缺口** | 5 | 无球实时系统不完整；每日正式机会闭环缺失；甜区数值未按网页分档；你的角色无入场跑位；正式挑战随机性不可复算 |
| **P2 · 演出 / 反馈缺口** | 6 | 剧情板缺失；解说 / 观众 / 彩带 / 胜利运镜缺失；结算页信息不足；T-Mac 四段无文案演出；专属投篮动作包未接入；无球 HUD 反馈缺失 |
| **跨模块 · 证据或文档不一致** | 3 | 场地同机位证据未交付；胜利运镜 / 彩带全局缺失；REL-01 对 MODE-06 的描述已过期 |
| **已核对对齐** | 6 | 5 关数值与 UTC 轮换；5 组路点；T-Mac 四段规则；犯规 / 盖帽 / 3+1；每日存档幂等；`common_run` 跑动 |

> 本审计只新增本文档。P1 是否进入首发前修复由 Codex / Tiger 排期决定。

---

## 二、P1 缺口（玩法 / 系统）

| # | 缺口 | 网页证据 | Unity 现状 | 影响 / 建议 |
| --- | --- | --- | --- | --- |
| 1 | **无球实时系统只实现了一小部分** | `src/modes/last-shot/offball.js:14` 3-2-1-GO 倒计时锁表；`:19` 防守人 glance 转头；`:21` 最多 2 次队友掩护；`:91` 0.028 死区；`:105` burst 变速；`:150-151` `gap<1.45 \|\| lane<.72` 断球与 wide/tight 传球质量 | `LastShotLiveController.cs:282` 仅有肩中点偏移；`:307`、`:315-329` 只有 `lane<.72` 单条件断球；无倒计时、掩护、转头、burst、传球质量 | 无球关的核心交互缺失。建议按网页逐项补齐，并用真机横向手感验证；归属 Codex |
| 2 | **每日正式机会闭环缺失** | `index.js:113-135` 说明页显示「今日机会已用完 / 重置倒计时」，并用 `:236` 阻止再次开始正式挑战；结算页显示连胜 / 最佳 / 累计 | `LastShotLiveController.cs:150-157` 机会已用时 `TryBeginOfficialAttempt` 返回 false，但仍 `BeginChallenge(dailyIndex, false)` 静默开局；`TrainingGymRackRushDriver.cs:194` 直接调用；HUD 无正式 / 练习标记与重置倒计时 | 玩家无法知道本局是否计成绩，也无法看到连胜。建议补正式 / 练习状态、机会用尽提示与重置倒计时；归属 Codex |
| 3 | **甜区 / 难度数值未按网页分档** | `src/data/game-config.js:114-116` 甜区 = 难度基础 × 球员 window，练习 ×1.5；`src/config.js:4-7` 为 `easy 11 / normal 5.5 / hard 3.2`；`src/ui/battle-controls.js:40` 显示带按同一甜区计算 | `LastShotSession.cs:295-296` 固定 `idealPower=74`、`chargeRate=95`、`makeWindow=7.5`；`LastShotTmacCampaign.cs:114-116` 同样固定；无难度与练习倍率 | 普通关比网页宽松（7.5 vs 5.5），无球关比网页严格（7.5 vs 11），练习也没有放宽。建议把甜区 / 蓄力速率做成关卡或难度参数；归属 Codex，数值口径由 Tiger 确认 |
| 4 | **「你」的入场跑位缺失** | `config.js:30`、`:90`、`:136` 三关各有 `playerCut.from/arriveT`；T-Mac 四段同样有 `playerCut`（`:181`、`:203`、`:225`、`:247`） | `LastShotLiveController.cs:514-521` 非无球 / 非 T-Mac 时玩家直接位于出手点；只有 T-Mac 走 `SamplePlayerPosition()`，无球关为原地横移 | 开场缺少切出 / 绕掩护接球过程。建议把 `playerCut` 补进关卡数据与位置采样；归属 Codex，动画表现由 AGY 复核 |
| 5 | **正式挑战随机性不可复算** | `config.js:364` 定义 `JITTER`；`:438` `withVariation` 以「日期 + 关卡」为种子，正式挑战全球同日同跑位，练习每次变化 | `LastShotChoreographyData.cs:13` 为完全静态路点；`LastShotLiveController.cs:170` 用 `DateTime.UtcNow.Ticks` 初始化犯规 / 盖帽随机 | 网页的正式挑战可复现、排行榜可比；Unity 同一天同关卡的判罚随机不可复算。建议正式挑战改用日期 + 关卡种子的确定性随机；归属 Codex |

---

## 三、P2 缺口（演出 / 反馈）

| # | 缺口 | 网页证据 | Unity 现状 | 影响 / 建议 |
| --- | --- | --- | --- | --- |
| 6 | **剧情板整块缺失** | `config.js:25-42` 等每关有队名、出手点名称、intro 三段、教练 / 队友对话；`index.js:84` 剧情选择器；`:128` 连胜与机会信息 | `TrainingGymHudPlaceholder.cs:148` 仅一行「挑战标题 · 比分」；无开场说明、对话、队名、剧情选择器 | 关卡动机与叙事完全丢失。建议按网页信息层级补开场与结算前的说明板；归属 AGY / Codex |
| 7 | **解说 / 观众 / 彩带 / 胜利运镜缺失** | 网页命中触发 `startConfetti` / 欢呼 / airhorn / PA（`index.js:197`），失手有嘘声；Rack Rush 与三分大赛通关走 `startVictoryCine`（`src/modes/rack-rush.js:526`、`src/modes/contest.js:230`） | Last Shot 只触发 SweetSpot / Release / Hero / Buzzer 触感（`LastShotLiveController.cs:238`、`:254`、`:376`、`:381`）；音频驱动只订阅 Rack Rush（`TrainingGymAudioHaptics.cs:109`）；AiBA 运行时代码未检索到彩带 / 胜利运镜实现 | 这是 Last Shot 最明显的观感差距，也是全局通关反馈差距。建议先补 Last Shot 的进球 / 打铁 / 观众反应，再统一胜利运镜与彩带；归属 AGY |
| 8 | **结算页信息不足** | `index.js:214-235` 显示真实进账分、最终比分、连胜 / 最佳 / 累计、失手原因与 `missAdvice`、练习 CTA | `TrainingGymHudPlaceholder.cs:471-481` 只有结果标题；`:498` 只有最终比分；无进账分、连胜、原因建议与练习入口 | 失败后玩家不知道该怎么调，成功也看不到长期进度。建议补得分、连胜、建议与练习入口；归属 Codex / AGY |
| 9 | **T-Mac 四段只有规则，没有文案演出** | `config.js:178-251` 每段有标题、出手点名称、解说词、节间标签 / 发言 / 字幕 | `LastShotTmacCampaign.cs:62-68` 四段定义只有时钟、跑位、点数与节间类型，无任何文案字段；HUD 只显示阶段与比分 | 35 秒 13 分的戏剧性无法传达。建议把标题 / 解说 / 节间字幕接入 HUD，节间对手罚球与抢断演出单独排期；归属 AGY / Codex |
| 10 | **专属投篮动作包未接入** | 网页 `src/lab/tripo-avatar.js:31`、`:35`：Jean 用 `jean_tmac_shot`、nvidia23 用 `nvidia23_kb_shot`、star1/3/15 用 `textmotion0_shot` | 三份 JSON 已导入且可加载（`MotionPackLibrary.cs:79-81`），但训练馆与 Last Shot 共用程序投篮；仅 `common_run` 跑动接入（`TrainingGymHudPlaceholder.cs:60`） | 投篮 / 蓄力 / 离手动作与网页不同。建议按集成文档先在 CharacterLab 验收骨骼空间，再接入常规入口；归属 AGY，Codex 复核 |
| 11 | **无球 HUD 反馈缺失** | `src/modes/last-shot/sequence.js:1136` 顶部半透明「伸手要球区」，含 3-2-1-GO 徽标与 wide/tight 颜色提示 | Unity 无对应 HUD；玩家只能看状态文字判断是否摆脱、是否进入传球线 | 无球关的可读性明显弱于网页。建议与 P1-1 一并实现；归属 AGY |

---

## 四、已核对对齐（抽样，不是全量）

| # | 项目 | 网页证据 | Unity 证据 | 备注 |
| --- | --- | --- | --- | --- |
| A1 | 5 关得分 / 比赛钟 / 传球时刻 / 出手点 / UTC 每日轮换 | `config.js:23-150`、`:321`、`:333` | `LastShotSession.cs:217-241`；`LastShotRules.cs:79-90` | 顺序与取模一致 |
| A2 | 5 组 5v5 路点 | `config.js` 各关 `choreography` | `LastShotChoreographyData.cs:13` 起 | 逐点静态转录；变奏见 P1-5 |
| A3 | T-Mac 四段时钟 / 跑位起终点 / 3 或 4 分 / 节间 | `config.js:178-251` | `LastShotTmacCampaign.cs:62-68` | 规则对齐，文案见 P2-9 |
| A4 | 投篮犯规 3.4m / 33%、三罚、and-one、盖帽重模拟 | `sequence.js` 对应常量 | `LastShotSession.cs:400-410`；`LastShotContest.cs` | 规则级通过 |
| A5 | 每日存档弃局结算 / 幂等 | `index.js` 的 `settlePending` / `recordResult` | `LastShotLiveController.cs:150-157`、`:201`、`:371`；`LastShotDailyProgressStore.cs` | 存档逻辑已接，UI 见 P1-2 |
| A6 | 公共跑动动作 | 网页 `common_run.json` | `MotionPackLibrary.cs:157` `BindRunCycle` | 跑动已接；投篮包见 P2-10 |

---

## 五、跨模块（来自现有文档与抽查）

| # | 缺口 | 证据 | 影响 / 建议 |
| --- | --- | --- | --- |
| C1 | **场地同机位证据未交付** | `docs/migration/IOS-G5-INTEGRATION.zh-CN.md:26` 写明月球 SSIM 0.6224 来自旧图重算，最新冻结网页同机位配对与人工审片待交付；`docs/migration/REL-01-full-game-inventory.zh-CN.md:21` 已写「15/15 通过同机位对比」 | 两份文档口径不一致，首发前不能据 REL-01 宣称场地视觉已完成。建议先补月球、复古剧院、室内馆同机位配对，再更新清单措辞；归属 AGY，Codex 复核 |
| C2 | **胜利运镜 / 彩带全局缺失** | 网页 Rack Rush `src/modes/rack-rush.js:526`、三分大赛 `src/modes/contest.js:230`、Last Shot `index.js:197` | Unity 通关直接弹结算，缺少网页的 4.4s 胜利运镜与彩带。建议按模式统一补；归属 AGY |
| C3 | **REL-01 对 MODE-06 的描述过期** | `REL-01:20` 仍写「Last Shot 未接入可玩场景」，`:37` 行内又记录 1.0.9 / 存档 / 回放已接 | 文档内部矛盾。建议下次更新时改为 1.0.10 的实际状态，并保留剩余缺口；归属 Codex / AGY |

---

## 六、待真机 / 待逐画面

- **P1-3 甜区手感**：网页 5.5 / 11 / 练习 ×1.5 与 Unity 固定 7.5 的差异已确认是代码事实；最终改法需真机横向对照（普通关、无球关、练习）后由 Tiger 确认口径。
- **P1-1 无球输入尺度**：网页与 Unity 的肩部位移增益不同（网页 `*4.35`，Unity `*23`），但两者输入量纲和触控路径不同，不能仅按数值判错；以真机横向手感与 HUD 反馈为准。
- **P2-9 T-Mac 节间演出**：对手罚球、抢断一条龙、观众反应的画面与节奏需逐段录屏对照。
- **C1 场地**：月球、复古剧院、室内馆的同机位配对与人工审片。
- **P2-7 音频**：Last Shot 的网声 / 打铁 / 观众反应音量与混音需真机试听，避免与 BGM / 环境声冲突。

---

## 七、未覆盖

- Rack Rush、百分大战、三分大赛、全景投篮本轮只依据现有规则测试与文档，未做逐行行为 / 画面复核；不能据此认定视觉 1:1。
- 真机性能、帧率、输入延迟与 TestFlight 回归不在本次范围。
- T 台 / 角色专属动作的骨骼空间验收按集成文档单独排期，未在本审计中逐项比对。

---

## 八、建议处理顺序

1. **P1-1 无球系统**（倒计时 / 掩护 / 转头 / 断球双条件 / 传球质量），与 P2-11 无球 HUD 一起做。
2. **P1-2 每日正式机会闭环**（正式 / 练习区分、机会用尽提示、连胜展示）。
3. **P1-3 甜区数值分档**（普通 / 无球 / 练习），需 Tiger 确认口径后改参数。
4. **P1-4 你的角色入场跑位**，并补 P1-5 的确定性随机。
5. **P2 演出线**：剧情板 → 结算建议 → 解说 / 观众 / 彩带 → T-Mac 字幕 → 专属投篮动作包。
6. **C1 场地同机位证据**与 **C2 胜利运镜**单独排期，不与 Last Shot 规则修复混在同一批。

---

**本审计只新增本文档。结论供 Codex / AGY / Tiger 抽查与排期，不改变任何任务状态。**
