# GRK-25 · 篮球本体湿水高光 + 连中炙热边缘（工程已交 / 体验待复核）

- **时间**：2026-12-07 09:52 Asia/Shanghai（CST）
- **冻结 Web**：`71d3509` / v2.49.16
- **体验签收**：待复核（本项只交工程证据，**不**宣称 1:1 完成）
- **分支**：`g5-full-migration`（未推送）

## 做了什么

独占新控制器 `BallWetHeatLookController.cs`（`RuntimeInitializeOnLoad` 自动挂载）：

1. **天山雨天水膜高光**：读取 GRK-01 `TianshanWeatherController.Rain/Wet`，按 Web `meadow-weather.js` 公式合成 `ballWetness`  
   `lerp(ballWetness, max(rain, wetness*0.71), 1-exp(-step*(rain>0.03?1.45:0.55)))`  
   非 `flowerCourt` 时蒸发归零。**不**另起雨系统；**不**改 GRK-12 积水 / GRK-18 地板湿膜。
2. **连中 ≥ 3 皮革微红炙热边缘**：读 `TrainingGymRackRushDriver.HotHand/Session.CurrentStreak`；通过 **MaterialPropertyBlock** 抬高 `_EmissionColor` + 独占 Cull-Front 薄壳（不替换球体 mesh）。
3. **PIT-06**：视觉直径全程 `0.2496m`（`BasketballFactory.VisualDiameter`），未改物理碰撞 `0.16m`。
4. **PIT-02 / PIT-04**：暂停读 `IsGameplayPaused || IsInMenu`；不改 GRK-04 拖尾、不双挂 GRK-13 玩家光环；不碰脏 session/driver。

验图：`Grk25BallWetHeatVerify.cs` → `artifacts/grk-25/`（gitignored）

| 文件 | 含义 |
|---|---|
| `01-dry-closeup.png` | 干球特写（DIAGNOSTIC） |
| `02-wet-closeup.png` | 雨膜高光 |
| `03-hot-closeup.png` | streak=5 炙热边缘 |
| `04-wet-hot-closeup.png` | 湿+热组合 |
| `05-wet-hot-threequarter-DIAGNOSTIC.png` | ¾ 诊断机位 |
| `verify-report.txt` | 含直径 0.2496m 断言 |
| `unity-grk25-compile-nographics-ok.log` | `-nographics` 编译通过 |
| `unity-grk25.log` | **无** `-nographics` 拍图 PASS（PIT-07） |

## 湿润 / 连击来源

| 量 | 来源 |
|---|---|
| `Rain` / `Wet` | GRK-01 `TianshanWeatherController`（直播） |
| `ballWetness` | 本控制器按 Web 公式合成（Web `placeState.meadow.ballWetness`） |
| streak | `HotHand.CurrentStreak` / `Session.CurrentStreak`（验图 `SetStreak` 强制） |

## 文件清单（仅独占）

- `UnityProject/Assets/AiBA/Presentation/BallWetHeatLookController.cs` (+.meta)
- `UnityProject/Assets/AiBA/Content/Editor/Grk25BallWetHeatVerify.cs` (+.meta)
- `docs/migration/GRK-25-BALL-WET-HEAT.zh-CN.md`

## 诚实残差

1. Standard MPB 湿膜 ≈ 提亮 gloss + 微冷色 + 弱 emission，**不是** Web `character-shading.js` 自定义 `wetSpec` Fresnel 着色器。
2. 炙热边缘 = MPB emission + Cull-Front 薄壳，**不是**真皮革 Fresnel BRDF；诊断特写灯下仍可能偏亮。
3. 本轮特写均为 **DIAGNOSTIC 特写机位**，未跑官方/比赛机位实战回合；未新开浏览器抓 Web 动态帧（可复用既有 web stills 若需对照）。
4. 为过编译，曾临时 `checkout` 他人脏文件 `WebParityHudRenderer.cs` / `AiBALocalization.cs`（`LocalizeSpotLabel` 缺口），跑完已原样拷回，**未**纳入本提交。
5. 运行时会对 `BasketballFactory.SharedMaterial` `EnableKeyword(_EMISSION)`（不写回 `.mat` 资产）。

## 复跑

```bash
# 编译可用 -nographics；拍图禁止 -nographics（PIT-07）
/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -quit \
  -projectPath UnityProject \
  -logFile artifacts/grk-25/unity-grk25.log \
  -executeMethod AiBA.Content.Editor.Grk25BallWetHeatVerify.RunGrk25
```

## SHA

`7f843b47607c32bce533dd988654734b747769c6`
