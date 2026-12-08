# iOS 1.0.32 (42) 三路合体验收

2026-12-08。复核 Codex / gpt-6.2-sol。Grok `14a77c7f`、Marvis `10d466bb`、Codex `c1ac8af1`。实际构建源码 `7da5441deb491736b554d8227c2c05d01f38059d`。Unity Release 导出和 Xcode arm64 模拟器构建通过。新导出目录和 DerivedData 均位于 `/private/tmp/aiba-wave2-build42/`。安装后的 Info.plist 与 UnityFramework SHA-256 逐字节核对一致，首页画面和版号 OCR 均读到 `v1.0.32 (42)`。

iPhone 17 Pro Max 模拟器，iOS 26.5，全程无界面启动模拟器，XCUITest 触发真实点按和蓄力。使用 `simctl io recordVideo` 录屏，Chrome 静音跑冻结 Web `71d3509`，统一纵横比。证据路径均相对上述目录。

| 验收项 | 结果 | 现场证据或复现 |
| --- | --- | --- |
| 首页全屏视频与半透明卡片 | 通过 | `sim/home-a.png` 与 `sim/home-b.png` 的卡片内、底边背景在不同时间均可见，卡片内采样区域变化像素占 61.0%，底边占 23.5%。`web-ios-home.png` 并排对照。自由练习卡已移除，绝杀活动卡全宽。 |
| 昵称确认收起 | 当次通过，重启退回 | 点「上场」后栏平滑收起。终止并重启，已确认的 `TigerBro` 栏又出现。复现见 `sim/rack/03_nickname_folded.png` 与 `sim/direct/01_relaunch_nickname.png`。 |
| 首页五条直接入口 | 通过采样 | 百分大战、三分大赛、绝杀、全景直接到玩法，投篮机先到五点选择。五条入口采样均无随机对手、装备工坊及对战加载页。录屏 `sim/direct/real-taps.mp4`，主要入口帧 `direct-contact-sheet.jpg`。 |
| 首页设置中的选人旁路 | 退回 | 通过设置选择球员，老黄编号确为 #23。按「确认上场」进旧难度页，装备工坊入口仍能看到。`sim/rack/05_jersey23.png`、`sim/rack/06_after_confirm.png`。 |
| 局内额外 HUD | 退回 | 投篮机和百分大战右侧仍显示 `3P` 与声音文字键，百分大战仍显示 `VS` 黑盒和「切换点位」，投篮机仍显示冗余点位标签。见 `web-ios-live.png` 与 `sim/direct/02_percent_battle.png`。五点选择后的左翼透传生效，规则首关显示 10 分，选位页文案仍列 20/30/42/56/72。 |
| 暂停热区与四个矢量图标 | 通过 | 投篮机正常点按、百分大战右缘坐标 (0.972, 0.156) 均打开暂停。投篮机暂停与等待 2.2 秒后的进度一致，继续键能恢复比赛。正常比例检查继续、设置、重开、返回四个图标，四个皆可辨认，0 个空心方框。见 `web-ios-pause.png` 和 `sim/direct/03_battle_pause_edge.png`。 |
| 紫方片复现路径 | 通过已测范围 | 室内左翼在球员跟随和第一人称各出手一次，`sim/particles/real-taps.mp4` 从 15 秒起连续 11 秒以 5 fps 检查，55 帧上半屏高饱和紫色像素均为 0。独立采集的五张原图结果同为 0。`41-42-particles.png` 为 41/42 对照，`magenta-check.json` 为计数。室内仍可见浅色粒子。其余馆和热手连中特效待扩测。 |

本轮 Marvis UI 总体退回，具体为昵称重启、选人旁路、局内额外 HUD 及晋级文案。暂停图标与热区、首页全屏及五个直接入口已在候选中取证。粒子结论覆盖旧版已复现的室内问题。音频与灯光美术的正式签收不在本轮取证范围。
