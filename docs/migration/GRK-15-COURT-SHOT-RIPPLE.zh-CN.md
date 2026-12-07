# GRK-15 · 地板得分热区印记与命中波纹扩散

**状态**：本地已实现 + 批处理验证 PASS（2026-12-07 02:36 Asia/Shanghai）  
**分支**：`g5-full-migration`  
**冻结 Web**：`71d3509` / v2.49.16  
**Agent**：Grok · Model：unreported

## 交付文件

| 文件 | 说明 |
|------|------|
| `UnityProject/Assets/AiBA/Presentation/CourtShotRippleFxController.cs` | 独占地板波纹/星形冲击/热区印记控制器（RuntimeInitialize 自动挂载） |
| `UnityProject/Assets/AiBA/Content/Editor/Grk15CourtRippleVerify.cs` | 720×1280 静音批处理验证 |
| `docs/migration/GRK-15-COURT-SHOT-RIPPLE.zh-CN.md` | 本交接 |

未改脏共享文件：`RackRushSession` / `TrainingGymRackRushDriver` / HUD / 菜单 / 材质 / QD / TT / TASKS / bulletin / ledger / `VenuePresetManager` / **GRK-06** `ArenaBillboardAndBeamShowController` / GRK-14 `HeroMomentScreenFxController`。

## Web 对照与触发条件

任务点名 `src/rendering/effects.js`。该文件里的 `cosmicGroundFX` 是宇宙球落地坑/压力波（`pressure-wave.png` / `pressure-print.png`）。  
**每球命中地板涟漪 + 连中热度**的真源其实在：

- `src/presentation/motion-show.js` — `S.ripples`（`PULSE≈0.85s`）、`mode:"deep5"|"super10"`、连中 `S.heatT`；画布以篮筐正下方为圆心描金/队色/电青环。

Unity 侧按任务书落地（与 Web 圆心略有差别，见残差）：

| 种类 | 触发 | 视觉 |
|------|------|------|
| **Swish** | `ShotResolved` made 且 `points` 非 5/≥10 | 射手脚下金 + 翠绿双环扩散 |
| **Deep5（彩球）** | `points == 5` | 电青星形冲击圈 + 环 |
| **Super10（中场）** | `points >= 10` | 金色星形冲击（双层）+ 环 |
| **热区印记** | 每次命中累加，失手目标归零并缓衰 | `GRK15_HotZoneImprint` 淡发光斑（Y=0.017，避开 GRK-06 的 0.024） |

## PIT

- **PIT-01**：程序化贴图 alpha 用 `Color32` byte。
- **PIT-02**：暂停读 `IsGameplayPaused \|\| IsInMenu`；不写 `Time.timeScale`。
- **PIT-03**：射手坐标读 `Session.CurrentShooterOrigin`。
- **PIT-04**：不碰 GRK-06 灯光秀/LED/地板 streak 热区脉冲；本控制器只补 **make 波纹 / 星环 / 残留印记**（全主打球馆可挂，不限 indoor/theater）。
- **PIT-07**：拍图不加 `-nographics`；纯编译可加。
- **PIT-09**：仅 `Application.isBatchMode` 静音。

## 运行时钩子

```text
[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]
  → Find TrainingGymRackRushDriver → AddComponent<CourtShotRippleFxController>
Session.NoticePublished / SnapshotPublished 订阅
世界空间子树 GRK15_CourtShotRippleFx：
  MakeRipple×4（环形 Mesh + Additive）
  StarShock×2（星形贴图 Quad）
  HotZoneImprint×1（软斑，与 GRK06_FloorHotZone 分立）
```

公开 API：`TriggerMake` / `TriggerMiss` / `ResetFx` / `SetPaused` / `ForceActivateForVerify` / `StepTime` / `ClassifyMake`。

## 证据

- 编译：`artifacts/grk-15/unity-grk15-compile.log`（含 `-nographics` 的早期跑通；拍图勿用）
- 验证：`AiBA.Content.Editor.Grk15CourtRippleVerify.RunGrk15` · **无** `-nographics` · `artifacts/grk-15/unity-grk15.log` · **PASS**
- 自检：smoke 8/8 · shots 6/6 · wire 3/3（见 `verify-log.txt`）
- 实拍（720×1280，未入库）：
  - `artifacts/grk-15/01-idle-floor.png`
  - `artifacts/grk-15/02-swish-ripple.png`
  - `artifacts/grk-15/03-midcourt-star-ring.png`
  - `artifacts/grk-15/04-color-deep5-star.png`
  - `artifacts/grk-15/05-lingering-hotzone-imprint.png`
  - `artifacts/grk-15/06-imprint-closeup.png`
- Web 对照复制：`web-ref-pressure-wave.png` / `web-ref-pressure-print.png`（effects 宇宙球资产）；**未**新抓浏览器 motion-show 命中涟漪动态帧

## 诚实残差

1. Web 命中涟漪画在篮筐正下方；任务要求「射手脚下」——本交付按任务锚在 `CurrentShooterOrigin`，不是筐心。
2. 星形冲击是程序化五角星贴图 + Additive Quad，不是 Web canvas 的多重 `arc` 字浪/`+10` 投影字。
3. 热区印记与 GRK-06 indoor/theater 连中地板脉冲并存：本印记跨馆、偏残留；GRK-06 仍管灯光秀联动脉冲。
4. effects.js 的 cosmic 地面坑/裂纹未做（属宇宙球专项，非本次 make 波纹范围）。
5. 批处理未跑完整「蓄力→进球」真机一回合；验证器用代理地板/筐/脚。
6. Additive 粒子着色下金/翠绿环在远距容易偏白；验证器已压低 alpha，仍偏街机发光而非 Web canvas 柔描边。
7. 若 QD/他人 Unity 占用工程，需等锁；不杀进程（本轮曾与 QD-22 抢锁，稳定空闲后重跑拍图）。

## 复跑

```bash
# 拍图（勿加 -nographics）
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.Grk15CourtRippleVerify.RunGrk15 \
  -logFile artifacts/grk-15/unity-grk15.log
```

## Git

- 只 stage 独占 cs + meta + 本交接；**不** `git add -A`；**不**提交 `artifacts/` PNG；**不** push。
- Trailers: `Agent: Grok` / `Model: unreported`
