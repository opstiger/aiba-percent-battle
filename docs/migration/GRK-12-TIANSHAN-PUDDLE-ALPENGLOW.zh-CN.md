# GRK-12 · 天山鲜花馆积水倒影 / 雷闪白 / 日照金山 / 蔓生藤花

- **时间 (Asia/Shanghai)**：2026-12-07 01:55 CST
- **状态**：本地交付（验证 PASS；随后全树被他人 WIP 打断编译，见下方 blocker）
- **分支**：`g5-full-migration`
- **独占控制器**：`UnityProject/Assets/AiBA/Presentation/TianshanPuddleAndAlpenglowFx.cs`
- **验证器**：`UnityProject/Assets/AiBA/Content/Editor/Grk12TianshanPuddleAlpenglowVerify.cs`

## 做了什么（PIT-04 合成，不替换 GRK-01）

- **天气 / 雷电 / 彩虹 / 开花真源仍是 GRK-01**：本任务**不**新建第二套天气、雷电、彩虹或花田控制器，也**不**把 `ProgressiveVenuesEvolutionController` 挂到 FlowerCourt。
- 运行时 `RuntimeInitializeOnLoad` 自动挂载；仅当 `ActiveVenue == FlowerCourt` 时显示。
- **钩住 GRK-01**：
  - 每帧读 `TianshanWeatherController` 的 `Wet / Rain / Flash / Rainbow / Gold / Clear / Wind`
  - 订阅 `OnThunderFlash` 叠加天空闪白（`flashBoost`），不改 GRK-01 闪电网格
  - 可选读 `TianshanBloomAndDandelionController.RevealProgress` 驱动篮板/篮筐蔓生藤显隐
- **本任务新增**：
  1. Web `meadow-court.js` 八处积水盘位的半透明积水 + 天光高光盘 + 雨纹涟漪 + 板沿滴水/溅花粒子
  2. 雷雨天空闪白远景板（强化 GRK-01 Flash）
  3. 日照金山抛光：暖色平行光 + 点光填补（**不改**雪峰 `_GoldPhase`，仍由 GRK-01 写）
  4. 篮板顶边/两侧 + 篮筐前半圈的**蔓生藤茎+花蕾**（GRK-01 已有离散 structure 花，本任务只补「蔓生」连线）
- 与 GRK-05 FilmicGrade / FlagshipLighting 并存（各自 auto-mount）。

## 实拍证据（`artifacts/grk-12/`，未入库）

| 文件 | 内容 |
| --- | --- |
| `00-clear.png` | 晴 / 低湿 |
| `01-rain-puddles.png` | 雨态球场视角（积水盘） |
| `01b-puddle-closeup.png` | 积水特写 |
| `02-rainbow.png` | 放晴彩虹窗口（彩虹弧仍属 GRK-01） |
| `03-golden-alpenglow.png` | 金顶进度 + 暖光抛光 |
| `03b-climbing-vines.png` | 篮板蔓生藤特写 |
| `web-flowerCourt.png` 等 | 复制既有 Web / GRK-01 / GRK-05 still（本回合未新抓动态 Web） |

## 自检

- Smoke **8/8**：IsBuilt / Active / PuddleCount≥8 / DripSplash / AlpenglowLights / SkyFlash / ClimbingVines / FlashBoost+OnThunderFlash 钩子
- 四态实拍 **6** 帧 OK（720×1280）
- 编译（本任务文件）：`artifacts/grk-12/unity-grk12-compile.log` · Unity `6000.3.29f1` `-batchmode -quit -nographics` · **EXIT 0**（交付前一次）
- 验证：`AiBA.Content.Editor.Grk12TianshanPuddleAlpenglowVerify.RunGrk12` · **未**加 `-nographics`（PIT-07）· `artifacts/grk-12/unity-grk12.log` · **PASS**
- 之后再次全树编译被他人未入库/WIP `AiBAModeInfoAndOnboardUI.cs` `CS1503` 打断（**未改对方文件**）

## 诚实残差

1. 积水是半透明 Quad + 高光盘 + 涟漪代理，**不是** Web `waterGLSL` / 地板 SSR 真倒影。
2. 雷闪白是远景天空板 + ambient 抬升，**不是**完整天空 shader 闪白；GRK-01 闪电叉仍是真源。
3. 日照金山抛光是暖光 + 淡金色卡片，**不改写** `AiBAAlpineSnowPeaks._GoldPhase`；金色卡片在远景机位仍可能呈矩形叠层。
4. 蔓生藤是圆柱茎 + 球体花蕾代理，**不是** Web 花瓣几何；篮板离散花仍属 GRK-01。
5. 彩虹弧完全依赖 GRK-01；部分机位/APlus 天空遮挡下不够醒目。
6. 批处理未跑完整「蓄力→进球」真机一回合。
7. **本回合未新抓 Web 动态帧**（仅复制既有 still）。若需浏览器新抓，请主控另开。

## 复跑

```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.Grk12TianshanPuddleAlpenglowVerify.RunGrk12 \
  -logFile artifacts/grk-12/unity-grk12.log
```

PIT-07：拍图不加 `-nographics`。PIT-09：仅 batchmode 静音。

## Git

- 只 stage 本任务独占文件 + meta + 交接；**不** `git add -A`；**不**提交 `artifacts/` PNG；**不** push。
- Trailers: `Agent: Grok` / `Model: unreported`
