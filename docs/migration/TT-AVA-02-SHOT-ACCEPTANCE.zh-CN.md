# TT-AVA-02 · 首发投篮动作验收卡

接续 TT-AVA-01（五名球员 Web 投篮动作映射）。把已有映射整理成逐人验收卡：每人四个关键帧——**举球、离手、跟随、落地**，每帧注明手球接触、鞋底、肘膝和参考来源。只做动作参考资料，不改动作实现。

- **任务**：TT-AVA-02 · 首发投篮动作验收卡（总表 `docs/migration/IOS-G5-TASKS-AND-COMMITS.zh-CN.md`）
- **执行**：Muse (tt)
- **参考版本**：冻结网页 `71d3509`（v2.49.16，`ios-version/` 副本）；Unity 集成基线 `origin/codex/ios-g5-integration` → `4adf9d1`（1.0.10 (20)）
- **实际署名**：Agent: Muse (tt) / Model: Muse Spark
- **状态**：已交本文件，待 Codex 核对后按单项代提交
- **日期**：2026-12-06

## 关键帧定义

| 验收关键帧 | 对应 marker | 说明 |
| --- | --- | --- |
| 举球 | `setPoint` | 球举至出手位，蓄力末端，仍持球 |
| 离手 | `release` | 球离手瞬间（`atRelease`），出手后 `followAge` 开始计时 |
| 跟随 | `apex` | 跳投顶点附近，压腕随挥（鹅颈）进行中 |
| 落地 | `land` | 双脚重新触地，膝吸收冲击 |

帧率 30fps。角度定义与 TT-AVA-01 / ISSUE-01 逐帧对照一致：臂角 = 上臂抬升角，肘 = 上臂-前臂夹角，腕 = 前臂-手掌夹角，脊柱 = 脊柱与竖直夹角，膝 = 大腿-小腿夹角；均为几何角（与朝向无关），由 `~/workspace/shot-pack-glb-analysis.py` 按网页解码方式（`worldQ = q_clip * restW`，肢体方向 `= q_clip * D_bind`，`D_bind` 取头像 GLB 绑定姿态）验算。

## Jean（T-Mac 干拔）——全身包 `jean_tmac_shot.json`

模式：全身（`tripo-avatar.js:35`，`smoothBlend:true`）。41 帧，1.333s。Unity `MotionPackId.JeanTmacShot=3`（`MotionPackLibrary.cs:13`）。

| 关键帧 | 帧 / 时间 | 臂 / 前臂 / 肘 / 腕 | 脊柱 | 膝右 / 膝左 | 手球接触 | 鞋底 |
| --- | --- | --- | --- | --- | --- | --- |
| 举球 | f17 / 0.57s | -11° / 55° / **131°** / 33° | 4.6° | 23° / 24° | 双掌中点定球心（`guideW` 0.48），z 前移 4.5cm；投篮手在球后下方约 40° 托球，辅助手贴球左侧；`curlFingers` 右 .16 / 左 .22 | 双脚站姿锁定；跟抬角 `.42·push^2.2` rad（蓄满约 24°）；`groundedSole` 顶点贴地 |
| 离手 | f22 / 0.73s | 2° / 70° / **99°** / 37° | 6.3° | 25° / 14° | `atRelease` 球交物理；右手指放松 `curlFingers` .12+.18·snap（`snap=smooth(followAge/.092)`），左 .22；腕由 `qSetR` 向 `qFollowR` 鹅颈下压过渡 | 离地；包无根运动（`hy` 缺失），起跳靠程序层 0.14→0.31m |
| 跟随 | f24 / 0.80s | -7° / 62° / **100°** / 53° | 7.4° | 15° / 8° | 球已离手；压腕进行中，`followFade=1-smooth((shotF-apex)/(land-apex))`；辅助手微降（+0.04,-0.12,-0.04）·`lDrop` | 空中；足尖跖屈（Unity 侧足向 (0.04,-0.78,0.62)） |
| 落地 | f33 / 1.10s | -10° / 61° / **126°** / **139°** | 13.6° | **62° / 86°** | 球不在手；`timeAfterRelease` > 0.44s 起 `tailFade`（0.44–0.62s 交棒程序）；`plantShotFeet` 重锁站姿 | 双脚重贴地；膝吸收左右不对称（右 62° / 左 86°）；`soleClearance` 复核鞋底贴地 |

**验收要点**：⚠️ 肘全程未伸直（举球 131° → 离手 99° → 跟随 100° → 落地 126°），与标准跳投（离手肘约 5–28°）断层，ISSUE-01 已定性为重定向疑点，**不要直接接线**。⚠️ **新发现：落地帧腕 139°**——手掌相对前臂大幅反折，与离手 37° / 跟随 53° 断层，疑似动捕尾帧手腕失真，需 CharacterLab 目视确认。落地膝左右差 24°，亦需目视确认是否单脚先着地。

## nvidia23（KB 后仰）——全身包 `nvidia23_kb_shot.json`

模式：全身（`tripo-avatar.js:31`，无 `smoothBlend`）。43 帧，1.4s。唯一带 `hy` 根高度（范围 0.173m，网页 ×0.65 后约 0.11m）。Unity `MotionPackId.Nvidia23KbShot=4`（`MotionPackLibrary.cs:14`）。另有程序 `kneeDrive`（蓄力段骨盆下沉 + 脊柱俯仰修正，脚锚点不动）。

| 关键帧 | 帧 / 时间 | 臂 / 前臂 / 肘 / 腕 | 脊柱 | 膝右 / 膝左 | 手球接触 | 鞋底 |
| --- | --- | --- | --- | --- | --- | --- |
| 举球 | f16 / 0.53s | 16° / 52° / 112° / 28° | 3.3° | 36° / 40° | 同 Jean（全身分支）：双掌中点 + z 前移 4.5cm；`curlFingers` 右 .16 / 左 .22 | 站姿锁定；跟抬角 `.36·push^4` rad（蓄满约 21°）；`kneeDrive` 骨盆下沉中 |
| 离手 | f20 / 0.67s | 38° / 65° / 28° / 17° | **11.5°** | 3° / 10° | `atRelease` 球交物理；手指放松同上；腕 17°（三包中最克制，未过度压腕） | 离地；`hy` 根高度起跳（约 0.11m，仍小于程序 0.14→0.31m） |
| 跟随 | f24 / 0.80s | 37° / 52° / 16° / 47° | 12.7° | 1° / 7° | 球已离手；压腕随挥进行中；辅助手微降 | 空中；足尖跖屈；脊柱后仰 12.7°（后仰特征帧） |
| 落地 | f30 / 1.00s | 22° / 73° / 82° / 73° | 8.7° | 44° / 51° | 球不在手；`tailFade` 交棒程序；站姿重锁 | 双脚重贴地；膝吸收 44°/51°（左右较对称）；`soleClearance` 复核 |

**验收要点**：三包中唯一连贯的后仰跳投：离手肘 28°、臂 38°（后仰臂角低）、脊柱后仰 11.5°→12.7°、下沉最深（dip 膝 71°/75°）、蓄力最慢（dip 0.40s）。落地帧肘 82° / 腕 73° 为自然回收姿态，无断层。接线时须保留 `kneeDrive` 口子，单播包不够。

## star1 / star15 / star3（通用跳投）——身体包 `textmotion0_shot.json`

模式：**仅身体**（`tripo-avatar.js:17/18/23`，`shotClipBodyOnly:true`）。41 帧，1.333s。Unity `MotionPackId.TextMotion0Shot=5`（`MotionPackLibrary.cs:15`）。**手臂全程程序解算**（`solveLimb` 按 AIBA 手臂方向），下表“臂/肘/腕”列程序值；包内手臂值仅作参考，运行时不用。躯干/下肢（脊柱/膝）取包。

| 关键帧 | 帧 / 时间 | 臂 / 前臂 / 肘 / 腕（程序） | 脊柱（包） | 膝右 / 膝左（包） | 手球接触 | 鞋底 |
| --- | --- | --- | --- | --- | --- | --- |
| 举球 | f17 / 0.57s | 27° / 77° / 51° / 78° | 13.9° | 19° / 15° | 体-only 分支：球心 = 双掌中点 lerp .42，保留原片手掌朝向；`curlFingers` 双手 .18；投篮手掌心球后方约 26°→40° 过渡 | 站姿锁定；跟抬角 `.42·push^2.2` rad；`groundedSole` 贴地；`kneeDrive` 有（三人共用） |
| 离手 | f22 / 0.73s | 57° / 57° / 5° / 72° | 13.0° | 10° / 9° | `atRelease` 球交物理；程序翻腕（鹅颈 72°，比三包动捕都夸张）；手指放松 | 离地；包无根运动，起跳靠程序层 |
| 跟随 | f24 / 0.80s | 48° / 46° / 8° / 65° | 11.0° | 5° / 3° | 球已离手；鹅颈保持高位；辅助手自然下放 | 空中；足尖跖屈 |
| 落地 | f33 / 1.10s | -36° / -18° / 26° / 3°（程序 Land 吸震峰值 pp=0.5） | 7.5° | 36° / 42° | 球不在手；`tailFade` 交棒程序；站姿重锁 | 双脚重贴地；膝吸收 36°/42°；程序 Land 阶段 `grounded`，鞋底压到 y=0 |

**验收要点**：三包中最干净的标准跳投（包内离手肘 18°、臂 60°、顶点肘 4°），但注意包内值≠运行时手臂值——验收手臂看程序列，验收躯干/下肢看包列。落地帧包内肘 110° 为包自带值，运行时手臂已交程序 Land 姿态（肘 26°），不要拿包值去卡画面。

## 程序对照（Unity `AvatarShotMotionController`，606 行）

Unity 侧三段投篮包**目前零调用**（ISSUE-01 现状，待 AGY 接线），实际投篮动画全是以下程序姿势。验收 Unity 画面时以本表为准，不要拿上表包值去卡 Unity 画面。

| Unity 阶段 | 对应关键帧 | 臂 / 前臂 / 肘 / 腕 | 脊柱 | 膝 | 球 | 鞋底 |
| --- | --- | --- | --- | --- | --- | --- |
| Charge（`lift=1`） | 举球 | 27° / 77° / 51° / 78° | 3.5° | 17.5°（蓄力中段深蹲膝约 66°） | 双掌中点 lerp .38 + 推向（上 .58 / 前 .81）·(球半径×.62+偏移) | 接地；`BakeMesh` 鞋底贴合 |
| Release（`ext=1`） | 离手 | 57° / 57° / 5° / 72° | 2.9° | 23° | 右手指尖 + 推向（上 .72 / 前 .69）·(球半径+偏移)；`ballHeld = progress < 0.75`，过 0.75 球隐藏 | 离地；起跳 0.14→0.31m；足尖跖屈 |
| FollowThrough | 跟随 | 48° / 46° / 8° / 65° | 2.3° | 18° | 不持球 | 空中；足尖跖屈；`jumpY` 0.31→0.03m |
| Land（吸震峰值 pp=0.5） | 落地 | -36° / -18° / 26° / 3° | 12.3° | 52° | 不持球 | 接地；`grounded`，最低鞋底压到 y=0；阻尼吸震 |

阶段时序（Unity 训练馆）：出手后 0–0.28s FollowThrough、0.28–0.68s Land（`TrainingGymShooterAnimator`）；Last Shot：age<0.14 Release、<0.42 FollowThrough、<0.82 Land。网页时序：release→apex 0.14s、→land 0.48s，`tailFade` 自 `timeAfterRelease` 0.44s 起。

## 手球接触总则

- **网页**（`tripo-avatar.js:1123-1247`）：持球时球心取双掌中点（全身分支 `guideW` 0.48→0，z +0.045m 前移避开额头/胸口；体-only 分支 lerp .42）；球半径 `BALL_R=.16`，画面缩放 `BALL_VIS=.78`（:76）。投篮手掌心：收球约 10° 仰角在球后方 → 下沉约 26° 仍在球后方发力 → 高点约 40° 沿出手弧线托球，绝不提前钻球底；辅助手全程贴球左侧（距球心 `br+0.012`，沿手方向 -0.068，x 不低于投篮手 +0.06），不越过投篮手、不掉到球底。手指：`curlFingers` 持球右 .16 / 左 .22（体-only 双手 .18），`fitFingers` / `clearShootingFingerSurface` 防插球。离手后：`snap=smooth(followAge/.092)`（`SHOT_WRIST_SNAP_DELAY=.092`，`src/rendering/motion.js:164`，与 `shot-motion.js:30` 的 `BALL_RELEASE_AT=.092` 对齐），腕由 `qSetR` 向 `qFollowR` 鹅颈下压，右手指放松至 .12+.18·snap，左 .22，辅助手微降。
- **Unity**（`AvatarShotMotionController.cs:420-448`）：`PositionHeldBall`——Charge 球在双掌中点 lerp .38；Release 球在右手指尖上方；`ballHeld` 在 Release 阶段 `progress<0.75`，FollowThrough / Land 不持球（球隐藏）。

## 鞋底总则

- **网页**（`tripo-avatar.js:325/340/523-620`）：jean、nvidia23、体-only 三人均有 `groundedSole`（蒙皮极值顶点 = 鞋底）；`plantShotFeet` 在蓄力/举球段锁定站姿（脚踝锚点 + 脚趾枢轴，`PLANTED_KNEE_YAW_LIMIT` 8°），跟抬角 nvidia23 `.36·push^4`、其余 `.42·push^2.2` rad；`soleClearance` 量化鞋底离地间隙（地面平面 `max(.02, contactGroundY)+.001`）。离手/跟随段离地；落地段 `plantShotFeet` 重锁站姿。nvidia23 是唯一带 `hy` 根高度的包（0.173m ×0.65 ≈ 0.11m）；jean / textmotion0 完全无根运动，起跳、脚底贴合、持球、阶段时序必须保留程序层。
- **Unity**（`AvatarShotMotionController.cs:150-164/374-379`）：平底足向（踝到趾 (0.05,-0.50,0.86)）；除 Release / FollowThrough 外均为 `grounded`，最低鞋底压到 y=0；空中段足尖跖屈 (0.04,-0.78,0.62)；Land 段阻尼吸震 + 手臂回摆。

## 验收阻塞与待确认项

1. **ISSUE-01 未解**：Unity 侧三段投篮包零调用入口（唯一播包入口 `MotionPackPlaybackDriver` 只播 `dances.json` 庆祝）。本卡是 Web 侧参考 + 程序对照，Unity 画面验收须等 AGY 接线后在 CharacterLab / TrainingGym 实测。
2. **Jean 肘异常（已知）**：离手肘 99°、跟随 100°，全程未伸直；举球脊柱前倾在 gather/dip 达 43°/49°。先在 Unity 播一遍看，或核对 markers/帧，可能是坏重定向。
3. **Jean 落地腕 139°（本卡新发现）**：落地帧腕角 139°，与离手 37° / 跟随 53° 断层，疑似动捕尾帧手腕失真；落地膝左右差 24°（62°/86°）。CharacterLab 实测项。
4. **未目视验证**：本卡全部数值为静态代码 + 本地验算（`shot-pack-glb-analysis.py`，三份 JSON 与冻结网页逐字节一致，md5 jean `8acfde18…`、nvidia23 `50760227…`、textmotion0 `42eb6976…`；GLB 绑定姿态 jean `fef757f1…`、nvidia23 `757519ad…`、star1 `1a61e9bd…`）。tt 未观察任何实机画面；关节角不是目视结果。
5. **star15 / star3**：与 star1 共用 textmotion0 包与程序手臂，本卡数值以 star1.glb 绑定姿态验算；三人体型若有差异，以 CharacterLab 实测为准。

## 参考来源

- 冻结网页 `71d3509`：`src/lab/tripo-avatar.js`（MODELS :17/18/23/31/35；`DANCE_BONES` :74；`curlFingers` :200；`groundedSole` :325/340；`plantShotFeet` :523；`soleClearance` :607；`retarget` :720；体-only 分支 :897-964；全身分支 :1063；持球 :1123-1199；跟随 :1200-1247；`BALL_R` :76）、`src/shot-motion.js:30`（`BALL_RELEASE_AT=.092` 等时序常数）、`src/rendering/motion.js:164`（`SHOT_WRIST_SNAP_DELAY=.092`）、`assets/dance/{jean_tmac_shot,nvidia23_kb_shot,textmotion0_shot}.json`
- Unity：`UnityProject/Assets/AiBA/Runtime/AvatarShotMotionController.cs`（606 行；阶段 :9-13；`EvaluatePhase` :126；Land :275；`PositionHeldBall` :420；`grounded` 贴地 :374-379）、`UnityProject/Assets/AiBA/Presentation/MotionPackLibrary.cs`（包 ID :13-15）、`TrainingGymShooterAnimator.cs`、`LastShotLiveController.cs`、`MotionPackPlaybackDriver.cs`（见 TT-AVA-01 调用入口总图）
- 前置成果：TT-AVA-01（五名球员映射表 + 调用入口）、ISSUE-01 跟进分析（程序 vs 动捕逐帧对照，见 `docs/TASKS-FOR-TT.md`「已完成（已验收）」）
