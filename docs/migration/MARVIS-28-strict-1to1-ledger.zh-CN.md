# MARVIS-28 · 32 项严格 1:1 进度总账更新

- **执行**：Marvis（只读审计）
- **基线**：`g5-full-migration` @ `becf6a92`
- **结论**：**严格 1:1 = 3/32**（与 `artifacts/marvis/MARVIS-13/board-2026-12-07.md` 一致，**未虚增**）；含「原生替代合规」口径 = 6/32

## 1. 口径定义（沿用 MARVIS-13 基准）

- 基准表：`docs/migration/AIBA-1TO1-MIGRATION-AUDIT.zh-CN.md` 的 F01–F32 共 32 行。
- **严格通过** = 代码在 + 接线在（运行时可达）+ 行为与 Web 冻结版 `71d3509` 一致，三条同时满足且**有非 Editor 强推的证据**。
- **原生替代** = iOS 因平台限制换实现（如相机/触控/回放），实现等价且行为对齐，单列不计入严格。

## 2. 本轮增量核对（2026-12-07 Day-2 下半场）

| 任务 | 结论 | 是否提升严格计数 |
| --- | --- | --- |
| MARVIS-20 比例/踝/手 | NEEDS FIX（P1×3） | ✗ |
| MARVIS-21 甜区/计分边界 | NEEDS FIX（P1×2，25 vs 27） | ✗ |
| MARVIS-22 音频 V3 | 运行时干净、C2 未接线（P0） | ✗ |
| MARVIS-23 暂停冻结 | P0 `HeroVenueLightingMatcher` 不冻结 | ✗ |
| MARVIS-24 移动端预算 | 基准不含新特效、无画质分级 | ✗ |
| MARVIS-25 包体 | `Resources` 1841 MiB 全量打包 | ✗ |
| MARVIS-26 元数据 | 无 33 包、CHANGELOG 脱节 | ✗ |
| MARVIS-27 放行终审 | 🔴 红灯 | ✗ |

**此外**：`7490a2e5`（MARVIS-14/15 修复）、`d3218a9c`（GRK-18 地板光泽）、`b849ec2c`（GRK-19 场边道具）三项提交均**未经复检且未进入任何构建**（最新成品仍 12-06 23:12 / 1.0.22 (32)），按「代码在 + 接线在 + 行为一致 + 非 Editor 强推证据」口径**全部不得加分**。

## 3. 总账（32 项）

| 口径 | 数量 | 明细 |
| --- | ---: | --- |
| **严格 1:1 通过** | **3 / 32** | F19、F20、F32 |
| 原生替代合规（另计） | 3 / 32 | F06、F24（★）、F28（★） |
| 合计可信 | 6 / 32（18.8%） | — |
| 明确不通过（NEEDS FIX / 未接线 / 无证据） | 26 / 32 | 其余全部 |
| 虚高口径风险项 | F24 / F28 | 只能算原生替代，**不得并入严格 32** |

## 4. 阻塞项（决定天花板）

1. **运行时接线缺失族**：城堡奇观（MARVIS-18 P0）、月球演进 `ApplyScoreProgression`（MARVIS-19 P0）、音频引擎 V3（MARVIS-22 C2）、`ArenaShowFeedbackController`（MARVIS-16 P1）—— 四处「代码写了但没人调用」，是严格口径最大的分母漏损。
2. **量纲/规则不对齐族**：三分赛 25 vs 27 球、RANK 4 档 vs 五维七档（MARVIS-12 D2）、球径视觉/物理不同步。
3. **证据通道缺失**：本通道无 Play Mode（Unity 三次启动均未进）、无真机截图/录屏 → 所有「行为一致性」判据无法闭合，这是严格计数长期停在 3 的结构性原因。

## 5. 结论

**严格 1:1 = 3/32 保持不变**；本轮 8 项审计未产生任何新的严格通过项，也未发现既有 3 项被破坏。任何把 6/32 或「24/24 已完成」写成达成率的表述属虚高，应统一表述为「严格 3/32，原生替代 3/32」。

## 6. 复现

```bash
cd /Users/tigeryao/CodeBuddy/强化学习版TigerBro/projects/fable5测试/篮球游戏/ios-version
cat artifacts/marvis/MARVIS-13/board-2026-12-07.md | head -20
sed -n '1,40p' docs/migration/AIBA-1TO1-MIGRATION-AUDIT.zh-CN.md
git log --oneline -6     # becf6a92 … b849ec2c
```
