# QD-18 赛前选人与对手展示卡 1:1 复刻交付报告（2026-12-07）

- **Agent / Model**：QoderCN / Qoder
- **状态**：已交付（代码 + 编辑器 PlayMode 竖屏实拍 + Web 冻结版并排证据 + Core03 回归）
- **提交**：见随本报告提交的 `feat(qd-18): pregame opponent picker and matchup cards`
- **总表回填**：`docs/migration/IOS-G5-TASKS-AND-COMMITS.zh-CN.md` QD-18 行

## 一、问题

Web 冻结版 `71d3509` 的赛前流程由两套 UI 组成，Unity 侧完全没有对应入口：

- `src/opponent-select.js`：难度页「对手」dock（显示已选对手与 `已指定 1v1 对手` 状态）→ 选人抽屉。百分大战 1 槽、三分大赛 3 槽；22 名传奇名册可点选/取消，已选名额打编号角标，其余槽位在确认时随机补齐；`aiba_opponents_v1` 持久化 `{contest:[ids], battle:[ids]}`，并校验/去重/剔除「我的球员」。
- `src/ui/pregame.js`：百分大战「MATCHUP」介绍页（YOU/RIVAL 双方卡、VS、先到 100、三分能力/投速/甜区三条对比条、常规点 3/彩球点 5/中场 10/篮球可碰撞四枚规则 chip、完整规则折叠、赛前台词、开战按钮）；三分大赛「对位介绍」页（3 名对手卡 + 你的卡、星级、三分能力、每人随机赛前台词、随机抽签出手顺序、热身练习 (3球)/直接开赛）。
- 难度选择同时是赛前配置的一部分（`src/ui/pregame.js:pickDiff` → `G.diff`，决定蓄力速度 `DIFFS[G.diff].fill`），Unity 难度页需承接对手 dock 并把难度带入比赛。

Unity 侧此前 `TrainingGymRackRushDriver` 只有模式切换，选人、介绍卡、抽签顺序全部缺失。

## 二、实现

### 1. `Presentation/AiBAPregameCardController.cs`（新增 777 行）

- **持久化与池**：`PlayerPrefs` 键 **`aiba_opponents_v1`**（JSON `{contest:string[], battle:string[]}`）与 Web 同键；难度读 `aiba_difficulty_v1`。名册复用 `LegendRosterCatalog.ClassicProcedural17 + CoverStars5`（22 人）；`Saved(kind)`（第 180 行）做未知 id 剔除、去重、剔除当前上场球员，并按槽位数截断。百分大战 `BattleSlots=1`、三分大赛 `ContestSlots=3`（第 19–22 行）。
- **选人页 `DrawPicker`（第 386 行）**：顶部槽位卡（已选显示 `号码 · 名称`，空位显示 `对手 1..3`/`对手`），下方 2 列可滚动 22 人网格；点击卡即 `TogglePick`，已选卡显示橙色描边 + 编号角标；「我的球员」显示为 `你的球员` 且不可选。底部「确认对手 / 全部随机 / 返回设置」；`ConfirmPicks()`（第 149 行）保存 prefs、`RollOpponents()`（第 211 行）把已选对手排前、随机补齐剩余槽位并关闭。
- **百分大战 `DrawBattleIntro`（第 509 行）**：`PERCENT BATTLE · MATCHUP` 页眉 + 「先到 100 分获胜」；YOU/RIVAL 双方 `DrawFighter` 卡（队伍色洗底、号码铭牌、名称与投篮档案）；中央 VS 与 `先到 100`；三条 `DrawMetricRow` 对比条（我方从左、对手从右填充，金色数值）：
  - 三分能力 = `Rating`
  - 投速 = `clamp(round(Speed × 86), 12, 99)`
  - 甜区 = `clamp(round(Window × 82), 12, 99)`
  与 `src/ui/pregame.js` 的 `Math.round(...)`/钳制一致；四枚规则 chip、可折叠完整规则（含「前 5 球显示投篮条」难度相关文案）、一条随机赛前台词（`TALK_PRE` 6 条中抽 1）、`开战!`。
- **三分大赛 `DrawContestIntro`（第 680 行）**：`对位介绍` + 「今晚的像素之夜 · 4 人半决赛 · 前 2 名晋级决赛 / 出手顺序随机抽签 · 对手比赛全程直播」；3 名对手卡 + 你的卡（绿框），每卡显示 `号码 · 名称`、星级（`round(rating/20)`）、三分能力、**每人独立随机**的赛前台词（`RollOpponents` 为每名对手各抽一次，第 247–257 行）；「出手顺序 · 随机抽签」按 1..4 展示打乱后的顺序（你的卡高亮）；底部「热身练习 (3球) / 直接开赛 →」。
- **难度页 dock `DrawDock`（第 333 行）**：与 Web 相同的 `OPPONENTS` 卡——左侧 `VS` 红块、`23 号 · 飞人` 与 `已指定 1v1 对手`/`三分赛 已选 N 名`，右侧「换对手 ›」打开选人页。
- **不透明底板**：整页先铺 `Color(0.03, 0.05, 0.09, 0.985)` 再叠玻璃面板，避免 HUD（Sound/中文EN/开始按钮）透出。

### 2. `Presentation/AiBAFormalMenuController.cs`（接线）

- `Bind` 时 `AiBAPregameCardController.Ensure(gameObject)`（第 69 行）；`NotifyGameStarted()` 先 `pregame.Close()`（第 84 行），保证进赛后不再叠层。
- `Draw`（第 123 行）：pregame 打开时关闭 3D 预览并整屏交给它，其余菜单输入被截断。
- 难度页（第 307 行）：当前模式为 `PercentBattle`/`ThreePointContest` 时，在双 dock 下方插入「换对手」dock，带当前上场球员 spec。
- 开始按钮（第 334 行）：这两类模式先 `OpenIntro`，`start` → `NotifyGameStarted + startGame`；`practice`（热身练习）→ `FreePractice` 模式并开始。
- 顺带把 LOCKER/GEAR LAB 双 dock 调整为 62/38，并缩小 `PLAYER LOCKER` 与姓名两行字号，修复高缩放下姓名被「更换」按钮截断（现可完整显示「斯蒂芬·库里」）。

### 3. `Tests/Presentation/Editor/Qd18PregameCapture.cs`（新增证据驱动）

PlayMode 720×1280 竖屏、全程静音：难度页（Battle dock）→ 选 1 名对手 → 百分大战介绍页 → 切三分大赛 → 选 2 名 + 确认随机补满 3 名 → 对位介绍页。校验 5 张 PNG > 4096 字节、`aiba_opponents_v1` 已落盘且 `battle=["j23"]`、`contest.Count==3`，结束恢复语言、boot 引导、原始对手 prefs 与 GameView。

## 三、实拍证据（Unity 实机 PlayMode vs Web 冻结版 71d3509）

Unity 6000.3.29f1 编辑器 PlayMode，720×1280 竖屏；Web 侧 `/tmp/aiba-web-ref`（`71d3509`）同视口 720×1280、静音。左 Unity / 右 Web：

| 场景 | 并排图 |
| --- | --- |
| 难度页（百分大战 + 对手 dock） | [compare_difficulty_battle](evidence/qd-18/compare_difficulty_battle.jpg) |
| 百分大战选人（1 槽） | [compare_picker_battle](evidence/qd-18/compare_picker_battle.jpg) |
| 百分大战介绍页 | [compare_battle_intro](evidence/qd-18/compare_battle_intro.jpg) |
| 三分大赛选人（3 槽/随机补齐） | [compare_picker_contest](evidence/qd-18/compare_picker_contest.jpg) |
| 三分大赛对位介绍（抽签顺序） | [compare_contest_intro](evidence/qd-18/compare_contest_intro.jpg) |

本地 `artifacts/qd-18/`（gitignore）保留原始 PNG：`01_difficulty_battle_dock`、`02_picker_battle`、`03_battle_intro`、`04_picker_contest`、`05_contest_intro`；Web 原始帧在 `artifacts/qd-18-web/`。

运行日志关键行：

```
[QD-18] battle intro rivals=1 first=j23
[QD-18] contest intro rivals=3 ids=k24,h13,durant
[QD-18] saved battle=j23 contest=k24,h13,durant prefs=True
[QD-18] PASS pregame matchup capture
```

数值对齐核验（公式一致，双方抽到的「我的球员」不同）：

- Unity `03_battle_intro`：库里 97 / 97 / 90 vs 乔丹 99 / 72 / 77；
- Web `web_03_battle_intro`：Jean 96 / 96 / 62 vs 乔丹 96 / 72 / 71——乔丹三围完全相同，差异只来自随机上场球员本身。
- 三分大赛：Unity 从 22 人池抽到 `k24/h13/durant`，确认时 2 名已选 + 1 名随机补位，顺序随机抽签；Web 同逻辑（1 槽 Battle / 3 槽 Contest、随机补齐、随机顺序）。

## 四、复跑

```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -projectPath "$PWD/UnityProject" \
  -executeMethod AiBA.Tests.Presentation.Qd18PregameCapture.Run \
  -logFile /tmp/qd18-capture.log

"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -nographics -quit -projectPath "$PWD/UnityProject" \
  -executeMethod AiBA.Tests.Integration.Core03ModesCheck.Run \
  -logFile /tmp/qd18-core03.log
```

本次结果：GUI 采集 `[QD-18] PASS pregame matchup capture`，5 张 720×1280；`Core03ModesCheck` → `PASS ALL 7/7 MODES + ALL 15/15 AVA ASSETS + SYS-06/07/08/09/10/11 (47/50 offline 1:1 complete!)`。

## 五、边界与说明

- 展示卡内暂用 `#号码 · 3D AVATAR` 铭牌占位，未把实时 3D 传奇球员渲染进卡面；Web 卡面为实时模型。两者版式、配色、指标一致，后续可复用 `AiBALocker3DPreviewRig` 的 RT 舞台接入。
- 「热身练习 (3球)」映射为 Unity `FreePractice` 模式起局，不是独立的三球热身规则。
- Web 对照帧为 headless Chrome，需注入 `.oppGrid{grid-auto-rows:max-content!important}` 规避无头环境下卡片被压扁的渲染差异；真实浏览器无此问题。
- 赛前台词按 Web 逻辑每次随机，连续两名对手可能抽到同一句（Unity/Web 均如此）。
- 选人、对位页均为静态 IMGUI 证据；真机截图待补。
