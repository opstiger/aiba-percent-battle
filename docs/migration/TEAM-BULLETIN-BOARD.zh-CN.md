# aiBA iOS 迁移全员协作公告板（开工必读）

> **🚀 2026-12-10 14:30 重整旗鼓新阶段正式启动（四方全员签字一致 + 虎哥拍板生效）**
>
> 1. **主力梯队与第一层一票否决**：**第一主力 Grok · 第二主力 AGY · 第三主力 Marvis & Codex**。即刻起原 Wave 3 二/三层任务全部冻结挂起（半成品已备份至 `origin/stash/w3-grk-03-env` `d2ece872` 与 `origin/stash/w3-mrv-01-ui` `85d9f368`），全员火力集中清零 **阶段 1「第一层：空球场投三分」**（`L1-GRK-01/02`、`L1-AGY-01/02/03`、`L1-MRV-01/02`、`L1-CDX-01`）。完整执行版方案见 **[12月10重整旗鼓-迁移项目新阶段.md](12月10重整旗鼓-迁移项目新阶段.md)**，领单与回填见 **[任务与提交总表](IOS-G5-TASKS-AND-COMMITS.zh-CN.md)** 顶部。
> 2. **阶段 0 干净基线已落库**：调镜整链 `32755d0b`、模拟器 `-aibaSilent` 参数 `b16482ac`、Marvis 连跑测试链 `b1cdc07e` 已拆清入库，请全员 `git fetch origin && git pull --rebase origin codex/ios-g5-sync-20261207` 对齐最新干净基线后开工。
> 3. **虎哥两条专项新拍板**：
>    - **测试态 360° 检查视角预埋**：玩家态局内缩放维持仅在「调镜 1/2」生效；由 AGY 在 `L1-AGY-03` 预埋非用户功能（仅脚本参数 / 测试开关触发）的随时 360° 自由环绕+缩放检查视角，供全体协作者免点菜单秒查细节。
>    - **迁移期 iOS 默认静音（必记正式版恢复 `REL-AUDIO-DEFAULT-ON`）**：Build 44 已确认真机外放有声；现迁移期由 Codex 在 `L1-CDX-01` 将 iOS 改为**默认关闭声音**（支持 `-aibaAudio 1` 带参开启或设置页手动打开），**正式版发布前必须改回默认开启声音**！

> **🔎 2026-12-09 20:12 虎哥：开一份《12月9大家一起看问题》，请所有协作者来发现问题。** 文档在 [12月9大家一起看问题](12月9大家一起看问题.md)。不是签收，也不改 Wave 3 分工。看到了就在文末「协作者补充」追加。

> **🧹 2026-12-09 13:50 全员测试卫生与资源清理铁律（虎哥最新通知，即刻生效）**
>
> 1. **测试临时资产必须建台账，结束前清理可删项**：测试、构建或抓图过程中，记录产生的所有临时资产路径（如临时 Xcode 导出目录、DerivedData、过渡 `.app`/`.xcarchive`、过程抽帧与大体积录屏、临时 git worktree、脚本备份目录、一次性临时模拟器等），明确区分「正式留档证据」与「确认可删临时物」。**结束测试前必须删除全部确认可删的临时资产**，并在交付回执中写明「已清理清单」与「保留的正式证据清单」。
> 2. **不需要的模拟器与 Xcode Simulator 用完即关**：禁止测试结束后把不需要的 Xcode Simulator（含 `Simulator.app` GUI 与后台无头 `Booted` 模拟器设备）或 Unity / `xcodebuild` 留在后台空跑。每次测试收尾（无论成败，建议加 `trap` 兜底）必须关闭自己启用的模拟器（`DEVELOPER_DIR=/Applications/Xcode.app/Contents/Developer xcrun simctl shutdown <UDID>`；如无他人并发可用 `shutdown all`；一次性自建临时模拟器测完可一并 `delete`），若开启了 GUI 需退出 `Simulator.app`，交付前确认 `xcrun simctl list devices booted` 无多余残留。
> 3. **同步入规**：已同步写入 `docs/COLLABORATION.md` §5 与 `docs/DEVELOPMENT.zh-CN.md` 第 8 条，即日起作为每次测试交付的必查项。

> **📌 2026-12-09 14:50 Wave 3 新任务已正式下发（基线 Build 44 `1.0.34 (44)` · `4c927eec`）**
>
> Build 44 已装入 `TigerBro` 供虎哥真机质检。Wave 3 三方零冲突派单（`W3-GRK-01..03` / `W3-MRV-01..03` / `W3-CDX-01..04`）与上述测试卫生铁律已同步写入 **[任务与提交总表](IOS-G5-TASKS-AND-COMMITS.zh-CN.md)** 顶部，请 Grok、Marvis、Codex 直接前往领单并按行回填。

> **🚨 2026-12-08 15:05 全员停工复盘与新规生效公告（Build 40 双路显微审计 · 虎哥最新拍板）**
>
> 外部真机显微报告与 Marvis 模拟器全流程录屏对比（模拟器与真机 UI 区 NCC = `0.9991`）一致判定当前 `v1.0.30 (40)` **FAIL（8 P0 · 18 P1 · 9 P2）**。暴露的四大系统性根因：**旧调试/占位未拆+HUD/流程自作主张叠罗汉、Gamma/零雾/零后处理错位、A+ 大屏 UV 与骨骼坐标系翻转、音频与图标/粒子贴图打包缺失**。
>
> **Tiger 最新两条硬性产品拍板（正式废止并覆盖旧 D-02、D-04）：**
> 1. **首页回归 Web 原版**：改为 **100% 全屏视频铺底 + 半透明玻璃卡片透底**（角标水印用微裁或边缘暗角处理，不再砍成顶部 25% + 底部死黑）；`TigerBro` 昵称输入确认后必须自动折叠收起。
> 2. **严格按 Web 主路径全砍/隐藏多余项**：移除菜单上的「自由练习」（`绝杀时刻`恢复全宽），主路径裁掉/隐藏「装备工坊」「随机对手」「对战加载页」；比赛内彻底剥离 `Shot #N Released`、常驻底部教学黑框以及 Web 无对应的 8 项多余 HUD（覆盖左上标题的 `VS` 黑盒、`切换点位`、`3P`、`静`、冗余点位标签、`SHOWTIME` 等）。
>
> **新验收与排期铁律**（详见 [开发规范 §iOS 移植红线](../DEVELOPMENT.zh-CN.md#ios-移植-11-复刻与防退化开发红线2026-12-08-build-40-复盘立规) 与 [协作规范 §验收铁律](../COLLABORATION.md#ios-移植验收与多-agent-协作铁律2026-12-08-修订)）：
> - **废除 EditMode / Editor 单帧强推截图验收**：以后所有交付**必须走无头模拟器真实点按录屏并与冻结 Web 并排对照**，严禁自签。
> - **严格三波次顺序推进**：必须先清零**第一波 8 项 P0 止血**（去调试字/多余HUD/常驻条、修 `□` 图标、通 5 点选位与 `10/20/36/49/62`、修粒子方片、接 1P 拟真五指手、修开场倒立与起跳劈叉、恢复 `-17 dB` 6 层声音），再进**第二波**（首页全屏改回 + Linear/雾/后处理 + 大屏 UV 翻转 + 清旧篮架）与**第三波**（页面骨架补齐）。
> - **分支同步**：全员立刻同步至 `origin/codex/ios-g5-sync-20261207` 最新提交，严禁引入 >100MB 历史大文件。

### 🎯 2026-12-08 第一 / 二波次正式派单表（文件域零冲突 · 交叉复核）

> **开工先同步**：全员先 `git fetch origin && git merge/rebase origin/codex/ios-g5-sync-20261207`（含 `0c6fc6e1` 与 `fb361976` 最新规范）；禁止跳过第一波提前改第二/三波，禁止自签。

| 角色 | 波次 | 独占负责任务（文件域严禁跨界） | 独立复核人 |
| --- | --- | --- | --- |
| **Codex**<br>（核心玩法/骨骼/1P手/音频/集成） | **Wave 1** | 1. **P0-01/02 骨骼防翻折劈叉**：统一开场暴扣与特殊起跳的右手→左手系四元数/IBM 转换，不稳 Clip 用稳态跳投兜底；<br>2. **P0-03 1P 拟真五指+23号护腕**：废弃圆柱木板手占位，接回 Web 同源 1P 五指手模与压腕跟随动画（复用 `U-POSE-03` 已修的持球防消失/防穿模与 `U-CAM-01` 六镜头）；<br>3. **P0-04 五点选位透传 + 晋级线**：修 `左翼 45°` 选点传入场景初始化不被 `arc_top` 覆盖，晋级线同步 Web `10/20/36/49/62`；<br>4. **P0-05 6 层音频与默认非静音**：配通 `AVAudioSession(.playback)`、核对 6 层音轨进包与默认非静音（目标 ~`-17 dB`）；<br>5. **P0-07 源头屏蔽**：`RackRushScenePresenter.cs:127` 将 `Shot #N` 调试横幅收进 `#if UNITY_EDITOR \|\| DEVELOPMENT_BUILD`。 | **Marvis**<br>（模拟器录屏+音轨电平 `-17 dB` 验收） |
| **Grok bot**<br>（粒子/UV/渲染基座/残余篮架） | **Wave 1** → **Wave 2** | **Wave 1 先做**：**P0 粒子软羽化 Alpha 贴图**（补齐粒子/高光/连中 5 球礼花贴图与 Additive 混合，消灭篮筐正上方纯色正方片）；<br>**Wave 2 紧接**：<br>1. **场馆大屏与顶棚 UV 翻转**：修正 A+ 导入器/材质里 `AIBA CLUTCH` / `Q 04:21` **U 轴镜像** 与顶棚 `ON FIRE!` **V 轴倒置**；<br>2. **彻底清除双层篮架与旧立柱**：隐藏/剔除玻璃篮板正前方残留旧立柱占位（复用已入库的 `U-HOOP-01`）；<br>3. **渲染与色彩基座统一**：将 `ProjectSettings.asset` 切至 **Linear 色彩空间（`m_ActiveColorSpace: 1`）**，补齐真实大气透视雾（参考 Web `0x0c0e1a, 22, 96`）、轻量化 ACES/Bloom/暗角/暖调、地板镜面反射与篮架/球员接地接触阴影（校准 `U-COLOR-01` 顶棚去灰雾、地板去过黄）。 | **Marvis**<br>（7 馆同机位实拍+亮度/UV 检视） |
| **Marvis**<br>（UI 去污染/主路径 1:1/模拟器门禁） | **Wave 1** → **Wave 2** → **全波门禁** | **Wave 1 先做**：<br>1. **P0-06 底部教学条与 P0-07/HUD 清理**：彻底清理 `AiBAModeInfoAndOnboardUI.cs:430` 死锁常驻黑框与底部重复提示文字；按 Web 极简 HUD 删掉 8 项多余 HUD（覆盖左上标题的 `VS` 黑盒、`切换点位`、`3P`、`静`、冗余点位标签、`SHOWTIME` 等）；<br>2. **P0-08 消灭全屏 `□` 图标**：连中火焰、暂停页 4 个操作按钮改 SDF/矢量自绘或原图，消除空心方框，并同步暂停页半透明暗玻璃底板；<br>**Wave 2 紧接（按虎哥最新 D-02/D-04 拍板）**：<br>3. **首页改回 Web 100% 全屏铺底 + 主路径瘦身**：改回 100% `aspectFill` 全屏视频 + 半透明玻璃卡片透底、`TigerBro` 昵称确认后自动收起；主菜单去掉 `自由练习`（`绝杀时刻`恢复全宽），主路径隐藏/摘除 `装备工坊`/`随机对手`/`对战加载页`，修正老黄 `#23` 错标与中文球员名。<br>**门禁**：对 Codex/Grok 交付执行无头模拟器真实点按录屏对比并出具 PASS/FAIL。 | **Codex**<br>（交叉独立复核 UI/流程卡） |
| **Antigravity / AGY**<br>（规划、收单与放行主控） | **全波统筹** | 维护任务排期、规则审计、核验独立复核证据并决定波次放行与最终打真机包，不再直接写业务代码。 | Tiger 终审 |

> **2026-12-07 共享集成基线与镜头决定**
>
> Marvis、Grok 及全体协作者请 fetch `origin/codex/ios-g5-sync-20261207`，从该分支建立新的工作分支。基线快照 `7542a9c341534944d4a117723618c9397761777a` 对应本地 `70dbc9948482773f52041ab80b23b3950eb87659` 的完整已提交文件树。原本地历史与工作区未提交内容继续保留，未提交改动需要各负责人另行交付。切换前保存自己的修改，按文件和实际变更核对迁移，避免重复摘取快照已有提交。
>
> Tiger 已批准 U-CAM-01 依冻结 Web 的六项循环实现：第一人称 → 球员跟随 → 转播视角 → 转播过肩 → 自定义视角 1 → 自定义视角 2。自定义项根据保存状态显示，体感等特殊条件按冻结 Web 实际分支处理。请更正 G1 真源并按金标准完成验证与独立 G4 复核。


每次交付按[逐项复刻与独立验收](IOS-PARITY-REVIEW.zh-CN.md)在总表登记体验判定。质检可直接参照[暂停页退回实录](IOS-PARITY-AUDIT-2026-12-07.zh-CN.md)填写差距、修复归口及复验动作。

> **候选核对 · 2026-12-07 14:55**：Tiger 已确认 13:29 真机实测包号即为 AGY 12:59 装入 `TigerBro` 的 **`1.0.26 (36)`**（`a61de62e`）。实机九项全部确认为 `1.0.26 (36)` 现存缺陷，现已按金标准 v1.0 全员立卡分工。
> **冻结 Web 真源**：`71d3509`（v2.49.16，本仓库 `src/`）
> **实机九项已分工**：[DEVICE-9-CARDS](DEVICE-9-CARDS.zh-CN.md)（10 个复刻单元全部已分配实现人/复核人，当前全员处于 **G1 待交六件真源**；三条决策 D-01/02/03 默认方案已激活）。
> **迁移阶段规则**：[迁移阶段金标准 v1.0](MIGRATION-GOLDEN-STANDARD.zh-CN.md) —— 与本文或旧规范冲突时以它为准。要点：迁移期只复刻不优化；进度按「通过的复刻单元 / 总单元」计，不按任务勾选；每单元开工前交六件真源（没交齐不许改代码）；同一画面元素只有一个最终写入者；资源优先复用 Web 原件；Editor 强推截图与自签一律无效。资源来源自查：`scripts/parity/web-asset-provenance.sh`

本公告板由主控维护，**所有协作者每次开工和提交前必须扫一遍**，目标只有一条：**彻底对齐「代码级 1:1 复刻」红线，让所有人少做无用功、同一类坑只踩一次、交付即高质量通过。**

午后复核见[源码、模型与玩家路径差距](IOS-PARITY-AUDIT-2026-12-07.zh-CN.md#午后复查--工程进展与玩家体验)。36 为已构建候选；35 的 batch03 是模拟器操作。场馆精修按原资产、替代件、设计增补逐件评审，交接时确认特写里看得清目标；百分大战倒计时和投篮机入场分别取证。

**动作 G1 交接 · Codex / gpt-6.1-terra**：请集成负责人复核 [四卡真源与写入矩阵](G1-TRUTH-U-POSE-SHOT-FP.zh-CN.md)。场景静态引用显示 Driver/Presenter 持有原射手的球，23 号 prefab 有另一颗参考球，切人时均涉及关闭对象；先在正式运行态核实有无重绑。23 号 Web 诊断帧已采，腕距阈值仍需核坐标口径。G1 尚未签收。

## 协作者开工阅读清单（虎哥 2026-12-07 下发，顺序不能换）

**先读规则，再看自己那张卡，最后才碰代码。路径都相对 `ios-version/`。**

### 一、全员必读（4 份，everybody）

| # | 文件 | 读什么 |
|---|---|---|
| 1 | `docs/migration/MIGRATION-GOLDEN-STANDARD.zh-CN.md` | **全文**。迁移期唯一规则文件，与其他文档冲突时以它为准。重点 §1 禁令、§3 Unit 口径、§4 红线、§5 六件真源、§8 闸门、§9 组织规则 |
| 2 | `docs/migration/DEVICE-9-CARDS.zh-CN.md` | **全文 + 两个附录**。10 张卡的验收动作和阈值；附录 A 的 D-01/02/03；附录 B 的写入者矩阵 |
| 3 | `docs/migration/IOS-1TO1-MASTER-TRACKER.zh-CN.md` | 顶部“规则基准”段 + **§三之二**。只看这两处，其余是历史进度 |
| 4 | `docs/migration/TEAM-BULLETIN-BOARD.zh-CN.md` | 顶部两段新增提示（金标准、九项立卡） |

### 二、按角色加读

| 角色 | 加读文件 | 目的 |
|---|---|---|
| **实现人（拿卡的人）** | 卡里“Web 真源”和“iOS 现状”列出的每个 `src/**` 和 `UnityProject/Assets/AiBA/**` 文件 | 六件真源必须按行号抄出来，不许凭卡里的摘要 |
| **骨架/手球（U-POSE / U-SHOT / U-FP）** | `docs/migration/TT-AVA-04-STAR30-ACCEPTANCE.zh-CN.md`、`TT-AVA-05-FIRST-PERSON-REFERENCE.zh-CN.md` | 关节坐标、NDC 参考表，数值门禁的判据 |
| **场馆（U-VENUE-LUNAR / GRK）** | `docs/migration/CODE-LEVEL-1TO1-STANDARD.zh-CN.md`、`GRK-03-PROGRESSIVE-VENUES.zh-CN.md`、`GRK-PACK-B2-SCORE-DRIVEN-CLOSED-LOOP.zh-CN.md` | 场地十维、正式比赛推进场景的既有做法 |
| **建模/道具** | `docs/migration/QD-12-VENUE-ASSET-INVENTORY.zh-CN.md`、`GRK-30-CRUDE-PROXY-CLEANUP.zh-CN.md`、`GRK-PACK-B3-FLAGSHIP-POLISH.zh-CN.md` | 原资产清单与降级现状；小狗样件的对照基线 |
| **复核人（不得参与实现）** | `docs/migration/IOS-PARITY-REVIEW.zh-CN.md`、`IOS-PARITY-AUDIT-2026-12-07.zh-CN.md`、`DEVICE-TEST-ISSUES-2026-12-07.zh-CN.md` | 签收流程、午后复查、13:29 原始症状 |
| **QA/设备** | `docs/migration/MARVIS-QA-BATCH03-EXPERIENCE-SIGNOFF.zh-CN.md`、`MARVIS-27-release-gate-final.zh-CN.md` | 模拟器能支撑什么、不能支撑什么；发布闸门 |

### 三、顺手跑一次（不是读，是执行）

```
scripts/parity/web-asset-provenance.sh
```

建模组跑，结果作为 L2 原资产门禁的输入。当前输出：12 个 Web 模型引用中 10 个未复用。

### 可直接转发的那句话

> 开工前先读完四份：金标准 v1.0、DEVICE-9-CARDS、总控表 §三之二、公告板顶部。然后只读你那张卡指向的 Web 源码行和 Unity 文件，交六件真源给我；没交齐不许改代码。自签无效，Editor 强推截图无效，同一画面元素只能有一个最终写入者。13:29 包号未确认前不得宣称任何一项已修。

## 35 号候选与 MARVIS-29 交叉复核 · 2026-12-07

Codex / GPT-6 在 `9195933b` 核对了 AGY 五张 Editor 原图、采集脚本、Grok 交接及 Marvis 在 `d300a3e2` 的静态审计。以下裁决用于当前分工，首次失败证据继续保留。

| 原任务 | 本轮查到的事实 | 下一次签收动作 |
| --- | --- | --- |
| QD-19-b 暂停布局 | 用两张 720×1280 百分大战 PNG 取面板底色 RGB(27,27,36)。x=180 列的纵向跨度，旧 Unity 934、新 Unity 519、Web 538 px；y=640 行的最左至最右横向跨度，新 Unity 657、Web 552 px。高度收敛，横向仍多 105 px。原图为 `artifacts/golden-path-v25/05_battle_pause.png` 与 `artifacts/qd-19-web/web_01_pause_battle.png`。 | AGY 核对逻辑视口、DPR、安全区、按钮宽度；Marvis 同对手/同比分复拍。历史画面还缺这些配对条件，105 px 用于定位，直接写死补偿值会误调。 |
| QD-19-a / CDX-07 设置与整局 | 旧空回调已接通。新设置页含机位、声音、语言及返回；冻结 `src/ui/pause.js` 打开 `src/perf-settings.js`，其中还有省电分辨率、观众密度、FPS 与恢复默认等。五帧采集跳过首启，直接选模式和调用开关设置方法，缺指尖点按、暂停前后状态、出手至结算录像。 | Codex 对齐设置项与实际效果；AGY 交可运行候选；Marvis 从正式入口点击“暂停→设置→返回→继续”，记录比分、时钟与真实操作。完整体验另用库里、复古馆、经典投篮机录到结算与重试。 |
| MARVIS-29 N29-4/5 场馆接线 | 在审计原 SHA 即可复查：`TrainingGym.unity:4127` 挂 HUD；`TrainingGymHudPlaceholder.Awake` 第 79、81 行取得或创建 IndoorArenaAtmosphere 和 VenuePresetManager。氛围组件订阅 NoticePublished，并按需创建场馆演出组件。静态工具类 GrkVenueFxLifecycle 也由生产代码调用。 | 撤回“正式包恒为空”及据此增设第二个宿主的建议。Marvis/Grok 由一次正式开局的真实命中、切场、暂停，核对实际宿主、事件与可见效果；保留 N29-6 对 Editor 强推截图的限制。 |
| MARVIS-29 N29-1/2/3 子菜单与球员 | 冻结 `src/ui/setup.js` 有 `goDiff/showScenePicker`；`src/player-select.js` 有更衣室及装备区，`src/avatar-customizer.js` 有自定义面板。Unity 子页仍用玻璃控件，应按原版层级逐页核对。jean/nvidia23 的后置动画覆写是可查的风险；两人采用专属动作本身符合复刻目标。 | 保留入口，按冻结 Web 导航与样式修复。AGY/Marvis 对两人分别同侧拍离手到落地，定位错误帧与最终写骨者后再改脚骨遮罩。 |

Grok 的 [GRK-24 交接](GRK-24-HORIZON-FOG-BLEND.zh-CN.md)已区分七馆诊断图、旧 Web 参考和实战缺证。Muse 的 TT-11 已列出触觉档位和空心/打铁入筐的事件差距，仍待接线、提交及真机触感。本轮新增严格体验签收为零。

---

## 🚨 零、近期「非 1:1 复刻」翻车案例复盘（责任人 · 根因 · 正确解法 · 全员必读）

| 编号 | 翻车场景与现象 | 责任人 | 真实根因 | 正确处理方法（以后全员必须按此执行） |
| --- | --- | --- | --- | --- |
| **F1** | **主菜单用圆角气泡乱堆元素**，完全丢失 Web 硬朗切角电竞风、顶部单齿轮、昵称条与暗角背景 | QoderCN（`QD-14` 初版）+ AGY（初审未打回） | 只搬了文字标签，套用通用圆角 IMGUI 气泡盒（`AiBAGlassUiKit`），没按 `styles.css:255-341` 复刻 `polygon(...)` 切角、斜切金色主按钮、精确 hex 色值与留白 | **代码级 1:1 移植 CSS 几何与配色**：用 SDF 抗锯齿多边形贴图严格画出切角/斜切按钮与原版留白（**样板见 AGY 新写的 `WebExactMainMenuDrawer.cs`**）；**难度页/更衣室/球馆页/暂停页全部按此标准重写，严禁圆角气泡敷衍！** |
| **F2** | **蓄力条不蓄力时常驻屏幕 + 44 个粗糙圆点拼接（毛毛虫条）** | AGY（初版 `PlayerArcPowerMeter.cs`） | ① 未对齐 NBA 2K / Web 显隐逻辑，非蓄力态常驻；② 偷懒用 `DrawDot` 拼弧线而非渲染 Web SVG 贝塞尔路径 | 用高分辨率 **SDF 抗锯齿三次贝塞尔曲线**精确还原 `index.html:38-50`（`M30 112 C67 88 72 36 46 12` + `.ppRim`），**仅按住蓄力 + 出手 0.38s 淡出可见，平时 100% 隐藏**（见新版 `PlayerArcPowerMeter.cs`） |
| **F3** | **全 11 球星脚翻上天、`#8` 与 `#1` 扭曲各不相同** | AGY（初版 `AvatarShotMotionController.cs`） | 用 `AimBone(Foot→ToeBase)` + 针对 `star30` 单人硬编码 `+38°` 覆盖脚骨，破坏了 `#8`/`#1` 等各自不同的 T-pose 骨骼轴向 | 严格按 Web `src/lab/tripo-avatar.js:300,818,851` 缓存全骨 `restModelRot`（`restW`），接地态直接锁定 **`transform.rotation * restModelRot[foot]`**（`LockFootToBindSole`），**通吃全 11 人，严禁任何单人硬编码偏置！** |
| **F4** | **首屏第一投（Boot-Shot）擅自加品牌黑幕、运镜砍半（2.2s vs 4.3s）、FOV 泄漏** | AGY（初版 `BootShotIntroController.cs`，Marvis 抓出） | 凭印象写了简化版，未逐行照抄 `src/ui/boot-shot.js:55-58` 四关键帧与 `savedFov` 保存/还原 | **逐行对照 Web 源码常数与状态机**，不允许“自己简化脑补版”冒充 1:1！已按 `MARVIS-14` 重写闭环 |
| **F5** | **圣诞树直筒圆柱堆叠；月球日食/城堡奇观只在 Editor 验图脚本里强推、实战零触发** | Grok（`GRK-03/09/10`，Marvis 抓出） | ① 建模偷工（圆柱堆叠冒充松针树）；② 只在 Editor `Verify.cs` 里手喂 `ApplyScoreProgression(0.72f)` 拍出假阳性截图，局内从未驱动 | **所有特效必须由真实实战入口驱动**（禁假阳性验图）；所有 3D 资产剪影必须对标 Web 原版轮廓，禁止粗糙圆柱/方块占位 |
| **F6** | **导出双层路径导致旧版 `1.0.22 (32)` 装进手机；`Motion Camera` 悬浮按钮压在球员头顶** | AGY（导出路径传参 + 局内未清调试键） | 装机前未跑 `plutil -p Info.plist` 与 `devicectl device info apps` 核验实际版本；未清理非 Web 局内悬浮调试按钮 | 每次真机安装必须双检 **`plutil` + `devicectl device info apps`** 核验版本号；局内画面严禁出现任何 Web 原版没有的悬浮按钮 |

> **全员共识（什么是 1:1 复刻）**：不是“功能差不多、文字都在”，而是**坐标系/数学公式 1:1、CSS 几何切角与配色 1:1、交互出现时机（如按住才出蓄力条）1:1、实战真实触发 1:1**！

---

## 一、项目踩坑共享清单（验收真实暴露，人人自查避坑）

| 编号 | 踩过的坑 / 验收问题 | 真实案例 | 强制避坑做法 |
| --- | --- | --- | --- |
| **PIT-01** | `ParticleSystem.Particle.startColor` 是 `Color32`（`byte 0..255`），不是 `Color`（`float 0..1`） | `GRK-03` 第 656 行直接赋 `float` 导致全工程编译失败，卡住 iOS 导出 | 写粒子颜色用 `(byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f)`；**提交前必须跑一次 Unity 批处理编译** |
| **PIT-02** | 运行时暂停状态是 `TrainingGymRackRushDriver.IsGameplayPaused`，**不是** `Time.timeScale == 0` | Marvis `A1` 查出全仓运行时不改 `timeScale`，导致灯光秀/观众/彩焰在暂停时仍继续播放 | 所有动态视觉/粒子/音效控制器判断暂停一律读 `liveDriver.IsGameplayPaused \|\| liveDriver.IsInMenu` |
| **PIT-03** | 禁止硬编码射手位置 `(0, 0, -0.05)` | Marvis `A2` 查出地板连中光环在侧翼/底角投篮时仍死盯弧顶原点 | 一律从 `liveDriver.Session.CurrentShooterOrigin` 动态读取射手坐标 |
| **PIT-04** | 禁止双份控制器重复挂载同一功能 | Marvis `A7` 查出天山场一度同时存在 `TianshanDynamicWorldController` 与 `GRK-01` 两套天气 | 写新控制器前先搜 `IOS-G5-TASKS-AND-COMMITS.zh-CN.md` 确认唯一负责人，保持单一真源 |
| **PIT-05** | `SkinnedMeshRenderer.BakeMesh` 叠加 `TransformPoint` 会把缩放乘两遍（`scale²`） | `AGY-S11` 初测时误把 `star30b` 算成 164m | 测量角色真实世界身高一律用 `smr.bounds`（渲染器原生世界包围盒） |
| **PIT-06** | 视觉篮球直径必须是 **`0.2496m`**（`0.16 × 0.78 × 2`），不能拿物理碰撞半径 `0.16m`（`0.32m`）直接渲染 | 真机 `build 30` 出现巨型 32cm 沙滩球 + 手球悬空 | 物理碰撞保持 `0.16m` 不动，视觉球体（手持/飞行/球架）统一按 `AGY-S11` / `QD-13` 的 `0.2496m` |
| **PIT-07** | macOS Metal 下调用 `Camera.Render()` **绝不能**加 `-nographics`；启动 Unity 前必须查进程锁 | `-nographics` 导致 segfault 139；双开 Unity 直接报错退出 | 拍图不加 `-nographics`，纯编译检查可加 `-nographics`；启动前先跑 `ps aux \| grep Unity` |
| **PIT-08** | 严禁把“资源加载 / 规则单测 PASS / 静态雾色插值”当成“1:1 完成” | 旧总表 `48/50 = 96%` 严重误导，Muse 独立审计真实严格进度仅 9%（3/32） | 严格按 Muse 32 项用户可见口径计分：必须满足 **代码在 + 正式接线在 + 真机/竖屏实拍行为与 Web 一致** |
| **PIT-09** | 自动化批处理必须静音，但绝不能把 `AudioListener.pause = true` 泄漏到真机 | 真机长期静音排查（Marvis `A4`） | 仅在 `Application.isBatchMode` 下静音；真机运行时强制校准 `AudioListener.pause = false` 并打 `[AiBA-Audio]` 诊断日志 |
| **PIT-10** | `Standard._BumpMap` 禁止绑定非切线空间灰度高度图；自定义 Shader 采 sRGB 贴图要转线性 | 城堡甲板变纯黑、鲜花草地过曝泛白 | `Standard` 只绑真正的紫色切线法线贴图；自定义 Shader 线性运算前先 `pow(rgb, 2.2)` |

---

## 二、开发规范与交付前 6 条自查红线（23:25 虎哥刚性要求升级）

0. **【0 号铁律 · 必须运行截图并对照 Web 原版】**：任何视觉、UI、菜单、HUD、动作、手球、球场任务，**必须提供实际运行态截图（含特写）并与冻结 Web `71d3509` 并排比对**！禁止“只看代码编译通过就交差”，没有截图比对一律打回！
0.2. **【Mac 模拟器桌面隔离 & 工作时间绝对静音红线（虎哥 2026-12-07 10:32 刚性要求）】**：
   - **禁止弹出干扰工作区**：Mac 跑 iPhone 模拟器统一走 `scripts/ios-sim-qa.sh`（纯后台 `xcrun simctl boot` 无窗口模式，绝不 `open -a Simulator` 抢占桌面 1 / 桌面 3 焦点；若确需可视化窗口，**仅允许放在 macOS 桌面 2**）。
   - **09:00–19:00 工作时间绝对静音**：除非虎哥明确点名测音效，**工作时间内严禁进行任何发声/音频外放测试**（模拟器启动自动带 `-aibaSilent 1` 强制 `AudioListener.volume = 0`）；音频专项试听只安排在非工作时间！
0.3. **【Mac M4 24GB 算力保护红线（禁止多开 Unity & 模拟器用完即关 · 2026-12-07 11:48 刚性执行）】**：
   - **串行互斥 + 超时强杀**：全员调用任何 Unity 批处理命令（编译/导出/截图）**一律必须通过 `bash scripts/unity-run-locked.sh --timeout 300 -- <Unity命令>`**；严禁绕过锁直接拉起第二个 Unity（避免多个 Unity + 10 个 `UnityShaderCompiler` 抢核把 M4 负载顶爆）。
   - **模拟器用完即关**：`scripts/ios-sim-qa.sh` 现已在退出时默认执行 `simctl terminate` + `simctl shutdown`，**禁止把 `aiBABasketball` 或 `SimMetalHost` 挂在后台长期空转耗电产热**；如跑重型全馆画册或导出请放到空闲时段串行跑。
0.5. **【聚焦 7 大主打球场，其余暂缓】**：本阶段**只精雕 7 大主打球场**——NBA（`indoor`）、复古（`theater90s`）、月球/信号（`lunarCrater`）、天山鲜花（`flowerCourt`）、哈尔城堡（`walkingCastle`）、森林（`rainforest`）、圣诞（`christmasEve`）；其他 8 个非主打球场全部暂停优化，集中火力攻 **Web 1:1 界面（菜单/视频/赛中 HUD/比分卡）** 与 **库里动作/脚踝/手球防穿模**！
1. **文件级零冲突**：只改自己任务书里列明的独占文件；提交前用 `git diff --cached --stat` 核对，严禁顺手 `git add .` 把协作者改动一起交进去。
2. **先编译再提交**：任何涉及 `.cs` / `.shader` 的改动，提交前必须通过：
   ```bash
   "/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" -batchmode -quit -nographics -projectPath "$(pwd)/UnityProject" -logFile /tmp/aiba-compile.log
   ```
3. **生命周期闭环**：所有表现层控制器必须自带 `SetPaused(bool)` 和 `ResetOnSwitch()`，保证暂停 0 漂移、切场 0 泄漏、重开 0 残留。
4. **移动端零 GC**：`Update()` / `LateUpdate()` 内禁止每帧 `new` 列表/材质/贴图或 `FindObjectOfType`；材质高亮改用 `MaterialPropertyBlock`。
5. **署名规范**：每条提交末尾成对写明 `Agent:` 与 `Model:`，完成后立即在 [IOS-G5-TASKS-AND-COMMITS.zh-CN.md](IOS-G5-TASKS-AND-COMMITS.zh-CN.md) 回填 SHA 与证据路径。

---

## 三、短期目标与长期目标

- **短期目标（今晚～明日 `1.0.23+` 真机迭代）**：
  1. 消化虎哥对 `1.0.22 (32)` 的真机实测反馈，闭环所有视觉/动作/手感细节；
  2. 攻克四大最高感知缺口：**正式玻璃态主菜单/选人/选场壳**（`QD-14`）、**Web 音频引擎 v3 与核心解说**（`TT-03`）、**三分大赛完整晋级赛制**（`TT-04`）、**其余 4 大动态演进场馆 + 飞行球彩焰拖尾**（`GRK-03/04`）；
  3. 跑通第一条从 `boot-shot` → 正式主菜单 → 选人选场 → 投篮 → 声光观众反馈 → 终场运镜 → 段位战报卡的 **1/1 真机全流程验收**。
- **长期目标（100% 冻结 Web `71d3509` 32/32 零遗漏 1:1）**：
  - 全部 6 大模式（7 入口）、15 个场地（含动态叙事）、33 人完整阵容+专属投篮+装备自定义、252 音档音频引擎 v3、全量中英 i18n、排行榜/回放/体感全部在 iPhone 17 Pro Max 稳跑 60fps 并逐项通过 Web 同机位人工验收。

---

## 四、金标准 v1.0 实机九项（10 单元）正式分工（2026-12-07 14:55 · **`1.0.26 (36)` 已确认为 13:29 实测包** · 详表见 [DEVICE-9-CARDS](DEVICE-9-CARDS.zh-CN.md) & [IOS-1TO1-MASTER-TRACKER](IOS-1TO1-MASTER-TRACKER.zh-CN.md)）

> **开工铁律（§5 / §8 / §9）**：
> 1. **必读顺序（不能换）**：先读 `MIGRATION-GOLDEN-STANDARD.zh-CN.md` → `DEVICE-9-CARDS.zh-CN.md` → `IOS-1TO1-MASTER-TRACKER.zh-CN.md` 顶部+§三之二 → 本公告板顶部，再加读角色专属文档，最后只读卡内指向的 `src/**` 与 `UnityProject/**` 源码行；
> 2. **未交六件真源不许改代码**：全员先交各卡 §5「六件真源包」（骨/球卡必交附录 B 写入者矩阵），G1 过闸后方得改码；
> 3. **迁移期只复刻不优化（§1）**：旧「大包 E / 大包 B3」等非实机九项的增量打包与音频/美化任务按 §9.4 暂缓，优先打穿 P0 六卡至 G4；
> 4. **自签无效，Editor 强推截图无效**。

| 角色 | 领卡范围（实现人） | 必读加读 & 当前首要动作（G1） | 独立复核人 / 独占边界 |
| --- | --- | --- | --- |
| **Antigravity / AGY**<br>（UI/入口/流程 + 集成主控） | **4 卡**：<br>• `U-MENU-01`（P0 封面视频与遮罩）<br>• `U-MODE-01`（P0 模式入口 & `RackRushSpeed100`）<br>• `U-PREGAME-01`（P1 倒计时与入场演出）<br>• `U-HINT-01`（P1 蓄力提示收起与 D-01=2 次） | 逐行抄出 Web `menu.js` / `game.js` / `hud.js` 与 `WebParityMenu*` / `WebParityHudRenderer.cs` 行号，先交 `U-MENU-01` & `U-MODE-01` 六件真源包（按 D-02 保留自由练习并登记平台差异）；同时响应全员 G1 核收与真机推装 | **复核人**：Marvis<br>只改 UI/菜单/模式路由/HUD 提示域，不碰骨架/球手位 |
| **Codex**<br>（**第一主力 · 骨架/手球/第一人称**） | **4 张 P0 卡**（详见 [TASKS-FOR-CODEX.md](../TASKS-FOR-CODEX.md)）：<br>• `U-POSE-01`（站姿主体骨架）<br>• `U-POSE-02`（手指/手腕/鞋底）<br>• `U-SHOT-01`（球与手腕脱离 & 唯一球实例）<br>• `U-FP-01`（第一人称双前臂，按 D-03 本轮做） | **先停旧大包 E**！加读 `TT-AVA-04-STAR30-ACCEPTANCE.zh-CN.md` 与 `TT-AVA-05-FIRST-PERSON-REFERENCE.zh-CN.md`，按行号交出四卡六件真源包 + **附录 B 六类元素写入者矩阵**（消除 `MotionPackPlaybackDriver` order 1500 多头写入与 3 个球对象竞态） | **复核人**：Marvis<br>只改骨架/Pose/投篮球绑定/第一人称前臂域；严禁自审 |
| **Grok bot**<br>（**场馆 & 投篮视觉特效**） | **2 张 P1 卡**：<br>• `U-FX-01`（甜区首投即出星+拖尾）<br>• `U-VENUE-LUNAR`（月球遮挡自动射线门禁 + 机位 & 原资产） | 加读 `CODE-LEVEL-1TO1-STANDARD` / `GRK-03` / `QD-12` / `GRK-30`，**顺手执行 `scripts/parity/web-asset-provenance.sh`**（当前 12 个 Web 引用 10 个未复用），交出 `U-FX-01` & `U-VENUE-LUNAR` 六件真源包与 L2 原资产方案；B3 非九项细节美化暂缓 | **复核人**：Marvis<br>只改 `Grk*` / `Moon*` / 甜区拖尾特效域；不得绕开射线阈值 |
| **Marvis**<br>（**首席独立复核人 · G4 闸门**） | **全 10 卡唯一独立复核人**（**严禁参与任何卡的实现**） | 加读 `IOS-PARITY-REVIEW` / `IOS-PARITY-AUDIT-2026-12-07` / `DEVICE-TEST-ISSUES-2026-12-07` / `MARVIS-QA-BATCH03` / `MARVIS-27`；准备脚本化验收包（含 `scripts/ios-sim-tap-qa.sh` 无头真点击），仅依据黑盒截图/录屏与数值阈值逐卡签收 G4 | 仅写 `docs/migration/MARVIS-*`、`artifacts/marvis-qa/**` 与总表体验判定栏 |
| **Muse (tt)** | **协助组（只读支撑）** | 暂缓新开 C# 改动；配合清理已建草稿冲突与文档/翻译核对 | 仅 `docs/migration/TT-19*` |
| **QoderCN** | **继续暂停派单** | 继续暂停派单 | 只读 |
