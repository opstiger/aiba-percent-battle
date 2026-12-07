# 大包 B2 · 月球日食 & 天山暴雨彩虹真实比分驱动闭环

> 时间：2026-12-07 12:43 Asia/Shanghai  
> 分支：`g5-full-migration`（本地未推）  
> 基线：Web `71d3509` / v2.49.16  
> Unity：6000.3.29f1  
> **体验：待复核（不宣称 1:1）**  
> **真机 FPS：未测真机**

## DoD

| 项 | 状态 | 证据 |
|---|---|---|
| ① 关闭 Pack B `RESIDUAL_SCORE_DRIVEN`（月球日食 + 天山 晴→雨→虹→金顶） | **PASS** | `artifacts/grk-pack-b2/*-CLOSED.txt` + 演进帧 |
| ② 真实连续进球/连中驱动（禁手喂） | **PASS** | FreePractice / Speed100 + Charge/Release；日志全程 MAKE |
| ③ `unity-run-locked.sh` + 5 馆帧耗时抽样 | **PASS** | Unity wrapper EXIT 0；`budget-5venues-editor.txt` |

## 根因（验证后）

视觉状态与 `SyncRunProgress → SetShotProgress` 接线本来就在：

- 月球 `FreePractice`：`VenueRunProgress` = `totalScore/24` → `ProgressiveVenuesEvolutionController` → `EclipseAmount`
- 天山 `RackRushSpeed100`：`totalScore/100` → `TianshanWeatherController` / bloom（与 Web `getEnvironmentProgress` Speed 路径一致）
- Pack B 短 Classic 开局到不了比分态；**不是**缺控制器

本包补上的闭环缺口：

- `TianshanBloomAndDandelionController` 原先只有 verify 手喂 `OnShotMade` / `SetWind`；现已订阅 `ShotResolved` 真进球，并每帧从 weather 拉风

## 本包提交 SHA（未推）

| SHA | 内容 |
|---|---|
| `d7cdaf87` | bloom 真进球接线 + Grk33 采集脚本 |
| （本 docs） | 本交接 |

## 独占文件

- `UnityProject/Assets/AiBA/Presentation/TianshanBloomAndDandelionController.cs`
- `UnityProject/Assets/AiBA/Tests/Presentation/Editor/Grk33ScoreDrivenWonderClosedLoop.cs` (+.meta)
- `docs/migration/GRK-PACK-B2-SCORE-DRIVEN-CLOSED-LOOP.zh-CN.md`

未改：`VenuePresetManager` / `VenueRunProgress` / Atmosphere / LifeAndMist / 他人 dirty。

## 正式路径契约

`star30` + `ApplyVenue` + `StartInteractiveRun` + **真实** `RequestBeginCharge`/`RequestRelease` + Match 机位 + `Camera.main.Render` 720×1280。

| 馆 | 模式 | 进度来源 |
|---|---|---|
| lunarCrater | FreePractice | score/24（连中 streak 同步 HotHand） |
| flowerCourt | RackRushSpeed100 | score/100（Web parity） |

**禁止且未使用**：ForceShow / ApplyScoreProgression / SetShotProgress / SnapTo* / ForceActivate*。

## 相册（`artifacts/grk-pack-b2/`，gitignored）

| 帧 | evidence |
|---|---|
| `03-lunarCrater-dingzhuang-formal-runtime.png` | FORMAL_RUNTIME_PATH |
| `03-lunarCrater-evolution-eclipse-start-formal-runtime.png` | FORMAL_RUNTIME_PATH |
| `03-lunarCrater-evolution-eclipse-deep-formal-runtime.png` | FORMAL_RUNTIME_PATH |
| `03-lunarCrater-evolution-eclipse-wonder-formal-runtime.png` | FORMAL_RUNTIME_PATH |
| `04-flowerCourt-dingzhuang-formal-runtime.png` | FORMAL_RUNTIME_PATH（晴/cloudy） |
| `04-flowerCourt-evolution-rain-formal-runtime.png` | FORMAL_RUNTIME_PATH（雨） |
| `04-flowerCourt-evolution-rainbow-formal-runtime.png` | FORMAL_RUNTIME_PATH（虹） |
| `04-flowerCourt-evolution-golden-formal-runtime.png` | FORMAL_RUNTIME_PATH（金顶） |

闭环标记：`03-lunarCrater-evolution-CLOSED.txt`、`04-flowerCourt-evolution-CLOSED.txt`。

实录摘要：月球约 18 连中推至 eclipse≈0.72；天山 Speed100 约 28 球 score=90 达 `golden-peaks`（中途有个别 miss 断 streak，但比分持续驱动）。

## 5 馆 Editor 帧抽样

见 `budget-5venues-editor.txt`（Indoor/Theater/Castle/Rainforest/Christmas 8×720×1280 `Camera.Render`）。**≠ 真机 FPS**。

## 诚实残差

1. `Camera.main.Render` **无 OnGUI HUD**。
2. 月球 Match 近景仍可能过曝（与 Pack B / GRK-29 一致）。
3. Classic 模式对这两馆仍是时间进度（对齐 Web）；比分驱动闭环验证走 FreePractice / Speed100。
4. **真机 FPS 未测**；工作时段静音、未 `open -a Simulator`。
5. 体验 = **待复核**；未推送。

## 复跑

```bash
# 编译可用 -nographics
bash scripts/unity-run-locked.sh --timeout 300 -- \
  /Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -nographics -quit -projectPath UnityProject \
  -executeMethod AiBA.Tests.Presentation.Grk32FlagshipSealVerify.RunSealVerify \
  -logFile artifacts/grk-pack-b2/unity-compile-check.log -aibaSilent 1

# 采集：禁止 -nographics；不要 -quit（脚本自 Exit）
bash scripts/unity-run-locked.sh --timeout 300 -- \
  /Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -projectPath UnityProject \
  -executeMethod AiBA.Tests.Presentation.Grk33ScoreDrivenWonderClosedLoop.RunClosedLoop \
  -logFile artifacts/grk-pack-b2/unity-b2-closed-loop.log -aibaSilent 1
```
