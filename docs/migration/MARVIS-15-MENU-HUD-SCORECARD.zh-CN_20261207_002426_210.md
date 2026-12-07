# MARVIS-15 · 主菜单 / 局内 HUD / 赛后积分卡 Web 1:1 逐元素核验

- 审计类型：只读（未修改 UnityProject 下任何产品代码、未运行 Unity 构建/播放器、未 git 提交）
- 仓库：`/Users/tigeryao/CodeBuddy/强化学习版TigerBro/projects/fable5测试/篮球游戏/ios-version`
- 分支：`g5-full-migration`
- 基准 SHA（任务指定）：`d542e601f5f43566efc6cb7270d07c7e633a8138`
- 审计时工作区实际 HEAD：`b7528d99`（详见 §0.2 基线漂移）
- 被审代码基线：`819d60a5`（WebParityHudRenderer / 结算卡 / 7 球馆筛选 / 官方 Logo / 四段 #ppGrad）+ `a469c870` QD-14 正式玻璃菜单壳（F04/F12/F16，含 8 张实拍）
- Web 对照：`71d3509` 冻结版 `index.html:30-75`、`styles.css`、`src/config.js`、`src/recorder.js`、`src/gameplay/shots.js`
- 证据：`artifacts/marvis/MARVIS-15/menu-hud-scorecard-checks.json`、`artifacts/marvis/MARVIS-15/verify-commands.txt`；实拍取自 `docs/migration/evidence/qd-14/`

## 0.1 一句话结论

**NEEDS FIX。** 有实拍支撑的通过项只有三项：四段 `#ppGrad` 渐变、官方 Logo、底部无黑条。**球馆选择阶为 7 项且集合与 Web 11 项不符**（Unity 独有「月球陨石坑」，Web 的 霓虹·罪城 / 京都雨巷 / 洛杉矶海崖 / 湘南海岸 / 夕阳·罪城海滩 全缺）；**顶部球点点数与尺寸**、**右上 `#courtTools` 尺寸与文案**、**赛后积分卡评级量纲**三处为元素级不符。中文缺字（□）在 QD-14 实拍中**未出现**，可判 PASS。

## 0.2 基线漂移（必须记录）

审计执行期间 HEAD 由 `d542e601` 前进到 `b7528d99`：

| 提交 | 时间 | 与本任务关系 |
|---|---|---|
| `a3977f42` | 00:06:55 | GRK-04 飞球拖尾接线（`BallStreakTrailGymHook.cs` 新增），与 UI 无关 |
| `a469c870` | 00:12:26 | **QD-14 正式玻璃菜单壳**：新增 `AiBAFormalMenuController.cs`(511 行)、`TrainingGymHudPlaceholder.cs` 删 271 行、`WebParityHudRenderer.cs` +1 行（仅补 `using AiBA.Bootstrap`）、新增 `Qd14FormalMenuCapture.cs` 与 **12 张对照实拍** |
| `b7528d99` | 00:12:56 | 仅 docs |

→ 本报告核验的是 **`b7528d99` 磁盘内容**；`WebParityHudRenderer.cs` 自 `819d60a5` 起仅多 1 行 `using`，HUD 判定不受 QD-14 影响；主菜单判定已按 QD-14 新壳 + 实拍更新。

## 1. 主菜单（对照 QD-14 实拍 `evidence/qd-14/unity_01|web_01`）

| # | 元素 | Web 实拍 | Unity 实拍（QD-14） | 判定 |
|---|---|---|---|---|
| M1 | 官方 Logo | `aiBA 百分大战` 标题图 | 同款 Logo 呈现 | **PASS（有实拍）**；代码 `WebParityHudRenderer.cs:44-51` `Resources.Load("AiBA/UI/aiba-percent-battle-logo-v3")`、`:471-473` `logoW=Min(w*0.72,250*scale)`、`logoH=logoW*(425f/768f)` → 资源已随包（`Resources/AiBA/UI/aiba-percent-battle-logo-v3.png` 已存在） |
| M2 | 昵称输入 + 「上场」 | `PLAYER 取个球场名`、`昵称 比如 TigerBro`、`上场` | **缺失**（直接进模式卡） | **NEEDS FIX（P1）**：Web 首屏是「先起名后上场」，Unity 无此流程 |
| M3 | 模式卡 | 街机闯关 / PERCENT 百分大战 / CLASSIC 三分大赛 / DAILY 绝杀时刻 / PANORAMIC 全景 / **GLOBAL 全球排行榜** | ARCADE·RACK RUSH / PERCENT / CLASSIC / DAILY / PANORAMIC（GO） | **NEEDS FIX（P1）**：缺 GLOBAL 全球排行榜入口；其余 5 项文案结构一致 |
| M4 | 顶部状态栏 | Web 无 | `Sound`、`中文/EN`、`BEST 100 PTS · RUNS 39` | Unity 增设，属增强；但与 Web 1:1 口径不一致，需在验收口径里显式豁免（P3） |
| M5 | 中文缺字 □ | 无 | **无**（12 张实拍均无 □／乱码） | **PASS（有实拍）**；但 `grep --include=*.cs "CreateDynamicFontFromOSFont\|Load<Font>\|\.font *=\|Arial"` 仍 **0 命中**，字体完全依赖内置动态回退，属潜在风险 |

## 2. 球馆选择（对照 `evidence/qd-14/unity_04|web_04`）

| 项 | Web | Unity | 判定 |
|---|---|---|---|
| 项数 | 实拍 **9 项**；源码 `src/config.js:18-33 SCENE_PRESETS` 共 **11 键** | **7 项** | **NEEDS FIX（P1）** |
| 集合差异 | 室内经典 / 复古剧院·90s / 霓虹·罪城街区 / 雨天·京都雨巷 / 鲜花·天山草甸 / 风行·哈尔的移动城堡 / 热带雨林·森林峡谷 / 午后·洛杉矶海崖 / 夏末·湘南海岸（源码另有 圣诞·雪松平安夜、夕阳·罪城海滩） | NBA 球馆 / 复古球馆 / 月球陨石坑 / 天山鲜花球馆 / 哈尔的移动城堡 / 热带雨林球馆 / 圣诞球馆 | Unity 独有「月球陨石坑」（Web 无此场景）；Web 的 霓虹罪城、京都雨巷、洛杉矶海崖、湘南海岸、夕阳罪城海滩 在全 7 项中无对应；命名也未 1:1（如「复古剧院 · 90s 转播」→「复古球馆」） |
| 代码位置 | `src/config.js:18-33` | `WebParityHudRenderer.cs:30-39 FlagshipSevenVenues`、`:585` Picker、`:661` 中文名 | — |
| 描述行 | 每馆一行 `desc`（如「木地板、看台与球馆灯光」） | 实拍中无副标题描述 | **NEEDS FIX（P2）** |

> 说明：任务原文口径为「7 大球馆筛选」，但**证据显示 Web 冻结版是 9–11 馆**。若产品决策确为只做 7 馆，则该项不能写成「1:1 通过」，必须在验收表里标为「主动裁减 + 集合替换」，否则真机对照会被判不符。

## 3. 局内 HUD 逐元素

| # | 元素 | Web（`index.html`/`styles.css`） | Unity（`WebParityHudRenderer.cs`） | 判定 |
|---|---|---|---|---|
| H1 | 四段 `#ppGrad` 蓄力弧 | `index.html:40`：`0% #2e8bff` → `55% #39d3ff` → `78% #ffd23f` → `100% #ff4040` | `:136-146 SampleWebPowerGradient`：`(0.180,0.545,1.0)` / `(0.224,0.827,1.0)` / `(1.0,0.824,0.247)` / `(1.0,0.251,0.251)`，断点 0.55 / 0.78 | **PASS** |
| H2 | 填充渲染 | `styles.css:70 .ppFill{stroke-width:5.1;linecap:butt;opacity:.68}` | `:111-120` 点阵 `DrawDot`，`alpha=charging?0.95:0.78` | PASS（视觉近似，非像素等价） |
| H3 | 甜区 / 参考刻度 | `#pSweet`/`#ppSweetClip`/`#pRim` | `:100-107` 绿点 `(0.259,1.0,0.341,0.94)`；`:128-131` 白点 `4.5*scale` | PASS |
| H4 | 顶部球点 `#hudDots` | 桌面 `styles.css:49` `12px`/`2px`；**移动端 `:566` `9px`/`1.5px`、`gap:5px`**；battle 模式按 `BATTLE_SPOTS` **7 点**（`src/data/game-config.js:56-63`、`src/gameplay/shots.js:161-172`） | `:230-236` `dotSize=12*scale`、`dotGap=6*scale`、`totalW=5*dotSize+4*dotGap`、`for(i<5)` | **NEEDS FIX（P1/P2）**：①iOS 属移动端断点应为 9px/1.5px、gap 5px，现取桌面值（大 33%）；②恒 5 点，百分大战应为 7 点（含左右彩球 `val:5`），点数与语义均不符 |
| H5 | 连中 `#hudStreak` | `🔥 xN`（`streak>=2`） | `:248-258` 同规则、`StreakOrange` | PASS |
| H6 | 对抗条 | `#bsMe/#bsOpp/#bsRace/#bsTimer` | `:150` 边框盒 + `:173-175` 双色进度 | PASS（配色近似） |
| H7 | 右上 `#courtTools` | 桌面 `:121-122` `top:max(86px,…)` `right:10px` `min-width:42px` `height:40px` 图标+文字；**移动端 `:557-560` `top:10px` `38×38`，`.aibaIconLabel{display:none}`** | `:262-266` `toolW=74*scale`、`toolH=36*scale`、`toolGap=7*scale`、`y=topY+62*scale`；`:275/281` 文案「静音」「声音」「暂停」 | **NEEDS FIX（P1）**：宽 74 vs 38（+95%）；纵向起点 `topY+62` 而非 10px；Web 移动端隐藏文字，Unity 却带中文标签 |
| H8 | `#heroTag` / `#midBtn` | `#courtTools` 内 HERO BALL 标签 + 中部停止按钮 | `:267-283` 仅 cam / 静音 / 暂停 三键 | **NEEDS FIX（P2）**：两交互元素缺失 |
| H9 | 底部 `#hint` | `styles.css:54` `bottom:max(14px,…)`、`text-shadow:2px 2px 0 #000`、无实心黑底 | `:285` 注释「NO ugly solid black rectangle」、`:296` 纯阴影文字 `safeGui.yMax-34*scale` | **PASS（无底部黑条成立）**；未按 safe-area 换算，P3 |
| H10 | 安全区 | `env(safe-area-inset-*)` | `:145` 注释 + `safeGui` | PASS |

## 4. 赛后积分卡

| 项 | Web（`src/recorder.js`） | Unity | 判定 |
|---|---|---|---|
| 分数 | `:101-116 metricScore` 五维加权 `accuracy*.34 + streak*.17 + pace*.16 + clutch*.23 + diff*.10` → 0-100 | `TrainingGymHudPlaceholder.cs:426` 直接把原始 `totalScore` 交给 `DrawResultScorecard`（`:420-431`） | **NEEDS FIX（P1）**：量纲不同 |
| 档位 | `:118-125 tierForScore` 六档 + 兜底：`>=92` LEGENDARY/传奇、`>=84` 精英、`>=74` 稳定、`>=64` 热手、`>=52` 新兵、`>=38` 加练、否则 灰色地带 | `VictoryCinematicController.cs:39-48`：`>=40` S/LEGENDARY、`>=24` A/ALL-STAR、`>=12` B/STARTER、else C/ROOKIE | **NEEDS FIX（P1）**：4 档 vs 7 档；档名集合仅 LEGENDARY 重叠；三分赛满分约 34 → `>=40` 恒不可达，S 档缺失 |
| 徽章/引语 | `.resultStamp` + `.scoreQuote` | `:370-380` `RANK {letter} · {title}`；`:429-430` 三句中文引语 | 结构 PASS，内容非 1:1 |

## 5. 待修清单

| 优先级 | 项 | 修法 |
|---|---|---|
| P1 | 球馆集合 | 对齐 `SCENE_PRESETS`（7 或 11 由产品拍板），补 desc 副标题；若保留「月球陨石坑」须显式记为新增场馆 |
| P1 | 主菜单 | 补昵称输入 + 上场流程、GLOBAL 全球排行榜入口 |
| P1 | H4 球点 | 移动端 9px/1.5px/gap 5；battle 分支复用 7 点 `BATTLE_SPOTS` |
| P1 | H7 工具区 | 74×36 → 38×38 纯图标，`top` 改 10px |
| P1 | 积分卡 | 实现 `metricScore` 五维 + `tierForScore` 七档，`EvaluateRankStamp` 改吃 0-100 |
| P2 | H8 | 补 `#heroTag`（HERO BALL）与 `#midBtn` |
| P2 | 字体 | 显式加载 CJK 字体（`CreateDynamicFontFromOSFont("PingFang SC")` 或内置字体资源），消除回退依赖 |
| P3 | H9 | hint 底距按 `safeArea` 换算 14px |

## 6. 未验证项（不得视为通过）

1. HUD（局内）**真实像素呈现**：QD-14 12 张实拍只覆盖主菜单/难度/球员/球馆，`#courtTools`、`#hudDots`、积分卡**无实拍**。
2. `#ppGrad` 弧在真机的颜色与粗细观感（仅代码常量比对）。
3. 7 球馆筛选的滚动/选中高亮交互态。
4. 结算卡在四种模式（PercentBattle / Classic / Daily / Panoramic）下的实际档位输出。
5. 被审代码是否进入任何构建：**否** —— `UnityProject/Builds/NightSprint-iOS` mtime 23:12 早于 `450e84d9`(23:35)、`819d60a5`(23:42)、`a469c870`(00:12)，`ProjectSettings.asset:150 bundleVersion` 仍 `1.0.22`。

---
Agent: Marvis
Model: Marvis
