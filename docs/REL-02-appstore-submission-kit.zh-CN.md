# REL-02 aiBA iOS TestFlight 外测与 App Store 提审物料包

- **目标版本**：`1.0.0 (13)`（基于冻结网页 `v2.49.16` SHA `71d350909d13859c5ad2626d4e6cedce5ad33c3c` 全量 1:1 复刻 + iOS 原生增强）
- **引擎与渲染**：Unity `6000.3.29f1`（Built-in Render Pipeline / iOS Metal）
- **导出工程**：`UnityProject/Builds/iOS/Unity-iPhone.xcodeproj`

---

## 一、核心交付与合规清单

| 物料项 | 路径 / 状态 | 说明 |
| :--- | :--- | :--- |
| **1024×1024 App Icon** | `UnityProject/Assets/AiBA/Content/AppIcon_1024.png` | 无透明通道（Alpha=255），满足 App Store Connect 要求 |
| **Apple Privacy Manifest** | `UnityProject/Assets/Plugins/iOS/PrivacyInfo.xcprivacy` | 声明 `NSPrivacyTracking=false`、无第三方追踪，`UserDefaults (CA92.1)` 与 `FileTimestamp (C617.1)` |
| **原生 iOS 插件** | `AibaPoseCamera.mm`、`AibaReplayWriter.mm`、`AibaHaptics.mm` | 相机体感（Apple Vision）、精彩回放导出、原生 `UIImpactFeedbackGenerator` / `UINotificationFeedbackGenerator` 触觉反馈 |
| **权限文案（Info.plist）** | Camera / Motion / Photo Library | 相机用于体感投篮追踪；陀螺仪用于全景 360° 投篮；相册用于保存精彩集锦 |
| **自动化压测报告** | `docs/QA-02-soak-benchmark-report.zh-CN.md` | 15/15 球场双轮切换零泄漏 + 3 局连续 60Hz 压测 + 480 人 GPU Instancing |

---

## 二、App Store 商店文案（中英双语）

### 中文（zh-Hans）
- **名称**：aiBA 篮球：全明星三分与绝杀时刻
- **副标题**：15 座梦幻球场 · 7 大竞技玩法 · 体感与陀螺仪投篮
- **版本更新说明（v1.0.0）**：
  - 完整上线 7 大篮球投篮玩法：经典架次挑战、极速 100 分、经典三分大赛（70 秒五点 25 球）、自由练习、百分大战（vs AI 先到 100 分 + 10 分超远机会）、绝杀时刻（5v5 压哨绝杀）与全景投篮（支持 iPhone CoreMotion 陀螺仪绕三分线走位）。
  - 15 座特色球场全量开放：室内经典、90s 复古剧院、洛杉矶海崖、东京摩天楼顶夜场、湘南海岸、罪城海滩、月球陨石坑（1/6G 低重力）、京都雨巷、极光冰湖、西班牙老街、罪城街区、天山鲜花草甸、哈尔的移动城堡、热带雨林与圣诞雪松平安夜。
  - 33 名可切换球员与吉祥物（含 11 名写实蒙皮球星、17 名经典/WNBA 球星及左手镜像、5 名封面传奇）+ 360° 更衣室球鞋护具定制 + 480 人 GPU 实例化欢呼观众席 + 原生 iOS 触觉震动与精彩回放分享。

### English (en-US)
- **Name**: aiBA Basketball: All-Star 3PT & Last Shot
- **Subtitle**: 15 Iconic Courts · 7 Modes · Motion & Gyro Shooting
- **Release Notes (v1.0.0)**:
  - All 7 shooting modes: Rack Rush Classic, Speed 100, 3PT Contest (70s / 5 spots / Money Rack), Free Practice, Percent Battle vs AI, The Last Shot (5v5 buzzer-beater), and Panoramic 360° (with iOS CoreMotion Gyro).
  - All 15 handcrafted venues: Indoor Arena, 90s Retro Theater, LA Coastal Cliff, Tokyo Rooftop Night, Shonan Coast, Vice Beach Sunset, Lunar Crater (1/6G low gravity), Kyoto Rain Alley, Arctic Aurora, Spanish Old Quarter, Vice City Street, Tianshan Meadow, Walking Castle, Tropical Rainforest, and Redwood Christmas Eve.
  - 33 playable stars & mascots (including left-handed mirror), 360° Locker Room, 480-seat GPU-Instanced cheering crowd, native iOS Haptics, and instant highlight replay sharing.

---

## 三、提审截图索引（已渲染验证）

1. `artifacts/web-vs-unity/unity_indoor_top.png` — 室内经典（Lakers Showtime 紫金主场）
2. `artifacts/web-vs-unity/unity_theater90s_top.png` — 90s 复古剧院（聚光薄雾 + 平面倒影）
3. `artifacts/web-vs-unity/unity_tokyorooftop_top.png` — 东京摩天楼顶夜场（东京铁塔 + 夜景天际线）
4. `artifacts/web-vs-unity/unity_lunarcrater_top.png` — 静海月球陨石坑（地球升起 + 阿波罗登月舱）
5. `artifacts/web-vs-unity/unity_arcticsnow_top.png` — 极光雪原冰湖（双层动态极光垂帘）
6. `artifacts/web-vs-unity/unity_christmaseve_top.png` — 圣诞雪松平安夜（参天红杉 + 圣诞树彩灯）

---

## 四、发包前最终人工确认项（由 Tiger 拍板）

1. 正式排行榜是否切至线上生产环境（当前默认使用 G4 已验收的隔离榜与幂等 Outbox）。
2. 在 Xcode 中打开 `UnityProject/Builds/iOS/Unity-iPhone.xcodeproj`，选择发布证书与 Provisioning Profile，执行 `Product -> Archive -> Distribute App -> TestFlight`。
