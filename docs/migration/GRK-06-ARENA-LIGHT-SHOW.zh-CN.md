# GRK-06 · NBA / 复古馆灯光秀与 VIP 广告牌联动（交接）

> Agent: Grok · 时间：2026-12-07 Asia/Shanghai · 冻结 Web：`71d3509` / v2.49.16 · 分支：`g5-full-migration`

## 目标

对照 Web `src/rendering/arena.js` + `src/presentation/frenzy.js`，在 **仅** `indoor`（NBA）与 `theater90s`（复古）两馆加强：

1. 天花板光束扫射（ceiling beam sweep）
2. VIP 包厢霓虹闪烁
3. 观众席 LED 滚动字浪：`SWISH!` / `ON FIRE!` / `3PT KING`
4. 连中地板热区脉冲（streak ≥ 3 或压哨）

## 独占文件

| 文件 | 角色 |
|------|------|
| `UnityProject/Assets/AiBA/Presentation/ArenaBillboardAndBeamShowController.cs` | 运行时独占控制器 + `RuntimeInitializeOnLoad` 自动挂载 |
| `UnityProject/Assets/AiBA/Content/Editor/Grk06ArenaLightShowVerify.cs` | 720×1280 多帧动态截图验证 |
| `docs/migration/GRK-06-ARENA-LIGHT-SHOW.zh-CN.md` | 本交接 |

**未改**（PIT-04 / dirty 避让）：`ArenaShowFeedbackController.cs`、`IndoorArenaAtmosphere.cs`、`VenuePresetManager.cs`、HUD / Localization / mat_*.mat / MotionPack* / TASKS / bulletin。

NIGHT-01 的 `ArenaShowFeedbackController` 仍负责 MPB 广告牌自发光脉冲 + 射手脚下金色光环；本控制器是 **补缺口**（几何光束扫射 / 霓虹条 / LED 字浪 / 热区脉冲），不是第二套同功能重复挂载。

## 触发方式（事件 / API）

### 运行时（正式接线）

- `RuntimeInitializeOnLoadMethod(AfterSceneLoad)`：若场景里已有 `TrainingGymRackRushDriver` 且尚无本组件，则挂到 driver GO。
- 订阅 `RackRushSession.NoticePublished`：
  - `ShotResolved` + made → `TriggerThreePointMake(hotHand.CurrentStreak, CurrentShooterOrigin, buzzer?)`
  - miss → `TriggerMiss()`
- 场馆门控：仅当 `VenuePresetManager.ActiveVenue` 为 `Indoor` 或 `Theater90s`（无 manager 时，若 `IndoorArenaAtmosphere` 可见则放行）。其它 8 馆 `venueEligible=false`，秀体隐藏。
- 暂停：`IsGameplayPaused || IsInMenu`（PIT-02，不用 `timeScale`）。
- 射手坐标：`Session.CurrentShooterOrigin`（PIT-03）。
- 压哨启发式：`remainingTicks <= 60`，或 `HotHand.LastHeroMoment == BuzzerBeater`。

### 文案映射（对齐 Web 热手 / 横幅口径）

| 条件 | LED 滚动字 |
|------|------------|
| 普通命中 | `SWISH!` |
| streak ≥ 3 / ≥ 5 | `ON FIRE!` |
| 压哨绝杀 | `3PT KING` |

### 直接 API（验证器 / 调试）

```csharp
var show = host.AddComponent<ArenaBillboardAndBeamShowController>();
show.SetVenueEligible(true);
show.BindVenue(venueRoot, theater: false);
show.SetPaused(false);
show.TriggerThreePointMake(streak: 4, shooterWorldPos, buzzerBeater: false);
show.StepTime(dt); // 批处理泵帧
show.TriggerMiss();
show.ResetOnSwitch();
```

## 验证

```bash
# 纯编译可 -nographics
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -nographics \
  -projectPath "$(pwd)/UnityProject" \
  -logFile /tmp/aiba-grk06-compile.log

# 截图禁止 -nographics（PIT-07）；启动前 ps aux | grep Unity
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit \
  -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.Grk06ArenaLightShowVerify.RunGrk06 \
  -logFile /tmp/aiba-grk06-verify.log
```

证据目录（本地，`artifacts/` gitignore，默认不入库）：`artifacts/grk-06/`

- `indoor-00-idle.png` … `indoor-04-vip-neon.png`
- `theater90s-00-idle.png` … `theater90s-04-vip-neon.png`
- `indoor-web-still.png` / `theater90s-web-still.png`（从 `artifacts/web-vs-unity` 或 grk-05 回填；**本回合未做新的 Web 动态抓取**）
- `verify-log.txt` / `grk-06-verify.md`

## 残余缺口（诚实）

1. LED 字浪是程序化 5×7 点阵纹理 + UV 滚动，不是 Web 里真实 `makeAdBoard` / 三层跑马灯贴图字模；远景可读性够验收，近景字体偏「假 LED」。
2. 光束扫射是 SpotLight + Additive Quad，未接 Web 同款体积雾散射积分；与 `IndoorArenaAtmosphere` 静态 `ArenaVolumetricBeam` 并存，不做双控制器同功能，但视觉层叠可能偏亮。
3. 未在完整「蓄力→出手→进球」批处理一回合里打通（与 GRK-04 同类诚实限制）；接线依赖 `NoticePublished`，需真机 / PlayMode 再确认。
4. 压哨判定是 clock 启发式，不是 Web `hero-moments.js` 全量条件。
5. 未改 `IndoorArenaAtmosphere.HandleNotice`；若某场景没有 `TrainingGymRackRushDriver` 也没有手动 `BindVenue`，秀不会自动出现在纯 Atmosphere 预制体预览里。
6. Web 动态帧未新抓：用既有 still；若需 1:1 动态对照，需浏览器通道另开。

## PIT 自检

- PIT-01：点阵 / 热区纹理写 `Color32` byte。
- PIT-02：暂停读 driver 旗标。
- PIT-03：射手坐标走 Session。
- PIT-04：不取代 NIGHT-01，只补 beam/neon/scroll/hot-zone。
- PIT-07：截图不加 `-nographics`；编译可加。
- PIT-09：仅 batchmode 静音。
