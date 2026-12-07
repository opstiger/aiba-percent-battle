# GRK-26 · 哈尔城堡烟囱黑烟/蒸汽体积感 + 甲板风吹旗帜 + 铆钉高光（工程已交 / 体验待复核）

- **时间**：2026-12-07 10:02 Asia/Shanghai（CST）
- **冻结 Web**：`71d3509` / v2.49.16 `walking-castle.js`（`chimneyPlumes` / `flagsAndSteam` / `steamValves`）
- **体验签收**：待复核（本项只交工程证据，**不**宣称 1:1 完成）
- **分支**：`g5-full-migration`（未推送）

## PIT-04 边界（先读）

| 文件 | 处理 |
|---|---|
| `WalkingCastleAtmosphereController.cs`（AGY-S7） | **未改动**。继续独占：云漂移、四足步态、`risingChimneyExhaust` 变换脉动、`windPennant/bunting/tornCanvas` 旋转飘动、铁链网、甲板起伏查询 |
| `VenuePresetManager.cs` / 公告板 / `TASKS-FOR-GROK.md` | **未改动** |
| 本项独占 | 新建 `WalkingCastleSmokeFlagOverlay.cs` 叠层；**不**双挂第二套 AtmosphereController |

## 叠了什么 / 留给原控制器什么

### OVERLAY（本项）

1. **烟囱黑烟 + 浅色蒸汽双层 ParticleSystem**（软圆 alpha 贴图 billboard）：按 Web 六根烟囱口坐标（Unity X 翻转约定）+ APlus 命名锚点播种；更蓬松的 sizeOverLifetime / noise。
2. **舷侧加压白蒸汽阀**（`steamValves` 风格 intermittent puffs）。
3. **甲板二次风吹布条**（`DeckWindRibbon` / `DeckTornRibbon`）：挂在 overlay 根下，**不**改写 Atmosphere 已绑定的 pennant Transform，避免双所有者打架。
4. **铆钉装甲 MPB**：对 `rivetedBoilerArmor` / `rivetedUpperFlues` / `rivetedSnoutShutter` 抬 `_Metallic`/`_Glossiness`/`_EmissionColor` 微脉冲。

### LEFT ALONE（AGY）

- 漂浮云、机械腿、`risingChimneyExhaust` 原 mesh 缩放脉动、原 pennant/bunting 旋转飘带、锈链网、`EvaluateDeckMotionOffset`。

## 生命周期

- `RuntimeInitializeOnLoad` 自动挂载
- 仅 `walkingCastle` 激活；离场 `GrkVenueFxLifecycle.HideRoot`（`SetActive(false)` + Stop/Clear particles）
- 暂停：`IsGameplayPaused || IsInMenu`（PIT-02，不碰 `timeScale`）
- 粒子 `startColor` 用 `Color32`（PIT-01）

## 验图

`Grk26CastleSmokeFlagVerify.cs` → `artifacts/grk-26/`（gitignored）

| 文件 | 含义 |
|---|---|
| `01-castle-panorama-wide.png` | 城堡全景（DIAGNOSTIC 广角，非正式开局官方机位） |
| `02-chimney-smoke-threequarter.png` | 烟囱烟柱 ¾ |
| `03-chimney-smoke-closeup-DIAGNOSTIC.png` | 烟柱特写 |
| `04-deck-flags-DIAGNOSTIC.png` | overlay 风吹布条特写 |
| `05-rivet-highlight-DIAGNOSTIC.png` | 甲板/铆钉方向机位 |
| `06-castle-panorama-alt.png` | 另一侧全景 |
| `web-ref-walkingCastle.png` | 复用既有 Web still（本轮未重开浏览器） |
| `verify-report.txt` | APlus 加载；soot=8 steam=8；atmosphere windCloth/steamPlume 仍在；pause/leave PASS |
| `unity-grk26-compile-nographics.log` | 首次 `-nographics` 编译通过后在 Camera.Render 崩（已知 PIT-07） |
| `unity-grk26.log` | **无** `-nographics` 拍图 RESULT PASS |

## 诚实残差

1. 粒子 billboard ≈ Web 体积噪声 raymarch，不是自定义体积烟 shader；蓬松感仍偏「软圆片堆叠」。
2. 风吹旗帜 = overlay 二次布条 + Atmosphere 原 pennant 旋转；**未**对 APlus pennant 做 mesh 变形/布料。
3. 铆钉 = Standard MPB 金属度/光泽脉冲，不是各向异性铆钉 BRDF；平光下对比有限。
4. 全景均为 **DIAGNOSTIC 暂设机位**，不是正式开局官方摄像机 / 非 F5 wonder ForceShow；体验=待复核。
5. 本轮未新抓浏览器 Web 动态帧，复用 `artifacts/grk-24/walkingCastle-web-still.png`。
6. 为过编译，曾临时挪开他人未跟踪 WIP，并把脏 tracked 文件 `checkout` 到 HEAD；跑完已**原样恢复**，未纳入本提交。`-nographics` 拍图会在阴影路径崩，正式拍图禁用 `-nographics`。

## 复跑

```bash
# 拍图禁止 -nographics（PIT-07）
/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -quit \
  -projectPath UnityProject \
  -logFile artifacts/grk-26/unity-grk26.log \
  -executeMethod AiBA.Content.Editor.Grk26CastleSmokeFlagVerify.RunGrk26
```

## 文件清单（仅独占）

- `UnityProject/Assets/AiBA/Presentation/WalkingCastleSmokeFlagOverlay.cs` (+.meta)
- `UnityProject/Assets/AiBA/Content/Editor/Grk26CastleSmokeFlagVerify.cs` (+.meta)
- `docs/migration/GRK-26-CASTLE-SMOKE-FLAGS.zh-CN.md`

## SHA

- 代码：`214f1e864317008176df1e2c689d695021e87613`
- 交接 SHA 回填：`cd2bf1f17171574de125ea4ad506d0c235b61ed9`
