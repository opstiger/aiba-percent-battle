# 大包 B · Milestone 1 审计（25/26/27 已交付确认）

> 时间：2026-12-07 11:36 Asia/Shanghai  
> 分支：`g5-full-migration`（本地未推）  
> 基线：Web `71d3509` / v2.49.16  
> 体验：待复核（不宣称 1:1）

## 结论

**GRK-25 / GRK-26 / GRK-27 代码与 docs 均已在本分支存在，本大包不重做功能。**  
Milestone 1 仅做存在性审计；随后继续 (2) 7 馆统检与 (3) 定妆+动态演进封版册。

## SHA 清单（功能提交，未推）

| 项 | 功能 SHA | docs 回填 | 独占入口 |
|---|---|---|---|
| GRK-25 湿水球+炙热皮边 | `7f843b47` | `672a7bab` | `Presentation/BallWetHeatLookController.cs` |
| GRK-26 城堡烟囱蒸汽+甲板旗帜 | `214f1e86` | `2f2b6eeb` | `Presentation/WalkingCastleSmokeFlagOverlay.cs` |
| GRK-27 雨林苔藓/溪涧/藤蔓 | `2bec0b16` | `7f4bdf92` | `Presentation/RainforestMossStreamVineOverlay.cs` |
| GRK-24 旗舰地平线雾 | `f4fcf102` | `9195933b` | `Presentation/FlagshipHorizonFogEnhancer.cs` + `AiBAFlagshipHorizonHaze.shader` |
| GRK-22 切场生命周期 | `39c022ec` | `02ce38c4` | `Presentation/GrkVenueFxLifecycle.cs` |
| GRK-29 7 馆定妆（开局静帧） | `699e3039` | `2431de53` | `Content/Editor/Flagship7VenueShowcaseCapture.cs` |

## 文件存在性（本机核对）

- `UnityProject/Assets/AiBA/Presentation/BallWetHeatLookController.cs` (+.meta)
- `UnityProject/Assets/AiBA/Presentation/WalkingCastleSmokeFlagOverlay.cs` (+.meta)
- `UnityProject/Assets/AiBA/Presentation/RainforestMossStreamVineOverlay.cs` (+.meta)
- `UnityProject/Assets/AiBA/Presentation/FlagshipHorizonFogEnhancer.cs` (+.meta)
- `UnityProject/Assets/AiBA/Presentation/GrkVenueFxLifecycle.cs`
- `UnityProject/Assets/AiBA/Resources/AiBA/Shaders/AiBAFlagshipHorizonHaze.shader`
- 既有 verify：`Content/Editor/Grk25* / Grk26* / Grk27* / Grk24* / Grk22*`
- 既有定妆册：`artifacts/grk-29/*-formal-runtime.png`（7 帧，gitignored）

## 已知诚实残差（不在本里程碑修成「完成」）

1. GRK-25：Standard MPB ≠ Web wetSpec；部分旧 verify 帧曾诊断/强推湿水或连击。
2. GRK-26：不改 `WalkingCastleAtmosphereController`；云层/步态/risingChimneyExhaust/原三角旗旋转/铁链网/甲板起伏仍归 AGY。
3. GRK-27：不改 `RainforestLifeAndMistController`；走廊/涂装 keep-out 与藤蔓 `|x|≥8.6` 约束仍有效。
4. GRK-29：月球 Match 近景易过曝；`Camera.main.Render` 无 OnGUI HUD；无动态演进对比（本大包 (3) 补）。
5. 日食 / 天山高阶段天气依赖比分进度；正式路径禁 `ApplyScoreProgression` / `SetShotProgress` / wonder `ForceActivate*` —— 若无法靠真实进球到达，封版册只保留开局帧并标残差。

## 下一步

1. 新增独占统检：`Tests/Presentation/Editor/Grk32FlagshipSealVerify.cs`（雾 / 切场零泄漏 / 双挂载 / 暂停契约；真机 FPS=未测）。
2. 新增封版捕获：`Content/Editor/FlagshipSealAlbumCapture.cs` → `artifacts/grk-pack-b/`（7 馆定妆 + 可正式到达的动态演进对比）。
3. 汇总交接：`docs/migration/GRK-PACK-B-FLAGSHIP-SEAL.zh-CN.md`。

Agent: Grok  
Model: Grok
