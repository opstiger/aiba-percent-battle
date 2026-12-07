# GRK-21 · 天山积水法线波纹与篮板爬藤实拍补强（修 MARVIS-17）

- **时间 (Asia/Shanghai)**：2026-12-07 08:38 CST
- **状态**：本地交付（验证 PASS；未 push）
- **分支**：`g5-full-migration`
- **独占控制器**：`UnityProject/Assets/AiBA/Presentation/TianshanPuddleAndAlpenglowFx.cs`（GRK-12 文件，本项强化，授权编辑）
- **独占着色器**：`UnityProject/Assets/AiBA/Resources/AiBA/Shaders/AiBAPuddleRipple.shader`
- **验证器**：`UnityProject/Assets/AiBA/Content/Editor/Grk21TianshanPuddleVinesVerify.cs`
- **修**：`MARVIS-17` P0 证据缺口（积水/爬藤实拍可见性 + 禁止 verify 改灯）

## 做了什么（PIT-04 / PIT 公告）

- **天气 / 雷电 / 彩虹 / 开花真源仍是 GRK-01**：只读 `Wet / Rain / Flash / Rainbow / Gold / Clear` + `OnThunderFlash`；开花爬藤显隐仍跟 `TianshanBloomAndDandelionController.RevealProgress`。
- **不**新建第二套积水/藤蔓控制器；**不**与 GRK-18 湿膜叠层打架（积水盘仍归本文件，湿膜仍归 GRK-18）。
- **积水（GRK-21）**：
  1. 新建 `AiBA/PuddleRipple` 程序化涟漪法线着色器（同心雨滴高度场 → 有限差分法线 + Fresnel/高光 + 明暗环带）
  2. 积水盘 Y 从 GRK-12 的 `0.045` 抬到 `0.085`，减轻花球场地面吞盘
  3. 雨态加强 `_RippleStrength` / 环带对比；扩展环面片池（28）作雨滴扩散涟漪代理
- **爬藤（GRK-21）**：
  1. **篮板背面**（`BoardBackZ = BoardZ - 0.10`）加顶/底/左右/交叉蔓生茎 + 花蕾
  2. **篮架立柱**左右各一主攀藤 + 中段螺旋缠绕
  3. 篮筐花环外扩到半径 `0.38`（原 0.32 管外），避免穿筐
  4. 正面边沿藤保留但更轻；花蕾外偏，避免穿板玻璃
- **验证器修 MARVIS-17**：
  - **禁止**改写 `key.color` / `key.intensity` / `ambientLight`（金山态只靠控制器 `StepAlpenglow`）
  - 四态仅 `SetShotProgress` / `SnapToScore` 推进 GRK-01
  - 720×1280 真 `Camera.Render`；拍图不加 `-nographics`（PIT-07）
  - batchmode 静音（PIT-09）

## 自检

| 项 | 结果 |
| --- | --- |
| Smoke | **10/10**（含 `UsesRippleNormalShader` / `BackboardBackVineCount≥40` / `PostVineCount≥30`） |
| 实拍 | **9** 帧 OK（720×1280） |
| 编译 | `artifacts/grk-21/unity-grk21-compile.log` · Unity `6000.3.29f1` `-nographics` · EXIT 0 |
| 验证 | `Grk21TianshanPuddleVinesVerify.RunGrk21` · **未**加 `-nographics` · `artifacts/grk-21/unity-grk21.log` · **PASS** |
| 计数 | puddles=16（8 盘+8 高光）· vines=140 · buds=165 · back=58 · post=42 · rippleShader=True |

## 实拍证据（`artifacts/grk-21/`，未入库）

| 文件 | 内容 |
| --- | --- |
| `00-clear.png` | 晴 / 低湿 |
| `01-rain.png` | 雨态积水盘（抬高 + 涟漪着色器） |
| `01b-ripple-closeup.png` | 积水涟漪特写（法线环带 + 扩散环） |
| `01c-puddle-midcourt.png` | 中场积水特写 |
| `02-rainbow.png` | 彩虹窗口（弧仍属 GRK-01） |
| `03-golden.png` | 日照金山（**未** verify 改灯；`StepAlpenglow` 自驱动） |
| `03b-backboard-back-vines.png` | 篮板背面爬藤特写 |
| `03c-post-vines.png` | 立柱爬藤特写 |
| `03d-vine-overview.png` | 藤蔓总览（穿模自检） |
| `00-before-grk12-*.png` | GRK-12 基线对照 |
| `web-flowerCourt.png` 等 | 复用既有 Web / GRK-01 still（本回合未新抓浏览器动态帧） |

## 诚实残差

1. 积水仍是 **8 盘代理 Quad + 程序化法线**，不是 Web 连续 liquid/fresnel 场，也不是 `waterGLSL` / 地板 SSR 真倒影（与 MARVIS-17 P1 口径一致）。
2. 扩散涟漪环仍是半透明 Quad 代理，叠在法线盘之上。
3. 爬藤是圆柱茎 + 球体花蕾代理；**Web 无篮板藤**（自创增强，不计入 100% Web 1:1）。
4. 四态肉眼区分依赖 GRK-01 天气粒子/彩虹弧/金顶灯；批处理机位下彩虹弧仍可能偏淡。
5. FilmicGrade / APlus 高曝光下，法线环带对比会被压软；特写帧比广角更易辨识。
6. 本回合未新抓 Web 动态四态；未跑完整真机一回合。

## 复跑

```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.Grk21TianshanPuddleVinesVerify.RunGrk21 \
  -logFile artifacts/grk-21/unity-grk21.log
```

PIT-07：拍图**不加** `-nographics`。PIT-09：仅 batchmode 静音。

## Git

- 只 stage 本任务独占控制器 / 着色器 / 验证器 / 交接 + meta；**不** `git add -A`；**不**提交 `artifacts/` PNG；**不** push。
- Trailers: `Agent: Grok` / `Model: Grok`
- **SHA**：`6bfb6a124e60b740668ad10575bbc6cefa33e70f`
