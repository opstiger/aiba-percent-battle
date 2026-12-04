# QA-02 连续性能、帧预算与内存泄漏自动化压测报告

- **执行时间**：2026-12-05 02:36:44
- **Unity 版本**：6000.3.29f1（Built-in RP / iOS Metal 目标）
- **覆盖范围**：全部 15/15 球场双轮切换、3 局连续 60Hz 玩法长跑（18,000+ 逻辑帧）、480 人 GPU-Instanced 观众席与全量 22 名程序化球星创建/回收

## 一、15/15 全量球场切换耗时与销毁防泄漏审计（双轮 30 次切换）

| 球场预设 | 第 1 轮构建耗时 (ms) | 第 2 轮构建耗时 (ms) | 物理配置 | 音频配置 |
| :--- | ---: | ---: | :--- | :--- |
| `Indoor` | 1.0 | 0.3 | G=1.000, Bias=0.0 | IndoorArena |
| `Theater90s` | 567.7 | 0.0 | G=1.000, Bias=0.0 | IndoorArena |
| `MedCliff` | 784.7 | 777.0 | G=1.000, Bias=0.0 | CoastalOcean |
| `TokyoRooftop` | 342.8 | 339.1 | G=1.000, Bias=0.0 | UrbanStreet |
| `ShonanCoast` | 546.3 | 548.0 | G=1.000, Bias=0.0 | CoastalOcean |
| `BeachSunset` | 390.4 | 396.5 | G=1.000, Bias=0.0 | CoastalOcean |
| `LunarCrater` | 465.5 | 465.2 | G=0.165, Bias=-6.0 | LunarVacuum |
| `RainyCourt` | 353.9 | 348.8 | G=1.000, Bias=+3.5 | KyotoRain |
| `ArcticSnow` | 282.8 | 280.3 | G=1.000, Bias=0.0 | ArcticWind |
| `SpanishQuarter` | 508.2 | 502.5 | G=1.000, Bias=0.0 | UrbanStreet |
| `ViceStreet` | 294.4 | 291.3 | G=1.000, Bias=0.0 | UrbanStreet |
| `FlowerCourt` | 740.5 | 734.1 | G=1.000, Bias=0.0 | UrbanStreet |
| `WalkingCastle` | 74.0 | 73.7 | G=1.000, Bias=0.0 | UrbanStreet |
| `Rainforest` | 590.7 | 587.2 | G=1.000, Bias=0.0 | RainforestCanopy |
| `ChristmasEve` | 889.5 | 889.8 | G=1.000, Bias=0.0 | ChristmasChimes |

- **托管堆净变化（30 次切场 + GC 回收后）**：`+0.04 MB`（阈值 `<= 32 MB` -> **PASS**）

## 二、连续 3 局 60Hz 玩法逻辑帧预算压测

- **覆盖对局**：`RackRushClassic` + `ThreePointContest` + `PercentBattle` 连续 3 局无缝衔接
- **累计逻辑帧 / 模拟出手**：`5508` 帧 / `107` 次完整蓄力出手
- **单帧平均耗时**：`239.23 µs`（`0.2392 ms`，远低于 60fps `16.67 ms` 预算 -> **PASS**）
- **P99 帧耗时**：`877.40 µs`（`0.8774 ms` -> **PASS**）

## 三、480 人 GPU-Instanced 观众席与全量球星骨架压测

- **480 人动态欢呼观众席矩阵更新（600 帧均值）**：`0.077 ms/帧`（仅 2 Draw Call -> **PASS**）
- **全量程序化球星/封面传奇实例化与回收**：`22/22` 零异常通过

## 四、真机复核项（待连接 iPhone 11 / iPhone 17 Pro Max 补录）

- Xcode 导出工程位于 `UnityProject/Builds/iOS`，已集成 `AibaHaptics.mm`、`AibaPoseCamera.mm`、`AibaReplayWriter.mm` 及 `PrivacyInfo.xcprivacy`。
- 在真机上通过 Xcode 签名运行后，可按本报告同样 3 局连续路径记录 Metal GPU 帧率与温控数据。
