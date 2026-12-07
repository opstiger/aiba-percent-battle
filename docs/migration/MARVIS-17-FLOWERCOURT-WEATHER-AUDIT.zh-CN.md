# MARVIS-17 · 天山鲜花球馆 (`flowerCourt`) 四态天气与花海节奏专项审计

- **审计对象**：`TianshanWeatherController`（GRK-01）+ `TianshanBloomAndDandelionController` + `TianshanPuddleAndAlpenglowFx`（GRK-12）
- **审计基线**：分支 `g5-full-migration` · HEAD `64ef121a`（本轮确认）；Web 冻结版 `71d3509`
- **收件箱指标**：晴→阴雨→雷雨积水→彩虹→日照金山 + 投篮长花/蒲公英节奏是否 **100% 匹配 Web**
- **结论**：**NEEDS FIX** — P0×1 / P1×2 / P2×3。天气曲线端口**成立**；积水与藤花为**代理实现**（非 1:1）；本回合实拍**不构成视觉证据**。

---

## 一、已确证对齐（可判 PASS 的项）

| 项 | Web（`71d3509`） | Unity | 判定 |
| --- | --- | --- | --- |
| 阶段阈值 | `meadow-weather.js` `stages=[[.90,🐤golden-peaks],[.64,rainbow],[.55,cloudbreak],[.36,wind-rain],[.18,light-rain],[0,cloudy]]` | `TianshanWeatherController.cs` `Stages` 6 档同值同序 | ✅ |
| rain / clear / gold / wind / rainbow / mist / ballWetness | `rain=Curve(p,.17,.24)*lerp(.42,1,Curve(p,.33,.43))*(1-Curve(p,.525,.635))` 等 | 逐项同构端口 | ✅ |
| 推进阻尼 | `score01 → progress` smoothDamp（battle 6.2/0.020，非 battle 3.6/0.036） | `progress = SmoothDamp(..., isBattle?6.2f:3.6f, isBattle?0.020f:0.036f, step)` | ✅ |
| 雨量粒子 | `RainCountMobile 980 / Desktop 2360`、`WIND_DIR (0.8819,0.4714)`、`RainSeed 20261118` | 同值 | ✅ |
| 花开增长律 | `revealProgress=max(reveal,pow(progress,.88))`（`environments.js:642`） | `TianshanBloomAndDandelionController.cs:126` 同式 | ✅ |
| 进球开花 | `bloomOnScore` bump `.055/.032/.019`（`environments.js:676-681`） | `:116` 同阈值 | ✅ |
| 雷闪联动 | GRK-01 单一天气真源 | `weather.OnThunderFlash += HandleThunderFlash`、`FlashBoost=1.50 hooked=True`（verify-log） | ✅ |

---

## 二、问题清单

### P0-1 · 本回合 6 帧实拍不构成视觉证据，且"日照金山"帧的灯被验证脚本手工覆盖

- 证据：`artifacts/grk-12/` 六帧均 720×1280（script 校验），逐帧图像复核结果：`00-clear` / `01-rain-puddles` / `01b-puddle-closeup` 三帧地面**未见**积水盘或水面反光；`03b-climbing-vines` **未见**篮板/篮筐藤蔓；`03-golden-alpenglow` 背景有山但**无**金色暖光溢出。
- 代码层证据：`AiBA/Content/Editor/Grk12TianshanPuddleAlpenglowVerify.cs:219-224` 在拍 `03` 帧前**手工改写** `key.color`、`key.intensity = 1.35f + Gold*0.55f`、`render.ambientLight`，而控制器自身 `TianshanPuddleAndAlpenglowFx.cs:812` `StepAlpenglow` 用 `strength*1.35f` / `fill*70f` 自行驱动。=> 该帧无法区分"是控制器在跑"还是"验证脚本在摆拍"。
- 同批 `verify-log.txt` 记录 `CAPTURE frames=6 gold=1.000 rainbow=0.000 wet=0.000`，而雨帧为 `wet=0.530 rain=0.875`——即 6 帧里唯一"积水应可见"的状态是雨帧，但该帧图像未体现水面。
- **要求**：①重拍时**禁止** verify 侧改灯/改环境，只允许 `ForceWeather*` 读真源；②雨帧与金山帧加 ROI 标注与 Web 同机位对照；③若雨帧仍不见积水，先查 `PuddleDefs` 落位与花球场地面高度是否吃盘（现为固定 `localPosition.y=0.045f`）。

### P1-1 · 积水实现与 Web 非同构，且报告源头引用错误

- Web 在 `src/` 下**不存在**独立积水盘几何：全仓唯一 `puddle` 出现在 `src/rendering/world-wonders.js:2334` 注释；本任务文档与代码注释引用的 `meadow-court.js` 内**无任何** puddle 实现。
- Unity 实现为 `TianshanPuddleAndAlpenglowFx.cs` `PoolDefs` **8 处 Quad**（x∈[-5.9,5.8]、z∈[-6.8,17.1]），`puddleRenderers` 容量 8（verify 报 `PuddleCount=16` 系同时计入高光层）。
- Web 侧湿滑/镜面由 meadow 材质 `liquid / rim 毛细 / fresnel 镜面 / glint` 场在 `abs(x)<8.7, |z-4.8|<15` 全域生效，**无离散盘**。
- **要求**：报告不得写"1:1 匹配 Web"，应降级为"8 盘代理 + 场覆盖度约 40%"；若要对齐需改为整场平面 + 材质场，或明确列为已知残差并请 Codex 认可。

### P1-2 · 篮板/篮筐藤花为 Web 不存在的新增内容

- Web `vine/Vine` 全仓仅 `world-wonders.js:2395-2401` 峡谷沉积循环注释与 `i18n.js:92` 中文案，**无**篮筐藤蔓、无花簇交互。
- Unity 侧 `ClimbingVineCount=40`、`buds=21` 为自创增强。可保留，但**不得计入**"100% 匹配 Web"达标项。

### P2-1 · 花海节奏缺战斗档

- Web `environments.js:643` `smoothDamp(..., isBattle?4.6:2.2, isBattle?.028:.08, dt)`，`bloomOnScore` bump 乘 `isBattle?.22:1`。
- Unity `TianshanBloomAndDandelionController.cs:171` 固定 `2.2f / 0.08f`，`:116` 无 `0.22` 因子 → 战斗对局开花速率偏快约 4.5 倍。

### P2-2 · 日志证据错配

- 报告引用 `artifacts/grk-12/unity-grk12.log` 为 PASS 依据，但该文件实为一次 `ExitCode 1` 编译失败日志（`AiBAModeInfoAndOnboardUI.cs(413,35): error CS1503`，其后已被 QD-20 `fed54938` 修复）。真实 PASS 记录在 `artifacts/grk-12/verify-log.txt`。

### P2-3 · 未新抓 Web 动态帧

- 报告自述仅复制既有 Web / GRK-01 / GRK-05 still（`web-flowerCourt.png` 等 mtime 12-05），本轮**未**对 `71d3509` 动态跑一遍四态对照。

---

## 三、复跑命令（修正版，禁止改灯）

```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.Grk12TianshanPuddleAlpenglowVerify.RunGrk12 \
  -logFile artifacts/marvis/MARVIS-17/unity-rerun.log
```

## 四、证据索引

- `artifacts/grk-12/verify-log.txt`（真实 smoke 8/8 + 6 帧）
- `artifacts/grk-12/REPORT.md`（交付方自述）
- `artifacts/grk-12/*.png`（6 帧 720×1280，本轮已逐帧复核）
- Web 侧：`src/rendering/meadow-weather.js`、`src/rendering/environments.js:642-681`、`src/rendering/world-wonders.js:2334`
