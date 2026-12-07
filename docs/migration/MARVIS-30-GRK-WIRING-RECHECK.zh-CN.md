---
AIGC:
    Label: "1"
    ContentProducer: 001191440300708461136T1XGW3
    ProduceID: 1e448e7f8af5c12bcad3967c3c98efa7_8232a979f1e211f1837252540072b1e8
    ReservedCode1: g88sHFmTIIPD7+tQWvHPOR+h91/NMxGSOWQ5F3o+fz7miPHs+NCU4JyZn89i1T2bDAyddZy0rnwheaP6pKVEZlYtlMfYpDzdQkZatEaIfoCXSH1FgtNTRJ08ut5ZT0Tizs0y2dvO8dq1AWWSZvma9Dp7e2k3v0Ok8YQuZC2ik8CNcRiu0bkoWz0Fi80=
    ContentPropagator: 001191440300708461136T1XGW3
    PropagateID: 1e448e7f8af5c12bcad3967c3c98efa7_8232a979f1e211f1837252540072b1e8
    ReservedCode2: g88sHFmTIIPD7+tQWvHPOR+h91/NMxGSOWQ5F3o+fz7miPHs+NCU4JyZn89i1T2bDAyddZy0rnwheaP6pKVEZlYtlMfYpDzdQkZatEaIfoCXSH1FgtNTRJ08ut5ZT0Tizs0y2dvO8dq1AWWSZvma9Dp7e2k3v0Ok8YQuZC2ik8CNcRiu0bkoWz0Fi80=
---

# GRK-22 / 23 / 24 / 30 / 31 实战接线静态复核

- 复核人：Marvis（独立质检，第三梯队）
- 日期：2026-12-07
- 基线：HEAD `672a7bab`（复核时点；本人归档提交 `a8ad8468` 在其之上）
- 授权依据：`docs/migration/TEAM-BULLETIN-BOARD.zh-CN.md` :90「Marvis … 复核 Grok `GRK-22/23/24/30/31` 实战触发与 7 馆 60fps 预算」
- 检索口径：本人在 `MARVIS-29-RECHECK-VENUE-WIRING.zh-CN.md` 确立的三路径法——① 场景/prefab 序列化引用；② 生产代码 `AddComponent` / `Instantiate`；③ `RuntimeInitializeOnLoadMethod` 启动注册。**三路径全空方可判「运行期无实例」**。

## 一、总体结论

**五项接线全部成立，未发现 MARVIS-29 那类假阳性。但全部仍属「静态接线成立」，画面与实战触发为未采集口径。**

| 任务 | 生产入口 | 接线结论 | 未采集项 |
| --- | --- | --- | --- |
| GRK-22 切场隐藏 + 暂停冻结 | `GrkVenueFxLifecycle` 静态工具类，被 5 个生产控制器调用 | **成立**（路径②） | 真实切场零泄漏粒子实测 |
| GRK-23 场边观众/替补席 | `CourtsideCrowdBenchEnhancer.AutoMount:134` | **成立**（路径③） | 实战反应画面 |
| GRK-24 天际雾融合 | `FlagshipHorizonFogEnhancer.Bootstrap:229` | **成立**（路径③） | 7 馆雾色实拍对照 |
| GRK-30 粗糙占位清理 | `Grk30ProceduralSilhouette` 被 7 处生产调用 | **成立**（路径②） | 剪影轮廓对标 Web 实拍 |
| GRK-31 局内弹字/倒数/FINAL RUN | `WebParityMatchPopsController.AutoMount:111` | **成立**（路径③） | 整局连续录屏 |

## 二、逐项证据

### GRK-22 — `GrkVenueFxLifecycle`

静态工具类，由生产控制器调用，非空壳：

| 调用点 | 用途 |
| --- | --- |
| `ArenaBillboardAndBeamShowController.cs:150 / 280` | `HideRoot(showRoot)` 切场隐藏 |
| `ArenaBillboardAndBeamShowController.cs:284` | `ResidualParticleCount` 残留粒子计数 |
| `Theater90sVolumetricRig.cs:143 / 112` | 隐藏 + 残留计数 |
| `FlagshipLightingCalibrationApplicator.cs:46` | `IsGameplayFrozenInScene()` 判定暂停（标注 GRK-22 / PIT-02） |
| `RainforestLifeAndMistController.cs:160 / 227` | 残留计数 + 隐藏 |

暂停口径正确读 `GrkVenueFxLifecycle.IsGameplayFrozenInScene()`，符合 `PIT-02`（禁用 `Time.timeScale == 0` 判暂停）。

### GRK-23 — `CourtsideCrowdBenchEnhancer`（775 行新增）

`Awake:150` → `ResolveRefs / TrySubscribe / RefreshVenueBinding`；`LateUpdate:174` → `RefreshVenueBinding`。

**场馆门控正确**：`IsTargetVenue:271` 仅 `Indoor` 与 `Theater90s` 两馆构建，`EnsureBuilt:274` 按 `theater` 分支区分。其余 5 馆不建几何，不占预算。

**防重复挂载正确**：`AutoMount:139` 先 `FindFirstObjectByType != null` 即返回，不违反 `PIT-04`。

### GRK-24 — `FlagshipHorizonFogEnhancer`（712 行新增）

`LateUpdate:249` → `ResolveManager()`，`manager == null` 直接 return；`active != lastApplied || forceReapply` 才重算雾参数，未命中不重写。

7 馆雾档常量齐备（`indoor` / `theater90s` / `lunarCrater` / `flowerCourt` / `walkingCastle` / `rainforest` / `christmasEve`），`OnDisable:244` 走 `LeaveVenue(restoreFog: true)` 还原，无残留雾。

### GRK-30 — `Grk30ProceduralSilhouette`

被 7 处生产代码调用替换粗糙占位：`RainforestLifeAndMistController:445/541`（软圆盘、蝶身）、`LunarCraterWonderController:484/485`（椭圆体、锥耳）、`ProgressiveVenuesEvolutionController:535`（八面体）、`CourtPropsDetailEnhancer:675`（圆角盒）、`ChristmasWestieAndTreeController:596/597`（圆角盒、蝴蝶结）。

即圣诞树圆柱/方块占位（公告板 F5 历史缺陷）已由程序化剪影替换，调用链在生产路径。

### GRK-31 — `WebParityMatchPopsController`（1006 行新增）

`LateUpdate:148`：`verifyForced` 直接 return（验图强推模式与实战互斥，隔离正确）→ `SyncPauseFromDriver()` → `lastPaused` 为真则 return → `StepTime` → `SyncOverlayQuad`。

每帧开销初查：`ResolveRefs:865` 有 `if (liveDriver == null)` 短路，`TrySubscribe:873` 用 `subscribedSession == liveDriver.Session && noticeSubscribed && snapshotSubscribed` 短路，稳定态下不产生每帧 `FindFirstObjectByType` 与重复订阅。**未发现每帧空转开销。**

## 三、60fps 预算静态面

- 新增三个自动挂载控制器均为 `DontDestroyOnLoad` 单例，有防重复判定；单场景工程（唯一构建场景 `TrainingGym.unity`）下无双份风险。
- `CourtsideCrowdBenchEnhancer` 有场馆门控，只在 2 馆构建几何。
- `FlagshipHorizonFogEnhancer` 有变更检测，未切馆不重算。
- 已知未修项不重复计入：`N23-1`（`HeroVenueLightingMatcher` 暂停期每帧 MPB 重写 + 30 帧重扫，P0）。
- **帧耗与内存实测为零采集**：本通道无真机、`xcodebuild` 不可用，无法产出 7 馆帧耗/内存数据。此项按未采集口径上报，不得以静态分析替代。

## 四、需注意的前提变更

复核期间 AGY 推送 `c096ecd5 feat(ios): close QD-19-b width (550x519 vs Web 552x538), add perf-settings, sharp Web sub-menus & 7-tier metricScore`。公告板 :16 记录的 `QD-19-b` 横向多 105px（新 Unity 657 vs Web 552）已被收窄至 550×519。

- 我此前派单所述「横向仍多 105px」**已过期**，不再作为复拍定位依据。
- 复拍仍需按公告板 :16 要求补齐同对手、同比分、同逻辑视口/DPR/安全区条件后才可签收。

## 五、签收判定

| 栏位 | 判定 | 依据 |
| --- | --- | --- |
| 工程接线 | **PASS（静态）** | 三路径检索均有生产入口 |
| 实战触发 | **未采集** | 需真机事件驱动实录 |
| 画面 1:1 | **未采集** | 需真机截图/录屏对照 Web |

不签署体验判定。仅工程接线一栏可签。
*（内容由AI生成，仅供参考）*
