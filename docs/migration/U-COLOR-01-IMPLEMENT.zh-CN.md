# U-COLOR-01 落地说明（实现人笔记，非 G4）

- G1：`docs/migration/G1-TRUTH-U-COLOR-01.zh-CN.md`
- 唯一 grade 写入：`AiBAFilmicGrade.ApplyVenuePreset` = Web `grade.js` LOOKS(+modernLook) 且 **exposure × 0.94**（`core.js` toneMappingExposure）。
- GRK-05 `FlagshipLightingCalibrationProfile.ApplyToGrade` 改为再调 `ApplyVenuePreset`，Profile 灯强对齐 `environments.js`，去掉美化偏置。
- `VenuePresetManager`：七馆 key/fill（及室内/剧场雾背景）对齐 Web；`Theater90sVolumetricRig` 不再抬 grain。
- 门禁：`UColor01ParityCheck` → `artifacts/g2-ucolor01/g2-run.txt`
- 对比图：`artifacts/u-color-01/`（Unity 勿 `-nographics`）
- **体验判定：待复核**；实现人未自签 G4。
