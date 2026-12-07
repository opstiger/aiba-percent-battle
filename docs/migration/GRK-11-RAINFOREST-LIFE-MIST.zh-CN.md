# GRK-11 · 热带雨林树冠丁达尔 / 瀑布水雾 / 彩蝶 / 萤火虫交接

> 时间：2026-12-07 Asia/Shanghai · Agent: Grok · Model: unreported  
> 冻结 Web：`71d3509` / v2.49.16 · 分支 `g5-full-migration` · **未 push**

## 目标

对照 Web `src/rendering/rainforest.js`（`world-life.js` 无雨林生命层），在 **仅 `rainforest`** 补齐：

1. 树冠斜射丁达尔光束（Tyndall god-rays）
2. 远景瀑布水汽
3. 绕花/边线蕨丛飞舞的热带彩蝶（≤2）
4. 夜幕萤火虫（**只填空**，不另起夜循环）

并保证 **AGY-S6** 广播/投篮/底角 → 篮筐视线无硬遮挡。

## 独占交付

| 文件 | 说明 |
| --- | --- |
| `UnityProject/Assets/AiBA/Presentation/RainforestLifeAndMistController.cs` | 运行时独占控制器 + `RuntimeInitializeOnLoad` 自动挂载 |
| `UnityProject/Assets/AiBA/Resources/AiBA/Shaders/RainforestCanopyGodRay.shader` | 暖金绿丁达尔圆柱 Fresnel 光束 |
| `UnityProject/Assets/AiBA/Content/Editor/Grk11RainforestLifeVerify.cs` | 720×1280 批处理自检 + 实拍 |
| `docs/migration/GRK-11-RAINFOREST-LIFE-MIST.zh-CN.md` | 本交接 |

未改脏共享文件（菜单 / HUD / indoor·theater mats / VenuePresetManager / TASKS / bulletin / ledger / ProgressiveVenuesEvolutionController 等）。

## 运行时钩子

- `RuntimeInitializeOnLoadMethod(AfterSceneLoad)` → `DontDestroyOnLoad` 宿主 `RainforestLifeAndMistController`
- 仅当 `VenuePresetManager.ActiveVenue == Rainforest`（或 verify `ForceActivateForVerify`）建树并显示
- 暂停：`liveDriver.IsGameplayPaused || liveDriver.IsInMenu`（PIT-02）
- 日夜 / 萤火虫量：读 `ProgressiveVenuesEvolutionController.Night/Firefly`（PIT-04），**不**自建第二套 `updateCycle`
- GRK-05 `AiBAFilmicGrade.ApplyVenuePreset("rainforest")` 由 verify 叠加，控制器不改 FilmicGrade 核心

## AGY-S6 视线保护

参考 `artifacts/agy-s6/agy-s6-audit.md`：

- 投篮机位 `(0, 2.35, 4.6)` / 转播 `(-9.5, 4.2, 4.5)` / 右底角 `(7.4, 2.2, -6.5)` → 物理篮圈 `(0, 3.05, -8.36)`
- 走廊盒：`x∈[-2.2,2.2] y∈[2.3,4.6] z∈[-8.2,4.0]`

做法：

1. 光束规格在建树时过 `IsBeamSightlineSafe`：采样段若落入走廊盒，或距三条机位→篮筐线段过近且 y 过低，则跳过该束。
2. 光束仅放 **远景盆地 / 左右边线高位 / 走廊上方（底端 y≥7.2）**；全部 **无 Collider**（不挡审计射线）。
3. 瀑布锚定 Web 坐标 `(-12.8, 7.45, -56.3)`，远在篮后。
4. 彩蝶家园推到 `|x|≈7.6/7.9`，飞行在球场 Z 带强制 `|x|≥5.4`。
5. 树冠边缘萤火虫盒中心 `(0,4.5,-22)`，不碰篮圈周边 GRK-03 火虫群。
6. Verify 额外拍 `04-agy-s6-broadcast-clear.png`（转播机位看向篮圈）。

## 与 GRK-03 / GRK-05 的关系

- **GRK-03** 已有 `ForestFireflies` / `HoopFireflies` + 夜循环 → 本任务只加 `GRK11_CanopyEdgeFireflies` 外围补密，emission 跟 `Firefly`。
- 日间光束强度随 `Night/Firefly` 淡出，避免与萤火虫夜打架。
- **GRK-05** 曝光校准 / FilmicGrade 不动。

## 实拍证据（`artifacts/grk-11/`，未入库）

| 文件 | 内容 |
| --- | --- |
| `00-day-god-rays.png` | 日间树冠丁达尔 |
| `01-waterfall-mist.png` | 远景瀑布水雾 |
| `02-butterflies.png` | 边线彩蝶特写 |
| `03-night-fireflies.png` | 夜幕萤火虫（GRK-03 进度 + 树冠边缘） |
| `04-agy-s6-broadcast-clear.png` | 转播机位视线抽检 |
| `web-rainforest.png` 等 | 复制既有 Web / GRK-03/05 / AGY-S6 still（本回合未新抓动态 Web） |

## 诚实残差

1. 光束是开缝 Fresnel 圆柱 + 弱聚光，**不是** Web 体积雾 raymarch / `lightShaft` shader 全量。
2. 瀑布是半透明 Quad + 锥形粒子汽雾，**不是** Web 自定义水流 shader。
3. 彩蝶是胶囊+双翼 Quad 代理，**不是** ShapeGeometry InstancedMesh。
4. 萤火虫主群仍属 GRK-03；本任务仅树冠边缘补密，无 Web 篮圈「墨水冲击波」交互。
5. 未做 Web 影幽灵 / 紫色 mischief mist（超 GRK-11 范围，且 AGY-S6 曾记其 veil 挡视线）。
6. 批处理未跑完整「蓄力→进球」真机一回合。
7. **本回合未新抓 Web 动态帧**（仅复制既有 still）。

## 编译 / 验证

- 编译：`/tmp/aiba-grk11-compile3.log` · Unity `6000.3.29f1` `-batchmode -quit -nographics` · **EXIT 0**（曾短暂被 QD-19 未入库 `AiBAPausePanelController` 缺 `using AiBA.Runtime` 打断；对方修好后重编通过。未改其文件。）
- 验证：`AiBA.Content.Editor.Grk11RainforestLifeVerify.RunGrk11` · **未**加 `-nographics`（PIT-07）· `/tmp/aiba-grk11-verify6.log` · **PASS** smoke 8/8 · 5 帧实拍
- 瀑布/蝴蝶特写为读清 FX 会短暂关掉 APlus 场馆网格（verify only）；日间丁达尔 / 夜萤火虫 / AGY-S6 转播帧带完整场馆。

## Git

- 只 stage 本任务独占文件 + meta + 交接；**不** `git add -A`；**不**提交 `artifacts/` PNG；**不** push。
- Trailers: `Agent: Grok` / `Model: unreported`
