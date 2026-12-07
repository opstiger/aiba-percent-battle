# iOS 迁移审查实录 · 2026-12-07

复核人 Codex / GPT-6。冻结 Web 为 `71d3509`，正式入口为 `index.html`。iOS 源码抽查自 `g5-full-migration` 的 `0266885f` 及当时工作区；未提交的音频代码单列。审查使用已有原图、历史对照、当前源文件与 Git 对象。本次没有生成 iPhone 游戏录像，也没有重算全项目通过率。

## 哪些环节让差距留下来

| 发现 | 证据 | 对执行的影响 |
| --- | --- | --- |
| 工程通过信号带出了产品完成率 | `Core03ModesCheck.Run` 在断言结束后打印固定 “47/50 offline 1:1 complete!”；[QD-19 交付](QD-19-PAUSE-PANEL.zh-CN.md)把它收进结果，同一报告末尾已写明设置按钮点击无反应。 | 改为仅报告本次断言结果。主控只从具名体验签收统计进展，允许小改动先提交。 |
| 已拍图，但“有图”的任务仍能以 1:1 交付 | [暂停页并排图](evidence/qd-19/compare_pause_battle.jpg)能直接看见面板高度、字号、动作图标差异。[主菜单旧图](evidence/qd-14/compare_01_main_menu.jpg)中，左侧三卡同排，右侧每日绝杀另占一行；标注的视口条件也不同。当前主菜单已换用 `WebExactMainMenuDrawer`，旧图只证明当时状态。 | 评审必须点到目标、量关键区域、写出判定。已换实现的主菜单应重采当前候选。 |
| 场景/角色特写无法回答实战时序 | [star30 侧面](evidence/qd-15/compare_side_star30.jpg)两侧朝向相反，手腕轮廓、腿部屈伸与受光显著不同，单帧无法区分相位、机位和骨骼驱动。[动作包交付](QD-15-PLAYER-SHOT-MOTION-PACKS.zh-CN.md)另记 jean 离手时混合进度不同。[CDX-01](CDX-01-LIVE-VENUE-WIRING.zh-CN.md)明确记录修了场馆实战接线，但图来自 EditMode 相机，缺连续变化与 HUD。 | 球员按各自离手事件对时；场地按真实得分、时间或天气事件对时。诊断机位与正式比赛都保留。 |
| 实现、测试和正式调用可独立存在 | 工作区有 `AiBAVenueAudioEngineV3` 及专项检查。抽查时，去除 Editor、Tests 和类自身后未找到生产 C# 的类型引用，场景、Prefab、资产也未找到其脚本 GUID。现存运行时另有 `TrainingGymAudioHaptics`。 | TT-03 先确认哪个对象订阅比赛事件，再对出手、刷网、打铁、切场、暂停做时间轴。此处仅判 V3 接线证据缺失；本次未试听。 |
| 复核依据也会错，且报告可能滞后 | MARVIS-15 报告称 Web 无月球场。执行 `git show 71d3509:src/config.js` 可直接查到 `SCENE_PRESETS.lunarCrater`。总表页首与随后历史交接又同时给出 32、31 两个“当前”包号。 | 配置里有、菜单里可选、比赛中可达分别核对。出现相反结论要保留原报告，用冻结文件、玩家路径和候选包裁决，复核人可以被复核。 |

已有场地十维规范、配对工具、质检岗位及 F01–F32 索引都可继续用。以往的 3/32 也是指定旧提交的模块审计；其中 F32 的标题只描述前摄姿态投篮，无法代表折叠窗、丢失恢复或录像隐私全部通过。首条完整体验用同一包验，子项挂在原 F 项下；无需另起一套完成率。

## 本轮已执行的退回 · QD-19 暂停菜单

实现交付 `5ceb303c`，原作者 QoderCN / Qoder；本轮独立审查 Codex / GPT-6。Web 为 `71d3509:src/ui/pause.js` 的 `renderPauseMenu` 和 `openPausedSettings`。当前 iOS 入口为 `TrainingGymHudPlaceholder.BuildPauseView` → `AiBAPausePanelController.Draw`。历史图为 Editor 与 Web 两张 720×1280 PNG。判定为**退回**，覆盖下列两项；新候选的设备表现待验。

| 差距 ID | Web 期望 / iOS 实际 | 修复位置与复验动作 |
| --- | --- | --- |
| QD-19-a · 设置入口 | Web 点击后打开设置，带 `returnToPause:true`。当前 iOS 组装 View 的最后一个参数为 `null`，按钮只在回调非空时执行。旧采集程序调用 `RequestPause` 拍到了页面，没有点击设置。 | 归入现有 CDX-07 / QD-25 设置面板与暂停入口衔接。复验人从百分大战正常暂停 → 设置 → 返回暂停 → 继续，记录时钟、比分与触控恢复，再测重开和返回首页。 |
| QD-19-b · 面板尺度与图标 | 在两张原 PNG 的 x=180 列读取面板底色 RGB(27,27,36) 的首末 y。Web 为 371–908，跨度 538 px；Unity 为 173–1106，跨度 934 px。历史图中 Unity 多占 396 px 高度，按钮缺 Web 的四个动作图标。该读数描述这对原图；两端逻辑视口、DPR 与安全区仍须重采。 | 主控归口暂停 UI。先核对 `styles.css` 的容器与移动断点、`Draw` 的 scale/boxW/行高，再对齐字号、留白、渐变与图标。复验同存档、同对手、同有效视口的默认为零比分和长名/非零比分两组，记录面板及按钮框和可点击区域。 |

复跑测量使用 Pillow，原始文件随 QD-19 保存在本地 artifacts；仓库内[并排图](evidence/qd-19/compare_pause_battle.jpg)可供其他工作区视觉复查。

```python
from PIL import Image

for name in ("artifacts/qd-19-web/web_01_pause_battle.png",
             "artifacts/qd-19/01_pause_battle.png"):
    with Image.open(name) as source:
        image = source.convert("RGB")
        rows = [y for y in range(image.height) if image.getpixel((180, y)) == (27, 27, 36)]
        print(name, image.size, min(rows), max(rows), max(rows) - min(rows) + 1)
```

## 主控的第一轮复验队列

沿用已有任务和角色，QoderCN 仍暂停派单。下表给出可执行的检查顺序；待复核项需由质检打开实际候选后签收。

| 顺序与原任务 | 下次实际操作和交付物 | 验收归口 |
| --- | --- | --- |
| 1 · F04/F12/F24/F25/F27，首条整局 | 从同一候选冷启动，选库里、复古剧院、经典投篮机；录到热身结束、首球入网、暂停、结算、重试。按状态截两端帧；检查首访/回访、HUD 显隐、比分卡逐项与当局事件相符。QD-19-a 的百分大战另跑其原始复现。 | AGY 固定候选，原模块负责人修，Marvis 逐段复核。 |
| 2 · AGY-S10 / QD-15 / F29，投篮；AGY-S1 / F30，场地 | 取上述同一局的接球到下一球，复拍同侧同相的近景，先判手球/脚底，再判过渡。在弧顶及侧翼记录同档主光方向、人物受光、地板反射、前后景雾和后期。再用一名专属动作球员、一座动态天气场验证共享修复范围。 | AGY 与对应模块负责人提供证据，Marvis 独立审片；每人、每场按覆盖范围记结果。 |
| 3 · CDX-07 / F32，TT-03 / F07–F11 | 体感在 iPhone 上操作折叠、出手、丢失、重获及回放；音频在专门试听轮留下命中/打铁、暂停、换场音轨与事件。分别写“实际触发”和“玩家看到/听到”的结果。 | Codex / Muse 按原任务交，主控协调设备，质检具名复核。 |

每次交回只更新[总表](IOS-G5-TASKS-AND-COMMITS.zh-CN.md)原行的工程状态、体验判定、证据及下一责任人。执行细则与交付模板见[独立验收规范](IOS-PARITY-REVIEW.zh-CN.md)。

## 午后复查 · 工程进展与玩家体验

审查范围为冻结 Web `71d3509`、本地集成源码 `2c75e84e`、35 号模拟器 batch03、B2/B3 的 Editor 证据。13:29 的 iPhone 体验尚未绑定包号。36 是已构建验签的候选，B3 的提交又晚于 36 的版本提交。下表用当前源码解释复验重点；某台设备当时运行哪条分支仍须靠该包复现。

**有证据的改善。** B2 用实际蓄力、出手和得分推动月球和天山进度；B3 在百分大战捕获倒计时与比分跨 90 的演出。Marvis 在 35 号模拟器从触控入口进入选场、进局，并如实留下难度选择及暂停点按失败。工程状态、页面可达和体验签收已开始分列。总控表截至本轮仍记严格父项 0/32，34/39 是工程统计。参见 [B2 实战触发](GRK-PACK-B2-SCORE-DRIVEN-CLOSED-LOOP.zh-CN.md)、[B3 交接与残差](GRK-PACK-B3-FLAGSHIP-POLISH.zh-CN.md)、[batch03](MARVIS-QA-BATCH03-EXPERIENCE-SIGNOFF.zh-CN.md)。

| 复验对象 | 现在能确认的偏差或覆盖缺口 | 能裁决原因的最短检查 |
| --- | --- | --- |
| 首屏视频、渐黑与下方菜单 | Web 的 `src/ui/menu.js` 用封面图托底，再叠视频、响应式 CSS 遮罩和卡片；iOS 的 `MenuCoverVideoPlayer` 在 batchmode 跳过加载，菜单用独立生成的 scrim。按钮图形对齐不能证明视频首帧、裁切、层序或降级一致。 | 同片源、同手机视口分别录准备中、首帧、播放中与失败回退，观察下方是否露场。 |
| 23 号基础姿态、双手和球 | 三套 shot JSON 本身缺手指轨。当前 Unity 有手掌程序修正、末端卷曲与后置脚底锁定；`PositionHeldBall` 根据腕指、掌心法线和球半径定位。姿态“看得到”不能推出双掌贴球或两种球对象离手时连续。 | 单独验 23 号待机正侧面；随后在举球、离手前一帧、飞行首帧记录腕、球心和两脚，查最后写入的动画层与球对象。沿用[逐帧参考](TT-AVA-05-FIRST-PERSON-REFERENCE.zh-CN.md)的取证方法，逐人取 Web 原值。 |
| 第一人称 | 成文参考已要求双手。当前 `TrainingGymCameraRig.SetCameraPreset` 路径进入第一人称时把射手锚点下各 Renderer 设为不可见（见 `SetShooterRenderersVisible`）。这是具体代码线索；另有手臂表现层是否生效要在实战核。 | 同一次持球切入第一人称，记录活跃角色、手臂可见层和相机裁切，复核持球、离手、跟随三帧。 |
| 月球遮挡与球路 | B2 签到的是比赛进度触发；B3 的月球 wide 和 detail PNG 逐字节相同，实际只有一个视角。正式画面可见大面积亮地面，已有 Pack B 报告也列过近景发白。此证据不足以区分镜头遮挡、模型叠画和飞行物理。 | 锁同投篮输入，用比赛、第一人称与侧翼拍完整球路；同步球世界坐标与遮挡物名称，分别修摄像机和球路。 |
| 完美出手星火 | 冻结 `src/gameplay/shots.js` 在 perfect 飞行阶段按球的位置调用 `emitFire`，`comet-trail.js` 控制飘带、星星和热手增强。Unity 的连中球尾迹有三连门槛，篮圈命中爆点又是另一个事件。 | 各测首投完美、普通命中、三连后完美；对时离手至入网，分别标出球尾和篮圈。 |
| 投篮机百分竞速与开场 | Web 的投篮机二级选择明列 `classic/speed100`，两者在 `src/modes/rack-rush.js` 经 `startPreGameShow` 入局。Unity 首页主按钮直接传 `RackRushClassic`，旁边“先到 100”卡传 `PercentBattle`。Unity 的对手控制器本身有 PercentBattle 门控。B3 的倒计时钩子只覆盖 PercentBattle。 | 从首页分别手点百分竞速和百分大战，记录卡片、选定枚举、实际 session、热身结束与首个可投时刻。核对竞速无对手。 |
| 新手蓄力提示 | Web 首次蓄力提示和底部常驻提示有两套寿命，冻结版底部阈值为 12。Unity 新手组件记录 `hintDone`，HUD 仍按持球状态直接构造底部文案。 | 分开检查冒泡和底部文案。产品若采用成功 1–2 次后隐藏，以新的目标验收并测跨局记忆。 |

**为什么建模会越做越细、仍不像原版。** Web 的 `src/rendering/christmas-westie.js` 实际加载仓库里的 `assets/christmas/coy-westie.glb`。iOS 在 B3 继续给程序化替身加毛簇；同一份报告也写明另加城堡齿轮徽章。两项分别是已知替代和设计增补。现有 `artifacts/grk-pack-b3/01-ChristmasEve-westie-needles-detail.png` 主画面是大块绿白几何，无法辨认狗的全身轮廓，虽然采集日志里 `westie=True`。后续按对象核销：写出 Web 源资产或生成函数、iOS 实际使用项与替代理由；用同视角轮廓、材质近景及正常比赛距离验收。替身、美术增强与源资产复现分别计数。

**下一次最值得拿给产品看的证据。** 保留已有的“库里 × 复古馆”整局验收。额外用“23 号 × 月球 × 投篮机百分竞速”做有针对性的回归，从实际首页点击到结算重开，先看入口、热身、能否看见双手和球从哪里飞出，再继续场地细节精修。两条路径各自记录 Web 及设备包号与完整时间线。
