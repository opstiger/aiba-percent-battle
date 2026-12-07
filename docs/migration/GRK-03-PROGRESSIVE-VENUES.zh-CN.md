# GRK-03 · 其余 4 大动态演进场馆（映射报告）

- **时间 (Asia/Shanghai)**：2026-12-06 夜间冲刺
- **独占控制器**：`UnityProject/Assets/AiBA/Presentation/ProgressiveVenuesEvolutionController.cs`
- **验证器**：`UnityProject/Assets/AiBA/Content/Editor/Grk03ProgressiveVenuesVerify.cs`
- **产物目录**：`artifacts/grk-03/`
- **冻结 Web 基准**：本仓 `src/` @ `71d3509` / v2.49.16

## API（任务规定，已实现）

| 方法 | 用途 |
|---|---|
| `AttachToVenue(VenuePresetKind venue, GameObject root)` | 绑定雨林 / 圣诞 / 月球 / 海滩之一，在 root 下挂 `GRK03_ProgressiveFx` |
| `SetShotProgress(float progress01)` | 写入目标进度（0..1），内部 smoothDamp 跟进 |
| `SetPaused(bool)` | 冻结 StepTime |
| `ResetOnSwitch()` | 清零进度 / 任务钟 / 涟漪能量，并重刷起始视觉 |

额外（验证器用，产品接线非必须）：`SnapToProgress()`、`StepTime(float dt)`，以及只读通道 `Stage` / `Dusk` / `Night` / `Firefly` / `EclipseAmount` / `CrystalPower` / `ChristmasNight` / `BeachLamp`。

## Web → Unity 映射

### 共用进度源

- Web：`environments.js` `getEnvironmentProgress()`（battle / contest / rackrush 分支）。
- Unity：由 AGY 在比赛驱动里算好 `t∈[0,1]` 后调用 `SetShotProgress(t)`（同 GRK-01 接线方式）。本控制器**不**自己读比分。

### 1) rainforest · `progression: rainforestNight`

| Web | Unity |
|---|---|
| `rainforest.js` `updateCycle`：`dusk=smoothstep(p,.14,.34)*(1-smoothstep(p,.40,.52))`；`night=smoothstep(p,.38,.50)`；`darkPitch=smoothstep(p,.45,.53)*(1-smoothstep(p,.64,.84)*.35)`；`firefly=smoothstep(p,.52,.80)` | 同式写入 `Dusk/Night/DarkPitch/Firefly`，驱动 Key/Fill/Fog |
| 阶段注释：0..0.22 午后 → 0.22..0.44 暮色 → 0.44..0.56 漆黑 → 0.52..1 萤火虫夜 | `Stage`：`afternoonSun` / `sunsetDusk` / `pitchBlack` / `fireflyNight` |
| `DAY_SUN/DUSK_SUN/NIGHT_SUN` 等色与 intensity lerp | 同 hex / 同 intensity 公式 |
| `buildForestFireflies` 360 mobile，wake 阈值 `smoothstep(ff, wake*.82, …)` | `ForestFireflyMobile=360` ParticleSystem，wake 阈值同式 |
| 篮筐墨水涟漪萤火虫 120 mobile + overdamped 推开 | `HoopFireflyMobile=120`；进度跳变时 `rippleEnergy` 代理一次冲击（见缺口） |
| smoothDamp `smoothTime=2.0 / maxSpeed=0.15`（非 battle） | 同 |

### 2) christmasEve · `progression: christmasNight`

| Web | Unity |
|---|---|
| `christmas-court.js` `c.day = min(1, day+dt/62)` | 同时间推进，且 `SetShotProgress` 会 `max` 抬升 day（投篮进度可加速入夜） |
| `night=smooth(day,.20,.89)`；phase 在 dusk/blueHour 两段 lightPhases 间插值 | 同；`ChristmasNight` 暴露 |
| `environmentPhase`：day&lt;.28 dusk / &lt;.68 blueHour / else night | `Stage` 同名 |
| `lightPhases` 三组 fog/top/horizon/warm/key/fill + levels | 常量照搬 |
| 飘雪 `snowRate` / `gust`（67s 周期 front） | ParticleSystem 发射率跟 snowRate/gust |
| 树灯 / 路灯 / 窗暖光随 night 增强 | PointLight intensity 同 lerp 公式 |

### 3) lunarCrater · `progression: lunarEclipse`

| Web | Unity |
|---|---|
| `world-wonders.js` `eclipse=smoothstep(p,0.42,0.74)` | `EclipseAmount` 同式 |
| `crystalPower=0.18+smoothstep(p,0.12,0.82)*0.90` | 同，驱动 12 个晶簇代理 emissive |
| stage：`eclipse>0.65 redEclipse` / `p>0.38 landerDescent` / `p>0.18 baseAwakening` / else `apolloDay` | 同 |
| 地球位姿 lerp + 日食染色 | `EarthProxy` 位移与 emission |
| lander：`p>=.24 \|\| makes>=3` 启动，`altitude=36*(1-landing)^2`，`landing=mission/5.8` | `SupplyLanderProxy` 同；`makesProxy≈round(progress*24)` |
| `LUNAR_DAY_*` / `LUNAR_ECL_*` 灯光雾色 | 同 hex |
| `lunarHoopLight = 0.25+eclipse*1.55` | PointLight 同 |

### 4) beachSunset · `progression: sunsetToNight`

| Web | Unity |
|---|---|
| `environments.js` `updateBeachSunset` | `ApplyBeach` |
| `skyStops` `[0xf1a05f,0xb86792,0x39466f,0x07111f]` + `colorFromStops` | 同 |
| 太阳盘：`y=8.5-p*10.5`，`x=-18+p*2.5`，opacity `1-smoothRange(.55,.75)` | `SunDisc` 同 |
| 海水 `oceanStart→oceanNight`；灯 `lamp=smoothRange(.5,.85)` | 同 |
| phase：p&lt;.25 golden / &lt;.5 sunset / &lt;.75 dusk / night | `Stage` 同名 |
| sun/hemi/ambient intensity 公式 | Key/Fill/Ambient 同 |

## 诚实缺口（Unity 工程差，非掉阶段）

1. **雨林墨水涟漪**：Web 对每个飞行中篮球做连续 slipstream；本控制器在**未接线球 Transform** 前，用 `progress` 跳变代理冲击。AGY 若要 1:1 物理，可后续加可选 `NotifyBallNearHoop(Vector3)`（当前任务 API 未要求，故未暴露）。
2. **圣诞脚印被新雪盖住 / 礼盒擦板落雪 / 铜铃**：属 `AIBAChristmasCourt` 交互层，本任务只交付**暮色→入夜 + 飘雪 + 暖灯增强**演进通道。
3. **月球 GLB 探月器 / 宇航员 / 玉兔 / 轨道站大屏**：仍用现有 `lunarCrater_APlus` 场景资产；本控制器叠加日食光雾、地球遮日代理、补给舱降落代理与晶簇发光。完整 GLB 动画仍归场景 prefab。
4. **海滩火烈鸟 / 快艇 / 飞艇 / 鸥**：Web 装饰物；本控制器覆盖日落→霓虹夜的天空 / 太阳 / 海色 / 路灯主路径。验证器用 procedural stand-in（仓库无 `beachSunset_APlus` prefab）。
5. **粒子 / 几何代理**：萤火虫与雪花用 ParticleSystem，而非 Web ShaderMaterial Points；色相与 wake 阈值对齐，渲染路径不同。

## 复跑命令

```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity"   -batchmode -quit -projectPath "$(pwd)/UnityProject"   -executeMethod AiBA.Content.Editor.Grk03ProgressiveVenuesVerify.RunGrk03   -logFile artifacts/grk-03/unity-grk03.log
```

## AGY 接线说明（本任务不改共享文件）

对照 `19e1bc83` 对 GRK-01 的接法，在 `VenuePresetManager` 里：

1. **Build 时**（`BuildRainforestVenue` / `BuildChristmasEveVenue` / `BuildLunarCraterVenue` / `BuildBeachSunsetVenue` 末尾，自定义 root 就绪后）：

```csharp
var evo = customVenueRoot.AddComponent<ProgressiveVenuesEvolutionController>();
evo.AttachToVenue(preset, inst /* 或 customVenueRoot 下的场馆根 */);
```

2. **进度推进**（与天山同一处 `SetShotProgress` 循环）：

```csharp
if (customVenueRoot.TryGetComponent<ProgressiveVenuesEvolutionController>(out var evo))
    evo.SetShotProgress(t);
```

3. **暂停**：`evo.SetPaused(liveDriver.IsGameplayPaused || …)`（与室内氛围同一判据）。
4. **切场**：旧场 `ResetOnSwitch()` 或随 root Destroy；新场重新 `AttachToVenue`。
5. **不要**再写第二份同名演进控制器；本文件是四场唯一 GRK-03 真源。

详见同目录 `GRK-03-HANDOFF-TO-AGY.zh-CN.md`。


## 实测结果（Asia/Shanghai 2026-12-06 23:14 CST）

- Unity batchmode **exit 0**，`Grk03ProgressiveVenuesVerify` **PASS 4/4**
- 日志：`artifacts/grk-03/unity-grk03.log` / `verify-log.txt` / `grk-03-verify.md`
- 阶段核对：
  - rainforest `afternoonSun` → `fireflyNight`（firefly=1.000）
  - christmasEve `christmasDusk` → `christmasNight`（ChristmasNight=1.000）
  - lunarCrater `apolloDay` → `redEclipse`（eclipse=1.000, crystal=1.080）
  - beachSunset `golden` → `night`（BeachLamp=1.000；无 APlus prefab，用 stand-in）
- 截图（gitignore 的 `artifacts/`，本地证据不进仓，同 GRK-01）：
  - `artifacts/grk-03/rainforest-01-start.png` / `rainforest-02-progressed.png`
  - `artifacts/grk-03/christmasEve-01-start.png` / `christmasEve-02-progressed.png`
  - `artifacts/grk-03/lunarCrater-01-start.png` / `lunarCrater-02-progressed.png`
  - `artifacts/grk-03/beachSunset-01-start.png` / `beachSunset-02-progressed.png`
