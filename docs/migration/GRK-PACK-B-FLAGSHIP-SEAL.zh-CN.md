# 大包 B · 7 大主打球馆最终视效封版

> 时间：2026-12-07 11:48 Asia/Shanghai  
> 分支：`g5-full-migration`（本地未推）  
> 基线：Web `71d3509` / v2.49.16  
> Unity：6000.3.29f1  
> **体验：待复核（不宣称 1:1）**

## DoD 关闭状态

| 项 | 状态 | 证据 |
|---|---|---|
| ① GRK-25/26/27 完成 | **已有交付，未重做** | M1 审计 `7415cbbf`；功能 SHA 见下 |
| ② 7 馆统检（雾 / 切场零泄漏 / 双挂载 / 暂停 / 预算） | **PASS** | `artifacts/grk-pack-b/seal-verify-log.txt`；Unity EXIT 0 |
| ③ 正式开局定妆 + 动态演进对比册 | **PASS（含诚实残差）** | `artifacts/grk-pack-b/*`；Unity EXIT 0 |

## 本包提交 SHA（未推）

| SHA | 内容 |
|---|---|
| `7415cbbf` | M1 审计：25/26/27 已存在确认 |
| `3dcaaf59` | 统检脚本 + 封版捕获脚本 |
| `4d1421c6` | 统检：软 ResetOnSwitch vs leave Hide 契约对齐 |
| （本 docs） | 本交接 |

### 既有功能 SHA（未重写）

| 项 | 功能 | docs |
|---|---|---|
| GRK-25 湿水/炙热球 | `7f843b47` | `672a7bab` |
| GRK-26 城堡蒸汽旗帜 | `214f1e86` | `2f2b6eeb` |
| GRK-27 雨林苔藓溪涧 | `2bec0b16` | `7f4bdf92` |
| GRK-24 旗舰地平线雾 | `f4fcf102` | `9195933b` |
| GRK-22 切场生命周期 | `39c022ec` | `02ce38c4` |
| GRK-29 定妆（开局静帧） | `699e3039` | `2431de53` |

## 独占文件清单

新增：

- `UnityProject/Assets/AiBA/Tests/Presentation/Editor/Grk32FlagshipSealVerify.cs` (+.meta)
- `UnityProject/Assets/AiBA/Content/Editor/FlagshipSealAlbumCapture.cs` (+.meta)
- `docs/migration/GRK-PACK-B-M1-AUDIT.zh-CN.md`
- `docs/migration/GRK-PACK-B-FLAGSHIP-SEAL.zh-CN.md`（本文件）

未改：`WalkingCastleAtmosphereController`、`RainforestLifeAndMistController`、`VenuePresetManager`、他人 WIP。

## 统检结果（②）

`RESULT PASS presence=6/6 fog=13/13 leak=8/8 dual=4/4 pause=4/4`

- 雾表：Indoor/Theater/Castle/Rainforest/Christmas SoftNudge；FlowerCourt AssertBaseline start=12；Lunar **VacuumLeave** fog/band off；开圆柱 band≠真空穹顶。
- 切场：ResetOnSwitch = 软清粒子；leave = ForceDeactivate/HideRoot（与 LateUpdate 馆切一致）；粒子→0。
- 双挂载：Bootstrap 单例守卫 4/4。
- 暂停：`IsGameplayPaused\|\|IsInMenu`，无 timeScale 回退。
- **移动端预算：未测真机**（Editor fog-roundtrip ~6–8ms）；不宣称 60fps。

编译：`artifacts/grk-pack-b/unity-seal-verify.log`，EXIT **0**（`-batchmode -nographics -quit`）。

## 封版相册（③）

路径：`artifacts/grk-pack-b/`（gitignored）

正式路径契约：star30 + `ApplyVenue` + Classic `StartInteractiveRun` + Match cam + `Camera.main.Render` 720×1280。  
**禁止且未使用**：ForceShow / ApplyScoreProgression / SetShotProgress / SnapToProgress / wonder ForceActivate*。  
**不是**完整手指 UI 走查。

### 定妆（FORMAL_RUNTIME_PATH）

| 帧 | evidence |
|---|---|
| `01-indoor-dingzhuang-formal-runtime.png` | FORMAL_RUNTIME_PATH |
| `02-theater90s-dingzhuang-formal-runtime.png` | FORMAL_RUNTIME_PATH |
| `03-lunarCrater-dingzhuang-formal-runtime.png` | FORMAL_RUNTIME_PATH |
| `04-flowerCourt-dingzhuang-formal-runtime.png` | FORMAL_RUNTIME_PATH |
| `05-walkingCastle-dingzhuang-formal-runtime.png` | FORMAL_RUNTIME_PATH |
| `06-rainforest-dingzhuang-formal-runtime.png` | FORMAL_RUNTIME_PATH |
| `07-christmasEve-dingzhuang-formal-runtime.png` | FORMAL_RUNTIME_PATH |

现场雾读数示例：Indoor/Theater/Castle fogStart≈4.5；FlowerCourt 12.0；Rainforest 14.4；Christmas 16.0；Lunar fog=False（VacuumLeave）。

### 动态演进对比

| 帧 | evidence | 说明 |
|---|---|---|
| `05-walkingCastle-evolution-ambient-formal-runtime.png` | FORMAL_RUNTIME_PATH | 正式开局后 WarmParticles（蒸汽/旗帜），非强推 |
| `06-rainforest-evolution-ambient-formal-runtime.png` | FORMAL_RUNTIME_PATH | 正式开局后 WarmParticles（苔藓/溪涧/藤），非强推 |
| `03-lunarCrater-evolution-RESIDUAL.txt` | RESIDUAL_SCORE_DRIVEN | 日食需比分进度，禁手喂 |
| `04-flowerCourt-evolution-RESIDUAL.txt` | RESIDUAL_SCORE_DRIVEN | 高阶段天气需比分进度，禁手喂 |

对照：`ref-grk29-*`、`web-ref-*` 已旁路拷贝到同目录。

相册编译/运行：`artifacts/grk-pack-b/unity-seal-album.log`，EXIT **0**（**无** `-nographics`，脚本自 Exit；PIT-07）。

## 诚实残差

1. **月球 Match 近景过曝发白**（与 GRK-29 一致）；VacuumLeave 无雾属设计。
2. **`Camera.main.Render` 无 OnGUI HUD**。
3. **日食 / 天山高阶段天气**无法在不手喂分的正式开局到达 → 标 RESIDUAL。
4. **真机 FPS 未测**；09:00–19:00 未外放声音、未 `open -a Simulator`。
5. GRK-25 Standard MPB ≠ Web wetSpec；GRK-26/27 不越权改 Atmosphere/LifeAndMist。
6. 不是完整手指点菜单走查；体验=待复核。

## 复跑

```bash
# 统检（可用 -nographics）
/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -nographics -quit \
  -projectPath UnityProject \
  -executeMethod AiBA.Tests.Presentation.Grk32FlagshipSealVerify.RunSealVerify \
  -logFile artifacts/grk-pack-b/unity-seal-verify.log

# 封版册：禁止 -nographics；不要 -quit
/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity \
  -batchmode \
  -projectPath UnityProject \
  -executeMethod AiBA.Content.Editor.FlagshipSealAlbumCapture.RunSealAlbum \
  -logFile artifacts/grk-pack-b/unity-seal-album.log
```

Agent: Grok  
Model: Grok
