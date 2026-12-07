# QD-20 · 模式说明卡与首局引导气泡

日期：2026-12-07
分支：`g5-full-migration`
对照冻结 Web：`71d3509`（`v2.48.1-12-g71d35090`）

## 范围

- 新建 `AiBAModeInfoAndOnboardUI.cs`，为主菜单每个模式补 Web 1:1 的 `i` 规则卡；
- 首局非阻塞交互引导气泡（coach marks）：按住蓄力、绿色甜区、百分大战点位、投篮机供球；
- `AiBAFormalMenuController` 接入 `i` 徽标与全屏规则卡；
- `TrainingGymHudPlaceholder` 每帧喂入真实玩法状态，绘制气泡。

## Web 对照

| 内容 | Web 源 |
| --- | --- |
| 四个模式 `i` 按钮（百分大战 / 三分大赛 / 绝杀时刻 / 全景投篮）与投篮机特色卡 `i` | `src/ui/menu.js:57-102`、`styles.css:301-347` |
| 规则卡文案与按钮色 | `showModeInfo()`（`src/ui/menu.js:57-102`） |
| 气泡文案、延迟、场景绑定、`aiba_onboard_v2` 一次性语义 | `src/ui/onboarding.js:6-8, 28-60, 100-180` |
| 气泡样式 `#obTip`（底部 24%、黑底 88%、左侧 6px 金色条、8px 圆角） | `styles.css:749-752` |

## 实现

### 规则卡（`AiBAModeInfoAndOnboardUI`）

- `DrawInfoButton` / `DrawBadge`：22-26px 圆形 `i`，深色底 + 蓝灰描边，显示在主菜单特色卡右上、三张快捷卡右上、全景条 GO 左侧；
- 快捷卡整卡仍可点击进模式；点击落在 `i` 热区时改为打开说明卡（避免重叠按钮吞点击）；
- 全屏说明卡：72-82% 遮罩 + `#1b1b24` 厚黑边框面板，标题金色居中，卡片 `#23232e`、粗体数值金色（`<b><color=#FFD23F>`），绿/金/红主按钮 + 灰色「返回封面」并排；
- 五个模式文案逐字镜像 Web：百分大战 100、RACK RUSH、绝杀时刻、全景投篮（3 段）、三分挑战；按钮进入既有 `EnterMode()` 难度页/模式流。

### 首局引导气泡

- 持久化同键 `aiba_onboard_v2`（`PlayerPrefs` + `JsonUtility`），字段含 `hold/sweet/battle/rush/hintDone/shots`；
- 与 Web 相同的触发：首次可出手且未蓄力 → 「按住屏幕蓄力 · 松开出手」6s；首次蓄力后首个出手 → 延迟 0.7s「力量条停在绿色甜区就是空心」4.2s；首次进入百分大战 → 延迟 1.4s「点击场上光圈移动点位 · 先到 100 分」5.2s；首次进入投篮机（闯关/百分竞速）→ 延迟 1.4s「投篮机连续供球 · 跟上节奏连续出手」4.6s；
- 气泡与场景绑定：模式切换或离开游戏态立即收起；延迟提示只在该模式内弹出（带 6s 过期保护，防止离开后回场补弹）；
- 无阻塞：不暂停游戏、不拦截输入；欢迎卡与 3D 互动教学不在本次范围（见边界）。

### 接入

- `AiBAFormalMenuController`：`Bind()` 内 `Ensure`，`Draw()` 在说明卡打开时独占绘制；
- `TrainingGymHudPlaceholder`：`Awake` 内 `Ensure`；`OnGUI` 用 `session.CanShoot` / `RackRushPhase.Charging` / `LastShotSession.Phase` / `Attempts` 驱动 `Tick`，并在 HUD 之上、菜单之下绘制气泡。

## 实拍证据

全部 720×1280 竖屏、静音（`AudioListener.volume=0`）。Unity 截图为真实 PlayMode 状态；Web 仅气泡场景为无头取证强制 `G.state`（Web 无头不推进正式回合），与 QD-19 做法一致。

| 文件 | 内容 |
| --- | --- |
| `artifacts/qd-20/01_menu_info_badges.png` | 主菜单五个 `i` 徽标 |
| `artifacts/qd-20/02_info_battle.png` | 百分大战规则卡（金色数值、并排按钮） |
| `artifacts/qd-20/03_info_panoramic.png` | 全景投篮三段说明卡 |
| `artifacts/qd-20/04_onboard_hold.png` | 自由练习首局「按住屏幕蓄力 · 松开出手」 |
| `artifacts/qd-20/05_onboard_sweet.png` | 真实出手后「力量条停在绿色甜区就是空心」（0/1） |
| `artifacts/qd-20/06_onboard_battle.png` | 进入百分大战 1.4s 后点位提示（你 0 : 0 对手） |

并排对照（左 Unity / 右 Web `71d3509`）：

- `docs/migration/evidence/qd-20/compare_menu_info_badges.jpg`
- `docs/migration/evidence/qd-20/compare_info_battle.jpg`
- `docs/migration/evidence/qd-20/compare_info_panoramic.jpg`
- `docs/migration/evidence/qd-20/compare_tip_hold.jpg`
- `docs/migration/evidence/qd-20/compare_tip_sweet.jpg`
- `docs/migration/evidence/qd-20/compare_tip_battle.jpg`

## 日志

```
[QD-20] menu ready inMenu=True
[QD-20] opened battle info open=True
[QD-20] practice started mode=FreePractice
[QD-20] hold bubble shot queued canShoot=True
[QD-20] sweet bubble shot queued attempts=1
[QD-20] battle started mode=PercentBattle
[QD-20] battle coach mark shot queued state=pending=-1 visible=True battle=1
[QD-20] PASS mode info & onboarding capture
```

回归：`Core03ModesCheck` → `PASS ALL 7/7 MODES + ALL 15/15 AVA ASSETS + SYS-06/07/08/09/10/11 (47/50 offline 1:1 complete!)`。

## 复跑

```bash
U="/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity"
"$U" -batchmode -nographics -quit -projectPath "$PWD/UnityProject" -logFile /tmp/qd20-compile.log
"$U" -projectPath "$PWD/UnityProject" \
  -executeMethod AiBA.Tests.Presentation.Qd20ModeInfoCapture.Run -logFile /tmp/qd20-capture.log
"$U" -batchmode -nographics -quit -projectPath "$PWD/UnityProject" \
  -executeMethod AiBA.Tests.Integration.Core03ModesCheck.Run -logFile /tmp/qd20-core03.log
```

Web 参照：`node /tmp/qd20-web-shots.mjs`（`/tmp/aiba-web-ref` @ `71d3509`，`--mute-audio` + `scripts/silence-browser.js`）。

## 边界

- 未移植 Web 的首次欢迎大卡（`#obWelcome`）与真实球场互动教学（`interactive-tutorial.js` / `vision-tutorial.js`）：本项交付按任务要求的「非阻塞交互引导气泡」实现，二者属于阻塞式教学层，留待后续单独排期；
- 「游戏设置」入口、排行榜条、分享/回放 UI 分别在 QD-25/QD-21/QD-22/QD-23 范围，本卡不加占位；
- 说明卡为 IMGUI 近似圆角与渐变，字号按 720×1280 竖屏放大，与 Web 12-13px 桌面板式存在视觉尺度差；
- 真机实拍待补。
