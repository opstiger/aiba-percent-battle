# TT-AVA-03 · 库里 Web 程序姿势与取球时间轴

接续 TT-AVA-01 / TT-AVA-02。按冻结网页 `71d3509` 记录库里（30 号）从球架取球、接球、下蹲、蹬地、离手、随挥到落地摆臂的实际函数、时间点与鞋底约束。只做动作参考资料，不改动作实现。

- **任务**：TT-AVA-03 · 库里 Web 程序姿势与取球时间轴（总表 `docs/migration/IOS-G5-TASKS-AND-COMMITS.zh-CN.md`）
- **执行**：Muse (tt)
- **参考版本**：冻结网页 `71d3509`（v2.49.16，`ios-version/` 副本）；默认动作模式 `release-feet`（无 `?shotAnim` 参数时的缺省值）
- **实际署名**：Agent: Muse (tt) / Model: Muse Spark
- **复核**：Codex 对照冻结网页，复算余球开始滚位约 0.420s。取球后半段对 `kb` 做 smoothstep，需先求反函数再换成秒。
- **日期**：2026-12-06

## 0. 主角界定：本卡是写实模型 star30，不是方块版 curry

| 身份 | id | 说明 |
| --- | --- | --- |
| 本卡主角 | `star30` | `30 号 · 勇士`（`src/data/game-config.js` 经 `src/config.js:53`，num 30，r 95）；写实模型 `star30.glb`（`src/lab/tripo-avatar.js:20`），**无 `shotClip`**——投篮全程走程序库，无动捕包可播 |
| 易混淆者 | `curry` | 方块版“斯蒂芬·库里”（`src/config.js:64`），出手 profile `curry`（speed 1.13 / window 1.1 / arc 1.1，`src/config.js:90`）。star30 不走这条：`SHOT_PROFILES` 无 `star30` 键，`shotProfileFor`（`src/config.js:248`）落到默认 profile（speed 1 / window 1 / arc 1，`src/config.js:87`） |

star30 动作风格（`src/config.js:171`，经 `shotStyleFor` 与默认值合并，`src/config.js:212`）：

```js
star30: { flow:1, followHold:.38, releaseArmAngle:52, releaseElbowFlex:17 }
// 其余取默认值：kick 1, lean 0, turn 0, release 0, setPoint 0, drift 0, jump 1, fade 0, hold 0
```

`flow:1` 是关键：下蹲/蹬地/腾空走**真实弹道版**时间曲线（`src/rendering/motion.js:24` `shotCurves` 的 flow 分支 + `src/shot-physics.js` 的 flow 分支），不是按力度条走的旧曲线。默认动作模式是 `release-feet`（`src/rendering/motion.js:402`，无参数缺省；`?shotAnim=tstage` 才切 T 台全上肢版，`?shotAnim=game` 回原版库）——即：上肢/球/物理用游戏原生库，只补离地后的空中踢腿（`isReleaseFeetShotAnimation`，`motion.js:430`）。

## 1. 总时间轴（全明星难度、无湿球、普通三分，ideal 74，蓄力速率 95/s）

时间原点说明：取球段 `t` 从 `startPass` 起；投篮段 `S.t` 从开始蓄力起（`shot-physics.js` 的 `S.t`，蓄力时累计、松手后空中继续走）。`peak` 由 `params()`（`src/shot-physics.js`）算出：`peak = clamp(ideal/rate + .08, .68, 1.24)`。

| 阶段 | 时间 | 关键函数 | 要点 |
| --- | --- | --- | --- |
| 从球架取球 | 取球 `t` 0–0.64s | `startPass` → `updPass`（`motion.js:2110/2189`） | 三拍：伸手触球 0–0.294s → 摘球端回 0.294–0.64s → 余球滚落 0.420s 起 |
| 接球 | 取球 `t` 0–0.64s + 落定缓冲 0.28s | `poseCatchHands`（`motion.js:1806`） | 飞行段迎球帧 + 到手后 0.28s 收敛到胸前持球帧 |
| 下蹲 | 蓄力 `S.t` 0–0.469s | `AIBAShotPhysics.update` flow 分支（`shot-physics.js`） | 蹲到底在 `pushAt` = 0.469s，躯干前倾约 10° |
| 蹬地 | `S.t` 0.469–0.729s | 同上（`riseV = u^3.8`） | 越蹬越快，蹬直即离地；起跳约 0.31m |
| 离手 | 松手输入 `S.t` ≈ 0.859s；球离手 +0.092s ≈ 0.951s | `releaseShotV2` → `completePendingRelease`（`shot-motion.js:687`） | 松手≠球离手：球在松手后 0.092s 才脱手，此时身体距顶点还有 0.028s |
| 随挥 | `followAge` 0–0.985s | `followState`（`shot-motion.js:288`） | 定格 0.38s 后 0.5s 淡出；压腕在球离手后才翻 |
| 落地摆臂 | 落地 `S.t` ≈ 1.219s 起，摆臂 0.48–0.62s | `seedShotTail` / `markShotTailLanded`（`shot-motion.js:63/136`） | 双臂后摆 21–25°；55% 带半步前跳 0.28–0.44m，落地 1–2 步退回 |

## 2. 球架几何（取球的起点）

- 五个架子（`src/data/game-config.js`，`RACKS`）：左底角 (-7.2, 0, -6.15)、左侧 45° (-5.62, 0, -2.38)、弧顶 (0, 0, -0.05)、右侧 45° (5.62, 0, -2.38)、右底角 (7.2, 0, -6.15)。篮筐 `HOOP` (0, 3.05, -8)。
- 架子落位（`src/rendering/props.js:35` `placeRacks`）：沿出手线横向偏 `rackSide × 0.80m`、后撤 0.27m；架体挂在 y = 0.45。库里右手球员，`rackSideFor`（`src/config.js:194`）= +1，架子在球员**左手边**（辅助手一侧，蓄力躯干朝那边打开才顺手）。
- 槽位（`props.js:60` `rackSlotSpec`，无模型细节时用 fallback）：5 格，横向间距 0.30m，槽球心 y = 0.41 → **最低那颗球心 y ≈ 0.86m**。花球（第 5 颗）排最高、最后才拿到。
- 取球终点（`motion.js:2013` `rackHoldPointAt`）：胸前持球点 = 站位 + 朝向 × 0.33m + 侧向 `side × 0.06m`，y = 1.22 + `eyeDip × 0.2` + `jump`。0.33m 是算出来的：躯干半深 0.135m + 球半径 0.16m = 0.295m，留 3.5cm 余量；**起点（低位槽前方 0.33m）与终点同一个前向偏移，球路直线整段停在躯干前面、不穿身体**（该值与 `props.js` 后撤量配对，改一个就要改另一个）。

## 3. 从球架取球：0.64 秒三拍因果链

入口 `readyBall`（`src/gameplay/shots.js:558`）→ `startPass`（`motion.js:2110`）。有球架的点位（`shot.rack != null`，即三分大赛 / 投篮机 / 练习）走取球路；无球架的点位（百分大战 / 绝杀）走传球路（见 §4 末）。取球总时长 `RACK_PICKUP_SECONDS = .64`（`motion.js:1993`），`updPass`（`motion.js:2189`）内三拍严格先后：

| 拍 | 时间（取球 `t`） | 代码 | 画面 |
| --- | --- | --- | --- |
| ① 转身伸手 | 0–0.294s（`k` 0→`HOLD` .46） | `turn = ease01(k/.46)`；`G.pickupTurn = side × 0.56 × turn`；`G.pickupReach = turn` | 身体向球架转约 32°（0.56 rad），双手伸向低位槽；**球 100% 静止在架上，绝不提前飞出或下滑** |
| ② 触球摘球 | `t` = 0.294s（`k` = .46） | `takeRackBall(rack, ballIndex, null, deferRoll=true)`（`props.js`）；`p.mesh.visible = true`；`ballHandSound("pickup")` | 双手触到球才摘球；飞行网格此前一直隐藏 |
| ③ 端回胸前 | 0.294–0.64s（`kb` 0→1） | 球从架上位置 lerp 到胸前持球点，`y += sin(kb·π) × 0.05` | 双手把球端回胸前；`turn` 从 1 回落到 0，身体转回正 |
| 余球滚落 | `kb` ≥ .30（`t` ≈ 0.420s） | `seatRackBalls(rack, nextIndex, true)`（`props.js`） | 底球被端离约一个球径、腾出空间后，上方球才沿斜导轨受重力滚落填格：0.24s 补间，`k^1.85` 加速，滚转角 = 弧长 / 球半径 0.16 |

收尾（`k` = 1，`t` = 0.64s）：`passing` 清除，`G.pickupTurn / G.pickupReach` 归零，`G.passCatch` 进 settling，`G.canShoot = true`，`setHandBall()` 把球挂到投篮手 `ballGrip`，手柄震动 8ms。**取球不走传球人的挥臂和传球音**（`startPass` 内 `pickup` 分支跳过）。

伸手姿势（`motion.js:1774` `applyRackReachPose`，无 IK，按方位算够得着的姿势；`reach` = 0 时一个字不写，不影响投篮帧）：

- 近手臂 `rotation.x` → `IDLE_ARM_X - 0.88`，远手臂 → `IDLE_ARM_X - 0.96`；手臂 `rotation.z` 近侧 `0.18 × s`、远侧 `0.54 × s`；肘 `rotation.x` 近 `-0.18`、远 `-0.22`；双手 `rotation.y` 归零（否则 `poseCatchHands` 留下的四元数会让手够不到球心）。
- 躯干 `g.rotation.x += 0.15 × k`（俯身够向低位槽）；写实皮套层对库里**不另加**弯腰（见 §9：那段只对 nvidia23 / jean 生效）。

下一球衔接（`shots.js:556`）：出手后 `afterPlayerLands(同点 260ms / 换点 200ms)` → 同点直接 `readyBall()`，换点 `walkTo(nxt, readyBall, {overlapPass:true})`（走位与传球重叠，见 §4 末）。

## 4. 接球：迎球帧 + 0.28s 落定缓冲

`poseCatchHands`（`motion.js:1806`），由 `G.passCatch`（`{active, progress, target, settling, settle}`）驱动；取球路与传球路共用同一条链，只换起点与时长。

**飞行段**（`progress` 0→1，即取球的 0–0.64s）：双手从当前姿势 slerp 到迎球帧 `SHOT_CATCH_POSE`（`motion.js:213`）：腕抬到 1.40m（与肩基本同高）、体前 0.59m，掌心正对来球、手指朝上，双掌间距 0.47m。每次接球随机抽一个变体（`CATCH_VARIANTS`：双手 / 双手偏高 / 投篮手抬高 / 辅助手抬高，非主手略低/略高，纯视觉，不影响判定）。手指从松弛态收拢（投篮手 `HAND_FINGER_REST - .16k`，辅助手 `-.10k`）。**腕部绝不重置**：传球常在出手跟随没走完时就开始，重置会一帧抹掉压腕姿势（实测 105°/帧）。

**落定段**（`settling`，`CATCH_SETTLE_SECONDS = .28`，`motion.js:157`）：从迎球帧收敛到胸前持球帧 `SHOT_READY_POSE`（球心体前 (-.13, 1.20, .52)，辅助手掌心贴球另一侧 (.03, 1.17, .55)；腕部四元数与手指曲度直接沿用 `SHOT_SET_POSE`，握球方式从接到球那一刻就定死）。`settle` 到 1 后 `passCatch.active = false`，即持球待机帧。

**传球路对照**（无球架点位）：飞行时长 `passFlightSeconds = clamp(.3 + 距离 × .045, .4, .75)`（`motion.js:1994`）；传球员两拍挥臂 0.46s（0–35% 收球到胸口蓄，35–100% 双臂前送打直，`PASSER_HOLD`）；球弧线 `+sin(k·π) × 0.16/0.32m`；到手时 `ballHandSound("catch")` + 震动 8ms。**取球路没有这两拍挥臂和传球音**。

## 5. 下蹲：0–0.469s，蹲到底立刻反向

真实弹道版（`shot-physics.js` flow 分支，`S.t` 为蓄力累计时间）：

- `dipV = ease((S.t / pushAt)^1.5) × (1 - riseV)`：先慢后快，临蹬地前快速蹲到底；`pushAt` = 0.469s。
- 下肢（`motion.js:1623` `poseGuy`）：`load = dip × (1 - jmp × .86)`；髋 `hipBase = -0.48 × load`，膝 `kneeBase = max(0, 0.98 × load + 0.82 × land - 0.78 × jmp)`（左右腿 ±3–4% 微差）；躯干 `torsoLean = -DIP_LEAN × load`，`DIP_LEAN = 0.175` ≈ **前倾 10°**（实测 load 峰值 1.0）；`P.eyeDip = -0.26 × dip`（眼位下沉 0.26m）；腿根加反向补偿，世界空间大腿/脚底不跟着躯干倒，躯干相对大腿的夹角才是真屈髋。
- 举球同步：`liftV = ease((S.t - (pushAt - .10)) / .28)`，0.369s 开始、0.649s 举到额头（蹬地前半段已举到位，后半段留给伸臂）。`applyShotSetPose`（`motion.js:874`）把双手从胸前持球帧 `SHOT_READY_POSE` 收敛到最高点 `SHOT_SET_POSE`（球心 (-.106, 1.8962, .3201)，投篮手曲度 .28 / 辅助手 .18）；下蹲时双臂随身体轻微沉一下（`-.12 × dip` / `-.20 × dip`，到最高点归零）。

## 6. 蹬地：0.469–0.729s，蹬直即离地

- `riseV = u^3.8`，`u = (S.t - pushAt) / pushT`（`pushT = SHOT_FLOW_PUSH = .26`）：越蹬越快，蹬直那一刻正好离地；再往前是下蹲，蹲到底立刻反向，不停顿。
- 离地时刻 `takeoff = apex - airT` = 0.979 - 0.25 = **0.729s**；腾空是抛物线（`shotFlowJump`，`1-(1-u)²`），离地速度最大、一路减速到顶点。
- 跳高：`P.jump = jmp × 0.55 × 0.56` ≈ **0.31m**（`shot-motion.js:505`，`jumpAmp = 0.55 × flow.height`）。身体顶点 `apex = peak + SHOT_FLOW_LAG(.12)` = **0.979s**，比甜区晚 0.12s——真人是刚离地、还在上升时出手，不是飘到最高点才出手。
- 甜区时刻 `peak` = 0.859s（`clamp(74/95 + .08, .68, 1.24)`）；晚出手判定从 `peak + .08` 起算；自动出手 `auto = land - .07` = 1.149s；落地 `land = peak + .36` = **1.219s**。
- 蹬地途中松手也把这一跳跳完（`shot-physics.js`：`S.airborne = S.t >= pushAt`，已开始蹬地就收不住）；松手后下肢不冻结在松手那一刻，跟着实时值走（`shot-motion.js:459`）。

## 7. 离手：松手输入 0.859s，球离手 0.951s

两个时刻必须分开（本卡“离手”指球离手，与 TT-AVA-02 的 `atRelease` 一致；源码注释里的“离手”常指松手输入）：

| 时刻 | `S.t` / `followAge` | 说明 |
| --- | --- | --- |
| 松手输入（理想） | `S.t` ≈ 0.859s（甜区 `peak`） | 离地后 0.13s、身体顶点前 0.12s；`doRelease` → `beginFollow()`，`followAge` 从 0 计时，同时 `seedShotTail()` |
| 球离手 | `followAge` = `BALL_RELEASE_AT` = 0.092s → `S.t` ≈ 0.951s | `completePendingRelease()`（`shot-motion.js:687`，`followAge >= .092` 才调 `releaseShot`）；球心此刻全程最高；身体距顶点还有 0.028s |
| 伸臂 | `followAge` 0–0.105s（`FOLLOW_EXTEND`） | `extend = ease01(followAge / .105)`；肩肘从松手前姿势连续伸展到 `SHOT_FOLLOW_POSE`：肩仰角按 `releaseArmAngle` 52°、肘保留 `releaseElbowFlex` 17° 弯曲（`motion.js:952`） |
| 压腕 | `followAge` 0.092s 起，0.13s 完成 | `wristK = ease01((age - SHOT_WRIST_SNAP_DELAY) / SHOT_WRIST_SNAP_SECONDS)`（`motion.js:794`）；`SHOT_WRIST_SNAP_DELAY = .092` 与 `BALL_RELEASE_AT` 对齐（`check.js` 有断言）：**球脱手前手腕不动，球一走手腕才翻**；掌心朝地、指尖朝框；右手指放松，辅助手掌心停在出手前一刻的朝向 |

## 8. 随挥：定格 0.38s，0.985s 收完

`followState`（`shot-motion.js:288`）：`follow = extend × (1 - recover)`。

- 库里 `followHold = .38`（`style.followHold`，`config.js:171`）：`recover = ease01((followAge - .105 - .38) / .5)`，`fade = FLOW_FOLLOW_FADE = .5`（`style.flow` 为真时取 flow 版，否则 `.38`）；`recover` 到 1 在 `followAge` ≈ **0.985s**，跟随结束。
- `force`（力度影响伸展幅度，钳在 .86–1.18）：普通球 1，深远球 1.08，超远 1.15。
- 随挥期间球已离手；辅助手自然向球侧打开，随后一起回收。注意：Rack Rush 后几关出手 60ms 后就开始传球，跟随与接球必然重叠——此处是**叠加不是二选一**（`shot-motion.js:615`）：跟随先写收手姿势，`poseCatchHands` 再从本帧已有姿势往迎球帧插值。

## 9. 落地摆臂：落地 1.219s 起，双臂后摆 + 弹性双缓冲

`seedShotTail()` 在出手（`beginFollow`）时已按随机数定好本跳参数（`shot-motion.js:63`，不是逐帧随机）：

- 摆臂：`armDur` 0.48–0.62s；投篮臂后摆 21–25°、辅助臂约 20–24°（各减约 1°）；`armRoll` ±0.04 rad。启动条件：已落地 **且**（`follow.recover ≥ .48` 或跟随已结束）——即“鞋子触地后，先把手放下来，再开始摆臂”。
- 摆动曲线：阻尼正弦 `shootingArmSwing = dampedSwing(1.38, 1.90)`、`guideArmSwing = dampedSwing(1.32, 2.05)`（`shot-motion.js:42`）；`u` 0–.84 上升、.84–1 淡出；肘部在摆过髋部时松开 78%（`elbows.rotation.x ×= 1 - .78 × relax`），读成放松的摆臂而非僵直甩动。
- 约 55% 的跳投带半步前跳：`sweepDist` 0.28–0.44m，起跳顺势往前飘，落地后走 1–2 个短倒步退回原位（`beginShotRecovery`：梯形速度，加速 2.2 / 减速 2.8 / 峰速 0.68 m/s；距离 > 0.24m 走 2 步，否则 1 步；`shotTail.recoverySteps`）。
- 落地弹性双缓冲（`springT`，`springDur` 0.72–0.90s，频率 11.4–14.0）：三段正弦叠加（0.85 / 0.52 / 0.24 三档衰减），脚腕/膝盖像弹簧轻弹两下再站稳；`landT = 0.3`；`landingImpact = clamp(跳高 / .55, .42, 1)`。
- 落地判定：`markShotTailLanded()`（`shot-motion.js:136`）在 `phys.justLanded` 时调；无物理落地信号时按 `followAge > 0.18`（有前跳）/ `> 0.22`（原地）兜底。

空中脚（`release-feet` 模式，`updateReleaseFeet`，`shot-motion.js:339`）：

- 踢腿从离地那一刻开始（`jmp ≥ .02`），到最高点角度最大，下落收回约四成，落地交给落地姿势。`kickWeight` 上限 `.62`（`RELEASE_FEET_KICK_WEIGHT`），与球离手同一拍起算（`RELEASE_FEET_KICK_BLEND = BALL_RELEASE_AT = .092`）。
- 踢腿幅度：左腿髋 -0.34 / 膝 -0.16 / 踝 +0.18，右腿 +0.05 / +0.03 / +0.04（`motion.js:679` `RELEASE_FEET_AIR_ACCENT`）；库里 `kick` 倍率 1（默认值，无个人加成）。
- 落地交接：`landBlend` 0.18s 淡入落地姿势 → 保持 0.18s → 0.28s 恢复（`RELEASE_FEET_LAND_BLEND / LAND_HOLD / RECOVER`）。

## 10. 鞋底总则：库里没有蒙皮鞋底解算，全靠程序层

- **库里没有 `groundedSole`**：`tripo-avatar.js:325` 只给 nvidia23 / jean / 体-only 包（`shotClipBodyOnly`）算蒙皮极值鞋底；star30 无 `shotClip`，不在其中。鞋底贴地由程序层兜底：`poseFootBottomY`（`motion.js:48`，大腿 0.34 + 小腿 0.32，取脚掌/脚趾两点中更低的一点做接地补偿，避免脚尖抬起时整个人被托高）+ `poseGuy` 每帧反推躯干高度（`POSE_STAND_FOOT_Y - footY`）。
- 空中脚掌下垂（`JUMP_FOOT_HANG = .52`，`motion.js:1621`）：只改视觉朝向，接地解算与躯干高度不动（放在 `footY` 解算之后，否则会顶高身体、撞上 `check.js` 锁到毫米的球心断言）。
- 落地：前脚掌先承接再回全脚掌（`LAND_FOOT_PITCH = .10`，`motion.js:1617`）；`setFootRoll` 左右脚 (-.035/.11) / (-.026/.07)；弹簧缓冲时腿/膝/踝叠加（`shot-motion.js:636`：腿 -.15/-.14、膝 +.32/+.30、踝 -.16/-.15，`g.y -= springBounce × .036`）。
- 空中踢腿时根节点不补差值（`motion.js:712` `applyReleaseFeetPose`）：离地面最后 12cm（`RELEASE_FEET_GROUND_BAND`）和落地后的 `landBlend` 里渐入，脚掌踩回地面、不穿地。
- 走位之间（换架）：`poseRunCycle`（`motion.js:1345`），步频按实际位移推进（脚不打滑）；取球/接球时上肢被 `poseCatchHands` + `applyRackReachPose` 覆盖，形成“转身收步同时迎球”。

## 11. 写实皮套层对库里的影响（只读结论）

`src/lab/tripo-avatar.js` 对 star30 的处理（`state.modelId === "star30"`）：

- **无动捕包**：`MODELS.star30` 无 `shotClip` 字段（`:20`），`shotClipFile` 为空（`:888`），跳过 `:1063` 的全身包分支——投篮动作 100% 程序（与 jean / nvidia23 / star1 / star15 / star3 都不同，那五人有包可播）。
- **空中躯干微调**（`SHOT_AIR.star30`，`:79`）：髋 .10 / 胸 .15 / 前倾 .055 / 侧滚 .025——五人之外的最小一档（对标 star1 的 .10/.17/.083/.021；nvidia23 / jean 约两倍）。起跳先开髋、胸肩稍后到位（`:801`）；落地平滑卸掉。
- **无 `kneeDrive`**：`:1104` 只对 nvidia23 在蓄力/待出手时算骨盆下沉；库里没有。
- **取球时皮套不另加弯腰**：`:1300` 的架前屈髋分支（骨盆前移 .105、前倾 .58 rad、沉降 .17）只对 nvidia23 / jean 生效；库里取球的俯身只有程序层的 `g.rotation.x += 0.15 × k`（`motion.js:1801`）。
- **落地点**：皮套层落地后把收势平滑交棒给 `shot-motion` 的自然随机后摆与弹性缓冲（`tailFade` 自 `timeAfterRelease` 0.44s 起，`:1066`）——与 §9 的摆臂是同一条链，不是两套。

## 12. Unity 对照简注

- Unity 侧投篮六阶段（蓄力/举球/离手/跟随/落地）的程序值已在 TT-AVA-02 的“程序对照”表中（`AvatarShotMotionController.cs`，606 行；训练馆出手后 0–0.28s 跟随、0.28–0.68s 落地；Last Shot：age < 0.14 离手、< 0.42 跟随、< 0.82 落地）。本卡不再重复。
- **Unity 侧目前没有取球对照物**：球架几何任务 QD-09（`CurryPreviewRackGeometry.cs`）仍待领；PREVIEW-POSE（库里实战姿势/镜头/球比例/接触影）是 Codex 的任务。Unity 画面验收取球段时，以本卡 §2–§4 的 Web 值为准，不要拿 Unity 训练馆现有画面反推。
- ISSUE-01 未解：Unity 三段投篮包零调用，本卡是 Web 参考，Unity 画面验收须等 AGY 接线后在 CharacterLab / TrainingGym 实测。

## 附录：Rack Rush 补球时间轴（同一模式的另一条架上线）

三分大赛之外的 Rack Rush 模式里，架子空了由传球助手（`passer`，`src/lab/passer-avatar.js`）从回收车补球——不是射手取球，是**补货**，但共用同一套架子坐标（`src/modes/rack-rush.js:155` `tickRackRushSupply`）：

| 段 | `feed.t` | 动作 |
| --- | --- | --- |
| 助手走回站位 | 0–0.27s | `moveFeet` 从出发点走到 `station`；球从回收车托向取球点（`tray` 0.02–0.22），助手放松量 `relax` 1→0（0.20–0.40s） |
| 取球上胸 | 0.40–0.57s | 球从取球点（y = 1.005）收到胸前中心（局部 (0, 1.16, .265)） |
| 搬运到位 | 0.57–0.95s | 助手走到架边站位（`stand`，槽外侧 0.405m） |
| 放入槽位 | 0.95–1.22s | 球从胸前下放到目标槽，带 `sin(π·lower) × 0.045m` 小弧线；随后 `retract` 0.23s 收势 |
| 触发条件 | — | 架上余球 ≤ 3 颗时启动；射手正在取球（`pickup && !rackRolled`）时等待，不抢格 |

节奏配合（`shots.js:546`）：`supply.readyIn = max(.06, feed - expectedCharge - .64)`，即补球要赶在射手蓄力结束前 0.64s（一个取球时长）就位。投出后的球 1.7s 内沿地面滚回回收车（`queueRackRushReturn` / `moveRushReturns`），再进补货队列。

## 待确认项

1. **“正式对局”的模式口径**：本卡按有球架的正式玩法（三分大赛 contest / 投篮机 rackrush / 练习）取数；百分大战 / 绝杀时刻无球架、走传球路（同条接球链，见 §4 末）。若 Codex 指的“正式对局”特指 Last Shot 5v5，请说明——那条线没有取球段，只有传球接球 + 同一套投篮七阶段。
2. **未目视验证**：本卡全部数值为静态代码 + 常数验算（`peak` / `takeoff` / `apex` / `land` 由 `shot-physics.js` 的 `params()` 按全明星难度、ideal 74、速率 95 手算；取球三拍由 `updPass` 的 `HOLD` / `ROLL_KB` / `RACK_PICKUP_SECONDS` 直接读出）。tt 未观察任何实机画面；时间点是代码时序，不是实测录像。
3. **模型细节 fallback**：槽位几何用 `rackSlotSpec` 的 fallback（5 格 / 间距 0.30m / 槽球心 y 0.41）；若 `AIBAModelDetail.rackSlotLocal` 已启用，以模型细节为准（`props.js:56`）。

## 参考来源

- 冻结网页 `71d3509`：`src/data/game-config.js`（`RACKS` / `IDEAL` 74 / `COURT` / `HOOP`）、`src/config.js`（`DIFFS` fill 80/95/110；`CLASSIC_LEGENDS` :53/64；`SHOT_PROFILES` :88；`SHOT_STYLES` :171 star30；`shotStyleFor` :212；`shotProfileFor` :248；`rackSideFor` :194；`RACK_RUSH_LEVELS`）
- 取球/接球：`src/rendering/motion.js`（`RACK_PICKUP_SECONDS` :1993；`passFlightSeconds` :1995；`rackHoldPointAt` :2013；`rackPickupSource` :2080；`startPass` :2110；`updPass` :2189；`applyRackReachPose` :1774；`poseCatchHands` :1806；`SHOT_CATCH_POSE` :213；`SHOT_READY_POSE` :193；`SHOT_SET_POSE` :168；`SHOT_FOLLOW_POSE` :236；`CATCH_SETTLE_SECONDS` :157；`poseGuy` :1623；`poseFootBottomY` :48；`applyReleaseFeetPose` :688；`shotCurves` :22；`tstageMotionClip` :382；`readShotAnimationMode` :402）、`src/rendering/props.js`（`placeRacks` :35；`rackSlotSpec` :56；`rackSlotWorld` :62；`seatRackBalls` :150；`takeRackBall` :183；`refillRackBalls` :196）、`src/gameplay/shots.js`（`readyBall` :558；`afterPlayerLands` :249；`next` 衔接 :556；`readyIn` :546）
- 投篮时序：`src/shot-motion.js`（`BALL_RELEASE_AT` :30；`FOLLOW_EXTEND/HOLD/FADE` :30；`dampedSwing` :36；`shotTail` :44；`seedShotTail` :63；`beginShotRecovery` :89；`markShotTailLanded` :136；`updateShotCycle` :323；`updateReleaseFeet` :339；`followState` :288；`updPoseV2` :443，取球/接球叠加 :593/617/653/657/680）、`src/shot-physics.js`（`params` :8；`update` flow 分支；`releasePower`）
- 库里模型：`src/lab/tripo-avatar.js`（`MODELS` :14，star30 :20；`SHOT_AIR` :79；`groundedSole` :325；`SHOT_AIR` 应用 :801；`shotClip` 判定 :888；全身包分支 :1063；`tailFade` :1066；架前屈髋仅 nvidia23/jean :1300）
- 补球：`src/modes/rack-rush.js`（`prepareRackRushSupply` :41；`tickRackRushSupply` :155；`queueRackRushReturn` :123；`moveRushReturns` :138）
- 前置成果：TT-AVA-01（五名球员映射表）、TT-AVA-02（首发投篮动作验收卡，Unity 程序对照表）
