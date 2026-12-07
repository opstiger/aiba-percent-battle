# TT-AVA-04 · 写实 star30 实战动作验收卡

接续 TT-AVA-02 / TT-AVA-03。按迁移总表（`docs/migration/IOS-G5-TASKS-AND-COMMITS.zh-CN.md`）补写实 `star30` 的四个 Web 关键帧坐标和时序，明确 `star30` 与方块版 `curry` 的蓄力档案。只交参考数据和出处，不改动作实现。

- **任务**：TT-AVA-04 · 写实 star30 实战动作验收卡（总表「库里复古馆实战收口」）
- **执行**：Muse (tt)
- **参考版本**：冻结网页 `71d3509`（v2.49.16，`ios-version/` 副本）；默认动作模式 `release-feet`
- **实际署名**：Agent: Muse (tt) / Model: Muse Spark
- **日期**：2026-12-06
- **TT-AVA-03 保留署名**：`docs/migration/TT-AVA-03-CURRY-LIVE-POSE.zh-CN.md` 仍为 Muse (tt) / Muse Spark，本卡为独立交付，不改动其原文；但本卡第 7 节订正 TT-AVA-03 的两处数值（落地 1.219→1.229s、余球滚落 0.398→0.420s），以本卡为准。

## 0. 名义条件与坐标口径

- **名义条件**：全明星难度（`DIFFS.normal`，fill 95）、ideal 74、干球（wetness 0）、普通三分、弧顶站位 `(0, 0, -0.05)`、理想力度（power = ideal）、swish 命中。时间原点：投篮段 `S.t` 从开始蓄力起（`shot-physics.js` 的 `S.t`）；`followAge` 从松手输入起。
- **四关键帧定义**（与 TT-AVA-02 同一套）：举球 `setPoint`（举球到位，`liftV`=1）、离手 `release`（球离手，`followAge`=`BALL_RELEASE_AT`）、跟随 `apex`（身体顶点）、落地 `land`（触地后第 1 帧，`lk`≈0.17）。
- **坐标系**：关节点坐标为 **g-local**——球员根节点 `g` 的局部坐标，x 负向 = 投篮手（右手）一侧，z 正向 = 面朝方向，y 向上；原点高度为根节点站立高度（站立时 `g.y`=0，地面 y=0）。球心世界坐标按弧顶名义站位换算（面朝篮筐，世界 -z 向）。
- **角度口径**（与 TT-AVA-02 一致）：臂/前臂 = 抬升角（`asin y`）；肘/腕/膝 = 两段方向的几何夹角；脊柱 = |躯干前倾角|；髋屈 = 腿节点转角（`legNode`，已含躯干反向补偿）。

## 1. 四关键帧时序总表

| 关键帧 | `S.t` | `followAge` | dip / lift / rise / jmp | 状态 |
| --- | --- | --- | --- | --- |
| 举球 setPoint | 0.649s | — | 0.753 / 1 / 0.247 / 0 | 举球到位（`liftV`=1），仍在蹬地前半段；未离地 |
| 离手 release | 0.951s | 0.092s | 0 / 1 / 1 / 0.988 | 球离手；松手输入在 0.859s（甜区 `peak`），球 0.092s 后才脱手 |
| 跟随 apex | 0.979s | 0.120s | 0 / 1 / 1 / 1 | 身体顶点；压腕刚开始（`wristK`≈0.12），随挥未收 |
| 落地 land | 1.229s | 0.370s | 0 / 1 / 1 / 0 | 触地后第 1 帧（`lk`=sin(π/180)≈0.17）；随挥仍全展（`recover`=0），摆臂尚未启动 |

时序推导（`src/shot-physics.js` flow 分支，`SHOT_FLOW_PUSH`=.26 / `POW`=3.8 / `AIR`=.25 / `LAG`=.12 / `HEIGHT`=.56，`motion.js:20`）：`peak`=74/95+.08=0.859s；`apex`=peak+.12=0.979s；`takeoff`=apex-.25=0.729s；`pushAt`=takeoff-.26=0.469s；`land`=apex+.25=**1.229s**（见第 7 节订正 ①）；`auto`=1.149s。举球到位 `liftV`=1 在 `S.t`=(0.469-.10)+.28=0.649s；压腕完成在 `followAge`=0.092+0.13=0.222s（`S.t`≈1.081s）；随挥收完在 `followAge`=0.105+0.38+0.5=0.985s（`S.t`≈1.844s）。

## 2. 四关键帧关节角（度）

| 关键帧 | 投篮臂 臂/前臂/肘/腕 | 辅助臂 臂/前臂/肘/腕 | 脊柱 | 膝 左/右 | 髋屈 左/右 |
| --- | --- | --- | --- | --- | --- |
| 举球 setPoint | 19.2 / 76.7 / 69.6 / 78.8 | 33.9 / 67.7 / 35.5 / 26.4 | 7.5 | 47.0 / 47.0 | 24.6 / 19.1 |
| 离手 release | 44.6 / 62.3 / 18.0 / 101.0 | 29.4 / 64.6 / 35.1 / 31.1 | 1.7 | 0.1 / 6.4 | 25.0 / 1.0 |
| 跟随 apex | 46.0 / 63.0 / 17.0 / 81.7 | 29.7 / 65.2 / 35.5 / 30.7 | 1.7 | 0.1 / 6.4 | 25.0 / 1.0 |
| 落地 land | 43.5 / 60.5 / 17.0 / 61.3 | 27.2 / 62.7 / 35.5 / 30.7 | 0.8 | 4.1 / 9.4 | 22.2 / 3.9 |

读法：

- **离手肘 18°**：`releaseElbowFlex`=17° 的直接结果（`applyShotFollowThroughPose`，`motion.js:952`，按 `releaseArmAngle` 52° + 肘保留 17° 解算伸臂终点）；跟随/落地肘稳定在 17°。不要拿 TT-AVA-02 程序列的离手肘 5° 卡库里——那是 Unity 通用程序值，不是 Web star30 值。
- **离手腕 101°**：球离手瞬间压腕尚未开始（`wristK`=0，`SHOT_WRIST_SNAP_DELAY`=.092 与 `BALL_RELEASE_AT` 对齐）；腕角从离手 101° → 顶点 81.7°（`wristK`≈0.12）→ 落地 61.3°（`wristK`=1，压腕完成）。验收压腕不要只看离手帧。
- **举球膝 47°/47°**：下蹲峰值 `load`≈0.75（`dip`=0.753），髋 `hipBase`=-0.48×`load`，膝 `kneeBase`=0.98×`load`，再向 tstage `ready_pose1` 渐入（`READY_LOWER_*_BLEND`=.72/.45/.35）。
- **离手/顶点膝 0.1°/6.4°、髋屈 25.0°/1.0°**：`release-feet` 空中踢腿（`kickWeight`=.62 封顶，`shot-motion.js:149`）：左腿前送（`RELEASE_FEET_AIR_ACCENT` 髋 -0.34 / 膝 -0.16 / 踝 +0.18）+ tstage `shot_release` 下肢目标；右腿近乎伸直。落地帧踢腿权重已按下落收回约四成（`kickWeight`=.62×(1-.24)=.47）。
- **脊柱**：举球前倾 7.5°（`torsoLean`=-`DIP_LEAN`×`load`，`DIP_LEAN`=.175）；离手/顶点回正到 1.7°（`-0.03×jmp`）；落地 0.8°（`+0.08×land`）。star30 无 `lean` 个人加成（默认 0）。

## 3. 四关键帧相对关节点坐标（g-local，米）

### 3.1 举球 setPoint（`S.t`=0.649s）

| 关节 | x | y | z |
| --- | --- | --- | --- |
| 投篮肩 | -0.285 | 1.360 | 0.000 |
| 投篮肘 | -0.253 | 1.427 | 0.322 |
| 投篮腕 | -0.190 | 1.694 | 0.360 |
| 投篮握点 grip | -0.106 | 1.896 | 0.320 |
| 辅助肩 | 0.314 | 1.360 | 0.000 |
| 辅助肘 | 0.187 | 1.500 | 0.240 |
| 辅助腕 | 0.099 | 1.772 | 0.353 |
| 辅助握点 grip | -0.102 | 1.846 | 0.293 |
| 左髋 / 左膝 / 左踝 | -0.125 / -0.125 / -0.125 | 0.780 / 0.492 / 0.183 | 0.000 / 0.181 / 0.098 |
| 右髋 / 右膝 / 右踝 | 0.125 / 0.125 / 0.125 | 0.780 / 0.476 / 0.176 | 0.000 / 0.152 / 0.041 |

### 3.2 离手 release（`S.t`=0.951s，球离手瞬间）

| 关节 | x | y | z |
| --- | --- | --- | --- |
| 投篮肩 | -0.285 | 1.360 | 0.000 |
| 投篮肘 | -0.284 | 1.585 | 0.242 |
| 投篮腕 | -0.272 | 1.826 | 0.377 |
| 投篮握点 grip | -0.188 | 2.029 | 0.338 |
| 辅助肩 | 0.314 | 1.360 | 0.000 |
| 辅助肘 | 0.297 | 1.502 | 0.270 |
| 辅助腕 | 0.284 | 1.776 | 0.410 |
| 辅助握点 grip | 0.082 | 1.850 | 0.350 |
| 左髋 / 左膝 / 左踝 | -0.125 / -0.125 / -0.125 | 0.780 / 0.476 / 0.191 | 0.000 / 0.153 / 0.297 |
| 右髋 / 右膝 / 右踝 | 0.125 / 0.125 / 0.125 | 0.780 / 0.440 / 0.121 | 0.000 / 0.016 / -0.004 |

### 3.3 跟随 apex（`S.t`=0.979s，身体顶点）

| 关节 | x | y | z |
| --- | --- | --- | --- |
| 投篮肩 | -0.285 | 1.360 | 0.000 |
| 投篮肘 | -0.285 | 1.591 | 0.237 |
| 投篮腕 | -0.285 | 1.833 | 0.370 |
| 投篮握点 grip | -0.203 | 2.038 | 0.403 |
| 辅助肩 | 0.314 | 1.360 | 0.000 |
| 辅助肘 | 0.302 | 1.503 | 0.269 |
| 辅助腕 | 0.292 | 1.779 | 0.406 |
| 辅助握点 grip | 0.090 | 1.852 | 0.346 |
| 左髋 / 左膝 / 左踝 | -0.125 / -0.125 / -0.125 | 0.780 / 0.476 / 0.191 | 0.000 / 0.153 / 0.297 |
| 右髋 / 右膝 / 右踝 | 0.125 / 0.125 / 0.125 | 0.780 / 0.440 / 0.121 | 0.000 / 0.016 / -0.004 |

### 3.4 落地 land（`S.t`=1.229s，触地后第 1 帧）

| 关节 | x | y | z |
| --- | --- | --- | --- |
| 投篮肩 | -0.285 | 1.360 | 0.000 |
| 投篮肘 | -0.285 | 1.591 | 0.237 |
| 投篮腕 | -0.285 | 1.833 | 0.370 |
| 投篮握点 grip | -0.273 | 1.640 | 0.479 |
| 辅助肩 | 0.314 | 1.360 | 0.000 |
| 辅助肘 | 0.302 | 1.503 | 0.269 |
| 辅助腕 | 0.292 | 1.779 | 0.406 |
| 辅助握点 grip | 0.090 | 1.852 | 0.346 |
| 左髋 / 左膝 / 左踝 | -0.125 / -0.125 / -0.125 | 0.780 / 0.463 / 0.158 | 0.000 / 0.124 / 0.219 |
| 右髋 / 右膝 / 右踝 | 0.125 / 0.125 / 0.125 | 0.780 / 0.441 / 0.122 | 0.000 / 0.019 / -0.016 |

注意：落地瞬间双臂仍在随挥全展姿势（`recover`=0，见 §1）；落地摆臂在 `follow.recover`≥0.48 后才启动（`followAge`≈0.72s，`S.t`≈1.58s），摆臂 0.48–0.62s、投篮臂后摆 21–25°（TT-AVA-03 §9），不是落地帧的姿势。落地帧握点 y=1.64 低于顶点帧 2.04，是压腕完成（`wristK`=1）后握点锚点随掌面下翻所致——此时球早已离手，不要把该握点读成球心。

## 4. 球心与出手时点

| 关键帧 | 球心 g-local | 球心世界（弧顶名义） | 说明 |
| --- | --- | --- | --- |
| 举球 setPoint | (-0.106, 1.896, 0.320) | (0.106, 1.868, -0.118) | = `SHOT_SET_BALL`（`motion.js:166`），验证见 §8 |
| 离手 release | (-0.188, 2.029, 0.338) | (0.188, 2.357, -0.328) | 出手点 `p0`；球心此刻全程最高（松手后 0.092s） |
| 跟随 apex | 飞行中，见下 | (0.184, 2.543, -0.497) | 飞行 0.028s；手握点 (-0.203, 2.038, 0.403) g-local |
| 落地 land | 飞行中，见下 | (0.147, 3.863, -2.003) | 飞行 0.278s；手握点 (-0.273, 1.640, 0.479) g-local |

**出手时点**：松手输入 `S.t`≈0.859s（甜区 `peak`，离地后 0.13s、身体顶点前 0.12s）；球离手 `S.t`≈0.951s（`followAge`=`BALL_RELEASE_AT`=0.092s，`shot-motion.js:687`，`completePendingRelease`）；身体距顶点还有 0.028s。松手≠球离手。

**飞行参数**（名义 swish，`src/gameplay/shots.js:466-482`）：`tf`=`shotFlightTime`(0.78+`dist`×0.062)=1.273s（`dist`=7.95m，`arc`=1 不缩放）；初速 `v0`=(-0.148, 6.782, -6.027) m/s；弹道 `pos`=`p0`+`v0`·t-4.9·t²（y 向）。swish 落点在篮筐附近 ±0.03m 随机（`depth`/`lat`），本卡取篮筐中心 `HOOP`(0, 3.05, -8) 为名义值。

## 5. 鞋底

| 关键帧 | 根节点 `g.y` | `P.jump` | 解析鞋底高（世界 y） | 脚底状态 |
| --- | --- | --- | --- | --- |
| 举球 setPoint | -0.054 | 0 | 0.015 | 全脚掌着地，下蹲压低 5.4cm |
| 离手 release | 0.319 | 0.304 | 0.265 | 空中；脚掌下垂 `hang`≈0.51 rad（`JUMP_FOOT_HANG`=.52×`jmp`） |
| 跟随 apex | 0.323 | 0.308 | 0.268 | 空中最高点；踢腿权重仍为 .62 |
| 落地 land | 0.008 | 0 | 0.015 | 触地后第 1 帧；前脚掌承接（`LAND_FOOT_PITCH`=.10，左右脚 roll (-.035/.11)/(-.026/.07)） |

- **库里没有蒙皮鞋底解算**：`groundedSole`（`tripo-avatar.js:325`）只对 nvidia23 / jean / 体-only 包生效；star30 无 `shotClip`，鞋底全靠程序层 `poseFootBottomY`（`motion.js:48`，大腿 0.34 + 小腿 0.32，取脚掌/脚趾两点中更低的一点）+ `poseGuy` 每帧反推躯干高度。表中「解析鞋底高」即该公式值（站立基准 `POSE_STAND_FOOT_Y`=0.0150）；真实鞋底因圆角鞋头/脚趾关节可能比公式值略低，Unity 验收以鞋底网格实测为准，不要只对公式值。
- **空中脚掌下垂只改视觉朝向**：`hang` 写在 `footY` 解算之后（`motion.js:1721`），不顶高身体、不影响 `g.y`；落地交接在离地最后 12cm（`RELEASE_FEET_GROUND_BAND`）与 `landBlend` 里渐入。
- **落地弹簧**：`landT`=0.3s，`lk`=sin((0.3-`landT`)/0.3×π)，峰值 1.0 在落地后 0.15s；`springT` 0.72–0.90s 三段正弦叠加（0.85/0.52/0.24 三档衰减），腿/膝/踝叠加量见 TT-AVA-03 §9。

## 6. star30 与方块版 curry 的蓄力档案对照

两人不是同一套出手档案：`star30` 走写实模型默认 profile + flow 真实弹道；方块版 `curry`（`src/config.js:64`）走 `curry` profile + 非 flow 旧曲线。不要把 curry 的节奏套到 star30 身上。

### 6.1 玩法档案 `SHOT_PROFILES`（管甜区/蓄力速度/弧线）

| 项 | star30（写实） | curry（方块版） |
| --- | --- | --- |
| profile | 默认（`DEFAULT_SHOT_PROFILE`：speed 1 / window 1 / arc 1，`config.js:87`） | `curry`（speed 1.13 / window 1.1 / arc 1.1，「极速出手 · 高弧快射」，`config.js:90`） |
| 蓄力速率 `rate`（干球/全明星） | 95/s（`DIFFS.normal.fill`×1） | 107.35/s（95×1.13，`playerChargeRate`，`game-config.js:118`） |
| 甜区时刻 `peak` | 0.859s | 0.769s（快 0.09s） |
| 甜区宽度 | 5.5（`DIFFS.normal.zone`×1） | 6.05（×1.1） |
| 飞行时间系数 | ×1.0 | ×1.1（非深远球；深远球 ×1.072） |
| 物理分支 | flow 真实弹道（时间曲线） | 非 flow（力度条曲线 `shotCurves` 旧分支） |
| 离地 / 落地 | 0.729s / 1.229s | 0.549s / 1.129s（`peak`-0.22 / `peak`+0.36） |
| 自动出手 `auto` | 1.149s | 1.059s |

### 6.2 动作风格 `SHOT_STYLES`（只管外观，不改命中）

| 项 | star30（写实） | curry（方块版） |
| --- | --- | --- |
| `flow` | 1（真实弹道版时间曲线） | 无（按力度条走旧曲线） |
| `followHold` / 随挥 | .38s 定格，fade .5s（`FLOW_FOLLOW_FADE`）；随挥收完 `S.t`≈1.844s | 无 `followHold`：`FOLLOW_HOLD` .24s / `FOLLOW_FADE` .38s，随挥收完 `S.t`≈1.494s；另有 spine 层 `hold` .35s（渲染叠加，见下） |
| `releaseArmAngle` / `releaseElbowFlex` | 52° / 17°（伸臂终点按此解算，`motion.js:952`） | 无（跟随臂直接取 `SHOT_FOLLOW_POSE` 四元数，不经过 52°/17° 解算） |
| `kick` 踢腿倍数 | 1（默认） | 0.15（几乎不踢） |
| `turn` 侧身 | 0 | 0.05 rad（≈2.9°，向非投篮手一侧） |
| `release` 持球点高度偏移 | 0 | -0.01m |
| `setPoint` 段式 | 0 | -0.06（一段式，抬球与起跳连贯） |
| `drift` 出手后前后位移 | 0 | +0.05m（向篮筐） |
| `jump` / `fade` / `hold`（spine 层渲染叠加，不碰 `check.js` 锁定的姿势计算） | 1 / 0 / 0（默认） | 0.85 / 0 / 0.35（起跳高度 ×0.85，随挥定格 .35s） |
| `lean` 后仰 | 0 | 0 |
| `wristLimit` | 无 | 无（`relaxShotWrist` 两人都不触发） |
| 体型 `BODY_PROFILES` | 默认（h 1 / w 1） | h .97 / w .96 |

**根本差异一句话**：star30 的下蹲/蹬地/腾空按**时间**走（`shot-physics.js` flow 分支，`pushAt`/`takeoff`/`apex` 全是时刻），curry 按**力度条**走（`shotCurves` 非 flow 分支，`ph`=`power`/ideal）。两者甜区时刻、离地时刻、随挥长度全都不一样；Unity 验收 star30 必须用本卡的时间轴，不要拿方块版 curry 的节奏卡他。

## 7. 余球滚落时点复算（`smoothstep(kb)`=.30）

`updPass`（`motion.js:2189`）取球后半段：`kb`=`ease01`((k-.46)/.54)，`k`=`t`/0.64；`ROLL_KB`=.30，`kb`≥.30 时 `seatRackBalls` 触发余球滚落。`ease01` 即 smoothstep（t²(3-2t)），求反函数再换成秒：

- smoothstep⁻¹(0.30)≈0.3633 → `k`=.46+.54×0.3633=0.6562 → **t≈0.420s**。
- 线性换算（不做 smoothstep）会得到 0.398s，是错的：`kb` 本身就是 ease 后的值，阈值比较发生在 ease 之后。

**结论：余球开始滚落为取球 `t`≈0.420s**，与 Codex 复核（约 0.420s）一致。TT-AVA-03 文档正文已是 0.420s；收件箱 TT-AVA-03 结果节里的「0.398s 余球才滚落填格」是线性换算旧值，以本卡 0.420s 为准。

## 8. 对 TT-AVA-03 的两处订正

1. **落地时刻 1.219s → 1.229s**。TT-AVA-03 §6 写「落地 `land` = `peak` + .36 = 1.219s」，那是 `params()` 的非 flow 值 `p.land`；flow 分支实际用 `land`=`apex`+`airT`=0.979+0.25=**1.229s**（`shot-physics.js`：`const land=flow?apex+airT:p.land`），`justLanded` 也按 1.229s 触发。`auto`=1.149s 不变（`params` 的 `auto`=`p.land`-.07，与 flow 无关）。本卡四关键帧的落地帧按 1.229s 取数。
2. **余球滚落 0.398s → 0.420s**（见第 7 节，smoothstep 反函数复算）。

## 9. Unity 对照简注

- Unity 侧投篮六阶段程序值见 TT-AVA-02「程序对照」表（`AvatarShotMotionController.cs`，606 行）。与本卡 Web star30 值对照（同角度口径）：
  - 离手：Unity 臂 57°/前臂 57°/肘 5°/腕 72°；Web star30 臂 44.6°/前臂 62.3°/**肘 18.0°**/腕 101.0°。最大差在肘（Unity 通用程序几乎伸直，Web 保留 17° 弯曲）与腕（Web 离手瞬间尚未压腕）。
  - 跟随：Unity 臂 48°/前臂 46°/肘 8°/腕 65°；Web star30 顶点帧 臂 46.0°/前臂 63.0°/肘 17.0°/腕 81.7°，落地帧腕 61.3°（压腕完成）。Unity 跟随腕 65° 接近 Web 落地帧，不接近顶点帧——验收压腕完成度看落地帧，不要看顶点帧。
- **Unity 侧目前没有取球对照物**：球架几何任务 QD-09（`CurryPreviewRackGeometry.cs`）仍待领；PREVIEW-POSE 是 Codex 的任务。取球段验收以 TT-AVA-03 §2–§4 的 Web 值为准，不要拿 Unity 训练馆现有画面反推。
- ISSUE-01 未解：Unity 三段投篮包零调用，本卡是 Web 参考，Unity 画面验收须等 AGY 接线后在 CharacterLab / TrainingGym 实测。

## 10. 叠加层说明（不进关键帧主表）

- **写实皮套层 `SHOT_AIR.star30`**（`tripo-avatar.js:79`）：髋 .10 / 胸 .15 / 前倾 .055 / 侧滚 .025——五人之外的最小一档；起跳先开髋、胸肩稍后到位（`:801`），落地平滑卸掉。主表是程序层基线值；皮套层在渲染时叠加小幅躯干旋转，不改变本卡的关节角口径。
- **spine 层签名**（`config.js` 注释）：`jump`/`fade`/`hold` 由 `spine-layer.js` 在渲染时叠加，不碰 `check.js` 锁定的姿势计算。star30 三项均为默认值（1/0/0），无叠加。
- **球心锁定**：`check.js` 把出手各阶段球心锁到毫米级；本卡球心值与锁定常量一致（验证见 §8 方法）。

## 方法与验证

- 关节角与坐标由 `~/workspace/star30-keyframes-fk.py` 按网页解码方式正向运动学验算：guy rig 链（`characters.js`：肩 (±.285, 1.36, 0) 经 `applyShotSetPose` 收敛到 `SHOT_SET_POSE` 肩点；肘 (0,-U,0)、腕 (0,-L,0)，`setArmSegmentLength`；腿髋 (±.125, .78, 0)、膝 (0,-.34,0)、踝 (0,-.32,0)；握点局部 (.012341,-.108954,-.193745)）；上肢 `SHOT_SET_POSE`（`motion.js:169`）/`SHOT_FOLLOW_POSE`（`:236`），下肢 `poseGuy`（`:1623`）+ tstage `shot_cycle`（`ready_pose1` / `shot_release` / `release_keep_land`）+ `applyReleaseFeetPose`（`:688`）；时序 `shot-physics.js` flow 分支 + `shot-motion.js` 跟随/落地逻辑；飞行 `shots.js:466-482`。
- **验证**：举球帧正向运动学握点与 `SHOT_SET_BALL` (-.106, 1.8962, .3201) 的差值为 **(0, 0, 0)**（g-local，精确到打印精度）——FK 模型与代码锁定的球心常量一致。另有六份源文件与 Mac 取回副本逐字节一致（motion.js / shot-motion.js / shot-physics.js / config.js / tripo-avatar.js / shots.js，md5 见轮询水位）。
- **未目视验证**：本卡全部数值为静态代码 + 常数验算，未观察任何实机画面；时间点是代码时序，不是实测录像。落地帧取触地后第 1 帧（`lk`≈0.17），`lk` 峰值 1.0 在落地后 0.15s。

## 待确认项

1. **“正式对局”的模式口径**（TT-AVA-03 待确认项 1 的延续）：本卡按有球架的正式玩法（三分大赛 contest / 投篮机 rackrush / 练习）取数；百分大战 / 绝杀时刻无球架、走传球路（同条接球链，投篮七阶段不变）。若 Codex 指的“正式对局”特指 Last Shot 5v5，请说明——那条线没有取球段，只有传球接球 + 同一套投篮时间轴。
2. **Unity 画面验收仍阻塞**：ISSUE-01 未解，本卡是 Web 参考 + 程序对照，须等 AGY 接线后实测。

## 参考来源

- 冻结网页 `71d3509`：`src/config.js`（`DIFFS` :4；`CLASSIC_LEGENDS` :53/64；`SHOT_PROFILES` :88；`SHOT_STYLES` :137，star30 :171、curry :182；`shotStyleFor` :212；`shotProfileFor` :248；`shotFlightTime` :252）、`src/data/game-config.js`（`RACKS` / `HOOP` / `playerChargeRate` :118 / `playerSweetZone` :114）、`src/rendering/motion.js`（`SHOT_FLOW_*` :20；`shotCurves` :22；`poseFootBottomY` :48；`POSE_STAND_FOOT_Y` :62；`SHOT_SET_BALL` :166；`SHOT_SET_POSE` :169；`SHOT_FOLLOW_POSE` :236；`SHOT_WRIST_SNAP_*` :163；`READY_LOWER_*_BLEND` :1599；`poseGuy` :1623；`applyShotSetPose` :874；`applyShotFollowThroughPose` :942；`applyReleaseFeetPose` :688；`RELEASE_FEET_AIR_ACCENT` :679；`updPass` :2189）、`src/shot-motion.js`（`BALL_RELEASE_AT` / `FOLLOW_*` :29-30；`shotTail` :44；`seedShotTail` :63；`markShotTailLanded` :136；`RELEASE_FEET_*` :149-151；`followState` :288；`updateReleaseFeet` :339；`updPoseV2` :443，`jumpAmp` :505；`poseGuy` 调用 :604）、`src/shot-physics.js`（`params` :8；flow 分支 `update`）、`src/gameplay/shots.js`（`releaseShot` :384，飞行 :466-482；`updBalls` :859）、`src/rendering/characters.js`（`VOXEL_SHOULDER_X`/`VOXEL_HIP_X` :22-23；腿 :300-403；臂 :510-596；`ballGrip` :588-595）、`src/rendering/camera.js`（`ballWorldPos` :947）、`src/lab/tripo-avatar.js`（`MODELS` :14，star30 :20；`SHOT_AIR` :79；`groundedSole` :325）、`src/data/tstage-motion-pack.js`（`shot_cycle`，`ready_pose1` / `shot_release` / `release_keep_land` 的 `lowerBody`）
- 前置成果：TT-AVA-01（五名球员映射表）、TT-AVA-02（首发投篮动作验收卡，Unity 程序对照表）、TT-AVA-03（库里 Web 程序姿势与取球时间轴；本卡订正其落地与滚落两处数值，署名不变）
