# U-HOOP-01 工程落地说明（2026-12-07）

- **范围**：仅 U-HOOP-01。未开工 U-LIGHTSHOW-01 / U-LOOK-01 / U-COLOR-01 / U-FX-01 / U-VENUE-LUNAR。
- **体验判定**：待复核。本包不自签 G4 / 1:1。
- **依据**：已签收 G1 [G1-TRUTH-U-HOOP-01-U-LIGHTSHOW-01](G1-TRUTH-U-HOOP-01-U-LIGHTSHOW-01.zh-CN.md)；Web `BOARD_Z=-8.62`、`setArenaHoopStyle`、各馆 `setPlaceHoops`。

## 改动摘要

1. `ChristmasEve` 进入 `customBackstop`，切馆时关闭现代玻璃/方框/支架，消除实锤双层。
2. `SetModernBackstopVisible` 隐藏名补 `SquareTop/Bottom/Left/Right`（及 `VintageBackstopMesh`）。
3. `TrainingGymConfig.BoardZ = -8.62`；切馆时 `AlignNearHoopAssemblyToWebBoardZ`；SceneGen / HoopNet proxy / 场景与 prefab 烘焙 Z 同步。
4. 月球：`LunarOctagonBackboard` → `LunarBasaltBackboard`（圆玄武岩石板近似 Web outline）。
5. Theater90s：Resources 加载 `vintage_backstop`（自 `assets/arena-backstops/vintage.glb` Blender 转 FBX）；Indoor 仍用 modern。
6. 圣诞：按 Web `christmasSteelStanchion` 控制点补钢管主架/副拉杆/木脚 + 雪帽。

## 门禁

```bash
bash scripts/unity-run-locked.sh --timeout 300 --wait-lock 600 -- \
  "/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -nographics \
  -projectPath "$(pwd)/UnityProject" \
  -logFile /tmp/aiba-g2-uhoop01.log \
  -executeMethod AiBA.Tests.Presentation.UHoop01ParityCheck.Run
```

报告：`artifacts/g2-uhoop01/g2-run.txt`。Editor 门禁 ≠ 真机 1:1。

## 已知留给 Marvis / 真机

- Indoor FBX+玻璃为「支架+板」单套（SOURCES：资产只定支撑）；真机仍需同机位确认无叠层观感。
- 月球为圆柱近似，非 Web 侵蚀多边形 outline 1:1 网格。
- 复古 vintage FBX 轴/材质需真机对照 `vintage.glb`。
- 非 7 大主打的 8 馆未精雕。
