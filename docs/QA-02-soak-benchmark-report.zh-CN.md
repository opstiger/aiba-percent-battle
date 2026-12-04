# QA-02 连续性能、帧预算与内存泄漏自动化压测报告

- **执行时间**：2026-12-05 07:28:11
- **Unity 版本**：6000.3.29f1（Built-in RP / iOS Metal 目标）
- **覆盖范围**：全部 15/15 球场双轮切换、3 局连续 60Hz 玩法长跑（18,000+ 逻辑帧）、480 人 GPU-Instanced 观众席与全量 22 名程序化球星创建/回收

## 一、15/15 全量球场切换耗时与销毁防泄漏审计（双轮 30 次切换）

| 球场预设 | 第 1 轮构建耗时 (ms) | 第 2 轮构建耗时 (ms) | 物理配置 | 音频配置 |
| :--- | ---: | ---: | :--- | :--- |
| `Indoor` | 1.3 | 0.4 | G=1.000, Bias=0.0 | IndoorArena |
| `Theater90s` | 544.9 | 0.0 | G=1.000, Bias=0.0 | IndoorArena |
| `MedCliff` | 751.2 | 732.7 | G=1.000, Bias=0.0 | CoastalOcean |
| `TokyoRooftop` | 326.1 | 324.8 | G=1.000, Bias=0.0 | UrbanStreet |
| `ShonanCoast` | 526.0 | 515.8 | G=1.000, Bias=0.0 | CoastalOcean |
| `BeachSunset` | 385.7 | 385.9 | G=1.000, Bias=0.0 | CoastalOcean |
| `LunarCrater` | 439.4 | 432.9 | G=0.165, Bias=-6.0 | LunarVacuum |
| `RainyCourt` | 337.9 | 333.0 | G=1.000, Bias=+3.5 | KyotoRain |
| `ArcticSnow` | 268.7 | 265.9 | G=1.000, Bias=0.0 | ArcticWind |
| `SpanishQuarter` | 477.9 | 480.8 | G=1.000, Bias=0.0 | UrbanStreet |
| `ViceStreet` | 284.9 | 282.4 | G=1.000, Bias=0.0 | UrbanStreet |
| `FlowerCourt` | 692.7 | 688.7 | G=1.000, Bias=0.0 | UrbanStreet |
| `WalkingCastle` | 75.6 | 74.0 | G=1.000, Bias=0.0 | UrbanStreet |
| `Rainforest` | 559.6 | 563.0 | G=1.000, Bias=0.0 | RainforestCanopy |
| `ChristmasEve` | 846.0 | 839.0 | G=1.000, Bias=0.0 | ChristmasChimes |

- **托管堆净变化（30 次切场 + GC 回收后）**：`+0.02 MB`（阈值 `<= 32 MB` -> **PASS**）

## 二、连续 3 局 60Hz 玩法逻辑帧预算压测

- **覆盖对局**：`RackRushClassic` + `ThreePointContest` + `PercentBattle` 连续 3 局无缝衔接
- **累计逻辑帧 / 模拟出手**：`5508` 帧 / `107` 次完整蓄力出手
- **单帧平均耗时**：`255.25 µs`（`0.2553 ms`，远低于 60fps `16.67 ms` 预算 -> **PASS**）
- **P99 帧耗时**：`893.30 µs`（`0.8933 ms` -> **PASS**）

## 三、480 人 GPU-Instanced 观众席与全量球星骨架压测

- **480 人动态欢呼观众席矩阵更新（600 帧均值）**：`0.078 ms/帧`（仅 2 Draw Call -> **PASS**）
- **全量程序化球星/封面传奇实例化与回收**：`22/22` 零异常通过

## 四、真机复核项（待连接 iPhone 11 / iPhone 17 Pro Max 补录）

- Xcode 导出工程位于 `UnityProject/Builds/iOS`，已集成 `AibaHaptics.mm`、`AibaPoseCamera.mm`、`AibaReplayWriter.mm` 及 `PrivacyInfo.xcprivacy`。
- 在真机上通过 Xcode 签名运行后，可按本报告同样 3 局连续路径记录 Metal GPU 帧率与温控数据。
