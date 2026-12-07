# GRK-24 · 7 大主打球馆天空盒与远景地平线雾效融合

**状态**：本地已提交 `f4fcf102` · 未 push  
**时间**：2026-12-07 Asia/Shanghai  
**Agent**: Grok · Model: unreported  
**Web 冻结**：`71d3509` / v2.49.16 · 对照 `docs/AESTHETICS_AND_CRAFT_GUIDE.md`（**禁止真空罩雾**）

## 交付

| 项 | 路径 |
|---|---|
| 独占地平线雾增强 | `UnityProject/Assets/AiBA/Presentation/FlagshipHorizonFogEnhancer.cs` |
| 柔边地平线霾着色器 | `UnityProject/Assets/AiBA/Resources/AiBA/Shaders/AiBAFlagshipHorizonHaze.shader` |
| 批处理验证器 | `UnityProject/Assets/AiBA/Content/Editor/Grk24HorizonFogVerify.cs` |
| 实拍目录 | `artifacts/grk-24/`（gitignore，未入库） |
| 本交接 | `docs/migration/GRK-24-HORIZON-FOG-BLEND.zh-CN.md` |

## PIT-04 检索结论（不另起第二套全局雾导演）

| 已有 | 归属 | 本项策略 |
|---|---|---|
| `VenuePresetManager` 各馆 `RenderSettings.fog*` | 场馆雾色/起止真源 | **不改**；本项只 soft-clamp / AssertBaseline 叠加 |
| `IndoorArenaAtmosphere` 室内/剧院雾 + `TheaterHazeVeil` | AGY · 碗区/剧院烟雾 | **不改**；`SoftNudge` + 上缘柔带 |
| `ProgressiveVenuesEvolutionController`（雨林/圣诞/月球雾逐帧） | GRK-03 | **不改**；雨林 day `fogStart≈28` 由 LateUpdate soft-clamp ≤16 |
| `WalkingCastleAtmosphereController` | AGY · 烟囱/旗帜 | **不改**；本项只叠云海地平线柔带 |
| `TianshanWeatherController` / `TianshanPuddleAndAlpenglowFx` | GRK-01/12 | **不改雾**；`flowerCourt` 用 AssertBaseline 接雪山空气透视 |
| `FlagshipLightingCalibrationApplicator`（GRK-05） | 灯光/grade | 并存；本项不抢 Key/Fill |
| `GrkVenueFxLifecycle`（GRK-22） | 切场隐藏/暂停 | 复用 `HideRoot` + `IsGameplayFrozenInScene` |

仅 7 大主打馆；暂停中的 8 个非旗舰馆**不重调**。

## 接线（不碰脏共享文件）

- `RuntimeInitializeOnLoadMethod(AfterSceneLoad)` 自动挂 `FlagshipHorizonFogEnhancer`（DontDestroyOnLoad）
- 监视 `VenuePresetManager.ActiveVenue`；非旗舰 `LeaveVenue` 恢复进场雾快照 + `GrkVenueFxLifecycle.HideRoot` 霾带
- **ComposeMode**
  - `AssertBaseline`：`flowerCourt` 写入精修起止（start=12≤16）
  - `SoftNudge`：indoor / theater90s / walkingCastle / rainforest / christmasEve — 不抢 Progressive/Arena 雾色，只把 `fogStart` 从真空危险区拉回工艺范围，并同步柔带色到 live `fogColor`
  - `VacuumLeave`：`lunarCrater` 保持 `fog=false`、无霾带（美学指南月球真空例外）
- 柔带：`BuildOpenCylinderBand` **开口圆柱环**（无盖），**不是**球壳真空罩；竖直 UV 柔边 + 轻噪声
- 暂停：`IsGameplayPaused \|\| IsInMenu` → 冻结 scroll（PIT-02）
- 未改：VenuePresetManager / HUD / session/driver / bulletin / TASKS-FOR-GROK / 脏 `mat_*.mat` / RackRushSession / ClassicRackRush

## 自检

- 状态：**PASS**（smoke **12/12** · 广角实拍 **7/7** · web still **7**）
- `artifacts/grk-24/verify-log.txt` / `grk-24-verify.md`
- 广角 720×1280（每馆 before + after；`*-wide.png` = after 别名）：
  - `indoor-01-before-wide.png` / `indoor-02-after-wide.png`
  - `theater90s-01-before-wide.png` / `theater90s-02-after-wide.png`
  - `lunarCrater-01-before-wide.png` / `lunarCrater-02-after-wide.png`
  - `flowerCourt-01-before-wide.png` / `flowerCourt-02-after-wide.png`
  - `walkingCastle-01-before-wide.png` / `walkingCastle-02-after-wide.png`
  - `rainforest-01-before-wide.png` / `rainforest-02-after-wide.png`（before 模拟 Progressive 真空 start=28 → after clamp **14.4**）
  - `christmasEve-01-before-wide.png` / `christmasEve-02-after-wide.png`
- Web 对照：复制既有 `artifacts/web-vs-unity/web_*.png`；**本回合未新开浏览器抓 Web 动态帧**
- 编译：`artifacts/grk-24/unity-grk24-compile.log` · `-nographics` · EXIT 0 · 无 `error CS`
- 有图验证：`artifacts/grk-24/unity-grk24.log` · **未**加 `-nographics`（PIT-07）· EXIT 0 · PASS  
  （误跑过一次 `-nographics`+拍图 → Metal crash；证据留在 `unity-grk24-compile-nographics-crash-evidence.log`，已按 PIT-07 纠正）

## 诚实残差

1. **Unity 线性雾 ≠ 体积雾**：柔带是开口圆柱透明霾，不是 VFX Graph / volumetric fog；远山空气透视有上限。
2. **indoor / theater90s** 几乎没有「远地形」——效果主要是碗区/穹顶上缘柔霾，地平线语义弱于户外四馆。
3. **lunarCrater** 刻意保持真空（`fog=false`、无带）；广角只作七馆对照集齐，不是加大气雾。
4. **walkingCastle** 远景深色云海主要来自 APlus/天空盒既有云层，本项只叠 whisper-soft 柔带，无法单靠雾把云海「擦成」无缝渐变。
5. **rainforest** Progressive 仍逐帧写雾；本项 LateUpdate soft-clamp 把 day start≈28 拉回 ≤16，但若 Progressive 之后又有别的系统晚一帧覆写，需再观察真机一回合。
6. 批处理加载 APlus + 代理灯光，未跑完整「蓄力→进球」真机回合；未改他人脏 WIP。

## 复跑

```bash
/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -quit \
  -projectPath UnityProject \
  -logFile artifacts/grk-24/unity-grk24.log \
  -executeMethod AiBA.Content.Editor.Grk24HorizonFogVerify.RunGrk24
# 有图验证禁止 -nographics（PIT-07）
```

## SHA

`f4fcf102e1aa0c2bcb3e62aae990fc997fd26eb4`
