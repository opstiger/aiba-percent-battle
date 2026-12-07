# U-LIGHTSHOW-01 工程落地说明（2026-12-07）

- **范围**：仅 U-LIGHTSHOW-01。未开工 U-LOOK-01 / U-COLOR-01 / U-FX-01 / U-VENUE-LUNAR；未回滚 U-HOOP-01。
- **体验判定**：待复核。本包不自签 G4 / 1:1。
- **依据**：已签收 G1 [G1-TRUTH-U-HOOP-01-U-LIGHTSHOW-01](G1-TRUTH-U-HOOP-01-U-LIGHTSHOW-01.zh-CN.md)；Web `buildArenaVolumetricBeams` + `updateTheater90s`。

## 改动摘要

1. **唯一写入者**：`IndoorArenaAtmosphere` 持有 Web Fresnel 体积光柱（indoor **2** @ `_Strength=0.068`，theater **3** @ `0.105`）；theater 柱独立挂在 `TheaterVolumetricBeams`，A+ 关氛围组时不再误杀光柱。
2. **多头降服**：`ArenaBillboardAndBeamShowController.BuildCeilingBeams` 不再生成 Spot+Quad；`Theater90sVolumetricRig.BuildAmberShafts` 不再生成 6 根琥珀柱与暖 Spot（`ShaftCount=0`）。
3. **节奏 / 暂停**：`ArenaVolumetricBeam._BeamTime` 与 `TheaterHazeVeil._HazeTime` 由 `AdvanceAtmosphereClock` 驱动；暂停走 `IsGameplayPaused` / `IsInMenu`（PIT-02），不再单靠 `timeScale`。
4. **雾场对齐 Web theater90s**：`near=2.5` / `far=26.5` / fog `#233142` / bg `#141b27`。

## 门禁

```bash
bash scripts/unity-run-locked.sh --timeout 300 --wait-lock 600 -- \
  "/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -nographics -aibaSilent 1 \
  -projectPath "$(pwd)/UnityProject" \
  -logFile /tmp/aiba-g2-ulightshow01.log \
  -executeMethod AiBA.Tests.Presentation.ULightshow01ParityCheck.Run
```

报告：`artifacts/g2-ulightshow01/g2-run.txt`。Editor 门禁 ≠ 真机 1:1。

## 已知留给 Marvis / 真机

- GRK-06 仍可挂 VIP 霓虹 / LED 字浪 / 地板热区（非体积光柱）；真机需确认观感是否仍「加戏」。
- GRK-07 尘絮 / 丝绒 / 包浆仍可在 Theater90s 启用，可能与 A+/氛围组叠层。
- Web `updateTheater90s` 的 puff/mote 点云未逐粒子复刻；现有 dust 为近似。
- 未做 Editor ForceShow / 手喂截图；正式验收须真机同机位对比冻结 Web。
