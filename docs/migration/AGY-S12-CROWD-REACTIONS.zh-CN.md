# AGY-S12 · 观众动态反应实测与切场回归报告

- **采集时间 (UTC)**：2026-12-06T13:20:36.2767890Z
- **核心组件**：`UnityProject/Assets/AiBA/Presentation/VenueCrowdReactionController.cs`（已接入 `IndoorArenaAtmosphere.cs`）
- **绑定观众批次数**：`theater90s` = `71` 批次 / `indoor` = `71` 批次（**0 新增 DrawCall**）
- **命中欢呼 (`TriggerMake`) 峰值抬升**：`+237.8mm`（分层人浪 + 拉伸）
- **打铁叹息 (`TriggerMiss`) 峰值下沉**：`-76.7mm`（肩部下沉 + 横向摇头）
- **暂停冻结 (`SetPaused(true)`) 漂移**：`0.000mm`（PASS）
- **切场/重开复位 (`ResetOnSwitch()`) 归位误差**：`0.000mm`（PASS）
- **48 帧动态录像**：`artifacts/agy-s12/crowd_reaction_demo.mp4`

