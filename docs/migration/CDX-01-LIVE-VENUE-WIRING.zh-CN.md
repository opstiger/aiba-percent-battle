# CDX-01 · 正式比赛场馆动态接线

日期：2026-12-07。Agent: Codex / Model: gpt-6.1-sol。接单基线 `becf6a92`，Web `71d3509` / `v2.49.16`。AGY 负责 1.0.23 (33) 集成打包，本项没有装机或改版本号。

## 已完成的代码与规则检查

- `VenuePresetManager` 在真实城堡 A+ 根节点挂载唯一 `WalkingCastleAtmosphereController`，绑定 26 个云节点、8 个腿部关节；加入比赛暂停、菜单停止与新局归零。保留已有链网控制器，不创建第二份代理。
- `TrainingGymRackRushDriver` 通过 Bootstrap 接口同步场馆进度，保持程序集依赖方向。在真实出手结算、终场、Start/Retry、回菜单和推进时钟时更新。
- `VenueRunProgress` 按冻结 `environments.js:getEnvironmentProgress()` 区分模式：百分大战双方最高分/100；经典投篮机按六关时长；特定场地竞速按总分/100；三分赛按比分及计时/27 球推进；月球等自由模式按总分/24。圣诞自由练习保持 0，不能错误统一成命中率。
- 月球着陆器读取实际命中数，保留编辑器原有进度代理兼容入口。新局清空已积累的奇观状态，避免只清零目标值却残留日食或任务。
- 不在场馆同步的每帧路径搜索对象或创建数组；太阳灯在切场时缓存。

`LiveVenueProgressCheck` 使用正式训练馆场景和正式会话/命令驱动，EditMode 批处理 EXIT=0：

| 检查 | 基线 | 修复后 |
| --- | --- | --- |
| 月球实际连续命中三球 | makes=3，target=0 | makes=3，target=0.1250 |
| 圣诞经典模式推进15秒 | 无运行时进度源 | target=0.0833（0.5/6），暂停不增长 |
| 新局进度 | 无完整接线 | target=0 |
| 城堡动态组件 | 缺失 | 26云 / 8关节；暂停时间冻结；重置时钟归零 |

本机日志：`/private/tmp/aiba-cdx01-baseline.log` 与 `/private/tmp/aiba-cdx01-final.log`。截图：`artifacts/cdx-01/before/`、`after/`；Web 对照条 `artifacts/cdx-01/web-unity-cam0.jpg` 使用现有冻结参照与 manifest 的 cam0 / FOV 50 / 1280×720。基线初拍机位不同，只作断链诊断，不用于量化前后画质提升。

## 画面结论与未通过项

**代码接线与 EditMode 行为检查通过；视觉1:1和真机验收尚未通过。** 同机位对照已亲自查看：城堡云层形状、篮板和地板受光仍不同；月球地表明显更白、篮板偏暗，并出现额外圆形天体/装饰物。参考是既有 Web 抽取图，场馆处于不同动态时刻，因此不能以此计算像素级完成度；仍需 AGY/质检按相同时间状态复拍。此次不修改这些场地资产。

截图由 EditMode 调用正式场景相机渲染，**不是 iPhone 实拍、不是完整 PlayMode 动画验收，也不包含 Overlay HUD**。云、腿、着陆器和日食的连续运行视频由后续 PlayMode/33号包复核。

## 新发现的共享构建阻塞

复跑前发现 TT-04 未提交检查文件存在6处 `System.Random` / `UnityEngine.Random` 歧义和1处 `IReadOnlyList.Length`；TT-09 未提交工具存在2处通过实例访问静态 `AudioListener.volume`。已在共享工作区做最小修复恢复编译，**这些 Muse 文件仍由其负责人提交，未夹带进本项提交**。请 AGY/Muse 复核并一并保存当前修复；不要覆盖回原错误版本。

## 后续队列

CDX-02（物理与完整三分淘汰赛）、CDX-03～08仍未完成；本报告不把接线修复算作整场馆1:1完成，也不把整个主力队列标为完成。
