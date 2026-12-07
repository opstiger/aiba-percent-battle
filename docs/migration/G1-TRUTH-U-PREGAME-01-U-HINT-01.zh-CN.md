# G1 六件真源包：`U-PREGAME-01` & `U-HINT-01`（2026-12-07）

- **规则依据**：[迁移阶段金标准 v1.0](MIGRATION-GOLDEN-STANDARD.zh-CN.md) §5
- **对应卡片**：[DEVICE-9-CARDS](DEVICE-9-CARDS.zh-CN.md)
- **实测包号基准**：`1.0.26 (36)`（`a61de62e`）
- **冻结 Web 真源**：`71d3509`（v2.49.16，`src/` + `styles.css`）
- **实现人 / 独立复核人**：AGY / Marvis（**本文件仅盘点真源，未修改任何代码**）

---

## 一、`U-PREGAME-01` 倒计时与入场热身（P1）

### 1. Web 行为（文件:行 + 函数名 + 关键常量 + 状态机）
- **投篮机开局接入点**：`src/modes/rack-rush.js:308-352`
  - `:308-310` 开局先 `glideTo(..., 1.25s)`，随后调 `startPreGameShow({mode:"rackrush"}, () => variant==="speed100" ? startRackRushSpeed() : startRackRushLevel(0))`；
  - `:312-337` `startRackRushSpeed()` / `startRackRushLevel(0)` 先显示模式标语 `900ms`（`SPEED 100 / 百分竞速` 或 `L1 / 关名`），后调 `countdownRackRush(3)`；
  - `:338-352` `countdownRackRush(n)` 按 `650ms` 步进播放 `3 → 2 → 1 → GO!`，`GO!` 停留 `450ms` 后隐藏，并置 `G.state = "rackrush"; G.running = true;` 开放输入与发球。
- **赛前入场演出**：`src/presentation/pregame.js:334-366, 969-1061`
  - `:334-366` `pregameBuildShots(opts)` 构造 2 幕赛前分镜：
    - 常规场馆：第 1 幕 `dunk` + `dunkBulletCam`（`dur = 3.10s`），第 2 幕有对手时 `dance`（`2.85s`）或单人时 `shoot`/`dance`（`2.90s`），总时长 **约 `6.0s`**；
    - 鲜花草甸（`flowerCourt`）：`meadowHitchcock`（`5.2s`）+ `dunk`（`3.10s`），总时长 **`8.30s`**。
  - `:981-996` `startPreGameShow(opts, done)`：记录演员快照、设 `G.state = "pregame"`、锁死交互（`G.running = false; G.canShoot = false; G.charging = false`）、显示跳过键 `pregameSkipButton(true)`；
  - `:1009-1026` `finishPreGameShow()`：恢复演员快照、重置相机 FOV（`50°`）、隐藏跳过键 `pregameSkipButton(false)`，以 `0.75s` `glideTo` 回到开球机位后触发 `cb()`。

### 2. CSS / DOM（几何、位置、显隐条件）
- `src/presentation/pregame.js:971-978` `#pregameSkip`：
  - 类名 `btn sm`，文案 `"跳过 ≫"`；
  - 内联定位：`position:fixed; right:calc(14px + env(safe-area-inset-right,0px)); bottom:calc(22px + env(safe-area-inset-bottom,0px)); z-index:60; pointer-events:auto; opacity:.86; margin:0`；
  - 同时绑定 `pointerdown` 与 `click`，任一事件触发即执行 `if (PREGAME.on) finishPreGameShow()`。
- `#countN`：居中大字层展示 `3`、`2`、`1`、`GO!`。

### 3. 运行时覆盖清单（谁最后写 & 实证卡点）
- `Grk34MatchCountdownHook.cs:25-64` 通过 `[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]` 自动挂载 `DontDestroyOnLoad`：
  - **卡点 1**：`:48, 57` **硬编码 `session.Mode == GameModeKind.PercentBattle`**，导致 `RackRushClassic`、`RackRushSpeed100`、`ThreePointContest` 开局完全跳过 `StartMatchCountdown(3)`；
  - **卡点 2**：`WebParityMatchPopsController.StartMatchCountdown(3)`（`:307-315`）已具备 `3-2-1-GO!` 渲染能力，但倒计时期间并未锁定 `TrainingGymRackRushDriver` 的出手输入；
  - **卡点 3**：全工程无对应 Web `startPreGameShow` / `pregameSkipButton`（`src/presentation/pregame.js`）的赛前入场分镜演出与左下/右下「跳过 ≫」控制逻辑，此前 12-06 审计“功能等价放过”已按金标准 §1 作废。

### 4. 资源来源判定
- 复用现有 `TrainingGymCameraRig` 相机控制、`WebParityMatchPopsController` 倒计时 HUD、既有球员热身/投篮/扣篮动作（`dunk_air_jordan` 等）与音效，**无新增外部 3D/贴图资产需求**。
- 注：如首版入场演出在分镜数量或舞蹈细节上相对 Web 1066 行存在删减，必须在交付说明与差异表按金标准 R3 如实登记，不得以“功能等价”掩盖差异。

### 5. Unity 消费点与执行顺序
1. **正式开局（`TrainingGymRackRushDriver.StartSession` / `runId` 切换）**：对 `RackRushClassic`、`RackRushSpeed100`、`PercentBattle`、`ThreePointContest` 统一触发赛前状态机：`PregameShow` → `Countdown (3-2-1-GO)` → `Playing`；
2. **新增 `PregameShow` 控制器（单一相机/演出写入者）**：
   - `PregameShow` 期间锁定玩家出手输入，接管入场镜头分镜（常规场馆总时长对齐 Web `6.0s ± 10%`），并于首帧同步呈现右下角「跳过 ≫」按钮（出现后 1s 内可点）；
   - 点击「跳过 ≫」立即终止演出、还原角色站位并在 `0.75s` 归位相机，随即进入倒计时/开球；
3. **倒计时门禁收敛（`Grk34MatchCountdownHook` + `WebParityMatchPopsController`）**：解除 `PercentBattle` 单一限制，改为在 `RackRushClassic`、`RackRushSpeed100`、`PercentBattle` 入场收尾后统一单点调用 `StartMatchCountdown(3)`，直至 `GO!` 才放开 `CanAcceptMotionInput`。

### 6. 验收动作与阈值
- **验收动作**：投篮机 `classic` 与 `speed100` 各从正式菜单开一局，录开局 8 秒；另测开局立即点「跳过 ≫」。
- **阈值**：
  - 两模式均出现 `3-2-1-GO`；
  - 入场镜头时长与 Web 分镜总时长（`6.0s` / `flowerCourt 8.3s`）差 `≤ 10%`；
  - 跳过键在出现后 `1s` 内可点且立即开放后续开球流程。

---

## 二、`U-HINT-01` 蓄力提示寿命（P1 · 按 D-01 产品差异执行）

### 1. Web 行为（文件:行 + 函数名 + 关键常量 + D-01 差异口径）
- `src/ui/onboarding.js:127-161`：
  - **新手浮窗气泡（6 秒寿命）**：`:144-146`
    ```js
    if (!seen.hold && playing() && G.canShoot && !G.charging) {
      if (!holdShownAt) { holdShownAt = Date.now(); tip('按住屏幕蓄力 · 松开出手', 6000); }
    }
    ```
    只在首次满足条件时弹 **1 次**（`6000ms` 后自动消失），且玩家一旦开始蓄力即 `mark("hold"); hideTip();`（`:161`）。
  - **底部常驻提示 `#hint`**：`:128, 151-157`
    - Web 设 `HINT_AFTER_SHOTS = 12`，每次起手 `seen.shots = (seen.shots | 0) + 1; persist();`，达标后 `mark("hintDone")`，并写 `document.documentElement.dataset.hintLearned = seen.hintDone ? "1" : "0"`（持久化至 `localStorage`）。
  - **D-01 激活产品差异**（[DEVICE-9-CARDS](DEVICE-9-CARDS.zh-CN.md) 附录 A）：按虎哥真机要求，收起阈值由 Web `12 球` 调整为 **成功出手/命中 `2 次`** 跨局持久化永久收起，正式登记为 **iOS 产品差异**。

### 2. CSS / DOM（几何、位置、显隐与淡出）
- `styles.css:54`：`#hint { position:absolute; bottom:max(14px, env(safe-area-inset-bottom)); left:50%; transform:translateX(-50%); ... }`
- `styles.css:576-577`（`@media (max-width:600px)`）：`bottom:max(6px, env(safe-area-inset-bottom)); font-size:11px; line-height:1.25; width:calc(100vw - 24px); opacity:.78;`；体感就绪时隐藏。
- `styles.css:959`：`html[data-hint-learned="1"] #hint { opacity:0; pointer-events:none; transition:opacity .6s ease }`（达标后 0.6s 淡出并跨局保持不显示，重看新手引导时清零）。

### 3. 运行时覆盖清单（实证三大代码 Bug）
1. **Bug 1（`WebParityHudRenderer` 从不读 `hintDone`）**：`TrainingGymHudPlaceholder.cs:242-252` 每帧无条件构造 `bottomHint` 并传入 `WebParityHudRenderer.DrawInGameHud`（`:273`）；`WebParityHudRenderer.cs:320, 330` 只判断 `!string.IsNullOrEmpty(bottomHint)`，导致底部 `"按住屏幕蓄力 · 松开出手 · 停在绿色甜区"` **永远绘制不消失**。
2. **Bug 2（`AiBAModeInfoAndOnboardUI.cs:374` 计数既不跨局持久化也未接 D-01）**：`:374` 仅在单局内判断 `if (seen.sweet != 0 && seen.hintDone == 0 && shots >= 12) Mark(ref seen.hintDone);`，传参 `shots` 来自单局 `session.Attempts`（重开即归零），未按 D-01 累计成功 2 次持久化，且未向 HUD 暴露 `IsHintDone` 状态。
3. **Bug 3（新手 6s 气泡每帧刷新计时器导致永不消失）**：`AiBAModeInfoAndOnboardUI.cs:347-348` 每次 `Tick` 在未按住前都无保护重复调用 `ShowTip(..., 6000f, mode)`，不断重置 `tipUntil = Time.unscaledTime + 6.0f`（缺少 Web `:145` 的 `holdShownAt` 一次性守卫），致使 6 秒自动消失完全失效。

### 4. 资源来源判定
- 纯本地 `PlayerPrefs` 持久化与 HUD 显隐/透明度控制，**无新增外部资产需求**。

### 5. Unity 消费点与执行顺序
1. **`AiBAModeInfoAndOnboardUI.cs`**（单一引导状态与持久化写入者）：
   - 增加 `holdTipShownThisSession` 守卫，确保 `"按住屏幕蓄力 · 松开出手"` 仅首触发 1 次、`6.0s` 后如期自动消失；
   - 增加跨局持久化的 `successfulHintShots`（每次真实成功命中/成功蓄力出手计入 1 次，达 `>= 2` 按 D-01 置 `seen.hintDone = 1` 并保存 `PlayerPrefs`；`ResetOnboarding()` 时同步清零）；
   - 暴露 `public bool IsHintDone => seen.hintDone != 0;` 与 `public float BottomHintAlpha`（触发 `hintDone` 后 `0.6s` 平滑淡至 `0`，之后恒为 `0`）。
2. **`TrainingGymHudPlaceholder.cs:242-276` + 命中通知**：
   - 将成功命中事件接入 `onboard.RecordSuccessfulShotForHint()`；
   - 在生成 `bottomHint` 时读取 `onboard.IsHintDone`：若已学成且淡出结束，传入 `string.Empty`（淡出期间乘以 `BottomHintAlpha`）。
3. **`WebParityHudRenderer.cs:320-331`**：仅当 `!string.IsNullOrEmpty(bottomHint)` 时绘制底部提示，保持纯展示职责无状态冲突。

### 6. 验收动作与阈值
- **验收动作**：清除新手存档 → 进局先静置 6.5s 验证新手气泡自动消失 → 连投 3 球（达成 ≥2 次成功）→ 退出重启再进局开投。
- **阈值**：
  - 新手气泡在 `6s` 时自动消失（不因停手而被每帧续命）；
  - 达到 **D-01 阈值（2 次成功）** 后底部提示收起且之后不再出现；
  - 退出重进局跨局记忆生效。
