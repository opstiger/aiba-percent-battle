# GRK-22 · 切场隐藏 + 残留粒子清零 + 暂停冻结（生命周期自查）

- **状态**：本地交付（验证 PASS；未 push）
- **提交**：`39c022ec`
- **基线 Web**：`71d3509` / v2.49.16
- **分支**：`g5-full-migration`
- **Agent / Model**：Grok / Grok

## 合同

1. **切场**：非当前馆的粒子 / 灯光 / 道具 → `SetActive(false)` **且** `ParticleSystem.Stop(StopEmittingAndClear) + Clear`
2. **暂停**：动画 / 模拟读 `liveDriver.IsGameplayPaused || liveDriver.IsInMenu`（PIT-02，不用 `timeScale`）
3. **PIT-04**：不新建第二套抢挂载 FX 控制器；只加共享助手 `GrkVenueFxLifecycle` 供独占控制器调用

## 新增

| 文件 | 作用 |
|---|---|
| `UnityProject/Assets/AiBA/Presentation/GrkVenueFxLifecycle.cs` | HideRoot / StopAndClear / 暂停判定助手 |
| `UnityProject/Assets/AiBA/Content/Editor/Grk22VenueSwitchLifecycleVerify.cs` | 切场回归 + 暂停粘性验证 |
| `docs/migration/GRK-22-VENUE-SWITCH-LIFECYCLE.zh-CN.md` | 本交接 |
| `artifacts/grk-22/venue-switch-regression.log` | 必交付回归日志（未入库若 gitignore） |

## 控制器审计表

| 任务 | 控制器 | 切场隐藏 | 暂停门控 | GRK-22 改动 |
|---|---|---|---|---|
| GRK-01 | `TianshanWeatherController` | 挂在 `customVenueRoot`（切场由 VenuePresetManager 重建） | **补** Update 自读 `IsGameplayPaused\|\|IsInMenu` | 已修 |
| GRK-01 | `TianshanBloomAndDandelionController` | 同上 | **补** Update 自读 | 已修 |
| GRK-03 | `ProgressiveVenuesEvolutionController` | `ResetOnSwitch` 清粒子（经理调用） | 已自读 | **已正确** |
| GRK-04 | `BallStreakTrailController` + `BallStreakTrailGymHook` | 全局拖尾（非馆属） | GymHook `SyncPause` 已读 | **已正确**（拖尾本体由 Hook 门控） |
| GRK-05 | `FlagshipLightingCalibrationApplicator` | 按 ActiveVenue 重贴；非旗舰跳过 | **补** 暂停跳过 quiet 补刷 | 已修 |
| GRK-06 | `ArenaBillboardAndBeamShowController` | 不合格馆 HideRoot | 已读 | Hide 改走 `HideRoot` + `ForceDeactivateForVerify` |
| GRK-07 | `Theater90sVolumetricRig` | HideAndRestore → HideRoot | 已读 | Hide 清粒子 |
| GRK-08 | `HoopNetSwishDynamicsController` | 全局网动（城堡气氛旁路） | 已读 | **已正确**（非馆属残留） |
| GRK-09 | `LunarCraterWonderController` | Hide → HideRoot | 已读 | Hide 清粒子 |
| GRK-10/20 | `ChristmasWestieAndTreeController` | Hide → HideRoot | 已读 | Hide 清粒子 |
| GRK-11 | `RainforestLifeAndMistController` | Hide → HideRoot | 已读 | Hide 清粒子 |
| GRK-12/21 | `TianshanPuddleAndAlpenglowFx` | Hide → HideRoot | 已读 | Hide 清粒子 |
| GRK-13 | `PlayerHotHandAuraController` | 全局热手 | 已读 | **已正确** |
| GRK-14 | `HeroMomentScreenFxController` | 全局英雄特写 | 已读 | **已正确** |
| GRK-15 | `CourtShotRippleFxController` | 全局涟漪 | 已读 | **已正确** |
| GRK-16 | `ShotConfettiCannonController` / `ShotArcAssistDotsController` | 全局 | 已读 | **已正确** |
| GRK-17 | `HeroVenueLightingMatcher` | 按馆重贴 MPB | **补** 暂停冻结 + 切场才重扫（修 MARVIS-23 P0） | 已修 |
| GRK-18 | `FlagshipFloorGlossPreset` | 非旗舰清 overlay；已有 `IsGameplayFrozen` | **接通** LateUpdate 门控 | 已修 |
| GRK-19 | `CourtPropsDetailEnhancer` | 不合格馆 HideRoot | 已读 | Hide 改走 `HideRoot` |

## 残留 / 诚实缺口

1. **WalkingCastle 气氛**（`WalkingCastleAtmosphereController`）不在 Grok 独占清单内，本项未改；仅透过 GRK-08 暂停时旁路 `PauseAtmosphere`。
2. **GRK-01 天气/开花** 仍由 `VenuePresetManager` 挂在 `customVenueRoot`；切场销毁根节点是主清理路径，本项补的是暂停自读，不是第二套挂载。
3. **BallStreakTrailController** 本体不自读 driver，由 **GymHook** 统一 `SyncPause`（与交付时设计一致）；若有人绕过 Hook 单独挂拖尾，需自行 `SetPaused`。
4. 验证器以 ForceActivate/ForceDeactivate + `ApplyVenue` 七馆冒烟为主；完整 Play Mode 肉眼叠画面仍建议 AGY/Marvis 抽检。

## 验证命令

```bash
# 纯编译（可 -nographics）
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -nographics -quit \
  -projectPath "$(pwd)/UnityProject" \
  -logFile artifacts/grk-22/unity-grk22-compile.log

# 切场回归（API/日志；本项不强制 Camera.Render）
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -nographics -quit \
  -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.Grk22VenueSwitchLifecycleVerify.RunGrk22 \
  -logFile artifacts/grk-22/unity-grk22.log
```

## 未改（他人脏树）

未 stage：`RackRushSession.cs`、`ClassicRackRush.cs`、`mat_*.mat`、localization、TASKS、ledger、以及临时移开的他人未跟踪 WIP（编译后已移回）。
