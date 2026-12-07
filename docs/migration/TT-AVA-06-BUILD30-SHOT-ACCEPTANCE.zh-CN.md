# TT-AVA-06 · build 30 动作验收卡（1.0.20 库里投篮）

- **任务**：TT-AVA-06 · build 30 动作验收卡（总表「协作方提报汇总与 1.0.20 差距核对」节）
- **执行**：Muse (tt)
- **日期**：2026-12-06
- **基准**：冻结网页 `71d3509`（v2.49.16，`ios-version/` 副本）；iOS build 30 = 1.0.20，分支 `84aaec33`（CDX-S1 试玩分支）
- **主角**：写实 star30（30 号 · 勇士），无 `shotClip`，投篮全程程序；默认动作模式 `release-feet`，名义条件与 TT-AVA-04 一致（全明星难度、ideal 74、干球、普通三分、弧顶站位、理想力度、swish 命中）
- **实际署名**：Agent: Muse (tt) / Model: Muse Spark
- **性质**：只交验收规范和差异，**不给通过 / 不通过结论**，不改共享动作控制器；实现唯一负责人是 AGY（AGY-S10）。
- **并行交付说明**：同任务另有并行交付 `docs/migration/TT-AVA-06-CURRY-ACCEPTANCE.zh-CN.md`（27,388 字节，2026-12-06 21:06 CST 由轮询写入，收件箱与总表已指向该件）。本件为补充件：含 elbow 轮失败分析、8 帧目视与 10 项 AGY-S10 清单；落地帧结论与该件 D-02 一致，离手脚贴地以该件 D-01 为准。请 Codex 定以哪份为准或合并，勿重复代提交。

## 0. 口径与证据分栏说明

- **五阶段**：接球持球（取球 + 接球落定，取球 `t` 0–0.64s + 落定缓冲 0.28s）、setPoint（`S.t`=0.649s）、release（球离手，`S.t`=0.951s）、apex（身体顶点，`S.t`=0.979s）、land（触地后第 1 帧，`S.t`=1.229s）。时序与坐标口径与 TT-AVA-04 一致（`S.t` 从开始蓄力起；`followAge` 从松手输入起；g-local：x 负向 = 投篮手一侧，z 正向 = 面朝方向，y 向上）。
- **三栏分工**：
  - **Web 静态数值推导**——冻结网页代码 + 常量推导出的标准值，是 AGY-S10 的验收基准；不是实测录像。
  - **Unity 编辑器画面**——`artifacts/mode06-tmac-story/evidence/curry-first-person/` 的 Editor batchmode 复拍截图与日志（`TrainingGymLivePlayModeCheck.RunReplayResultScene`，Unity 6000.3.29f1）；**不是真机画面**，不得冒充真机结果。
  - **iPhone 真机证据**——build 30 在 iPhone 17 Pro Max 上的安装/启动记录与逐帧对照；目前只有安装 + 启动，**逐帧对照全部缺失**，每阶段如实写「缺」。
- **QD-11 边界**：QD-11 的共享控制器改动尚未独立提交、且已转交 AGY；本卡只引用 TT-AVA-04 的数值作基准，QD-11 的本地检出数值与 60 帧检查只在编辑器栏内标注「未提交，仅作参考」，**不作 build 30 基线**。Build 30 内实际装入的控制器版本本次未确认（见 §7 第 6 项）。
- **MARVIS-09 限定**：其「Unity 六场无可辨球员」来自离线 A+ 捕获资产，不是正式比赛入口证据；本卡不据此断言正式比赛没有球员，只写证据分栏。
- **静态帧的限度**：本卡目视的 8 张编辑器静帧能看掌心/手腕/指尖/球接触与双臂是否穿插，**不能判定动作转折是否僵硬**——顺畅度需连续录像（真机），见 §7 第 9 项。

## 1. 证据清单

### 1.1 build 30 复拍证据（`artifacts/mode06-tmac-story/evidence/curry-first-person/`）

| 文件 / 组 | 内容 | 结论 |
| --- | --- | --- |
| `first.log`（52,829 字节，2026-12-06 11:30:59Z）| Editor batchmode 复拍，`RunReplayResultScene` | QA-01、NAT-01、NAT-02 均 PASS（功能级，见 §1.3） |
| `rigid.log`（51,479 字节，2026-12-06 11:34:26Z）| 同上，第二轮 | QA-01、NAT-01、NAT-02 均 PASS |
| `elbow.log`（37,113 字节，2026-12-06 11:36:22Z）| 同上，第三轮 | **QA-01 失败**：`System.InvalidOperationException: rack balls stay put during reach`（`TrainingGymLivePlayModeCheck.cs:399`，`VerifyRound`），0 个 PASS；**无对应截图组** |
| `elbow-final.log`（48,653 字节，2026-12-06 11:37:56Z）| 同上，第四轮（终版） | QA-01、NAT-01、NAT-02 均 PASS |
| `first/`、`rigid/`、`elbow-final/`（各 53 张 PNG）| 11 个时刻 × 5 个视角（Detail / Match / BroadcastCorner / FirstPerson / SideClear）；Held 与 Overlap 无 Detail 帧 | 编辑器复拍截图，**不是真机帧** |
| `install-30.json`（1,199 字节）| `devicectl device install app`，outcome success | bundle `com.aiba.basketball.dev` 已装上设备 `BCA54631-E11A-5B6C-8B62-2F2A7F47C9B4` |
| `installed-app-30.json`（1,296 字节）| `devicectl device info apps` | name `aiBA Basketball`，version **1.0.20**，bundleVersion **30** |
| `launch-30.json`（1,265 字节）| `devicectl device process launch`，outcome success | 已启动，pid 55279 |
| `ios-export.log`（1,027,901 字节）、`xcode-build.log`（442,074 字节）| 导出与 Xcode 构建日志 | 本卡未逐行核对；构建与签名校验通过见总表 CDX-S1 行 |
| `devices-after-reconnect.json`（3,736 字节）、`unity-material-reserialize.patch`（1,364 字节）| 设备重连后信息、材质重序列化补丁 | 仅作归档索引，未纳入动作验收 |

11 个截图时刻：PickupReach、PickupLift、PickupRoll、AssistantCarry、AssistantPlace、Held、ShotSet、ShotRelease、ShotApex、ShotLand、Overlap。

### 1.2 本卡目视的 8 张编辑器帧（均为 `elbow-final/` 终版）

| 帧 | 字节 | 目视结论（详见各阶段） |
| --- | --- | --- |
| `ShotSet-Detail.png` | 634,533 | 球举过头顶，双手贴球，投篮肘外张；助手紧贴射手身后 |
| `ShotRelease-Detail.png` | 636,106 | 球已脱手在双手上方，双臂伸直上举，双手张开指尖朝上，腕未压 |
| `ShotApex-Detail.png` | 611,876 | 球已出框，双臂仍上举随挥，指尖微屈；双脚离地、脚尖下垂 |
| `ShotLand-Detail.png` | 613,462 | 双脚着地膝微屈；**双臂已收至腰前**，与 Web 落地帧全展不一致（待核对，见 §6） |
| `ShotRelease-FirstPerson.png` | 524,005 | 双前臂自底缘入框，球居中在指尖上方，篮筐与 24 秒牌在球后；肘在框外 |
| `ShotSet-FirstPerson.png` | 521,699 | 双肘入框，呈圆滑弯曲（收圆可见）；投篮手呈握拳状似未贴球（待核对，见 §3） |
| `Held-FirstPerson.png` | 509,758 | 球持于胸前偏下，双前臂自底缘入框；另有一球在空中高处（上一球未落袋或复拍场景残留，未确认） |
| `PickupReach-FirstPerson.png` | 558,811 | 双前臂伸向左下球架，左前臂断端悬空呈漂浮状，右手张开够球 |

其余 45 张终版帧与 first / rigid 两组未逐张目视，只清点文件名与字节数存在。

### 1.3 复拍日志的 PASS 口径（功能级，不是姿态验收）

四轮日志的 PASS 项内容相同（elbow 轮除外）：QA-01「训练馆启动、射手动作、助手补球、暂停、重叠、结果、重试」；NAT-01「蓄力取消、过期帧拒绝、动作释放恢复」；NAT-02「结果编码重试/取消/后台/重启/分享关闭重开」与「无释放指引、单次未中高亮、可选相机」。**日志里没有任何逐帧关节角、手腕角、穿模或足底数值**——姿态验收不能拿这几行 PASS 顶替。

### 1.4 仅作参考的 QD-11 自有检查帧（未提交）

`artifacts/qd-11/`（12 张 PNG，2026-12-06 09:09–09:22Z）：6 个时刻（charge_setpoint、release、release_mid、follow_snap_half、follow_snap_done、land_touchdown）× 2 个视角（前 3/4、侧面）。总表称其角度验收（`ShotPoseParityCapture`）60 帧 PASS、足底穿透 0.00mm、无手臂交叉——那是 QD-11 未提交改动的自有检查，**不是 build 30 证据**，本卡只引用其数值作对照，不作基线。

## 2. 第一阶段 · 接球持球（取球 `t` 0–0.64s + 落定缓冲 0.28s）

| 观察项 | Web 静态数值推导 | Unity 编辑器画面 | iPhone 真机证据 |
| --- | --- | --- | --- |
| 取球三拍 | 伸手 0–0.294s（转身 0.56 rad ≈ 32°，双手伸向低位槽，**球 100% 静止在架上**）；触球摘球 `t`=0.294s；端回胸前 0.294–0.64s（球 lerp 到胸前持球点，`y += sin(kb·π)×0.05`）；余球滚落 `t`≈0.420s（`kb`≥.30，smoothstep 反函数；TT-AVA-04 §7）。`RACK_PICKUP_SECONDS`=.64（`motion.js:1993`）；`updPass`（`motion.js:2189`） | PickupReach / PickupLift / PickupRoll 三组帧存在（5 视角 × 3 轮）。PickupReach-FirstPerson 已目视：FP 下双前臂伸向左下球架，右手张开够球，架上 2 球可见；**左前臂断端悬空呈漂浮状**（肘部以下镜像规则所致，无上臂连接）。**elbow 中间轮 QA-01 在伸手阶段断言失败**（"rack balls stay put during reach"，见 §1.1），终轮通过——取球段球架球行为曾被断言失败一次 | **缺**：无 build 30 真机取球逐帧；余球是否按 0.420s 滚落、球是否提前飞出/下滑，均无真机证据 |
| 迎球帧掌心朝向 | `SHOT_CATCH_POSE`（`motion.js:213`）：腕抬到 1.40m（与肩基本同高）、体前 0.59m，**掌心正对来球、手指朝上**，双掌间距 0.47m；手指从松弛态收拢（投篮手 `HAND_FINGER_REST - .16k`，辅助手 `-.10k`）；**腕部绝不重置**（重置会一帧抹掉压腕姿势） | PickupReach-FirstPerson：右手张开、手掌朝向球架方向；左前臂断端悬空，掌心朝向在该帧不易判定。Detail / SideClear 帧存在，未逐张目视 | **缺** |
| 落定到胸前持球 | 落定 `CATCH_SETTLE_SECONDS`=.28（`motion.js:157`），收敛到 `SHOT_READY_POSE`：球心体前 (-.13, 1.20, .52)，辅助手掌心贴球另一侧 (.03, 1.17, .55)；腕部四元数与手指曲度直接沿用 `SHOT_SET_POSE`，握球方式从接到球那一刻就定死。`settle`=1 后持球待机 | Held 各视角帧存在。Held-FirstPerson 已目视：球持于胸前偏下，双前臂自底缘入框，双手贴球两侧；另有一球在空中高处（上一球未落袋或复拍场景残留，未确认） | **缺** |
| 持球点与手球接触 | 胸前持球点 `rackHoldPointAt`（`motion.js:2013`）：站位 + 朝向 × 0.33m + 侧向 × 0.06m，y = 1.22 + `eyeDip`×0.2 + `jump`；0.33m = 躯干半深 0.135m + 球半径 0.16m + 余量；**球路直线整段停在躯干前面、不穿身体**。球**全程硬挂在投篮手 `ballGrip` 上**（`characters.js:588-594`，局部 (.012341, -.108954, -.193745)，腕→球心 **0.2226m**，掌心前方分量 0.194m）；辅助手只扶球、不挂球；**没有双手共持的切换点** | 持球点 0.222m（TT-AVA-05 §5.2 引本地检出 `AvatarShotMotionController.cs:436`）与 Web 0.2226m 差 0.6mm——该值为 QD-11 本地检出，**未提交，仅作参考**。Held-FirstPerson 目视：双手贴球两侧，无明显手穿球 | **缺**：真机持球帧无，手球接触真机未验 |
| 双臂穿插 / 转折僵硬 | 取球伸手姿势 `applyRackReachPose`（`motion.js:1774`）：近手臂 `rotation.x` → `IDLE_ARM_X - 0.88`，远手臂 → `IDLE_ARM_X - 0.96`；手臂 `rotation.z` 近侧 `0.18×s`、远侧 `0.54×s`；肘近 `-0.18`、远 `-0.22`；双手 `rotation.y` 归零；躯干 `g.rotation.x += 0.15×k` 俯身。`reach`=0 时一个字不写，不影响投篮帧 | PickupReach-FirstPerson：双前臂左右分开伸向球架，未见交叉；但左前臂悬空断端在视觉上与身体脱节（见上）。转折顺畅度静态帧无法判定 | **缺** |

## 3. 第二阶段 · 举球 setPoint（`S.t`=0.649s）

| 观察项 | Web 静态数值推导 | Unity 编辑器画面 | iPhone 真机证据 |
| --- | --- | --- | --- |
| 关节角（度） | 投篮臂 臂 19.2 / 前臂 76.7 / **肘 69.6** / 腕 78.8；辅助臂 33.9 / 67.7 / 35.5 / 26.4；脊柱 7.5°；膝 47.0 / 47.0；髋屈 24.6 / 19.1（TT-AVA-04 §2）。举球到位（`liftV`=1），仍在蹬地前半段，未离地 | ShotSet-Detail 已目视：球举过头顶，双手贴球，投篮肘外张弯曲，与 Web 肘 69.6° 的弯曲外观一致（**静帧无法量角**，不作数值断言）。QD-11 本地检出参考值：Charge 满 lift 上臂 11.7° vs Web 19.2°（**差约 7.5°，Unity 偏低**）、前臂 74.6° vs 76.7°（差约 2°）——未提交，仅作参考 | **缺**：无 build 30 真机举球帧；举球肘角真机未量 |
| 球心与手球接触 | 球心 (-0.106, 1.896, 0.320) = `SHOT_SET_BALL`（`motion.js:166`，TT-AVA-04 FK 验算差值 (0,0,0)）；投篮腕 (-0.190, 1.694, 0.360)、肘 (-0.253, 1.427, 0.322)；辅助握点 (-0.102, 1.846, 0.293)，距球心 0.057m，贴球另一侧；投篮手曲度 .28 / 辅助手 .18（`SHOT_SET_POSE`） | ShotSet-Detail：双手贴球两侧，无手穿球。ShotSet-FirstPerson：双肘入框，呈圆滑弯曲——**1.0.20 肘边收圆在该帧可见**；但**投篮手呈握拳状、似未贴球**，辅助手贴球右侧——可能是视角所致（掌心背对相机），也可能是 FP 手球接触缺失，**需 AGY-S10 对照 `ballGrip` 挂接核对**，单帧不定论 | **缺** |
| 掌心朝向 | 投篮手掌心托球下半部（`ballGrip` 在掌心前方 0.194m）；辅助手掌心贴球另一侧。举球段手腕全程几乎不转（`SHOT_READY_POSE` 注释：握球方式从接球那一刻定死，只有肩和肘在动） | ShotSet-Detail：投篮手指向上搭在球侧，辅助手指搭球另一侧；掌心朝向在第三人称帧可辨为托球状。ShotSet-FirstPerson：辅助手掌心贴球右侧可见；投篮手握拳状，掌心不可辨 | **缺** |
| 相机与裁切 | Web 公式相机 1.40m（`eyeDip`=-0.196 计入；`camera.js:318-324, 426`）；Web 注释称 1.60m（未计 `eyeDip`）；Unity 本地检出 1.60m（无 `eyeDip`，**高 0.20m**，球在竖屏画面偏低约 8% 高度）。FP 位置：球 45% 高 / 42% 左；投篮腕 52% / 36%，肘 61% / 31%；辅助腕 49% / 57%，肘 58% / 65%；前臂约占竖屏高度 12%（TT-AVA-05 §3） | ShotSet-FirstPerson：球居中偏上，双前臂 + 双手 + 球全在框内，肘截断在画面中下部（非屏幕边缘），与 TT-AVA-05 裁切边结论一致。FOV 三方冲突未解（公式竖屏 90° / 横屏 16:9 68° vs MARVIS-07 实测 62°，另有竖屏常量组 68°），本帧按何种 FOV 拍出未标注 | **缺**：真机竖屏 FOV 与相机高均未实测 |
| 双臂穿插 / 助手遮挡 | 双臂左右分开，无穿插设计 | ShotSet-Detail：双臂无交叉；但**助手紧贴射手身后站位，其手臂出现在射手头肩附近**（视觉重叠，非穿模）——正式比赛机位是否也如此，需核对 | **缺** |

## 4. 第三阶段 · 离手 release（球离手，`S.t`=0.951s；松手输入 0.859s）

| 观察项 | Web 静态数值推导 | Unity 编辑器画面 | iPhone 真机证据 |
| --- | --- | --- | --- |
| 时点 | 松手输入 `S.t`≈0.859s（甜区 `peak`）；球离手 `followAge`=`BALL_RELEASE_AT`=0.092s → `S.t`≈0.951s（`shot-motion.js:687`，`completePendingRelease`）；**松手 ≠ 球离手**；球离手时身体距顶点还有 0.028s；球心此刻全程最高 | 编辑器帧无时间戳标注，无法从静帧核对 0.859s / 0.951s 两个时点；球显隐时标体系不同：Unity 本地检出 Release 段 `ballHeld = phaseProgress < 0.75`（TT-AVA-05 §5.2），Web 在 `followAge`=0.092s 脱手——**两套时标需先对齐再验** | **缺** |
| 关节角（度） | 投篮臂 44.6 / 62.3 / **肘 18.0** / **腕 101.0**；辅助臂 29.4 / 64.6 / 35.1 / 31.1；脊柱 1.7°；膝 0.1 / 6.4；髋屈 25.0 / 1.0（TT-AVA-04 §2）。离手肘 18° = `releaseElbowFlex` 17° 的直接结果（`motion.js:952`，按 `releaseArmAngle` 52° + 肘保留 17° 解算）；**不要拿 TT-AVA-02 程序列的离手肘 5° 卡库里**，那是 Unity 通用程序值 | ShotRelease-Detail 已目视：双臂伸直上举，肘部接近伸直，与 Web 肘 18° 的近伸直外观一致（静帧无法量角）。QD-11 本地检出参考值：Release 臂 42.9° / 前臂 60.7° vs Web 44.6° / 62.3°（差约 2°）——未提交，仅作参考。TT-AVA-02 程序对照（改写前控制器）：离手臂 57° / 前臂 57° / 肘 5° / 腕 72°——与 Web 最大差在肘与腕，**不是 build 30 实测** | **缺**：无 build 30 真机离手帧；离手肘角真机未量 |
| 掌心朝向与压腕时点 | **球离手瞬间压腕尚未开始**（`wristK`=0，腕角 101°；`SHOT_WRIST_SNAP_DELAY`=.092 与 `BALL_RELEASE_AT` 对齐，`check.js` 有断言；`motion.js:163-165` 注释：压腕与伸肘共用同一条 extend 曲线会让球在真正 release 前先掉 33cm）。压腕在脱手后 0.092s 启动、0.13s 内完成（`SHOT_WRIST_SNAP_SECONDS`=.13），掌心朝地、指尖朝框；右手指放松，辅助手掌心停在出手前一刻的朝向 | ShotRelease-Detail：双手张开、指尖朝上，腕未压——**与 Web 离手腕 101°、压腕未开始一致**。ShotRelease-FirstPerson：双手在球下方，指尖朝上贴球，掌心朝上托球状；**不要用离手帧验收压腕**（TT-AVA-05 §7） | **缺** |
| 指尖 / 球接触 | 球心 (-0.188, 2.029, 0.338)，世界 (0.188, 2.357, -0.328)，出手点 `p0`；球心仍在握点（= `ballGrip` 世界位），腕→球心 0.2226m 沿手轴；球离手瞬间手与球相对位置不变，之后才分离 | ShotRelease-Detail：球已脱手、在双手上方分离，球与指尖之间有可见间隙——分离时序外观正确。ShotRelease-FirstPerson：球居中在指尖上方，篮筐与 24 秒计时牌在球后可见；双前臂自画面底缘入框，**肘在框外，收圆效果本帧不可评估** | **缺**：无真机离手帧，球与指尖分离时序真机未验 |
| 踢腿与鞋底 | 左腿前送（`RELEASE_FEET_AIR_ACCENT`：髋 -0.34 / 膝 -0.16 / 踝 +0.18；`motion.js:679`），`kickWeight`≤.62；右腿近乎伸直。根节点 `g.y`=0.319，解析鞋底高 0.265（空中）；脚掌下垂 `hang`≈0.51 rad（只改视觉朝向，不顶高身体） | ShotRelease-Detail：**双脚贴地、有接触影**（与 Web 离手帧鞋底 0.265m、应腾空约 0.3m 不一致；见并行件 D-01，需确认取帧时刻，若确为离手瞬间则判不通过）；左腿前送、右腿后伸的外观可见；鞋底高度静帧无法量 | **缺**：真机踢腿与鞋底未验 |
| 双臂穿插 | 双臂左右分开上举，无穿插设计 | ShotRelease-Detail 与 ShotRelease-FirstPerson：双臂无交叉；双前臂平行上举 | **缺** |

## 5. 第四阶段 · 跟随 apex（身体顶点，`S.t`=0.979s）

| 观察项 | Web 静态数值推导 | Unity 编辑器画面 | iPhone 真机证据 |
| --- | --- | --- | --- |
| 关节角（度） | 投篮臂 46.0 / 63.0 / 肘 17.0 / 腕 81.7；辅助臂 29.7 / 65.2 / 35.5 / 30.7；脊柱 1.7°；膝 0.1 / 6.4（TT-AVA-04 §2） | ShotApex-Detail 已目视：双臂仍上举随挥，肘近伸直；静帧无法量角 | **缺** |
| 压腕进行中 | `wristK`≈0.12（刚开始）；压腕完成在 `followAge`=0.092+0.13=0.222s（`S.t`≈1.081s）；随挥定格 0.38s（`followHold`，`config.js:171`），`recover` 到 1 在 `followAge`≈0.985s。**顶点帧不是压腕完成帧**——验收压腕完成度看落地帧，不要看顶点帧 | ShotApex-Detail：双手指尖微屈、掌心开始下翻，压腕刚开始的外观——**与 Web wristK≈0.12 一致**。球已出框（飞向篮筐），无法在该帧核对球与手分离后的相对位置 | **缺** |
| 球位置 | 飞行中，世界 (0.184, 2.543, -0.497)，飞行 0.028s；手握点 (-0.203, 2.038, 0.403) g-local（TT-AVA-04 §4） | ShotApex-Detail：球不在框内（已飞出画面上方）；手握点空着，双手仍保持随挥姿势 | **缺** |
| 双臂穿插 / 转折 | 随挥期间辅助手自然向球侧打开，随后一起回收；`follow = extend × (1 - recover)`，顶点帧 `recover`=0 | ShotApex-Detail：双臂平行上举，无交叉；双脚离地、脚尖下垂（foot hang），与 Web 空中脚掌下垂一致 | **缺**：转折顺畅度（伸臂 0–0.105s → 压腕启动 0.092s 的衔接）静态帧无法判定 |

## 6. 第五阶段 · 落地 land（触地后第 1 帧，`S.t`=1.229s）

| 观察项 | Web 静态数值推导 | Unity 编辑器画面 | iPhone 真机证据 |
| --- | --- | --- | --- |
| 关节角（度） | 投篮臂 43.5 / 60.5 / 肘 17.0 / **腕 61.3**；辅助臂 27.2 / 62.7 / 35.5 / 30.7；脊柱 0.8°；膝 4.1 / 9.4；髋屈 22.2 / 3.9（TT-AVA-04 §2）。腕 61.3° = 压腕完成（`wristK`=1） | ShotLand-Detail 已目视：双手已不在上举位（见下）；腕角静帧无法量 | **缺** |
| 双臂姿势（⚠️ 本卡最大差异点） | **落地帧双臂仍在随挥全展姿势**（`recover`=0，TT-AVA-04 §1/§3.4）；摆臂在 `follow.recover`≥0.48 后才启动（`followAge`≈0.72s，`S.t`≈1.58s），摆臂 0.48–0.62s、投篮臂后摆 21–25°（TT-AVA-03 §9）——**不是落地帧的姿势**。落地帧握点 y=1.64 低于顶点帧 2.04，是压腕完成（`wristK`=1）后握点锚点随掌面下翻所致，此时球早已离手，不要把该握点读成球心 | ShotLand-Detail：双脚着地、膝微屈；但**双臂已收至腰前、肘弯曲、双手近腰部**，不是随挥全展。**两种可能**：（a）抓帧时点不是触地后第 1 帧，而是恢复段后期——则只是时点定义差，需确认抓帧工具的 ShotLand 定义；（b）抓帧时点就是触地帧——则 Unity 落地帧双臂比 Web 早收约 0.35s，与 Web 时序不一致。**本卡不定论，列为待 AGY-S10 首要核对项**。另：脸侧有一小块灰色漂浮物，来源未确认；助手完整可见于射手身后 | **缺**：无 build 30 真机落地帧；双臂收势时序真机未验 |
| 压腕完成 | 腕 61.3°（`wristK`=1，压腕完成）；掌心朝地、指尖朝框 | ShotLand-Detail：双手已收至腰前，掌心朝向在该帧不易判定；压腕完成度无法从该帧确认——需正面/侧面帧交叉核对（QD-11 自有帧有 `follow_snap_done` 前 3/4 与侧面，仅作参考） | **缺** |
| 鞋底与落地缓冲 | 根节点 `g.y`=0.008，解析鞋底高 0.015；触地后第 1 帧（`lk`=sin(π/180)≈0.17）；前脚掌承接（`LAND_FOOT_PITCH`=.10，左右脚 roll (-.035/.11)/(-.026/.07)）；落地弹簧 `landT`=0.3s，峰值 1.0 在落地后 0.15s；`springT` 0.72–0.90s 三段正弦叠加。**库里没有蒙皮鞋底解算**，鞋底全靠程序层 `poseFootBottomY` + `poseGuy` 反推（TT-AVA-04 §5） | ShotLand-Detail：双脚着地，鞋底贴地外观正常，前脚掌先着地的倾向可见；穿模与否静帧无法量。QD-11 自有检查称足底穿透 0.00mm——未提交，仅作参考 | **缺**：真机鞋底穿模未验 |
| 双臂穿插 / 摆臂 | 落地帧无摆臂（`recover`=0）；摆臂启动后肘部在摆过髋部时松开 78%，读成放松的摆臂而非僵直甩动 | ShotLand-Detail：双臂收至腰前、肘弯曲，无交叉；但该姿势本身就是待核对的时序差异（见上），摆臂是否「放松而非僵硬」需连续录像判定 | **缺** |

## 7. 差异与待 AGY-S10 核对清单

1. **落地帧双臂姿势（首要）**：编辑器 ShotLand-Detail 双臂已收至腰前 vs Web 落地帧双臂全展随挥。先请 Codex / Marvis 确认抓帧工具的 ShotLand 定义是否为触地后第 1 帧；若是，AGY-S10 按 TT-AVA-04 时序核对 Unity 落地段收势时点（Web 摆臂启动在 `S.t`≈1.58s，不在落地帧）。
2. **第一人称 setPoint 投篮手疑似握拳未贴球**：ShotSet-FirstPerson 帧中投篮手呈握拳状、似未贴球，辅助手贴球右侧。AGY-S10 对照 Web `ballGrip` 挂接（球硬挂投篮手，腕→球心 0.2226m）核对 FP 手球接触；单帧不定论，需正面/侧面 Detail 帧交叉核对。
3. **取球伸手段球架球行为曾断言失败一次**：elbow 中间轮 QA-01 抛 `InvalidOperationException: rack balls stay put during reach`（`TrainingGymLivePlayModeCheck.cs:399`），终轮通过。AGY-S10 / Marvis 在真机复核取球段：球是否 100% 静止在架上直到 `t`=0.294s、余球是否按 `t`≈0.420s 滚落。
4. **举球上臂仰角差约 7.5°（仅作参考）**：QD-11 本地检出 Charge 满 lift 上臂 11.7° vs Web 19.2°，前臂 74.6° vs 76.7°。QD-11 改动未提交，AGY-S10 接收其 diff 后说明保留/舍弃项，再定举球帧肘位验收值。
5. **相机高 +0.20m 与 FOV 三方冲突**：Unity 眼位无 `eyeDip`，setPoint 相机 1.60m vs Web 公式 1.40m；FOV 公式竖屏 90° / 横屏 16:9 68° vs MARVIS-07 实测 62°（另有竖屏常量组 68°）。请 Codex 定一个 FOV 与相机高口径，AGY-S10 再验真机第一人称构图。
6. **Build 30 实际控制器版本未确认**：本次未在试玩分支 `UnityProject/Assets/AiBA/Presentation/` 内找到 `AvatarShotMotionController.cs`（该目录 56 项已列全，未继续全树查找）。TT-AVA-02 程序对照（离手肘 5°/腕 72°）与 TT-AVA-05 §5.2 的 QD-11 本地检出值（离手臂 42.9°/前臂 60.7°、持球点 0.222m、压腕按 `air×(0.28/0.13)`）都不是 build 30 实测；请 Codex / AGY 确认 `84aaec33` 实际装入的控制器版本，再定编辑器栏的数值基线。
7. **球显隐与下压门控时标体系不同**：Unity 本地检出球在 Release 段 `phaseProgress<0.75` 才隐藏（Web 在 `followAge`=0.092s 脱手）；Unity 下压只看球是否可见（Web 只看 `G.canShoot || G.charging`）。精校手球接触前需先对齐时标与门控（TT-AVA-05 §5.4 第 4 项的延续）。
8. **真机逐帧对照全部缺失**：五阶段均无 build 30 正面/侧面真机逐帧对照和穿模验收；安装与启动已确认（1.0.20 / 30，pid 55279），仅此而已。Marvis MARVIS-11 取证；本卡不给通过结论。
9. **动作转折僵硬无法用静帧判定**：setPoint→release 伸臂（`followAge` 0–0.105s）、release→apex 压腕启动（0.092s）、apex→land 随挥定格 0.38s、land→摆臂交接（`recover`≥0.48）四处转折，需真机连续录像 + AGY-S10 的训练馆正面/侧面/比赛机位静音前后图。
10. **助手遮挡与画面杂物**：Detail 帧中助手紧贴射手身后，setPoint / land 帧其手臂出现在射手头肩附近（视觉重叠，非穿模）；ShotLand-Detail 脸侧有一小块灰色漂浮物，来源未确认。AGY-S10 核对正式比赛机位是否同样遮挡，并确认漂浮物来源。

## 8. 方法与未验证项

- **方法**：Web 栏数值引自 TT-AVA-03 / TT-AVA-04 / TT-AVA-05（均已按冻结网页验算），本次复核冻结副本关键常量：`SHOT_WRIST_SNAP_DELAY`=.092 / `SECONDS`=.13、`SHOT_SET_BALL`=(-.106, 1.8962, .3201)、`SHOT_SET_POSE`（投篮手曲度 .28 / 辅助手 .18）、`SHOT_READY_POSE`（球心 (-.13, 1.20, .52)、辅助手掌心 (.03, 1.17, .55)）、`SHOT_CATCH_POSE`（腕 1.40m、体前 0.59m、掌心正对来球、手指朝上、双掌间距 0.47m）、`CATCH_SETTLE_SECONDS`=.28（`src/rendering/motion.js:155-220`）；`ballGrip` 局部 (.012341, -.108954, -.193745)（`src/rendering/characters.js:588-594`）。编辑器栏为终版 `elbow-final/` 8 张帧目视 + 4 轮日志 grep（QA/NAT/PASS/异常）；真机栏为 `install-30.json` / `installed-app-30.json` / `launch-30.json` 原文。
- **未验证**：build 30 真机五阶段逐帧（正面/侧面/第一人称）与穿模验收；静态帧量角；抓帧工具的 ShotLand / ShotSet 时点定义；试玩分支实际装入的控制器版本；`ios-export.log` / `xcode-build.log` 逐行核对；first / rigid 两组其余截图与终版 45 张未目视帧的逐张内容。
- **未目视验证**：本卡 Web 栏全部数值为静态代码 + 常数验算；编辑器栏 8 张帧为 tt 目视，结论限于该 8 帧所见；时间点是代码时序，不是实测录像。

## 参考来源

- 前置成果：TT-AVA-02（首发投篮动作验收卡，Unity 程序对照表）、TT-AVA-03（库里 Web 程序姿势与取球时间轴）、TT-AVA-04（写实 star30 四关键帧验收卡，本卡时序与关节角基准）、TT-AVA-05（第一人称裁切与手球参考，本卡相机/FOV/手球接触基准）、TT-PLAY-01（三模式手感口径）
- 冻结网页 `71d3509`：`src/rendering/motion.js`（`SHOT_WRIST_SNAP_*` :163；`SHOT_SET_BALL` :166；`SHOT_SET_POSE` :169；`SHOT_READY_POSE` :193；`SHOT_CATCH_POSE` :213；`CATCH_SETTLE_SECONDS` :157；`RACK_PICKUP_SECONDS` :1993；`rackHoldPointAt` :2013；`updPass` :2189；`applyRackReachPose` :1774；`poseCatchHands` :1806；`applyShotFollowThroughPose` :942；`RELEASE_FEET_AIR_ACCENT` :679）、`src/shot-motion.js`（`BALL_RELEASE_AT` / `FOLLOW_*` :29-30；`followState` :288；`completePendingRelease` :687）、`src/rendering/characters.js`（`ballGrip` :588-594）、`src/config.js`（`SHOT_STYLES` star30 :171；`followHold` .38）
- Unity 侧：`artifacts/mode06-tmac-story/evidence/curry-first-person/`（first / rigid / elbow / elbow-final 四轮日志与三组截图，install-30 / installed-app-30 / launch-30 三份 JSON）；`artifacts/qd-11/`（QD-11 自有 12 帧，仅作参考）；总表「协作方提报汇总与 1.0.20 差距核对」节（AGY-S10 / AGY-S11 / AGY-S12 / QD-13 / MARVIS-11 分工与边界）

---

**Agent: Muse (tt) / Model: Muse Spark。基准：冻结网页 `71d3509`；build 30（1.0.20，分支 `84aaec33`）。只交验收规范和差异，不改共享动作控制器；实现唯一负责人 AGY。**
