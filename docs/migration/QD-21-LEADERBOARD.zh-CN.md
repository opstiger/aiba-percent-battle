# QD-21 · 在线与本地排行榜全量 UI

日期：2026-12-07
分支：`g5-full-migration`
对照冻结 Web：`71d3509`（`v2.48.1-12-g71d35090`）

## 范围

- 新建 `AiBALeaderboardPanelController.cs`：首页 `GLOBAL 全球排行榜 ›` 榜单条 + 全屏榜单页；
- 榜单页含周期 Tab（全球总榜 / 今日榜）与模式 Tab（投篮机闯关 / 百分竞速 / 百分大战 / 三分大赛 / 绝杀时刻）；
- 8 行榜单表（`# / 玩家 / 分数或用时 / 命中`）、玩家本人行高亮；
- 接入现有 `PersistenceLeaderboardBridge`：读取本机档案、运行数与离线待同步数，展示 `GLOBAL RANK` 同步状态（已排名 / 等待排名 / 离线队列）；
- `AiBAFormalMenuController` 在封面页全景条下方、页脚上方右对齐绘制榜单条并打开全屏页。

## Web 对照

| 内容 | Web 源 |
| --- | --- |
| 首页榜单条 `GLOBAL / 全球排行榜 / ›` | `src/leaderboard-ui.js:80-83`（`homeMarkup`） |
| 全屏页标题、周期 Tab、返回 | `showLeaderboardHub()`（`src/leaderboard-ui.js:365-390`） |
| 榜单卡结构：范围小标 + 模式标题 + 右侧提示 + 表头 + 行 | `boardCardMarkup()/boardRowsMarkup()`（`src/leaderboard-ui.js:342-362`） |
| BOARD_DEFS 模式/子模式/提示/分数列 | `src/leaderboard-ui.js:315-320` |
| 未命名球员回退、时间格式 `m:ss.t` | `rowName()/timeText()`（`src/leaderboard-ui.js:26-57`） |
| 云端排名状态文案（排名 / 离线队列 / 本机已保存 / 等待） | `rankLine()`（`src/leaderboard-ui.js:251-259`） |
| 榜单条、Tab、卡片、表格、本人行配色 | `styles.css:321-329, 352-362, 469-472` |
| 同步状态盒 `GLOBAL RANK` | `styles.css:239`（`.cloudRankBox`） |

## 实现

### 首页榜单条（`.leaderboardDock`）

- 右对齐放在全景投篮条下方，高 38px，深蓝黑底（`rgba(8,14,24,.7)`）+ 青色 28% 描边 + 3px 黑投影；
- `GLOBAL` 青色小字、`全球排行榜` 白字、`›` 金色箭头；整条点击打开榜单全屏页（默认投篮机 Tab）。

### 榜单全屏页

- 92% 宽遮罩 + 最宽 560×scale 的 `#1b1b24` 厚黑边框面板，金色标题「全球排行榜」；
- 周期 Tab 两等分：选中金色底深色字，未选中 `#111823` 底 + `#39485b` 描边；
- 模式 Tab 五等分：投篮机闯关 / 百分竞速 / 百分大战 / 三分大赛 / 绝杀时刻，对应 Web `BOARD_DEFS` 前四项并新增任务要求的绝杀时刻榜；
- 榜单卡：范围小标（全球总榜 / 今日全球记录）+ 金色模式标题 + 右侧提示（最高总分 / 100 分冲线 / 先到 100 / 经典 70 秒 / 每日一次）；
- 表格 8 行，黑色 2px 行列分隔线、`#23232e` 单元格；玩家本人行 `#2b3a26` 底、`#9dff8d` 字，与 Web `tr.me` 一致；
- 时间榜（百分竞速 / 百分大战）全行按 `m:ss.t` 格式化，分数榜显示整数总分；
- 三分大赛沿用 Web `soon:true` 分支：表头 + 「三分大赛云端榜稍后接入」占位行；
- 玩家名兼容 Web 回退规则：空名、`Player` 或 `Rookie XXXX` 默认名显示「未命名球员」。

### 云端同步状态（`PersistenceLeaderboardBridge`）

- 每帧从 `PersistenceLeaderboardBridge.Current.GetProfile()` 读取 `pendingRetryCount / totalRuns / bestRackRushScore`；
- 有离线待同步 → 金色「已进入离线队列 · N 条待同步」+「网络恢复后自动补交」，外框棕色；
- 有本机成绩且已排位 → 绿色「全球排名 #N / 8 · 难度 · 触屏控制 · 本人成绩」，外框薄荷绿；
- 无成绩 → 金色「等待全球排名」，外框蓝灰；
- 本人行名取自档案 `displayName`，分数榜取 `bestRackRushScore` 参与排序，排名实时计算。

### 接入

- `AiBAFormalMenuController.Bind()` 内 `AiBALeaderboardPanelController.Ensure(gameObject)`；
- `Draw()` 在说明卡之后判断榜单页打开时独占绘制；
- `DrawMain()` 全景条后绘制榜单条，点击 `Open()`。

## 实拍证据

全部 720×1280 竖屏、静音（`AudioListener.volume=0`）。Unity 截图为真实 PlayMode；截图前预置本机档案（`TigerBro / BEST 47 / RUNS 7`）以点亮本人行与同步状态，结束后恢复原存档。

| 文件 | 内容 |
| --- | --- |
| `artifacts/qd-21/01_home_dock.png` | 封面右下 `GLOBAL 全球排行榜 ›` 榜单条 |
| `artifacts/qd-21/02_hub_rackrush.png` | 全球总榜 · 投篮机闯关（本人第 5，绿色行 + 全球排名 #5 / 8） |
| `artifacts/qd-21/03_hub_today.png` | 今日榜 · 投篮机闯关（今日全球记录，本人第 4 / 4） |
| `artifacts/qd-21/04_hub_battle.png` | 全球总榜 · 百分大战（用时 `m:ss.t`、先到 100） |
| `artifacts/qd-21/05_hub_contest.png` | 全球总榜 · 三分大赛（云端榜稍后接入占位） |
| `artifacts/qd-21/06_hub_lastshot.png` | 全球总榜 · 绝杀时刻（命中 / 未中） |

并排对照（左 Unity / 右 Web `71d3509`）：

- `docs/migration/evidence/qd-21/compare_home_dock.jpg`
- `docs/migration/evidence/qd-21/compare_hub_rackrush.jpg`
- `docs/migration/evidence/qd-21/compare_hub_today.jpg`
- `docs/migration/evidence/qd-21/compare_hub_battle.jpg`
- `docs/migration/evidence/qd-21/compare_hub_contest.jpg`

## 日志

```
[QD-21] seeded sandbox profile at .../rack-rush-sandbox.json (prev exists=True)
[QD-21] menu ready panel=True page=RackRushClassic
[QD-21] open rackrush=True key=rackrush
[QD-21] today=True key=rackrush
[QD-21] PASS leaderboard dock & hub capture
```

回归：`Core03ModesCheck` → `PASS ALL 7/7 MODES + ALL 15/15 AVA ASSETS + SYS-06/07/08/09/10/11 (47/50 offline 1:1 complete!)`。

## 复跑

```bash
U="/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity"
"$U" -batchmode -nographics -quit -projectPath "$PWD/UnityProject" -logFile /tmp/qd21-compile.log
"$U" -projectPath "$PWD/UnityProject" \
  -executeMethod AiBA.Tests.Presentation.Qd21LeaderboardCapture.Run -logFile /tmp/qd21-capture.log
"$U" -batchmode -nographics -quit -projectPath "$PWD/UnityProject" \
  -executeMethod AiBA.Tests.Integration.Core03ModesCheck.Run -logFile /tmp/qd21-core03.log
```

Web 参照：`node /tmp/qd21-web-shots.mjs`（`/tmp/aiba-web-ref` @ `71d3509`，`--mute-audio` + `scripts/silence-browser.js`；用 `AIBALeaderboard` mock 返回与 Unity 同序的 8 行数据）。

## 边界

- 现有 `PersistenceLeaderboardBridge` 只提供本机档案与沙盒/离线队列，没有真实云端榜接口：本人行与同步状态为真实档案数据，其余对手行为固定展示数据；真实云端读取/提交由后续平台服务替换 `leaderboard()` 数据源即可，UI 无需改动；
- Web hub 是「一次纵向堆叠多张榜单卡」，QD-21 任务要求「分模式 Tab」，因此改为周期 Tab + 五模式 Tab 的单卡视图，卡片内部（表头、行、提示、soon 占位）逐项对齐 Web；
- 「绝杀时刻」榜为 QD-21 任务新增（Web `leaderboard-ui.js` 无此 BOARD_DEF），列头改为「结果」，无 Web 并排图；
- 今日榜取前 4 行（Web mock 为 8 行全量），仅用于体现“今日全球记录”范围差异；
- 难度页的模式辅助条「排行榜 / 游戏设置」入口不在本项范围，游戏设置归 QD-25；
- 面板为 IMGUI 近似，字号按 720×1280 竖屏等比放大，与 Web 560px 桌面板存在视觉尺度差；
- 真机实拍待补。
