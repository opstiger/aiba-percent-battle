# L2 转制台账：`U-VENUE-LUNAR`（2026-12-07）

- **规则依据**：[迁移阶段金标准 v1.0](MIGRATION-GOLDEN-STANDARD.zh-CN.md) §2 L2、§10
- **对应卡片**：[DEVICE-9-CARDS](DEVICE-9-CARDS.zh-CN.md) `U-VENUE-LUNAR`
- **真源包**：[G1-TRUTH-U-FX-01-U-VENUE-LUNAR](G1-TRUTH-U-FX-01-U-VENUE-LUNAR.zh-CN.md)
- **Provenance 来源**：G1 包记录的 `scripts/parity/web-asset-provenance.sh` 结果（12 引用 / 未复用 10）。本文件不改脚本、不重跑。
- **实现闸门**：金标准 §10 — 未进台账的差异视为缺陷；进了台账但无批准人，仍视为缺陷。下列需转制项 **批准人尚空**，因此按规则仍不得开工转制或重建。§9.4：一条 P0 整局链路过 G4 之前，不合入本卡场馆改码。
- **体验判定**：待复核。本台账不是 1:1 签收。

## 一、本卡范围内的 Web 原资产（月球）

| 差异 ID | Web 行为 | iOS 实际 | 类别（引擎/成本/产品） | 影响范围 | 转制成本 | 批准人 | 复评条件 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| L2-LUNAR-01 | `assets/lunar/apollo-lander.glb`（`world-wonders.js:356` `loadLunarGlb`） | 未直用；`lunarCrater_APlus.prefab` + 程序化代理 | 成本 | U-VENUE-LUNAR 登月舱 | 待实测（未编造） | （空） | 原件转制或重建的同角度对照 + 批准人签字后才能开工 |
| L2-LUNAR-02 | `assets/lunar/jade-rabbit.glb` | 未直用 | 成本 | 玉兔 | 待实测（未编造） | （空） | 同上 |
| L2-LUNAR-03 | `assets/lunar/lunar-rover.glb` | 未直用 | 成本 | 月球车 | 待实测（未编造） | （空） | 同上 |
| L2-LUNAR-04 | `assets/lunar/space-santa.glb` | 未直用 | 成本 | 太空圣诞 | 待实测（未编造） | （空） | 同上 |
| L2-LUNAR-05 | `assets/lunar/supply-lander.glb` | 未直用 | 成本 | 补给舱 | 待实测（未编造） | （空） | 同上 |
| L2-LUNAR-06 | `assets/lunar/regolith_albedo.jpg`、`regolith_bump.jpg`（`world-wonders.js:416-419`） | G1 未记 Unity 是否已导入这两张贴图；GLB 未直用 | 成本 | 月表材质 | 待目录核对 + 实测 | （空） | 确认复用或转制对照后复评 |

L2 优先级：复用 > 转制 > 重建。走重建必须另附「原件在目标设备的实测成本」+「替代前后同角度对照图」+ 批准人，缺一项不得开工。

## 二、同一次 provenance 里、但不属于本卡写入范围的项

下列条目只做对照，**不在本卡改**，避免跨域：

| Web 引用 | G1 判定 | 说明 |
| --- | --- | --- |
| `assets/castle/forged-hoop-fittings.glb` | 需转制 | 城堡馆，非本卡 |
| `assets/christmas/coy-westie.glb` | 需转制 | 圣诞馆；现为程序化代理，不是该 GLB |
| `assets/christmas/lodge-and-sleigh.glb` | 需转制 | 圣诞馆 |
| `assets/models/passer_qingzi.glb` | 复用 | 无需本卡处理 |
| `assets/models/spectator_rig.glb` | 需转制 | 观众通用，非本卡 |
| `assets/models/spectator_sit.glb` | 复用 | 无需本卡处理 |
| `assets/models/spectator_vat.glb` | 需转制 | 观众通用，非本卡 |

## 三、与射线门禁的关系

9 关节 + 球心自动射线门禁在 `UnityProject/Assets/AiBA/Tests/Presentation/Editor/UFx01UVenueLunarParityCheck.cs`。跑法见 [G2-GATE-U-FX-01-U-VENUE-LUNAR](G2-GATE-U-FX-01-U-VENUE-LUNAR.zh-CN.md)。正式 6 机位×首投要等正式开局，不在本文件用 Editor 强推或 `SetShotProgress` 手喂。
