# GRK-27 · 热带雨林苔藓湿润高光 / 溪涧反光 / 藤蔓微风摆动（工程已交 / 体验待复核）

- **时间**：2026-12-07 10:12 Asia/Shanghai（CST）
- **冻结 Web**：`71d3509` / v2.49.16 `rainforest.js`（moss litter / leafSway / forestFloor pools）
- **体验签收**：待复核（本项只交工程证据，**不**宣称 1:1 完成）
- **分支**：`g5-full-migration`（未推送）

## PIT-04 边界（先读）

| 文件 | 处理 |
|---|---|
| `RainforestLifeAndMistController.cs`（GRK-11） | **未改动**。继续独占：树冠丁达尔、瀑布水雾、彩蝶、树冠边缘萤火虫 |
| `ProgressiveVenuesEvolutionController.cs`（GRK-03） | **未改动**。夜/萤火虫循环仍归它 |
| `VenuePresetManager.cs` / 公告板 / `TASKS-FOR-GROK.md` | **未改动** |
| 本项独占 | 新建 `RainforestMossStreamVineOverlay.cs` 叠层；**不**双挂第二套 canopy/mist 控制器 |

## AGY-S6 视线禁区（本项遵守）

参考 GRK-11 / MARVIS-18：

- 投篮 `(0, 2.35, 4.6)` / 转播 `(-9.5, 4.2, 4.5)` / 右底角 `(7.4, 2.2, -6.5)` → 篮圈 `(0, 3.05, -8.36)`
- 走廊盒：`x∈[-2.2,2.2] y∈[2.3,4.6] z∈[-8.2,4.0]`
- **额外 paint keep-out**：`x∈[-3.2,3.2] y≤3.8 z∈[-10.5,3.5]`（禁苔藓/溪/藤贴在罚球区与篮前）

放置策略：

1. 苔藓：左右边线 `|x|≥6.2`、远端盆地、以及摄像机背后 `z≥5.8`
2. 溪涧：左侧盆地脊柱 `x≈-9.6…-12.2`、`z≈-10.5…-43.5`，远池近瀑布 `(-12,0.02,-48.5)`
3. 藤蔓：高位悬挂 `|x|≥8.6`、`y≈9–11`，末梢再过一次 keep-out；全部 **无 Collider**
4. Verify 拍 `05-agy-s6-broadcast-clear.png`（转播→篮圈）

## 叠了什么 / 留给原控制器什么

### OVERLAY（本项）

1. **地面湿苔高光**：边线/远端半透明 Standard 苔藓 Quad + MPB gloss/emission 湿润脉冲
2. **流水溪涧反光**：左侧盆地分段透明高光水面 + Color32 泡沫 sparkle 粒子 + 远景水池
3. **藤蔓微风摆动**：边线高位 capsule 藤段 + 叶 Quad，breeze 旋转（≈ Web `leafSway`）

### LEFT ALONE（GRK-11 / GRK-03）

- 丁达尔光束、瀑布水雾、彩蝶、树冠边缘萤火虫
- 夜循环 / Firefly 进度

## 生命周期

- `RuntimeInitializeOnLoad` 自动挂载
- 仅 `rainforest` 激活；离场 `GrkVenueFxLifecycle.HideRoot`（`SetActive(false)` + Stop/Clear particles）
- 暂停：`IsGameplayPaused || IsInMenu`（PIT-02，不碰 `timeScale`）
- 粒子 `startColor` 用 `Color32`（PIT-01）

## 验图

`Grk27RainforestMossStreamVerify.cs` → `artifacts/grk-27/`（gitignored）

| 文件 | 含义 |
|---|---|
| `01-rainforest-wide-DIAGNOSTIC.png` | 边线广角（DIAGNOSTIC，非正式开局官方机位） |
| `02-moss-wet-sheen-DIAGNOSTIC.png` | 边线苔藓湿润特写 |
| `03-stream-reflection-DIAGNOSTIC.png` | 溪涧反光 + sparkle |
| `04-vine-breeze-DIAGNOSTIC.png` | 藤蔓特写（DIAGNOSTIC） |
| `05-agy-s6-broadcast-clear.png` | 转播机位→篮圈视线净空（官方风格机位） |
| `06-rainforest-wide-alt-DIAGNOSTIC.png` | 另一侧广角 |
| `web-ref-rainforest.png` 等 | 复用既有 Web still（本轮未重开浏览器） |
| `verify-report.txt` | APlus 加载；moss=10 streamSeg=6 vines=6；life godRays/butterflies/mist 仍在；pause/leave PASS |
| `unity-grk27-compile-nographics.log` | `-nographics` 编译通过后 Camera.Render 阴影路径崩（已知 PIT-07，EXIT 139） |
| `unity-grk27.log` | **无** `-nographics` 拍图 RESULT PASS |

## 诚实残差

1. 苔藓/溪面 = Standard MPB 湿润高光，**不是** Web `mossNoise` 自定义 fragment；边线苔藓在 APlus litter 上对比有限。
2. 溪流流动 = 色相/光泽脉冲 + 泡沫粒子，**不是** UV-scroll 水体 shader / 真实反射探针。
3. 藤蔓 = capsule+quad 微风旋转 ≈ `leafSway`，**不是** GPU skinning / 布料；静帧里容易被 APlus 林下植被淹没。
4. 01/02/03/04/06 为 **DIAGNOSTIC 暂设机位**；05 是 AGY-S6 转播→篮圈 staged 机位，**不是**正式开局官方摄像机 / 非 F5 wonder ForceShow。
5. 本轮未新抓浏览器 Web 动态帧，复用 `artifacts/grk-11` / `grk-17` still。
6. 为过编译，曾临时挪开他人未跟踪 WIP，并把脏 tracked 文件 `checkout` 到 HEAD；跑完已**原样恢复**，未纳入本提交。`-nographics` 拍图会在阴影路径崩，正式拍图禁用 `-nographics`。

## 复跑

```bash
# 拍图禁止 -nographics（PIT-07）
/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -quit \
  -projectPath UnityProject \
  -logFile artifacts/grk-27/unity-grk27.log \
  -executeMethod AiBA.Content.Editor.Grk27RainforestMossStreamVerify.RunGrk27
```

## 文件清单（仅独占）

- `UnityProject/Assets/AiBA/Presentation/RainforestMossStreamVineOverlay.cs` (+.meta)
- `UnityProject/Assets/AiBA/Content/Editor/Grk27RainforestMossStreamVerify.cs` (+.meta)
- `docs/migration/GRK-27-RAINFOREST-MOSS-STREAM.zh-CN.md`

## SHA

- 代码：`2bec0b1679d09b8909b1bcb05dbb5638836d802b`
- 交接 SHA 回填：`300f3c166842840f309bfd0faa593ba4a587f05c`
