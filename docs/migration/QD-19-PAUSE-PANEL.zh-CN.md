# QD-19 暂停菜单 1:1 复刻交付报告（2026-12-07）

- **Agent / Model**：QoderCN / Qoder
- **状态**：已交付（代码 + 编辑器 PlayMode 竖屏实拍 + Web 冻结版并排证据 + Core03 回归）
- **提交**：见随本报告提交的 `feat(qd-19): pause panel parity with web`
- **总表回填**：`docs/migration/IOS-G5-TASKS-AND-COMMITS.zh-CN.md` QD-19 行

## 一、问题

Web 冻结版 `71d3509` 的暂停页（`src/ui/pause.js` + `styles.css:245-251`）已完整成型，Unity 只有旧版 `DrawModalCard("PAUSED")`：一行比分 + Resume / Retry Run / Quit to Menu 三个玻璃按钮，缺模式标题、进度卡、快捷开关与 Web 的厚边框街机按钮风格。

Web 暂停页结构（`renderPauseMenu`）：

- `GAME PAUSED` 小字元信息 + 模式标题（百分大战 / 三分大赛 / 投篮机挑战 / 百分竞速 / 绝杀时刻 / 练习模式 / 全景投篮）；
- 进度卡：「当前进度：」+ 金色进度（battle 为 `你 X : Y 对手`，练习为「热身中」，rackrush 为分数/关卡，三分赛为分数·秒）；
- 2 列快捷开关：`视角 · {当前视角}`、`声音 · {静音/开启声音}`，点击原地切换并刷新文案；
- 4 个动作：绿色「继续比赛」、灰色「游戏设置」、金色「重开当前模式」、红色「返回首页」；
- 外层：72% 黑蓝遮罩 + `#1b1b24` 面板、4px 黑边 + 3px 灰环 + 偏移阴影，按钮为 3px 黑边、上亮下暗渐变、白字黑描边的街机块。

## 二、实现

### 1. `Presentation/AiBAPausePanelController.cs`（新增 260 行）

- `View` 结构体承载页面所需全部数据与回调：`ModeLabel/Progress/CameraLabel/Muted` + `Resume/Restart/Quit/CycleCamera/ToggleMute/OpenSettings`；控制器本身不做游戏逻辑，由 HUD 每帧组装。
- `Draw`（第 72 行）逐层复刻 Web：
  - 全屏 `rgba(4,6,12,.72)` 遮罩；
  - 面板 `#1b1b24`、4px 黑边 + 3px `#4a4a5e` 外环 + 向下 10px 黑影，宽度 `min(safe-28·scale, 560·scale)`；
  - `GAME PAUSED`（中文「游戏已暂停」）11px 灰蓝、模式标题 28px 白字 3px 黑描边；
  - 进度卡 `#23232e` + 2px 灰环 + 3px 黑边，首行富文本把进度值染成 `#FFD23F`，次行灰字「可以继续、重开当前模式，或直接返回首页。」；
  - 快捷行两列等宽（视角 / 声音），文案对齐 Web：未静音显示「声音 · 静音」，静音后显示「声音 · 开启声音」；相机标签直接映射 Web 视角名（球员跟随 / 转播视角 / 第一人称…）；
  - 4 个动作按钮使用自绘 `ChunkyButton`：黑底 4px 投影、3px 黑边、三段渐变（上亮 / 中主色 / 下暗）、顶部 1.5px 高光、白字 2px 黑描边，按下下沉 3px；绿/灰/金/红四套配色逐值取自 `styles.css:437-439`。
- 中英双语：`AiBALocalization.Current` 切换整套文案。

### 2. `Presentation/TrainingGymHudPlaceholder.cs`（接线）

- `Awake` 中 `pausePanel = AiBAPausePanelController.Ensure(gameObject)`。
- 原 `isPaused` 分支中的 `DrawModalCard("PAUSED", ...)` 调用替换为 `pausePanel.Draw(safeGui, scale, BuildPauseView(...))`，并删除已无引用的 `DrawModalCard`。
- 新增 `BuildPauseView`（第 425 行起）：
  - 模式标题按 `GameModeKind` 映射，LastShot 取 `ActiveChallengeTitle`；
  - 进度：battle `你 X : Y 对手`（双方分钳制 100）、lastshot `比分 · 剩余秒`、练习「热身中」、全景 `命中/出手 · 点位`、百分竞速 `分数 · 秒`、投篮机 `分数 · L{关卡}`；
  - 相机标签：`GymCameraPreset` → 球员跟随 / 转播视角 / 第一人称 / 环绕 / 正面 / 侧翼，默认 Match 归「球员跟随」；
  - 静音态取 `TrainingGymAudioHaptics.IsMuted`；
  - 回调：继续 `RequestResume`、重开 `RetryInteractiveRun`、返回 `formalMenu.OpenMain + QuitToMenu`、视角 `CycleCameraPreset`、声音 `ToggleMute`；「游戏设置」预留 `OpenSettings`（QD-25 性能画质面板接入点）。

### 3. `Tests/Presentation/Editor/Qd19PauseCapture.cs`（新增证据驱动）

PlayMode 720×1280 竖屏、全程静音：百分大战开赛 → `RequestPause` 拍默认页 → 静音 + 切转播视角拍开关态 → 返回菜单切练习模式再暂停拍模式元信息差异。结束恢复语言、boot 引导、静音 prefs 与 GameView。

## 三、实拍证据（Unity 实机 PlayMode vs Web 冻结版 71d3509）

Unity 6000.3.29f1 编辑器 PlayMode，720×1280 竖屏；Web 侧 `/tmp/aiba-web-ref`（`71d3509`）同视口 720×1280、静音。左 Unity / 右 Web：

| 场景 | 并排图 |
| --- | --- |
| 百分大战默认暂停页 | [compare_pause_battle](evidence/qd-19/compare_pause_battle.jpg) |
| 切换视角/静音后的快捷行 | [compare_pause_toggles](evidence/qd-19/compare_pause_toggles.jpg) |
| 练习模式暂停页（模式元信息） | [compare_pause_practice](evidence/qd-19/compare_pause_practice.jpg) |

本地 `artifacts/qd-19/`（gitignore）保留原始 PNG：`01_pause_battle`、`02_pause_toggles`、`03_pause_practice`；Web 原始帧在 `artifacts/qd-19-web/`。

运行日志关键行：

```
[QD-19] battle started mode=PercentBattle paused=False
[QD-19] pause battle visible paused=True
[QD-19] toggled muted=True cam=BroadcastCorner
[QD-19] PASS pause panel capture
```

文案对齐核验：同一状态下 Unity 与 Web 均为「GAME PAUSED / 百分大战 / 当前进度：你 0 : 0 对手」「视角 · 转播视角」「声音 · 开启声音」；练习页两侧均为「练习模式 / 当前进度：热身中」。

## 四、复跑

```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -projectPath "$PWD/UnityProject" \
  -executeMethod AiBA.Tests.Presentation.Qd19PauseCapture.Run \
  -logFile /tmp/qd19-capture.log

"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -nographics -quit -projectPath "$PWD/UnityProject" \
  -executeMethod AiBA.Tests.Integration.Core03ModesCheck.Run \
  -logFile /tmp/qd19-core03.log
```

本次结果：GUI 采集 `[QD-19] PASS pause panel capture`，3 张 720×1280；`Core03ModesCheck` → `PASS ALL 7/7 MODES + ALL 15/15 AVA ASSETS + SYS-06/07/08/09/10/11 (47/50 offline 1:1 complete!)`。

## 五、边界与说明

- 「游戏设置」按钮已按 Web 位置/配色渲染，回调留空，待 QD-25 `AiBAPerfSettingsPanel` 接入；当前点击无反应。
- Web 按钮内的小图标（▶ / 齿轮 / 回转 / 左箭头）以字体图标绘制，Unity 版暂未加图标，避免缺字 `□`；文字、配色、边框、渐变与阴影均对齐。
- Unity 暂停时顶栏 HUD 不再绘制（原有行为），Web 遮罩下仍隐约可见 HUD；面板本体不受影响。
- 相机模式名按 Web `CAM_BASE_NAMES`（第一人称 / 球员跟随 / 转播视角）映射 Unity 预设；Unity 独有的正面/侧翼/环绕预设使用对应中文名。
- Web 参考帧为 headless Chrome；`startBattle` 的赛前演出在无头环境不会自然结束，参考脚本直接置 `G.state="battle"` 后调 `openPauseMenu()` 以保证暂停页可截；Unity 侧走真实 `RequestPause`。
- Web 视口 720 CSS px 时 `#ovBox` 受 `max-width:560px` 限制，面板相对更窄；Unity 按手机安全区 92% 宽度绘制，实机比例一致。
- 真机截图待补。
