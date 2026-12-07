# GRK-07 · 复古球馆 theater90s 胶片颗粒 / 穹顶体积雾 / 老木地板包浆（交接）

> Agent: Grok · 时间：2026-12-07 Asia/Shanghai · 冻结 Web：`71d3509` / v2.49.16 · 分支：`g5-full-migration`

## 目标

对照 Web `src/rendering/arena.js` + `src/rendering/environments.js` 复古模式，**仅** `theater90s` 补齐：

1. 90 年代胶片颗粒（FilmicGrade `grainAmp` 运行时抬到 `0.0185`，不改核心 `ApplyVenuePreset`）
2. 穹顶聚光暖琥珀体积光柱（看台 / 中庭）
3. 漂浮尘埃微粒（ParticleSystem + 复用既有 `Theater90sAtmosphereParticles`）
4. 红丝绒 VIP 包厢压暗层次
5. 老木地板包浆叠层（**不改**脏 `theater90s/Materials/mat_*.mat`）

## 独占文件

| 文件 | 角色 |
|------|------|
| `UnityProject/Assets/AiBA/Presentation/Theater90sVolumetricRig.cs` | 运行时独占控制器 + `RuntimeInitializeOnLoad` 自动挂载 |
| `UnityProject/Assets/AiBA/Resources/AiBA/Shaders/Theater90sAmberBeam.shader` | 暖琥珀 Fresnel 体积光柱（独家，不改 ArenaVolumetricBeam） |
| `UnityProject/Assets/AiBA/Content/Editor/Grk07Theater90sVolumetricVerify.cs` | 720×1280 进场视角实拍验证 |
| `docs/migration/GRK-07-THEATER90S-VOLUMETRIC.zh-CN.md` | 本交接 |

**未改**（PIT-04 / dirty 避让）：`IndoorArenaAtmosphere.cs`、`AiBAFilmicGrade.cs` 核心、`VenuePresetManager.cs`、`Theater90sAtmosphereParticles.cs`、HUD / Localization / `mat_*.mat` / MotionPack* / TASKS / bulletin / GRK-05/06 控制器。

## PIT-04 缺口说明（为何不是双份控制器）

- APlus 激活时 `IndoorArenaAtmosphere.SetTheaterMode` 会 **关掉** `theaterAtmosphereGroup`（含原 3 根体积光柱 / haze），只留 APlus 预制体 + 已挂的 `Theater90sAtmosphereParticles`。
- 本 rig 只在 `ActiveVenue == Theater90s` 时补回：琥珀光柱（6 根：3 穹顶 + 3 看台洗光）、漂浮尘埃、红丝绒压暗、地板包浆叠层、胶片颗粒抬升。
- 尘埃：若场景已有 `Theater90sAtmosphereParticles` 则只 `BuildIfNeeded()`，不重复造烟团网格；另加 ParticleSystem 做真正漂浮。

## 运行时钩子

- `RuntimeInitializeOnLoadMethod(AfterSceneLoad)` → `DontDestroyOnLoad` 挂 `Theater90sVolumetricRig`。
- `LateUpdate` 读 `VenuePresetManager.ActiveVenue`；非 theater90s 隐藏视觉并还原 `grainAmp`。
- 暂停：`IsGameplayPaused || IsInMenu`（PIT-02）→ 停尘埃 emission。
- 与 GRK-05（曝光校准）/ GRK-06（灯光秀）并存：本 rig 不抢他们的事件，只叠体积雾与材质感。

### 验证器 / 调试 API

```csharp
var rig = host.AddComponent<Theater90sVolumetricRig>();
rig.ForceActivateForVerify(host.transform);
// ShaftCount / VelvetBoxCount / HasFloatingDust / HasFloorPatina / GrainPatched
rig.SetPaused(true);
rig.RequestRebuild();
```

## 验证

```bash
# 纯编译可 -nographics
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -nographics \
  -projectPath "$(pwd)/UnityProject" \
  -logFile /tmp/aiba-grk07-compile.log

# 截图禁止 -nographics（PIT-07）；启动前 ps aux | grep Unity
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit \
  -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.Grk07Theater90sVolumetricVerify.RunGrk07 \
  -logFile /tmp/aiba-grk07-verify.log
```

证据目录（本地，`artifacts/` gitignore，默认不入库）：`artifacts/grk-07/`

- `theater90s-00-entrance-idle.png` — BootShot 低机位首屏
- `theater90s-01-entrance-shafts-dust.png` — 光柱 / 尘埃可读
- `theater90s-02-velvet-vip-dim.png` — 仰视 VIP 压暗
- `theater90s-03-stand-amber-wash.png` — 侧看台琥珀洗光
- `theater90s-web-still.png`（从 `artifacts/web-vs-unity/web_theater90s.png` 回填；**本回合未做新的 Web 动态抓取**）
- `verify-log.txt` / `grk-07-verify.md`

批处理结果：smoke **7/7** · frames **4** · status **PASS**（Unity 6000.3.29f1）。

## 残余缺口（诚实）

1. 体积光是 Fresnel 开缝圆柱 + SpotLight，**不是** froxel / 真实参与散射积分的体积雾；远景可读，近景边缘仍偏「广告牌光柱」。
2. 地板包浆是 AdditiveGlow 叠层纹理，**没有**改 APlus 脏 `mat_*.mat`；近看仍不如 Web `paintHardwood(theater90s)` 的北美洲硬枫木错缝板条细。
3. 红丝绒 VIP 是程序化暗红立方体层次压暗，不是 Web `buildSuiteRing` 的全量 voxel 包厢玻璃/暖金内壁；仰视可见压暗，近景材质感偏简。
4. 胶片颗粒靠运行时改 `AiBAFilmicGrade.grainAmp`（0.010→0.0185），未改 shader / `ApplyVenuePreset`；若其它系统每帧强制写回 0.010，需再加断言优先级。
5. Web 未新抓动态帧：仅复制既有 still；若需 1:1 动态对照，需浏览器通道另开。
6. 未跑完整「蓄力→进球」真机一回合；正式接线依赖 `ActiveVenue` 切换，需 PlayMode / 真机再确认。

## PIT 自检

- PIT-01：包浆纹理 / 尘埃 seed 用 `Color32` byte。
- PIT-02：暂停读 driver 旗标，不用 `timeScale`。
- PIT-04：填 APlus 关掉 theaterAtmosphereGroup 后的体积光缺口；复用 AtmosphereParticles。
- PIT-07：截图不加 `-nographics`；编译可加。
- PIT-09：仅 batchmode 静音。
