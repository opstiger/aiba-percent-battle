# AGY-S8 · 月球与主题场公用篮架视觉坐标 vs 统一物理篮圈对齐审计

- **采集时间 (UTC)**：2026-12-06T12:03:15Z
- **Unity 版本**：`6000.3.29f1` / GPU：`Apple M4`
- **统一物理篮圈基准**：`(0.000, 3.050, -8.000)`（对齐 `IndoorBallFlight.RimZ = -8`、`TrainingGymConfig.HoopCenter = (0, 3.05, -8)`、`src/audio/hoop-audio.js` `HOOP_Z = -8`）

## 一、七场地视觉篮圈 (`rimRing`) vs 物理篮圈毫米级比对

| 场地 | 视觉篮圈节点 | 视觉中心 (X, Y, Z) | 与物理篮圈偏差 Δ (mm) | 篮板中心 (X, Y, Z) | 链网/篮网节点数 |
| --- | --- | --- | ---: | --- | ---: |
| `lunarCrater` | `mesh_208_rimRing` | `(0.000, 3.050, -8.000)` | **`0.0`** (`dx=+0.0, dy=+0.0, dz=+0.0`) | `lunarBasaltBackboard (0.00, 3.54, -8.68)` | 2 |
| `indoor` | `mesh_569_rimRing` | `(0.000, 3.050, -8.000)` | **`0.0`** (`dx=+0.0, dy=+0.0, dz=+0.0`) | `mesh_550 (0.00, 3.50, -8.62)` | 2 |
| `theater90s` | `mesh_581_rimRing` | `(0.000, 3.050, -8.000)` | **`0.0`** (`dx=+0.0, dy=+0.0, dz=+0.0`) | `mesh_562 (0.00, 3.50, -8.62)` | 2 |
| `flowerCourt` | `mesh_477_rimRing` | `(0.000, 3.050, -8.000)` | **`0.0`** (`dx=+0.0, dy=+0.0, dz=+0.0`) | `meadowBackboard (0.00, 3.50, -8.70)` | 4 |
| `rainforest` | `mesh_156_rimRing` | `(0.000, 3.050, -8.000)` | **`0.0`** (`dx=+0.0, dy=+0.0, dz=+0.0`) | 复古木板篮架 | 4 |
| `walkingCastle` | `mesh_395_rimRing` | `(0.000, 3.050, -8.000)` | **`0.0`** (`dx=+0.0, dy=+0.0, dz=+0.0`) | `castleBasketBackboards (0.00, 3.50, -8.66)` | 4 |
| `christmasEve` | `mesh_296_rimRing` | `(0.000, 3.050, -8.000)` | **`0.0`** (`dx=+0.0, dy=+0.0, dz=+0.0`) | 冰雪圣诞篮架 | 4 |

## 二、资产修正与视觉证据
- **清理月球静态演示球**：禁用 `lunarCrater_APlus.prefab` 中残留的 `mesh_347_passerBall`（至此 7/7 场馆全部清零静态“鬼影球”）。
- **物理基准绿球实拍侧视图**：`artifacts/agy-s8/{lunarCrater,walkingCastle,christmasEve,theater90s}_hoop_side.png`（绿色物理圆心球精准居中于视觉 `rimRing` 圆心）。
- **复跑命令**：
```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.VenueGameplayAuditCapture.RunAgyS8Audit \
  -logFile artifacts/agy-s8/unity-s8.log
```
