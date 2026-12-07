# QD-09 / QD-13 夜间冲刺交付报告（2026-12-06）

- **Agent / Model**：QoderCN / Qoder
- **状态**：已交付（代码 + 编辑器实拍证据）；真机 Play Mode 画面待设备上线后补拍
- **提交**：
  - QD-13 · [`188ac28f`](../../UnityProject/Assets/AiBA/Runtime/BasketballFactory.cs) `feat(qd-13): normalize gameplay basketballs to 0.2496 m and deepen leather relief`
  - QD-09 · [`37fcd6e1`](../../UnityProject/Assets/AiBA/Presentation/BallRackStockVisual.cs) `feat(qd-09): mount the steel five-ball rack in the device gym and clear the passer`
  - 总表回填 `ff3a2153`
- **与 22:14 审计快照的关系**：`docs/migration/AIBA-1TO1-MIGRATION-AUDIT.zh-CN.md` 生成于 22:14:44，早于本批提交（22:54:00 / 22:54:10）约 40 分钟，其「QD-09/13 在 docs/ 无独立报告」反映的是提交前快照；本文件即为补交的具名报告，复查请以 `g5-full-migration` HEAD（含 `19e1bc83` 及其父提交）为准。

## 一、QD-09 · 钢管五球架替换灰砖占位 + 助理净空

**问题**：真机 `TrainingGym` 场景里球架仍是 `RackFrame` 灰砖方块，助理 `#10` 与球架穿插。

**实现**（运行期替换，不动场景 YAML）：

| 项 | 位置 | 内容 |
| --- | --- | --- |
| 运行期替换 | `BallRackStockVisual.Awake → InstallRackGeometry()` | 移除 `RackFrame`，由 `CurryPreviewRackGeometry.ReplaceFrame` 生成钢管五球架 `RackGeometry`（单网格 7 子材质：支脚、双导轨、缓冲、五槽隔垫） |
| 球架球归位 | 同上 | 5 颗库存球按 `CurryPreviewRackGeometry.SlotLocal(i)` 落槽 |
| 挂载位姿 | `TrainingGymConfig.RackMount` | 对齐 Web `props.js placeRacks`：身侧 `0.80 m`、身后 `0.27 m`、根高 `0.45 m`、本地 +X 指向篮筐；`TrainingGymSpotSynchronizer` 与 `TrainingGymCameraRig` 共用同一 Runtime 公式 |
| 助理净空 | `BallRackStockVisual.InstallRackGeometry` | 助理固定于球架外侧本地 `(0.26, -0.45, -0.56)`、yaw `10°` |

**净空验证**：按 mixamo `Foot`/`ToeBase` 骨骼在球架本地空间实测，脚趾骨距球架背面 **+0.07 m**（非包围盒估算；助理为单一 SkinnedMeshRenderer，无独立脚部 Renderer）。

**证据**（本轮已随本报告提交，可直接在仓库查看）：

| 视角 | 文件 |
| --- | --- |
| 正面 | [evidence/qd-sprint/01_rack_front.jpg](evidence/qd-sprint/01_rack_front.jpg) |
| 助理侧视 | [evidence/qd-sprint/02_rack_assistant_side.jpg](evidence/qd-sprint/02_rack_assistant_side.jpg) |
| 俯视净空 | [evidence/qd-sprint/03_rack_top_clearance.jpg](evidence/qd-sprint/03_rack_top_clearance.jpg) |

**边界**：广告面仍用默认深蓝材质；未做真机 Play Mode 截图。

**复跑**（需 GPU，勿加 `-nographics`）：

```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Tests.Presentation.Editor.Qd09RackIntegrationCapture.Capture
```

## 二、QD-13 · 比赛篮球统一 0.2496 m 与皮革/沟槽

**基准**：`AGY-S11` → Web `tripo-avatar.js:76` `BALL_R .16 × BALL_VIS .78 × 2 = 0.2496 m`（半径 `0.1248 m`）。

**实现**（`BasketballFactory.cs`）：

- `VisualDiameter = 0.2496f`、`VisualRadius = 0.1248f`；`UpgradeSceneBalls` 把场景 8 颗球（手持 / 飞行 / 球架 5 颗 / 备用）的视觉 `localScale` 统一到 `0.2496`。
- 皮革颗粒 `_BumpScale` `0.75 → 0.95`；Spalding 沟槽加深加宽：深度 `0.55 → 0.68`，内外径 `1.2/2.7 → 1.3/2.9`（外沿 `1.6` 宽 falloff 到 `0.32`）；缝线底色加深至 `(0.055, 0.045, 0.040)`。
- `BallRackStockVisual` 默认材质改取 `BasketballFactory.SharedMaterial`，修复 `Awake` 早于场景升级时球架球回退到无纹理皮革的问题。

**验证**：批量日志实测 8 颗球世界中径均为 `0.2496 m`（偏差 `+0.0 mm`）。

**刻意不变**：物理碰撞半径仍为 `0.32 m`（QD-13 任务约定「不改物理」；与视觉 0.2496 属于两套口径，Marvis 第二轮指出的 0.320 / 0.2496 差异是预期行为，不是回归）；角色、场地比例、球架动画、投篮动作均未改。金钱球（money ball）仍为三色平铺材质。

**证据**：

| 状态 | 文件 |
| --- | --- |
| 手持特写 | [evidence/qd-sprint/01_held_closeup.jpg](evidence/qd-sprint/01_held_closeup.jpg) |
| 飞行特写 | [evidence/qd-sprint/02_flight_closeup.jpg](evidence/qd-sprint/02_flight_closeup.jpg) |
| 球架 5 球一排 | [evidence/qd-sprint/03_rack_balls_row.jpg](evidence/qd-sprint/03_rack_balls_row.jpg) |

**复跑**：

```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Tests.Presentation.Editor.Qd13BasketballScaleCapture.Capture
```

## 三、待补项

1. 真机 Play Mode 截图（iPhone 当前离线）：球架外观、助理站位净空、三状态球径外观。
2. 金钱球三色平铺材质是否保留（表现层，AGY 口径）。
