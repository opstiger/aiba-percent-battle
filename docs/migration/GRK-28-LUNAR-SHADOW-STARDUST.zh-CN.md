# GRK-28 · 月球陨石坑硬阴影 / 星尘 / 地球蓝晕（独占覆盖层）

> 体验状态：**待复核**（工程证据已交，不宣称 1:1 完成）  
> Web 基线：`71d3509` / v2.49.16 `environments.js` lunarCrater 真空光照 + `world-wonders.js` lunarStars / Earth halo  
> 分支：`g5-full-migration` · Agent: Grok

## 做了什么

独占覆盖层 `LunarCraterShadowStardustOverlay`（PIT-04 只 compose，不重写 `LunarCraterWonderController`，不第二套玉兔 / 地球 / 日食）：

1. **无大气刀切硬阴影**：lunar 激活时把主平行光升到 `LightShadows.Hard`、shadowStrength=1，压低 `RenderSettings.ambientLight`（对标 Web ambient≈0.08 / sun≈2.02 / shadow.radius≈0.8）；离场完整 restore，不污染其他球馆。另在边线环形山锚点放 6 个 rim rock + shadow pad 让本影可读。
2. **星尘微粒**：高空真空体积粒子（Color32，PIT-01），与 GRK-09 地面月尘 `ambientDust` 分离。
3. **地球大气蓝晕精修**：
   - `LunarEarth.shader` 增加 `_HaloTight` / `_HaloGain`（默认 8.5 / 1.0 = 改前硬编码，不改 GRK-09 默认观感）；覆盖层在绑到地球材质时收紧并加增益。
   - 独占软径向 corona 双层（非第二颗带大陆的地球 mesh）。
4. 生命周期：`RuntimeInitializeOnLoad` 自动挂；仅 `lunarCrater`；暂停走 `IsGameplayPaused || IsInMenu`（PIT-02）；离场 `GrkVenueFxLifecycle.HideRoot` + 灯光还原。

## F5 合规（明确）

验图 **没有** 调用：

- `ApplyScoreProgression` / `SetShotProgress` / `SnapToProgress`
- `LunarCraterWonderController.ForceActivateForVerify`（该路径会 `InviteHareNow` + `SetStreak` 强推奇观）
- 任何 Editor ForceShow 日食 / 玉兔 pretty-frame

拍摄的是默认 / 活体月球外观（硬阴影、星尘、地球蓝晕）。01 使用 Match-ish 官方机位（罚球线顶端 → 篮圈）；02/03/04/05 标 DIAGNOSTIC。

## 验图结果

`artifacts/grk-28/`（未入库）：

| 文件 | 说明 |
|------|------|
| `01-lunar-matchcam-wide.png` | Match-ish 官方机位宽景（默认月球，非 ForceShow） |
| `02-shadow-contrast-closeup-DIAGNOSTIC.png` | 环形山岩硬本影特写 DIAGNOSTIC |
| `03-stardust-motes-DIAGNOSTIC.png` | 高空星尘 DIAGNOSTIC |
| `04-earth-blue-halo-DIAGNOSTIC.png` | 地球蓝晕 DIAGNOSTIC（Web 坐标 corona；无日食进度） |
| `05-lunar-sideline-wide-DIAGNOSTIC.png` | 边线宽景 DIAGNOSTIC |
| `web-ref-lunarCrater.png` | 复用 `artifacts/grk-09/web-lunarcrater.png`（本轮未重抓浏览器） |
| `verify-report.txt` | RESULT PASS 9/9；F5_COMPLIANCE honored |
| `unity-grk28-compile-nographics-ok.log` | `-nographics` 编译通过后 Camera.Render 阴影路径崩（已知 PIT-07，EXIT 139） |
| `unity-grk28.log` | **无** `-nographics` 拍图 RESULT PASS |

## 诚实残差

1. 硬阴影 = Unity `LightShadows.Hard` + 低环境光，**不是** Web 自定义 shadow.radius/bias 全套；远景 APlus 地面上 Hard 本影对比有时仍偏软，近景 rim rock 特写更明显。
2. 星尘 = 标准粒子 Billboard，**不是** Web `lunarStars` Points shader；静帧 / 宽景里容易被满天星点淹没，03 需盯高空微粒。
3. 地球蓝晕 = shader 旋钮 + 软径向 corona；APlus `mesh_25_lunarEarth` 变换在原点、顶点在天空，验图未 ForceActivate GRK-09，corona 常落在 Web 坐标（约 -16.5,18.5,-76），与 APlus 烘焙地球可能有轻微错位。
4. 01 为 Match-ish 官方机位近似，**不是**完整 TrainingGymCameraRig 实战一回合；02/03/04/05 为 DIAGNOSTIC。
5. 本轮未新抓浏览器 Web 动态帧，复用 grk-09 still。
6. 为过编译，曾临时挪开他人未跟踪 WIP，并把脏 tracked 文件 `checkout` 到 HEAD；跑完已**原样恢复**，未纳入本提交。`-nographics` 拍图会在阴影路径崩，正式拍图禁用 `-nographics`。

## 复跑

```bash
# 拍图禁止 -nographics（PIT-07）
/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -quit \
  -projectPath UnityProject \
  -logFile artifacts/grk-28/unity-grk28.log \
  -executeMethod AiBA.Content.Editor.Grk28LunarShadowStardustVerify.RunGrk28
```

## 文件清单（仅独占）

- `UnityProject/Assets/AiBA/Presentation/LunarCraterShadowStardustOverlay.cs` (+.meta)
- `UnityProject/Assets/AiBA/Content/Editor/Grk28LunarShadowStardustVerify.cs` (+.meta)
- `UnityProject/Assets/AiBA/Resources/AiBA/Shaders/LunarEarth.shader`（仅加默认兼容的 `_HaloTight`/`_HaloGain`）
- `docs/migration/GRK-28-LUNAR-SHADOW-STARDUST.zh-CN.md`

## SHA

- 代码：`d5709dc4e60385ace4dd75101d6ff9ae52834aab`
