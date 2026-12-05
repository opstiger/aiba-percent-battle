# QD-04 aiBA 缺陷清单（索引）

- **日期**：2026-12-05
- **任务 / 执行人**：QD-04 / QoderCN；验收人 Codex
- **代码基准**：`5bedbc8bc228ca32a2f4483c47585514130cecc8`（PR #18 合入提交，`codex/ios-g5-integration`，候选 `1.0.9 (19)`）
- **网页基准**：`71d350909d13859c5ad2626d4e6cedce5ad33c3c`（`v2.49.16`）
- **性质**：本清单是**索引**，只汇总现象与证据。任务状态、优先级和归口由各负责人确认，本表不替任何负责人结项。
- **证据口径**：
  - 每条保留**时间 + 版本 + 路径/链接**；旧报告与新提交冲突时两份都留。
  - 没有复现条件或证据的条目写「证据不足」。
  - 未经冻结网页同机位/FOV/分辨率配对的场地观感，只写「待复核」，不写通过或失败。
  - 首发影响只写建议或「待确认」。

## 总览

| ID | 领域 | 现象摘要 | 最新状态 | 现有负责人 | 首发影响（建议） |
| --- | --- | --- | --- | --- | --- |
| QD-DEF-01 | 手感 | Rack Rush 甜区手感与网页不一致 | 开放，待调校 | 未指定单一负责人 | 待确认；建议首发前做一次同输入 A/B |
| QD-DEF-02 | 动作 | 三段专属投篮动捕包已导入但未接入投篮流程 | 待定归属与方案 | AGY 共用模块 + Codex MODE-06 调用 | 影响动作 1:1；待确认是否首发阻塞 |
| QD-DEF-03 | 动作/碰撞 | 穿模、脚滑与连续实战接触 | 部分修复；实战连续画面待复核 | AGY 角色资产 + Codex MODE-06 接线 | 待逐关画面对照与真机 |
| QD-DEF-04 | 玩法 | 举手/起跳封盖与干扰 | **1.0.9 已合入，待真机复验** | Codex | 待 Tiger 实机画面 |
| QD-DEF-05 | 场地 | theater90s 整体偏暗、观众/雾光层次差异 | 待同机位复核 | AGY | 首发 P0 场地，待判定 |
| QD-DEF-06 | 场地 | lunarCrater 右侧翼/天光/地形/机位差异 | Gate 3 开放 | AGY（Codex 复核门禁） | P2 但为标杆场地，待修复重拍 |
| QD-DEF-07 | 场地 | 其余场地观感与低 Renderer 计数待核对 | 待复核 / 证据不足 | AGY | 待网页同机位配对后定级 |
| QD-DEF-08 | 验收方法 | 动态天气/比分演进只有单帧静态图 | 方法缺口 | 待定（验收方法 + AGY 资产） | 建议录屏或 ≥2 进度点截图 |

---

## QD-DEF-01 · Rack Rush 甜区手感偏差

- **现象**：真机蓄力/松手手感不够准确，甜区与网页体感有差异。
- **复现条件**：iPhone 17 Pro Max，Rack Rush Classic、normal、室内弧顶；按甜区蓄力并松手，与冻结网页同种子、同输入对照。
- **证据**：
  - 迁移待办 G2「2026-12-03 iPhone 对局反馈」（G2 候选树 `f3ac7e9`）：Tiger 确认命中与分数正常，甜区手感需后续对照调校。
  - REL-01 `MODE-01` 状态行（2026-12-05 版）：仍标注「甜区手感列入缺陷表调优」。
- **最新状态**：开放。没有看到 1.0.9 前后的专项调校提交或真机复验记录。
- **现有负责人**：记录未指定单一负责人；G5 分工写明甜区/脚底滑步/穿模「经 Tiger 确认后单列推进」。
- **首发影响**：待确认。建议首发前至少做一次网页/Unity 同输入 A/B；若只影响主观手感，可作为上线后调优项。

## QD-DEF-02 · 专属投篮动捕包未接入投篮流程

- **现象**：训练馆与 Last Shot 的投篮动画由 `AvatarShotMotionController` 程序生成；Jean、nvidia23 与通用球员的专属投篮包没有在出手时播放，投篮动作被统一成同一套程序跳投。
- **复现条件**：进入 TrainingGym / Last Shot，选择 Jean、nvidia23、star1/star15/star3，逐帧观察蓄力→离手→落地；与网页 `src/lab/tripo-avatar.js` 的同球员动作对照。
- **证据**：
  - 本机收件箱 `docs/TASKS-FOR-TT.md`「ISSUE-01」（2026-12-05，代码级核查）：列出 `AvatarShotMotionController.cs`、`MotionPackPlaybackDriver.cs`、`LastShotLiveController.cs` 的调用链，并确认 `Resources/AiBA/Motions/` 已有 `jean_tmac_shot.json`、`nvidia23_kb_shot.json`、`textmotion0_shot.json`，与网页包 md5 一致。
  - 同文件跟进分析：三包帧标记、关节角对照；Jean 包出现肘部 set 131°→release 99° 的异常，结论是「不要直接接线，先播一遍看」。
  - Codex 复核（同文件）：冻结网页映射 Jean→`jean_tmac_shot`、nvidia23→`nvidia23_kb_shot`、star1/15/3→`textmotion0_shot`（仅身体）；AGY 负责共用模块与 CharacterLab 预验，Codex 负责 MODE-06 调用与验收。
  - 精修分支 `ava-motion-polish`（`c580b4e`）在 REL-01 登记为「待合入」。
- **最新状态**：待定归属与实现方案；基准 `5bedbc8` 未见按球员选包的代码。
- **现有负责人**：AGY（共用投篮动作模块、CharacterLab 预验）；Codex（MODE-06 调用与验收）。
- **首发影响**：影响「动作 1:1、零降质」核心标准；是否阻塞首发待 Tiger/Codex 确认。
- **冲突留档**：G3 验收（2026-12-03，`0.1.1 (2)`）曾接受「角色穿模和动作与精调网页差异较大」作为后续修正、不阻塞交付；2026-12-05 的 ISSUE-01 进一步指出「动捕包根本未接入」。两条证据都保留，前者是阶段验收口径，后者是代码事实。

## QD-DEF-03 · 穿模、脚滑与连续实战接触

- **现象**：角色穿模、鞋底/地面接触与快速移动时的滑步观感；双人贴身和连续攻防中的接触稳定性。
- **复现条件**：双人并行、交叉、贴身、急停、场边接触；Last Shot 连续跑位与传球/接球段；正侧与比赛机位逐帧观察。
- **证据**：
  - G3 验收（2026-12-03，`0.1.1 (2)`，iPhone 17 Pro Max）：Tiger 接受当前穿模与动作差异作为后续修正项。
  - AVA-01 鞋底检查：star30 在 `780b32c` 上四阶段最深 71.4 / 73.6 / 73.9 / 73.5 mm，超 10 mm 预算；后续 AVA-01 交付记录为 488 个姿势均在 10 mm 内。两份记录时间不同，均保留。
  - AVA-02：225 步双人接触测试最大胶囊重叠与鞋底下穿 0 mm（编辑器场景）。
  - 迁移待办 AVA-01 交叉复核条：连续实战中的脚底滑动、手球接触及两人互撞「还需按对应任务验收」。
  - 本机 `artifacts/ava-01/`、`artifacts/ava-02/` 存有阶段截图。
- **最新状态**：编辑器检查覆盖的部分已通过；实战连续接触与逐关画面未完成复核。1.0.9 PR #18 正文也写明「逐关动作和 iPhone 画面待验收」。
- **现有负责人**：AGY（角色骨骼/动作、双脚接地）；Codex（MODE-06 连续对局接线与验收）。
- **首发影响**：待确认；建议至少用 iPhone 逐关跑一遍连续 5v5，记录滑步帧与穿模位置后再定级。

## QD-DEF-04 · 举手/起跳封盖与干扰

- **现象**：1.0.8 之前防守人只有移动与压迫，没有举手/起跳的封盖表现；1.0.9 补入封盖表现与真实球路干扰。
- **复现条件**：Last Shot 普通挑战与 T-Mac 关卡，防守人贴近至 3 m 内并满足起跳条件；观察举手/起跳、球路被盖或受干扰、HUD 文案。
- **证据**：
  - 迁移待办「G5 持球贴防与扑防规则 1.0.8（18）」：明确「尚未实现举手/跳起的封盖动作表现」。
  - PR #18（https://github.com/opstiger/aiba-percent-battle/pull/18，merged 2026-12-05T10:41:08Z，merge commit `5bedbc8`）：正文写明 1.0.9（19）接入举手、起跳封盖、干扰与真实球路；Unity 6000.3.29f1 规则回归与静音 Play Mode 通过，逐关动作和 iPhone 画面待验收。
  - `CHANGELOG.md`（`5bedbc8`）Unreleased：同一条 1.0.9 描述。
  - 代码（`5bedbc8`）：`LastShotContest.cs` 提供 `JumpHeight` / `ArmLift` / `Rise` / `Strength` / `Resolve`；`LastShotLiveController.cs` 有 `DefenderArmRig ContestArms` 与起跳位移；`TrainingGymHudPlaceholder.cs` 显示「Shot blocked / Shot contested」；`LastShotRulesCheck.VerifyContest` 覆盖反应延迟、盖帽轨迹、不得分与犯规优先。
- **最新状态**：**1.0.9 已合入，待真机复验**。本机未复跑 1.0.9 真机画面；PR #18 未附 iPhone 截图或录屏。
- **现有负责人**：Codex。
- **首发影响**：MODE-06 验收项；待 Tiger 在手机上确认起跳时机、举手姿态与 HUD 不误报。

## QD-DEF-05 · theater90s 整体偏暗、雾光与观众层次差异

- **现象**：Unity 画面整体偏暗，观众与雾光层次和网页差异明显。
- **复现条件**：冻结网页同版、同机位/FOV/分辨率、同天气与画质，对照弧顶/侧翼；重点看 Gamma、雾效、灯箱与观众层。
- **证据**：
  - 本机 `ios-version/` 工作区迁移待办（2026-12-05 版，未提交）UNI-06 表：theater90s 五机位现存截图平均 SSIM 0.7968，截图时间 2026-12-05 13:08；初看结论「整体偏暗，观众与雾光层次差异明显」。
  - 同表注明「需确认与最新 Unity 资产一致」，并列为优先复核。
  - 本机 `artifacts/uni-06-acceptance/20261205T092155Z/theater90s_top_key.png` / `theater90s_side.png`（Unity 单端，无同机位网页配对）。
- **最新状态**：待复核。不是已确认的 1:1 失败；缺冻结网页同机位新参照。
- **现有负责人**：AGY（场地资产与重渲染）；Codex（独立复跑门禁与差异整理）。
- **首发影响**：theater90s 为 P0 场地；同机位复核后再定是否阻塞。
- **冲突留档**：基准 `5bedbc8` 的 REL-01（VEN-02）写「正/侧视图与 `web_theater90s.png` 同机位对比通过」；2026-12-05 13:08 的 Unity 重拍与初看则列为「偏暗、待复核」。前者是较早的代码级登记，后者是较新的重拍观感，两份都保留。

## QD-DEF-06 · lunarCrater A+ Gate 3

- **现象**：右侧翼场线、篮筐近景、阴影与地貌存在明显差异；天光/地形材质/比赛机位待修。
- **复现条件**：冻结网页同版五机位重渲染，与 Unity 当前候选同机位对比；重点右侧翼。
- **证据**：
  - 本机迁移待办 UNI-06 表：2026-12-05 12:45 五机位平均 SSIM 0.6224，右侧翼 0.5383。
  - Gate 1/2 计数通过：347 网格、158,497 顶点、93,202 三角形、94 材质、17 贴图、6 自定义 Shader。
  - 本机 `artifacts/uni-06-acceptance/20261205T092155Z/lunarcrater_top_key.png` / `lunarcrater_side.png`；A+ 报告见 `artifacts/aplus-extract/lunarCrater/`（`gate-report.json` 等）。
  - 分工：AGY 先修天光、地形材质与比赛机位；Codex 对同一候选复核五机位与热力图。
- **最新状态**：Gate 3 开放。当前 SSIM 只作差异定位，不单独判失败。
- **现有负责人**：AGY（资产与重渲染）；Codex（独立复核）。
- **首发影响**：P2 扩展场地，但为 A+ 管线标杆；待修复重拍后再定。
- **冲突留档**：基准 `5bedbc8` 的 REL-01（VEN-15）登记「完成（代码级 1:1）」；2026-12-05 12:45 的五机位重渲染显示 Gate 3 未过。保留两份，以重渲染证据为新。

## QD-DEF-07 · 其余场地待同机位复核与低 Renderer 计数

- **现象（待复核，不作为已确认缺陷）**：
  - `indoor`：五机位平均 SSIM 0.7264（13:51 截图），需确认截图与最新 Unity 资产一致。
  - `walkingCastle`：比赛机位看不出城堡（是否需抬高/拉远待 AGY 定）。
  - `rainforest`：树冠轮廓偏硬。
  - `medCliff`、`shonanCoast`：环境地标较少。
  - `tokyoRooftop`：rendererCount 132（15 场最低）；`christmasEve`：rendererCount 208（偏低）。两者均在 TT 矩阵中标注「证据不足」，因为未逐行读 `Build*Venue()` 方法体，不能判断是否漏生成小件。
- **复现条件**：冻结网页同版、同机位/FOV/分辨率重拍 15 场地；再与实际比赛流程（球场、篮架、接地、投篮遮挡）一起看。
- **证据**：
  - 本机迁移待办 UNI-06 表（2026-12-05）。
  - `docs/TASKS-FOR-TT.md`「TT-UNI06-01 15 场地静态验收参考矩阵」（2026-12-05，只读核查）及「不确定项汇总」。
  - `artifacts/uni-06-acceptance/20261205T092155Z/capture-report.json`：15/15 加载、30 张非空 PNG，Unity 6000.3.29f1，Gamma。
- **最新状态**：全部「待同机位复核」；`tokyoRooftop` / `christmasEve` 的计数项为「证据不足」。
- **现有负责人**：AGY（场地）；Codex（独立复跑与差异整理）。
- **首发影响**：按 REL-01 的 P0/P1/P2 批次分别待确认；在网页配对前不建议标记任何「视觉通过」。

## QD-DEF-08 · 动态天气/比分演进只有单帧静态证据

- **现象**：雨、雪、极光、萤火、云雾与比分演进类效果，现有 Unity 验收图是单帧，无法判断随时间的变化是否与网页一致。
- **涉及场地**：
  - 有 `ApplyScoreProgression` 钩子：`flowerCourt`（`SetMeadowProgress` 拨云见山）、`beachSunset`（落日→霓虹夜）、`rainforest`（午后→暮色萤火）、`christmasEve`（暮色→星空圣诞夜）、`lunarCrater`（日食主光变化）。
  - 天气粒子：`rainyCourt`（雨/地面反光）、`arcticSnow`（极光/飘雪）、`christmasEve`（飘雪）。
- **复现条件**：同一机位至少拍「开局 / 中段 / 终场」三个进度点，或直接录屏；与网页同天气、同比分进度对照。
- **证据**：《TASKS-FOR-TT.md》「不确定项汇总」明确静态截图只能看一帧；迁移待办 UNI-06 门槛也要求「主题天气/动态场景增加变化阶段」。
- **最新状态**：**方法缺口**，不是已确认的视觉缺陷。
- **现有负责人**：待定；验收方法归 Codex 统筹，场地资产归 AGY。
- **首发影响**：待确认。建议把多进度点/录屏纳入场地验收清单，避免用单帧误判通过。

---

## 证据路径索引

| 证据 | 版本 / 时间 | 路径或链接 |
| --- | --- | --- |
| PR #18 合入记录 | merged 2026-12-05T10:41:08Z | https://github.com/opstiger/aiba-percent-battle/pull/18 |
| 1.0.9 变更说明 | `5bedbc8` | `CHANGELOG.md` Unreleased 首条 |
| 迁移待办（较新，本机未提交） | 2026-12-05 | `docs/IOS_UNITY_MIGRATION_BACKLOG.zh-CN.md` |
| 迁移待办（基准提交内较旧） | `5bedbc8` | 同路径；当时仍记 98.0%、MODE-06 方块角色 |
| REL-01 全量盘点 | `5bedbc8` / 本机 2026-12-05 版 | `docs/migration/REL-01-full-game-inventory.zh-CN.md` |
| TT 收件箱与 ISSUE-01 | 2026-12-05 | `docs/TASKS-FOR-TT.md`（本机未跟踪文件） |
| 15 场地 Unity 捕获 | 20261205T092155Z | `artifacts/uni-06-acceptance/20261205T092155Z/capture-report.json` |
| 防守/封盖阶段截图 | G5 1.0.7–1.0.8 | `artifacts/g5-lastshot/defender-tracking/`、`onball-closeout/` |
| 角色鞋底/接触 | AVA-01 / AVA-02 | `artifacts/ava-01/`、`artifacts/ava-02/` |
| 封盖代码 | `5bedbc8` | `UnityProject/Assets/AiBA/Gameplay/LastShotContest.cs`、`Bootstrap/LastShotLiveController.cs` |
| 封盖自动检查 | `5bedbc8` | `UnityProject/Assets/AiBA/Tests/Integration/Editor/LastShotRulesCheck.cs` `VerifyContest` |

## 未纳入本清单的相邻事项

- **T-Mac 逐关剧情/动作/接触**：由 QD-03 验收卡承接，不在此重复。
- **网页版本检查把部分 Unity 路径计为网页运行时代码**：迁移待办 G5 已记录，属发布规则/工具问题，待 Codex 确认后另行登记。
- **15 场地网页同机位重拍与 SSIM 判定**：任务书写明留待单独分配；本清单不预判结果。
- **1.0.9 真机安装状态**：PR #18 与迁移待办未记录安装/画面复核，待 Codex/Tiger 补充。
