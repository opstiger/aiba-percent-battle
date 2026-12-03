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

训练馆进入互动对局时创建一个 AiBA.Bootstrap.RackRushSession。创建时传入场地的出手参数、难度和该局种子。由训练馆唯一活动控制器每帧传入经过的秒数，调用 Advance。驱动内部以 60 Hz 推进，不足一步的时间留给下一帧。开始或重试清空上一局和时钟的小数余额。样例控制器与回放器在进入真实对局时停止驱动。

- 先让 presenter 以新 runId 开局，再将 Start 或 Retry 指令交给 session。订阅 SnapshotPublished 和 NoticePublished。每个快照把其 tick 和暂停状态同步回触控适配器，是否继续收输入由 AcceptsInput 决定。
- 触控仅在 CanShoot 为真时发 BeginCharge。真实蓄力进度读取 Charge01。HasHeldBall、BallInFlight 分别控制手上和飞行中的球，二者可能同时为真。按 RackStock 显示球架的实体库存，手上的球不计入库存。
- HUD 从 Current 读取关卡、总分和剩余时间，从 LevelScore 和 LevelTarget 读取本关进度。按 Attempts、Makes 和 LevelResults 绘制结算，Completed 表示打完 Final Rush。
- 返回菜单时调用 Leave，再将触控标记为非活动。进入下一局仍使用递增的 runId；前一局的延迟指令会被拒绝。

在 Unity 批处理中执行 AiBA.Tests.Integration.RackRushLiveCoreWiringCheck.Run。它使用 TrainingGym 场景已绑定的触控和篮球显示组件，覆盖 120 Hz 下的固定步时钟、命中、未命中、飞行与备球并行、暂停、超时、退出及重开。正式场景的启用与 HUD 绑定由场景负责人接入。
