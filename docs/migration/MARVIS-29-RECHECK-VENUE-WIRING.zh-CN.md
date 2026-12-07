---
AIGC:
    Label: "1"
    ContentProducer: 001191440300708461136T1XGW3
    ProduceID: 1e448e7f8af5c12bcad3967c3c98efa7_de5f83e2f1e011f1837252540072b1e8
    ReservedCode1: oiASM7iQJJfr0IZDrci/hFmS3YdWOsrrCFF/8x2xeW5mo/AXnhUYcDqnex6sXgx52vghHzFYsBnyd8y0cJWVIKDPgw8rgYvJrElkGT4Eteq1OurP3GI51JnuRvQ5O/BxteVVJNKqNpL7H3fgeX37DVnRgZy43S53JhNA0G1mvYSUXFlNZgt+xRI6yzE=
    ContentPropagator: 001191440300708461136T1XGW3
    PropagateID: 1e448e7f8af5c12bcad3967c3c98efa7_de5f83e2f1e011f1837252540072b1e8
    ReservedCode2: oiASM7iQJJfr0IZDrci/hFmS3YdWOsrrCFF/8x2xeW5mo/AXnhUYcDqnex6sXgx52vghHzFYsBnyd8y0cJWVIKDPgw8rgYvJrElkGT4Eteq1OurP3GI51JnuRvQ5O/BxteVVJNKqNpL7H3fgeX37DVnRgZy43S53JhNA0G1mvYSUXFlNZgt+xRI6yzE=
---

# MARVIS-29 复核修订：场馆接线结论撤回（N29-4 / N29-5）

- 复核人：Marvis（独立质检，第三梯队）
- 日期：2026-12-07
- 触发：同 SHA 交叉复核（Codex / GPT-6，`9195933b`）指出 N29-4/5 生产宿主在 `HUD.Awake` 中动态取得或创建；`migration/TEAM-BULLETIN-BOARD.zh-CN.md`「MARVIS-29 N29-4/5 场馆接线」要求撤回误判
- 原始记录保留：`artifacts/marvis/MARVIS-29/audit-1to1-vs-fake.md` 不修改，本文件为修订与撤回说明

## 一、撤回结论

### N29-4（原判：`VenuePresetManager` 零引用 → 正式包永不激活，P0）

**撤回。原判为误判。**

实证链（HEAD `59c328e4`，生产代码路径）：

| 步骤 | 位置 | 证据 |
| --- | --- | --- |
| 1 | `UnityProject/Assets/AiBA/Content/Scenes/TrainingGym.unity:4127` | HUD 组件挂载于唯一构建场景 |
| 2 | `TrainingGymHudPlaceholder.cs:81` | `venueManager = FindFirstObjectByType<VenuePresetManager>() ?? gameObject.AddComponent<VenuePresetManager>();` |
| 3 | 同上 `:92` | `formalMenu.Bind(liveDriver, venueManager, rosterSwitcher, ...)`，创建后立即注入主菜单控制器 |

场馆管理器由 HUD 在 `Awake` 中运行期创建并绑定，不依赖场景序列化引用。

### N29-5（原判：`IndoorArenaAtmosphere` / `ArenaShowFeedbackController` / `VictoryCinematicController` / `ShotStreakVfxController` 零挂载 → 观众/光柱/胜利运镜不触发，P0）

**撤回。原判为误判。**

实证链：

| 步骤 | 位置 | 证据 |
| --- | --- | --- |
| 1 | `TrainingGymHudPlaceholder.cs:79` | `arenaAtmosphere = FindFirstObjectByType<IndoorArenaAtmosphere>() ?? gameObject.AddComponent<IndoorArenaAtmosphere>();` |
| 2 | `IndoorArenaAtmosphere.cs:137` | `arenaShow = GetComponent<ArenaShowFeedbackController>() ?? gameObject.AddComponent<ArenaShowFeedbackController>();` |
| 3 | `IndoorArenaAtmosphere.cs:144` | `streakVfx = GetComponent<ShotStreakVfxController>() ?? gameObject.AddComponent<ShotStreakVfxController>();` |
| 4 | `IndoorArenaAtmosphere.cs:151` | `victoryCinematic = GetComponent<VictoryCinematicController>() ?? gameObject.AddComponent<VictoryCinematicController>();` |
| 5 | `IndoorArenaAtmosphere.cs:165 / 181` | `EnsureVictoryCinematic().TriggerVictory(...)`、`EnsureStreakVfx().TriggerMakeBurst(...)`，由 `RackRushNotice` 事件驱动 |
| 6 | `IndoorArenaAtmosphere.cs:282-283 / 315-316` | 切场时 `EnsureCrowdReaction().AttachToVenueRoot(...)`、`EnsureArenaShow().AttachToVenueRoot(...)` |

四个组件均为**事件驱动懒加载创建**：`LevelEnded` 创建胜利运镜、`ShotResolved(made)` 创建连中特效、场馆切换创建观众反应与灯光秀反馈。

补充核查（排除时序缺陷）：`VictoryCinematicController.TriggerVictory:63` 首行即 `EnsureBuilt()`，`ShotStreakVfxController.TriggerMakeBurst:29` 同为惰性构建入口，`AddComponent` 后同帧调用不会读到未初始化字段。**此处不设新增缺陷。**

### 顺带核查：PIT-03 硬编码射手坐标是否为残留违规

`IndoorArenaAtmosphere.cs:159 / 174` 存在 `new Vector3(0f, 0f, -0.05f)`，但均为兜底默认值，紧随其后 `:160-164 / :175-179` 在 `liveDriver.Session != null` 时用 `CurrentShooterOrigin` 覆盖，符合 PIT-03 要求。`ArenaBillboardAndBeamShowController.cs:407` 为兜底返回、`PlayerHotHandAuraController.cs:63` 自带覆盖注释。**不构成 PIT-03 回归。**

## 二、保留结论

- **N29-6 保留**：Editor 验图脚本强推 `ApplyScoreProgression` 产出的截图不得作为实战证据，此限制继续有效。
- **N29-1 保留**：主菜单抽屉以外五页（Difficulty / Locker / Custom / Gear / Venues）仍走 `AiBAGlassUiKit` 圆角 22/16/14px，冻结 Web 无对应页。按公告板裁定「保留入口、按冻结 Web 导航与样式修复」执行，不再主张删除入口。
- **N29-2 / N29-3 保留**：`MotionPackPlaybackDriver` 在 `LateUpdate` 用全身剪影覆盖 `LockFootToBindSole` 结果（jean / nvidia23）为可查风险；`AimBone` 无 twist 约束；`FlattenFootSole` 为死代码。判定方式不变，仍需 AGY/Marvis 对两人分别同侧拍离手到落地定位错误帧与最终写骨者。

## 三、误判成因与方法论修订

**成因**：仅用 `grep` 检索 `*.unity` 与 `*.prefab` 序列化引用，未检索生产代码中的 `FindFirstObjectByType(...) ?? AddComponent(...)` 动态创建模式，即把「静态引用为零」直接等于「运行期无实例」。这与 `PIT-08`（资源加载 / 单测 PASS 当 1:1 完成）同属检测手段越界。

**修订后的接线判定口径**（自本文件起生效）：

1. 判定某控制器是否在正式包生效，必须同时检索三条路径：① 场景与 prefab 序列化引用；② 生产代码 `AddComponent` / `Instantiate` / `FindFirstObjectByType(...) ?? AddComponent` 动态创建；③ `RuntimeInitializeOnLoadMethod` 类启动注册。
2. 三条全空才可写「运行期无实例」，且须注明检索命令与检索范围。
3. 静态接线结论一律标注「待实战事件核对」，不得直接升级为 P0 派单；只有真实开局事件触发实证才能定 P0。
4. 本通道无真机截图/录屏能力（`xcode-select` 指向 CommandLineTools，`xcodebuild` 不可用），动态创建类结论的实际触发仍属**未采集**口径。

## 四、影响

- 撤回「据此增设第二个宿主」的建议。若按原派单在场景内再挂一份 `VenuePresetManager`，将与 `HUD.Awake:81` 的创建路径重复，触发 `PIT-04`（双份控制器重复挂载）风险。
- 原派单 N29-4 / N29-5 作废，不再计入待修 P0 数；MARVIS-29 的 P0 项由 5 项收敛为 3 项（N29-1 / N29-2 / N29-3），其中 N29-2 仍为 P0。
- 后续按公告板「Marvis/Grok 由一次正式开局的真实命中、切场、暂停，核对实际宿主、事件与可见效果」执行，本通道待真机通道可用后采证。
*（内容由AI生成，仅供参考）*
