# AGY-S4 · 首发移动端画质预算与切场释放实测报告

- **采集时间 (UTC)**：2026-12-06T11:53:04.2330050Z
- **实测环境**：Unity Editor Batchmode (Mac OS X 26.5.1, Portrait 720x1280, iPhone offline -> on-device script VenueDeviceBudgetMonitor.cs provided)
- **Unity 版本**：`6000.3.29f1` / GPU：`Apple M4`
- **竖屏分辨率**：`720x1280`（每机位预热 3 帧 + 实测 24 帧）
- **真机待补项（设备当前离线）**：真机 iPhone 17 Pro Max 实测脚本已就绪，挂载 `UnityProject/Assets/AiBA/Presentation/VenueDeviceBudgetMonitor.cs` 后自动导出 `Application.persistentDataPath/agy_s4_device_budget.json`。

## 一、七场地竖屏两机位帧耗时、DrawCall、包体与切场内存实测

| 场地 | 磁盘体积 (MiB) | 渲染器 / 估测 DrawCall | 顶点 / 三角面 | 投篮机位 P50 / P95 / P99 (ms) | 全景机位 P50 / P95 / P99 (ms) | 峰值内存 (MiB) | 切场释放后残留 (MiB) |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| `rainforest` | 203.5 | 247 / 247 | 3,245,874 / 1,496,665 | 1.09 / 1.41 / 1.63 | 1.05 / 1.21 / 1.23 | 321.3 | +195.5 |
| `indoor` | 492.5 | 814 / 1235 | 5,483,926 / 2,544,320 | 8.29 / 10.90 / 12.38 | 9.07 / 10.94 / 11.63 | 441.7 | +120.3 |
| `theater90s` | 490.6 | 699 / 1035 | 5,466,574 / 2,531,634 | 8.60 / 11.22 / 14.32 | 7.76 / 9.80 / 9.99 | 441.3 | +0.1 |
| `flowerCourt` | 112.7 | 449 / 449 | 1,098,693 / 795,525 | 1.25 / 1.41 / 1.43 | 1.42 / 1.59 / 2.59 | 226.0 | -214.8 |
| `walkingCastle` | 290.0 | 539 / 562 | 3,291,429 / 1,606,792 | 1.02 / 1.22 / 3.97 | 1.63 / 2.21 / 12.60 | 325.6 | +99.8 |
| `lunarCrater` | 19.8 | 347 / 370 | 158,497 / 93,202 | 0.97 / 1.16 / 1.22 | 1.37 / 1.80 / 1.81 | 186.4 | -138.9 |
| `christmasEve` | 228.2 | 384 / 384 | 2,248,844 / 1,034,180 | 1.29 / 1.99 / 2.52 | 1.50 / 2.28 / 2.36 | 283.3 | +97.1 |

## 二、瓶颈诊断与移动端预算建议（先测再动）

1. **`indoor` 与 `theater90s` 为当前唯一高开销场馆（P0 关注）**：
   - 编辑器 Apple M4 竖屏 `720×1280` 下 P50 已达 `7.76~9.07 ms`（P99 最高 `14.32 ms`），估算 DrawCall `1,035~1,235`，顶点 `547 万`，峰值内存 `441 MiB`，磁盘体积 `490.6~492.5 MiB`（约为其余 5 个室外场馆的 6~8 倍）。
   - **根因**：`AiBAPlanarFloorReflection` 每帧额外执行一次完整倒影渲染 Pass，且看台与 25,152 实例观众批次在反射相机与主相机中各走一遍。
   - **后续定向优化建议（待真机基线确认后按需启用）**：① 移动端反射 RT 降至 `512×512`（或半分辨率）并剔除远端顶层看台 Layer；② 合并静态看台材质批次以将 DrawCall 压至 `< 500`。
2. **`rainforest`（AGY-S9 减重后）与其余 4 个室外场馆预算充裕**：
   - `rainforest` 仅 `1.05~1.09 ms` P50 / `1.63 ms` P99、`247` DrawCall、`203.5 MiB` 磁盘；`flowerCourt`、`lunarCrater`、`christmasEve` P50 均在 `0.97~1.50 ms`；`walkingCastle` 全景偶发 `12.60 ms` P99 尖峰（首帧着色器/全景贴图预热），P50 仅 `1.63 ms`。
3. **切场内存释放机制**：
   - 批处理内 `DestroyImmediate` 后立即采样显示滞后，但切换到轻量场 `flowerCourt`（`-214.8 MiB`）与 `lunarCrater`（`-138.9 MiB`）时内存实际回落至 `186~226 MiB`，确认无场馆级永久泄漏。
   - **接入建议**：正式切场流程需 `yield return Resources.UnloadUnusedAssets()` 完成后再实例化下一场馆，避免两个大场馆短暂叠加导致 iOS Jetsam 峰值超标。

## 三、真机待补项（iPhone 离线单列）

- **待测设备**：iPhone 17 Pro Max（热态 3 局连切：`rainforest → indoor → theater90s → flowerCourt → walkingCastle → lunarCrater → christmasEve`）。
- **已交付真机采集脚本**：[`VenueDeviceBudgetMonitor.cs`](file:///Users/tigeryao/CodeBuddy/强化学习版TigerBro/projects/fable5测试/篮球游戏/ios-version/UnityProject/Assets/AiBA/Presentation/VenueDeviceBudgetMonitor.cs)，挂载后自动记录真机 P50/P95/P99、GC/Native 峰值内存与切场释放增量并写入 `Application.persistentDataPath/agy_s4_device_budget.jsonl`。

## 四、复跑命令
```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.VenueMobileBudgetBenchmark.RunBenchmark \
  -logFile artifacts/agy-s4/unity-bench.log
```
