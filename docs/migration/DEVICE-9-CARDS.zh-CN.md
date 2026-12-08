# 实机九项 · 复刻单元任务卡（2026-12-07）

来源：`DEVICE-TEST-ISSUES-2026-12-07.zh-CN.md`（13:29 虎哥 iPhone 17 Pro Max 实测）
规则：`MIGRATION-GOLDEN-STANDARD.zh-CN.md`（本卡全部字段按该文 §5 / 附录 B）
状态：10 张卡全部 **已分工（G1 待交六件真源，未交齐不许改代码）**。**13:29 实测包号已由 Tiger 确认：`1.0.26 (36)`（`a61de62e`，12:59 AGY 安装实机包）。**

> 版本前提：13:29 实测包已确认为 `1.0.26 (36)`（`a61de62e`），以下 10 张卡均确认为 `1.0.26 (36)` 现存缺陷，按当前主线 HEAD 核对六件真源后方得改码。

---

## U-MENU-01 首页封面视频与下方遮罩（对应第 1 条，P0）

**玩家用例**：冷启动进入首页，看到的是封面视频铺满全屏、下方渐黑把菜单托住，画面里不出现球场。

**Web 真源**
- `src/ui/menu.js:17` `coverHero` 带 `background-image:url(封面静帧)` —— **静帧托底**，视频只是叠在上面
- `styles.css:213-224` 视频 `object-fit:cover; object-position:center`，就绪后 `.ready{opacity:1}`（0.35s 淡入）
- `styles.css:222-223` 手机端 `coverHero:after` 底部渐变 `rgba(3,5,9,.79)`，46% 处降到 0.22
- `styles.css:518` 手机端 `object-position:62% center`

**iOS 现状**
- `MenuCoverVideoPlayer.cs:65` 片源 960×540 直接进 720×1280 RenderTexture，未设 `aspectRatio`
- `TrainingGymHudPlaceholder.cs:389-391` 以 `GUI.color.a=0.72` 叠绘，`ScaleMode.ScaleAndCrop`
- 全工程无静态封面图引用（`grep cover-webp / CoverImage` 为空）→ **视频没就绪时没有任何托底，直接露出实景 3D 球场**
- 遮罩 `WebExactMainMenuDrawer.cs:369-386` 由公式生成，但绘制在视频**之前**（:52），被 0.72 的视频盖掉一部分

**候选成因（需一次 A/B 定死，不许先改）**：① 无静帧托底 + 视频 Prepare 期间 HasActiveVideo=false；② 0.72 透明度让实景透出；③ 遮罩与视频绘制顺序倒置。

**验收动作**：冷启动进首页，在 1s / 6s / 15s 各截一张；再人为延迟视频加载截一张。
**阈值**：下方 20% 区域平均亮度 ≤ Web 同位置 +8/255；截图 header 以下 60% 区域与同场馆实景图相关度 < 0.3；视频未就绪帧也不得出现球场。
**实现人 / 复核人**：AGY / Marvis（G2 自动门禁绿灯：`UMenu01UMode01ParityCheck.Run` PASS，待 G3/G4 实机与模拟器验收）

---

## U-POSE-01 站姿与投篮主体骨架（对应第 2 条前半，P0）

**玩家用例**：23 号站在弧顶不动，正面与侧面看，肩、肘、髋、膝、踝的角度与原版一致。

**Web 真源**：`src/lab/tripo-avatar.js:300,818,851` 缓存全骨 `restModelRot`；`src/shot-motion.js` 程序动作分段；TT-AVA-04 已给出三关键帧关节世界坐标（本仓 `docs/migration/TT-AVA-04-*`）。

**iOS 现状**
- `MotionPackPlaybackDriver.cs:15` `[DefaultExecutionOrder(1500)]` + `LateUpdate` 覆写骨骼——**全工程唯一声明执行顺序的脚本**
- `AvatarShotMotionController.cs:42` 无执行顺序声明
- 脚掌靠 `EnforceGroundedBindSoles` 事后补（F3 旧方案残留）
- 决口：谁最后写骨骼没有任何登记（本轮新增 §9.2 执行顺序表即因此）

**开工前必须先交**：骨骼写入者矩阵（见文末附录），否则不许动代码。
**验收动作**：23 号正 / 侧 / 背三视角 + 举球 + 离手，与 Web 同站位截图。
**阈值**：上臂/前臂仰角差 ≤2°，肩肘髋膝踝世界坐标差 ≤2cm，缝匠肌朝向不作为判据。
**实现人 / 复核人**：AGY 接力 Codex / Marvis（G2 自动门禁绿灯：`UPoseShotFpParityCheck.Run` PASS，待 G3/G4 实机验收）

---

## U-POSE-02 手指、手腕与鞋底末端（对应第 2 条后半，P0）

**玩家用例**：持球时五指贴球不穿模，出手压腕自然，落地鞋底平贴地板。

**Web 真源**：`src/motion.js:159-165`（`SHOT_WRIST_SNAP_DELAY=.092`、`SHOT_WRIST_SNAP_SECONDS=.13`）；`src/characters.js:588-594` `ballGrip` 局部 `(0.012341, −0.108954, −0.193745)`，腕→球心 0.2226m。

**iOS 现状**
- `AvatarShotMotionController.cs:520-544` 手指弯曲为固定值，注释明写 `gripCurl=-14f` 是为抵消 star30 预卷 bind pose —— **单人调参套全队**（红线 R6）
- 脚掌：见 U-POSE-01

**验收动作**：持球静止 12 帧连拍 + 压腕 8 帧连拍，正侧各一组。
**阈值**：球心到腕骨 0.2226m ±5mm / 连续 12 帧；指腹与球面间隙 0–5mm 无穿入；鞋底法线与水平 ≤2°，离地 ≤3mm。
**实现人 / 复核人**：AGY 接力 Codex / Marvis（G2 自动门禁绿灯：已清除非 star30 `-14f` 单人调参 R6 + 23 号腕距校准 `[0.13,0.21]m` + 鞋底法线 ≤2°，待 G3/G4 实机验收）

---

## U-SHOT-01 持球锚点与出手释放（对应第 6 条，P0）

**玩家用例**：按住蓄力时球贴在手上，松手那一刻球从手里飞出，能看清球离手的第一帧。

**Web 真源**：`src/shot-motion.js:422-433` `attachBall`（球全程硬挂 `ballGrip`）；`src/tripo-avatar.js:1332` 脱手；`shots.js:687` 松手 ≠ 离手（相差 0.092s）。

**iOS 现状（三个球对象，各自为政）**
- `AvatarShotMotionController.cs:600` 用掌心 + 球半径算 `heldBall.position`，写在 `Update` 里
- `MotionPackPlaybackDriver` 在 `LateUpdate / order 1500` 之后才覆写手臂骨骼 → **球停在上一步的“旧手”位置**
- 另有 `RackRushScenePresenter.cs:163,177` 与 `TrainingGymRackRushDriver.cs:348,394` 各持一份 `heldBallVisual`

**修法约束**：不得再增加第四个写入者；球挂点必须在骨骼最终写入之后计算（`LateUpdate` 且 order > 1500，或把动捕写骨降到 `Update`）。此改动须登记执行顺序表。
**验收动作**：接球→举球→离手连续 30 帧逐帧拍。
**阈值**：球心-腕骨距离全程 0.2226m ±5mm；离手后首帧位移 ≤ 该球速 × 1.2 帧。
**实现人 / 复核人**：AGY 接力 Codex / Marvis（G2 自动门禁绿灯：统一单一 `sceneHeldBall` 实例 ID + Order `1400→1500→1600` clip 后重算手球，待 G3/G4 实机验收）

---

## U-FP-01 第一人称双前臂与手球（对应第 4 条，P0）

**玩家用例**：切到第一人称，画面下方出现两条前臂和两只手，双手持球，出手能看见球从手里飞出去。

**Web 真源**：`src/shot-motion.js:215-262` `buildFpRig / syncFpRigFromPlayer`（**镜像第三人称双臂，只保留肘部以下**）；`:159-166` `FP_HIDDEN_PARTS=["shoulderBlend","upperArm"]`；`:220-223` 经典手模 V2 下隐藏。NDC 参考表已在 `TT-AVA-05-FIRST-PERSON-REFERENCE.zh-CN.md` §3（setPoint 投篮腕 52% 高 / 36% 左等）。

**iOS 现状**：`TrainingGymCameraRig.cs:87,96` `SetShooterRenderersVisible(!IsFirstPerson)` —— **把整个人藏掉，没有任何前臂 rig**。本仓无 `buildFpRig` 对应物（`grep FpRig/Forearm` 为空）。
**需求不缺失**：TT-AVA-05 已写明规则；缺的是实现与任务卡。

**验收动作**：第一人称持球 / 举球 / 离手三帧，与 TT-AVA-05 §3 表逐项比对。
**阈值**：投篮腕 NDC 位置差 ≤3% 画面宽高；双前臂可见面积 >0（不许只露手）；球角直径 10.7–12.5°。
**实现人 / 复核人**：AGY 接力 Codex / Marvis（G2 自动门禁绿灯：`FirstPersonArmsRigController` 双前臂 Order `1650` 已接线且同步装备肤色，待 G3/G4 实机验收）

---

## U-MODE-01 投篮机入口与子模式（对应第 7 条，P0）

**玩家用例**：点首页金色「开始闯关」→ 选难度 → 看到「闯关挑战 / 百分竞速」两个子模式 → 选百分竞速 → 开打，场上没有对手。

**Web 真源**：`src/ui/menu.js:58-66`（`showModeInfo('rackrush')` 写明"先选难度，再选子模式"）；`src/modes/rack-rush.js:259-276` `rushModeCard` + `startRackRushFromPicker('classic'|'speed100')`；`:87` 目标 100、`:609` 普通 3 / 彩球 4 分、`:369-371` 先到 100 停表。

**iOS 现状**
- `WebExactMainMenuDrawer.cs:184` 主按钮直接 `onEnterMode(GameModeKind.RackRushClassic)` —— 无子模式页
- `GameModeKind.RackRushSpeed100` 在规则层已实现（`ClassicRackRush.cs:86,200,418,609`），**但没有入口**
- 旁边写「先到 100」的卡片传的是 `PercentBattle`（:193）→ 于是"100 分"只剩百分大战，出现对手
- 另：菜单多了 Web 没有的「自由练习」块（:204-206），见待定决策 D-02

**验收动作**：首页金按钮 → 难度页 → 子模式页 → 百分竞速 → 打满 100 分。
**阈值**：主按钮进入后 100% 落在投篮机模式；出现子模式页且两个选项可点；对手节点 `activeInHierarchy == false`；到 100 分立即停表。
**实现人 / 复核人**：AGY / Marvis（G2 自动门禁绿灯：`UMenu01UMode01ParityCheck.Run` PASS，待 G3/G4 实机与模拟器验收；按 D-02 保留自由练习并登记平台差异）

---

## U-PREGAME-01 倒计时与入场热身（对应第 8 条，P1）

**玩家用例**：点开始后先看到 3-2-1 倒计时和球员入场热身镜头，再给球。

**Web 真源**：`src/presentation/pregame.js:981-996` `startPreGameShow`（`pregameBuildShots` 生成分镜，可跳过 `pregameSkipButton(true)`）；投篮机与百分大战走同一入口（`rack-rush.js:310` `startPreGameShow({mode:"rackrush"}, …)`）。

**iOS 现状**
- `Grk34MatchCountdownHook.cs:48,57` 只认 `GameModeKind.PercentBattle` → 投篮机无倒计时
- Web 1066 行入场演出在 Unity 无对应实现；12-06 审计曾以"1.0.21 试玩分支有可跳过短镜头"判"功能等价"放过（该裁量已作废，见金标准 §1）

**验收动作**：投篮机 classic 与 speed100 各开一局，录开局 8 秒。
**阈值**：两模式均出现 3-2-1-GO；入场镜头时长与 Web 分镜总时长差 ≤10%；跳过键在出现后 1s 内可点且立即开放输入；**且开场需复刻 Web 动作库（`pregame_dunk_aj.json`、`dances.json`、`textmotion0_shot.json`）与多段运镜编排（非单一空环绕镜头）**。
**实现人 / 复核人**：AGY / Marvis（G2 自动门禁绿灯：已接入 `PregameDunkAj`/`Dances`/`TextMotion0Shot` + 双段运镜 `dunkBulletCam`/`lowHeroArc`，待 G3/G4 实机验收）

---

## U-HINT-01 蓄力提示寿命（对应第 9 条，P1）

**玩家用例**：新用户第一次进来看到"按住屏幕蓄力"，投对一两次后提示收起，之后不再出现。

**Web 真源**：`src/ui/onboarding.js:144-146` 首次气泡 6s 自动消失；`:151-158` 底部常驻提示用 `HINT_AFTER_SHOTS=12`（`:128`）持久化，投满 12 球置 `hintDone` 并靠 CSS 淡出；`:159` 直接
**iOS 现状**
- `AiBAModeInfoAndOnboardUI.cs:374` 只在 `shots>=12` 时写 `hintDone`
- `WebParityHudRenderer.cs:320,330` 无条件绘制 `bottomHint`，**从不读 hintDone** → 提示永不消失

**待定**：Web 是 12 球；虎哥要"成功 1–2 次"。属产品差异，见 D-03。
**验收动作**：清除新手存档 → 进局 → 连投 3 球 → 退出重进 → 再投。
**阈值**：达到阈值后底部提示不再出现；跨局记忆生效；新手气泡 6s 自动消失。
**实现人 / 复核人**：AGY / Marvis（G2 自动门禁绿灯：`UPregame01UHint01ParityCheck.Run` PASS，待 G3/G4 实机与模拟器验收；按 D-01 成功 2 次收起并登记产品差异）

---

## U-FX-01 甜区完美尾迹（对应第 5 条，P1）

**玩家用例**：第一球就投进甜区，飞行途中球后面拖出多彩星星和淡火焰纹；不用连中三球。

**Web 真源**：`src/gameplay/shots.js:975-977` —— `b.perfect && phase==="fly"` 即 `emitFire`；`src/rendering/comet-trail.js:86-130` 五角星 SDF shader + `emitStar`（`:177` 频率 `0.42+0.14*level`）；`src/hot-hand.js:75-92` 运行时给 `emitFire` 打补丁，按连中档位多次发射。

**iOS 现状**
- `BallStreakTrailController.cs:6-13` 注释明写"按 `effects.js` `emitFire` 移植"—— **移植的是被 `hot-hand.js` 覆盖掉的旧函数**（红线 R5）
- 门槛写成 `streak >= 3`（`:23-28` `LevelFor`），与 Web 的"完美即触发"不同
- `ShotStreakVfxController` 是篮圈爆点，属另一个效果（红线 R8：不许拿它顶替）

**验收动作**：重置连中 → **首投完美**，录离手到入网。
**阈值**：首投完美即出现星星 + 拖尾（不看连中数）；星星为五角星形；颜色随档位递进；尾迹逐帧贴合球心（偏差 ≤ 球半径）。
**实现人 / 复核人**：Grok / Marvis（G1 过闸；G2 自动门禁单测已立，见 [G2-GATE-U-FX-01-U-VENUE-LUNAR](G2-GATE-U-FX-01-U-VENUE-LUNAR.zh-CN.md)；现况待实现修到绿；实现待一条 P0 整局链路过 G4 后落代码）

---

## U-VENUE-LUNAR 月球场地遮挡与机位（对应第 3 条，P1）

**玩家用例**：在月球球馆六个机位投篮，球和球员都不被场景挡住，球路正常。

**Web 真源**：`src/rendering/environments.js` 月球段 + `world-wonders.js` 月尘/地球/日食；Web 无遮挡因场地几何本就留空。

**iOS 现状**：15 个 `Lunar*` 脚本同时驱动（`LunarCraterWonderController`、`LunarCraterShadowStardustOverlay`、`LunarFx` 等），**没有任何"不许遮挡镜头"的规则或断言**；B3 交付的"广角/细节"两张图 md5 相同（`48161d55…`），等于没有换机位。

**验收动作**：6 机位 × 首投各录一段。
**阈值（可自动化，不许靠肉眼）**：从相机向球员 9 个关键关节 + 球心做射线检测，被场景几何命中即 fail；球在飞行段可见帧占比 ≥95%；球路不得穿过任何 Collider。
**实现人 / 复核人**：Grok / Marvis（G1 过闸；L2 转制台账与 9 关节自动射线门禁已立，见 [L2-LEDGER-U-VENUE-LUNAR](L2-LEDGER-U-VENUE-LUNAR.zh-CN.md) 与 [G2-GATE-U-FX-01-U-VENUE-LUNAR](G2-GATE-U-FX-01-U-VENUE-LUNAR.zh-CN.md)；待一条 P0 整局链路过 G4 后合入改码）

---

## U-HOOP-01 消除双层篮板与各场馆篮球架 1:1 对齐（2026-12-07 16:36 新增，P0）

**玩家用例**：进入任意场馆，篮筐后方只有唯一一块符合该场馆原版设计的篮板和底座支架，绝不出现两块篮板叠在一起，且支架位置/比例对齐 Web 原版。

**Web 真源**：`src/rendering/court.js` 与 `src/rendering/environments.js`（每个场馆只建唯一一套 `backboard` + `stanchion`，无现代玻璃篮板残留叠加）。

**iOS 现状**
- `VenuePresetManager.cs:274-291` 中 `customBackstop` 仅包含 `LunarCrater` / `FlowerCourt` / `WalkingCastle` / `Rainforest`，**漏掉 `ChristmasEve` 等同样建了木板/自定义篮板的场馆**（`:337-415` 建了木板却未隐藏 `NearHoopAssembly` 里的 `ModernBackstopMesh` / `BackboardGlass` / `Frame*`），导致大部分场馆叠出两层篮板；
- `HoopNetSwishDynamicsController.cs:868` 与场馆侧组件需统一排查是否重复生成 `BackboardGlass` 与支架未对齐 Web 坐标。

**验收动作**：逐一进入 NBA、复古、月球、天山、城堡、雨林、圣诞 7 大主场馆，正面与侧面 45° 各截一张。
**阈值**：每个场馆场景内 `Renderer` 统计仅一套生效篮板（0 重叠）；各场馆支架结构、宽高比例与 Web 同机位对齐。
**实现人 / 复核人**：Grok / Marvis（G1 已签收开工；**工程改码已落地，待 Marvis 独立验收 / G4**——圣诞已进 customBackstop、Square* 已进隐藏表、BOARD_Z=-8.62、月球圆玄武岩、Theater vintage 支架、圣诞钢管架；体验判定：待复核，实现人未自签）

---

## U-LIGHTSHOW-01 NBA 与复古球场灯光秀 1:1 复现（2026-12-07 16:36 新增，P1）

**玩家用例**：在 NBA 球馆和 90s 复古球馆投篮/连中/进绝杀或常规时段，能看到与 Web 原版一致的舞台聚光灯、顶棚光束扫射、闪烁节奏与气氛变色。

**Web 真源**：`src/rendering/environments.js` 中 `indoor` 与 `theater90s` 灯光秀、`court.js` / `hero-moments.js` 高光灯光联动。

**iOS 现状**：`1.0.27 (37)` 虎哥真机实测指出 NBA 球馆与复古球场的灯光秀仍未能复现 Web 原版氛围与光束动态。

**验收动作**：分别进入 `indoor` 与 `theater90s` 录开局/连中/高光 15 秒对比冻结 Web。
**阈值**：聚光灯光柱数量、扫描节奏、主辅色相与亮度跳变同步触发，与 Web 同场景观感一致。
**实现人 / 复核人**：Grok / Marvis（G1 已签收开工；**工程改码已落地，待 Marvis 独立验收 / G4**——IndoorArenaAtmosphere 唯一体积光柱写入（indoor 2@0.068 / theater 3@0.105）、A+ 不再误杀光柱、GRK-06 Spot 柱与 GRK-07 琥珀柱已降服、PIT-02 时钟暂停、theater 雾 2.5/26.5；体验判定：待复核，实现人未自签）

---

## U-LOOK-01 篮球/篮筐/篮网与铁网材质及尺寸 1:1（2026-12-07 18:15 新增，P0）

**玩家用例**：近景与投篮视角下，篮球表面皮革颗粒/沟槽凹凸与反光、篮筐橙漆金属质感及管径比例（内径 0.48m、管粗 0.022m）、棉质/尼龙篮网与户外金属铁链网的网格密度、粗细和物理摆动与 Web 原版一致。

**Web 真源**：`src/rendering/materials.js`（篮球纹理/法线/高光/粗糙度）、`src/rendering/hoop.js`（篮圈半径/管径、绳网与链网几何/材质）、`src/rendering/props.js`。

**iOS 现状**：`1.0.29 (39)` 虎哥真机实测指出：光影下篮球质感材质、篮筐材质/尺寸粗细、篮网与铁链网与 Web 原版差距大。

**验收动作**：在 `indoor`、`theater90s`（绳网）与 `lunarCrater`/`walkingCastle`（铁链网）中分别截取手持球特写 + 篮筐/篮网正侧面 45° 特写，对比冻结 Web。
**阈值**：篮球直径 0.2496m 凹凸沟槽与皮革粗糙度一致；篮圈内径/管粗比例与橙漆高光匹配；绳网/铁链网线径、节点数量与透光质感和 Web 对齐。
**实现人 / 复核人**：Grok / Marvis
**状态（2026-12-07）**：G1 已交并已改码（`HoopLookParity` + 球材校准）；门禁见 `artifacts/g2-ulook01/g2-run.txt`；对比原图 `artifacts/u-look-01/`；体验/G4 交 Marvis，实现人不得自签。

---

## U-COLOR-01 7 大主场地曝光、光源与色彩平衡 1:1（2026-12-07 18:15 新增，P0）

**玩家用例**：在 7 大主场地内，球员肤色球衣与场地地板既不过曝发白、也不欠曝发黑，暗部层次、高光滚降、主副光色温与 Web 一致。

**Web 真源**：`src/rendering/environments.js`（7 馆灯位/强度/色温/雾色与 renderer `toneMapping`/`toneMappingExposure`）与 `UnityProject/Assets/AiBA/Presentation/AiBAFilmicGrade.cs`、`VenuePresetManager.cs`。

**iOS 现状**：`1.0.29 (39)` 虎哥真机实测指出：画面“要么过曝了要么太暗了，总之色彩很不对”，光影层次与 Web 原版差距很大。

**验收动作**：同机位对比 7 大主场馆（重点 `indoor`、`theater90s`、`lunarCrater`、`walkingCastle`、`flowerCourt`）静止与出手帧并附亮度直方图/过曝像素比。
**阈值**：无高光大面积死白（>0.98 像素比与 Web 同级），暗部可见看台/地板细节不死黑，球衣/皮肤主色偏差与 Web 视觉一致。
**实现人 / 复核人**：Grok / Marvis（G1+工程改码已落地，门禁 PASS；体验判定：待复核，实现人未自签 G4——交 Marvis 独立验收）

---

## U-CAM-01 镜头系统 1:1（3 固定镜头 + 2 自定义镜头，2026-12-07 18:15 新增，P0）

**玩家用例**：局内切机位与 Web 原版完全对齐——拥有 Web 规定的 **3 个固定机位 + 2 个自定义机位**，各机位位置、注视点、FOV/宽高比自适应和过渡阻尼与 Web 一致。

**Web 真源**：`src/rendering/camera.js`、`src/core/game-loop.js` 机位数组/切换状态机与 `UnityProject/Assets/AiBA/Runtime/TrainingGymCameraRig.cs`。

**iOS 现状**：`1.0.29 (39)` 虎哥真机实测指出：“镜头跟 web 不一样，web 我们固定 3 个镜头、然后 2 个自定义镜头，现在 iOS 的镜头都不太对”。

**验收动作**：进入正式对局循环切换全部 5 个机位（3 固定 + 2 自定义），逐机位与冻结 Web 同分辨率（720×1280 竖屏）并排截图对比。
**阈值**：机位数量、顺序、名称、机位坐标/LookAt/FOV 与自定义参数行为 1:1 对齐 `src/rendering/camera.js`。
**实现人 / 复核人**：Marvis / Codex（**交叉独立复核：由 Marvis 按 G1→G3 实现，晚间 Codex 额度恢复后独立验收签字，严禁自签**）

---

## U-POSE-03 1.0.29 实测动作/持球丢球/手指穿模根修（2026-12-07 18:15 新增，P0）

**玩家用例**：① 站立待机时脚踝与双脚接地角度自然正确；② 拿球/蓄力全过程手持篮球始终可见，绝不出现“拿球时球不见了、直到出手才突然出现”；③ 手掌手指贴合球面弧度，不穿进篮球内部。

**Web 真源**：`src/lab/tripo-avatar.js`、`src/shot-motion.js`、`src/game-flow.js` 与 `UnityProject/Assets/AiBA/Runtime/AvatarShotMotionController.cs`、`UnityProject/Assets/AiBA/Presentation/MotionPackPlaybackDriver.cs`、`UnityProject/Assets/AiBA/Bootstrap/TrainingGymRackRushDriver.cs`。

**iOS 现状**：`1.0.29 (39)` 虎哥真机实测明确反馈：`U-POSE-01/02`/`U-SHOT-01` 合入后在真机上仍表现为“站立脚踝不对、拿球时球不见了到出手才出现、手部手指跟球仍穿模”。

**验收动作**：用 `1.0.29+` 正式对局（库里 + 投篮机 / 百分大战）截取：① 站立待机脚踝正侧面特写；② 取球→持球→蓄力→离手连续 4 帧（验证每一帧均有唯一实体球且不消失）；③ 持球/举球手指与球表面接触特写。
**阈值**：脚踝无外翻/悬空；取球/持球/蓄力 100% 帧手上有球；手指关节均在球半径 `0.1248m` 外侧（0 穿模）。
**实现人 / 复核人**：Marvis / Codex（**交叉独立复核：由 Marvis 按 `G1-TRUTH-U-POSE-SHOT-FP.zh-CN.md` 接着先行定位修复，晚间 Codex 额度恢复后独立核验签收，严禁自签**）

---

## 附录 A · 待定与已拍板决策（D-01/02/03 默认激活；D-04 已由 Tiger 实测拍板）

| ID | 决策点 | 选项 | 当前激活方案 |
| --- | --- | --- | --- |
| **D-01** | 蓄力提示收起阈值 | Web = 12 球 / 虎哥 = 成功 1–2 次 | 按虎哥要求取 **2 次**，登记为产品差异（由 AGY 在 `U-HINT-01` 执行） |
| **D-02** | 非 Web 主路径菜单/页面与多余 HUD（`自由练习`、`装备工坊`、`随机对手`、`对战加载页`、局内多出 8 项 HUD） | 保留 / **严格按 Web 主路径全砍或隐藏** | **2026-12-08 15:05 虎哥重新拍板：严格按 Web 主路径全砍/隐藏**。主菜单去掉 `自由练习`（`绝杀时刻`恢复全宽），主路径摘除或隐藏 `装备工坊`、`随机对手`、`对战加载页`，局内剥离 `Shot #N Released`、常驻教学框及 Web 无对应的 8 项多余 HUD |
| **D-03** | 第一人称是否本轮就按 Web 做双前臂 | 本轮做 / 登记为待补差异 | **本轮做**（由 Codex 在 `U-FP-01` 执行，在 `U-POSE-03` 中必须替换占位圆柱木板手为真实五指+23号护腕），否则第 4 条永远无法签收 |
| **D-04** | 首页封面视频裁剪与菜单重心排版 | 顶部宽适配 25% + 纯黑底 / **Web 100% 全屏视频铺底 + 半透明卡片透底** | **2026-12-08 15:05 虎哥重新拍板推翻旧案：改回 Web 的 100% 全屏视频铺底（`aspectFill`）+ 半透明玻璃卡片透底（约 `rgba(18,20,26,0.68)`）**；若担心局部 AI 水印，仅做轻度边缘裁切或局部边缘渐变遮挡，不再将下半屏截成死黑；`TigerBro` 昵称确认后自动收起 |

---

## 附录 B · 骨骼与球写入者矩阵（U-POSE-01 / U-SHOT-01 开工前必须填满）

| 顺序 | 写入者 | 写什么 | 触发时机 | 现状 |
| --- | --- | --- | --- | --- |
| 1 | `AvatarShotMotionController` | 全身骨 + 手指 + 球位 | `Update` | 无顺序声明 |
| 2 | `MotionPackPlaybackDriver` | 专属球员骨骼覆写 + 鞋底 | `LateUpdate` order 1500 | 唯一有顺序声明者 |
| 3 | `TrainingGymCameraRig` | 相机 | `LateUpdate` | 未声明，靠挂载顺序 |
| 4 | `RackRushScenePresenter` | 飞行球位置 | 事件回调 | 与 1/2 无协调 |
| 5 | `TrainingGymRackRushDriver` | 持球可见性 + 出手偏移采样 | 事件回调 | 采样时点在骨骼覆写前 |
| 6 | `TrainingGymHudPlaceholder` | 封面视频 / HUD | `OnGUI` | 遮罩画在视频之前 |

**规则**：本表填满并经集成 owner 签字后，才允许改以上任一脚本；未登记的跨域写入一律视为缺陷（金标准 §9.2）。
