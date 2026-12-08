# iOS 1.0.33 (43) Linear 光影独立复核

2026-12-08。渲染交付 Grok / Grok（`d1c0f5b6`、`872ac599`），交接 Marvis / Hy4（`b2463948`），构建与复核 Codex / gpt-6.2-sol。Release 源码为 `6ea06f5ecc76b7cb1dad5762a2bc4e9c2c0d942d`。Unity 导出与 Xcode Release arm64 构建通过。装入无头 iPhone 17 Pro Max 模拟器（iOS 26.5）后，`Info.plist`、`UnityFramework` 哈希与本轮新产物一致，首页实拍版号为 `v1.0.33 (43)`。

## 光比与材质

固定室内球馆、23 号、经典投篮机、左翼 45°、首投前，以冻结 Web `71d3509`、42 号和 43 号三方并排复核。Web 与 iOS 的构图不同，截图数值用于复核亮度分布并辅助目视检查。两版 iOS 的镜头、点位、剩余时间近似一致（42 为 26.5 秒，43 为 26.4 秒）。[三方实拍](evidence/build-43/linear-web-42-43.jpg)

| 全画面指标 | 冻结 Web | iOS 42 | iOS 43 |
| --- | ---: | ---: | ---: |
| 亮度中位数（Y，0–255） | 120.40 | 24.53 | 66.62 |
| Y ≤ 3 | 2.806% | 35.246% | 1.279% |
| Y ≥ 250 | 0.000% | 0.193% | 0.050% |

**极端明暗改善，1:1 光比签收退回。** 43 号的看台人物可辨，近景脚下大片过曝消退。对照 Web，43 的看台冷蓝偏亮，原版的暖色浅枫木和可见倒影在 iOS 表现为偏暗棕地板和明显更弱的反射。先做同机位、同场次的 Filmic 色空间 A/B，再调整地板和看台相对亮度。以原版枫木色、反射和看台层次分别作为验收点。

Marvis 的 Filmic 草稿留作单独 A/B。`AiBAFilmicGrade.shader` 的组合 pass 仍把 `baseCol` 和 `blurSample` 统一做 `pow(x, 2.2)` 后再进入 ACES。Linear 相机缓冲的输入色空间、渲染目标格式和最终输出转换要成组核对。草稿同时有三个 C# 文件的调参，先隔离 shader 变量重录同条件画面。

## 24 秒牌与粒子观察

- **24 秒数字朝向通过已测机位。** 左翼 45° 以 23 号、右翼 45° 以 30 号入场，均读到同一个篮板钟正向 `24`。两侧边线钟的主数字也能读到 `24`，仍有红色横纹，小字较难辨认。右翼转播机位另见吊屏的 `LAKERS` 水平镜像，场地屏显复刻仍待收口。[原图局部](evidence/build-43/shot-clocks.jpg)

白色菱形按 Tiger 决定跳过，冻结 Web 看台也可见同形高光。本轮 6 张室内原图的上半屏高饱和紫色计数均为 0（沿用 42 号阈值 `R>220, G<35, B>190`）。

## 运行证据

本机目录 `/private/tmp/aiba-linear-build43/`。XCUITest 用正式入口、真实点按与蓄力，全程静音。左翼录屏 `sim/left/real-taps.mp4`（66.57 秒），右翼录屏 `sim/right/real-taps.mp4`（56.64 秒）。版本实拍 `sim/left/01_home.png`，看台、出手及多机位原图在对应录屏目录。构建日志为 `unity.log`、`xcode.log`，安装校验见 `sim/installed-sha256.txt`，截图统计见 `linear-web-42-43.json` 和 `magenta-check.json`。结论覆盖室内投篮机的上述模拟器路径。
