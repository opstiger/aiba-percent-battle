# GRK-14 · 英雄时刻屏幕特效（金色暗角 / 速度线 / 入网冲击波）

**状态**：本地已实现 + 批处理验证 PASS（2026-12-07 02:17 Asia/Shanghai）  
**分支**：`g5-full-migration`  
**冻结 Web**：`71d3509` / v2.49.16  
**Agent**：Grok · Model：unreported

## 交付文件

| 文件 | 说明 |
|------|------|
| `UnityProject/Assets/AiBA/Presentation/HeroMomentScreenFxController.cs` | 独占屏幕特效控制器（RuntimeInitialize 自动挂载） |
| `UnityProject/Assets/AiBA/Content/Editor/Grk14HeroMomentFxVerify.cs` | 720×1280 静音批处理验证 |
| `docs/migration/GRK-14-HERO-MOMENT-FX.zh-CN.md` | 本交接 |

未改脏共享文件：`RackRushSession` / `TrainingGymRackRushDriver` / HUD / 菜单 / 材质 / QD / TT / TASKS / bulletin / ledger / `VenuePresetManager` / GRK-04/13 / `ShotStreakVfx` / `VictoryCinematicController`。

## Web 对照与触发条件

源码：

- `src/hero-moments.js` — `shouldHero`：投篮机闯关 FINAL RUSH 哨响后跟预计命中球；百分竞速 `score+val>=100` 冲线球。
- `src/presentation/cinematics.js` — `startHero`/`updHero`：letterbox（`lbT`/`lbB`）、`heroFocus` DOF、`heroBallRate` 分段减速（**不是**全局 `timeScale`）。

Unity 触发（`NoticePublished`，不改 Session）：

| 种类 | 出手（`BallReleased`） | 入网（`ShotResolved` made） |
|------|------------------------|------------------------------|
| **BuzzerBeater** | `remainingTicks <= 60`（非 Speed/Battle） | 同上，或 `HotHand.LastHeroMoment == BuzzerBeater` |
| **Midcourt10** | 射手距筐 ≥ 11.5m（半场/logo 近似） | `points >= 10` 或 `HalfcourtSuper10` |
| **WinningShot** | Speed100/Battle 且 `score ∈ [90,100)` | 破百窗口（`before < 100 && before+pts >= 100` 等） |

出手 → `TriggerRelease`（金色暗角脉冲 + 边缘速度线 + 细 letterbox）；命中 → `TriggerHoopEntry`（空心环冲击波，中心透明不挡筐/网）。

## PIT

- **PIT-02**：绝不写 `Time.timeScale`；暂停读 `IsGameplayPaused \|\| IsInMenu`；慢镜仅用屏幕脉冲/FOV kick 视觉近似。
- **PIT-04**：`VictoryCinematicController`（NIGHT-07 胜利环绕/彩带）不动；本控制器只补英雄球飞行/入网屏幕层。`HotHandAndHeroMoments` 仍只做分类，不重写。
- **PIT-07**：拍图不加 `-nographics`；纯编译可用。
- **PIT-09**：仅 `Application.isBatchMode` 静音。

## 运行时钩子

```text
[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]
  → Find TrainingGymRackRushDriver → AddComponent<HeroMomentScreenFxController>
Session.NoticePublished / SnapshotPublished 订阅
Camera 子节点：GoldVignette + Letterbox + SpeedLines
世界空间：HoopEntryShockwave @ TrainingGymConfig.HoopCenter（空心环贴图）
```

公开 API：`TriggerRelease` / `TriggerHoopEntry` / `ResetFx` / `SetPaused` / `ForceActivateForVerify` / `StepTime` / `ClassifyHero`。

## 证据

- 编译：`artifacts/grk-14/unity-grk14-compile.log`（`CompileScripts` 成功；首次误加 `-nographics` 拍图 segfault，符合 PIT-07）
- 验证：`AiBA.Content.Editor.Grk14HeroMomentFxVerify.RunGrk14` · **无** `-nographics` · `artifacts/grk-14/unity-grk14.log` · **PASS**
- 自检：smoke 9/9 · shots 6/6 · wire 3/3（见 `verify-log.txt`）
- 实拍（720×1280，未入库）：
  - `artifacts/grk-14/01-idle.png`
  - `artifacts/grk-14/02-vignette-speed-lines.png`
  - `artifacts/grk-14/03-midcourt10-release.png`
  - `artifacts/grk-14/04-hoop-entry-shockwave.png`
  - `artifacts/grk-14/05-shockwave-rim-visible.png`
  - `artifacts/grk-14/06-winning-shot-release.png`
- Web 对照复制：`web-ref-hero-court.jpg`（`assets/readme/hero-court.jpg`）；**未**新抓浏览器英雄时刻动态帧

## 诚实残差

1. Web 真源是 **letterbox + 机位切镜 + heroBallRate 球时减速**；本交付是 **金色暗角全屏叠层 + 边缘速度线 + 空心冲击波** 的视觉近似，**不是** URP 真径向模糊 / DOF 后处理。
2. 冲击波是相机朝向空心环 Quad + Additive，不是体积雾或物理冲击；提交前曾加宽透明内圈，避免挡筐。
3. 驱动侧 `HotHand.RecordShot` 当前未传 `isBuzzerBeater`，压哨主要靠 `remainingTicks<=60` 启发式（与 GRK-06 广告牌一致）。
4. 未做 Web 那种 release/flight/rim 多机位英雄运镜（属 cinematics 相机轨，留给后续或 AGY）。
5. 批处理未跑完整「蓄力→进球」真机一回合；验证器用代理筐/网。
6. 若 QD/他人 Unity 占用工程，重跑拍图需等待锁释放（不杀进程）。

## 复跑

```bash
# 拍图（勿加 -nographics）
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.Grk14HeroMomentFxVerify.RunGrk14 \
  -logFile artifacts/grk-14/unity-grk14.log
```

## Git

- 只 stage 独占 cs + meta + 本交接；**不** `git add -A`；**不**提交 `artifacts/` PNG；**不** push。
- Trailers: `Agent: Grok` / `Model: unreported`
