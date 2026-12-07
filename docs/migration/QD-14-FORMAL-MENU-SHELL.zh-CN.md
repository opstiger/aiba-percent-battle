# QD-14 正式玻璃壳开始界面交付报告（2026-12-07）

- **Agent / Model**：QoderCN / Qoder
- **状态**：已交付（代码 + 编辑器 PlayMode 实拍证据）；真机截图待设备侧补拍
- **提交**：
  - 代码 + 证据 · [`a469c870`](../../UnityProject/Assets/AiBA/Presentation/AiBAFormalMenuController.cs) `feat(qd-14): formal glass menu shell (F04/F12/F16) with logo, 7 flagship courts and portrait evidence`
  - 总表回填见随本报告提交的 `docs/migration/IOS-G5-TASKS-AND-COMMITS.zh-CN.md`

## 一、问题

真机 `TrainingGym` 的开始界面仍是调试用 IMGUI 卡片（`DrawStartMenuCard`），与 Web 冻结版 `71d3509` 的品牌主菜单差距明显：无正式 Logo、无特色卡与快捷入口、难度只有单档、球员不可选、场馆选择是简写英文弹窗。

## 二、实现

新增独占文件 `Presentation/AiBAFormalMenuController.cs`（约 540 行，复用 `AiBAGlassUiKit` 玻璃面板/金色描边/手机安全区），`TrainingGymHudPlaceholder` 只保留一行 `formalMenu?.Draw(safeGui, scale);` 接线，原 `DrawStartMenuCard` / `DrawVenuePickerModal` / `ShortVenueName` 整体移除。

| 页面（F 编号） | 内容 |
| --- | --- |
| 主菜单（F04） | 官方品牌 Logo `Resources.Load<Texture2D>("AiBA/UI/aiba-percent-battle-logo-v3")`；信息玻璃条承载 Web 副标题 `对着空气时出手，对着篮筐时杀手` 与 `BEST {n} PTS · RUNS {n}`（`PersistenceLeaderboardBridge` 实时战绩）；特色卡 `ARCADE · RACK RUSH / 投篮机挑战` + 金色 `开始闯关 »` CTA；快捷入口 3 宫格（百分大战 / 三分大赛 / 绝杀时刻）；全景模式横条；底栏 |
| 难度页（F16） | 三档难度（金色描边高亮选中项），偏好持久化 `aiba_difficulty_v1`；PLAYER LOCKER 与 COURT 两个入口岛（COURT 显示当前中文场名） |
| 球员选择（F12） | `PlayerRosterSwitcher.Wave1Roster` 11 名 Wave-1 球员双列滚动网格 + 当前选择摘要；选中金色描边；`确认上场` 回难度页 |
| 场馆选择 | `WebParityHudRenderer.FlagshipSevenVenues` 七家旗舰球场，中文名取 `FlagshipVenueDisplayName`；`ScaleAndCrop` 缩略图；选中即应用场馆与物理后返回难度页 |

难度接线：`TrainingGymRackRushDriver` 新增 `ShotDifficulty Difficulty` 与 `SetDifficulty()`，切换时重建 `RackRushSession` 并重订阅 `SnapshotPublished` / `NoticePublished`、`SyncBalls`；`Awake` 改用缓存的 `shotSettings` + `difficulty`。

## 三、与 Web 冻结版并排证据（实拍）

采集条件：Unity 6000.3.29f1 GUI PlayMode，Game View 经 `SetCustomResolution` 固定 **720×1280**；音频全程静音（`AudioListener.volume = 0`）；跳过 `BootShotIntroController` 过场并在结束后恢复 `aiba_boot_shot_seen`；语言 ZhCN。Web 侧为冻结版 `71d3509`，430×932 @2x 移动仿真。

| 页面 | Unity 实拍 | Web 冻结版 | 并排对照 |
| --- | --- | --- | --- |
| 主菜单 | [unity_01](evidence/qd-14/unity_01_main_menu.jpg) | [web_01](evidence/qd-14/web_01_main_menu.jpg) | [compare_01](evidence/qd-14/compare_01_main_menu.jpg) |
| 难度页 | [unity_02](evidence/qd-14/unity_02_difficulty.jpg) | [web_02](evidence/qd-14/web_02_difficulty.jpg) | [compare_02](evidence/qd-14/compare_02_difficulty.jpg) |
| 球员选择 | [unity_03](evidence/qd-14/unity_03_player_locker.jpg) | [web_03](evidence/qd-14/web_03_player_locker.jpg) | [compare_03](evidence/qd-14/compare_03_player_locker.jpg) |
| 场馆选择 | [unity_04](evidence/qd-14/unity_04_venue_picker.jpg) | [web_04](evidence/qd-14/web_04_venue_picker.jpg) | [compare_04](evidence/qd-14/compare_04_venue_picker.jpg) |

四页实拍均确认：Logo 正常显示、中文无缺字方框（□）、难度三档金色描边、11 人名单完整、七家旗舰球场中文名正确。采集脚本：`Tests/Presentation/Editor/Qd14FormalMenuCapture.cs`。

## 四、复跑

`ScreenCapture` 在 `-batchmode` 下不落盘，必须 GUI 编辑器 PlayMode：

```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Tests.Presentation.Editor.Qd14FormalMenuCapture.Run
```

产物写入 `artifacts/qd-14/*.png`（本地 gitignore），四页全部 >2 KB 时退出码 0。

## 五、边界与已知差异

1. **IMGUI 近似**：玻璃/金色体系与 Web DOM/CSS 非像素级一致，版式与层级对齐，动效（入场、悬停）未复刻。
2. **场馆数量**：按任务书只上 7 家旗舰球场（Web 全量 15），非旗舰场经其他入口仍可进入。
3. **场馆缩略图**：程序化渐变+名称卡，未渲染真实 3D 缩略图；真机 3D 预览待后续。
4. **球员选择**：仅名单 + 摘要，3D 球员预览/QD-17 的 locker 场景未接线；装备/换装归 QD-16。
5. **HUD 遗留**：左上 `Sound`/`中文` 小按钮为既有 HUD，未纳入本轮改造。
6. **构建解锁**：`WebParityHudRenderer.cs` 补加 `using AiBA.Bootstrap;`（`819d60a5` 提交时缺该 using 导致 CS0246），属为他文件解锁编译的一行修复。
7. `TrainingGymHudPlaceholder.cs` 仅以「HEAD + 本任务接线」的变体 blob 提交，工作区中其他 Agent 未提交的 HUD 改动未被带入。

## 六、待补项

1. 真机（iPhone）PlayMode 竖屏实拍四页，替换当前编辑器 PlayMode 截图。
2. 主菜单特色卡如需轮播封面视频，与 NIGHT-09 `MenuCoverVideoPlayer` 素材缺口一并处理（F05 阻塞项）。
