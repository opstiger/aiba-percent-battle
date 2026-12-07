# AGY-S6 · 森林 (`rainforest`) 实战轮廓、遮挡与曝光审计

- **采集时间 (UTC)**：2026-12-06T12:01:30Z
- **Unity 版本**：`6000.3.29f1` / GPU：`Apple M4`
- **基准**：冻结 Web `71d3509`

## 一、资产修正
- `UnityProject/Assets/AiBA/Resources/AiBA/Venues/rainforest/rainforest_APlus.prefab`：
  1. **清除转播机位遮挡**：将斜穿转播机位（`-9.5, 4.2, 4.5`）→ 篮筐视野走廊的左翼前景栖木与叶丛（`rainforestPerchWood` / `rainforestPerchFoliage`）向场外上方平移 `(-3.0, +1.4, 0)`，并将悬垂枝叶 `rainforestOverhangingBranches` / `rainforestOverhangingLeaves` 整体上提 `+2.2m`，保留顶部树冠框架与丁达尔透光同时确保篮筐与油漆区 100% 通畅。
  2. **清理静态演示球**：禁用残留的 Web 演示态静态篮球 `mesh_244_passerBall`。

## 二、视线遮挡、曝光与网格完整性实测
- **实心枝叶遮挡**：弧顶投篮、左翼转播、右底角三机位对物理篮圈 `(0, 3.05, -8.00)` **0 实心枝叶遮挡**（仅穿透半透明体积雾片 `rainforestPhantomMistVeil_{0,1,2}`）。
- **网格完整性**：空 `MeshRenderer` `0`，单面破面材质槽 `0`。
- **曝光统计**：
  - 竖屏投篮 (`artifacts/agy-s6/rainforest_shot_portrait.png`)：平均亮度 `0.244`，过曝(>0.96) `0.00%`，死黑(<0.03) `0.03%`
  - 转播广角 (`artifacts/agy-s6/rainforest_broadcast_wide.png`)：平均亮度 `0.185`，过曝(>0.96) `0.00%`，死黑(<0.03) `1.84%`
  - 篮筐轮廓特写：`artifacts/agy-s6/rainforest_rim_silhouette.png`
