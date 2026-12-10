# aiBA iOS 迁移任务与提交总表

> **开工与交付**：先看[全员公告板](TEAM-BULLETIN-BOARD.zh-CN.md)的当轮候选与分工，按[逐项复刻与独立验收](IOS-PARITY-REVIEW.zh-CN.md)回填工程状态和体验判定。下文的 31、32 等包号保留为历史证据；验收行写实际测到的包号及源码 SHA。

更新于 2026-12-10 14:30（**重整旗鼓新阶段正式生效**：第一层「空球场投三分」清零冲刺，方案见 [12月10重整旗鼓-迁移项目新阶段.md](12月10重整旗鼓-迁移项目新阶段.md)）。所有协作者从本地 `ios-version/docs/` 找到本表领任务并按行回填。最新主力梯队：**第一主力 Grok · 第二主力 AGY · 第三主力 Marvis & Codex · 终审 Tiger**。

> **🔔 正式版上线前必办备忘（`REL-AUDIO-DEFAULT-ON`，虎哥 2026-12-10 14:27 拍板登记）**
>
> Build 44 已确认真机外放有声。为避免迁移期高频真机/模拟器调试吵人，**现阶段 iOS 默认关闭声音（默认静音，支持 `-aibaAudio 1` / `--audio` 启动参数强制开启或在游戏设置页手动打开）**。**正式版上线/提审前，必须将 iOS 默认声音开关改回「默认开启」！**

> **🧹 2026-12-09/10 全员测试卫生与模拟器铁律（每次测试必守）**
>
> 1. **测试过程临时资产先建台账，结束前清理可删项**，交付回执写明「已清理清单」与「保留的正式证据清单」。
> 2. **开新模拟器前先查已开台数**（空闲的先关，别关他人正在用的，不确定先问虎哥）；**同一批次连跑多馆期间保持模拟器常驻不中途关，整批结束（含 `trap` 异常退出）按本批次启动的 UDID 自动 `shutdown`**。

## 🚀 2026-12-10 新阶段正式派单：阶段 1「第一层：空球场投三分」清零冲刺（一票否决）

> **执行铁律**：① 第一层（`球员 / 篮球 / 篮球架 / 篮球框 / 篮球网 / 篮球场地 / 地面划线 / 投篮动作`）未全绿前，**原 Wave 3 二/三层任务全面冻结挂起**（半成品已安全归档至 `origin/stash/w3-grk-03-env` `d2ece872` 与 `origin/stash/w3-mrv-01-ui` `85d9f368`）；② 阶段 0 已完成拆清（调镜 `32755d0b`、静音参数 `b16482ac`、Marvis 连跑链 `b1cdc07e`）；③ 完整规则与四方签字见 **[12月10重整旗鼓-迁移项目新阶段.md](12月10重整旗鼓-迁移项目新阶段.md)**。

| 任务编号 | 主力梯队与负责人 | 写入文件域与前置/串行约束 | 具体任务与三档验收标准 | 复核与终签 | 状态 |
| --- | --- | --- | --- | --- | --- |
| **L1-GRK-01**<br>全 7 场篮架源头清零 | **① Grok**<br>（Grok Bot） | `IndoorArenaAtmosphere.cs`<br>`VenuePresetManager.cs`<br>旧程序化篮架装配清理（与 `02` 串行分 commit） | 从装配唯一写入者源头根除：室内馆红框斜插油漆区粗灰支架与双篮架（`t191-05/11`）、复古馆不透明灰板/黑方板/正中粗柱切字 `BA/ASS`（`theater-hoop-compare.png`）、月球上下拆开双篮筐与脱离篮圈（`t191-12/13/14`）；全 7 场直进与连切均只有唯一正确一套篮架。 | **Marvis** 三档初筛<br>→ **AGY** 原图终签 | 待领（立即启动） |
| **L1-GRK-02**<br>撤屏幕切后期 + 场地横缝核查 | **① Grok**<br>（Grok Bot） | `IndoorArenaAtmosphere.cs`<br>`AiBAFilmicGrade.shader`<br>`AiBAWave2RenderParity.cs`<br>`VenuePresetManager.cs`（与 `01` 串行） | 撤掉 `60267171` 屏幕上下切开后期改真实光照/材质；核查处理月球横向白缝（`t191-12/14`）及雨林/圣诞疑似横缝（切断/遮挡场地、划线或人球即按第一层清零，纯远景背景接缝登记入阶段 2），消除花海木板四周彩色碎边。 | **Marvis** 三档初筛<br>→ **AGY** 原图终签 | 待领（串行紧接） |
| **L1-AGY-01**<br>1P 手球贴合与袖套根治 | **② AGY**<br>（Antigravity） | `FirstPersonArmsRigController.cs` 等实际 1P 手球入口（标清唯一写入者） | 根治 `t191-07/08/09` 第一人称球悬空不贴手、双手底边断腕、右前臂白袖套脱节，持球→举球→蓄力→出手全程实贴连贯。 | **Codex** 主复核<br>（原图+连续帧） | 进行中 |
| **L1-AGY-02**<br>3P 球穿头与左脚外翻根治 | **② AGY**<br>（Antigravity） | `AvatarShotMotionController.cs` 等角色/脚部骨骼入口（标清唯一写入者） | 根治 `t191-03` 3P 举球嵌进粉色头发、`t191-01/04` 左鞋外翻露蓝色鞋底，双脚正向自然落地并通过室内馆投篮 3 相位验证。 | **Codex** 主复核<br>（原图+连续帧） | 进行中 |
| **L1-AGY-03**<br>42 张 Web 基线 + iOS 直拍 + 预埋测试 360° 视角 | **② AGY**<br>（Antigravity） | 新增独立 `scripts/ios-l1-cam-capture.sh` + Unity 测试直拍/自由相机钩子（不碰 Marvis 脚本） | ① 导出冻结 Web **7 场 × 6 静态质检机位（含补回的高位斜侧）= 42 张永久基线** + 室内馆投篮 3 相位基线；② iOS 落地无冷启动/带局内态校验的直拍，并**预埋非用户功能（脚本/测试开关触发）的随时 360° 自由环绕+缩放检查视角**；③ 优先交付首批有效图解锁 `L1-MRV-02`。 | **Codex** + **Marvis** | 进行中（高优前置） |
| **L1-MRV-01**<br>结构封闭表 + 真机复现路径锁定 | **③ Marvis**<br>（Hy4） | `docs/migration/MARVIS-*.md`（注：无 Jev，Jev 不入工作范围） | ① 固化第一层 8 物件「结构位置关系封闭是非检查表」；② 在干净基线下锁定虎哥真机 14 张（月球双筐、室内斜插柱等）的精确进场/切场复现路径（直进 vs 跨场连切）。 | **AGY** | 待领（立即并行） |
| **L1-MRV-02**<br>7 场第一层三档初筛与并排图 | **③ Marvis**<br>（Hy4） | `docs/migration/MARVIS-*.md` + `simtap-noinstall.sh`（**硬前置：`L1-AGY-03` 首批有效图**） | 用新直拍（及调镜捏合）对 `L1-GRK-01/02` 出具 7 场 × 6 机位三档初筛表与并排图，交 AGY/Codex 原图终签。 | **AGY** + **Codex** | 待前置 `L1-AGY-03` |
| **L1-CDX-01**<br>迁移期默认静音 + 角色复核 + Build 45 | **③ Codex**<br>（gpt-6.2-sol） | `TrainingGymAudioHaptics.cs`<br>`AibaBuildInfo.mm`<br>`Audio/` / `ProjectSettings.asset` / `IosPoseBuildSettings.cs` | ① 落地迁移期 **iOS 默认关闭声音 + `-aibaAudio 1` 带参开启**，实测 6 层音轨并登记 `REL-AUDIO-DEFAULT-ON`；② 主复核 `L1-AGY-01/02/03` 并补 `12月9` 方法表 `Codex` 行；③ 第一层全绿后封 **Build `1.0.35 (45)`** 装 `TigerBro`。 | **AGY** + **Tiger** | 待领（立即启动①②） |

## ⏸ 2026-12-09 原 Wave 3 派单（二/三层任务已按 12-10 新阶段冻结延后至阶段 2 / 阶段 3）

> **开工前提**：① 先 `git fetch origin && git merge/rebase origin/codex/ios-g5-sync-20261207`（对齐 `4c927eec` 及之后提交）；② 严禁自签，交付必须带无头模拟器真点按实拍对比证据（+ 临时资产清理回执 & 零残留模拟器自检）；③ Tiger 正在真机质检 Build 44，若真机反馈高优问题由主控随时插队调整。

| 任务编号 | 唯一负责人 | 独占文件域（严禁跨界） | 具体任务与验收口径 | 独立复核人 | 状态 |
| --- | --- | --- | --- | --- | --- |
| **W3-GRK-01**<br>室内馆光比 1:1 压深 | **Grok**<br>（Grok Bot） | `IndoorArenaAtmosphere.cs`<br>`FlagshipFloorGlossPreset.cs`<br>`AiBAWave2RenderParity.cs`<br>`AiBAFilmicGrade.shader` | Build 44 基准看台亮度约 `98`、地板约 `123`；对齐冻结 Web（地板 `≈143`、看台 `≈34–56`），将看台压深到 `45–65` 区间、浅枫木地板提到 `135–155` 且保留暖倒影，不复现 Build 42 死黑或过曝。 | **Marvis**<br>（模拟器量化+并排图） | 待领 |
| **W3-GRK-02**<br>清零右翼 `SREKAL` 与剩余镜像 | **Grok**<br>（Grok Bot） | `AiBAWave2RenderParity.cs` | 修复右翼转播机位左上角大屏紫牌 `SREKAL` 与篮架护垫 `ABiA` 水平镜像（不污染共享 `.mat`、不破坏 `24/21` 秒表与冠军旗），补齐左翼+右翼转播近景验图确认 100% 正向可读。 | **Marvis** | 待领 |
| **W3-GRK-03**<br>复古馆与室外代表场 Linear 复查 | **Grok**<br>（Grok Bot） | `IndoorArenaAtmosphere.cs`<br>`VenuePresetManager.cs`（仅光/雾/材质参数） | Linear 管线下复查 `theater90s` 及 2 个室外代表场（`flowerCourt` / `beachSunset`）是否有过曝、暗部死黑或雾色异常，交同机位实拍对照图并收敛。 | **Marvis** | 待领 |
| **W3-MRV-01**<br>百分大战顶栏防遮挡 + 结算弹窗 1:1 | **Marvis**<br>（Hy4） | `WebParityHudRenderer.cs`<br>`TrainingGymHudPlaceholder.cs`<br>`AiBAResultOverlayController.cs` | ① 修正百分大战顶部居中比分板左缘轻微遮挡左上角 `百分大战 · BATTLE` 的文字重叠；② 按冻结 Web `src/ui/` 统一结算弹窗结构、指标行与按钮层次，替代异构结算页。 | **Codex** | Marvis 部分交付 2026-12-10<br>①已改码未编译<br>②NEXT 结算结构重构<br>[报告](../../artifacts/marvis/W3-MRV-01/report-w3-mrv-01.md) |
| **W3-MRV-02**<br>补齐 Web 赛前骨架（难度框 + 触屏/体感 + 选点衔接） | **Marvis**<br>（Hy4） | `AiBAFormalMenuController.cs`<br>`WebExactMainMenuDrawer.cs` | 按冻结 Web 主路径补齐居中悬浮难度框与「操作模式（触屏 / 体感）」入口，顺滑衔接赛前选投篮点页，且保持主路径无多余「自由练习 / 装备工坊 / 随机对手 / 对战加载页」回跳。 | **Codex** | Marvis NEEDS IMPL 2026-12-10<br>缺居中难度框与操作模式入口<br>[报告](../../artifacts/marvis/W3-MRV-02/report-w3-mrv-02.md) |
| **W3-MRV-03**<br>更衣室与选场去占位 + 力量条抗锯齿 | **Marvis**<br>（Hy4） | `AiBAFormalMenuController.cs`<br>`WebParityHudRenderer.cs` | 替换更衣室纯色方块与选场纯色渐变框为真实球员/场馆预览图（复用现有资产），优化局内投篮力量条抗锯齿与层次；同步承担 `W3-GRK-*` 与 `W3-CDX-*` 的独立模拟器门禁复核。 | **Codex** | Marvis NEEDS IMPL 2026-12-10<br>三处占位已定位未改码<br>[报告](../../artifacts/marvis/W3-MRV-03/report-w3-mrv-03.md) |
| **W3-CDX-01**<br>清理 Build 44 临时目录 + 固化自动清理 | **Codex**<br>（gpt-6-luna） | 构建脚本 / 本地 `/private/tmp/aiba-build44-device` | 核查并删除已装完真机的 `/private/tmp/aiba-build44-device` 临时导出产物（正式记录已落 `IOS-BUILD44-DEVICE-RELEASE.zh-CN.md`），在出包脚本加入临时目录登记与结束自动清理（含 `trap`）。 | **AGY** | 待领 |
| **W3-CDX-02**<br>6 层音频非静音电平实证与调平 | **Codex**<br>（gpt-6-luna） | `Assets/AiBA/Audio/`<br>`Assets/Plugins/iOS/` | 结合 Tiger 对 Build 44 的真机听感反馈，对 6 层音频（BGM、场馆底噪、拍球/出手、刷网/打铁、倒计时哨、解说/UI）做非静音实测与电平对齐（目标 ~`-17 dB`），确保无静音漏层或爆音。 | **Marvis** | 待领 |
| **W3-CDX-03**<br>1P 真手/骨骼核验 + 4 模式整局回归 | **Codex**<br>（gpt-6-luna） | `Assets/AiBA/Gameplay/`<br>`Assets/AiBA/Runtime/`（非 UI 文件） | 在 Build 44+ 同源包复核 1P 五指手模持球压腕、开场暴扣/特殊起跳无翻折劈叉；补跑三分大赛、百分大战、绝杀时刻、全景投篮 4 模式从正式入口到结算重开的整局实拍回归。 | **Marvis** | 待领 |
| **W3-CDX-04**<br>交叉复核 UI + 封包 Build `1.0.35 (45)` | **Codex**<br>（gpt-6-luna） | `ProjectSettings.asset`<br>`CHANGELOG.md`<br>`IosPoseBuildSettings.cs` | 独立复核 Marvis `W3-MRV-*` 并合入三方通过项（吸收 Tiger Build 44 真机反馈），带 `AibaGitSha` 升版本至 `1.0.35 (45)` 安装 `TigerBro`，交付时附临时资产清理清单与零运行模拟器确认。 | **AGY / Tiger** | 待领 |
| **W3-AGY-00**<br>统筹、证据复核与放行 | **Antigravity**<br>（AGY） | 仅文档与验收门禁 | 收集 Tiger Build 44 真机质检反馈、调优 Wave 3 优先级、肉眼复核三方实拍证据并把关 Build 45 放行，不直接写业务代码。 | **Tiger** | 进行中 |

> **轮值交接：2026-12-06 晚由 Codex 交给 AGY 主控。** 当前主控负责今晚的优先级、协作者分工和集成协调。31 号包已装入并启动，Tiger 正在体验；收到反馈前不要覆盖手机上的 31。交接细则见 [AGY 当前主控任务](../TASKS-FOR-AGY.md)。

- 网页对照基线为 `71d3509`（v2.49.16）。
- 12 月 6 日交接记录的体验包为 1.0.21 (31)，本次集成源代码 `ef6793c7`（iOS 分支 `g5-full-migration`）。用户的画面、手感和整局验收仍待回报。全量 50 项是盘点索引，首条完整产品流程的验收标准见下节。
- iOS 集成基线为本机记录的 `origin/codex/ios-g5-integration` → `4adf9d1`（1.0.10 (20)）。三分赛 PR #24 的已知远端提交为 `eabca3e`，本地验收候选为 `fd42b8d`（1.0.12 (22)）。做验收时记录实际使用的提交号、版本号和运行环境。
- 开工先读 [开发说明](../DEVELOPMENT.zh-CN.md) 和 [提交规范](../COLLABORATION.md)。视觉工作另读 [制作指南](../AESTHETICS_AND_CRAFT_GUIDE.md)。完整目标、旧进度口径及已知差距见 [G5 现状审计](G5-REALITY-AUDIT-2026-12-05.zh-CN.md)。

## 体验质检流程交付 · 2026-12-07

| 任务 | 实际 Agent / Model | 改动范围、证据与交付 SHA | 当前状态 |
| --- | --- | --- | --- |
| QA-PARITY · 逐项复刻与独立验收 | Codex / GPT-6 | `79517728` · [开发与质检规范](IOS-PARITY-REVIEW.zh-CN.md)、[审查及 QD-19 首次退回](IOS-PARITY-AUDIT-2026-12-07.zh-CN.md)、协作入口与 Core03 结果文案 | 四张 P0 动作任务 G1 源码核查 `3ceb69d3`、Web 23 号静音诊断帧 `556d5c76`、球对象序列化引用核对 `c0a76115`、23 号运行时实例与 Web 关节采样 `b7a3e0d6`（Codex / gpt-6.1-terra），[真源包与写入者矩阵](G1-TRUTH-U-POSE-SHOT-FP.zh-CN.md)待补 23 号实测和实例绑定、待集成 owner 复核；规范已交付；午后复查 `3ca3c483`（Codex / GPT-6）复核 35 模拟器证据、36 构建记录、冻结 Web 与 B3 原图，补入[九项体验与模型差距分析](IOS-PARITY-AUDIT-2026-12-07.zh-CN.md#午后复查--工程进展与玩家体验)。暂停布局已缩小，触控及整局真机仍待签收。 |

| U-CAM-01 / U-POSE-03 · 独立复核 | Codex / gpt-6.1-terra | `d42d1798` · [复核记录](G4-REVIEW-U-CAM-01-U-POSE-03.zh-CN.md)，`0c6fc6e1` 已合入，`772c8f1e` 构建 1.0.30 (40) 并安装 TigerBro | CAM-01-40-01 源码发现循环条件差异，CAM-01-40-02 自定义设置入口待验证。两卡正式对局画面及整局仍待独立复核。 |

| 1.0.31 (41) 放行终审 | Marvis / Hy4 | `8e5e5428`（无头模拟器复建包，1.0.31 / 41） | 退回 · 差距 M31-1 / M31-2 / M31-3，M31-4 待补证 |
| Wave 1 · P0-01/02/03/04/05/07 与 Grok 粒子合体 | Codex / gpt-6.2-sol，Grok / Grok | `6b3659b6` · `origin/codex/ios-g5-wave1-core` · [真源、41 号实拍与复核清单](WAVE1-CORE-G1.zh-CN.md) | Release 模拟器实拍确认 41 号、左翼开局与首关 10 分。仍有亮紫颗粒方片。音轨电平、动作细节及独立验收待 Marvis。 |

| 1.0.32 (42) 三路合体 · 独立复核 | 集成复核 Codex / gpt-6.2-sol，交付 Grok / Grok、Marvis / Hy4 | 构建源码 `7da5441d` · Grok `14a77c7f`、Marvis `10d466bb`、Codex `c1ac8af1` · [42 号实拍复核](IOS-BUILD42-INDEPENDENT-REVIEW.zh-CN.md) | Release 包版本与安装哈希已核对。首页全屏、五入口、暂停四图标及室内紫方片复现路径通过。UI 总体退回，昵称重启、选人旁路、额外 HUD 与晋级文案待修。 |

| 1.0.33 (43) · Linear 候选与独立复核 | 交付 Grok / Grok，交接 Marvis / Hy4，构建复核 Codex / gpt-6.2-sol | 构建源码 `6ea06f5e` · 渲染 `d1c0f5b6`、`872ac599` · [真点按复核与 Web 对照](IOS-BUILD43-LINEAR-REVIEW.zh-CN.md) | Release 模拟器构建、安装哈希及首页版号确认。室内篮板钟与边线钟主数字朝向通过；极端明暗改善，光影复刻退回，地板偏暗和看台偏蓝待修；白色菱形按 Tiger 决定跳过。 |

| 1.0.34 (44) · 难度目标与构建溯源 | Grok 渲染基准 / Grok Bot；玩法与发版 / Codex / gpt-6-luna | [44 号真机发版记录](IOS-BUILD44-DEVICE-RELEASE.zh-CN.md) · `6f0e2f90`（三个 Grok 渲染文件独立基准，不签 1:1）· `03f1d646`、`76e4619b`（目标表、plist Git SHA 与首页显示） | Unity Release 导出与 Xcode 真机 archive 成功。自动签名使用已登录 Personal Team `6XK2F34XNV`；包内版本 `1.0.34 (44)`、`AibaGitSha=1bfec5b6`。TigerBro 安装与正常启动通过。未传静音参数；设备扬声器听感需用户确认。 |

## 首条完整体验与全量迁移进度

**Codex 独立负责首次启动、主菜单和选人、赛前入场、比赛 HUD、结束演出和比分卡、音频接线、整局验收与装包。** 首条验收路径固定为写实库里 30 号、复古剧院、经典投篮机。AGY 负责动作/手球接触、角色受光、场馆比例与观众反应。以冻结 Web `71d3509` 和同一 iOS 构建逐项对照。

| 体验环节 | 手机 30 和现有证据 | 达到完整体验还缺什么 |
| --- | --- | --- |
| 冷启动与首次互动投篮 | Xcode 已验证启动应用。现有入口直接加载训练馆 | Web 的低机位开场、走入画面、点击投球、刷网后揭开首页；首装与第二次启动区分 |
| 主菜单与选择 | 模式、场地、角色均有入口，30 仍以调试卡片组织，角色靠循环切换 | 正式首页、直接选人、选中反馈和窄屏布局；逐个核对 Web 可用入口 |
| 赛前入场 | 有赛前环绕机位和动作包，正式菜单直接开始规则计时 | 正式入口串起 Web 赛前动作和镜头，入场结束后再开放投篮 |
| 比赛规则与触控/体感 | Classic 开局、出手、补球、暂停、结算和重开已有正式场景回归；体感和回放有历史设备验收 | 当前体验包同一条路径重跑，核对手感、换场、回放和中断恢复 |
| 球员、球与场馆画面 | 库里、篮球与复古剧院在同一对局出现，另五座优先场已走过正式开局与计分 | Web 同帧对照持球到落地、穿模与光影；检查场馆比例、球体材质、观众响应 |
| 音频 | 有菜单音乐、球馆环境声、出手与命中事件接线，现存自动检查全程静音 | 按真实时间轴确认首次投篮、入场、进球/打铁、暂停及终场听感 |
| HUD 与比赛数据 | 计时、比分、库存及结算所需的命中、出手、连中、逐关成绩已有数据 | HUD 和比分卡真实呈现所需数据；Web 的投篮类型与关键球统计另外对齐 |
| 终场、比分卡与返回 | 有结果弹窗、回放、重试和返回菜单 | 终场到比分卡的演出、比分和逐关详情、结果动作在完整一局验证 |

| 全量模块 | 可核实进度 | 尚待完成 | 负责人 |
| --- | --- | --- | --- |
| 玩法 | 7/7 有入口，经典、百分竞速、百分大战和三分赛 4/7 有候选整局流程证据 | 练习、全景和绝杀逐模式收口。全模式对齐手感、赛事演出、数据及真机复验。三分赛仍需同步 G5 协作分支 | Codex |
| 球场 | 15/15 有预设，首发 6/6 有正式开局和计分证据 | 当前包逐场视觉、世界比例、材质、动态环境和设备性能 | AGY 资产，Codex 集成 |
| 球员与动画 | 正式入口可显示写实库里和可切换阵容，有 Web 基准和已导入动作包 | 每位角色的持球、出手、脚底、材质、比赛外演出和特殊动作实测 | AGY |
| 产品流程 | 经典投篮机可从菜单打到结算。完整体验验收 **0/1** | 首次加载、选人、入场、比赛到终场的逐项对照及同包签收 | Codex |
| 原生与发布 | G0–G4 样板曾通过 20/20，30 已在 iPhone 启动 | 最新候选的原生能力复验、性能、TestFlight 和商店 | Codex、AGY |

历史 48/50 是盘点登记。严格 1:1 进度按上表各模块的可核实范围跟踪。全量体验验收项仍在拆解，暂时没有可复核的总百分比。

Unity 增强以独立版本对照记录。相机体感、原生回放分享、存档有历史真机门槛通过。森林网格减重与七场移动性能有分支或编辑器证据。安装 31 的同版本画质、帧时间、热态稳定、切场内存、音频与生命周期没有完整验收批次，暂不报优化总百分比。

**本轮交付 · 多人集成 / Codex 收口**。集成分支 `g5-full-migration` 的源码提交 `ef6793c7` 已重新导出 Xcode 工程并构建 1.0.21 (31)，经 CoreDevice 安装并成功启动于 iPhone 17 Pro Max。该分支收录 Codex 的完整比赛流程、AGY S10–S12 球员/场地/观众改动、Qoder QD-08/09 与 QD-03/04/06/07、TT/Muse 动作与模式交接、Marvis 采集工具、上游 Last Shot / T‑Mac 合入。Qoder 文档的独立提交为 `11f1bd47`、`9ca6a4a3`、`2d7ba93a`、`c24a3439`；AIBA Dev Bot 的加入申请另有 `ef6793c7`。正式菜单可按名单选人，经典投篮机有可跳过的入场镜头、实投计数和终场比分卡；Unity 回归通过。Tiger 尚待亲自验收该包的视觉、手感、音频和完整一局；首次互动投篮与 Web 入场/终场演出的逐帧一致性也仍开放。注意：本机 `codesign --verify --deep --strict` 报 `CSSMERR_TP_NOT_TRUSTED`，但设备安装和启动成功；TestFlight 分发前需查清签名证书信任链。

## 开工与交付

1. 开工前在任务行填执行人、基准提交、会动的文件或资源。每项任务只有一位执行负责人。碰到他人的文件或共享接口，在本表标出冲突，和负责人对齐后再动。
2. 形成一个可审阅的小改动就单独提交。提交前核对差异，只暂存自己的文件。当天完成交接时填写改了什么、分支、提交 SHA、验证结果和剩余问题。仍在做的任务收工时写明进度和下一步。
3. 每条贡献提交在正文末尾成对填写 `Agent:` 和 `Model:`。有多组实际贡献就逐组记录。模型按当次实际使用填写，能确认到系列就写系列，查不到先标「待补署名」。纯人工用 `none` 和 `none`。代提交保留原贡献者的署名。Codex 核对提交尾注、证据和合入记录。
4. 无 Git 能力的协作者在本表提供改动文件、实际 Agent/Model 和证据，由 Codex 按任务单独代提交。只有运行证据的任务可提交简短报告，原始日志、截图和临时工程引用本地路径。
5. 状态按「待领 → 进行中 → 待代提交或已提交 → 待复核 → 已合入」填写。材料交回与玩法验收分别记录。已合入填目标分支和合并 SHA，遇阻填具体原因和下一次复核条件。新任务结果原路径归档，进度以此表为准。

## 当前任务与提交

| 任务 | 唯一负责人 | 本轮范围和交付 | 当前状态 / 分支、SHA 或证据 |
| --- | --- | --- | --- |
| G5-A · 版本和提交收口 | Codex | 维护本表，核对 iOS 集成基线、候选和本地改动归属 | 已更新至 `g5-full-migration` / `ef6793c7`；1.0.21 (31) 与本次集成源码对应，已安装并启动。Tiger 主观验收待回报 |
| P0-PREVIEW · 库里复古馆体验包 | Codex | 为已有库里动作及复古馆加默认试玩入口和网页弧形力度条 | `b64019d`（1.0.14 (24)）已在 iPhone 17 Pro Max 签名安装并启动。已修正 AGY 对比图与实战之间的渲染接线，真机感受与场地 1:1 复核开放 |
| PREVIEW-POSE · 库里实战姿势、镜头、球比例与接触影 | Codex | 整理 Web 程序动作差异，先修地面脚踝基准、球显示尺寸、基础比赛机位和脚下影 | `79ea4bf` · 1.0.15 (25) 已签名安装。远程启动时 iPhone 锁屏。竖屏编辑器验证取景、球大小和鞋底接触影，待真机画面与手感复核 |
| QD-09 · 复古馆五球架外观 | QoderCN | 参照 `71d3509` 的 `src/rendering/model-detail.js`、`props.js`，在独立任务提交中新增 `CurryPreviewRackGeometry.cs` 与 meta，依据 Web 尺寸生成支脚、导轨和端板，另交接定位点与占位网格替换方式 | 代码已合入 `g5-full-migration`；单网格 7 子材质，含支脚、双导轨、缓冲与五槽隔垫，库存映射已实现。**2026-12-06 夜间冲刺已交付**（提交 `37fcd6e1`）：`BallRackStockVisual.Awake → InstallRackGeometry()` 运行期移除 `RackFrame` 灰砖占位并生成 `RackGeometry`，球架球按 `SlotLocal` 归位；挂载位改为 Web `placeRacks` 位姿（身侧 0.80 m、身后 0.27 m、根高 0.45 m、本地 +X 指向篮筐），由 `TrainingGymConfig.RackMount` 统一 Runtime/表现层，`TrainingGymSpotSynchronizer` 与 `TrainingGymCameraRig` 换点同步；传球助手 `#10` 固定于外侧本地 `(0.26, -0.45, -0.56)`、yaw 10°，脚趾骨距球架背面 0.07 m。编辑器三视角证据 `artifacts/qd-09/01_rack_front.png` / `02_rack_assistant_side.png` / `03_rack_top_clearance.png`（本地 gitignore）。未做真机 Play Mode 截图；广告面仍用默认深蓝材质。交付报告 `docs/migration/QD-09-QD-13-NIGHT-SPRINT-DELIVERY.zh-CN.md`（证据图 `docs/migration/evidence/qd-sprint/`） |
| QD-10 · 机位与篮球程序化对齐 | QoderCN | 按 `71d3509` 的 `camera.js`、`materials.js` 重写 Unity 三机位：宽高比自适应 FOV、球员+篮板视锥取景、指数阻尼、一人称持球下压/球弧抬升；新增程序化比赛用球（沟槽凹陷、皮革凹凸、法线贴图） | `f5b1e5b` · 1.0.9 (19)。相机 rig、机位同步、球工厂与采集工具已提交；Last Shot 球锚点和持球接触接线叠在 Codex 未提交的实战改动上，随其提交。编辑器渲染验收 `/tmp/aiba_parity2`（Match/Broadcast/FirstPerson × 1280×720、720×1280 + 球特写），批量编译通过 |
| MARVIS-07 · 三机位实战验收工具 | Marvis | 单独新增编辑器采集工具 `CurryPreviewCameraCapture.cs` 与 meta，静音记录默认跟随、一人称、转播的分辨率、FOV、镜头位置和原图 | 已完成 2026-12-06，结果见 `artifacts/marvis/MARVIS-07/result.md`。三机位原图各一张（1707×1280）+ FOV 60/62/46、世界坐标与欧拉角，均为编辑器 640×480 横屏视口实测（`unity.log`）；`ScreenCapture` 在编辑器内不可用，改相机渲染到 RenderTexture，故不含 Overlay HUD。iPhone 竖屏分支（源码常量 FOV 72/68）未实测，只记常量不作实测结论；未做真机、未判通过 |
| TT-AVA-03 · 库里 Web 程序姿势与取球时间轴 | Muse (tt) | 按冻结 Web `71d3509` 记录库里从球架取球、接球、下蹲、蹬地、离手、随挥和落地摆臂的实际函数、时间点与鞋底约束 | `41125ad`，Web 取球与跳投时间轴已复核入库。Muse (tt) / Muse Spark，Codex 复算滚位时点。 |
| P0-PLAY · 主玩法集成 | Codex | 三分赛、百分竞速、百分大战、投篮机的正式入口、整局结果和重试 | 原实现 `eabca3e` 由 Codex / gpt-6-luna 提交。修复提交 `fd42b8d` 由 Codex / gpt-6.2-sol 提交，完整 Core03 和四项训练馆流程已通过。候选为本地提交，待更新 PR 和真机复核 |
| MODE-06 · 绝杀时刻 | Codex | 首发玩法之后补逐关复刻。本轮只跟进 Core03 失败对 P0 的影响 | T-Mac 移动逻辑 `076702c` 已通过 PR #21 纳入 `4adf9d1`，Codex / gpt-6.2-sol。共享目录另有待确认归属的差异 |
| UNI-06-VENUE · 首发六场地 | AGY | 保留场地资产的唯一负责人。全部 6 个首发场地已按 A+ 无损管线完成 Three.js r187 → Unity 100% Gate 1/2 迁移、5 机位同参数 Gate 3 验收（含 `manifest.json` 锁定机位/FOV/分辨率与 `gate-report.json`）及世界原点运行时接线（隐藏重叠旧地板/旧壳） | 6/6 已提交至 `g5-full-migration`（Antigravity / Gemini 4 Neon）：1) `lunarCrater` (`0f4ddfd`，PSNR 19.07–20.35 dB)；2) `theater90s` (`7c85dd0`，25,152 实例，cam0 SSIM 0.8548 / 24.14 dB)；3) `indoor` (`e8a430b`，25,152 实例，已世界原点接入 `IndoorArenaAtmosphere.cs`，cam0 SSIM 0.7728 / 18.88 dB)；4) `flowerCourt` (`a72b0b5`，16,458 实例，世界投影白线，cam4 18.15 dB / cam2 SSIM 0.7111)；5) `walkingCastle` (`9cc9915`，15,064 实例，吉卜力全景天穹，cam4 19.21 dB / SSIM 0.8183)；6) `rainforest` (`7cc45da`，9,968 实例 / 6.6M 顶点，双面 AlphaCutout 树冠，cam4 18.96 dB / cam1 18.39 dB)。证据见 `artifacts/aplus-extract/{lunarCrater,theater90s,indoor,flowerCourt,walkingCastle,rainforest}/{manifest.json,gate-report.json,renders/compare_cam*.png}`；待 Codex 合入集成线与真机 Gate 4 性能复核 |
| UNI-06-AVA · 球员资产和公共动作包 | AGY | 负责模型、骨架和公共动作包。写实库里实战驱动归 CDX-S1 | 原始 `c580b4e` 的精修已以 `bd01367` 进入 `4adf9d1` 历史，署名 Antigravity / Gemini 4 Neon。库里模型和动作已进入正式试玩，逐帧网页对照待补 |
| QD-08 · 三分赛规则复核 | QoderCN | 从原收件箱三分赛复核任务接续。只读 `eabca3e` 对 `71d3509`，核对排名同分、AI 计分、决胜球和重开。交单独文件 `docs/migration/QD-08-CONTEST-RULES.zh-CN.md` 或同名本地报告 | **待复核 / 待代提交**。2026-12-06 已交 `docs/migration/QD-08-CONTEST-RULES.zh-CN.md`（基准 `eabca3e` × `71d3509`，只读静态核对；三项待 Codex 决策：难度未接线、网页决胜轮数跨场次累计 vs iOS 每场清零、中途退出后开新赛可能抛异常）。Agent: QoderCN / Model: Qoder；未提交，待 Codex 核对后按单项代提交。原收件箱的三分赛临时编号 QD-06 改为 QD-08，已提交的 QD-06 提审审计保留原号 |
| MARVIS-06 · NBA 室内和复古配对准备 | Marvis | 两场的网页与 Unity 构建、机位、FOV、画质和运行时资产核对 | 已交 `artifacts/marvis/MARVIS-06/result.md`。现有图缺同机位参数，复古馆无法据此判 1:1 |
| TT-AVA-02 · 首发投篮动作验收卡 | Muse (tt) | 接续 TT-AVA-01。把五名已有映射的球员整理成验收卡，列出举球、离手、跟随、落地四个关键帧，每人注明手球接触、鞋底、肘膝和参考来源。交 `docs/migration/TT-AVA-02-SHOT-ACCEPTANCE.zh-CN.md` | 待代提交。已交 `docs/migration/TT-AVA-02-SHOT-ACCEPTANCE.zh-CN.md`（2026-12-06，五名球员四关键帧齐全，含落地帧验算）；基准冻结网页 `71d3509`；Agent: Muse (tt) / Model: Muse Spark；待 Codex 核对后按单项代提交 |
| MARVIS-04 · 三分赛菜单与结果页 | Marvis | 用本地候选 `fd42b8d`（1.0.12 (22)，`artifacts/mode06-tmac-story` 中的 `codex/ios-g5-p0-contest` 分支）检查入口、计数、结算、重试和窄屏按钮 | MARVIS-06 已交。候选目录当前在试玩分支，复核三分赛时按任务指定提交取独立副本 |
| QA-02 / REL-02 · 真机和发布 | Codex | 汇总设备、包版本、构建 SHA、性能、回放及提审材料，协调 AGY 的画面验收 | 有历史设备与编辑器证据。最新发布候选和热态真机验收待补 |

## 主力冲刺分工 · 2026-12-06

| 任务 | 唯一执行负责人 | 优先级和交付 |
| --- | --- | --- |
| AGY-S1 · 复古馆实战画面与移动端开销 | Antigravity | 先做。从现有 `fe149ac` 交付可独立合入试玩的场地改动。按 Web `71d3509`，用正式入口开一局，在弧顶与侧翼复拍，核对调色、枫木倒影、烟尘光束、阴影、看台和尺度。提供可复跑的三局帧耗时、内存与切场实测，设备离线时把真机项单列。场地代码和 shader 归 AGY。已对试玩基线跑补丁预检，`VenueAPlusImporter.cs` 与 `IndoorArenaAtmosphere.cs` 有重叠，场地分支需保留试玩已有的世界原点、旧地板隐藏及还原逻辑。 |
| AGY-S2 · NBA 与圣诞雪地 | Antigravity | 复古馆交第一批后开工。NBA 先查 Web 调色、木纹高光、看台和比赛机位，圣诞雪地核对现有雪松、积雪、灯光、雪粒子并补同机位实战证据。两场独立提交，之后才轮到鲜花、森林和哈尔城堡的实战复验。 |
| CDX-S1 · 写实库里实战跳投 | Codex | 从 `2980ff3` 接主力动作。负责投篮、取球、镜头交接、力度条、体感和试玩集成。按 `TT-AVA-04` 逐帧核对举球、离手、顶点和落地。场地交付逐项合入同一试玩分支。 `d8b44fc` 产出签名版 1.0.17 (27)。举球、离手、顶点、落地和第一人称取球已在正式场景复拍，体感、回放和 Core03 规则回归通过。iPhone 仍离线。下一项精校手球接触、手臂入画边缘及实际力度档。 |
| 验收配合 | 按原小任务分工 | Marvis 同机位取图，Muse 核对四帧和时间常数，Qoder 做球与球架外观。三个交付分别提交，比赛和场地实现保持上面两个主责。 |

AGY 和 Codex 每完成一项就回填基准、提交号、实测证据和遗留问题。候选以 `codex/ios-curry-theater-preview` 为合并目标，AGY 使用独立场地分支交付，Codex 负责定向合入和打包。Web 参考基线保持冻结。

## 首发迁移并行任务

本批直接领取。各项有独立路径和交付单元，交付一项即复核合入，不必等下一轮派单。Web 基准 `71d3509`。场馆资产与各场效果由 AGY 负责，正式场景管理、球员、镜头、比赛和打包由 Codex 负责。独立分支提交后在本表更新提交、两张实战图或测试日志和实际署名。

| 任务 | 唯一执行人 | 优先级和交付 |
| --- | --- | --- |
| AGY-S3 · 圣诞雪地完整画面 | Antigravity | 已提交（待 Codex 合入正式注册）。完整复用 Web `71d3509` 雪松、红杉、暖窗木屋、红雪橇、礼物盒、积雪、暖路灯与冰雪球场（346 Mesh / 1,926 实例 / 224.8 万顶点 / 35 贴图），世界原点挂载于 `VenuePresetManager.cs`（隐藏旧地板）并接入 `AiBAFilmicGrade.ApplyVenuePreset("christmasEve")`；资产在 `Resources/AiBA/Venues/christmasEve/christmasEve_APlus.prefab`，弧顶/底角 1280×720 原图见 `artifacts/aplus-extract/christmasEve/renders/unity_cam{0_top_key,1_left_corner}.png`（Antigravity / Gemini 4 Neon） |
| AGY-S4 · 首发移动端画质预算 | Antigravity | 已提交（编辑器竖屏全量实测 + 真机采集脚本已就绪，iPhone 离线项已单列）。Unity 6000.3.29f1 / Apple M4 竖屏 `720×1280` 七场两机位实测见 `docs/migration/AGY-S4-MOBILE-BUDGET-REPORT.zh-CN.md` 与 `artifacts/agy-s4/mobile-budget-report.json`：`rainforest` 1.09ms / 247 DC / 203.5 MiB，`indoor` 8.29~9.07ms / 1,235 DC / 441.7 MiB，`theater90s` 7.76~8.60ms / 1,035 DC / 441.3 MiB，其余四场 0.97~1.63ms；切场异步卸载可回收 139~215 MiB 无永久泄漏。新增可复跑批处理 `VenueMobileBudgetBenchmark.cs` 与真机脚本 `VenueDeviceBudgetMonitor.cs`（Antigravity / Gemini 4 Neon） |
| AGY-S5 · NBA 与复古馆实战光影收口 | Antigravity | 已提交（待 Codex 集成）。清理 `indoor_APlus.prefab` (`mesh_814_passerBall`) 与 `theater90s_APlus.prefab` (`mesh_699_passerBall`) 静态演示球并在 `VenueAPlusImporter.cs` 固化剔除；复核地板 `topY = 0.0150m`、倒影 `AiBAPlanarFloorReflection`（`_ReflMultiplier 0.48 / 0.50`）、复古馆广告板 `z = -11.78 / x = ±10.40` 0 穿模及曝光（过曝 `0.00%`）。报告见 `docs/migration/AGY-S5-INDOOR-THEATER-AUDIT.zh-CN.md`，可复跑两机位原图见 `artifacts/agy-s5/{indoor,theater90s}_{shot_portrait,wide_broadcast,baseline_clearance}.png`（Antigravity / Gemini 4 Neon） |
| AGY-S6 · 森林与鲜花场实战轮廓 | Antigravity | 已提交（森林、鲜花各自独立提交）。`flowerCourt`（`5a396dd4`）：禁用 `mesh_493_passerBall`，三机位 0 遮挡、0.00% 过曝、0 破面（见 `docs/migration/AGY-S6-FLOWERCOURT-AUDIT.zh-CN.md`）。`rainforest`：上提悬垂枝叶 `+2.2m` 并将挡住转播机位的左翼栖木外移 `(-3.0, +1.4, 0)`、禁用 `mesh_244_passerBall`，三机位 0 实心枝叶遮挡、0.00% 过曝、0 破面（见 `docs/migration/AGY-S6-RAINFOREST-AUDIT.zh-CN.md`，实拍见 `artifacts/agy-s6/`）（Antigravity / Gemini 4 Neon） |
| AGY-S7 · 哈尔城堡动态和气氛 | Antigravity | 已提交（待 Codex 接入启停钩子）。新增独立组件 `WalkingCastleAtmosphereController.cs`，1:1 复刻 Web `walking-castle.js` 四足机脚步态（8 关节）、26 朵漂移云海、烟囱蒸汽脉动、6 处风幡/布料摆动、3 处铁链网穿网微颤（`TriggerNetSwish`）及甲板落脚微震（`EvaluateDeckMotionOffset`），并清理 `mesh_539_passerBall`。`PauseAtmosphere()` PASS、`StopAndReset()` 归位误差 `0.000mm`。接入文档见 `docs/migration/AGY-S7-WALKING-CASTLE-ATMOSPHERE.zh-CN.md`，36 帧动态录像见 `artifacts/agy-s7/walkingCastle_atmosphere_demo.mp4`（Antigravity / Gemini 4 Neon） |
| AGY-S8 · 月球与主题场公用篮架模型 | Antigravity | 已提交（待 Codex 命中/反弹规则验收）。以统一物理篮圈 `(0.000, 3.050, -8.000)` 核对全部 7 个场馆（`lunarCrater` / `indoor` / `theater90s` / `flowerCourt` / `rainforest` / `walkingCastle` / `christmasEve`），视觉 `rimRing` 圆心与物理坐标偏差全部为 **`0.0mm`**（`dx/dy/dz = 0.0`），链网/篮网节点 2~4 完整；同步禁用 `lunarCrater_APlus.prefab` 残留静态球 `mesh_347_passerBall`（全 7 场静态球清零）。报告见 `docs/migration/AGY-S8-HOOP-ALIGNMENT-AUDIT.zh-CN.md`，物理绿球侧视比对图见 `artifacts/agy-s8/*_hoop_side.png`（Antigravity / Gemini 4 Neon） |
| AGY-S9 · 森林大网格交付减重 | Antigravity | 已提交（待 Codex 集成）。在 `VenueAPlusImporter.OptimizeRainforestGiantMesh` 实现可复现的前景 100% 保留 + 中远景/背向分层稀疏 + 顶点压缩 + `ModelImporterMeshCompression.High`：`mesh_42.asset` 290 MiB → 16 MiB（-94.5%），`mesh_41.asset` 109 MiB → 18 MiB（-83.5%），`mesh_47.asset` 58 MiB → <5 MiB，`rainforest/Meshes/` 总计减重 >410 MiB（至 188 MiB）；1280×720 同机位前后对比 `artifacts/aplus-extract/rainforest/renders/unity_cam{0_top_key,4_wide_overview}.png` 树冠轮廓、近景叶片与丁达尔透光完整保留（Antigravity / Gemini 4 Neon） |
| MARVIS-09 · 首发六场图片对照 | Marvis | 取 29 与冻结 Web 弧顶、底角，共 12 对，保持同机位、FOV 和分辨率。优先报告场线、篮筐、球员可辨性和明显遮挡；只交证据。**已完成 2026-12-06（待 Codex 验收）**：结果 `artifacts/marvis/MARVIS-09/result.md`，量化 `metrics.json`，哈希 `sha256.json`，汇总 `camera_gate_summary.json`。六场（indoor / theater90s / flowerCourt / rainforest / walkingCastle / christmasEve）× 弧顶 `cam0_top_key`（FOV 50）/ 底角 `cam1_left_corner`（FOV 52）共 12 对，全部 1280×720，X 轴取负换算；机位六场一致（pos `[0,2.35,3.6]` / `[-7.2,2.2,-5.8]`，lookAt `[0,2.15,-8.36]` / `[0,2.2,-8.36]`）。可辨球员仅 flowerCourt、rainforest 的 Web 侧各 1 名，Unity 侧全部无：`mesh_494`/`mesh_245`（Character，44997 顶点）磁盘顶点实测塌缩在 `0.134×0.039×0.180` mm、`m_LocalAABB` 同为亚毫米，prefab 节点缩放 `(1,1,1)`，导入器无蒙皮分支；其余四场两侧均无场上角色对象。SSIM 0.3098（rainforest cam0，最低）～0.8414（theater90s cam0），MAE 16.21～43.61；walkingCastle cam1 亮度 +31.5%、MAE 43.61 对应「unity 上半背景纯色块、web 有实体景物」；theater90s 顶部舞台文字条 <10% 高；christmasEve cam0 篮筐被上缘裁切（两侧一致）；rainforest 两处场线判读冲突已标注不择一。未给通过/不通过结论，未跑 Unity、未改代码、未改场景或相机、未提交。 |
| MARVIS-10 · 一轮切场与回放流程 | Marvis | 六场按新菜单走完开局、出手、暂停、换场、重开和可回放。写版本、实机或编辑器、失败视频或截图。只交证据。 | **已完成 2026-12-06（待 Codex 验收）**：结果 `artifacts/marvis/MARVIS-10/result.md`。Unity `6000.3.29f1` 构建的 macOS 独立播放器（`platform=OSXPlayer`、`isEditor=false`、`CFBundle 1.0.9/0`，主程序 `build/Marvis10Probe.app/Contents/MacOS/aiBA Basketball`）加运行时探针 `-marvis10`，跑三轮共 18 场次：竖屏 `720×1280` 两轮（20:58:21–21:12:45、21:19:48–21:25:30）、横屏 `1280×720` 一轮（20:59:36–21:13:02），三轮 `aborted=false`、`flow_done.json` 均 `{"ok":true,"venues":6}`。第三轮竖屏六场 11/11 步骤全部达成：菜单序号 1/2/12/13/14/15 选场后 `activeKindAfterSwitch` 与请求一一对应无串场，开局 `runId` 1→2 / 3→4 / 5→6 / 7→8 / 9→10 / 11→12，出手蓄力→飞行→判定齐全，暂停 `isGameplayPaused=True` 且 1.6 s 后 tick 零推进（1487/1492/1505/1439/1506/1502 前后相等）、恢复后继续推进，重开 `runId` +1 且比分清零，33–37 s 进入结果页，回放入口显示并导出 120 帧、缓冲 1969–2167 帧。首轮竖屏 flowerCourt（`isResultVisible=false`、24 投 1 中 score 3）与横屏 theater90s（6 投 0 中）的「未出结果」在第三轮未复现。全部轮次 `replayCameraPipAvailable=false`，游戏内提示 `No camera in this clip. Keep Motion Camera open when shooting.`。证据：`run1/`、`run2/` 各 59/60 张 `NN_<step>_<venue>.jpg`（720×1280）、`player/` 59 张 1280×720、`run2/replay-frames/<venue>/` 720 帧与合成 `run2/replay-<venue>.mp4`（432×768、30 fps、4 s）、`probe_report.json`、`flow_done.json`、`player.log`、`run-standalone.log`、`unity-build*.log`，编辑器通道失败日志 `unity-run-a/b/c.log`。截图走 `Camera.Render`（IMGUI 菜单与 HUD 不进图），面板可见性由状态字段判定；未给通过/不通过结论，未改业务代码与场景资产，未提交，探针与构建脚本为未跟踪文件（`??`）。 |
| TT-AVA-05 · 第一人称裁切与手球参考 | Muse (tt) | 冻结 Web 抽取持球、举球、离手三帧，交相机偏移、视域和手臂边缘参考。Codex 核实 Web 的仅显示肘部以下规则，按原署名提交报告 `511a4c83`。报告在 `docs/migration/TT-AVA-05-FIRST-PERSON-REFERENCE.zh-CN.md`。 |
| TT-PLAY-01 · 三个主模式的手感口径 | Muse (tt) | 对齐投篮机、百分竞速、三分赛各自的甜区、输入起止和补球时点。只记录冻结 Web 和 29，标出实际差异。**状态：待代提交。**已交 `docs/migration/TT-PLAY-01-MODE-FEEL.zh-CN.md`（2026-12-06，三模式甜区/输入/补球对照，附文件:行号出处）；基准冻结网页 `71d3509`；Agent: Muse (tt) / Model: Muse Spark；待 Codex 核对后按单项代提交。 |
| QD-09 · 五球架外观 | QoderCN | 继续，优先交独立网格和槽位定位。 |
| QD-11 · 现有动作实验交回 | QoderCN | 现有姿势实验另交补丁、关键帧和署名，共享控制器正式实现归 Codex。 |
| QD-12 · 场馆包体清点 | QoderCN | 只读列出 29 每场资源体积和最大的 10 项，标明纹理或网格，给 AGY-S4 作为采样入口。**2026-12-06 已交付**（Agent: QoderCN / Model: Qoder）：报告 `docs/migration/QD-12-VENUE-ASSET-INVENTORY.zh-CN.md`。7 场合计 1,837.3 MiB（与 AGY-S4 磁盘列逐场一致），逐场 Top10 均标 Mesh/纹理/材质；95%+ 体积为 A+ 烘焙实例 Mesh（1,771.7 MiB），纹理仅 54.7 MiB；跨场字节级重复可省 51.1 MiB（最大 `indoor`/`theater90s` `mesh_4` 35.07 MiB）。只读清点，未改产品代码、未做构建包体或真机实测 |
| CDX · 正式场馆、主玩法和设备包 | Codex | `81efac4`（1.0.19 / 29）优先六场和月球全部走正式开局、出手计分与切回，Unity 竖屏已拍。素材 `8e9b5f0` 和 AGY 复古馆广告板 `8e6eba7` 分开提交，圣诞雪地续用现有玩法场景并修正世界坐标。全场真机画面对照与性能待复核。 iPhone 已从 25 更新到 29，应用清单已确认版本，应用已启动。安装与启动证据在 `artifacts/mode06-tmac-story/evidence/launch-venues/`。 |
| CDX-S1 · 库里第一人称 | Codex | 试玩分支 `84aaec33`（1.0.20 / 30）。沿用实战手部骨骼，将第一人称露出的肘部边缘收圆。Unity 竖屏复拍持球、取球、举球、离手及第三人称细节，QA-01、NAT-01、NAT-02 通过。Xcode 构建与签名校验通过。2026-12-06 已在 iPhone 17 Pro Max 安装并启动 30，应用清单核对版本 1.0.20 / build 30。证据在 `artifacts/mode06-tmac-story/evidence/curry-first-person/`。真机画面复核待后续试玩。 |
| CDX · 三分赛分支对齐 | Codex | 核对 TT-PLAY-01 的 25 球发现。当前 `g5-full-migration` 的已提交 `ClassicRackRush.cs`（HEAD `91b33c53`）仍设 25 球；试玩版 `81efac4` 已设 27 球，含第 10 / 16 投的两个深远球与随机花球架。两线规则差异属实，待将 27 球及完整动画、计分一并并入协作线并复测三分赛，避免只改总球数。 |

## 复古馆合入与下一轮协作 · 2026-12-06

| 任务 | 负责人 | 已合入与待办 |
| --- | --- | --- |
| 复古馆试玩接入 | Codex 集成，Antigravity 场地 | `fe149ac` 已合入试玩分支 `56b8160`。保留世界原点、旧地板和篮架隐藏逻辑。比赛相机使用新版木地板倒影、调色和烟尘；验证两种竖屏比赛机位。AGY-S1 剩余为 Web 同机位差异与 iPhone 性能。 |
| AGY-S2 | Antigravity | 复古馆已接入，下一批交独立的 NBA 与圣诞雪地。鲜花 `dd87953` 和森林 `04dea2d` 已收到，分别保留在场地开发分支，随后逐场合入和实战复验。 |
| QD-10 | QoderCN 球体素材，Codex 接入 | `792a8f2` 从 `f5b1e5b` 取球皮和网格，接入手持、飞行、架上和补球员的篮球，沿用试玩分支镜头、尺寸和库存。Qoder 继续 QD-09 球架外观。 |
| CDX-S1 | Codex | `7d2634d` · 1.0.18 (28)。两只手的举球接触、可见球离手连续性、第一人称持球、复古馆切出与返回、取球补球、体感、录像及 Core03 回归通过。手臂裁切边仍可见，iPhone 实测待设备上线。 |
| MARVIS-08 | Marvis | 将复拍对象更新到 `56b8160` 或更新的试玩候选。保持 Web `71d3509` 视点、FOV 和分辨率一致，复核局内地板、看台、烟雾、阴影差异。 |

## 库里复古馆实战收口

| 任务 | 唯一负责人 | 范围和状态 |
| --- | --- | --- |
| PREVIEW-PICKUP | Codex | `17d16dc` · 1.0.16 (26)。Unity 竖屏已核伸手、触球、抱回胸前及余球滚位，助理补球、暂停、连续投篮和重开通过。Xcode 已签名，配对 iPhone 当前离线，仍待安装。 |
| QD-10 处理 | QoderCN | 保留现有实验差异。比赛机位和正式接线归 Codex；如继续这项，只把沟槽／球皮的 `BasketballFactory.cs` 和 meta 独立提交并附球特写。Last Shot 维持后置。**2026-12-06 已收口**：剩余交付由 `188ac28f`（QD-13）完成，`BasketballFactory.cs` 深沟槽/皮革颗粒与 `Qd13BasketballScaleCapture.cs` 特写采集独立提交，证据 `artifacts/qd-13`；球体素材项至此清空，机位/接线仍归 Codex。 |
| MARVIS-08 | Marvis | 给库里复古馆量一次同机位差异。用最新试玩分支，对齐冻结 Web 的相机、FOV、分辨率，分别交篮架侧和看台方向原图。写清照明、空气和看台的差异；不修改场景或相机。 |
| TT-AVA-04 | Muse (tt) | 冻结 Web `71d3509` 写实库里四关键帧，已代提交 `997f9b6`。署名 Muse (tt) / Muse Spark。用于 CDX-S1 时序与姿态核对，数值为 Web 程序推导。 |
| QD-11 · 写实投篮姿态对齐（共享控制器） | QoderCN | 进行中，未提交。`AvatarShotMotionController` 按 TT-AVA-04 四关键帧重写 Charge/Release/Follow/Land：setPoint 肘降到眉高、前臂近垂直、膝 47°、去掉耸肩；release 左腿前踢、肩 44.6°/肘 18°、球脱手前腕不压；follow 按 Web `age` 在球离手后 0.13s 内压腕（掌心朝地、指尖朝筐）；land 触地吸收后回收。`TrainingGymShooterAnimator` 的 release 伸展改为从 0 起步。角度验收（`ShotPoseParityCapture` → `artifacts/qd-11`，含侧视/前 3/4 各 6 帧）：setPoint 臂 11.7°/肘 69.4°/膝 47.1/46.9/脊 7.5°，release 42.9°/60.7°/18.0°，与 TT-AVA-04 推导值一致；release_mid 双臂同持球、腕→球心恒为 0.222m；follow 腕稍 65.2°→0°、掌前倾 61.2°（指尖朝筐）；`AvatarMotionVerificationCheck` PASS 60 帧、足底穿透 0.00mm、无手臂交叉。持球点已从「指节上 0.19m」改到腕点沿手轴 0.222m（对齐 TT-AVA-04 腕→握点向量），修复 setpoint 球悬空。**共享文件冲突**：该控制器同时驱动 Codex 的 CDX-S1 LastShot（其 Release 从球离手后开始），姿态重写会进入 LastShot；持球点改动只作用于 `profile.heldBall`（训练场/RackRush），LastShot 用自有 `LastShot_Held_Ball` 且会隐藏 profile 球，不受握点影响。提交前与 Codex 对齐。**交接状态（2026-12-06 夜间）**：按本轮分工共享控制器已由 AGY 接管，`f311041b` NIGHT-02 在该文件合入 setPoint 眉高肘/47° 膝/去耸肩与鞋底水平约束 `FlattenFootSole`；QoderCN 停止编辑共享动作文件，证据保留 `artifacts/qd-11`（12 张侧视/前 3/4 帧）。 |

## 协作方提报汇总与 1.0.20 差距核对 · 2026-12-06

### 本轮提报汇总

| 协作者 | 已交资料 / 改动 | 核对结论与状态 |
| --- | --- | --- |
| Antigravity | AGY-S3 至 S9：圣诞场资产、七场移动端编辑器预算、室内/复古馆光影审计、森林/鲜花轮廓、城堡氛围、七场篮圈坐标、森林网格减重；成果及署名见本表与 AGY 报告 | 多项资产已提交在 G5 分支，但不是都已进入 1.0.20，也没有因此完成当前版本的真机外观验收。场馆比例和观众反应还没有专门报告 |
| Muse (tt) | TT-AVA-02/03/04/05、TT-PLAY-01；冻结网页动作坐标、持球接触、时序与三模式手感对照 | 是网页侧基准和静态推导，不等于 Unity 画面已逐帧通过。TT-AVA-04 明确 setPoint/release/apex/land 的球员 30 号标准，可作为 AGY-S10 验收基准 |
| QoderCN | QD-08 三分赛审计；QD-11 共享投篮控制器修改与 60 帧角度/足底检查；QD-03/04/06/07 旧候选报告；QD-09/13 已交付、QD-12 已交只读清点报告 | QD-11 改动尚未独立提交，控制器会影响训练场和 Last Shot。按本轮分工将唯一实现责任转交 AGY，Qoder先登记并交接当前 diff 后停止编辑该控制器 |
| Marvis | MARVIS-01 至 09、EXT-01 的正式入口和证据索引、机位/场地像素统计、球员网格检查 | 多数是现有编辑器截图/离线资产审查，不含 30 版真机观众反应验收。MARVIS-09 发现某些离线场馆捕获图没有可辨球员，不能单凭这批 A+ 捕获推断正式比赛没有球员；需要结合正式入口复查 |

### 1.0.20 当前已核实与待核实

| 用户反馈 | 最新核对 | 下一步负责人 |
| --- | --- | --- |
| Web 精调投篮动作与手部细节不同，动作僵硬、手部穿模 | TT-AVA-04 有 Web 数值基准；QD-11 有一版本地编辑器角度/足底检查；1.0.20 的改动集中在第一人称前臂收边，尚无 build 30 的正面/侧面真机逐帧对照和穿模验收 | AGY-S10 唯一实现负责人；Muse (tt) 提供标准，Marvis 收集 30 证据 |
| 球员、篮球、球场比例不一致 | MARVIS-09 报告了部分离线 A+ 捕获资产尺寸异常/缺少可辨球员，但测试入口不是正式比赛；AGY-S11 已建六场 world-unit 基准；MARVIS-11 补真实篮球对照：视觉球径 `0.320` 比 NBA `0.2384` 偏大 `34.22%`、篮圈内径 `0.530` 偏大 `15.92%`、球员参考身高 `1.84` 偏矮 `7.54%`，且只把球径改到 `0.2496` 而圈不动会让球/圈内径比由 `0.604` 降到 `0.471`、低于真实 `0.521`（`artifacts/marvis/MARVIS-11/result.md` §2） | AGY-S11 建场地/球员比例基准；Qoder QD-13 只负责比赛篮球外观和统一直径 |
| 球员材质与光影假 | AGY 场地报告覆盖曝光、雾、地板与环境照明，未形成 build 30 球员皮肤/球衣的 Web 同光照材质对照 | AGY-S10 同时评估球员受光与阴影，提交球员近景/比赛机位配对图 |
| 篮球外观假 | 试玩线有沟槽和皮革表面资源，尚需在统一尺寸下验证手持、飞行、架上三种状态的细节与反光 | Qoder QD-13 |
| 观众没有反应 | 已有观众实例/动画资产和场景审计，但当前没有 build 30 正式比赛的命中、打铁、暂停、切场反应录像或真机证据。MARVIS-11 资产侧已查明：六场里只有 indoor / theater90s 有观众人形对象并各绑 71 批次（与 AGY-S12 独立吻合），flowerCourt 仅 1 个观众阴影贴片，rainforest / walkingCastle / christmasEve 零观众人形对象，三场即使命中也没有看台反应可看 | Marvis MARVIS-11 取证；AGY-S12 唯一实现负责人 |

### 新增任务与边界

| 任务 | 唯一负责人 | 交付边界 |
| --- | --- | --- |
| AGY-S10 · star30 跳投与手部真实性 | Antigravity | 已提交（待 Codex 合入试玩分支并做真机复核）。已接收并评审 QD-11 改动（保留 `TT-AVA-04` 关节角与 `TrainingGymShooterAnimator` `relT` 从 0 起步）；修复 `Release` 14cm 起跳瞬移（`jumpY` 连续 `0→0.308m`）、替换 `AimHandWithPalm` 掌心法线托球（按 Web `tripo-avatar.js:76` `0.1248m` 视觉球径）+ 辅助左手侧扶 + `PoseFingers` 五指姿态；1:1 移植 Web `character-shading.js` `HERO_FRAG_BODY` 为 `AiBAHeroCharacter.shader` 并绑定 `star30_Albedo.mat` / `star30b_Mat.mat`。实测全 8 帧足底穿透 `0.00mm`，`setPoint` 右掌 `+5.7mm` / 左手 `+8.9mm` 零穿模。报告见 `docs/migration/AGY-S10-STAR30-SHOT-AND-SHADING.zh-CN.md`，正/侧/手球特写/竖屏比赛图见 `artifacts/agy-s10/`（Antigravity / Gemini 4 Neon） |
| AGY-S11 · 六场世界尺度一致性 | Antigravity | 已提交（同时为 QD-13 给出官方米制球径基准）。实测全部 6 首发场馆 + 月球场根节点均为 `scale (1,1,1)` / `pos (0,0,0)`、`topY = 0.0150m`、`rimRing = (0, 3.050, -8.000)`（`0.0mm` 偏差）、外径 `0.627m`；量化定位出比例偏差双重根因：① `star30.prefab` 原生身高仅 `1.487m`（vs Web `1.840m` 矮 `-353.3mm`，`star30b` 为 `1.880m`），② 当前球径沿用物理 `0.320m`（vs Web `tripo-avatar.js:76` 视觉球径 **`0.2496m`** 偏大 `+70.4mm`，正式交接给 QD-13 统一）；同步禁用 `MARVIS-09` 报出的亚毫米塌缩网格 `flowerCourt` `mesh_494` 与 `rainforest` `mesh_245`。对照表见 `docs/migration/AGY-S11-WORLD-SCALE-BASELINE.zh-CN.md`（Antigravity / Gemini 4 Neon） |
| AGY-S12 · 观众动态反应 | Antigravity | 已提交（待 Codex 集成与真机复核）。查明原因为挂载 A+ 场馆后旧程序化观众关闭而 A+ 预制体看台未绑反应控制器；新增零额外 DrawCall 组件 `VenueCrowdReactionController.cs` 并接入 `IndoorArenaAtmosphere.cs`，自动绑定 `theater90s` / `indoor` 各 **71 个看台批次**，支持命中分层人浪欢呼（峰值 `+237.8mm`）、打铁叹息下沉摇头（峰值 `-76.7mm`）、暂停冻结（漂移 `0.000mm`）与切场/重开归位（误差 `0.000mm`）。报告见 `docs/migration/AGY-S12-CROWD-REACTIONS.zh-CN.md`，48 帧动态录像见 `artifacts/agy-s12/crowd_reaction_demo.mp4`（Antigravity / Gemini 4 Neon） |
| QD-13 · 篮球尺寸与材质 | QoderCN | 只改篮球网格/材质工厂，等待 AGY-S11 给米制球径基准；改善皮革颗粒、沟槽深度与实际光照，验证手持/飞行/球架外观一致。不改场地或动作控制器。**2026-12-06 夜间冲刺已交付**（提交 `188ac28f`）：按 `AGY-S11` 基准统一 `BasketballFactory.VisualDiameter = 0.2496 m`（Web `tripo-avatar.js:76` `BALL_R .16 × BALL_VIS .78 × 2`），`UpgradeSceneBalls` 将场景 8 球（手持/飞行/5 球架/备用）归一到 0.2496 m，物理半径 0.32 不变；皮革颗粒 `_BumpScale` 0.75→0.95、Spalding 沟槽加深加宽（深度 0.55→0.68、`1.2/2.7→1.3/2.9`）并加深缝线底色；`BallRackStockVisual` 默认材质改取工厂共享材质，避免 Awake 早于升级时球架球回退到无纹理皮革。编辑器证据 `artifacts/qd-13/01_held_closeup.png`（768²）、`02_flight_closeup.png`、`03_rack_balls_row.png`（1280×720），日志实测 8 球世界中径均 0.2496 m（+0.0 mm）。未做真机 Play Mode 截图；money ball 仍为三色平铺材质。交付报告 `docs/migration/QD-09-QD-13-NIGHT-SPRINT-DELIVERY.zh-CN.md` |
| MARVIS-11 · build 30 观众/比例取证 | Marvis | 只记录真实 build 30 的观众反应和六场画面/资产尺度数据，附版本、机位与原始证据。不改产品代码、不把离线截图当作真机结果。**状态：部分交付 2026-12-06** — 资产/尺度与看台反应覆盖已交 `artifacts/marvis/MARVIS-11/result.md`（附 `metrics.json`、`sha256.json`、`audit_crowd_bind.py`、`audit_ball_runtime.py`）；build 30 真机看台反应仍阻塞于本通道无设备操作与录屏能力，未以离线截图替代（`artifacts/marvis/MARVIS-10/result.md` §7）。 |
| TT-AVA-06 · build 30 动作验收卡 | Muse (tt) | 只完善五阶段手掌/腕/球接触和动作顺畅度观察项，严格分开 Web 数值推导、Unity 编辑器画面和 iPhone 证据；不改共享控制器。**状态：待代提交。**已交 `docs/migration/TT-AVA-06-CURRY-ACCEPTANCE.zh-CN.md`（2026-12-06，五阶段掌心/压腕/指尖/穿插/转折验收卡，附编辑器复拍对照与 4 项差异 D-01～D-04）；基准冻结网页 `71d3509`；Agent: Muse (tt) / Model: Muse Spark；待 Codex 核对后按单项代提交。 |

验收口径：1.0.20 的第一人称收边只是一个局部修正。动作、球员尺度、篮球材质、场馆比例、球员受光和观众反应须各自提供新证据，未验证项不计为当前版本完成。

## 2026-12-06 夜间冲刺主控分工（AGY 主控 · Codex 休息）

真机 9 张实拍（build 30）复核结论：当前手机包仍未合入 `g5-full-migration` 多项场地/人物修复，且缺失多套 Web 动态反馈与玩法视觉系统（灰砖方块球架、平滑无纹球、右脚踝翘起、底部直条蓄力条、绿区不进、缺音效/灯光秀/LED 联动、缺天山天气/鲜花生长/蒲公英、缺五角星彩焰彩蛋）。今晚由 **Antigravity (AGY)** 接任主控，**Codex 休息不派单**，新增 **Grok bot** 为第二主力开发，**Muse (tt)** 为第三主力开发，文件级隔离并行推进：

| 任务 | 唯一负责人 | 优先级 | 独占文件与 1:1 交付范围 | 当前状态 |
| --- | --- | --- | --- | --- |
| NIGHT-01 · NBA/复古馆灯光秀、地板连中与 VIP 广告牌联动 | Antigravity（主控） | P0 | 已提交。新增 `ArenaShowFeedbackController.cs` 并接入 `IndoorArenaAtmosphere.cs`（零额外 DrawCall，命中/连中触发赛场灯光脉冲、地板金色连中光环、LED 与嘉宾包厢广告牌同步闪耀，含暂停冻结与切场复位）；同步在 `TrainingGymAudioHaptics.cs` 补齐运行时 `AudioListener` 兜底（一举解除全机静音） | 已提交 |
| NIGHT-02 · 库里脚踝平站、落地回摆缓冲与 1.84m 身高收口 | Antigravity（主控） | P0 | 已提交。`AvatarShotMotionController.cs` 新增地面相位鞋底水平约束 `FlattenFootSole`（根治真机 `shot_5` 右脚踝离地侧翻），补齐 Web `motion.js` 触地压腕保持 + 23° 双臂后摆缓冲；Unity 批处理 0 报错验证通过 | 已提交 |
| NIGHT-03 / NIGHT-04 · 甜区绿区精准对齐 + 球员身侧弧形蓄力条 + HUD 防重叠 | Antigravity（主控） | P0 | 已提交。查明绿区不进根因为 HUD 写死 `68%..80%`（宽度为物理必进核心 `|error| <= 0.5` 的 2 倍且未读动态 `ActiveIdealPower`）；暴露 `CurrentIdealPower`/`CurrentSweetZone`，新增 `PlayerArcPowerMeter.cs` 替换底部大直条为球员身侧弧形蓄力条，同步修复顶部 `Sound`/`Motion Camera` 按钮重叠；Unity 0 报错编译通过 | 已提交 |
| NIGHT-05 / NIGHT-06 · 五角星彩焰彩蛋 + 天山动态天气/鲜花生长/蒲公英 | Antigravity（主控） | P0 | 已提交。新增 `ShotStreakVfxController.cs`（连中≥3 触发五角星彩火焰爆发）接入 `IndoorArenaAtmosphere.cs`；天山唯一运行时真源已拍板切换为 Grok `GRK-01`（`TianshanWeatherController` + `TianshanBloomAndDandelionController`）并已删去重复类（解决 Marvis A7）；同步回修 Marvis A1（补 `IsGameplayPaused`）、A2（地板光环动态追踪 `CurrentShooterOrigin`）、A4（音频运行时诊断与强制解除残留静音） | 已提交 |
| NIGHT-07 · 终场胜利运镜、260 片彩带雨与 S/A/B/C 段位战报卡（F26/F27） | Antigravity（主控） | P0 | 已提交。新增 `VictoryCinematicController.cs`（4.4s 英雄环绕运镜 + 260 片多色彩带雨 + S/A/B/C 段位印章评估），接入 `IndoorArenaAtmosphere.cs` `LevelEnded` 事件与 `TrainingGymHudPlaceholder.cs` 结算标题；Unity 0 报错编译通过 | 已提交 |
| NIGHT-08 · 首次启动 `boot-shot` 进场动画与品牌加载遮罩（F01/F02/F03） | Antigravity（主控） | P0 | 已提交。新增 `BootShotIntroController.cs`（`PlayerPrefs` 首访/回访分流 → `aiBA · BASKETBALL` 品牌加载遮罩 → 场馆低机位升起 → 点击任意位置自动甜区空心入网 → 渐隐进主菜单，批处理自动跳过）；Unity 0 报错编译通过 | 已提交 |
| GRK-03 / GRK-04 · 其余 4 大动态演进场馆 + 飞行球彩焰拖尾（Wave 2） | Grok bot（第二主力） | P0 | 已派单（见 `docs/TASKS-FOR-GROK.md`）：`GRK-01` 已验收接线为天山唯一真源；Wave 2 新增 `ProgressiveVenuesEvolutionController.cs`（雨林萤火虫/圣诞飘雪/月球日食/海滩霓虹）与 `BallStreakTrailController.cs`（连中≥3 飞行球彩焰拖尾） | 待领 |
| TT-03 / TT-04 · Web 音频引擎 v3 补齐 + 三分大赛完整赛制与全量 i18n（Wave 2） | Muse (tt)（第三主力） | P0 | 已派单（见 `docs/TASKS-FOR-TT.md`）：新增 `AiBAVenueAudioEngineV3.cs`（分场地环境音、铁链网/软网音色、核心解说与暂停 Duck）与 `ThreePointTournamentBracket.cs`（半决赛/决赛/突然死亡 + 15 场馆完整中英 i18n） | TT-04 已写完待编译验收（ThreePointTournamentBracket.cs 31,740 字节 + AiBALocalization.cs 增补 33 键，md5 已验）；TT-03 代码已写完（AiBAVenueAudioEngineV3.cs 44,399 字节，AGY 修后，md5 已验），182 个音档已派 AGY（虎哥 23:27，清单见 TT-03-AUDIO-COPY-MANIFEST.md）；Day-2 ①收口测试已写（两份 Check 共 878 行，md5 已验），Day-2 ② TT-09 工具已落盘（Editor/AudioAssetSyncTool.cs 17,561 字节，精选 136 文件 14.07 MiB，md5 已验），均待 Codex/AGY 编译 + 跑 Run()/同步 + 提交 |
| TT-05 · 百分大战可见 AI 对手同场投篮演出（Day-2 ③ / Wave 3） | Muse (tt)（第三主力） | P0 | 新建 `PercentBattleOpponentRules.cs`（纯规则核，394 行）+ `PercentBattleOpponentVisualController.cs`（MonoBehaviour，633 行），对照 `src/modes/percent-battle/opponent.js` + `src/presentation/battle.js` 逐字 1:1；接线 `ClassicRackRush.cs`（`OpponentVisualDriven` 开关默认关）+ `RackRushSession.cs` 透传 | 已写完落盘，md5 已验（Rules 18,588 字节 + 控制器 28,916 字节，控制器由 tt 重发补落盘——子 agent 首次写盘未落位）；aiProb 公式已在 Web `replay.js:153` 独立核实，与 TT-04 待办对上；待 Codex/AGY 编译 + 挂场景 + 双人同场截图 + 提交 |
| TT-06 · 自由练习 3 球热身流程与「开始比赛 →」衔接面板（Day-2 ④ / Wave 3） | Muse (tt)（第三主力） | P0 | 新建 `PracticeWarmupRules.cs`（纯规则，70 行）+ `PracticeWarmupFlowController.cs`（MonoBehaviour，292 行），对照 `src/modes/practice.js` 逐字 1:1；接线 `ClassicRackRush.cs`（+2 行）+ `RackRushSession.cs`（+2 行）+ `AiBALocalization.cs`（+6 practice.* 键） | 已写完落盘，md5 已验（Rules 3,499 字节 + 控制器 11,479 字节）；Web 面板文案与结束判定已在 `practice.js` 独立核实；待 Codex/AGY 编译 + 挂场景 + 热身流程实拍图 + 提交 |
| TT-07 · 全景投篮停稳举手要球手势与队友传球演出（Day-2 ⑤ / Wave 3） | Muse (tt)（第三主力） | P1 | 新建 `PanoramicCallForBallRules.cs`（纯规则，259 行）+ `PanoramicCallForBallController.cs`（MonoBehaviour，617 行）+ `PanoramicCallForBallCheck.cs`（测试，296 行），对照 `src/modes/panoramic.js` + `vision.js` + `src/rendering/motion.js` 逐字 1:1；接线 `ClassicRackRush.cs`（+1,872 字节）+ `RackRushSession.cs`（+502 字节） | 已写完落盘，md5 已验（Rules 11,929 字节 + 控制器 23,881 字节 + 测试 18,810 字节）；Web 常量逐项核实；**缺口：12 点骨架布局未写明，SkeletonMap 为空，体感手势暂不可用，需 Codex 确认布局或接 VisionFrameSource**；待 Codex/AGY 编译 + 跑 Check + 填骨架布局 + 挂场景 + 实拍图 + 提交 |
| TT-11 · iOS Taptic Engine 细腻触觉反馈 1:1（Day-2 ⑥ / Wave 3） | Muse (tt)（第三主力） | P1 | 新建 `AiBAIosHapticsRules.cs`（纯规则，145 行）+ `AiBAIosHapticsEngine.cs`（MonoBehaviour，336 行）+ `AiBAIosHapticsCheck.cs`（测试，346 行，11 个 Verify），对照 `src/haptics.js` 逐字 1:1；复用 `IosHapticsBridge.cs`，接线 `TrainingGymAudioHaptics.cs`（接管门 :305） | 已写完落盘，md5 已验（Rules 6,973 字节 + 引擎 13,951 字节 + 测试 18,294 字节）；Web 模式表与冲量公式已核实；桥接缺 Medium 档、SwishSuccess 与 HeroCelebration 原生重合；真空心 vs 打铁入筐分不出来（需合约改动）；待 Codex/AGY 编译 + 跑 Check + 挂场景 + 真机震感验证 + 提交 |
| GRK-01 · 天山/鲜花场动态天气、鲜花生长与蒲公英 | Grok bot（第二主力） | P0 | 独占新文件 `TianshanWeatherController.cs` / `TianshanBloomAndDandelionController.cs` / `Grk01TianshanVerify.cs`；映射报告 `docs/migration/GRK-01-TIANSHAN-WEATHER-BLOOM.zh-CN.md`；静音批处理 3×720×1280：`artifacts/grk-01/01-clear-day.png`、`02-thunderstorm-wet.png`、`03-rainbow-golden-fullbloom.png`（本地 gitignore）。APIs 含 `OnThunderFlash`。与 AGY NIGHT-06 `TianshanDynamicWorldController` 文件不重叠。 | 已提交 `e9b8a7ca` |
| GRK-02 · 连中五角星彩焰特效彩蛋 | Grok bot（第二主力） | P0 | 新增 `ShotStreakVfxController.cs`（见 `docs/TASKS-FOR-GROK.md`）：1:1 复刻 `src/rendering/vfx.js` 连中五角星彩焰与球尾迹 | 待领 |
| TT-01 · 球员身侧弧形蓄力条与 HUD 重叠/缺字修复 | Muse (tt)（第三主力） | P0 | 新增 `PlayerArcPowerMeter.cs`，替换真机底部大直条为 Web 球员身侧弧形蓄力条；修复 `Sound`/`Motion Camera` 按钮重叠与中文缺字 `□` | 待领 |
| TT-02 · 绿区甜区不进根因修复与核心音效接入 | Muse (tt)（第三主力） | P0 | 对照 `src/shot-physics.js` 排查并修复 `TrainingGymRackRushDriver` / `IndoorShotLauncher` 绿区命中却不进的 Bug；新增 `AiBAVenueAudioEngine.cs` 接入刷网/打铁/弹地/观众/雷雨音效 | 待领 |
| QD-09 / QD-13 · 钢管五球架与 0.2496m 真实皮革篮球 | QoderCN | P0 | `CurryPreviewRackGeometry.cs`（彻底替换真机灰砖方块，给助理 `#10` 留净空防穿模）与 `BasketballFactory.cs`（按 `AGY-S11` 统一 `0.2496m` 直径 + 皮革颗粒/深沟槽法线） | 已交付（QoderCN / Qoder，`188ac28f` / `37fcd6e1`）。QD-09：场景运行期替换灰砖、Web `placeRacks` 挂载位、球架球归位、助手外侧脚趾净空 0.07 m；QD-13：8 球统一 0.2496 m + 更深皮革颗粒/沟槽。证据 `artifacts/qd-09/`、`artifacts/qd-13/`（本地 gitignore）；真机 Play Mode 画面待复拍；交付报告 `docs/migration/QD-09-QD-13-NIGHT-SPRINT-DELIVERY.zh-CN.md` |
| QD-14 · 正式玻璃壳开始界面（F04 主菜单 / F12 球员选择 / F16 难度页 / 场馆选择） | QoderCN | P0 | 新增 `AiBAFormalMenuController.cs`（独占）：品牌 Logo、Web 副标题与战绩条、特色卡 + 3 快捷入口 + 全景条、三档难度（`aiba_difficulty_v1`）、11 人 Wave-1 名单网格、七家旗舰球场中文名（`FlagshipSevenVenues`）；`TrainingGymRackRushDriver` 增 `Difficulty`/`SetDifficulty`；移除旧 `DrawStartMenuCard`/`DrawVenuePickerModal` | 已交付（QoderCN / Qoder，`a469c870`）。GUI PlayMode 720×1280 四页实拍 vs 冻结 Web `71d3509`，证据 `docs/migration/evidence/qd-14/compare_01..04_*.jpg`；同提交补 `WebParityHudRenderer` 缺失 `using AiBA.Bootstrap;` 解锁编译；交付报告 `docs/migration/QD-14-FORMAL-MENU-SHELL.zh-CN.md`；真机截图待补 |
| QD-15 · 球员实战投篮动作包（T-Mac / Kobe / 通用跳投） | QoderCN | P0 | `MotionPackLibrary.cs` 增 `Markers` 解析、`TryBindClipBones`、绑定相对 `ApplyBoundPose`；`MotionPackPlaybackDriver.cs` 增 `[DefaultExecutionOrder(1500)]` + `UpdateShotClip`（jean→`jean_tmac_shot`、nvidia23→`nvidia23_kb_shot`、star1/star3/star15→`textmotion0_shot` 仅驱干+腿），`star30` 保持程序化 `AvatarShotMotionController`；新增 `Qd15ShotClipCapture.cs` 证据驱动；`tools/capture-fz03.mjs` 增 `--characters` | 已交付（QoderCN / Qoder，`d7f0539f`）。对照 Web `71d3509` `src/lab/tripo-avatar.js:17-35`：四人 PlayMode release+0.03s 720×1280 竖屏 Front/SideClear 实拍，`capture_meta` 确认 jean/nvidia23/star1 `driving=True`、star30 `driving=False`；证据 `docs/migration/evidence/qd-15/compare_*.jpg`（含四人总览 `compare_four_players.jpg`）；`Core03ModesCheck` 47/50 绿；jean 因 Web `smoothBlend` 事件时刻过渡未完成存在形态时序差异；交付报告 `docs/migration/QD-15-PLAYER-SHOT-MOTION-PACKS.zh-CN.md`；真机截图待补 |
| QD-16 · 装备工坊（球鞋/护臂/护膝/紧身衣/头带 5 槽 28 件）实时穿戴 + 加成接入 | QoderCN | P0 | 新增 `AiBAGearEquipController.cs`（独占，939 行）：镜像 Web `src/gear.js` 28 件目录（Shoes 4 / Sleeve 7 / Knee 4 / Compression 4 / Band 9 含头饰），`aiba_gear_v1` 持久化、单一 active item 规则、`Mods()` 三种钳制；按 Mixamo 骨 `lossyScale` 逐轴换算的体素风实时穿戴网格（鞋/护臂/护膝/领口+臂袖/12 段头带）；`AiBAFormalMenuController` 新增 Gear 页与难度页 58/42 LOCKER+GEAR LAB 双 dock；`ClassicRackRush` 增 `SetGearModifiers`，准星→甜区乘子、投速→蓄力乘子、关键→clutch 窗口甜区加成（`ClutchWindowActive` = PercentBattle ≥85 分或最后 10 s），`feedDelay` 同步折算；`RackRushSession`/`TrainingGymRackRushDriver` 各 1 个透传；新增 `Qd16GearCapture.cs` 证据驱动 | 已交付（QoderCN / Qoder，`fc7a40c0`）。GUI PlayMode 720×1280 竖屏实拍 7 张（难度双 dock、装备页、全身正/侧、躯干/脚/头特写），日志 `visuals=35 mods speed=1.12 aim=1.00 clutch=0.00 activeSlot=Shoes` 与 `shoes-blaze` +12% 投速一致、非 active 装备只穿戴不加成；对照冻结 Web `71d3509` 五向并排 `docs/migration/evidence/qd-16/compare_{front,side,torso,feet,head}.jpg`；`Core03ModesCheck` 47/50 绿；边界：精力上限/耗能/恢复三类加成因 Unity 无精力引擎仅记录展示，紧身衣躯干层被球衣遮挡，头带与 `jean` 发型外沿交叠；交付报告 `docs/migration/QD-16-GEAR-LAB.zh-CN.md`；真机截图待补 |
| QD-17 · 更衣室 3D 转盘自建球员工坊（滑屏 360° / 号码 / 配色 / 护具 / 肤色实时换装并持久化） | QoderCN | P0 | 新增 `AiBALocker3DPreviewRig.cs`（独占，718 行）：Layer 30 独立舞台 + 专用相机与 640×760 RT，拖拽 360° 旋转、滚轮缩放、双击复位；镜像 Web `src/avatar-customizer.js` 目录（8 球衣 / 4 肤色 / 8 发型 / 4 发色 / 3 上衣 / 5 头部外观 / 4 投篮模板 / 8 球鞋配色），`aiba_custom_player_v1` 同键持久化、投速/窗口/弧线三档钳制与评分公式 1:1；`AiBAFormalMenuController` 更衣室新增「自建球员工坊」入口与 Custom 页；新增 `Qd17LockerCapture.cs` 证据驱动 | 已交付（QoderCN / Qoder，`ad737c12`）。PlayMode 720×1280 竖屏实拍 6 张（更衣室入口、工坊正/侧/背、变体、复位），日志 `rating=88 tex=640x760`、变体 `num=23 rating=90 profile speed=0.96 window=1.07 arc=1.01`、`prefs persisted under aiba_custom_player_v1`；对照冻结 Web `71d3509` 并排 `docs/migration/evidence/qd-17/compare_workshop_{front,variant}.jpg`；`Core03ModesCheck` 7/7 模式全绿（离线 47/50）；边界：自建球员暂未入实战名单、真机无捏合缩放；交付报告 `docs/migration/QD-17-LOCKER-3D-TURNTABLE.zh-CN.md`；真机截图待补 |
| QD-18 · 赛前选人与对手展示卡（百分大战 1 槽 / 三分大赛 3 槽随机补齐 + 抽签顺序） | QoderCN | P0 | 新增 `AiBAPregameCardController.cs`（独占，777 行）：镜像 Web `src/opponent-select.js` + `src/ui/pregame.js`，`aiba_opponents_v1` 同键持久化 `{contest,battle}`、1/3 槽位、去重与剔除上场球员、确认时随机补齐；难度页 OPPONENTS dock 与 22 人可滚动选人网格；百分大战 MATCHUP 双方卡 + 三分能力/投速（`speed×86`）/甜区（`window×82`）三条对比条 + 四枚规则 chip + 台词；三分大赛对位介绍 3 对手 + 你的卡、每人随机台词、随机抽签顺序、热身练习/直接开赛；`AiBAFormalMenuController` 接线 intro 并把热身练习映射为 FreePractice | 已交付（QoderCN / Qoder，`16c262e8`）。PlayMode 720×1280 竖屏实拍 5 张，日志 `battle intro rivals=1 first=j23` / `contest intro rivals=3 ids=k24,h13,durant` / `saved battle=j23 contest=k24,h13,durant prefs=True`；对照冻结 Web `71d3509` 并排 `docs/migration/evidence/qd-18/compare_{difficulty_battle,picker_battle,battle_intro,picker_contest,contest_intro}.jpg`；`Core03ModesCheck` 7/7 模式全绿（离线 47/50）；边界：卡面暂用号码铭牌占位未渲染实时 3D 球员、热身练习映射 FreePractice、真机截图待补；交付报告 `docs/migration/QD-18-PREGAME-MATCHUP.zh-CN.md` |
| QD-19 · 暂停菜单 1:1（模式标题 / 进度卡 / 视角与声音快捷开关 / 四动作） | QoderCN | P1 | 新增 `AiBAPausePanelController.cs`（独占，260 行）：复刻 Web `src/ui/pause.js` + `styles.css:245-251`，72% 遮罩 + `#1b1b24` 厚边框面板、`GAME PAUSED` 元信息、模式标题、金色进度卡、2 列视角/声音快捷开关、绿/灰/金/红四个三段渐变街机按钮；`TrainingGymHudPlaceholder` 用 `BuildPauseView` 提供 battle/lastshot/practice/panoramic/speed/classic 元信息与回调并移除旧 `DrawModalCard("PAUSED")` | 已交付（QoderCN / Qoder，`5ceb303c`）。PlayMode 720×1280 竖屏实拍 3 张（百分大战默认、静音+转播视角开关态、练习模式），日志 `pause battle visible paused=True` / `toggled muted=True cam=BroadcastCorner`；对照冻结 Web `71d3509` 并排 `docs/migration/evidence/qd-19/compare_pause_{battle,toggles,practice}.jpg`；`Core03ModesCheck` 7/7 模式全绿（离线 47/50）；HUD 以 HEAD 变体提交，仅含 QD-19 hunk，未裹入其他 Agent 未提交改动；边界：游戏设置按钮待 QD-25 接入、Web 图标未绘、真机截图待补；交付报告 `docs/migration/QD-19-PAUSE-PANEL.zh-CN.md` **体验退回（2026-12-07，Codex / GPT-6）**。QD-19-a 设置回调为空，归 CDX-07；QD-19-b 面板尺度与图标，主控归口暂停 UI。修后由 Marvis 复验，见[实录](IOS-PARITY-AUDIT-2026-12-07.zh-CN.md)。 **返修已合入（2026-12-07，Antigravity / Gemini 4 Neon，`cd15d610`，候选包 `1.0.25 (35)`）**：① `QD-19-a` 已接线暂停内设置子面板（`returnToPause:true`，时钟/比分保持冻结，可切视角/声音/语言并返回暂停）；② `QD-19-b` 面板在 `720×1280` Pillow 实测高度由 `934px` 压至 **`519px`**（Web `538px`），补齐 `▶/⚙/↻/⌂` 4 图标并修掉 Unity 6 IMGUI `CreateDynamicFontFromOSFont` 字库污染；③ 同候选附首条整局实拍 `artifacts/golden-path-v25/{01_main_menu,02_ingame_idle,03_ingame_pause,04_pause_settings,05_battle_pause}.png`。**体验判定：待复核（交 Marvis / Codex 独立复验签收）**。 |
| QD-20 · 模式说明弹窗与首局玩法引导 1:1（`src/ui/menu.js:57-102` + `src/ui/onboarding.js`） | QoderCN | P1 | 新增 `AiBAModeInfoAndOnboardUI.cs`（独占，525 行）：5 个模式 `i` 规则卡（金色高亮数值、绿/金/红主按钮与灰色返回并排、逐字镜像 Web 文案）挂在主菜单特色卡 / 三张快捷卡 / 全景条；首局 coach bubbles：按住蓄力（6s）、绿色甜区（0.7s 延迟）、百分大战点位（1.4s）、投篮机供球（1.4s），`aiba_onboard_v2` 同键持久化、场景绑定 + 6s 过期；`AiBAFormalMenuController` 说明卡独占绘制，`TrainingGymHudPlaceholder` 喂 `CanShoot/Charging/Attempts` 并叠绘气泡 | 已交付（QoderCN / Qoder，`fed54938`）。PlayMode 720×1280 竖屏实拍 6 张（菜单 i 徽标、百分大战/全景规则卡、练习首局蓄力气泡、真实出手后甜区气泡 0/1、百分大战点位气泡），日志 `canShoot=True` / `attempts=1` / `battle visible=True`；对照冻结 Web `71d3509` 并排 `docs/migration/evidence/qd-20/compare_*.jpg` 6 张；`Core03ModesCheck` 7/7 全绿（离线 47/50）；HUD 以 HEAD 变体提交，未裹入其他 Agent 未提交改动；边界：欢迎大卡与真实球场互动教学未移植、真机截图待补；交付报告 `docs/migration/QD-20-MODE-INFO-ONBOARD.zh-CN.md` |
| QD-21 · 在线与本地排行榜全量 UI 1:1（`src/leaderboard-ui.js`） | QoderCN | P1 | 新增 `AiBALeaderboardPanelController.cs`（独占，568 行）：封面右对齐 `GLOBAL 全球排行榜 ›` 榜单条 + 全屏榜单页（全球总榜/今日榜周期 Tab、投篮机闯关/百分竞速/百分大战/三分大赛/绝杀时刻五模式 Tab、8 行 `#/玩家/分数或用时/命中` 表、本人行 `#2b3a26/#9dff8d` 高亮、三分大赛 soon 占位、未命名球员回退、`m:ss.t` 用时）；`GLOBAL RANK` 同步状态读取 `PersistenceLeaderboardBridge` 本机档案、运行数与离线待同步（已排名/等待/离线队列）；`AiBAFormalMenuController` 接入榜单条与全屏页独占绘制 | 已交付（QoderCN / Qoder，`95bf2189`）。PlayMode 720×1280 竖屏实拍 6 张（首页榜单条、投篮机总榜/今日榜/百分大战/三分大赛/绝杀时刻），日志 `open rackrush=True`、`today=True`、`PASS leaderboard dock & hub capture`；对照冻结 Web `71d3509` 并排 `docs/migration/evidence/qd-21/compare_*.jpg` 5 张；`Core03ModesCheck` 7/7 全绿（离线 47/50）；边界：仅本机档案真实、对手行为固定展示数据（云端接口待平台服务）、Web 为堆叠卡片而本项按任务改为模式 Tab、绝杀时刻榜无 Web 对照、真机截图待补；交付报告 `docs/migration/QD-21-LEADERBOARD.zh-CN.md` |
| MARVIS-12 · 夜间合入版全项真机对照验收 | Marvis | P1 | 待上述 P0 项合入后，按 8 大用户痛点逐项出 Unity 竖屏与真机实拍对照报告（`artifacts/marvis/MARVIS-12/`） | **部分交付 2026-12-06**：NIGHT-01～06 六项已代码级核验，结果 `artifacts/marvis/MARVIS-12/result.md`，反馈 `docs/migration/MARVIS-12-FEEDBACK-TO-AGY.zh-CN.md`。待处理 7 项：①暂停判据漏 `IsGameplayPaused`，灯光秀/观众/彩焰冻结全失效（`8938b847` 未修）；②地板连中光环传常量坐标，不跟射手；③灯光秀仅室内两场；④`AudioListener` 兜底在 `Boot.unity` 已启用时必短路，静音根因未定位；⑤`FlattenFootSole` 仅覆盖非 Release/FollowThrough，`shot_5` 相位待真机确认；⑥弧条 `Clamp(SweetZone/100,0.03,0.14)` 与物理 `\|powerError\|<=1` 口径不一致，绿芯必进无物理依据；⑦NIGHT-06 与 GRK-01 两套天山天气职能重复，需定运行时口径。真机实拍仍阻塞（本通道无设备操作/录屏）；QD-09/13 未合入，比例与篮球外观两项标未触发。**第二轮复核（HEAD `19e1bc83`，结果 `artifacts/marvis/MARVIS-12/result-round2.md`）**：A1/A2/A3/A7 已修且经代码核对（A2 残余为通知与投点推进的发布顺序）；A4 部分（诊断+解冻已实现，仅 Awake 执行一次，iOS 会话根因未定位）；A5/A6 拍板仍未回应。新发现：①NIGHT-08 `BootShotIntroController` 全仓零引用，`.unity`/`.prefab` 无 GUID `d94c2411…`，属未接线死代码；②QD-13 仅视觉球 0.2496、碰撞球仍 0.320（视觉小 22.0%），圈内径未动致球/圈内径比降至 0.471（真实 0.521），Last Shot 建球仍写 0.32；③NIGHT-07 结算运镜在 LateUpdate 直写 `Camera.main`，与比赛 rig 同帧竞争。未改代码、未提交。**第三轮复核（HEAD `24c64734`／基线 `19e1bc83`，结果 `artifacts/marvis/MARVIS-12/result-round3.md`，反馈 §5）**：补查 NIGHT-07/08 与 Web 冻结版参数级对照，新增 5 项：①**D1（P0）失败局也播冠军庆祝** —— `IndoorArenaAtmosphere.cs:165` 传 `TriggerVictory(focus, true)` 卡死冠军口径，而 `ClassicRackRush.cs:717 FinishSingleStageRun(passed)` 不论 `passed`、`:729 FinishLevel()` 在 `final \|\| !passed` 前均发 `LevelEnded`，`HandleNotice` 未读结算结果 → 失败/被 CPU 先到 100/三分赛未夺冠均播 4.4 s 冠军运镜 + 260 片彩带，需把 `isChampionshipWin` 接 `Completed`（非冠军 `2.6f`/`120` 片分支已实现）；②**D2（P1）RANK 量纲错配** —— Web 五维 `metricScore` 配 6 档（92/84/74/64/52/38），Unity 原始 `totalScore` 配 4 档（40/24/12）且缺 pace/diff 来源，三分赛满分约 34 → **S 档恒缺**，100 分制 40 分即 S 偏松，需口径二选一；③**D3（P2）"1:1 port" 不实** —— Web `win-cinematic.js` 为 4 阶段（1.3/4.0/5.5/7.4 s）制胜球慢动作（黑边字幕、`w.rec` 回放、败方 `poseShock`、机位 `2.0-camPhase*0.5`+`perp*orbit(2.2±0.45)`），Unity 为环绕 sweep（`-0.36→0.38` rad、`5.8→7.6`、`1.65→3.25`），回放与败方反应整段缺失；④**D4（P2）A4 日志 `muted` 恒 False** —— `TrainingGymAudioHaptics.cs:51` 早于 `:52` 赋值 `IsMuted`，上移一行即修；⑤**D5（P2）NIGHT-08 接线后仍会卡死** —— `WaitingForTap`（`:102`）无超时。未改代码、未提交。**NIGHT-09 `67089c1f` 核验（`1.0.22 (32)`，反馈 §6）**：该提交在 `TrainingGymHudPlaceholder.Awake():84/:85` 自动挂载 `BootShotIntroController` + 新增 `MenuCoverVideoPlayer`，**第二轮「NIGHT-08 零引用」已解决**；但 **F05 不具备验收条件**：E1（P0）`StreamingAssets/` 目录不存在、`Assets` 下 `cover-*.mp4` 零命中 → `Directory.Exists` 直接 return，`HasActiveVideo` 恒 false，HUD `:382` 永不绘制且无 Warning；E2（P1）代码找 `cover-curry/kobe/mj/tmac/ai.mp4`，真实素材为 `assets/aiba-covers/cover-a03\|j23\|k24\|t01\|v15`（含 `-lite.mp4`、`.webp`），0/5 匹配；E3（P2）Web 引用在 `src/assets-manifest.js`（注释误写 `menu.js`），按球员绑定 `-lite.mp4`，现实现随机 1/5 且无 webp 兜底；E4（P2）自动挂载使无超时的 `WaitingForTap` 成为现网风险，首启 `Camera.main` 被 BootShot/相机 rig/比赛 rig 同帧争写。 |

## 已有交付补录

| 任务 | 实际 Agent / Model | 交付 | 当前状态 |
| --- | --- | --- | --- |
| QD-03 · 绝杀逐关卡 | QoderCN / Qoder | `e4d590b` · `codex/ios-g5-qoder-qd03` | 已拣入 `g5-full-migration`：`11f1bd47` |
| QD-04 · 缺陷总账 | QoderCN / Qoder | `be748fd` · `codex/ios-g5-qoder-qd04` | 已拣入 `g5-full-migration`：`9ca6a4a3` |
| QD-05 · 三分赛原型文案对照 | QoderCN / 待本人回填 | [任务收件箱](../TASKS-FOR-QODER.md) 的 QD-05 结果 | 已有本地交付，适用旧单轮候选 |
| QD-06 · QA-02 / REL-02 提审审计 | QoderCN / Qoder | `fe9f700` · `codex/ios-g5-qoder-qd06` | 已拣入 `g5-full-migration`：`2d7ba93a` |
| QD-07 · 绝杀差异审计 | QoderCN / Qoder | `67f05d6` · `codex/ios-g5-qoder-qd07` | 已拣入 `g5-full-migration`：`c24a3439` |
| MARVIS-09 · 首发六场图片对照 | Marvis（file-agent）/ Model 待按总表口径回填 | [收件箱完成区](../TASKS-FOR-MARVIS.md)，结果 `artifacts/marvis/MARVIS-09/result.md`（附 `metrics.json`、`sha256.json`、`camera_gate_summary.json`） | 已交 2026-12-06，12 对 1280×720 全备，只交证据未判通过；待 Codex 验收 |
| MARVIS-01 / 02 / 03 / 05、EXT-01 | Marvis / 待按任务回填 | [收件箱](../TASKS-FOR-MARVIS.md)，结果见 `artifacts/marvis/<任务 ID>/result.md` | 本地已交报告，逐项补署名与证据状态 |
| TT-AVA-01、TT-UNI06-01 / 02 / 03 | Muse (tt) / 待按任务回填 | [收件箱](../TASKS-FOR-TT.md) 的动作映射、拍摄参数和场地参数 | 本地已有交付，逐项补署名与证据状态 |

## 三分赛候选交接 · 2026-12-06

Unity 6000.3.29f1 在集成基线 `4adf9d1` 上复现 Finals98 球仍在飞、比分 85:86 的失败。候选 `fd42b8d` 改为先断言过终场哨时球仍在飞，再按实际模拟时长核对 88:86 结算。完整 Core03 通过，包括三分赛同分决胜的确定性用例。此次修复提交只包含回归检查和记录。

| 运行证据（`artifacts/g5-p0-core03/`） | 结果 |
| --- | --- |
| `baseline-4adf9d1.log` | 旧的 2.5 秒等待复现失败 |
| `candidate-core03.log` | 完整 Core03 通过，保留了盖帽、犯规优先级与每日挑战回归 |
| `candidate-traininggym-p0.log` | 三分赛 27 球、半决赛晋级、决赛 40:27 夺冠。百分竞速 100:0、百分大战 100:22。三个模式均回菜单并通过重开或重试检查 |
| `candidate-traininggym-classic.log` | 投篮机正式训练馆开局、出手、补球、暂停、结算及重试通过。日志另有 Unity 编辑器搜索索引异常，测试继续到 PASS 并以 0 退出 |
| `candidate-classic-rules.log` | 投篮机冻结网页 10 球轨迹与计分、六关及 Final Rush 规则通过 |

训练馆的决赛以 40:27 结束，同分界面和实体 iPhone 仍待验收。共享目录里删去封盖与切入的改动继续待归属核实。完整迁移继续按 [G5 现状审计](G5-REALITY-AUDIT-2026-12-05.zh-CN.md#进度口径改正) 的分模块标准记录。

## 库里复古馆试玩 · 2026-12-06

- 本地分支 `codex/ios-curry-theater-preview`，提交 `f468efc`，Codex / gpt-6.2-sol。复用 AGY 的复古馆 `7c85dd0` 与动作 `bd01367`，候选沿用原生前摄与固定黄绿区识别。
- iPhone 17 Pro Max 上核到 1.0.13 (23) 已安装，并在进程列表确认已启动。默认选择库里与复古馆，点 Start Rack Rush 开局。Motion Camera 切前摄；首次使用按系统提示开放权限。
- 静音 Unity 6000.3.29f1 通过正式训练馆出手、球从手边离手、出手衔接、暂停、补球、结算和重试。游戏内主机位与侧面截图已复核。人工真机体感、完整动作同帧对比及 Web 场地同机位比对仍待补。现有画面可见地板亮度和看台层次差异。
- 本机证据在 `artifacts/mode06-tmac-story/evidence/curry-theater/`。包含训练馆、Unity 导出、Xcode 签名与安装启动日志。Unity 导出期间重写的六条材质关键字另存为证据，原资产文件保留 AGY 版本。

## 复古馆画面修复 · 2026-12-06

- 对照 AGY 的 `artifacts/aplus-extract/theater90s/renders/compare_cam0_top_key.png`。对比图用世界坐标下的 A+ 环境、单独的灯光和调色相机。1.0.13 实战把 A+ 环境挂在主摄像机上，同时保留旧训练馆地板、篮架、看台与观众。
- `b64019d`（1.0.14 (24)，Codex / gpt-6.2-sol）把 A+ 固定在世界坐标，采用原对比图的灯光、雾和曝光，关闭重复绘制的旧场地部件。玩法对象保持原位。
- 同一实战主机位和侧视图复拍，见 `artifacts/mode06-tmac-story/evidence/curry-theater-render/final/`。正式训练馆出手、补球、暂停、结算、重试通过。iPhone 确认已安装并启动 1.0.14 (24)，同机位视觉和帧率对照待补。


## Codex Day-2 接单与当前交付 · 2026-12-07

| 任务 | 唯一负责人 | 已提交与验证 | 剩余门槛 |
| --- | --- | --- | --- |
| CDX-01 场馆运行时断链 | Codex / gpt-6.1-sol | `e00a7c78`：真实出手驱动月球进度、经典关卡时间驱动圣诞、城堡挂载26云/8关节、暂停与新局归零；EditMode EXIT=0，报告 [CDX-01](CDX-01-LIVE-VENUE-WIRING.zh-CN.md) | 连续PlayMode动画与33号包真机验收；场地视觉1:1仍未通过 |
| CDX-02 月球与三分赛 | Codex / gpt-6.1-sol | `c8eb33e2`：删除月球-6力度偏置/1.55倍飞行时间/死重力参数；Core03 7/7和Last Shot规则通过 | 三分淘汰赛正式接线、甜区边界专项仍待完成，不标整项完成 |
| CDX-03～08 | Codex | 未完成 | 按收件箱继续推进；AGY保留主控与33号包集成打包 |

本批没有安装设备包。整体严格1:1进度未重算，历史48/50不能作为当前画面或完整产品完成度。共享TT-04/TT-09文件的最小编译修复仍在工作区，请Muse/AGY保存提交。
