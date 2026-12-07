# MARVIS-24 · 7 大主打球馆移动端 60fps DrawCall / 内存预算回归

- **执行**：Marvis（只读审计）
- **基线**：`g5-full-migration` @ `becf6a92`
- **结论**：**NEEDS FIX**（P1 × 3）；现有基准只测「静态 prefab 灯光」，未覆盖 GRK-05..19 新增特效的运行时开销，且全工程无移动端画质分级

## 1. 基准覆盖度缺口（P1）

`VenueMobileBudgetBenchmark` 的采集口径为编辑器内加载 prefab、读 `Renderer` 与灯光统计，不含：

- GRK-05..19 新增的**运行期生成**特效（光斑粒子、体积光、屏幕 FX、涟漪印痕、confetti 等）；
- `HeroVenueLightingMatcher` 每帧 MPB 重写（见 §3）；
- 世界空间 Canvas / HUD 的 drawcall。

因此「移动端 60fps DrawCall/内存预算」在现有基准下**无法判定新增特效是否超标**。本同轮「新增特效基线」表（indoor 1235 calls / 390 ms、theater90s 1035 / 431 ms，4.5 s 慢于整机 → 下界）只能读作「静态场景已贴边」，不能读作「新增特效安全」。

## 2. 新增特效没有任何移动端降级开关（P1）

- `UnityProject/Assets/AiBA/Presentation/` 下 67 份脚本、17 份 `[RuntimeInitializeOnLoadMethod]` 全部无条件自动挂载。
- `grep -rn "isMobile\|MobileTier\|lowQuality\|QualitySettings" Presentation` → **0 命中**：没有设备分级、没有 `Application.targetFrameRate`/质量档联动、没有 iPad/iPhone 差异开关。
- `maxParticles` 共 27 处硬编码上限，单场景并发叠加（同馆多控制器）无总量上限，例如：
  - `Theater90sVolumetricRig.cs:271` 220
  - `LunarCraterWonderController.cs:386` 220 / `:421` 256
  - `RainforestLifeAndMistController.cs:451` 140 / `:586` 80
  - `VenuePresetManager.cs:3416` 240 / `:3716` 650
  - `IndoorArenaAtmosphere.cs:794` 32 / `:1121` 130
  - `BallStreakTrailController.cs:322` `FireN * 4`
- `PercentBattleSuperMilestones` 类多发射器同时触发时，峰值粒子数无预算裁决逻辑 → 属不可控尖峰。

## 3. 唯一已知的确定性扣分项（P1，来自同轮 MARVIS-23）

`Presentation/HeroVenueLightingMatcher.LateUpdate():223-255`：`else if (IsFlagship && heroRenderers.Count>0)` 分支**每帧** `ApplyShadeFor(quiet:true)` 重写全部 hero 渲染器 MPB，且 `:226-231` 每 30 帧 `RescanHeroRenderers()` 全场景重扫。该循环在暂停面板/结算卡展示期间照跑（不读 `IsGameplayPaused`），是 7 馆共用的常驻 CPU 成本，也是移动端帧预算的固定扣分。

## 4. 内存侧

- `Assets/AiBA/Resources` 合计 **1841.1 MiB**（详见 MARVIS-25），7 馆 prefab + Mesh 全在 `Resources/`，`resources.assets` 打包后 **901 MiB** + `resources.assets.resS` **272 MiB**（`Builds/NightSprint-iOS/Data`）。
- 该体积决定启动时 `Resources` 索引与首场景加载的常驻峰值；无按馆分包、无 Addressables/AssetBundle → **无法在 iPhone 上保证可接受的内存上限**，也无法分区下载。

## 5. 判定汇总

| 项 | 判定 | 依据 |
| --- | --- | --- |
| 静态灯光 DrawCall 基线 | 已采集（indoor 1235 / theater90s 1035） | 同轮基准表 |
| 新增特效运行时开销量化 | **未采集** | 基准不含运行期生成物；无 Play Mode |
| 移动端画质分级 | **缺失** | `Presentation/` 零命中 |
| 单帧 MPB 重写热点 | **存在** | `HeroVenueLightingMatcher:223-255` |
| 内存上限 | **不可保证** | 1841 MiB `Resources` 全量打包 |

**超额场馆标注**：`indoor`（1235 calls）、`theater90s`（1035 calls）在静态口径下已超移动端 60fps 的常规 200–300 calls 舒适区，叠加新增特效后**风险最高**，应优先做特效开关实测。

## 6. 复现命令

```bash
cd /Users/tigeryao/CodeBuddy/强化学习版TigerBro/projects/fable5测试/篮球游戏/ios-version
grep -rn "isMobile\|QualitySettings\|targetFrameRate" UnityProject/Assets/AiBA/Presentation | wc -l   # 0
grep -rn "maxParticles" UnityProject/Assets/AiBA/Presentation | wc -l                              # 27
sed -n '223,255p' UnityProject/Assets/AiBA/Presentation/HeroVenueLightingMatcher.cs
du -sh UnityProject/Assets/AiBA/Resources                                           # 1.8G
du -sh UnityProject/Builds/NightSprint-iOS/Data/resources.assets*
```
