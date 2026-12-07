# GRK-05 · 7 大主打球馆曝光 / 高光压制 / 阴影层次校准

- **时间 (Asia/Shanghai)**：见文末「最近一次批处理实测」
- **冻结 Web 基准**：`71d3509` / v2.49.16
- **任务口径**：Wave 3 · GRK-05（P0）——统一曝光、高光压制与阴影层次；**不是**旧版 HUD GRK-05（AGY 已在 `819d60a5` 交付 `WebParityHudRenderer`）
- **独占文件**：
  - `UnityProject/Assets/AiBA/Presentation/FlagshipLightingCalibrationProfile.cs`
  - `UnityProject/Assets/AiBA/Presentation/FlagshipLightingCalibrationApplicator.cs`
  - `UnityProject/Assets/AiBA/Content/Editor/Grk05FlagshipLightingVerify.cs`
- **不改**：`AiBAFilmicGrade.cs` 核心结构、`VenuePresetManager.cs`、脏共享 HUD/材质/音频/TASKS 文件

## 范围（铁律 0.5）

只校准 7 馆：`indoor` / `theater90s` / `lunarCrater` / `flowerCourt` / `walkingCastle` / `rainforest` / `christmasEve`。  
**不含**海滩与其余 8 馆。

## Web → Profile 映射

| 馆 | Web `grade.js` LOOKS（+ modernLook） | Web `environments.js` 光 | Unity AGY 基线（FilmicGrade.ApplyVenuePreset） | GRK-05 Profile 校准点 | 针对反馈 |
|---|---|---|---|---|---|
| indoor | exp 1.00 · contrast≈1.20 · bloomThr **.87** · bloomStr .36 | 室内顶灯体系 | exp **0.74** · bloomThr **0.74** · bloomStr 0.34 | exp **0.70** · bloomThr **0.88** · bloomStr **0.20** · key 0.30 · fill 0.16 | NBA 地板清漆高光过曝 |
| theater90s | exp 0.90 · lift +0.018 · contrast≈1.076 · vignette 0.30 | 舞台聚光 + 暗看台 | exp 0.90 · lift 0.018 · shadowKeep 0.32 · key≈0.42 / fill≈0.12 | exp **0.94** · lift **0.028** · shadowKeep **0.50** · toeEnd **0.34** · fill **0.24** · ambientScale **1.28** | 看台/死角死黑 |
| lunarCrater | exp 1.00 · contrast 1.12 · bloomThr .90 | sun 2.02 · ambient .08 · 锐影 | exp **0.70**（偏闷） | exp **0.84** · lift 0.006 · key 1.90 · shadowStrength **0.72** | 真空影保留、中亮提一层 |
| flowerCourt | exp 1.00 · bloomThr .88 · sun 1.42 | ambient .29 · hemi .52 | exp 0.98 · bloomThr 0.88 | exp **0.94** · bloomThr **0.90** · key 1.28 · bloomStr 0.20 | 高原白花/日照不过曝 |
| walkingCastle | exp .995 · bloomStr .18 · sun 1.27 | ambient .14 | exp **0.76** | exp **0.84** · lift 0.008 · key 1.20 · fill 0.12 | 牧场欠曝拉回 |
| rainforest | exp 1.015 · sun 1.78 · ambient .28 | 树冠硬影 | exp 0.96 · key 1.62 · shadow 0.50 | exp **1.06** · lift **0.014** · fill **0.34** · shadowStrength **0.36** · ambientScale **1.22** | 人物/球衣偏暗 |
| christmasEve | outdoor 系 · ambient .43 · sun 1.35 | 雪地高反照 | exp 0.84 · key 1.25 · ambient×0.75 | exp **0.72** · bloomThr **0.90** · key **1.02** · ambientScale **0.78** · bloomStr 0.14 | 圣诞雪地泛白 |

完整数值以 `FlagshipLightingCalibrationProfile.FlagshipEntries` 为准。

## 运行时如何应用（零改共享文件）

1. `FlagshipLightingCalibrationApplicator` 经 `RuntimeInitializeOnLoadMethod(AfterSceneLoad)` 自动挂载（`DontDestroyOnLoad`）。
2. 每帧 `LateUpdate` 读 `VenuePresetManager.ActiveVenue`；切到 7 馆之一时：
   - 先调用 AGY 的 `AiBAFilmicGrade.ApplyVenuePreset(venueId)`（保留 LUT / DoF / AO 旗标）
   - 再 `FlagshipLightingCalibrationProfile.ApplyFull` 覆盖曝光/对比/lift/shadowKeep/toe/bloom 与 Key·Fill·Rim·ShadowStrength，并按 `ambientScale` 缩放环境光
3. 非旗舰馆：跳过，不碰灯光与 grade。
4. 切场后 0–2 帧会再断言一次（A+ Instantiate / IndoorArenaAtmosphere 可能晚一帧改灯）。

### 给 AGY 的可选接线（非必须）

若希望在 `ApplyVenue` 末尾显式触发（比轮询更早）：

```csharp
var app = FindFirstObjectByType<FlagshipLightingCalibrationApplicator>();
app?.RequestReapply(); // 或 app?.ApplyNow(ActiveVenue);
```

**不要**把校准数值抄进 `VenuePresetManager` / 重写 `AiBAFilmicGrade.ApplyVenuePreset`（PIT-04）。

## 公开 API

```csharp
FlagshipLightingCalibrationProfile.TryGet(VenuePresetKind, out Entry);
FlagshipLightingCalibrationProfile.ApplyToGrade(AiBAFilmicGrade, in Entry);
FlagshipLightingCalibrationProfile.ApplyToSceneLights(in Entry);
FlagshipLightingCalibrationProfile.ApplyFull(AiBAFilmicGrade, in Entry);

bool FlagshipLightingCalibrationApplicator.ApplyNow(VenuePresetKind, bool quiet = false);
void FlagshipLightingCalibrationApplicator.RequestReapply();
```

## 验证产物

- 目录：`artifacts/grk-05/`
- 每馆三帧（能拿到 Web 静帧时）：`{venue}-00-web.png` / `-01-before.png` / `-02-after.png`
- 报告：`artifacts/grk-05/grk-05-verify.md`

## 诚实残留

1. 验证器在空场景 + `VenuePresetManager.ApplyVenue` 下拍摄；A+ 馆画面可信，但不是真机 TrainingGym 连打对局帧。
2. GRK-03 `ProgressiveVenuesEvolutionController` 会随进度改圣诞/雨林灯光；校准在切场瞬间写入，演进中后期可能再次改 key/fill——若夜景再度洗白/压黑，需 AGY 在演进曲线上乘以本 Profile 系数（本任务不改演进控制器）。
3. indoor/theater 的 Rim 名依赖 `TheaterWarmStageSpot` / `ArenaStageSpot`；若某构建路径未创建同名灯，Rim 项会静默跳过，Key/Fill/Grade 仍生效。
4. 未改地板材质高光（`mat_*` 当前为他人脏文件）；地板过曝主要靠 bloomThreshold + exposure + key 压，材质层留给后续 GRK-16 类任务。
5. Web 静帧来自既有 `artifacts/web-vs-unity/web_*.png`（冻结对照副本），本任务未重新打开浏览器抓 Web。

## 复跑命令

```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.Grk05FlagshipLightingVerify.RunGrk05 \
  -logFile artifacts/grk-05/unity-grk05.log
```

## 最近一次批处理实测

- **时间 (Asia/Shanghai)**：2026-12-07 00:29:19 CST
- **状态**：PASS（profile 7/7 · shots 7/7 · webCopied 7/7）
- **Unity**：6000.3.29f1（无 `-nographics`，静音 PIT-09）
- **加载路径**：7 馆均 `APlus:AiBA/Venues/{id}/{id}_APlus`
- **亮度表（meanLum / over% / crush%）**：

| 馆 | before | after | 校准要点 |
|---|---|---|---|
| indoor | 0.310 / 0.00 / 4.20 | 0.301 / 0.00 / 2.72 | bloomThr 0.88 · exp 0.78 · key 1.18 |
| theater90s | 0.324 / 0.00 / 0.00 | 0.301 / 0.00 / 0.00 | lift 0.028 · shadowKeep 0.50 · fill 0.24 |
| lunarCrater | 0.310 / 0.00 / 44.16 | 0.319 / 0.00 / 43.78 | exp 0.84 · 真空影 shadow 0.72（天空死黑计入 crush） |
| flowerCourt | 0.652 / 0.00 / 0.00 | 0.620 / 0.00 / 0.00 | 略压高原高光 |
| walkingCastle | 0.575 / 0.00 / 2.51 | 0.595 / 0.00 / 2.22 | 牧场提亮 |
| rainforest | 0.332 / 0.00 / 0.00 | 0.375 / 0.00 / 0.00 | fill/exp 拉人物出树荫 |
| christmasEve | 0.597 / 0.00 / 0.00 | 0.512 / 0.00 / 0.00 | 雪地曝光/环境光下调 |

- **截图目录**：`artifacts/grk-05/{venue}-00-web.png` / `-01-before.png` / `-02-after.png`
- **日志**：`artifacts/grk-05/grk-05-verify.md` · `unity-grk05.log`
