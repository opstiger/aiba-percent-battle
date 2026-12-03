# Rack Rush 契约 0.1.0

UNI-02 可在编辑器中读取 [回放样例](rack-rush-contract-v0.1.0.json)，按 `tick` 驱动训练馆的篮球、计时和 HUD。数据定义位于 [RackRushMessages.cs](../Assets/AiBA/Contracts/RackRushMessages.cs)。正式对局由玩法层产生同格式的快照和事件。

- 坐标使用米，Y 向上、进攻沿负 Z。篮圈中心为 `(0, 3.05, -8)`，管中心半径为 `0.30`，管半径为 `0.035`，内径为 `0.53`，球半径为 `0.16`。场景与玩法采用同一组坐标，无需反转 Z。
- 样例以 60 个逻辑步每秒推进。命令的 `tick` 是输入采样步，事件的 `tick` 是其发布步。暂停时逻辑步仍可接收恢复指令，对局剩余时间保持不变。相同逻辑步按序号消费。
- `BallReleased` 与同一步快照共享球的起始位置与 `shotId`。球在 `Flight` 阶段按快照插值。计分读取 `ShotResolved` 和快照，事件可用于播放得分效果。
- `runId` 在应用实例的一系列重试中递增。命令和事件各有独立的从 1 开始的序号，按顺序交付。游标拒绝重复序号、倒序消息和旧对局消息。接入时对照当前对局 ID 和快照步，忽略已应用或更早的快照。打开下一局时先调用 `BeginRun`，再接受新局的序号 1。
- 序列化枚举按源码顺序使用整数。新增值追加，重排或改义需要新契约版本。事件的 `made` 与 `points` 仅在 `ShotResolved` 时表示命中与得分。

样例球路来自冻结网页 `71d3509` 的室内物理函数，弧顶坐标 `[0, 2.6, -0.96]`、零力度误差，结果为空心。样例将轨迹接在第 30 步出手后，第一球普通命中计 2 分。样例中的输入步和快照是用于接线的时间表，完整网页对局回归仍由 FZ-02 采集。

验收入口为 Unity 批处理中的 `-executeMethod AiBA.Tests.Integration.RackRushContractCheck.Run`。会核对序列化、训练馆尺寸、离手与计分、重复消息和重试后旧消息。

## 网页对照 FZ-02

[网页对局和球路参考](rack-rush-web-reference-v2.49.16.json) 包含正式入口 Classic、室内弧顶、库里、normal 难度的指令、离手起点、逐球判定、暂停供球、晋级、整局结算和重试记录。浏览器在理想力度下触发出手。该局第一关 10 投 10 中、22 分晋级，第二关零出手超时。旧网页版在蓄力压哨时可能提前结算，见 [迁移待办](../../docs/IOS_UNITY_MIGRATION_BACKLOG.zh-CN.md)。

从迁移分支的仓库根目录运行。命令默认静音并将网络请求限制在本机游戏服务。

```sh
AIBA_RACK_REFERENCE_OUT=/tmp/aiba-rack-rush-web.json node scripts/rng-determinism.test.mjs --rack-rush-reference
```

Unity 球物理对照使用同一米制坐标。空心、打板、涮筐进、弹出和未命中的布尔结果及碰撞事件顺序应一致。固定采样点误差预算为球心距离 5 毫米，入网或结算事件时间误差预算为 1 个 60Hz 逻辑步。出手步必须与同一步的事件和快照一致，跨引擎不以浏览器轮询到的剩余秒数或实际帧时间作逐值断言。按测试场景对比计分、花球、暂停冻结和重试清零。

## 室内 C# 球路对照 CORE-01

独立 C# 玩法模块可用 IndoorShotLauncher 从标准出手点、飞行时间、标准化力度误差和调用方提供的横向误差及随机样本生成初速与旋转。IndoorBallFlight 根据相同输入计算事件和可取样的轨迹。样例覆盖室内软筐和三档难度。持球动画、重力场景变体及整局状态由后续接入验收。

在 Unity 批处理中执行 AiBA.Tests.Integration.IndoorBallFlightCheck.Run。它读取本页的网页数据，比较三档难度的九组出手输入，以及五种球路的比赛结果、碰撞顺序、事件时刻和轨迹采样点。

## Classic Rack Rush 隔离对局 CORE-02

玩法层接收 CTR-01 指令。每次开始或重试使用递增的 `runId`、`sequence=1`、`tick=0`。之后按当前 `Tick` 提交指令，由调用方每秒调用 60 次 `Advance()`。表现层读取 `Snapshot()` 和按序发布的 `Notices`，消费后调用 `ClearNotices()`。可开投与球架库存分别由 `CanShoot` 和 `RackStock` 提供。比赛结算由 `LevelResults` 提供。暂停冻结比赛时间、供球和球路，输入时钟继续推进。

执行 `AiBA.Tests.Integration.ClassicRackRushCheck.Run`，对照冻结网页的随机数值、normal 首关 10 投 22 分和第二关无出手超时。测试另外覆盖花球、暂停供球、压哨成功计入结算、退出菜单后再开局，以及用固定力度跑通六个回合，包括 Final Rush。测试采用固定室内出手点和蓄力参数。真实触控、动作驱动的供球节奏及进阶关打隐藏力度条的显示规则随场景接入验证。

## INT-01 训练馆正式对局接线

TrainingGymRackRushDriver 装配一个真实 Classic Rack Rush 对局，接收现有 RackRushCommandAdapter 事件，并将结果交给 RackRushScenePresenter。默认原型用网页冻结样本的室内弧顶、库里出手参数和 normal 难度。进入真实模式时，驱动停用旧样例循环。

- 将组件加到场景现有的触控和篮球显示节点，同一个节点保留 RackRushCommandAdapter 和 RackRushScenePresenter。将同一颗手持球绑定到 TrainingGymRackRushDriver 的 heldBallVisual。飞行球继续使用 presenter 现有引用。
- HUD 的开始、重试和退出使用 StartInteractiveRun、RetryInteractiveRun 和 QuitToMenu。暂停和恢复仍由触控适配器发指令。HUD 从 IsInMenu、IsResultVisible、Session.Current 和 Session 的各字段取真实状态。
- 真实蓄力显示读取 Session.Charge01 和 Session.PowerMeterVisible。第三关经过十秒后隐藏力度条，第四关出手五次后隐藏，第五关和最终回合始终隐藏。Session.RackStock 表示架上实体球数。准备状态读取 Session.CanShoot，松手后的短暂待离手状态读取 Session.ReleasePending。手中花球标识读取 Session.IsMoneyBallInHand，包含这段待离手时间。关卡目标、当前关分数及最终结算分别读取 LevelTarget、LevelScore 和 LevelResults。
- 驱动会在 BallReleased 当步用手持球的位置显示出手，并在接下来约 0.25 到 0.50 秒平滑贴合物理球路。球的位置与命中判定仍从标准出手点开始计算。驱动复用 presenter 的飞行球作为外观模板，连续投出时会复用其他飞行球显示对象。场景交付只需设置原有的手持球与飞行球引用。
- 这版真实玩法固定为弧顶的室内 Classic。正式 HUD 需要将该模式的投篮点控件固定在弧顶，并根据 Session.RackStock 更新实体球架。角色及手持球的绑定姿势在正式场景复核。

Unity Metal Play Mode 入口为 AiBA.Tests.Integration.TrainingGymLivePlayModeCheck.Run。回归在训练馆场景的测试实例上安装正式组件，验证真实计时、拒绝过早输入、命中、未命中、后台暂停、双球并行、超时和重试。检查包括待离手仍持球、离手时画面位置贴合手部、飞行与备球并存、两颗飞行球独立结算和回收。可设置 AIBA_TRAINING_GYM_CAPTURE 输出比赛机位和侧面截图。

正式场景交付使用 AiBA.Tests.Integration.TrainingGymLivePlayModeCheck.RunWiredScene。它直接打开 Git 中保存的场景，检查唯一启用的真实驱动、触控、飞行球以及同一颗手持球，然后复跑实际对局。通过此项后，从游戏内的开始按钮手动再走一遍，确认 HUD 的目标、球架、暂停、结果页和重试都读取真实对局。

## G3 供球助理

在训练馆表现层读取 RackRushSession.TryGetRefill。返回 true 时，SlotIndex 对应 BallRackStockVisual 使用的从零开始槽位顺序，Progress 从 0 推到 1，随同一比赛时钟暂停。玩家若继续取球，下一颗球的目标槽可能变化。接口返回 false 且球架库存增加时，放球完成，由球架原有库存显示接替手中球。重试、离场或计时结束时停止该表现。保留玩法库存作为位置与计分的依据。

训练馆使用冻结网页的 `assets/models/passer_qingzi.glb`。Unity FBX 由原模型、骨架和权重转换，材质使用原包内的颜色贴图。晴子在球架近端双手放球。连续快投出现多个空位时，球经空槽滚到目标位，随后由库存显示接管。

复跑 `AiBA.Tests.Integration.TrainingGymLivePlayModeCheck.RunG3WiredScene`。检查实际场景里的投篮阶段、手部离手、球架间距、晴子运球位置、暂停冻结、入架交接、两球并行、结算和重试。设置 `AIBA_TRAINING_GYM_CAPTURE` 可记录正面、侧面、比赛机位和助理近景。双人交叉验证另外执行 `AiBA.Tests.Presentation.AvatarMotionVerificationCheck.Run`、`AiBA.Tests.Presentation.CharacterContactVerificationCheck.Run` 和 `AiBA.Tests.Integration.AvatarSoleContactCheck.Run`。
