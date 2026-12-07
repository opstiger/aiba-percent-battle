# GRK-18 · 旗舰球场地板湿滑/打蜡镜面反光分级

**状态**：本地已提交 `cb722812` · 未 push
**时间**：2026-12-07 Asia/Shanghai  
**Agent**: Grok · Model: unreported  
**Web 冻结**：`71d3509` / v2.49.16 · 源 `src/rendering/floor-reflect.js`

## 交付

| 项 | 路径 |
|---|---|
| 地板光泽预设（独占） | `UnityProject/Assets/AiBA/Presentation/FlagshipFloorGlossPreset.cs` |
| 廉价湿膜/霜光 overlay shader | `UnityProject/Assets/AiBA/Resources/AiBA/Shaders/AiBAFlagshipFloorGlossOverlay.shader` |
| 批处理验证器 | `UnityProject/Assets/AiBA/Content/Editor/Grk18FloorGlossVerify.cs` |
| 实拍目录 | `artifacts/grk-18/`（gitignore，未入库） |

## 接线（不碰脏共享文件）

- `RuntimeInitializeOnLoadMethod(AfterSceneLoad)` 自动挂 `FlagshipFloorGlossPreset`
- 监视 `VenuePresetManager.ActiveVenue`；仅旗舰目标生效，非旗舰不改粗糙度/反射
- **运行时**写入（不编辑脏 `mat_*.mat` / 不改 `VenuePresetManager` / GRK-05 / GRK-12 源）：
  1. `MaterialPropertyBlock` → `AiBA/CourtReflective` 的 `_Roughness` / `_SpecStrength` / `_SpecPower` / `_ReflMultiplier`
  2. 同 MPB → Standard 的 `_Glossiness` / `_Metallic`（室外雪地/草坪候选）
  3. 驱动已有 `AiBAPlanarFloorReflection.reflectionStrength`（室内/复古）
  4. 独占透明 Fresnel quad（天山湿膜 / 圣诞霜光 / 雨林·城堡弱光泽）
- 天山雨态读 GRK-01 `TianshanWeatherController.Wet`（或 GRK-12 `WetRead`）；**不**新建第二套积水（PIT-04）
- 动画脉冲（霜光）在 `IsGameplayPaused \|\| IsInMenu` 时冻结（PIT-02）

## GPU 预算选择（诚实）

| 场景 | 方案 | 不做 |
|---|---|---|
| indoor / theater90s | 复用现成半分辨率 `AiBAPlanarFloorReflection` + CourtReflective MPB | 不新开 SSR / 不加倍平面 RT |
| flowerCourt 雨后 | 单片透明 Fresnel 湿膜 overlay + Wet 插值 | 不做第二套 puddle；不做平面反射相机 |
| christmasEve | 冷色霜光 overlay + ThinSnowCourt MPB | 不做体积雾 / SSR |
| rainforest / lunar / walkingCastle | 极低成本默认（可关 overlay） | 不重调 8 个非旗舰馆 |

Web `floor-reflect.js` 本身也只在 `indoor`/`theater90s` 开平面倒影；室外分级是 Unity 侧补齐。

## 四馆档位

| 馆 | roughness | spec | planar | overlay |
|---|---:|---:|---:|---|
| indoor（打蜡枫木） | 0.22 | 0.68 | **0.62** | None |
| theater90s（温润旧木） | 0.52 | 0.36 | **0.45** | None |
| flowerCourt（雨后水膜） | 0.18（随 Wet） | 0.55 | 0 | WetFilm α≈0.48×Wet |
| christmasEve（霜雪微光） | 0.40 | 0.42 | 0 | FrostSheen α≈0.36 |

## 自检

- 状态：**PASS**（smoke 7/7 · shots 4/4 · web copy 既有 still）
- `artifacts/grk-18/verify-log.txt` / `grk-18-verify.md`
- 实拍 720×1280：
  - `indoor-waxed-before/after.png` · `theater-aged-before/after.png`
  - `flowerCourt-wet-film-before/after.png` · `christmas-frost-before/after.png`
  - 同内容亦有 `{venue}-01-before.png` / `-02-after.png`
- Web 对照：复制 `artifacts/grk-05/*-00-web.png` 等既有静帧；**本回合未新开浏览器抓 Web 地板动态帧**
- 编译：`artifacts/grk-18/unity-grk18-compile.log` · `-nographics` · **EXIT 0** · 无 `error CS`
- 有图验证：`artifacts/grk-18/unity-grk18.log` · **未**加 `-nographics`（PIT-07）· EXIT 0 · PASS
- 室外 before→after 中心带亮度差：flowerCourt ≈ +16.6 · christmas ≈ +35.9（overlay 确实进画面）

## 诚实残差

1. 室外湿膜/霜光是 **Fresnel 透明 quad**，不是 Web 式平面反射 RT，也不是真水面 SSR；积水盘仍属 GRK-12。
2. flowerCourt APlus 无 `courtFloor` 网格名，验证时 `floors=0`，雨后观感主要靠 overlay（球场平面覆盖）。
3. 室内打蜡平面倒影仍是半分辨率 + CourtReflective 采样模糊，不是全分辨率镜面。
4. 批处理未跑完整「蓄力→进球」一回合；未接真机。
5. 未改脏 `mat_*.mat` / HUD / menu / QD / TT / TASKS / bulletin / ledger / VenuePresetManager / GRK-05/12 源文件。

## 复跑

```bash
# 纯编译（可 -nographics）
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -nographics -projectPath "$(pwd)/UnityProject" \
  -logFile artifacts/grk-18/unity-grk18-compile.log

# 拍图（勿加 -nographics · PIT-07）
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.Grk18FloorGlossVerify.RunGrk18 \
  -logFile artifacts/grk-18/unity-grk18.log
```

## Git

- Commit：`cb722812b94c83a7642a6092ddf753b71995b2f5`（功能提交；交接 SHA 回填另有 docs 小提交）

- 只 stage 本任务独占 cs/shader + meta + 本交接；**不** `git add -A`；**不**提交 `artifacts/` PNG；**不** push。
- Trailers: `Agent: Grok` / `Model: unreported`
