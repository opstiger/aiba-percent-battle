# GRK-31 · 局内得分飘字 / Toast / 3-2-1 / FINAL RUN

**状态**：本地已提交（见文末 SHA）· 未 push  
**时间**：2026-12-07 Asia/Shanghai  
**Agent**: Grok · Model: unreported  
**Web 冻结**：`71d3509` / v2.49.16  
**体验签收**：待复核（工程可合入；不宣称 1:1 完成）

## 交付

| 项 | 路径 |
|---|---|
| 独占控制器 | `UnityProject/Assets/AiBA/Presentation/WebParityMatchPopsController.cs` |
| 批处理验证器 | `UnityProject/Assets/AiBA/Content/Editor/Grk31MatchPopsVerify.cs` |
| 实拍目录 | `artifacts/grk-31/`（gitignore，未入库） |
| 本交接 | `docs/migration/GRK-31-MATCH-POPS-TOAST-FINAL-RUN.zh-CN.md` |

## Web 提取（selectors / timing）

来源：`index.html:92-95`、`styles.css:174-191`、`src/ui/panels.js`、`src/presentation/battle.js`、`src/modes/*` countdown。

| 节点 | CSS / 行为 |
|---|---|
| `#toast` | `top:24%` 居中；字号 24px bold；`text-shadow:3px 3px 0 #000`；`opacity` 过渡 0.15s；显示后 **900ms** 淡出 |
| `#pops` / `.pop` | 字号 30px bold；同硬阴影；`animation:popUp 1.1s`（0% scale.6→15% 1.15/-14px→100% 1/-90px op0）；生成位 `left:45–55%` `top:32%`；池化回收 **1200ms** |
| `#countN` | 全屏居中；字号 **110px**；色 `#ffd23f`；阴影 6px；步进 **750ms**；`GO!` 停留约 **450–500ms** |
| `#finalRun` | `top:42%`；底 `rgba(3,5,10,.88)`；上边 `#ff3541` 3px / 下边 `#4adfff` 3px；左右虚线；文案 `MATCH POINT PHASE` / `FINAL RUN` / `最后冲刺`；动画 **2.35s**，约 **2400ms** 后摘 class |
| `triggerFinalRun` | 仅 `mode==="battle"`；`max(me,op)` 跨 **90** 分触发一次；伴随 toast `FINAL RUN · me : op` |

## PIT-04 检索

| 已有 | 归属 | 本项策略 |
|---|---|---|
| `WebParityHudRenderer` / `TrainingGymHudPlaceholder` | AGY · 赛中比分 HUD | **不改**；本项是独占叠层，不抢右上角比分控件 |
| `AiBAReplayCinemaHud` / Pause / FormalMenu | 他人 WIP / 既有 | 不碰 |
| Confetti / HeroMoment / CourtProps | GRK-14/16/19 | 不接线改写 |

## 接线（不碰脏共享文件）

- `RuntimeInitializeOnLoadMethod(AfterSceneLoad)` 自动挂载（DontDestroyOnLoad）
- 订阅既有 `RackRushSession.NoticePublished` / `SnapshotPublished`（**不**改脏 Session/Driver）
- 暂停：`GrkVenueFxLifecycle.IsGameplayFrozen` ≡ `IsGameplayPaused \|\| IsInMenu`（PIT-02，不碰 timeScale）
- 切场/新 run：`ResetOnSwitch` 清 toast/pops/countdown/finalRun 残留

## 事件钩子（诚实）

| 效果 | 真源 | 启发式 |
|---|---|---|
| 得分飘字 | `NoticePublished` + `ShotResolved` 且 `made\|\|points>0` → `PopScore("+"+pts)` | 颜色：≥10 金 / ≥3 深绿 / 其余霓虹绿（非 Web 全部分型） |
| Toast | 公开 `ShowToast`；FINAL RUN 触发时自动 toast | 未把 Web 全量 cheer/PA 文案接完 |
| 3-2-1 | 公开 `StartMatchCountdown` | **未**自动卡死开赛（否则会在可出手局上叠纯装饰倒计时）；验图 ForceShow |
| FINAL RUN | `SnapshotPublished` 在 `PercentBattle` 下 `max(me,op)` 跨 90 | 与 Web `battleScoreCallout` 同分界；其它模式不触发 |

## 渲染路径

- **运行时玩家路径**：`OnGUI` + `WebParityHudRenderer.DrawShadowLabel/FillRect`（F1 CSS 几何；含中文「最后冲刺」）
- **批处理验图路径**：`CompositeOntoRgb` LED 点阵烘焙（相机透明四边形在 Capture 时关闭，避免双绘）；帧上标 `GRK31 DIAGNOSTIC`；中文在 LED 路径降级为 `ZUIHOU CHONGCI`

## 自检

- 状态：**PASS**（smoke 10/10 · shots 6/6 · web stills 2）
- `artifacts/grk-31/verify-log.txt` / `grk-31-verify.md`
- 实拍 720×1280（诊断 ForceShow，已标注）：
  - `01-toast.png`
  - `02-score-pop.png`
  - `03-countdown-3.png`
  - `04-countdown-go.png`
  - `05-final-run.png`
  - `06-pause-freeze.png`
- Web 对照：复制既有 `web_indoor` / `web_theater90s`；**本回合未新开浏览器抓动态帧**
- 编译/有图验证：`artifacts/grk-31/unity-grk31.log`（**未**加 `-nographics`，PIT-07）· EXIT 0 · 无 `error CS`
- 早期 `-nographics` 编译试跑曾出灰图，已用无 `-nographics` + RGB 合成重出

## 诚实残差

1. 验图是 **LED 点阵诊断烘焙**，不是运行时 OnGUI 真字形；中文「最后冲刺」在诊断帧为拼音占位。
2. 倒计时未接入各模式开赛状态机（避免在可玩局里空叠装饰）；需模式侧之后调用 `StartMatchCountdown`。
3. Toast/飘字文案远少于 Web（未接 PA/DJ/热手全表）。
4. FINAL RUN 只挂 Percent Battle 跨 90；Rack-rush 关卡名里的 “FINAL RUSH” 文案是另一套，未混接。
5. 批处理代理地板，无完整场馆/球员；未跑完整真机一回合。
6. 未改脏 HUD / menu / session / driver / mats / TASKS / bulletin / VenuePresetManager。

## 复跑

```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit \
  -projectPath "UnityProject" \
  -logFile "artifacts/grk-31/unity-grk31.log" \
  -executeMethod AiBA.Content.Editor.Grk31MatchPopsVerify.RunGrk31
```

（有图路径不要加 `-nographics`。）
