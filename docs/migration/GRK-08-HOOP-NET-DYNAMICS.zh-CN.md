# GRK-08 · 篮球架 / 篮板 / 篮筐 / 篮网受击反馈 1:1（交接）

> Agent: Grok · 时间：2026-12-07 Asia/Shanghai · 冻结 Web：`71d3509` / v2.49.16 · 分支：`g5-full-migration`

## 目标

对照 Web `src/rendering/hoop-dynamics.js`，实现：

1. **空心入网波浪翻卷**（`NetStrand_*` 行进波，非整网刚体晃动）
2. **打铁篮筐弹簧微震**（rim pitch / roll，室内频段对齐 Web indoor profile）
3. **玻璃篮板微颤 + 反光闪**（board pitch/yaw + `_Glossiness` / emission 短促抬升）
4. **哈尔城堡铁链网金属晃动特写**（per-link sway + 转发 AGY-S7 `WalkingCastleAtmosphereController.TriggerNetSwish`）

## 独占文件

| 文件 | 角色 |
|------|------|
| `UnityProject/Assets/AiBA/Presentation/HoopNetSwishDynamicsController.cs` | 运行时独占控制器 + `RuntimeInitializeOnLoad` 自动挂载 / Notice 订阅 |
| `UnityProject/Assets/AiBA/Content/Editor/Grk08HoopNetDynamicsVerify.cs` | 720×1280 入网 / 打铁 / 篮板 / 城堡铁链特写验证 |
| `docs/migration/GRK-08-HOOP-NET-DYNAMICS.zh-CN.md` | 本交接 |

**未改**（PIT-04 / dirty 避让）：`RackRushSession.cs`、`TrainingGymRackRushDriver.cs`、HUD / Localization / `mat_*.mat` / MotionPack* / 正式菜单 / QD-* / TT / TASKS / bulletin / ledger / audits / `VenuePresetManager` / `IndoorArenaAtmosphere` / GRK-05/06/07 控制器。城堡侧 **不重写** AGY-S7 整网刚体风摆，只补 per-link 波浪缺口并转发 `TriggerNetSwish`。

## PIT-04 缺口说明

- 训练馆 `NearHoopAssembly` 的 `HoopNet/NetStrand_*` 原先是静态圆柱条，无空心波浪 / 打铁弹簧。
- `WalkingCastleAtmosphereController` 对 `rustedBasketChain` 做的是 **整 transform 刚体旋转**；本控制器对 `ChainLink_*` / 链组子节点做 **逐环金属晃动**，并在命中时调用既有 `TriggerNetSwish`，避免双份大气控制器。

## 运行时钩子

- `RuntimeInitializeOnLoadMethod(AfterSceneLoad)`：优先挂到 `TrainingGymRackRushDriver`；否则 `DontDestroyOnLoad` 宿主。
- 自动 `GameObject.Find("NearHoopAssembly")` 绑定；`walkingCastle` 时开 chainMode。
- `RackRushSession.NoticePublished`：
  - `ShotResolved` + made → `TriggerSwish`（侧向由 `CurrentShooterOrigin.x`，PIT-03）
  - miss → `TriggerBrick`
  - `RunEnded` → `ResetDynamics`
- 暂停：`IsGameplayPaused || IsInMenu`（PIT-02）→ `SetPaused`；城堡大气同步 Pause/Start。

### 验证器 / 调试 API

```csharp
var ctrl = host.AddComponent<HoopNetSwishDynamicsController>();
ctrl.ForceBindForVerify(host.transform, withCastleChain: false);
ctrl.TriggerSwish(1.2f, 0.2f);
ctrl.TriggerBrick(3.0f, 0.5f);
ctrl.TriggerBoardImpact(2.5f, -0.4f);
ctrl.StepTime(0.02f);
// StrandCount / WaveEnergy / RimPitchAngle / ReflectFlash / ChainLinkCount
```

## 验证

```bash
# 纯编译可 -nographics
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -nographics \
  -projectPath "$(pwd)/UnityProject" \
  -logFile /tmp/aiba-grk08-compile.log

# 截图禁止 -nographics（PIT-07）；启动前 ps aux | grep Unity
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit \
  -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.Grk08HoopNetDynamicsVerify.RunGrk08 \
  -logFile /tmp/aiba-grk08-verify.log
```

证据目录（本地，`artifacts/` 默认 gitignore，不入库）：`artifacts/grk-08/`

- `hoop-00-idle.png`
- `hoop-01-swish-wave.png` — 空心波浪特写
- `hoop-02-brick-rim.png` — 打铁篮筐弹簧
- `hoop-03-board-shiver.png` — 玻璃篮板微颤 / 反光
- `hoop-04-swish-settle.png` — 波浪下行沉降
- `castle-00-chain-swish.png` / `castle-01-chain-brick.png`
- `web-indoor-hoop-closeup.png` / `web-castle-hoop-closeup.png`（从 `artifacts/aplus-extract/*/renders/` 回填；**本回合未做新的 Web 动态抓取**）
- `verify-log.txt` / `grk-08-verify.md`

## 批处理结果

- 编译：`/tmp/aiba-grk08-compile.log` · **EXIT 0**（Unity 6000.3.29f1，`-nographics`）
- 验证：`AiBA.Content.Editor.Grk08HoopNetDynamicsVerify.RunGrk08` · **PASS**
  - smoke **8/8**
  - cloth close-ups **5**（idle / swish-wave / brick-rim / board-shiver / swish-settle）
  - castle chain frames **2**（APlus `walkingCastle_APlus` 已加载；变形证据仍含 proxy `ChainLink_*` ×60）
  - web/prev stills copied **4**
- 本地等待过 QD-16 占用 Unity 锁（未杀对方进程）

## 残余缺口（诚实）

1. 训练馆篮网仍是 stylized `NetStrand` 圆柱条，**不是** Web Verlet 12×6 菱形绳网网格；波浪是逐条相位位移，不是完整约束求解。
2. 玻璃反光是材质 gloss / emission 闪，**不是** SSR / 平面反射探针实时镜像。
3. 城堡铁链特写优先用 `ForceBindForVerify` 程序化 `rustedBasketChain` + `ChainLink_*`；若 APlus 预制体可加载会记入日志，但变形证据仍以可读 proxy 为准（APlus 网格命名不一定暴露逐环）。
4. `RackRushNotice` 无 clean-swish / rim-hit / board-hit 细分旗标 → 命中一律按 swish 波浪，打铁一律按 brick 弹簧；与音频引擎同一限制。
5. 批处理未跑完整「蓄力→进球」真机一回合；正式接线依赖 Notice 订阅 + `NearHoopAssembly` 存在。
6. Web 未新抓动态帧：仅复制既有 hoop close-up still。

## PIT 自检

- PIT-01：无粒子 `Color32` 误用。
- PIT-02：暂停读 driver 旗标。
- PIT-03：侧向冲击读 `CurrentShooterOrigin`。
- PIT-04：填 NetStrand / 城堡 per-link 缺口；转发既有 `TriggerNetSwish`。
- PIT-07：截图不加 `-nographics`；编译可加。
- PIT-09：仅 batchmode 静音。
