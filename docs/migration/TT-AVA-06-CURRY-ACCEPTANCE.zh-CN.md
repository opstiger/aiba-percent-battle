# TT-AVA-06 · build 30 库里动作验收卡

接续 TT-AVA-03 / TT-AVA-04 / TT-AVA-05。按迁移总表（`docs/migration/IOS-G5-TASKS-AND-COMMITS.zh-CN.md`）「用户反馈视觉差异冲刺」TT-AVA-06 行，给出库里（写实 star30）五阶段——接球持球、举球 setPoint、离手 release、跟随 apex、落地 land——的手掌 / 手腕 / 指尖 / 球接触与动作顺畅度观察点。只交验收规范和差异，不改共享动作控制器；实现唯一负责人 AGY（AGY-S10）。

- **任务**：TT-AVA-06 · 1.0.20 库里动作验收表（总表「用户反馈视觉差异冲刺」）
- **执行**：Muse (tt)
- **参考版本**：冻结网页 `71d3509`（v2.49.16，`ios-version/` 副本）；默认动作模式 `release-feet`
- **实际署名**：Agent: Muse (tt) / Model: Muse Spark
- **日期**：2026-12-06
- **对齐证据**：iOS build 30 复拍（`artifacts/mode06-tmac-story/evidence/curry-first-person/elbow-final/`，Unity 6000.3.29f1 批模式，2026-12-06 11:37–11:38 UTC，QA-01 / NAT-01 / NAT-02 通过；build 30 已于当日 12:34–12:35 UTC 在 iPhone 17 Pro Max 安装并启动）

## 0. 名义条件与三栏口径

- **名义条件**：与 TT-AVA-04 同一套——全明星难度（`DIFFS.normal`，fill 95）、ideal 74、干球（wetness 0）、普通三分、弧顶站位 `(0, 0, -0.05)`、理想力度（power = ideal）、swish 命中；有球架玩法（三分大赛 / 投篮机 / 练习）取数。时间原点：取球段 `t` 从 `startPass` 起；投篮段 `S.t` 从开始蓄力起；`followAge` 从松手输入起。
- **主角**：写实 star30（30 号 · 勇士），无 `shotClip`，投篮 100% 程序（TT-AVA-03 §0）。不要拿方块版 curry 的节奏卡他（见 TT-AVA-04 §6）。
- **三栏分工**（本卡严格分开，互不混读）：
  - **Web 静态数值**：冻结网页代码 + 常数验算（TT-AVA-04 的 FK 模型已验证举球帧握点与 `SHOT_SET_BALL` 差值为 (0,0,0)）。是验收基准，不是画面。
  - **Unity 编辑器画面**：`elbow-final/` 复拍图（Detail / Match / FirstPerson / BroadcastCorner / SideClear 五种机位）+ 控制器常量（`UnityProject/Assets/AiBA/Runtime/AvatarShotMotionController.cs`，30,562 字节，md5 `2f850ce8806f35c9717fb08461dd68f5`，与 Mac 现状逐字节一致）。复拍是编辑器批模式渲染，不是真机。
  - **iPhone 真机画面**：build 30 已装机启动，但证据目录里**没有逐帧真机截图**，本卡该栏全部记「待 MARVIS-11 取证」，不拿编辑器图当真机结果。

## 1. 五阶段时序总表

| 阶段 | 时间 | 关键函数 | 状态 |
| --- | --- | --- | --- |
| 接球持球 catch & hold | 取球 `t` 0–0.64s，三拍；落定缓冲 0.28s | `startPass` → `updPass`（`motion.js:2105/2182`）；`poseCatchHands`（`:1806`） | 伸手触球 0–0.294s → 摘球端回 0.294–0.64s → 余球滚落 0.420s；迎球帧后 0.28s 收敛到胸前持球帧 |
| 举球 setPoint | `S.t` 0.649s | `applyShotSetPose`（`motion.js:874`） | 举球到位（`liftV`=1），仍在蹬地前半段；未离地 |
| 离手 release | 松手输入 0.859s；球离手 0.951s | `completePendingRelease`（`shot-motion.js:687`） | 球离手瞬间；松手≠球离手（差 0.092s） |
| 跟随 apex | `S.t` 0.979s | `followState`（`shot-motion.js:288`） | 身体顶点；压腕刚开始（`wristK`≈0.12），随挥未收 |
| 落地 land | `S.t` 1.229s | `markShotTailLanded`（`shot-motion.js:136`） | 触地后第 1 帧；随挥仍全展（`recover`=0），摆臂尚未启动 |

## 2. 五阶段观察点总表

每阶段五项必查：① 掌心朝向 ② 压腕时点 ③ 指尖 / 球接触 ④ 双臂穿插 ⑤ 动作转折是否僵硬。判定栏只写三档：**通过**（与 Web 数值或控制器常量一致）/ **差异**（编号进 §6）/ **待取证**（无该栏证据）。

| 阶段 | 掌心朝向 | 压腕时点 | 指尖 / 球接触 | 双臂穿插 | 转折僵硬 |
| --- | --- | --- | --- | --- | --- |
| 接球持球 | 迎球帧掌心正对来球、手指朝上（Web）；Unity Catch 手向体前上（见 §3.1） | 不适用（腕部不重置，见 §3.1） | 双掌间距 0.47m；手指从松弛态收拢（投篮手 -.16k / 辅助手 -.10k） | 伸手双臂前伸无交叉；Unity 有 `crossing` 遥测（见 §3.1） | 取球三拍 + 0.28s 落定缓冲，全部 smoothstep；-10° 预滚转防掌面整圈旋转 |
| setPoint | 掌面托球下半部，握球方式与持球帧一致（腕四元数沿用 `SHOT_SET_POSE`） | 未开始（`wristK`=0，腕角 78.8°） | 曲度投篮手 .28 / 辅助手 .18；腕→球心 0.2226m；辅助手掌心贴球另一侧 | 双臂上举平行，无交叉 | 举球 `liftV` ease 0.28s；下蹲沉臂修饰到最高点归零 |
| release | 投篮手掌心仍托球（压腕未开始）；辅助手掌心锁在出手瞬间朝向 | **未开始**：`wristK`=0，腕角 101°；压腕在球离手后才翻（见 §3.3） | 球心为出手点 `p0`（全程最高）；指尖最后触球点见 §3.3 | 辅助臂向球侧打开，不越躯干中线 | 伸臂 `extend` ease01 0.105s；肩肘与腕分相位 |
| apex | 压腕进行中（`wristK`≈0.12，腕角 81.7°）；掌心开始朝地、指尖朝框 | 进行中：`followAge` 0.120s，压腕 0.13s 未完成 | 球已离手飞行 0.028s；投篮手指尖朝框，辅助手已离开球 | 辅助臂向球侧打开后回收 | 随挥定格 0.38s（`followHold`），无回弹 |
| land | 压腕完成（`wristK`=1，腕角 61.3°）；掌心朝地、指尖朝框 | 已完成：`followAge` 0.370s，压腕完成于 0.222s（`S.t`≈1.081s） | 球飞行 0.278s；手早已离球 | 收臂不得穿入手臂 / 躯干；Unity Land 相即收臂（见 D-02） | 落地弹簧三段正弦 + 摆臂阻尼正弦；收臂 0.48–0.62s 后才启动 |

## 3. 各阶段分表

### 3.1 接球持球（取球 0–0.64s + 落定 0.28s）

**Web 静态数值**（`motion.js` / `props.js`，见 TT-AVA-03 §2–§4）：

- 迎球帧 `SHOT_CATCH_POSE`（`motion.js:211`）：腕抬到 1.40m（与肩基本同高）、体前 0.59m，**掌心朝向 (0,0,1) 正对来球、手指朝上 (0,.97,0)，双掌间距 0.47m**。每次接球随机抽一个变体（`CATCH_VARIANTS`：双手 / 双手偏高 / 投篮手抬高 / 辅助手抬高，纯视觉）。
- 手指从松弛态收拢：投篮手 `HAND_FINGER_REST - .16k`，辅助手 `-.10k`（`motion.js:1852`，`HAND_FINGER_REST=-.08`）。
- **腕部绝不重置**：传球常在出手跟随没走完时就开始，重置会一帧抹掉压腕姿势（实测 105°/帧）。右手另有 -10° 预滚转（`CATCH_RIGHT_HAND_PREP_ROLL=-π/18`），settling 时反向小幅回收——否则第一人称会在接球瞬间出现一整圈掌面旋转。
- 落定段（`CATCH_SETTLE_SECONDS=.28`）：从迎球帧收敛到胸前持球帧 `SHOT_READY_POSE`（`motion.js:194`，球心体前 (-.13, 1.20, .52)，辅助手掌心贴球另一侧 (.03, 1.17, .55)；**腕部四元数与手指曲度直接沿用 `SHOT_SET_POSE`，握球方式从接到球那一刻就定死**）。
- 取球三拍（`updPass`，`motion.js:2182`）：① 0–0.294s 身体向球架转 0.56 rad（32°），双手伸向低位槽（伸手姿势 `applyRackReachPose`，`:1774`：近手臂 `rotation.x` → `IDLE_ARM_X - 0.88`、远手臂 `-0.96`，肘 `-0.18` / `-0.22`，双手 `rotation.y` 归零；躯干 `g.rotation.x += 0.15 × k`）；**球 100% 静止在架上，绝不提前飞出**；② `t`=0.294s 双手触到球才摘球；③ 0.294–0.64s 端回胸前，`turn` 回落到 0；余球滚落 `t`≈0.420s（TT-AVA-04 §7 复算）。
- 持球帧手指：曲度投篮手 .28 / 辅助手 .18（`SHOT_SET_POSE`），指缝 splay ±.0525/.0175/-.0175/-.0525；手掌为圆角扁矩形 0.145×0.135×0.058m（`characters.js:537`）；四指三节，指长 .094/.108/.112/.100m，宽 .027m；拇指在两手相对的内侧（投篮手拇指朝辅助手）。

**Unity 控制器对照**（`AvatarShotMotionController.cs`）：

- Catch 相：`rHandDir = (-0.08, 0.35, 0.93)`，`lHandDir = (0.12, 0.28, 0.95)`——双手体前上、指尖朝前上，与 Web 迎球帧「掌心对球、手指朝上」同向；另有呼吸起伏 ±0.015m（`breathe`）。
- 持球定位：`PositionHeldBall` 把球心放在腕点沿腕→中指指节方向 0.222m 处（Web `ballGrip` 0.2226m，一致）。
- 手–球接触遥测：`rightHandToBallSurfaceMm / leftHandToBallSurfaceMm` = 指节到球心距离减球半径（mm）；**负值 = 指尖已穿入球面**，是穿模的数值判据（见 §5）。
- 双臂穿插遥测：`crossing` 标志——右前臂局部 x < -0.06m 或左前臂局部 x > +0.06m（越过躯干中线）即置位；另有 `clearanceMm`（前臂–脊柱水平最小距离）。

**编辑器画面**（`elbow-final/`）：

- `PickupReach-Detail.png`：球员向球架转身约 32°，双臂前伸向低位槽，双手已触球、球在胸前高度；未见手穿球、臂穿躯干。**通过**。
- `Held-Match.png`（宽景）：射手在架边胸前双手持球，球贴胸前；架上余球在位。**通过**（宽景，未见异常）。
- 缺口：`Held-Detail.png` 在 `elbow-final/` 里**不存在**（该阶段只有 Match / FirstPerson / BroadcastCorner / SideClear 四种机位）——持球帧的手指–球面接触没有近景复拍图（见 D-04）。

**iPhone 真机画面**：待 MARVIS-11 取证（build 30 已装机，未见逐帧真机图）。

### 3.2 举球 setPoint（`S.t` 0.649s）

**Web 静态数值**（TT-AVA-04 §1–§3）：投篮臂 19.2° / 76.7° / 肘 69.6° / 腕 78.8°；辅助臂 33.9° / 67.7° / 肘 35.5° / 腕 26.4°；脊柱前倾 7.5°；膝 47°/47°；球心 (-.106, 1.896, .320) g-local（=`SHOT_SET_BALL`）；投篮握点 (-.106, 1.896, .320)，辅助握点 (-.102, 1.846, .293)；鞋底 0.015m（全脚掌着地，下蹲压低 5.4cm）。腕四元数与手指曲度沿用 `SHOT_SET_POSE`（掌面托球下半部）；举球 `liftV` ease 0.28s，下蹲沉臂修饰（`-.12 × dip` / `-.20 × dip`）到最高点归零。

**Unity 控制器对照**：Charge 相 `lift = SmoothStep(0→1)`；lift=1 时上臂方向 (-0.097, 0.203, 0.974)、前臂 (-0.227, 0.964, 0.137)，两段夹角 ≈69.4°，与 Web 投篮肘 69.6° 一致；手向 `rHandDir = (-0.378, 0.908, -0.180)`（指尖朝上微向后）、`lHandDir = (0.904, 0.333, -0.270)`（辅助手向外侧）；膝屈程序值与 Web 47° 一致（TT-AVA-02 程序对照）。

**编辑器画面**：

- `ShotSet-Detail.png`：球在头顶前上方、双手托球下半部，肘部可见屈曲；双脚贴地（该帧应着地，正确）。**通过**。
- `ShotSet-SideClear.png`：侧面看球在头顶前上方、双臂上举，肘部有可见折角；下肢被球架遮挡，膝屈无法从该图判定。Detail 图正侧向压缩，膝屈目测偏小，但控制器量值与 Web 一致（47°），**以侧面实测为准，不作差异**。

**iPhone 真机画面**：待 MARVIS-11 取证。

### 3.3 离手 release（球离手 `S.t` 0.951s）

**Web 静态数值**（TT-AVA-04 §1–§4；TT-AVA-03 §7）：投篮臂 44.6° / 62.3° / **肘 18.0°** / **腕 101.0°**；辅助臂 29.4° / 64.6° / 肘 35.1° / 腕 31.1°；球心出手点 `p0` (-.188, 2.029, .338) g-local（世界 (0.188, 2.357, -0.328)，球心全程最高）；投篮握点 (-.188, 2.029, .338)，辅助握点 (0.082, 1.850, .350)。**压腕尚未开始**：`wristK`=0（`SHOT_WRIST_SNAP_DELAY=.092` 与 `BALL_RELEASE_AT` 对齐，`check.js` 有断言；`motion.js:162-165` 注释：若压腕与伸肘共用同一条 extend 曲线，球会在真正 release 前先掉 33cm）。伸臂 `extend = ease01(followAge / .105)`，肩按 `releaseArmAngle` 52°、肘保留 `releaseElbowFlex` 17° 解算伸臂终点。**辅助手**：`holdGuideHandActorPose`（`motion.js:989`）把辅助手掌心锁在出手瞬间的朝向（球员局部空间），大臂 / 手肘向球侧打开时掌心不被前臂带翻；收手（`recover`）时再平滑交还。鞋底 0.265m（空中；脚掌下垂 `hang`≈0.51 rad）。

**Unity 控制器对照**：Release 相 `ext = SmoothStep(0→1)`；`jumpY = Lerp(0.14, 0.308, ext)`（离手帧应腾空 0.14–0.308m）；`rHandDir = (-0.376, 0.910, -0.175)`（指尖朝上微向后，腕部保持上翘、球未离指尖前不压腕）；`lHandDir = (0.904, 0.331, -0.269)`（辅助手向外侧）；`ballHeld = phaseProgress < 0.75`；上臂 (-0.003, 0.681, 0.732) 与前臂 (-0.043, 0.872, 0.488) 夹角 ≈18.0°，与 Web 离手肘 18.0° 一致。

**编辑器画面**：

- `ShotRelease-Detail.png`：球刚离指尖、位于双手指尖上方，双手上举、手指张开朝上，腕部仍上翘未压——与 Web「球离手瞬间腕角 101°、压腕未开始」一致。**手部通过**。
- **差异 D-01**：该帧双脚贴地、有接触影；Web 离手帧鞋底 0.265m、控制器 Release 相 `jumpY` 0.14–0.308m——**离手帧应腾空约 0.3m，不应贴地**。`ShotRelease-SideClear.png` 下肢被球架遮挡，无法从侧面复核。
- `ShotRelease-Match.png`（宽景）：射手双臂上举、球刚离手飞向篮筐；远景无法判定脚底高度。

**iPhone 真机画面**：待 MARVIS-11 取证（D-01 需真机复核：若真机离手帧同样贴地，是跳跃高度未作用到该帧；若只是复拍取帧时刻问题，以实机为准）。

### 3.4 跟随 apex（`S.t` 0.979s）

**Web 静态数值**（TT-AVA-04 §1–§4）：投篮臂 46.0° / 63.0° / 肘 17.0° / **腕 81.7°**（`wristK`≈0.12，压腕进行中）；辅助臂 29.7° / 65.2° / 肘 35.5° / 腕 30.7°；球已飞行 0.028s，球心世界 (0.184, 2.543, -0.497)；投篮握点 (-.203, 2.038, .403)；鞋底 0.268m（空中最高点）；随挥定格 0.38s（`followHold`），`recover` 到 1 在 `followAge`≈0.985s。压腕终态（`SHOT_FOLLOW_POSE` 注释）：**掌心（local -Z）朝地面（-Y）、指尖（local -Y）朝篮筐（+Z）、拇指侧（local +X）朝辅助手（+X）**；`wristK = ease01((age - .092) / .13)`，0.13s 完成。手指随挥曲度 `HAND_FINGER_FOLLOW = [.14, .38, π/6, .16]`（`motion.js:76`），经 ease01 混入。

**Unity 控制器对照**：FollowThrough 相 `air = phaseProgress`；`wristK = SmoothStep(air × 0.28 / 0.13)`，在 `air`=0.464（即离手后 0.13s）完成，与 Web 0.13s 一致；`rHandDir` 从 (-0.376, 0.910, -0.175) slerp 到 (0, 0, 1)（指尖朝篮筐）；`lHandDir` 保持 (0.904, 0.331, -0.269)；`jumpY = 0.308 × (1 - air²)`；`landBlend` 从 `air`=0.55 起 SmoothStep 淡入。

**编辑器画面**：

- `ShotApex-Detail.png`：球员明显腾空（双脚离地、有落影），左腿前送、右腿后摆（`release-feet` 踢腿）；双臂上举、掌心朝下、指尖朝框，腕部已压下；球已飞出画面上方。**通过**——与 Web 顶点帧（腾空、压腕进行中、球已离手）一致。
- `ShotApex-Match.png` / `ShotApex-SideClear.png`：同帧宽景 / 侧面，姿态一致。

**iPhone 真机画面**：待 MARVIS-11 取证。

### 3.5 落地 land（`S.t` 1.229s）

**Web 静态数值**（TT-AVA-04 §1/§5；TT-AVA-03 §9）：投篮臂 43.5° / 60.5° / 肘 17.0° / **腕 61.3°**（`wristK`=1，压腕完成）；辅助臂 27.2° / 62.7° / 肘 35.5° / 腕 30.7°；球飞行 0.278s，球心世界 (0.147, 3.863, -2.003)；投篮握点 (-.273, 1.640, .479)——握点 y 低于顶点帧是压腕完成后掌面下翻所致，此时球早已离手，不要把该握点读成球心。**落地帧双臂仍在随挥全展姿势**（`recover`=0）；落地摆臂在 `follow.recover`≥0.48 后才启动（`followAge`≈0.72s，`S.t`≈1.58s），摆臂 0.48–0.62s、投篮臂后摆 21–25°，肘部在摆过髋部时松开 78%。鞋底 0.015m（触地后第 1 帧；前脚掌承接，`LAND_FOOT_PITCH`=.10）；落地弹簧 `landT`=0.3s、三段正弦叠加（0.85/0.52/0.24 三档衰减）。

**Unity 控制器对照**：Land 相 `armReturn = SmoothStep(Min(1, phaseProgress × 1.25))`，双臂从随挥位 slerp 回体前；`absorb = sin(progress × π) × exp(-0.6 × progress)`（落地吸收）；`ballHeld = false`。

**编辑器画面**：

- `ShotLand-Detail.png`：双脚着地（正确）；但**双臂已收回胸前、双手并拢**，前臂在胸前交叠（该视角下未见穿入手臂 / 躯干，但需侧面近景确认）。
- **差异 D-02**：Web 落地帧（`S.t` 1.229s）双臂仍全展随挥，收臂要到 `S.t`≈1.58s 才启动；复拍 Land 帧双臂已收回胸前。**若该帧确为触地瞬间，则 Unity 的收臂比 Web 早了约 0.35s**；若该帧取自 Land 相中后段，则是 Unity Land 相的设计（`armReturn` 相内完成），但 Web/Unity 落地帧的定义就不一致——验收时必须先对齐「落地帧 = 触地后第 1 帧」这一口径（见 §6）。

**iPhone 真机画面**：待 MARVIS-11 取证。

## 4. 动作转折僵硬专项

全部转折的缓动函数清单（僵硬 = 线性段、跳变或相位错配；本节只列事实，判定见每行末尾）：

| 转折点 | Web 实现 | Unity 实现 | 结论 |
| --- | --- | --- | --- |
| 下蹲→蹬地（`pushAt` 0.469s） | `dipV = ease((S.t/pushAt)^1.5) × (1-riseV)`，`riseV = u^3.8`；蹲到底立刻反向，不停顿 | Charge `lift` SmoothStep；Release `ext` SmoothStep | 两端均为 smoothstep 族，无线性段；**通过** |
| 举球（`liftV` 0.369–0.649s） | `liftV = ease((S.t-(pushAt-.10))/.28)`；腕四元数全程跟前臂走（`applyShotSetPose` 注释：手腕全程几乎不转，掌面不会追不上小臂） | Charge 相肩 / 肘 / 手三方向量同 `lift` 插值 | 同一条 `k` 收敛肩点、骨长、四元数、手指；**通过** |
| 松手→伸臂（`followAge` 0–0.105s） | `extend = ease01(followAge/.105)`；肩肘与腕分相位（腕另走 `wristK`） | Release `ext` SmoothStep；腕向独立 `rHandDir` | 肩肘伸展与压腕分离，两端一致；**通过** |
| 压腕（`followAge` 0.092–0.222s） | `wristK = ease01((age-.092)/.13)`；球员局部空间插值整只手掌，父节点转动不改变「掌心朝地、指尖朝框」 | FollowThrough `wristK = SmoothStep(air×0.28/0.13)`；`AimHand` 以指节方向瞄准 | 时长同为 0.13s；Web 另有注释：独立插值肩 / 肘 / 腕的 parent-local 四元数会让掌心在压腕中段先侧翻——Unity 用 `AimHand` 方向瞄准规避了该问题；**通过** |
| 随挥→收臂 | `recover = ease01((followAge-.105-.38)/.5)`，0.985s 收完；落地摆臂另走阻尼正弦 `dampedSwing` | Land `armReturn` SmoothStep；`absorb` 阻尼正弦 | 缓动族一致，但**启动时刻不同**（见 D-02） |
| 取球→接球 | `poseCatchHands` 从本帧已有姿势往迎球帧插值（跟随未走完时叠加，不重置腕部）；-10° 预滚转防整圈旋转 | Catch 相独立手向；`AimHand` 逐帧瞄准 | Web 有显式防跳变处理；Unity 侧接球与跟随重叠（Rack Rush 出手 60ms 后即传球）时的插值行为**待 AGY-S10 实测**（见 §6） |
| 落地→摆臂 | 弹簧三段正弦 + 摆臂阻尼正弦；肘部摆过髋部时松开 78%（不僵直甩动） | Land `absorb` 阻尼正弦；Backstep 另有步态 | 两端均为阻尼曲线；**通过**（数值待真机验证） |

## 5. 差异清单（D-01～D-04）

| 编号 | 阶段 | 差异 | 证据 | 建议动作（AGY-S10） |
| --- | --- | --- | --- | --- |
| D-01 | release | **离手帧双脚贴地**：复拍图双脚贴地、有接触影；Web 鞋底 0.265m、控制器 Release 相 `jumpY` 0.14–0.308m | `elbow-final/ShotRelease-Detail.png`；`AvatarShotMotionController.cs:221-222`；TT-AVA-04 §5 | 确认该帧在回放时间轴上的取帧时刻（`phaseProgress` 未随图记录）；若确为离手瞬间，判不通过，查跳跃高度为何未作用到该帧；真机复核 |
| D-02 | land | **收臂早约 0.35s**：复拍 Land 帧双臂已收回胸前；Web 落地帧（`S.t` 1.229s）双臂仍全展随挥，收臂到 `S.t`≈1.58s 才启动 | `elbow-final/ShotLand-Detail.png`；`shot-motion.js:288`；控制器 Land 相 `armReturn` | 先对齐「落地帧 = 触地后第 1 帧」口径；若复拍 Land 相取帧在中后段，补一张触地瞬间帧再判 |
| D-03 | 全部 | **复拍图无取帧时刻标注**：文件名只有阶段名，无 `phaseProgress` / `S.t` / `followAge`，D-01 / D-02 都因此无法定论 | `elbow-final/` 全部 53 张 PNG | 复拍输出时把 `phase` + `phaseProgress` 写进文件名或随附 JSON；AGY-S10 交图时附该字段 |
| D-04 | 接球持球 | **持球帧无近景复拍图**：`elbow-final/` 里没有 `Held-Detail.png`（只有 Match / FirstPerson / BroadcastCorner / SideClear） | `elbow-final/` 目录清单（53 项） | 补一张持球帧手部近景（或以 `Held-FirstPerson.png` 验收指尖–球面接触）；手–球穿模以控制器遥测 `rSurfaceMm / lSurfaceMm`（负值 = 穿入）为准 |

未列为差异的已确认一致项：Charge/Release 肘角（Unity 69.4°/18.0° vs Web 69.6°/18.0°）；压腕时长（两端 0.13s）；腕→球心 0.222m（Web 0.2226m）；apex 腾空 + 踢腿 + 掌心朝下；取球三拍与 0.420s 滚落时点（与 TT-AVA-04 §7 一致）。（控制器版本说明：肘角对应由 Mac 本地检出 `UnityProject/Assets/AiBA/Runtime/AvatarShotMotionController.cs`（md5 `2f850ce8…`）的方向向量手算；该检出是否为 build 30（`84aaec33`）实际装入的控制器版本本次未确认——总表称 QD-11 的控制器改动尚未独立提交、已转交 AGY；若该检出为 QD-11 未提交实验，则上述「一致」仅对该检出成立，需 AGY-S10 确认版本后再定。）

## 6. 给 AGY-S10 的验收清单

按总表 AGY-S10 边界：按 TT-AVA-04 对齐持球、setPoint、release、apex、land；专查掌心 / 手腕 / 指尖 / 球接触、手穿模、脚踝脚底、动作转折僵硬及球员材质受光；唯一编辑共享动作控制器；先接收 QD-11 未提交改动并说明保留 / 舍弃项；交正式训练馆正面、侧面、比赛机位静音前后图和 1.0.20 差异清单。

1. **先修 D-01 / D-02 的取帧口径**（D-03）：复拍输出附 `phase` + `phaseProgress`；落地帧统一为触地后第 1 帧；离手帧统一为球离手瞬间（`followAge`=0.092s），不是松手输入帧。
2. **逐帧验收标准**（每帧三栏：Web 数值 / 编辑器画面 / 真机画面；真机栏目前全待 MARVIS-11）：
   - 接球持球：掌心正对来球、手指朝上，双掌间距 0.47m；手指从松弛态收拢；腕部不重置（跟随重叠时不跳变）；`rSurfaceMm / lSurfaceMm` ≥ 0（指尖不穿入球面）；`crossing` = false。
   - setPoint：球心体前 0.32m、高 1.896m；投篮肘 69.6°；腕角 78.8°（压腕未开始）；膝 47°；鞋底贴地。
   - release：球心为出手点 `p0`（全程最高）；腕角 101°（压腕未开始）；肘 18.0°；辅助手掌心锁在出手瞬间朝向；**鞋底 0.265m（腾空，D-01 复核点）**。
   - apex：腕角 81.7°（压腕进行中）；掌心开始朝地、指尖朝框；球已离手；鞋底 0.268m；左腿前送踢腿。
   - land：腕角 61.3°（压腕完成）；掌心朝地、指尖朝框；**双臂仍全展（D-02 复核点）**；鞋底 0.015m，前脚掌承接。
3. **手穿模数值判据**：以控制器遥测为准——`rSurfaceMm / lSurfaceMm` 负值即穿模；`crossing` 置位即前臂越过躯干中线；`clearanceMm` 记录前臂–脊柱最小距离。目视只作复核，不代替遥测。
4. **转折僵硬复核**：逐段确认缓动函数（§4 表）；重点看取球→接球重叠（Rack Rush 出手 60ms 后即传球，跟随与接球叠加时腕部不得跳变）与落地→摆臂交接（`recover`≥0.48 才启动摆臂）。
5. **不改动范围**：本卡只交验收规范和差异；共享动作控制器唯一编辑者为 AGY（QD-11 未提交改动由 AGY 接收并说明保留 / 舍弃项，Qoder 停止编辑该控制器）。

## 7. 方法与验证

- Web 侧：冻结网页 `71d3509` 两份源文件与 Mac 取回副本逐字节一致（`motion.js` md5 `14e59771c4d770c656866a607173eb5a`、`shot-motion.js` md5 `60b8e9c7a6ca396ce9adabc75cde3926`，2026-12-06 20:45 轮询取回）；其余数值引自 TT-AVA-03 / TT-AVA-04（TT-AVA-04 的 FK 模型已验证举球帧握点与 `SHOT_SET_BALL` 差值为 (0,0,0)）。
- Unity 侧：`AvatarShotMotionController.cs` 与 Mac 现状逐字节一致（md5 `2f850ce8806f35c9717fb08461dd68f5`，30,562 字节）；肘角 69.4°/18.0° 由控制器方向向量点积手算（`acos`），与 Web 69.6°/18.0° 对照。
- 编辑器画面：目视 `elbow-final/` 复拍图 9 张（PickupReach / ShotSet / ShotRelease / ShotApex / ShotLand 的 Detail，Held / ShotRelease 的 Match，ShotSet / ShotRelease 的 SideClear）；`elbow-final.log`（Unity 6000.3.29f1 批模式，`TrainingGymLivePlayModeCheck.RunReplayResultScene`）确认 QA-01 / NAT-01 / NAT-02 PASS；`Held-Detail.png` 缺失由目录清单确认（53 项，无该文件）。
- **未目视验证**：本卡未观察任何真机画面；真机栏全部待 MARVIS-11。编辑器图为静态帧，未逐帧看视频，转折僵硬的最终判定以真机录像为准。

## 待确认项

1. **D-01 / D-02 的取帧时刻**：复拍图未标注 `phaseProgress`，两处差异目前无法定论是实现问题还是取帧问题——请 Codex / AGY 确认复拍的取帧规则，或按 §6 第 1 条补图。
2. **QD-11 未提交改动**：总表称 QD-11「共享投篮控制器修改与 60 帧角度 / 足底检查」尚未独立提交；本卡引用的控制器为 Mac 检出版本（与 TT-AVA-05 取回一致），QD-11 的改动不在其中。AGY 接收后如有数值变化，本卡的 Unity 对照列需同步更新。
3. **「正式对局」的模式口径**（TT-AVA-03 待确认项 1 的延续）：本卡按有球架的正式玩法取数；若指 Last Shot 5v5，那条线没有取球段，只有传球接球 + 同一套投篮时间轴，接球持球阶段的观察点不变，取球三拍不适用。

## 参考来源

- 冻结网页 `71d3509`：`src/rendering/motion.js`（`ease01` :4；`HAND_FINGER_REST` :63；`FINGER_BEND_PROFILE` :67；`HAND_FINGER_FOLLOW` :76；`SHOT_WRIST_SNAP_DELAY/SECONDS` :164-165；`SHOT_SET_BALL` :166；`SHOT_SET_POSE` :169；`SHOT_READY_POSE` :194；`SHOT_CATCH_POSE` :211；`SHOT_FOLLOW_POSE` :236；`CATCH_SETTLE_SECONDS` :157；`applyShotSetPose` :874；`applyShotFollowThroughPose` :942；`holdGuideHandActorPose` :989；`poseCatchHands` :1806；`applyRackReachPose` :1774；`updPass` :2182）、`src/shot-motion.js`（`BALL_RELEASE_AT` :30；`FOLLOW_EXTEND` :30；`followState` :288；`completePendingRelease` :687；`markShotTailLanded` :136；`seedShotTail` :63）、`src/rendering/characters.js`（手掌 :537；拇指 :543-560；四指 :565-594；`ballGrip` :588-595）、`src/shot-physics.js`（flow 分支时序）
- Unity 侧：`UnityProject/Assets/AiBA/Runtime/AvatarShotMotionController.cs`（六相位 :7-13；Catch :176；Charge :195；Release :218；FollowThrough :246；Land :276；`PositionHeldBall` :428-437；`CollectTelemetry` :451 起，`rSurfaceMm/lSurfaceMm`、`clearanceMm`、`crossing`）
- 复拍证据：`artifacts/mode06-tmac-story/evidence/curry-first-person/elbow-final/`（53 张 PNG + `elbow-final.log`，QA-01 / NAT-01 / NAT-02 PASS）；安装与启动证据 `install-30.json` / `launch-30.json` / `installed-app-30.json`（build 30，iPhone 17 Pro Max）
- 前置成果：TT-AVA-03（库里 Web 程序姿势与取球时间轴）、TT-AVA-04（写实 star30 实战动作验收卡，四关键帧坐标与时序）、TT-AVA-05（第一人称裁切与手球参考，腕→球心 0.222m）、TT-AVA-02（首发投篮动作验收卡，Unity 程序对照表）
