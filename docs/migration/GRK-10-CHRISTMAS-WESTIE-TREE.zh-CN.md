# GRK-10 · 圣诞球馆西高地小狗 / 彩灯树 / 暖屋壁炉雪景交接

> Agent: Grok · Asia/Shanghai · Wave 4 / P0 · 冻结 Web `71d3509` / v2.49.16  
> 馆：`christmasEve` only · 独占控制器 · 未改共享脏文件

## 交付物

| 项 | 路径 |
| --- | --- |
| 独占控制器 | `UnityProject/Assets/AiBA/Presentation/ChristmasWestieAndTreeController.cs` |
| 批处理验证器 | `UnityProject/Assets/AiBA/Content/Editor/Grk10ChristmasWestieVerify.cs` |
| 实拍 / 日志 | `artifacts/grk-10/`（PNG 未入库；含 `verify-log.txt` / `REPORT.md`） |
| 本交接 | `docs/migration/GRK-10-CHRISTMAS-WESTIE-TREE.zh-CN.md` |

## 运行时钩子

- `[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]` 自动挂载 `ChristmasWestieAndTreeController`（DontDestroyOnLoad）。
- 仅当 `VenuePresetManager.ActiveVenue == ChristmasEve`（或 `ForceActivateForVerify`）时 `EnsureBuiltAndShow`。
- **未改** `VenuePresetManager` / `RackRushSession` / `TrainingGymRackRushDriver` / FilmicGrade / GRK-03 Progressive / HUD / 菜单 / mat_*。
- 订阅 `Session.NoticePublished`：命中抬西高地欢呼能量；失手压低树脉冲；`RunEnded` 重置 streak 脉冲。
- 暂停：`liveDriver.IsGameplayPaused || liveDriver.IsInMenu`（PIT-02）→ 冻结雪花 / 壁炉火星 / 烟囱烟。
- 粒子 `startColor` 使用 `Color32`（PIT-01）。

## PIT-04 缺口说明（相对 Web / GRK-03）

Web 对照：

- `src/rendering/christmas-westie.js` — 场边西高地跑动 / 闲逛 / 追球 / 穿道
- `src/rendering/christmas-court.js` — 巨型英雄杉树彩灯螺旋、礼盒、暖屋 `christmasWarmCabin`、飘雪、窗暖光

已有单一真源（本控制器只填缺口，不另起夜景循环）：

- **夜景 dusk→blue→night**：`ProgressiveVenuesEvolutionController`（GRK-03）— 本控制器只读 `ChristmasNight` 调制树/窗/雪强度
- **曝光校准**：GRK-05 FilmicGrade 预设 — 未重调
- GRK-03 已有 `ChristmasSnow` / `TreeFill` / `WindowWarm` 基线灯；本控制器另建英雄树霓虹球串、礼盒弹跳、西高地代理、暖屋代理与一层柔软飘雪（verify 独立可见）

## 行为摘要

1. **西高地白梗代理**：三条 Web 同款场边路线 emerge→run→idle/sniff/cheer→leave；连中 ≥3 或命中 Notice 触发 Cheer（抬头摆尾）；程序化胶囊狗 + 红围巾（Web `coy-westie.glb` 未接入）。
2. **巨型圣诞树霓虹波**：英雄位 `(-8.8, z=-15.7)`；~66 颗调色球串 + 星顶；`treePulse` 随 streak 0/1/3/5/8 分级点亮，叠 GRK-03 night + twinkle。
3. **礼盒弹跳**：树下 7 个红/绿/金礼盒带丝带，随 pulse 起伏。
4. **柔和飘雪**：World-space ParticleSystem（Color32）；rate 随 night/pulse 调制。
5. **暖屋壁炉**：`CabinXZ=(10.1,-19.2)` 木屋代理 + 窗暖光 + 壁炉点光/火星 + 烟囱烟（Web lodge GLB 代理）。

## 实拍清单（720×1280）

- `00-westie-run.png` / `01-westie-cheer.png`
- `02-tree-low-streak.png` / `03-tree-high-streak.png`
- `04-soft-snow.png`
- `05-fireplace-cabin.png`
- `06-gifts-bounce.png`
- Web / 既有 still 回填：`web-christmaseve.png`、`unity-prev-christmaseve-side.png`、`grk03-christmas-night.png`、`grk05-christmas-web.png`

## 残余缺口（诚实）

1. 西高地为**程序化代理**，非 Web `assets/christmas/coy-westie.glb` 毛发/骨骼网格；无追球 nudge / 穿投篮道阻断练习。
2. 英雄树为分层圆柱杉 + 霓虹球，非 Web 实例化针叶/积雪冠层 mesh。
3. 暖屋为盒状代理，非 `lodge-and-sleigh.glb`；无雪橇灯笼细模。
4. 礼盒弹跳为任务验收加强（Web 庭院礼盒偏静态）；球上礼盒贴皮 `dressBall` 未做。
5. 柔雪与 GRK-03 `ChristmasSnow` 可能叠层——强度已按 night 调制，未关 GRK-03 雪（避免改共享控制器）。
6. 批处理未跑完整「蓄力→进球」真机一回合；树脉冲 / 西高地欢呼在 verify 用 `SetStreak` / `PoseWestieCheer` 驱动。
7. **本回合未新抓 Web 动态帧**（仅复制既有 still）；若抓取被拦会在报告注明。

## 编译 / 验证

- 编译：`/tmp/aiba-grk10-compile2.log` · **EXIT 0**（Unity 6000.3.29f1，`-nographics`；首轮 CS0029 `Color32`→`MinMaxGradient` 已修）
- 验证：`AiBA.Content.Editor.Grk10ChristmasWestieVerify.RunGrk10` · **PASS**（`/tmp/aiba-grk10-verify.log`，**未**加 `-nographics`）
- 实拍 720×1280 七张 + Web/既有 still 回填 4 张 → `artifacts/grk-10/`（未入库）
- 曾短暂被他方 Core03 无 `-quit` 批处理锁工程；解锁后完成编译与拍图。**未改**他人 WIP 文件。


## Git

- 只 stage 本任务独占文件 + meta + 交接；**不** `git add -A`；**不**提交 `artifacts/` PNG；**不** push。
- Trailers: `Agent: Grok` / `Model: unreported`
