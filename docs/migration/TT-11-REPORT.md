# TT-11 完成报告 · iOS Taptic Engine 细腻触觉反馈 1:1

- 任务：TT-11（P1，Day-2 队列第 6 项，最后一项）
- 执行：Muse (tt)，2026-12-07 08:53–09:02 CST
- 授权：虎哥 2026-12-07 07:35 亲口确认 Wave 3–6 全做 + Day-2 新队列
- 基准：冻结 Web v2.49.16（`71d3509`）：`src/haptics.js`（3,227 字节）；Unity 现状：`IosHapticsBridge.cs`（1,730 字节）+ `Plugins/iOS/AibaHaptics.mm`（1,121 字节）+ `TrainingGymAudioHaptics.cs`（11,863 字节）
- 状态：已写完并取回验证。**未在 Unity 里编译过**（VM 上无 Unity、无 C# 编译器），待 Codex / AGY 在 Unity 里编译验证、挂接场景、真机震感验证。

## 1. 交付文件

| 文件 | 字节数 | md5（取回副本实测） |
|---|---|---|
| `UnityProject/Assets/AiBA/Gameplay/AiBAIosHapticsRules.cs`（新建，145 行） | 6,973 | `c0ad6d9b9e30ae6e40a518c8245c26c3` |
| `UnityProject/Assets/AiBA/Gameplay/AiBAIosHapticsRules.cs.meta`（新建，GUID `8b472aea25e04c46adb0698da8a5535a`） | 59 | `2d96659c847da5be0d0084fc1656516e` |
| `UnityProject/Assets/AiBA/Presentation/AiBAIosHapticsEngine.cs`（新建，336 行） | 13,951 | `68d578a3021f392394f8f22db1ef3ee0` |
| `UnityProject/Assets/AiBA/Presentation/AiBAIosHapticsEngine.cs.meta`（新建，GUID `4dc93634775f43bcbd309e798e36b4b9`） | 59 | `916f86395dae42145810cdba69df556a` |
| `UnityProject/Assets/AiBA/Tests/Integration/Editor/AiBAIosHapticsCheck.cs`（新建，346 行） | 18,294 | `6436416f62200d4746491037d44f2825` |
| `UnityProject/Assets/AiBA/Tests/Integration/Editor/AiBAIosHapticsCheck.cs.meta`（新建，GUID `9e5c827cbba44cc2a7f1f99ecdb4c8d4`） | 59 | `e22baf9e7062c53d2233e1a5c4a5e222` |
| `UnityProject/Assets/AiBA/Presentation/TrainingGymAudioHaptics.cs`（接线改动，11,863 → 12,086 字节，+223） | 12,086 | 取回核对，见 §4 |

- `.meta` 格式照 `ThreePointTournamentBracket.cs.meta`（`fileFormatVersion: 2` + GUID，无尾换行）。
- 自查：三份新文件括号/圆括号/方括号全部配平（规则 0 差值、引擎 0 差值、测试 0 差值）；规则文件零 `UnityEngine` 字样（`AiBA.Gameplay` 仍无引擎引用）；改后旧文件亦配平。

## 2. 布局说明——为什么是两个文件，不在 Gameplay/ 放 MonoBehaviour

与 TT-05/TT-07 同款分层（`AiBA.Gameplay.asmdef` 只引用 `AiBA.Contracts` 且 `noEngineReferences: true`——MonoBehaviour 在 Gameplay/ 里根本编译不过；`AiBA.Presentation.asmdef` 已引用 Contracts/Gameplay/Runtime/Bootstrap，均已实测确认）：

- **规则核 `Gameplay/AiBAIosHapticsRules.cs`**（`AiBA.Gameplay`，纯规则，无引擎类型）：Web 词表 1:1 + 五档原生震感枚举 `HapticPulse`（Light/Rigid/Heavy/Success/Error）+ 模式表（脉冲序列 + 间隔）+ 节流常数 + 冲击毫秒公式 + 甜区判定 + 关键时刻判定 + 连中阈值。
- **引擎 `Presentation/AiBAIosHapticsEngine.cs`**（`AiBA.Presentation`）：MonoBehaviour，订阅会话事件、守卫（静音/暂停/菜单/桥接开关/batchmode）、模式队列调度、公开触发方法。
- **测试 `Tests/Integration/Editor/AiBAIosHapticsCheck.cs`**：仓库现有写法（静态 `Run()` + `Require()` + `Debug.Log PASS` 的 headless editor check，与 TT-03/TT-04 的 Check 文件同款），无 NUnit（仓库里本就没有 NUnit 测试）。

## 3. 与 Web 的逐项对照（haptics.js）

| 项 | Web（冻结 v2.49.16） | Unity 本任务实现 | 出处 |
|---|---|---|---|
| 词表原则 | 普通事件轻（6–18ms）、关键时刻长、庆祝有节奏 | 五档原生震感 + 模式表，轻重长短对比保留 | haptics.js 头注释 |
| 砸框 | `rim: 16`，每颗球一次，全局 120ms 节流（`playerRimHaptic`） | `RimPattern` = Heavy 单次，`RimThrottleMilliseconds = 120`，同一节流窗口内重复触发丢弃 | haptics.js `playerRimHaptic` |
| 碰撞冲量 | `impactHaptic`：时长 `clamp(round(6+impulse*3.2), 6, 28)`ms，全局 90ms 节流，同一颗球可多次 | `ImpactMilliseconds()` 逐字对应（Python 复算：0→6、1.0→9、6.875→28、10→28、−5→6、NaN→6）；`OnRimImpact()` 记录 `LastImpactMilliseconds`，渲染为 Heavy（见 §5.2：Taptic 无时长控制） | haptics.js `impactHaptic` |
| 绝杀命中 | `clutchMake: [70,50,110]`（长震收尾，覆盖普通短震） | `ClutchMakePattern` = Heavy、50ms 间隔、Error；关键时刻命中时**替代**普通空心模式（Web 覆盖语义） | haptics.js `wireHapticMoments` |
| 英雄出手 | `heroShot: [25,40,70]`（最后一球出手瞬间递进震） | `HeroShotPattern` = Light、40ms 间隔、Rigid（由轻到重递进）；公开方法 `OnHeroShot()`，供 `HeroMomentScreenFxController` 调用（未擅自改该控制器） | haptics.js `wireHapticMoments` |
| 胜利庆祝 | `victory: [50,60,50,60,150]`（节奏渐强） | `VictoryPattern` = Success ×3，60ms 间隔（Web 的 3 次脉冲 + 两次 60ms 间隔；iOS 无法拉长单次时长，故三次等长） | haptics.js `wireHapticMoments` |
| 精力耗尽 | `exhausted: [40,30,50]` | **未映射**：Unity 没有体力/精力系统，无触发点 | haptics.js `HAPTIC_PATTERNS` |
| 关键时刻判定 | `hapticClutchNow()`：tiebreak 态；battle 任一方 ≥85；round/rackrush 进行中且 timer ≤10 | 引擎 `ClutchNow` 是 `ClassicRackRush.ClutchWindowActive` 的会话侧镜像（battle 任一方 ≥85，或剩余 ≤10s）；规则侧 `IsClutchByScore` / `IsClutchByTimer` 逐项可测。**Web 的 tiebreak 分支在 Unity 无对应物**（`ClassicRackRush` 无 tiebreak 态），见 §5.5 | haptics.js `hapticClutchNow` |
| 触发接线 | `wireHapticMoments` 包装全局函数（madeBall / startHero / startVictoryCine / startWinCine / startCelebrate） | 引擎订阅会话事件（`SnapshotPublished` 甜区边沿、`NoticePublished` 出手/结算/关卡/终场），不包装全局函数 | haptics.js `wireHapticMoments` |
| iOS 现状 | 注释明言 iOS Safari 不支持 `navigator.vibrate`，Web 震动只在安卓 Chrome 生效 | 本任务就是把这套词表搬到 iOS Taptic Engine（原生桥接已存在，见 §4） | haptics.js 头注释 |

任务书六档与 Web 的对应（任务书档位 → 本实现）：
- 蓄力进入甜区轻震 → `SweetZonePattern` = Light 单次，每次蓄力只触发一次（边沿检测，见 §4）。
- 出手瞬间清脆脉冲 → `ReleasePattern` = Rigid 单次（Rigid 是桥接里最锐利的冲击档）。
- 空心刷网双击 → `SwishPattern` = Success ×2，90ms 间隔（引擎定义：Web 无空心词条，双击间隔取 Web 冲击节流 90ms）。
- 打铁沉重撞击 → `RimPattern` = Heavy 单次（命中结算 missed 时触发）。
- 连中火焰 → `StreakFlamePattern` = Rigid、90ms 间隔、Success，阈值 3/5/8（TT-12 台词表）；里程碑命中时**替代**普通空心模式。
- 绝杀重震 → `ClutchMakePattern`（同上）；优先级：绝杀 > 连中 > 普通空心；打铁永远是 Heavy，与连中/绝杀无关。

## 4. 与现有 Unity 流程的接线点

**现状（改前）——`TrainingGymAudioHaptics.TriggerHaptic(bool light)` 的五个问题**：

1. 甜区与出手共用同一个轻震（`SweetSpotTick`）：`BallReleased` 也调 `TriggerHaptic(light: true)`，出手没有自己的脉冲。
2. 命中与关卡/终场共用同一个重震（`SwishSuccess`）：`ShotResolved` 命中、`LevelEnded`、`RunEnded` 全是同一个 cue。
3. **打铁零震动**：`ShotResolved` missed 分支只有音效，没有任何触觉调用。
4. **静音不守卫**：`TriggerHaptic` 只查 `Application.isBatchMode`，不查 `IsMuted`——静音玩家照样震。
5. **暂停不守卫**：整条触觉路径没有任何 `IsGameplayPaused` 检查（PIT-02）。
6. 甜区用硬编码蓄力带 0.68–0.80（TT-02 根因：HUD 硬编码 68%..80% vs 物理 `|error|<=0.5`）。

**桥接现状（已核实，复用，不另造原生调用）**：

- `IosHapticsBridge.cs`（`AiBA.Runtime`）：`HapticCueKind` 六档（SweetSpotTick / ReleaseSnap / SwishSuccess / RimClang / BuzzerRumble / HeroCelebration）；`Trigger(cue)` 守卫 `Enabled` 与 `Application.isBatchMode`，编辑器内记录 `LastCue` / `TriggerCount`；iOS 真机映射：SweetSpotTick→Impact(0) Light、ReleaseSnap→Impact(4) Rigid、SwishSuccess→Notify(0) Success、RimClang→Impact(2) Heavy、BuzzerRumble→Notify(2) Error、HeroCelebration→Notify(0) Success。
- `Plugins/iOS/AibaHaptics.mm`（已核实存在，1,121 字节）：`AibaHaptics_Impact(style)`：0 Light、1 Medium、2 Heavy、3 Soft（iOS 13+）、4 Rigid（iOS 13+）；`AibaHaptics_Notify(kind)`：0 Success、1 Warning、2 Error。主线程异步执行。

**接线改动（最小、可逆，默认关闭——不挂引擎时旧行为与改前完全一致）**：

1. `TrainingGymAudioHaptics.cs`（+223 字节，改动已在取回副本中核对在位，见 §7）：`TriggerHaptic` 顶部加一行——`if (AiBAIosHapticsEngine.IsTakeOverActive) return;`。引擎挂载并成功订阅后接管全部触觉，旧路径静默，避免双重震动；引擎未挂载时 `IsTakeOverActive` 为 false，旧路径原样工作。
2. 引擎订阅（`Start` + 播放态 `OnEnable` 重订 + `Update` 懒查找；`OnDisable`/`OnDestroy` 退订并清接管标志）：
   - `HandleSnapshot`：runId 变化时复位甜区脉冲标志并清空模式队列；`Charging` 相用会话 `Charge01*100` 与 `CurrentIdealPower` / `CurrentSweetZone` 做边沿检测（`|power-ideal| <= zone*0.5`，即 Web 空心判定式），进入甜区才触发一次；离开 `Charging` 相清标志。
   - `HandleNotice`：`BallReleased` → 出手脉冲；`ShotResolved` → 按 made / 连中（会话 `CurrentStreak`，结算时已更新）/ 关键时刻（`ClutchNow`）选模式；`LevelEnded` → 关卡结束单次 Success（保留旧行为）；`RunEnded` → 百分大战按 `LevelScore > OpponentScore` 判胜负（胜 → 胜利三连、负 → Error 单次），其他模式沿用关卡结束单次 Success（保留旧行为）。

**守卫（严守静音/暂停不误触）**：每次触发按序检查 batchmode → 桥接 `Enabled` → 静音 → 暂停 → 菜单，任一命中即返回 false 并记 `LastBlockedReason`（`batchmode` / `bridge-disabled` / `muted` / `paused` / `in-menu` / `rim-throttle` / `impact-throttle`）。静音读共享 PlayerPrefs 键 `aiba_ios_audio_muted`（与 `TrainingGymAudioHaptics.ToggleMute` 写的是同一个键，实时读，不缓存，故无需耦合音频对象）；暂停读驱动 `IsGameplayPaused`（PIT-02，含 LastShot 分支）；暂停时 `Update` 清空未播完的模式队列，恢复后不补播。菜单内（`IsInMenu`）不触发。

**公开触发方法（供其他控制器调用，均返回是否成功触发）**：`OnSweetZoneEntered()` / `OnRelease()` / `OnShotResolved(made, streak, clutch)` / `OnLevelEnded()` / `OnRunEnded(won)` / `OnHeroShot()` / `OnRimImpact(impulse)`，另有 `TryEnterSweetZone(power, ideal, zone)`（边沿检测，Check 可直驱）与 `PlayDueSteps(now)`（Check 显式驱动模式时钟，EditMode 无 Update 循环）。

**测试缝**：`MutedOverride` / `PausedOverride` / `InMenuOverride` / `TestNowSeconds`（可空，null = 实时值），生产代码不设；Check 全程用它们，绝不写真实静音偏好。引擎在 EditMode 下绝不订阅（`OnEnable` 仅在 `Application.isPlaying` 时重订，`Start` 在 EditMode 不跑），Check 已断言挂载后 `IsTakeOverActive` 仍为 false。

## 5. 已知取舍与后续（Codex/AGY）

1. **真空心 vs 打铁入筐分不出来**：`RackRushNotice` 只有 made/points，没有“是否擦框”字段——命中一律空心双击、失手一律打铁重击。真要区分需 `ClassicRackRush` 把首个球体接触种类（`BallEventKind.Rim/Board/Net`）随结算一起发布，那是合约改动，请 Codex/AGY 定夺，本任务不擅自改合约。
2. **Web 冲量 6–28ms 档位只记录、不渲染**：Taptic 没有时长控制；`OnRimImpact()` 把 Web 公式值记进 `LastImpactMilliseconds` 供诊断，渲染固定是 Heavy。**桥接缺一个 Medium 档**（原生 `Impact(1)` 存在，但 `HapticCueKind` 里没有）：要渲染冲量分级，需给桥接加一个 Medium 枚举值 + 一行 switch（Codex/AGY 一行改动），引擎随后可把 ≤10ms 映射为 Medium、>10ms 映射为 Heavy。
3. **桥接两档原生重合**：`SwishSuccess` 与 `HeroCelebration` 都映射到 `Notify(0)` Success。引擎因此不用 `HeroCelebration`，改用节奏区分（空心是 Success 双击、胜利是 Success 三连、英雄是 Light→Rigid 上升）。
4. **连中火焰模式是引擎定义**：Web 无连中震动；阈值 3/5/8 取 TT-12 台词表，模式 Rigid→Success 由本任务定，真机手感请 Codex/AGY 试震后调。
5. **Web tiebreak 分支无 Unity 对应物**：`ClassicRackRush` 无 tiebreak 态；`ClutchNow` 只覆盖 battle ≥85 与剩余 ≤10s 两半。若三分赛突然死亡也要算关键时刻，需 Codex/AGY 在赛制侧补判定。
6. **旧路径的静音 bug 未单独修**：`TrainingGymAudioHaptics.TriggerHaptic` 本身仍不查 `IsMuted`（它是静态方法，读不到实例的 `IsMuted`）。引擎挂载后该路径被接管标志静默，bug 不可达；引擎未挂载时保持改前行为。本任务不动旧静音逻辑，只加接管门。
7. **英雄开场未接线**：`OnHeroShot()` 已留出，`HeroMomentScreenFxController` 尚未调用它——请 Codex/AGY 在英雄运镜开场处接一行调用。
8. **未声称事项**：未在 Unity 里编译过；未挂接场景（引擎需 Codex/AGY 加到 TrainingGym 场景的活动 GameObject 上，如 `TrainingGymHudPlaceholder` 旁边）；未做真机震感验证；未 git 提交。

## 6. Codex / AGY 接下来要做的事

1. Unity 内编译，确认零报错（新文件在 `AiBA.Gameplay` 与 `AiBA.Presentation` 既有 asmdef 引用内，无需改 asmdef；`Gameplay` 仍无引擎引用；Check 文件在 `Tests/Integration/Editor` 既有 asmdef 引用内——该 asmdef 已引用 Contracts/Bootstrap/Runtime/Gameplay/Presentation）。
2. 跑 `AiBAIosHapticsCheck.Run()`（11 个 Verify 方法），确认 `[AiBA][TT-11] PASS ...` 日志。
3. 把 `AiBAIosHapticsEngine` 挂到 TrainingGym 场景（任意活动 GameObject）；确认挂载后旧路径静默（`IsTakeOverActive` 为 true，甜区/出手不再双震）。
4. 真机验证各档手感：蓄力进甜区轻震一次（出甜区再进才重震）、出手清脆脉冲、空心双击、打铁重击、连中 3/5/8 火焰、最后 10 秒或 battle 85 分后命中重震、胜利三连；并验证静音开、暂停中、菜单里均无震动。
5. 可选：桥接加 Medium 档（§5.2）与英雄开场接 `OnHeroShot()`（§5.7）；真空心判定（§5.1）另案定夺。
6. 通过后 git commit 七个文件（6 个新文件含 3 个 `.meta` + `TrainingGymAudioHaptics.cs`）。

## 7. 自查记录

- 回读验证：七个文件均从 Mac 取回，六个新文件字节数与 md5 与 VM 写入时一致（§1）；接管门在取回的 `TrainingGymAudioHaptics.cs:305` 核对在位，`TriggerHaptic` 全仓仅一处定义，改后文件括号/圆括号配平（0 差值）。
- 结构自查（Python）：新文件括号全部配平（规则/引擎/测试均为 0 差值）；规则文件零 `UnityEngine` 字样。
- 逻辑复算：Python 复算 Web 冲击公式（0→6、1.0→9、6.875→28、10→28、−5→6、NaN→6）与甜区边沿（|80−74|=6 ≤ 6 命中、80.01 脱靶）；Check 的 11 个 Verify 方法覆盖常量、冲击公式、甜区数学、关键时刻判定、模式表、引擎四重守卫（静音/暂停/菜单/桥接开关）、双节流（120ms/90ms）、出手优先级（绝杀>连中>空心、打铁恒重）、甜区边沿（进→不重震→出→再进）、多脉冲调度（90ms/60ms/40ms 间隔逐段兑现）、暂停丢弃队列（第二击永不补播）。
- 未改：`TASKS-FOR-TT.md` 与总表（主 agent 统一写）；未碰 `IosHapticsBridge.cs`、`AibaHaptics.mm`、`ClassicRackRush.cs`、`RackRushSession.cs`、`HeroMomentScreenFxController.cs`、`AGENTS.md`（只读）。
