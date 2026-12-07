# MARVIS-QA · 收件箱巡检 + batch03 体验判定（2026-12-07）

> 范围：大包 D 独占范围（`docs/migration/MARVIS-*`、`artifacts/marvis-qa/**`、`IOS-G5-TASKS-AND-COMMITS.zh-CN.md` 体验判定栏）

## 1. 巡检结论：无新任务、无新派单

| 载体 | 读取结果 | 判定 |
|------|----------|------|
| `docs/TASKS-FOR-MARVIS.md`（414 行） | 仍为 Wave 9 执纪 P0 + Day-2 深度质检 10 项既有队列（MARVIS-16/20–29），进度标注未新增包号 | 无新增任务大包 |
| `docs/migration/TEAM-BULLETIN-BOARD.zh-CN.md`（103 行） | 内容为既有复核同步记录，无新派单条目 | 无新派单 |

未做无依据签收。以下工作均落在既有大包 D 范围内，不涉及新任务认领。

## 2. 本轮取证：batch03（13 张原始帧 + 3 张裁剪图）

驱动：`scripts/ios-sim-tap-qa.sh`，设备 iPhone 17 Pro Max 模拟器，`1.0.25 / build 35`，视口 1320×2868，全程串行点按。

- 证据目录：`artifacts/marvis-qa/batch03/`
- 结构化清单：`artifacts/marvis-qa/batch03/batch03-checks.json`
- 逐页判定：`artifacts/marvis-qa/batch03/VERIFY-LOG.md`

### 已通过
- 模式卡切换（02）、选择难度页三档齐备（03）、赛前更衣室（05）、局内 HUD 与右侧工具键齐备（09）
- 球馆选择页实测 **7 张球场卡片**，符合 0.5 七大主打球场约束，未出现第八场地（06）
- 选场生效：08 显示「赛场 COURT：月球陨石坑」

### 未通过 / 未取证
- 01 主菜单仍带 Web 原版不存在的版本号文本 `v1.0.25 (35)`
- 04 新秀档点按未生效（与 03 像素差仅 0.071%，08 重进难度页仍显示全明星选中）
- 07 左上角返回未命中（与 06 差 0.026%，仍在球馆页；改由底部「返回难度」完成）
- 暂停面板、暂停内设置子面板、结算页：三次点按均未触发 `GAME PAUSED`，按同类失败上限 2 次规则停止，不签收

暂停键理论坐标由 `WebParityHudRenderer.cs:294-320` 换算为 (0.926, 0.223)，实测不响应；源码中 `onPause == null` 时该键不绘制，`commandAdapter == null` 是首要嫌疑，需 AGY 侧确认运行时是否注入 adapter。

## 3. 载体缺失（需主控处理）

`IOS-G5-TASKS-AND-COMMITS.zh-CN.md` 在仓库根与 `docs/` 下均不存在，仅存 `artifacts/*/docs/migration/IOS-G5-INTEGRATION.zh-CN.md` 副本。两栏体验判定**当前没有可签署载体**，本轮以 `artifacts/marvis-qa/batch03/VERIFY-LOG.md` 暂记，待载体建立后据实回填，不做替代创建。

## 4. 待拍板

1. 暂停键在模拟器路径下不响应：是否由 AGY 确认 `commandAdapter` 注入条件，或提供暂停触发替代入口（调试快捷键/URL scheme）。
2. 结算页取帧需要完整打完一局：是否允许用最低难度 + 脚本连续投篮的方式跑完整局，或改用编辑器内 PlayMode 结算快照补充。
3. `IOS-G5-TASKS-AND-COMMITS.zh-CN.md` 是否需要由我按既有格式建立空壳载体。
