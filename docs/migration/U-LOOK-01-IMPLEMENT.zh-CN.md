# U-LOOK-01 实现说明（Grok，2026-12-07）

- **G1 包**：`docs/migration/G1-TRUTH-U-LOOK-01.zh-CN.md`（commit 见 git log `docs(look): file U-LOOK-01`）
- **唯一写入者**
  - 球视觉材质/沟槽：`BasketballFactory`（干球 roughness≈0.68 → Smoothness 0.32；`_BumpScale` 0.42）；`BallWetHeatLookController` 仅 MPB，`BaseGloss=0.32`
  - 篮圈视觉几何/烤漆 + 绳网/链网：`HoopLookParity`（`VenuePresetManager.ApplyVenue` 末尾调用）
- **常量**：`TrainingGymConfig.VisualRimTubeRadius=0.0135`（Web 视觉 `hoop-dynamics.js:22`）；物理 `RimTubeRadius=0.035` 保留给碰撞/契约；`Net*` 对齐 Web `NET={cols:12,rows:6,topR:.285,botR:.17,depth:.46,rope:.0065}`
- **门禁**：`AiBA.Tests.Presentation.ULook01ParityCheck.Run` → `artifacts/g2-ulook01/g2-run.txt`（EditMode PASS ≠ 体验 1:1 ≠ G4）
- **证据**：`artifacts/u-look-01/` Unity 全套 720×1280；Web indoor/theater 已配；castle/flower Web 截图因 headless 切馆挂起未齐（见 `WEB-STILLS.txt`）
- **未做**：U-COLOR-01 / U-FX-01 改码 / U-VENUE-LUNAR 转制；未回滚 HOOP/LIGHTSHOW
- **复核**：交 Marvis；实现人未自签体验/G4
