# GRK-04 接线收口 · 交给 AGY

- **时间 (Asia/Shanghai)**：2026-12-07 00:05:26 CST
- **Agent**：Grok
- **状态**：已接线 + 编译/验证 PASS（visual 4/4 + wire-smoke 6/6 + wire-core 4/4）
- **分支**：`g5-full-migration`（未 push）
- **冻结 Web**：`71d3509` / v2.49.16

## 本提交做了什么

在不改 `ShotStreakVfxController` / `IndoorArenaAtmosphere` / 脏共享文件的前提下，为 `BallStreakTrailController`（`9d6e3258`）接上 TrainingGym 真飞行球路径：

| 钩子 | 实现 |
|------|------|
| 出手 / 球在飞 | `RackRushEvent.BallReleased` → `presenter.FlightBallTransform` → `AttachToBall`；`LateUpdate` 在 `Session.BallInFlight` 时保活附着 |
| 命中 | `ShotResolved` made → `SetStreak(HotHand.CurrentStreak)` |
| 打铁 | `ShotResolved` miss → `SetStreak(0)` |
| 暂停 | `SetPaused(IsGameplayPaused \|\| IsInMenu)`（PIT-02，不用 `Time.timeScale`） |
| 切场 / 重开 / RunEnded | `ResetOnSwitch`；新 `runId` snapshot 也重置 |

## Session 重建

TrainingGymRackRushDriver.SetDifficulty 会 new 一个 RackRushSession。GymHook 用 subscribedSession 引用比对，在 LateUpdate/TrySubscribe 时自动退订旧会话并绑定新会话。

## 自动挂载（零共享文件）

`BallStreakTrailGymHook` 用 `[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]`：若场景里已有 `TrainingGymRackRushDriver` 且还没有 hook，则挂到 **driver 同一 GameObject**。AGY **不必**再改 `TrainingGymHudPlaceholder` / Driver；若以后要显式挂载，`AddComponent<BallStreakTrailGymHook>()` 即可（`DisallowMultipleComponent`）。

## AGY 需要知道的边界

1. **篮筐爆发**：继续只用现有 `ShotStreakVfxController.TriggerMakeBurst`（IndoorArenaAtmosphere 已接）。不要再挂第二份筐爆发（PIT-04）。
2. **球拖尾**：只走 `BallStreakTrailController`；GymHook 是唯一 TrainingGym 接线器。
3. **公开 API（hook）**：`EnsureTrail` / `ApplyAttachToFlightBall` / `ApplyStreakFromMake` / `ApplyMiss` / `ApplyPause` / `ApplyReset`；只读 `Trail` / `HasLiveDriver` / `CurrentFlightBall` / `IsNoticeSubscribed`。
4. **控制器 API 不变**：`AttachToBall` / `SetStreak` / `SetPaused` / `ResetOnSwitch`。

## 证据

- 截图：`artifacts/grk-04-wired/01`…`05`（720×1280）
- 接线冒烟：`artifacts/grk-04-wired/wire-smoke.txt`
- 报告：`artifacts/grk-04-wired/grk-04-verify.md`

复跑（截图**不要** `-nographics`，PIT-07）：

```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.Grk04BallTrailVerify.RunGrk04Wired \
  -logFile artifacts/grk-04-wired/unity-grk04.log
```

纯编译：

```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -nographics -projectPath "$(pwd)/UnityProject" \
  -logFile /tmp/aiba-compile-grk04.log
```

## 诚实缺口

- 批处理**没有**完整驱动真机 TrainingGym「蓄力→出手→飞行→命中」闭环；验证走的是与 Notice 处理器**同一** `Apply*` 路径 + `RackRushScenePresenter.FlightBallTransform` 结构冒烟。
- 拖尾观感仍是彩虹粒子近似，不是 Web `comet-trail.js` 柔和飘带 mesh。
- 未改 `docs/TASKS-FOR-*.md` / bulletin / 总表脏行。

## 文件清单（仅本任务）

- `UnityProject/Assets/AiBA/Presentation/BallStreakTrailGymHook.cs`（+ `.meta`）
- `UnityProject/Assets/AiBA/Presentation/BallStreakTrailController.cs`（`EditorCapturePump` 批处理拍图）
- `UnityProject/Assets/AiBA/Content/Editor/Grk04BallTrailVerify.cs`（wired 输出）
- `docs/migration/GRK-04-WIRED-HANDOFF.zh-CN.md`（本文）
- `artifacts/grk-04-wired/*`

未 push；未开 GRK-05。
