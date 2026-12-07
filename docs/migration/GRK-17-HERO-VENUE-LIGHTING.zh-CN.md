# GRK-17 · 7 大球馆人物光影匹配器

**状态**：本地已提交 `03fd4272` · 未 push  
**时间**：2026-12-07 Asia/Shanghai  
**Agent**: Grok · Model: unreported  
**Web 冻结**：`71d3509` / v2.49.16  

## 交付

| 项 | 路径 |
|---|---|
| 人物光影匹配器（独占） | `UnityProject/Assets/AiBA/Presentation/HeroVenueLightingMatcher.cs` |
| 批处理验证器 | `UnityProject/Assets/AiBA/Content/Editor/Grk17HeroLightingVerify.cs` |
| 实拍目录 | `artifacts/grk-17/`（gitignore，未入库） |

## 接线

- `RuntimeInitializeOnLoadMethod(AfterSceneLoad)` 自动挂 `HeroVenueLightingMatcher`
- 监视 `VenuePresetManager.ActiveVenue`；仅 7 大旗舰生效，非旗舰恢复 AGY-S10 基线
- **不**改 `AiBAHeroCharacter.shader` 核心；只在运行时写既有材质属性：
  - `_WrapStrength` / `_RimStrength` / `_FillStrength` / `_GroundBounce`
  - `_RimColor` / `_FillColor` / `_GroundColor` / `_Roughness`
- 写入路径：`MaterialPropertyBlock`（运行时）+ 验证器独占材质副本直写（批处理必见）
- 与 GRK-05 `FlagshipLightingCalibration*` **角色侧互补**：本任务不碰 FilmicGrade / Key-Fill 场景灯强度；验证器仍 `ApplyToGrade` + `ApplyToSceneLights` 以同框展示场馆级曝光

## Rim / Key / Wrap 怎么定

| 馆 | wrap | rim | fill | bounce | 意图 |
|---|---:|---:|---:|---:|---|
| indoor | 0.22 | 0.58 | 0.26 | 0.18 | NBA 碗：暖 rim + 枫木 bounce |
| theater90s | 0.30 | 0.64 | 0.30 | 0.14 | 琥珀舞台 rim，开 wrap 抗死黑 |
| lunarCrater | 0.14 | 0.78 | 0.10 | 0.04 | 真空硬 key、冷 rim、压 bounce |
| flowerCourt | 0.26 | 0.46 | 0.20 | 0.24 | 花海 bounce 抬，rim 收一点防过白 |
| walkingCastle | 0.27 | 0.50 | 0.28 | 0.17 | 牧场软 fill |
| rainforest | 0.40 | 0.34 | 0.48 | 0.22 | 树冠抬肤色：wrap/fill 大开 |
| christmasEve | 0.14 | 0.32 | 0.16 | 0.06 | 雪地防 chalk：wrap/rim/bounce 全砍 |

动态叠加（`BlendWithScene`）：

1. 主光色温（`OverheadKeyLight` 或最亮 Directional）→ rim 色向 key 插值  
2. 环境半球亮度 → 暗处略开 wrap；过亮（雪/花海）收 wrap/rim  
3. 雾光学深度（角色胸口 ~1.4m）→ 浓雾略抬 fill（不再用「span 倒数」以免室内误判浓雾）

## 自检

- 状态：**PASS**（profile 9 · shots 7/7 · real star30）
- 见 `artifacts/grk-17/verify-log.txt` / `grk-17-verify.md`
- 实拍（720×1280，真 `Resources/AiBA/Avatars/star30`）：
  - `{venue}-01-unmatched.png` / `-02-matched.png` / `-03-compare.png`
  - venues: indoor / theater90s / lunarCrater / flowerCourt / walkingCastle / rainforest / christmasEve
- Web 对照：复制了既有 `artifacts/web-vs-unity` 场馆静帧 + `artifacts/agy-s10` 半身肖像；**未**新开浏览器抓 Web 人物光影动态帧
- 编译：有图批处理 `unity-grk17.log` 无 `error CS` 且方法跑通；`-nographics` + `Camera.Render` 会按 PIT-07 崩（exit 139），属预期

## 诚实残差

1. `Resources/AiBA/Avatars/star30` 当前渲染为粉发 #30 造型（与 AGY-S10 同路径）；不是胶囊代理，也不是另开 star30b 资源名。
2. 半身机位是验证器专用肖像框，不是赛中广播机位；批处理未跑完整「蓄力→进球」一回合。
3. 雨林 matched 中心肤色 0.283→0.342 已抬，密林远景仍可能偏闷（场馆级曝光已由 GRK-05 负责）。
4. 圣诞 matched 中心肤色 0.162→0.146 略压 chalk；若雪地环境光再抬，仍可能需跟 GRK-03 夜景循环联调。
5. 月球天空死黑 + 硬阴影仍在；角色侧只加强冷 rim / 压 bounce，不解决地表反照率。
6. 未改共享 shader / 脏材质 / VenuePresetManager / TASKS / bulletin。

## 复跑

```bash
# 拍图（勿加 -nographics · PIT-07）
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.Grk17HeroLightingVerify.RunGrk17 \
  -logFile artifacts/grk-17/unity-grk17.log
```

## Git

- Commit：`03fd4272b4d7c9542e5b7eb007325fb7d9aa8495`（功能提交；交接 SHA 回填可能另有 docs 小提交）
- 只 stage 独占 cs + meta + 本交接；**不** `git add -A`；**不**提交 `artifacts/` PNG；**不** push。
- Trailers: `Agent: Grok` / `Model: unreported`
