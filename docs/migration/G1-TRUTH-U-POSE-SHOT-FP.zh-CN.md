# 23 号姿态、手球与第一人称源码真源包

- 任务 U-POSE-01、U-POSE-02、U-SHOT-01、U-FP-01。实现 Codex / gpt-6.1-terra，独立复核 Marvis。
- Web 冻结 `71d350909d13859c5ad2626d4e6cedce5ad33c3c`，用户实测 iOS `1.0.26 (36)` / `a61de62e`，源码盘点基于 `42abb73e`。
- 当前为 G1 取证，以下把代码事实与尚待采集的运行数据分开记录；未运行真实输入和视觉对照，未签通过。

## 共同的运行时写入矩阵

| 对象/阶段 | 当前写入者与时机 | 已核实关系与缺口 |
| --- | --- | --- |
| 当前球员 | `Presentation/PlayerRosterSwitcher.cs:87-118` | star30 使用场景原射手；其他角色实例化 `Resources/AiBA/Avatars/<id>`，隐藏 prefab 的 `profile.heldBall`，添加射手动画组件。需核真实局内两球引用身份及有无额外重新绑定。 |
| 程序骨、手指、脚、持球引用 | `Runtime/TrainingGymShooterAnimator.cs:34-106` 的 LateUpdate → `AvatarShotMotionController.EvaluatePhase`；后者第 429、567 行 | 并非任务卡所写的 Update。EvaluatePhase 在所驱动角色上复位骨骼并设姿势，最后进入 PositionHeldBall；球引用不存在或对象未 active 时直接返回。 |
| 23 号 clip | `Presentation/MotionPackPlaybackDriver.cs:15,113,214,277-300` | Order 1500 的 LateUpdate 在常规顺序之后，以 `nvidia23_kb_shot` 覆盖绑定骨骼。脚趾被 mask，随后 `EnforceGroundedBindSoles`。是否同帧改变掌部最终位姿，需在正式入口逐帧捕获。 |
| 球可见性与释放采样 | `Bootstrap/TrainingGymRackRushDriver.cs:162,342-350,390-394` | Driver Update 发布 BallReleased 时读取自己的 `heldBallVisual`；根据 Session 设置显示。对象引用与新生成角色的 `profile.heldBall` 是否一致，需运行时记录实例 ID、父节点和 world pose。 |
| 飞行球 | `Runtime/RackRushScenePresenter.cs:159-177` 与 `TrainingGymRackRushDriver.cs:397-425` | Presenter 可设置飞行球坐标与显示，Driver 按 ShotId 对飞行视觉球加释放偏移并逐步淡出。不同球对象也承载球架及并发飞球，必须逐一辨认用途。 |
| 相机 | `Runtime/TrainingGymCameraRig.cs:60,87,90-119,246` | LateUpdate 更新视角；第一人称隐藏选定 anchor 下 Renderer。当前没有明确排序保证其晚于所有骨写入。 |
| 独立路径 | `Bootstrap/LastShotLiveController.cs:747`、`Presentation/PercentBattleOpponentVisualController.cs:629` | 各自调用 EvaluatePhase。修改共享组件须覆盖绝杀和对手调用，分别核验，不能把它们当当前玩家球对象。 |

集成 owner 已批准的目标顺序：输入与模拟 → 程序姿态 → 对应角色 clip → 脚底与手部修正 → 活跃射手手球锚点 → 离手采样 / 飞行球交接 → 相机与显示。实际实现必须处理释放事件在 Update 发出、最终骨姿在 LateUpdate 生效的跨阶段问题。现有实现的最终写入者仍需运行核实，此处记录的是目标顺序批准。

## U-POSE-01 主体骨架

1. **Web 行为。** `src/config.js:171,176` 的 star30 为 flow=1、followHold=.38、releaseArmAngle=52°、releaseElbowFlex=17°；nvidia23 为 flow=1、followHold=.44、releaseArmAngle=57°、releaseElbowFlex=20°。`src/lab/tripo-avatar.js:30-31,300,818-865` 选择 `nvidia23_kb_shot.json`、缓存绑定姿态并按角色计算骨骼。程序动作由 `src/rendering/motion.js:874-940,942` 和 `src/shot-motion.js` 状态驱动。
2. **CSS/DOM。** 关节本身为 Three.js 场景模型，无独立 CSS/DOM；从正式菜单选同一角色、场馆、模式和镜头，并记视口、DPR、FOV。
3. **覆盖。** 共同矩阵中的程序骨 → 23 号 clip → 脚底后处理；额外叠加动作及暂停状态需运行核实。
4. **资产。** Web `assets/models/nvidia23.glb`、`assets/dance/nvidia23_kb_shot.json`；Unity 有 `Content/Models/nvidia23.fbx`、`Assets/Resources/AiBA/Avatars/nvidia23.prefab` 和 `Resources/AiBA/Motions/nvidia23_kb_shot.json`。FBX 与 Web GLB 的转换关系和 bind pose 需对照记录，不能由同名判为几何一致。
5. **消费点。** 首页选 23 → PlayerRosterSwitcher → TrainingGymShooterAnimator → AvatarShotMotionController → MotionPackPlaybackDriver。具体游戏对象和组件实例用正式路径确认。
6. **验收。** 月球百分竞速进局，站姿正/侧/背，再举球、离手。肩肘髋膝踝 ≤2 cm、上/前臂仰角 ≤2°；同源坐标、站位和相位。TT-AVA-04 为 star30 数值推导，不能直接作为 23 号目标；缺 23 号 Web 骨坐标与实测同帧。

## U-POSE-02 手指、腕与鞋底

1. **Web 行为。** `src/rendering/motion.js:152-165` 持球手基准 (0,-.29,.01)，压腕延迟 .092 s、持续 .13 s；`:169-187` 举球 shooting 肩 (-.285,1.36,0)、臂长 .330734607 / .276592301、手指 curl .28，guide 肩 (.3141,1.36,0)、臂长 .305539539 / .307871632、curl .18。`src/rendering/characters.js:588-594` 的 ballGrip 局部位置 (.012341,-.108954,-.193745)。
2. **CSS/DOM。** 无单独 CSS，记录画面安全区、正侧近景及实际投篮机位。
3. **覆盖。** `AvatarShotMotionController.cs:491-565` 计算掌面与手指，`:567-655` 可按球面推球及旋转辅助手上臂；23 号 clip 在其后可能覆写。脚由程序骨和 clip 后处理共同影响。矩阵所列实例与顺序待正式运行核验。
4. **资产。** 同 U-POSE-01；Web 模型 23 号已补 HandMiddle1，clip 是否含各指关节必须实际检查。Unity FBX 骨名、绑定姿态和手指权重需逐项记录。
5. **消费点。** 同主体骨架；PositionHeldBall 中 inactive guard 和不同球引用需要与正式场景连线一起确认。
6. **验收。** 真实持球连续 12 帧、离手后压腕 8 帧，正侧对照，鞋底 ≤2°、离地 ≤3 mm，指腹距球 0–5 mm。卡片写的腕到球心 .2226 m ±5 mm 是 Web 程序 handRoot 到 ballGrip 的局部模长，不能未经坐标与骨骼映射验证直接套给每个 FBX 腕骨或写成掌面距离；先采 Web 的 23 号实际腕/球坐标及球面接触。

## U-SHOT-01 持球与离手

1. **Web 行为。** `src/shot-motion.js:30,423-430,683-697` 把 pBall 挂 player.ballGrips[0]，位置归零；动作更新后 followAge ≥ .092 s 执行 pending release。松手与离手有 .092 s 间隔。视觉球的源挂点见 U-POSE-02。`src/gameplay/shots.js:466` 出手时调用 `ballWorldPos(p0,true)`；`src/rendering/camera.js:947-957` 优先查询蒙皮角色的 `heldBallPosition`，失败才读 pBall 世界坐标。`src/lab/tripo-avatar.js:1497-1503` 在匹配玩家且持球时重新 retarget 并返回 state.ballWorld。23 号实际离手点不能只追踪方块球锚点。
2. **CSS/DOM。** 无单独 CSS；需要记录菜单操作、按住时间、松手事件和比赛视口。
3. **覆盖。** 共同矩阵中 heldBall 位置、visible、flight visual 的写入跨多个对象；不能仅依据变量名判定三个独立实例。Release 回调在 Driver Update 里采样，动作 clip 发生在 LateUpdate，存在时序差。
4. **资产。** 游戏球实体和球架球由正式场景资源承载；Web 球几何、贴图与材质映射需要对照 `src/rendering/characters.js:913-917` 及实际场景引用。角色资产同 U-POSE-01。Web 和 Unity 的 `nvidia23_kb_shot.json` SHA-256 均为 `61b96fab16c1309dc575e0b71f7989311f78175ae95b771b086cf94b8983270a`，文件相同仍需验证实际骨绑定。
5. **消费点。** 真正入口 → driver/session 通知 → presenter/driver 显隐与飞行 → 动画设置持球；以对象 ID 和阶段跟踪在 23 与 30 两条路径确认引用。
6. **验收。** 从接球到释放连续至少 30 帧，记每帧球心、腕点、显示对象 ID 及离手事件时间；离手首帧位移 ≤该帧球速 × 1.2 帧长。腕距门禁须按 U-POSE-02 先核坐标口径。

## U-FP-01 第一人称

1. **Web 行为。** `src/shot-motion.js:158-192,214-262,410-417` 镜像 `player.arms[0/1]`，只保留肘部子树、跳过 pBall 拷贝；每帧同步 transform / 材质，装备结构变化重建；第一人称显示球挂镜像 ballGrip。menu、diff、pregame 等演出状态隐藏；经典动作有旧手模兜底。
2. **CSS/DOM。** 第一人称手臂属于 3D，非 CSS。以相同竖屏有效区域、FOV 与可见状态测 NDC；Web `src/rendering/camera.js` 为相机源。
3. **覆盖。** 玩家程序姿态及 clip、镜像同步、ballGrip、相机分别写入；目前 Unity 的 SetCameraPreset 只切射手 Renderer，不能推断所有角色和其他表现组件均不存在，须运行时列举。
4. **资产。** Web 镜像源为 `player.arms` 的节点树，按其实际几何/材质及装备取证；iOS 当前为蒙皮 FBX，需确认前臂网格拆分方式能否保留原始动画、装备和肤色，不引入替代手模。
5. **消费点。** 正式比赛视角切换 → TrainingGymCameraRig → 活跃射手/相机；FPS 显示部件须由最终姿态同步并覆盖切人、装备、隐藏演出、切回第三人称。
6. **验收。** 23 号及 star30 在持球、举球、离手对照正侧与竖屏第一人称；投篮腕 NDC 差 ≤画面宽高 3%，双前臂可见，球角直径 10.7–12.5°。TT-AVA-05 为 star30 参考，23 号取本人的 Web 同帧。真实路径与 iPhone 画面仍待采集。

## U-POSE-03 三项真机缺陷 · 根因与落地（2026-12-07）

| # | 现象 | 根因（代码级） | 落地修复 |
|---|---|---|---|
| ① | 站立待机脚踝角度异常 | `AvatarShotMotionController.EvaluatePhase` 的 `LockFootToBindSole`（世界空间 bind-sole）写在骨骼混合**之前**；只要 `blendFactor < 0.999`（待机 `idleClock` 0.35 速度、相位切换、Catch 稳态都会命中），随后的「全部骨骼 Slerp 回 prev」会把脚的 localRotation 搅回去，脚掌不再平贴 | 混合结束后再执行一次 `LockFootToBindSole(Right/LeftFoot, airbornePlantarDeg)`，保证最终写入世界空间朝向；`airbornePlantarDeg` 在 Release/FollowThrough 仍按原曲线，不会把腾空姿态锁死 |
| ② | 拿球/蓄力期间篮球消失，出手才出现 | 持球是默认射手的层级子物体，切人时 `PlayerRosterSwitcher.SelectPlayer` 先 `defaultSceneShooter.SetActive(false)`，球随之隐藏；飞行球要等出手才创建 → 蓄力全程无球 | 新增 `DetachHeldBallFrom(shooter)`，切人前把在用的球 `SetParent(null, true)` 提升到场景根（保持世界变换），绑定到新射手后 `SetActive(true)`；回切默认射手同样先摘球，杜绝球被挂在已隐藏的层级下 |
| ③ | 手掌手指跟球面穿模 | 贴合基准（`palmFraction` 0.68/0.38、掌法线 `up*.86+forward*.51`、Slerp 0.35）是按 star30 一套手型标定；卡片里 0.2226 m 是 Web handRoot→ballGrip 局部模长，未经坐标/骨骼映射不能套给每个 FBX 腕骨 | `EnforceFingerBallSurfaceClearance` 增加自适应兜底：小穿透沿掌法线推开；推开量 > 3 cm 说明该角色基准不成立，改为「球面贴到穿透最深的指关节 + `minSafeRadius`」，零穿透且不浮空 |

- 编译状态：`Unity 6000.3.29f1 -batchmode -quit` 通过，0 error CS。
- 待办：`UPoseShotFpParityCheck` 与真机截帧仍需在 11 个角色上逐一复跑，③ 的自适应分支要在实测数据里确认触发率（若普遍触发，说明 palmFraction 需要按角色表改成实测值）。

## G1 待补与交接

- 2026-12-07 执行现有 `tools/capture-fz03.mjs --characters nvidia23`，Chrome `--mute-audio` 并预注静音脚本，结束后浏览器关闭。四阶段正侧八帧及遥测在 `artifacts/g1-pose-web23/`，运行源文件与冻结 Web 对照文件无 Git 差异。该脚本的角色样本在 indoor 的三分大赛 round 状态，使用合成按键并切机位采集，作为基线诊断，不代表月球百分竞速正式路径或 iPhone 结果。
- 样本按住约 372.4 ms；遥测标记 ready 的 pBall 到 RightHand 距离 .3037 m，set_point 为 .2600 m。数据使用的是程序 pBall 和蒙皮手骨，且 set_point 的 pendingRelease 标志为 false，不能据此认定该帧就是实际最高点或映射到蒙皮渲染球。它提示 .2226 m 作为所有角色 FBX 腕距门槛缺少依据；需从 Web `AIBATripo.heldBallPosition` 同帧确认可见球与实际蒙皮腕再定。
- 场景序列化引用核对（本地 `1c8afa1f`）：`TrainingGym.unity:1585,1611-1612,4218-4252,4620` 表明 Driver 与 Presenter 的 heldBallVisual 均为场景 GameObject `1514455469`（Transform `1514455470`，原射手 profile 的 heldBall 也指向此 Transform），飞行球为独立 `FlightBasketball` Transform `925934257`。23 号 `Assets/Resources/AiBA/Avatars/nvidia23.prefab:15,151` 的 profile 则指向 prefab 内的另一 Transform `2380560301091590815`。切人时 `PlayerRosterSwitcher.cs:96-119` 关闭原射手、实例化 23、关闭其参考球；新射手动画调用 EvaluatePhase 时传 `controlBallVisibility=false`，`AvatarShotMotionController.cs:567-571` 因其球 inactive 而退出位置计算。上述是序列化数据与代码推导，尚需正式场景运行时核对有无其他重绑或重启用。
- 运行时实例核对：静音 Unity 6000.3.29f1 隔离工程 PlayMode，加载正式 `TrainingGym.unity`，由 `PlayerRosterSwitcher.SelectPlayer(1)` 生成 23 号，`SelectMode(RackRushSpeed100)` / `StartInteractiveRun()` 开局。待机帧 353 的对象如下，ID 为该次 Unity 进程的 GameObject 实例 ID，不能跨进程复用。

  | 引用 | 实例 ID | activeSelf / activeInHierarchy | 父节点 |
  | --- | ---: | --- | --- |
  | 当前球员 ActiveShooter_nvidia23 | -87480 | true / true | 无 |
  | 23 号 AvatarBodyProfile.heldBall | -87646 | false / false | ActiveShooter_nvidia23 |
  | Driver.heldBallVisual | 74522 | true / false | star30_Root |
  | Presenter.heldBallVisual | 74522 | true / false | star30_Root |
  | Presenter.FlightBallTransform 的 GameObject | 74390 | false / false | TrainingGymRoot |

  `artifacts/g1-unity-instance/aiba-g1-unity-instance.log` 记录了同一进程发出蓄力/松手命令前后的帧和位置。探针经组件 API 开局，尚无 UI 手点证据；首次探针未记录 phase、命令序号或发球结果，不能判定蓄力和离手已真实发生。补录这些字段的重跑因另一项 Unity 导出持锁而等待，未改共享工程。该隔离副本包含采集时工作区内容，涉及的场景、23 prefab、Driver、Presenter、Roster、Animator 和动作控制器文件 SHA-256 与本地 4a30c809 时一致；不将它冒充 36 号设备构建。
- 同一隔离副本重跑先等待 `IsPregameLocked=false`（9.2 秒），之后通过实际 `RackRushCommandAdapter` 输入并记录：Ready 帧 545，23 号实例 **-20936**，23 自带持球 **-21102**（inactive）；Driver 和 Presenter 同指旧射手持球 **31238**（activeSelf=true、activeInHierarchy=false），FlightBall **31106**（inactive）。BeginCharge sequence=2 后帧 572 为 Charging；Release sequence=3 后帧 574 为 Flight、attempts=1，FlightBall 31106 activeInHierarchy=true。23 自带球与原射手球在蓄力期均不可见。原始日志与对应探针在 `artifacts/g1-unity-instance/recheck-after-pregame.log`、`G1ObjectProbe-final.cs`。复现从真实训练馆与驱动器 API 进入，手点 UI、iPhone 构建与飞行轨迹视觉仍待独立验证。
- 补齐当前球员、持球、飞球、球架球的实际实例关系，确认 23 号自身 profile 与 driver 是否指向同一对象。
- 补冻结 Web 的 23 号正/侧/背待机和关键帧坐标、NDC、实际按键时间，验证 .2226 m 在不同骨架的适用性。不得将 star30 推导表直接作为 23 号实测。
- 补 Web 球资产完整来源和设备录制方案。共同矩阵由集成 owner 核验签字后，四卡进入实现；验收由 Marvis 独立执行。

## 23 号 Web 连续采样 · 蒙皮球与骨骼

冻结源码与 `71d3509` 对照无变更；运行环境为 indoor 练习 `round`、seed 20261203、合成按住约 822 ms 的诊断采集。Chrome 静音，采样调用 `AIBATripo.heldBallPosition` 并记录成功状态。坐标为 Three.js 世界坐标，单位米。完整逐帧原始数据见 `artifacts/g1-web23-series-verified/telemetry.json`。

| 样本 | 自按下 / 松手后 ms | 球来源 | 球心世界坐标 m | 右腕到球心 m | 左腕到球心 m |
| --- | --- | --- | --- | --- | --- |
| 蓄力初 | 16.5 / 尚未松手 | skin-held | (-0.0172, 1.4175, -0.3932) | 0.1607 | 0.2499 |
| 最后持球采样 | 888.1 / 66.3 | skin-held | (0.1306, 1.9250, -0.2798) | 0.1563 | 0.3081 |
| 首次观测飞行 | 1084.7 / 262.9 | in-flight | (0.1204, 1.9646, -0.3250) | 0.0784 | 0.4083 |

| 蒙皮骨骼（世界坐标 m） | 蓄力初 | 最后持球采样 | 首次观测飞行 |
| --- | --- | --- | --- |
| RightArm | (0.1866, 1.5143, -0.1269) | (0.1933, 1.5102, 0.0110) | (0.1827, 1.5512, -0.0219) |
| RightForeArm | (0.1776, 1.3043, -0.1160) | (0.2051, 1.5536, -0.1945) | (0.1659, 1.6854, -0.1830) |
| RightHand | (-0.0195, 1.3597, -0.2433) | (0.1986, 1.7905, -0.2382) | (0.1380, 1.8903, -0.3068) |
| LeftArm | (-0.2133, 1.5181, -0.0261) | (-0.0852, 1.5232, 0.2215) | (-0.0958, 1.5588, 0.1919) |
| LeftForeArm | (-0.3222, 1.3730, -0.1327) | (-0.1106, 1.6597, 0.0633) | (-0.2395, 1.5860, 0.0406) |
| LeftHand | (-0.2333, 1.3016, -0.3451) | (-0.0737, 1.8653, -0.0569) | (-0.1133, 1.7687, -0.0535) |
| Hips | (-0.0013, 1.0128, -0.0497) | (0.0584, 0.9178, 0.1106) | (0.0445, 0.9557, 0.0722) |
| RightUpLeg | (0.1037, 0.9513, -0.0764) | (0.1417, 0.8566, 0.0411) | (0.1268, 0.8942, 0.0018) |
| RightLeg | (0.1729, 0.5303, -0.1365) | (0.1617, 0.5245, -0.2328) | (0.1590, 0.5336, -0.2318) |
| RightFoot | (0.2445, 0.1644, -0.1137) | (0.2417, 0.1760, -0.1248) | (0.2397, 0.1826, -0.1324) |
| LeftUpLeg | (-0.1056, 0.9499, -0.0237) | (-0.0322, 0.8554, 0.1689) | (-0.0462, 0.8937, 0.1308) |
| LeftLeg | (-0.1576, 0.5246, -0.0690) | (-0.1722, 0.5367, -0.0852) | (-0.1730, 0.5448, -0.0880) |
| LeftFoot | (-0.1743, 0.1559, -0.0105) | (-0.1773, 0.1685, -0.0222) | (-0.1794, 0.1757, -0.0301) |

最后持球采样为松手后 66.3 ms；首次观测飞行是松手后 262.9 ms，间隔 196.6 ms。采样包含浏览器渲染与模型 retarget 开销，无法从这两帧推断精确离手首帧、最高点或落地。首帧右腕距显示球心为 0.1607 m，最后持球为 0.1563 m。卡片中的 .2226 m 是不同挂点口径。须继续采真实离手相邻帧，不能把飞行帧腕距当持球目标。
