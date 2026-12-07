---
AIGC:
    Label: "1"
    ContentProducer: 001191440300708461136T1XGW3
    ProduceID: 1e448e7f8af5c12bcad3967c3c98efa7_236b192cf1ce11f189f7525400f8a581
    ReservedCode1: UA6qSMlEBD5NkZwwUuwGV4fW6tbvDxrtuAB4WXC50y9n0XCwPw0+H72dy7EbRz0eRM6Wexvba2/bKV36IXYuq6qN6xmSK2uglOr1WgtRltSj8IoS+1eEahF8Tnn3Y89KpxivHUhQYHRxZeSoFhZ+pxZ9i1iO64fcckOxabSC+98PkyW4B7FJ+NB13/U=
    ContentPropagator: 001191440300708461136T1XGW3
    PropagateID: 1e448e7f8af5c12bcad3967c3c98efa7_236b192cf1ce11f189f7525400f8a581
    ReservedCode2: UA6qSMlEBD5NkZwwUuwGV4fW6tbvDxrtuAB4WXC50y9n0XCwPw0+H72dy7EbRz0eRM6Wexvba2/bKV36IXYuq6qN6xmSK2uglOr1WgtRltSj8IoS+1eEahF8Tnn3Y89KpxivHUhQYHRxZeSoFhZ+pxZ9i1iO64fcckOxabSC+98PkyW4B7FJ+NB13/U=
---

# MARVIS-23 · 暂停冻结与切场零残留专项回归

- **Agent**: Marvis
- **Model**: Marvis
- **基准**: HEAD `01471a85`（`docs(ios): Day-2 overnight audit & quality-weighted reassignment`）
- **审计方式**: 只读静态复核（全量 `RuntimeInitializeOnLoadMethod` 清单 + 逐控制器 `LateUpdate` / 清理钩子核对）。**未启动 Unity、未构建**
- **日期**: 2026-12-07

---

## 1. 结论速览

| # | 判据 | 结论 | 级别 |
|---|---|---|---|
| P1 | 全部含 `[RuntimeInitializeOnLoadMethod]` 的控制器统一读 `IsGameplayPaused` | 20 份中 **17 份读**、**3 份不读** | — |
| P2 | `HeroVenueLightingMatcher` 暂停时冻结 | **✗ 暂停时每帧写 MPB + 每 30 帧全场景重扫** | **P0** |
| P3 | `FlagshipLightingCalibrationApplicator` 暂停时冻结 | △ 事件驱动 + 仅前 3 帧补刷，实际无持续漂移；缺门控为结构不一致 | P2 |
| P4 | 切场时各控制器清理钩子覆盖 | 15/17 有 `OnDisable`/`OnDestroy` 类清理；2 份无 | P1 |
| P5 | 0 泄漏粒子 / 0.000mm 残余 | **不可证**（无 Play Mode / 无真机采集通道） | 阻塞 |

---

## 2. P1 · 门控覆盖清单（20 份全量）

含 `[RuntimeInitializeOnLoadMethod]` 的文件共 20 份，`IsGameplayPaused` 命中数：

| 文件 | 命中 | 判定 |
|---|---|---|
| `ArenaBillboardAndBeamShowController.cs` | 1 | ✓ |
| `BallStreakTrailGymHook.cs` | 2 | ✓ |
| `ChristmasWestieAndTreeController.cs` | 1 | ✓ |
| `CourtPropsDetailEnhancer.cs` | 1 | ✓ |
| `CourtShotRippleFxController.cs` | 1 | ✓ |
| `FlagshipFloorGlossPreset.cs` | 1 | ✓ |
| `HeroMomentScreenFxController.cs` | 1 | ✓ |
| `HoopNetSwishDynamicsController.cs` | 1 | ✓ |
| `LunarCraterWonderController.cs` | 1 | ✓ |
| `PlayerHotHandAuraController.cs` | 1 | ✓ |
| `RainforestLifeAndMistController.cs` | 1 | ✓ |
| `ShotArcAssistDotsController.cs` | 1 | ✓ |
| `ShotConfettiCannonController.cs` | 1 | ✓ |
| `Theater90sVolumetricRig.cs` | 1 | ✓ |
| `TianshanPuddleAndAlpenglowFx.cs` | 1 | ✓ |
| `Marvis10PlayerProbe.cs`（Test Runtime） | 5 | ✓（测试探针，非产品） |
| **`FlagshipLightingCalibrationApplicator.cs`** | **0** | △ P2 |
| **`HeroVenueLightingMatcher.cs`** | **0** | **✗ P0** |
| `IosMotionInput.cs`（Platform） | 0 | ○ 输入层，无视觉残留 |
| `IosReplayExportSink.cs`（Platform） | 0 | ○ 导出层，无视觉残留 |

`IsGameplayPaused` 唯一真源位于 `TrainingGymRackRushDriver.cs:50-51`：

```
public bool IsGameplayPaused => SelectedMode == GameModeKind.LastShot ? lastShotPaused : …
public bool CanAcceptMotionInput => !IsInMenu && !IsResultVisible && !IsGameplayPaused
```

### 2.1 P0 缺陷：`HeroVenueLightingMatcher.LateUpdate()` 未冻结

```
HeroVenueLightingMatcher.cs:223-255
223: private void LateUpdate()
225:     ResolveManager();
226:     if (rescanCooldown <= 0) { RescanHeroRenderers(); rescanCooldown = 30; }   // ← 每 30 帧全场景重扫
231:     else rescanCooldown--;
244:     VenuePresetKind active = manager.ActiveVenue;
245:     if (active != lastApplied || forceReapply) { forceReapply = false; ApplyShadeFor(active, quiet: false); }
250:     else if (FlagshipLightingCalibrationProfile.IsFlagship(active) && heroRenderers.Count > 0)
252:         // Re-assert MPB — other systems may clear property blocks.
253:         ApplyShadeFor(active, quiet: true);       // ← 每帧无条件重写 7 馆 hero 材质属性块
```

缺陷三重：

1. **无 `IsGameplayPaused` 门控** —— 暂停面板弹出、结算卡展示期间，仍每帧对全部 hero 渲染器写 `MaterialPropertyBlock`（`ApplyShadeFor` 内含 Rim/Wrap/Fill 三通道 + `ApplyBaselineToMaterial` 回退路径）。违反 A1 拍板确立的「暂停即冻结」统一口径，也与 15 份已门控控制器的行为不一致。
2. **`RescanHeroRenderers()` 每 30 帧全场景重扫** —— 移动端在暂停态仍周期性执行 `FindObjectsByType` 级遍历，与本文件 532 行的体量叠加，是 MARVIS-24 帧预算的潜在扣分项。
3. **`Re-assert` 注释暴露绕过式设计** —— 用「每帧重写」对抗「其他系统清 MPB」，属补偿式补丁；暂停冻结应在源头门控，而非靠重写压盖。

**修法**：`:225` 后插 `if (liveDriver != null && liveDriver.IsGameplayPaused) return;`，并把 `RescanHeroRenderers()` 移到 `RequestReapply()`/切场路径（仅在 venue 变化时重扫），去掉 30 帧周期扫描。

### 2.2 P2：`FlagshipLightingCalibrationApplicator.LateUpdate()` 缺门控但不漂移

```
FlagshipLightingCalibrationApplicator.cs:39+（211 行）
LateUpdate: ResolveManager() → manager==null ? return
          → changed = (active != lastApplied) || forceReapply
          → changed ? ApplyNow(active, quiet:false) : (framesSinceApply<3 ? ApplyNow(quiet:true) + framesSinceApply++)
```

仅在切场或 `forceReapply` 时应用，另有首次 3 帧补刷，之后进入零开销空转。**暂停时不产生持续视觉漂移**，属「结构一致性」问题而非行为缺陷，定 P2。仍建议与 P0 同批补门控，避免后续维护者按同款写法扩散。

---

## 3. P4 · 切场清理钩子覆盖

17 个产品控制器中 `OnDisable` / `OnDestroy` / `ClearAll` / `ResetForVenue` / `Detach` 类清理命中：

| 命中数 | 文件 |
|---|---|
| 2 | `ArenaBillboardAndBeamShowController`、`BallStreakTrailGymHook`、`ChristmasWestieAndTreeController`、`CourtPropsDetailEnhancer`、`CourtShotRippleFxController`、`FlagshipFloorGlossPreset`、`HeroMomentScreenFxController`、`HoopNetSwishDynamicsController`、`LunarCraterWonderController`、`PlayerHotHandAuraController`、`ShotConfettiCannonController`、`Theater90sVolumetricRig`、`TianshanPuddleAndAlpenglowFx` |
| 1 | `RainforestLifeAndMistController`、`ShotArcAssistDotsController` |
| **0** | **`FlagshipLightingCalibrationApplicator`、`HeroVenueLightingMatcher`** |

两份 0 清理的文件恰与 P1 未门控名单完全重合 —— 同一对 GRK-17 交付物（`HeroVenueLightingMatcher` 532 行 + `FlagshipLightingCalibrationApplicator` 211 行）在「暂停冻结」与「切场清理」两条判据上同时缺位。这构成对 MARVIS-23 的一条合并结论：**GRK-17 hero 灯光匹配链路是当前暂停/切场一致性最薄弱的环节**。

`VenuePresetManager.ApplyVenue(VenuePresetKind)`（`:97-100`）为切场唯一入口，`ActiveVenue` 变更后由各控制器自行轮询比对（本工程无 `event` 广播机制，`grep "event "` 在 `VenuePresetManager` 无命中）→ 决策延迟最多 1 帧，且**忘记比对即静默失效**，这是「零残留」在架构层不可保证的根因。

---

## 4. P5 · 未覆盖与阻塞

1. **0.000mm 残余 / 0 泄漏粒子**：需 Play Mode 或多机位截图/录屏逐帧比对，本通道 Unity 三次启动均未进 Play Mode（见 MARVIS-04 记录）、真机无截图录屏能力。**未采集，未以源码推理替代画面判定**。
2. **暂停期间的音画一致性**：与 MARVIS-22 C4（无 Duck、`HandleSnapshot` 暂停期仍可能发 OneShot）交叉，已在 MARVIS-22 报告记录。
3. **`IndoorArenaAtmosphere`（A1 已修）本轮未重跑验证**：其 `Update()` 已接 `IsGameplayPaused`，静态复核通过，动态验证待采集通道。

---

## 5. 建议优先级

| 项 | 动作 | 归属 |
|---|---|---|
| P0 | `HeroVenueLightingMatcher.LateUpdate:225` 加暂停门控 | Codex |
| P0 | 移除 30 帧 `RescanHeroRenderers` 周期重扫，改为切场/`RequestReapply` 触发 | Codex |
| P1 | 两份 GRK-17 控制器补 `OnDisable`/`OnDestroy` 清理 | Codex |
| P2 | `FlagshipLightingCalibrationApplicator` 补门控（一致性） | Codex |
| P1 | `VenuePresetManager` 引入切场 `event`/回调，替代 20 处轮询式比对 | Codex（架构建议） |

**本项未修改任何产品代码、未提交 commit。**
*（内容由AI生成，仅供参考）*
