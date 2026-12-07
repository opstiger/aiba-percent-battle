---
AIGC:
    Label: "1"
    ContentProducer: 001191440300708461136T1XGW3
    ProduceID: 1e448e7f8af5c12bcad3967c3c98efa7_d9b807dcf1d411f189f7525400f8a581
    ReservedCode1: HKW4M3qpTApiJ52WhwihD/HHqqIe7s3o0KcqUoPW8BMBkrvSLI8fSy/te8aIe6Ro9myEmYFGRz4UeBRcCrUUqsG2ggYp9U6SeRZbFhwq0rZjPOR9yAJWi8CNpCrYX+40Geely9B+9f21wWpeoSQLRCrpTQu7TpOx2+8S+s7ximIXtn7sVGNB+zkWfWc=
    ContentPropagator: 001191440300708461136T1XGW3
    PropagateID: 1e448e7f8af5c12bcad3967c3c98efa7_d9b807dcf1d411f189f7525400f8a581
    ReservedCode2: HKW4M3qpTApiJ52WhwihD/HHqqIe7s3o0KcqUoPW8BMBkrvSLI8fSy/te8aIe6Ro9myEmYFGRz4UeBRcCrUUqsG2ggYp9U6SeRZbFhwq0rZjPOR9yAJWi8CNpCrYX+40Geely9B+9f21wWpeoSQLRCrpTQu7TpOx2+8S+s7ximIXtn7sVGNB+zkWfWc=
---

# MARVIS-18 第二轮复检 · 哈尔移动城堡运行时接线与暂停冻结

- **复检对象**：第一轮 `MARVIS-18-CASTLE-RAINFOREST-SIGHTLINE.zh-CN.md` 的 **P0-1（城堡零接线）**，及修复提交 `e00a7c78 fix(ios): drive venue wonders from live match progression`
- **复检基线**：HEAD `e00a7c78`（本轮复检时工作区另有他人未提交改动，均未触碰）
- **Web 冻结版**：`71d3509` / `v2.49.16`
- **审计方式**：只读静态审计 + 复跑产物核对。未启动 Unity、未构建独立播放器、未获取真机截图/录屏
- **结论**：**NEEDS FIX** — P0-1 在主路径闭环；新增 **P1×4 / P2×3**

---

## 一、P0-1 判定：**已闭环（A+ 主路径）**

第一轮 P0-1 的四条判据逐条复核：

| # | 第一轮判据 | `e00a7c78` 现状 | 判定 |
| --- | --- | --- | --- |
| 1 | 无自动挂载、自我定位"待集成组件" | `VenuePresetManager.cs:2045-2047` 在城堡 A+ 根节点 `AddComponent<WalkingCastleAtmosphereController>()` + `AttachToVenueRoot(customVenueRoot)` + `StartAtmosphere()` | 闭环 |
| 2 | 可挂载点仅在验证/离线链路 | 正式切场路径 `ApplyVenue → BuildWalkingCastleVenue:180-181 → :2045` 已覆盖 | 闭环 |
| 3 | 运行时解析 `ResolveCastleAtmosphere()` 仅 Find 不创建 | 挂载点前移后 Find 可命中（见 R18-1 的时序缺陷） | 部分闭环 |
| 4 | 场景/预制体序列化引用 0 | 仍为 0，但改为运行时 AddComponent，符合第一轮"由 `VenuePresetManager` 切场挂载"的要求 | 可接受 |

补充闭环证据：

- **暂停门控**：`WalkingCastleAtmosphereController.Update():209-223` 每帧读 `liveDriver.IsInMenu || liveDriver.IsGameplayPaused` → `SetPaused()`；`StartAtmosphere():150-154` / `PauseAtmosphere():156-159` 仅翻 `isRunning` 布尔，**幂等**，每帧调用无副作用、无重复实例化。
- **新局归零**：`Update():214-218` 以 `session.Current.runId` 变化触发 `StopAndReset()`，`StopAndReset():161-172` 复位 6 组节点并清零 `elapsedSeconds`/`netSwishEnergy`；`VenuePresetManager.SyncRunProgress():213-232` 在 runId 变化时同时调 `ResetOnSwitch()`。
- **切场零残留**：`ClearCustomVenue():4493-4499` 在 `ApplyVenue:105` 销毁 `customVenueRoot`（挂载体随根销毁），再次切回才重新 AddComponent → 无组件堆叠。
- **真实进度源**：`VenueRunProgress.Evaluate():11-35` 复刻 Web `environments.js getEnvironmentProgress()`，按模式分流（百分大战双方最高分/100、经典按六关累计时长、竞速按总分/100、三分赛按比分与计时/27 球、其它 timed 场馆按总分/24、非 timed 保持 0）；由 `TrainingGymRackRushDriver` 在 `EnterMenu():189`、`Advance():209`、`HandleCommand():264`、`HandleNotice():342`（`ShotResolved`/`RunEnded`）四处同步，月球太阳灯在切场时缓存（`VenuePresetManager.cs:103-104`），不再每次 `ApplyScoreProgression` 执行 `GameObject.Find`。
- **旁证**：`LiveVenueProgressCheck` 断言 26 云 / 8 关节绑定非空、暂停时钟冻结、切场归零；`artifacts/cdx-01/after/` 存在 4 张 1280×720 EditMode 相机渲染图（Dec 7 08:19）。

**但**：这 4 张图是 EditMode `cam.Render()` 离线渲染，非 iPhone 实拍、无 PlayMode 连续动画、无 HUD。CDX-01 文档亦自述"视觉 1:1 和真机验收尚未通过"。按只读审计口径，**接线通过 ≠ 画面通过**，本轮不给任何视觉达标结论。

---

## 二、新增 P1

### R18-1（P1）链网 swish 转发桥在正式对局中断裂

`HoopNetSwishDynamicsController.TryAutoBind():722-735` 首行 `if (bound) return;`，而 `ResolveCastleAtmosphere()` 调用位于 `:734`，**在 return 之后**。正式场景存在 `NearHoopAssembly`，`Start():155` 首次 `TryAutoBind()` 即 `BindHoopAssembly():187-199` 令 `bound = true`；此后 `LateUpdate():174 if (!bound) TryAutoBind()` 永不进入，`:734` 永不执行。

而城堡控制器是**切馆时**才 `AddComponent`（`:2045`），晚于 `bound=true`。后果：

- `castleAtmosphere`（`:104`）保持 null → `TriggerSwish():249-250`、`TriggerBrick():275-276` 不转发 `TriggerNetSwish()` → **进球时城堡铁链网不摆**，"铁链网风摆"只剩常驻摆动，无命中响应；
- `SyncPause():307-315` 不转发暂停——本条因城堡 `Update()` 自身已读 driver，暂停仍生效，不构成故障。

正解应是 `ResolveCastleAtmosphere()` 提到 `if (bound) return;` 之前，或在 `castleAtmosphere == null` 时于 `LateUpdate` 重试。

### R18-2（P1）城堡时间轴双源步进，相位速度翻倍

- `WalkingCastleAtmosphereController.Update():221-222` 每帧 `StepTime(Time.deltaTime)`；
- `HoopNetSwishDynamicsController.Step()` 由 `LateUpdate():176` 每帧驱动，其 `:373-375` 注释写明"Keep castle atmosphere clock advancing in editor verify (its Update only runs in play mode)"，并再次 `castleAtmosphere.StepTime(safe)`。

该转发**没有 `Application.isPlaying` / `Application.isBatchMode` 守卫**（与 MARVIS-22 通报的 `Grk*Verify` 同类缺陷），一旦 `castleAtmosphere` 非 null（切馆后重绑 `BindHoopAssembly:197`、`ForceBindForVerify:230-232`、或上述 R18-1 修复后必经），`elapsedSeconds` 每帧被推进两次 → 云漂移、四腿步态、蒸汽脉动相位速度约 2×，与 `walking-castle.js` 时间轴不再 1:1。

### R18-3（P1）`LiveVenueProgressCheck` 复用 MARVIS-22 已判定的静音污染模式

`LiveVenueProgressCheck.cs:20-21`：

```csharp
AudioListener.pause = true;
AudioListener.volume = 0f;
```

无 `Application.isBatchMode` 守卫、无 `finally` 恢复。这正是 MARVIS-22 报告 `A22-1` 要求全工程禁止的反模式（非 batchmode 下写全局静音），本次以新增测试文件的形式再次引入。编辑器内执行后全局静音残留，污染后续 Play Mode 试听。

### R18-4（P1）三分赛进度分母与实现球数不一致

`VenueRunProgress.cs:30` 硬编码 `Mathf.Clamp01(session.Attempts / 27f)`，`ThreePointTournamentBracket.cs:210 TotalBalls = 27`；但 `ClassicRackRush.cs:89 ContestTotalBalls = 25` 且 `:405` 以 25 为截止。若 `ThreePointContest` 走 `ClassicRackRush` 计分，25 球打满时进度上限只有 `25/27 = 0.926`，**奇观终态永不触发**。与 MARVIS-21 的 `N21-1`（25→27）同源，属同一参数在三个模块里各写一份导致的口径分裂。

---

## 三、新增 P2

- **R18-5**：`BuildWalkingCastleVenue` 的 fallback 分支 `:2071 Venue_WalkingCastle_1To1` **未挂载** `WalkingCastleAtmosphereController` → A+ 资源缺失时再次零接线。A+ 预制体实存（`Resources/AiBA/Venues/walkingCastle/walkingCastle_APlus.prefab`，1,435,199 B，Dec 6 20:03），生产必走 A+，故列 P2。
- **R18-6**：`WalkingCastleAtmosphereController.Start():74-76` 只在 `Start` 一次性 `FindFirstObjectByType<TrainingGymRackRushDriver>()`，失败则 `liveDriver` 永久为 null，`Update():211` 的 `if (liveDriver != null)` 使暂停门控与新局归零**静默永久失效**且无告警。建议改为惰性重取。
- **R18-7**：`ApplyScoreProgression():266-270` 仍调 `lunarEvo.SetShotProgress(t)`（默认 `actualMakes = -1` → 走 `Mathf.RoundToInt(t*24)` 代理抬高 `makesProxy`），随后 `SyncRunProgress():231` 才用真实 `session.Makes` 覆盖。当前依靠调用顺序保证真实值生效，属顺序耦合隐患。

---

## 四、第一轮其余项状态

| 第一轮编号 | 内容 | 本轮状态 |
| --- | --- | --- |
| P1-1 | 雨林"广播机位零树枝遮挡"仅 smoke 断言、无可用实拍 | **仍开**。`e00a7c78` 未触碰 rainforest，无新的完整场馆 + 广播机位 ROI 帧 |
| P1-2 | 雨林奇观为代理实现（光束/瀑布/萤火虫） | **仍开**。`GodRayCount=8` 开缝圆柱等代理实现未变 |
| P2-1 | GRK-11 日志未入 artifacts | 已归档（第一轮已复制） |
| P2-2 | 无 `71d3509` 动态跑帧对照 | 仍开 |

---

## 五、未采集口径（不以源码推理替代）

以下项本通道无法采集，本轮**未作画面判定**：

- 城堡 26 云 / 4 腿 / 蒸汽 / 旗帜 / 铁链网在正式对局中的连续动画（需 PlayMode 录屏或真机）
- 暂停/恢复瞬间的动态冻结与恢复观感
- 进球时铁链网 swish 响应的实际画面（依赖 R18-1 修复）
- 雨林广播机位遮挡 ROI 实拍
- 视觉 1:1 与真机验收（CDX-01 自述未通过）

## 六、复跑命令

```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Tests.Integration.LiveVenueProgressCheck.Run \
  -logFile artifacts/marvis/MARVIS-18/recheck-cdx01.log
```

## 七、证据索引

- `UnityProject/Assets/AiBA/Presentation/VenuePresetManager.cs:103-104, 105, 180-181, 213-232, 234-272, 2041-2048, 2071, 4493-4499`
- `UnityProject/Assets/AiBA/Presentation/WalkingCastleAtmosphereController.cs:68-76, 92, 147-172, 209-223, 228-230`
- `UnityProject/Assets/AiBA/Bootstrap/TrainingGymRackRushDriver.cs:9-12, 117, 189, 209, 264, 342, 378-388`
- `UnityProject/Assets/AiBA/Presentation/VenueRunProgress.cs:11-35`
- `UnityProject/Assets/AiBA/Presentation/HoopNetSwishDynamicsController.cs:169-177, 197, 249-250, 275-276, 307-315, 373-375, 722-741`
- `UnityProject/Assets/AiBA/Tests/Integration/Editor/LiveVenueProgressCheck.cs:20-21, 74-89`
- `UnityProject/Assets/AiBA/Gameplay/ClassicRackRush.cs:89, 405`；`AiBA/Gameplay/ThreePointTournamentBracket.cs:210`
- `docs/migration/CDX-01-LIVE-VENUE-WIRING.zh-CN.md`；`artifacts/cdx-01/after/{LunarCrater,ChristmasEve,ChristmasClassic15s,WalkingCastle}.png`

---
Agent: Marvis
Model: Marvis
*（内容由AI生成，仅供参考）*
