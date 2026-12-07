# AGY-S5 · NBA (`indoor`) 与复古馆 (`theater90s`) 实战光影收口与坐标审计

- **采集时间 (UTC)**：2026-12-06T11:59:01Z
- **Unity 版本**：`6000.3.29f1` / GPU：`Apple M4`
- **统一物理篮圈基准**：`(0.000, 3.050, -8.000)`（对齐 `IndoorBallFlight.RimZ = -8` / `TrainingGymConfig.HoopCenter`）

## 一、本轮独立修正项

1. **移除预制体残留的 Web 演示态静态篮球 (`passerBall`)**：
   - `indoor_APlus.prefab`：禁用 `mesh_814_passerBall`
   - `theater90s_APlus.prefab`：禁用 `mesh_699_passerBall`
   - `VenueAPlusImporter.cs`：新增全场地 `passerBall` 自动剔除，防止后续重导回流“鬼影双球”。
2. **保留并复核复古馆底线与边线广告板防穿模坐标（沿用 `897ca17`）**：
   - `mesh_357` (`backBoard`)：`z = -11.78m`（位于全部 8 名底线摄影师 `z = -11.24..-10.97` 与吉祥物之后，0 穿模）。
   - `mesh_358 / mesh_359` (`leftBoard / rightBoard`)：`x = ±10.40m`（外推 `+0.75m`，避开边线 VIP）。

## 二、两场地板接触、倒影绑定与曝光实测

| 场地 | 地板节点与接触高度 `topY` | 倒影材质与强度 | 竖屏投篮机位 (`720×1280`) 亮度 / 过曝 / 死黑 | 侧翼广角机位 (`1280×720`) 亮度 / 过曝 / 死黑 |
| --- | --- | --- | --- | --- |
| `indoor` | `mesh_352_courtFloor` · `topY = 0.0150m` (`32×36m`) | `mat_courtFloor_reflective` (`_ReflMultiplier = 0.48` + `AiBAPlanarFloorReflection 0.38`) | `0.332` / `0.00%` / `4.14%` | `0.292` / `0.00%` / `8.00%` |
| `theater90s` | `mesh_363_courtFloor` · `topY = 0.0150m` (`32×36m`) | `mat_courtFloor_reflective` (`_ReflMultiplier = 0.50` + `AiBAPlanarFloorReflection 0.42`) | `0.366` / `0.00%` / `0.00%` | `0.320` / `0.00%` / `2.85%` |

## 三、可复跑证据与命令

- **两机位 + 底线净空原图**：
  - `artifacts/agy-s5/indoor_shot_portrait.png`、`artifacts/agy-s5/indoor_wide_broadcast.png`、`artifacts/agy-s5/indoor_baseline_clearance.png`
  - `artifacts/agy-s5/theater90s_shot_portrait.png`、`artifacts/agy-s5/theater90s_wide_broadcast.png`、`artifacts/agy-s5/theater90s_baseline_clearance.png`
- **复跑命令**：
```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.VenueGameplayAuditCapture.RunAgyS5Audit \
  -logFile artifacts/agy-s5/unity-s5-audit.log
```
