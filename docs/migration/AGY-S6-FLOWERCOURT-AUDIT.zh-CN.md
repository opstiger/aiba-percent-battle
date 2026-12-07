# AGY-S6 · 鲜花场 (`flowerCourt`) 实战轮廓、遮挡与曝光审计

- **采集时间 (UTC)**：2026-12-06T12:00:18Z
- **Unity 版本**：`6000.3.29f1` / GPU：`Apple M4`
- **基准**：冻结 Web `71d3509`

## 一、资产修正
- `UnityProject/Assets/AiBA/Resources/AiBA/Venues/flowerCourt/flowerCourt_APlus.prefab`：禁用残留的 Web 演示态静态篮球 `mesh_493_passerBall`，消除草地上的静态“鬼影球”。

## 二、三机位视线遮挡、曝光与网格完整性实测
- **篮筐视线遮挡检测**（目标物理篮圈 `0, 3.05, -8.00`）：
  - 弧顶投篮机位 (`0, 2.35, 4.6`)：**通畅（0 遮挡）**
  - 转播机位 (`-9.5, 4.2, 4.5`)：**通畅（0 遮挡）**
  - 右底角机位 (`7.4, 2.2, -6.5`)：**通畅（0 遮挡）**
- **网格完整性**：空 `MeshRenderer` `0`，单面破面材质槽 `0`。
- **曝光统计**：
  - 竖屏投篮 (`artifacts/agy-s6/flowerCourt_shot_portrait.png`)：平均亮度 `0.670`，过曝(>0.96) `0.00%`，死黑(<0.03) `0.15%`
  - 转播广角 (`artifacts/agy-s6/flowerCourt_broadcast_wide.png`)：平均亮度 `0.626`，过曝(>0.96) `0.00%`，死黑(<0.03) `0.63%`
  - 篮筐轮廓特写：`artifacts/agy-s6/flowerCourt_rim_silhouette.png`
