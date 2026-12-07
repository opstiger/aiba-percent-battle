# G1 六件真源包：`U-MENU-01` & `U-MODE-01`（2026-12-07）

- **规则依据**：[迁移阶段金标准 v1.0](MIGRATION-GOLDEN-STANDARD.zh-CN.md) §5
- **对应卡片**：[DEVICE-9-CARDS](DEVICE-9-CARDS.zh-CN.md)
- **实测包号基准**：`1.0.26 (36)`（`a61de62e`）
- **冻结 Web 真源**：`71d3509`（v2.49.16，`src/` + `styles.css`）
- **实现人 / 独立复核人**：AGY / Marvis（**本文件仅盘点真源，未修改任何代码**）

---

## 一、`U-MENU-01` 首页封面视频与下方遮罩（P0）

### 1. Web 行为（文件:行 + 函数名 + 关键常量 + 状态机）
- `src/assets-manifest.js:4-15`：`coverStars` 冻结数组共 5 组，每组均成对配置静帧与视频：
  - `k24`: `assets/aiba-covers/cover-k24.webp` / `cover-k24-lite.mp4`
  - `j23`: `assets/aiba-covers/cover-j23.webp` / `cover-j23-lite.mp4`
  - `a03`: `assets/aiba-covers/cover-a03.webp` / `cover-a03-lite.mp4`
  - `v15`: `assets/aiba-covers/cover-v15.webp` / `cover-v15-lite.mp4`
  - `t01`: `assets/aiba-covers/cover-t01.webp` / `cover-t01-lite.mp4`
- `src/ui/menu.js:8-55` `showMenu()`：
  - `:9` 设 `G.state = "menu"`；
  - `:14` 取封面对象 `cover`（`BOOT_COVER` 或从 `COVER_STARS` 随机抽 1 组）；
  - `:15-17` 渲染 `<div class="coverHero" style="background-image:url('${cover.cover}')">` 作为**不透明静帧托底**，内部叠放 `<video class="coverVideo" muted loop playsinline preload="none" data-src="${cover.coverVideo}">`；
  - `:54` 当 `!BOOT_GATE_ACTIVE` 时调用 `scheduleCoverVideo()`。
- `src/ui/loading.js:113-131` `stopCoverVideo()` / `startCoverVideo()` / `scheduleCoverVideo()`：
  - `:128-131` `scheduleCoverVideo()` 延迟 `900ms`（若有 `requestIdleCallback`，timeout `1600ms`）调用 `startCoverVideo()`；
  - `:120` 省流/2G/`prefers-reduced-motion` 下直接跳过视频，仅保留静帧托底；
  - `:123` 触发 `playing` 后为视频加 `.ready`（`opacity: 0 → 1`）并为 `.coverHero` 加 `.video-active`；
  - `:122, 126` 若 `3500ms` 内 `video.readyState < 2` 或出错，回退移除 `.ready` 与 `.video-active`，**任何时刻都不会露出底下的 3D 球场**。

### 2. CSS / DOM（几何、色值、字号、显隐条件、手机媒体查询）
- `styles.css:210-220`（通用 / 桌面）：
  - `#ov.cover-menu` / `#ovBox`：`background:#03040a`（不透明底色）。
  - `.coverHero`：`position:relative; width:100%; min-height:var(--app-height); background-size:cover; background-position:center; isolation:isolate; overflow:hidden`。
  - `.coverVideo`：`position:absolute; inset:0; z-index:0; width:100%; height:100%; object-fit:cover; object-position:center; filter:saturate(.97) contrast(1.04); opacity:0; transition:opacity .35s ease`。
  - `.coverVideo.ready`：`opacity:1`（**完全不透明 `1.0`，禁止半透明透底**）。
  - `.coverHero:before`（`z-index:1`）：`linear-gradient(90deg, rgba(3,5,9,.86), rgba(3,5,9,.59) 35%, rgba(3,5,9,.10) 68%, rgba(3,5,9,.36))`。
  - `.coverHero:after`（`z-index:1`）：`radial-gradient(ellipse 38% 30% at 100% 100%, #03040a 0%, rgba(3,4,10,.98) 58%, transparent 86%), linear-gradient(0deg, rgba(3,5,9,.72), transparent 34%, transparent 76%, rgba(3,5,9,.25))`。
  - `.coverHero.video-active .coverTitleLogo`（`:229`）：Logo `opacity: .94 → .58`，`transform: scale(.97)`，0.45s 过渡。
- **手机端媒体查询分支 `@media (max-width:820px)`**（`styles.css:221-224, 518`）：
  - `.coverHero`：`background-position: 62% center`（非 50% 居中）。
  - `.coverVideo`：`object-position: 62% center`（非 50% 居中）。
  - `.coverHero:before`：`linear-gradient(90deg, rgba(3,5,9,.68), rgba(3,5,9,.35) 48%, rgba(3,5,9,.08))`。
  - `.coverHero:after`：`linear-gradient(0deg, rgba(3,5,9,.79), rgba(3,5,9,.22) 46%, transparent 74%)`。
  - `.coverMenu`（`z-index:2`）：`padding: max(20px, env(safe-area-inset-*))`；`.coverTitleMark{width:min(250px,100%)}`；`.coverCredit{display:none}`。

### 3. 运行时覆盖清单（谁最后写像素 & 实证根因定性）
- 检索全工程 `UnityProject/Assets/AiBA/` 仅 `TrainingGymHudPlaceholder.OnGUI()`（`TrainingGymHudPlaceholder.cs:111, 384-395`）是主菜单封面与遮罩的唯一 GUI 绘制者（无其他 `OnGUI` 脚本，无 `DefaultExecutionOrder` 竞争）。
- 实际绘制顺序：`3D 场景相机` → `TrainingGymHudPlaceholder.cs:391` 绘 `coverVideo.CurrentTexture` → `TrainingGymHudPlaceholder.cs:394` 调 `formalMenu.Draw` → `WebExactMainMenuDrawer.cs:53-58` 绘纯色底（仅 `!hasCoverVideo` 时）与 `scrimTex`。
- **卡片猜测勘误 + 三大实证根因**：
  - *勘误*：卡片原猜测“遮罩画在视频之前（`:52`）”，实读 `TrainingGymHudPlaceholder.cs:391-394` 与 `WebExactMainMenuDrawer.cs:53-58` 证实**遮罩本身已画在视频之后**。真正让下方/全屏透出 3D 球场的三大代码根因是：
  1. **根因 1（核心 · 按 Marvis G1 复核 §3.1 订正）**：`MenuCoverVideoPlayer.cs:65` 创建 `new RenderTexture(720, 1280, 0, ARGB32)` 承接 `960×540`（16:9）横版片源，且**未设置 `player.aspectRatio`**。Unity `VideoPlayer.aspectRatio` 默认值为 `FitHorizontally`，导致 16:9 画面在 `720×1280` 纹理中仅占中间 `720×405`，**上下各留 ~437px 不透明黑边**；画面透出 3D 球场的唯一通道是下述根因 2 的 `0.72f` 半透明混合。
  2. **根因 2**：`TrainingGymHudPlaceholder.cs:390` 写死 `GUI.color = new Color(1f, 1f, 1f, 0.72f)`，强行给视频与上下黑边加 28% 透明度，导致实景 3D 球场直接穿透全屏。
  3. **根因 3（按 Marvis G1 复核 §3.2/§6-B 订正）**：Web 采用三层结构：**`coverHero` 静帧常驻托底（`cover-*.webp`） + `.ready` `0.35s` 淡入 + `3.5s` 超时回退保留静帧**；iOS 此前未导入任何 `cover-*.webp` 静帧资源，视频 `Prepare()` 期间 `HasActiveVideo == false`（`MenuCoverVideoPlayer.cs:28`），`WebExactMainMenuDrawer.cs:55` 仅画 `0.96f` 半透明底色且缺少手机端 `62% center` 水平取景偏移。
- **`R-01` 集成 owner 口径定案（回 Marvis §8.2）**：本轮 G4 验收目标设备锚定 iPhone 竖屏手机端（逻辑宽度 `< 820pt`），故以 `@media (max-width:820px)` 移动端分支与 `62% center` 裁剪作为唯一验收基准；桌面 / iPad 宽屏（`≥ 820pt`）分支不在本轮 G4 范围内，已登记为本里程碑平台口径差异。

### 4. 资源来源判定
| 资源 | Web 引用 | Unity 现状 | 判定 | 工具与成本 |
| --- | --- | --- | --- | --- |
| 5 支封面视频 | `assets/aiba-covers/cover-{k24,j23,a03,v15,t01}-lite.mp4` | `StreamingAssets/AiBA/Videos/cover-*-lite.mp4` | **已有源文件** | 0 成本 |
| 5 张封面静帧 | `assets/aiba-covers/cover-{k24,j23,a03,v15,t01}.webp`（83–102 KB） | 缺失 | **需转制** | Unity 默认贴图导入器不直接识别 WebP，用 `ffmpeg` / `sips` 无损转为 PNG 存入 `Resources/AiBA/Covers/cover-*.png`，按同 ID 与视频成对绑定（耗时 < 1 分钟，零重建） |
| 品牌 Logo | `assets/aiba-brand/aiba-percent-battle-logo-v3.png` | `Resources/AiBA/UI/aiba-percent-battle-logo-v3` | **已有源文件** | 0 成本 |

### 5. Unity 消费点与执行顺序
1. `MenuCoverVideoPlayer.Awake()`（`:31-35`）：随机选定 1 组封面 ID（静帧与视频必须同人），加载对应静帧 `Texture2D`，初始化尺寸匹配视频源比例的 `RenderTexture`（或设置 `VideoAspectRatio.FitOutside` / `Stretch` + 按 `960×540` 计算 `62% center` 裁剪 UV），调用 `player.Prepare()`；
2. `TrainingGymHudPlaceholder.OnGUI()`（`:384-395`）：调 `coverVideo.SetMenuVisible(...)` 后统一进入 `formalMenu.Draw` → `WebExactMainMenuDrawer.Draw` 按以下唯一栈序绘制：
   - **L0**：全屏不透明底 `#03040a`（alpha = `1.0`），彻底封死 3D 球场；
   - **L1**：当前球星静帧托底（`62% center` 等比铺满裁切，alpha = `1.0`）；
   - **L2**：当 `HasActiveVideo == true`（首帧就绪后 0.35s 淡入到 alpha = `1.0`，禁止 `0.72f`），按 `62% center` 等比铺满裁切绘视频 RT；
   - **L3**：全屏 `scrimTex`（按 `styles.css:222-223` 手机分支：左侧 `0.68 → 0.35@48% → 0.08`，底部 `0.79 → 0.22@46% → 0@74%`）；
   - **L4**：Logo（视频就绪后 alpha 降至 `0.58`）与菜单按钮层。

### 6. 验收动作与阈值
- **验收动作**：冷启动进首页，在 `1s / 6s / 15s` 各截 1 张；另人为延迟视频准备（慢加载状态）截 1 张。
- **阈值**：
  - 下方 20% 区域平均亮度 ≤ Web 同位置 `+8/255`；
  - 截图 header 以下 60% 区域与同场馆实景图相关度 `< 0.3`；
  - 视频未就绪帧显示对应球星静帧且 0% 露出球场。

---

## 二、`U-MODE-01` 投篮机入口与子模式（P0）

### 1. Web 行为（文件:行 + 函数名 + 关键常量 + 状态机）
- **一级入口**：`src/ui/menu.js:29` 首页金色主按钮「RACK RUSH / 开始闯关 »」调用 `goDiff('rackrush')`；说明弹窗 `showModeInfo('rackrush')`（`:66-73`）明示“进入后先选难度，再选择子模式：**闯关挑战** 或 **百分竞速**”。
- **难度选择页**：`src/ui/setup.js:32-56` `goDiff(mode, quiet)` 设 `G.mode = mode`、`G.state = "diff"`，渲染选人、球场、体感、3 档难度按钮（`easy/normal/hard`），点击后调用 `pickDiff(key)`。
- **投篮机子模式分流**：`src/ui/pregame.js:40, 67-69` `pickDiff(key)` 内部：
  ```js
  if (G.mode === "rackrush") { G.opponents = []; global.showRackRushIntro(); return; }
  ```
- **子模式选择页 `showRackRushIntro()`**（`src/modes/rack-rush.js:253-275`）：
  - `:256, 261` 渲染 5 个投篮点单选（`RACKS` 0..4，`.rushSpots`）；
  - `:262-269` 渲染 2 张子模式卡（`.rushModeGrid`）：
    - `LEVEL RUN` / **闯关挑战**：`startRackRushFromPicker('classic')`（普通 2 分，花球 3 分，逐关达标进入 FINAL RUSH）；
    - `SPEED 100` / **百分竞速**：`startRackRushFromPicker('speed100')`（普通球 3 分，彩球 4 分，先冲到 100 分）；
  - `:271` 底部「返回设置」按钮调 `goDiff('rackrush', true)`。
- **关键常量与开局规则**：
  - `src/data/game-config.js:42`：`RACK_RUSH_SPEED_TARGET = 100`；
  - `src/modes/rack-rush.js:290`：`rivals.forEach(rival => { rival.active = false; rival.g.visible = false; })`（**百分竞速无对手**）；
  - `src/modes/rack-rush.js:312-323` `startRackRushSpeed()`：`G.timer = 0`（正计时），`rush.target = 100`，居中显示 `SPEED 100 / 百分竞速`，`900ms` 后倒计时 `countdownRackRush(3)`；
  - `src/modes/rack-rush.js:353-358` `rackRushShot()`：`money = (rush.shotNo + 1) % 5 === 0`；`speed100` 下 `val = money ? 4 : 3`，`bonus = 0`；`classic` 下 `val = (money ? 3 : 2) + (finalTen ? 1 : 0)`；
  - `src/modes/rack-rush.js:362` `rackRushBarHidden()`：`speed100` 下前 3 球显示投篮条（`rush.shotNo >= 3` 后隐藏）；
  - `src/gameplay/shots.js:617-630`：`ending = isRackRushSpeed(rush) && rush.total >= RACK_RUSH_SPEED_TARGET`（`:625`）触发立即 `finishRackRushSpeed(b)`（`:630`）停表结算。

### 2. CSS / DOM（几何、色值、字号、显隐条件、手机媒体查询）
- `styles.css:479-494`（桌面 / 通用）：
  - `.rushSpots>div`：`display:grid; grid-template-columns:repeat(5, minmax(0, 1fr)); gap:5px`；未选 `background:#1b222e; border:1px solid #3d4758; min-height:36px; color:#d1dfec; font-size:11px`；选中 `border-color:#ffd23f; background:#46391d; color:#ffe18a`。
  - `.rushModeGrid`：`display:grid; grid-template-columns:1fr 1fr; gap:10px; margin:12px 0`。
  - `.rushModeCard`：`min-height:156px; padding:14px 12px; background:#151922; border:3px solid #000; box-shadow:0 0 0 2px #454e5c`；顶部 3px 高亮条（闯关 `#ffd23f`，`.speed` `#7CFC6B`）；eyebrow `9px bold #77e7ff letter-spacing:2px`；标题 `20px`（`#ffd23f` / `.speed #7CFC6B`）；说明 `11px #c9d8e7`。
- **手机端媒体查询分支 `@media (max-width:600px)`**（`styles.css:523`）：
  - `.rushModeGrid { grid-template-columns: 1fr }`（手机端为**单列上下两张卡片**，非桌面双列）；
  - `.rushModeCard { min-height: 118px }`；
  - `.rushModeCard b { font-size: 18px }`。

### 3. 运行时覆盖清单（谁最后写 & 差异登记）
- **一级入口**：`WebExactMainMenuDrawer.cs:183-184` 金色主按钮写死 `onEnterMode?.Invoke(GameModeKind.RackRushClassic)`，调用 `AiBAFormalMenuController.EnterMode`（`:867-871`）进入 `Page.Difficulty`。
- **缺失的子模式页**：`AiBAFormalMenuController.cs:16` 枚举 `Page { Main, Difficulty, Locker, Custom, Gear, Venues }` **缺少 `RackRushSubMode`**；`:325-335` 难度页底部主按钮直接触发 `startGame()`，完全绕过 `showRackRushIntro` 子模式选择，导致 `GameModeKind.RackRushSpeed100` 成为菜单无入口的“孤岛模式”。
- **规则与对手节点现状**：
  - `ClassicRackRush.cs:86, 200, 418-423, 559, 609` 已完整实现 `RackRushSpeed100`（`Speed100Target = 100`、普通 3 / 彩球 4、达标即 `FinishSingleStageRun(passed: true)`）；
  - `TrainingGymHudPlaceholder.cs:168, 197, 209, 415` 已具备 `RackRushSpeed100` HUD/结算文案；
  - `PercentBattleOpponentVisualController.cs` 仅随 `PercentBattle` 激活，切入 `RackRushSpeed100` 时须确保对手根节点保持失活（`activeInHierarchy == false`）。
- **D-02 平台差异正式登记**：`WebExactMainMenuDrawer.cs:204-206` 中的「PRACTICE / 自由练习（五点热身）」磁贴为 Web 封面没有的入口；按 [DEVICE-9-CARDS](DEVICE-9-CARDS.zh-CN.md) 附录 A **D-02 默认决策**予以保留，正式登记为 **iOS 平台入口差异**（Web 桌面入口在别处）。

### 4. 资源来源判定
- 纯 UI 排版路由与既有 `ClassicRackRush` 规则复用，**无新增外部模型、贴图或音频资源需求**（100% 复用现有字体、切角卡片纹理与音效）。

### 5. Unity 消费点与执行顺序
1. `WebExactMainMenuDrawer.cs:183-184`：点击金色「开始闯关 »」→ `EnterMode(GameModeKind.RackRushClassic)` → 打开 `AiBAFormalMenuController.Page.Difficulty`；
2. `AiBAFormalMenuController.DrawDifficulty`（`:238-340`）：选定难度；若当前模式属于投篮机家族（`RackRushClassic` / `RackRushSpeed100`），底部主按钮改为跳转新增 `Page.RackRushSubMode`（不直接开局）；
3. `AiBAFormalMenuController.DrawRackRushSubMode`（新增方法，1:1 复刻 `showRackRushIntro`）：
   - 渲染 5 个投篮点单选行（`.rushSpots`）并把所选点位写入驱动；
   - 渲染手机单列双卡（`.rushModeGrid` @ `max-width:600px`）：
     - `LEVEL RUN · 闯关挑战` → `driver.SelectMode(GameModeKind.RackRushClassic)` + `startGame()`；
     - `SPEED 100 · 百分竞速` → `driver.SelectMode(GameModeKind.RackRushSpeed100)` + `startGame()`；
   - 渲染「返回设置」按钮 → 回到 `Page.Difficulty`；
4. `TrainingGymRackRushDriver` + `ClassicRackRush` + `PercentBattleOpponentVisualController`：进入 `RackRushSpeed100` 时确保对手节点 `activeInHierarchy == false`，普通球 +3、每第 5 球彩球 +4，总分 ≥ 100 立即停表结算。

### 6. 验收动作与阈值
- **验收动作**：首页点金色「开始闯关 »」→ 难度页点下一步 → 子模式页核对「闯关挑战 / 百分竞速」两卡 → 点「百分竞速」开打 → 打满 100 分。
- **阈值**：
  - 主按钮进入后 100% 落在投篮机流程；
  - 子模式页两选项均可点（且 5 投篮点可选、「返回设置」可回难度页）；
  - 百分竞速开打后对手节点 `activeInHierarchy == false`；
  - 到 100 分立即停表进入结算。
