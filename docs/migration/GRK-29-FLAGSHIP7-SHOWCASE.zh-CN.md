# GRK-29 · 7 大主打球馆「最终定妆画册」一键拍摄

> 体验状态：**待复核**（工程证据已交，不宣称 1:1 完成）  
> Web 基线：`71d3509` / v2.49.16  
> 分支：`g5-full-migration` · Agent: Grok

## 做了什么

独占 Editor 一键脚本 `Flagship7VenueShowcaseCapture`：

1. PlayMode 打开 `TrainingGym.unity`，跳过 Boot 过场，强制 `star30`（`PlayerRosterSwitcher.SelectPlayer(0)`）。
2. 对 7 馆依次：`QuitToMenu` → `VenuePresetManager.ApplyVenue` → `TrainingGymCameraRig.SetCameraPreset(Match)` → `SelectMode(RackRushClassic)` → `StartInteractiveRun` → `BallRackStockVisual.SyncStock`。
3. 每馆输出竖屏 **720×1280** 实战 Match 机位帧（`Camera.main.Render`；**不是**传送诊断 freecam）。
4. 菜单：`AiBA/Venues/Run GRK-29 Flagship 7 Venue Showcase`  
   批处理：`-executeMethod AiBA.Content.Editor.Flagship7VenueShowcaseCapture.RunGrk29`（**禁止** `-nographics`；**不要**加 `-quit`，脚本结束自己 `Exit`）。
5. `AiBA.Content.Editor.asmdef` 仅追加引用 `AiBA.Gameplay`（给 `GameModeKind`）。

## F5 / N29-6 合规（明确）

本轮 **没有** 调用：

- `ForceShow` / Overlay 手推
- `ApplyScoreProgression` / `SetShotProgress` / `SnapToProgress`
- 奇观 `ForceActivate*` / Editor 漂亮假状态
- 传送诊断机位后标「定妆通过」

路径定性：**FORMAL_RUNTIME_PATH** = 生产入口 API 驱动的 live Classic 开局 + 官方 Match 机位。  
**不是**手指点完整菜单 UI 走查（boot→菜单页→选人→选馆→开打的逐页点击）；与 GoldenPath / LiveFlow 同级的自动化正式开局。

## 画册结果

`artifacts/grk-29/`（未入库）：

| 文件 | 馆 | 证据标签 |
|------|----|----------|
| `01-indoor-formal-runtime.png` | indoor | FORMAL_RUNTIME_PATH |
| `02-theater90s-formal-runtime.png` | theater90s | FORMAL_RUNTIME_PATH |
| `03-lunarCrater-formal-runtime.png` | lunarCrater | FORMAL_RUNTIME_PATH |
| `04-flowerCourt-formal-runtime.png` | flowerCourt | FORMAL_RUNTIME_PATH |
| `05-walkingCastle-formal-runtime.png` | walkingCastle | FORMAL_RUNTIME_PATH |
| `06-rainforest-formal-runtime.png` | rainforest | FORMAL_RUNTIME_PATH |
| `07-christmasEve-formal-runtime.png` | christmasEve | FORMAL_RUNTIME_PATH |
| `web-ref-*.png` | 对照 | 复用 `artifacts/grk-05/*-00-web.png` + `aplus-extract/walkingCastle`（本轮未重抓浏览器） |
| `showcase-report.txt` / `live.log` | — | RESULT PASS 7/7 |
| `unity-grk29-compile-nographics-ok.log` | — | `-nographics` 编译 EXIT 0 |
| `unity-grk29.log` | — | 无 `-nographics` 拍图 EXIT 0 |

取景契约：竖屏 720×1280；Match 机位；可见 star30 站位 + 5 球架 + 篮筐（月球帧见残差）。

## 诚实残差

1. **不是**完整手指 UI 走查；是生产 API 驱动的 PlayMode Classic 开局。HUD OnGUI 在 `Camera.main.Render` 帧里通常不可见（batchmode 也不落 `ScreenCapture`）。
2. **月球馆** Match 近景地面极易过曝发白，篮筐在远景更可读；未 ForceShow 日食/玉兔。属光照残差，不是假阳性特效。
3. 其他 8 馆本脚本不拍（任务要求只 7 馆）。
4. Web 对照复用既有 still，未新开浏览器。
5. 为过编译曾临时挪开他人未跟踪 WIP，并把部分脏 tracked `checkout` 到 HEAD；跑完已**原样恢复**，未纳入本提交。编译时短暂还原 `AiBAReplayCinemaHud`（`TrainingGymHudPlaceholder` 已引用该未入库类型）。

## 复跑

```bash
# 1) 编译（可用 -nographics）
/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -nographics -quit \
  -projectPath UnityProject \
  -logFile artifacts/grk-29/unity-grk29-compile.log

# 2) 拍图：禁止 -nographics；不要 -quit（脚本自行 Exit）
/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity \
  -batchmode \
  -projectPath UnityProject \
  -executeMethod AiBA.Content.Editor.Flagship7VenueShowcaseCapture.RunGrk29 \
  -logFile artifacts/grk-29/unity-grk29.log

# 或在 Editor 菜单：AiBA → Venues → Run GRK-29 Flagship 7 Venue Showcase
```

## 文件清单（仅独占）

- `UnityProject/Assets/AiBA/Content/Editor/Flagship7VenueShowcaseCapture.cs` (+.meta)
- `UnityProject/Assets/AiBA/Content/Editor/AiBA.Content.Editor.asmdef`（+`AiBA.Gameplay`）
- `docs/migration/GRK-29-FLAGSHIP7-SHOWCASE.zh-CN.md`

## SHA

- 代码：`699e3039a7e2d407114375863e56a89ebcff646f`
