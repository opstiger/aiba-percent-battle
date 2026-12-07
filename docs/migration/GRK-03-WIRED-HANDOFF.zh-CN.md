# GRK-03 接线收口 · 交给 AGY

- **时间 (Asia/Shanghai)**：2026-12-06 23:32 CST
- **Agent**：Grok
- **状态**：已接线 + 编译通过 + 验证 PASS（shots 4/4 + wire-smoke 4/4）
- **分支**：`g5-full-migration`（未 push）

## 本提交做了什么

把已有控制器 `ProgressiveVenuesEvolutionController`（`a0a62d05`）接入 `VenuePresetManager`，四场可在运行时挂上并吃到 `ApplyScoreProgression`：

| 场馆 | Attach 点 | 进度 | 暂停 |
|------|-----------|------|------|
| Rainforest | A+ early-return + 程序化末尾 | `ApplyScoreProgression` → `SetShotProgress` | 控制器 `Update` 读 `IsGameplayPaused \|\| IsInMenu` |
| ChristmasEve | 同上 | 同上 | 同上（PIT-02，不用 `Time.timeScale`） |
| LunarCrater | 同上 | 同上 | 同上 |
| BeachSunset | 仅程序化末尾（无 A+） | 同上 | 同上 |
| FlowerCourt / 天山 | **不挂**（PIT-04，继续 GRK-01） | GRK-01 weather/bloom | — |

切场：`ClearCustomVenue()` 销毁 `customVenueRoot`，控制器随根一起销毁（与天山一致）。

## AGY 需要知道的钩子

1. **建场**：`VenuePresetManager.AttachProgressiveEvolution(kind)`（private helper）。A+ 路径在 `return` 前调用；程序化路径在方法末尾调用。
2. **进度**：`VenuePresetManager.ApplyScoreProgression(t)` 内对四场 `TryGetComponent<ProgressiveVenuesEvolutionController>` → `SetShotProgress(t)`。
3. **暂停**：控制器自行 `FindFirstObjectByType<TrainingGymRackRushDriver>()`，每帧 `paused = IsGameplayPaused || IsInMenu`。外部仍可 `SetPaused(bool)`。
4. **API 不变**：`AttachToVenue` / `SetShotProgress` / `SetPaused` / `ResetOnSwitch` / `SnapToProgress` / `StepTime`。

## 证据

- 编译：`Unity -batchmode -quit -nographics` → exit 0，无 CS error（`/tmp/aiba-compile-grk03.log`）
- 截图：`artifacts/grk-03-wired/{rainforest,christmasEve,lunarCrater,beachSunset}-{01-start,02-progressed}.png`（720×1280）
- 接线冒烟：`artifacts/grk-03-wired/wire-smoke.txt`（四场 WIRE-OK + FlowerCourt 无控制器）
- 报告：`artifacts/grk-03-wired/grk-03-verify.md`

复跑：

```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.Grk03ProgressiveVenuesVerify.RunGrk03 \
  -logFile artifacts/grk-03-wired/unity-grk03.log
```

（截图勿加 `-nographics`，见 PIT-07。）

## 观感 / 剩余缺口（诚实）

- 海滩无 A+ 场馆，霓虹粉紫仍偏弱（色块代理）。
- 圣诞入夜后近处地板易过曝。
- 月球水晶仍是简单胶囊；日食/变红可读。
- 雨林午后→夜林+篮板荧光最清楚。
- 冻结 Web `71d3509` / v2.49.16 并排静帧：本收口未另抓 Web 静帧（批处理未开浏览器）；Unity 侧 start/progressed 已交付。

## 文件清单（仅本任务）

- `UnityProject/Assets/AiBA/Presentation/VenuePresetManager.cs`（接线）
- `UnityProject/Assets/AiBA/Presentation/ProgressiveVenuesEvolutionController.cs`（PIT-02 暂停自读）
- `UnityProject/Assets/AiBA/Content/Editor/Grk03ProgressiveVenuesVerify.cs`（输出到 `grk-03-wired` + wire-smoke + PIT-09）
- `docs/migration/GRK-03-WIRED-HANDOFF.zh-CN.md`（本文）
- `artifacts/grk-03-wired/*`（证据）

未动：TASKS / bulletin / 他人脏文件；未 push；未开 GRK-04/05。
