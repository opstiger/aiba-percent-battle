# GRK-09 · 月球陨石坑玉兔 / 地球升起 / 1/6G 月尘 / 高连中极光（交接）

> Agent: Grok · 时间：2026-12-07 Asia/Shanghai · 冻结 Web：`71d3509` / v2.49.16 · 分支：`g5-full-migration`

## 目标

对照 Web `src/rendering/lunar-hare.js` + `src/rendering/world-wonders.js` 月球段，只在 `lunarCrater` 补齐缺失奇观：

1. **月面跳动玉兔**（到达 / 聆听 / 弹跳 / 离开状态机）
2. **1/6G 月尘喷发**（脚步落地 + 球落地 / 命中 Notice）与静电浮尘
3. **高空蔚蓝地球升起**（`LunarEarth` 光晕自转读感）
4. **高连中星空极光幕**（streak ≥ 3/5/8）
5. **日食**：复用 GRK-03 `ProgressiveVenuesEvolutionController.EclipseAmount`（PIT-04，不另造第二套日食控制器）

## 独占文件

| 文件 | 角色 |
|------|------|
| `UnityProject/Assets/AiBA/Presentation/LunarCraterWonderController.cs` | 运行时独占控制器 + `RuntimeInitializeOnLoad` 自动挂载（仅 ActiveVenue=LunarCrater） |
| `UnityProject/Assets/AiBA/Resources/AiBA/Shaders/LunarStreakAurora.shader` | 高连中极光幕着色器 |
| `UnityProject/Assets/AiBA/Content/Editor/Grk09LunarWonderVerify.cs` | 720×1280 验图（hare / earthrise / dust / aurora / eclipse compose） |
| `docs/migration/GRK-09-LUNAR-CRATER-WONDER.zh-CN.md` | 本交接 |

**未改**（PIT-04 / dirty 避让）：`RackRushSession.cs`、`TrainingGymRackRushDriver.cs`、HUD / Localization / `mat_*.mat` / 正式菜单 / QD-* / TT / TASKS / bulletin / ledger / audits / `VenuePresetManager` / `AiBAFilmicGrade` 核心 / `ProgressiveVenuesEvolutionController`（只读 `EclipseAmount`）。

## PIT-04 缺口说明

- APlus `lunarCrater` 早退路径不走 `VenuePresetManager` 程序化 `LunarEarthrise`；本控制器自建 `GRK09_LunarEarthrise` 填地球升起缺口。
- Web 玉兔用 `assets/lunar/jade-rabbit.glb` loft；Unity 侧暂无 GLB 管线 → **程序化胶囊玉兔代理**（约 0.68–0.9 m 精神体尺度）。
- 日食加深已由 GRK-03 负责（灯光 / 雾 / EarthProxy 球）；本控制器只读 `EclipseAmount` 调玉兔光晕与地球高度，避免双份日食。

## 运行时钩子

- `RuntimeInitializeOnLoadMethod(AfterSceneLoad)` → `DontDestroyOnLoad` 宿主（同 `Theater90sVolumetricRig`）。
- 仅当 `VenuePresetManager.ActiveVenue == LunarCrater`（或 `ForceActivateForVerify`）时显示。
- `RackRushSession.NoticePublished`：
  - `ShotResolved` → `TriggerDustBurst`（命中靠筐 / 打铁靠 `CurrentShooterOrigin`，PIT-03）+ 累计 makes 邀请玉兔
  - `RunEnded` → `ResetOnSwitch`
- 暂停：`IsGameplayPaused || IsInMenu`（PIT-02）闸粒子。
- 连中极光：读 `HotHand.CurrentStreak`（≥3/5/8）。

### 验证器 / 调试 API

```csharp
var ctrl = host.AddComponent<LunarCraterWonderController>();
ctrl.ForceActivateForVerify(host.transform);
ctrl.InviteHareNow();
ctrl.SetStreak(8);
ctrl.TriggerDustBurst(pos, 1f);
ctrl.StepTime(0.05f);
// HasHare / HasEarthrise / HasBurstDust / AuroraStrength / EclipseRead / HareStateName
```

## 验证

```bash
# 纯编译可 -nographics（PIT-07）
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -nographics \
  -projectPath "$(pwd)/UnityProject" \
  -logFile /tmp/aiba-grk09-compile.log

# 截图禁止 -nographics；启动前 ps aux | grep Unity
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit \
  -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.Grk09LunarWonderVerify.RunGrk09 \
  -logFile /tmp/aiba-grk09-verify.log
```

证据目录（本地，`artifacts/` 默认 gitignore，不入库）：`artifacts/grk-09/`

- `lunar-00-earthrise.png`
- `lunar-01-jade-hare.png`
- `lunar-02-dust-burst.png`
- `lunar-03-streak-aurora.png`
- `lunar-04-eclipse-compose.png`（GRK-03 日食 compose）
- `lunar-05-hare-hop.png`
- `web-lunarcrater.png` / `unity-prev-lunarcrater-side.png` / `grk03-lunar-*.png`（既有 still 回填；**本回合未做新的 Web 动态抓取**）
- `verify-log.txt` / `grk-09-verify.md`

## 批处理结果

- 编译：`/tmp/aiba-grk09-compile.log` · **EXIT 0**（Unity 6000.3.29f1，`-nographics`；仅 `hareNextBlink` 未使用警告，已删）
- 验证：`AiBA.Content.Editor.Grk09LunarWonderVerify.RunGrk09` · **PASS**（`/tmp/aiba-grk09-verify.log`，01:11 Asia/Shanghai）
  - smoke **8/8**
  - wonder frames **6**
  - web/prev stills copied **4**
  - APlus `lunarCrater_APlus` 已加载
- 提交前二次验图被 **他方脏文件** 挡住：`AiBAFormalMenuController.cs`（WIP Custom 页）+ 未跟踪 `AiBALocker3DPreviewRig.cs`（`Color`→`uint` 参数错误）。**未改这些共享/他人文件**；首轮 PASS 实拍仍保留。提交后若树恢复干净可重跑 verify 刷新机位（玉兔拉远 / 月尘加大已写入源码）。

## 残余缺口（诚实）

1. 玉兔是 **程序化胶囊/球代理**，不是 Web `jade-rabbit.glb` 纵向 loft + coat atlas；近景仍偏「积木玉兔」。
2. 地球升起用既有 `LunarEarth` 程序噪声星球 + 慢滚转读感，**未贴** `assets/lunar/earth.jpg` 真纹理（shader 本身无 map 槽）。
3. 月尘是 ParticleSystem 1/6G（`gravityModifier=0.166`），不是 Web 自定义点精灵 + electrostatic shader。
4. 极光是 2 张 `LunarStreakAurora` 帘幕，不是 Web arctic 同款高频纤维网格的完整移植；仅 lunar 高连中触发。
5. 批处理未跑完整「蓄力→进球」真机一回合；玉兔邀请依赖 Notice makes 累计 / `InviteHareNow`。
6. Web 未新抓动态帧：仅复制既有 `web_lunarcrater` / GRK-03 lunar still。

## PIT 自检

- PIT-01：爆发粒子 `EmitParams.startColor` 使用 `Color32` byte。
- PIT-02：暂停读 `IsGameplayPaused || IsInMenu`。
- PIT-03：打铁落尘用 `CurrentShooterOrigin`。
- PIT-04：日食单一真源 = GRK-03；本控制器只填 hare/earth/dust/aurora 缺口。
- PIT-07：编译 `-nographics`；截图不加；启动前查进程锁。
- PIT-09：验证器仅 batchmode 静音。
