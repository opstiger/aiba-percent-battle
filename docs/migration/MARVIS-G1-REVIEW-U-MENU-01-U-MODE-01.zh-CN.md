# G1 真源包独立复核记录 — U-MENU-01 / U-MODE-01

- 复核人：MARVIS（大包 D，文件域 `docs/migration/MARVIS-*`）
- 复核类型：G4 前置技术复核（对 G1 真源包结论的独立重放，非签字）
- 复核时间：2026-12-07 15:2x
- 被复核文档：`docs/migration/G1-TRUTH-U-MENU-01-U-MODE-01.zh-CN.md`（144 行，提交 42abb73e 新增）
- 规则基线：`docs/migration/MIGRATION-GOLDEN-STANDARD.zh-CN.md` v1.0
- 只读约束遵守情况：未修改 `src/**`、未修改 `UnityProject/Assets/AiBA/**`、未触碰 36 包工程文件

## 0. 复核结论

**两层结论，必须分开看。**

**实现层（提交 1c8afa1f，15:10:36）：三项根因 + 子模式流程均已闭环，且修法质量高于真源包描述。** 逐条实证见 §3–§5。核心事实：RT 已改为 960×540 原生尺寸 + `aspectRatio=Stretch`（黑边根除）、静帧托底已落地且 5 张 PNG 真实存在于 `Resources/AiBA/Covers/`、0.35s 淡入与 Web `transition:opacity .35s` 等值、遮罩已按 `styles.css:222-223` 逐值复刻为双层 alpha 合成、`Page` 枚举已加 `RackRushSubMode` 且流程真接通（含 Editor 断言）。

**文档层：真源包仍需更正两处表述。** ① 根因 1 称 RT 上下「各留 ~437px **透明**空带」为机理错误，实为不透明黑边，透出球场的唯一通路是 0.72f 单层 alpha；② 根因 3 把 Web 简化为「无静帧资源」，漏掉「静帧常驻 + 0.35s 淡入 + 3.5s 超时回退」三层结构。文档错误不阻塞实现，但**按金标 §2「能回答 Web 哪一行」，错的引用会误导后续所有引用者，必须改。**

**操作结论：G4 可以开跑，但绝不能用 36 包。** 36 包构建于 12:54:28，1c8afa1f 提交于 15:10:36，**36 包不含本次实现**，13:29 症状在 36 上必然复现。G4 必须等 1c8afa1f 之后的新构建包（37+），并在记录中写死包版本号与构建时间。

命中率口径：文档层 11/12 精确命中（第 9 项机理错误），实现层 12/12 全部闭环。剩余待办：文档层 2 处更正（§6-A / §6-B，纯文字改动），遗留风险 4 项（§8.2，其中 R-01 设备口径需集成 owner 决策）。

## 1. 基线与包号锚定（已自行核验，未采信对方截图）

| 项 | 实测值 | 来源 |
|---|---|---|
| HEAD（复核时实测） | c0a76115，12-07 15:14:31 | `git log` |
| a61de62e | HEAD 祖先，12-07 12:58:21，仅改 `ProjectSettings.asset` 版本号 + 迁移 tracker | `git log` |
| 3321b629 | HEAD 祖先，12-07 14:56，分配 10 张 device parity 卡、确认 1.0.26 (36) | `git log` |
| 36 包版本 | CFBundleShortVersionString=1.0.26，CFBundleVersion=36 | `UnityProject/Builds/NightSprint-iOS/Info.plist` |
| 36 包构建时间 | 2026-12-07 12:54:28 | Info.plist |
| 36 包 Data/Raw | 存在，封面视频 cover-a03-lite / cover-j23-lite / cover-k24-lite 三支均在 | 包内目录 |
| 42abb73e 之后提交（共 6 个） | 3ceb69d3 15:05:31、b673bd07 15:05:46、556d5c76 15:07:14、4633a31a 15:07:28、**1c8afa1f 15:10:36**、c0a76115 15:14:31 | `git log 42abb73e..HEAD` |
| **1c8afa1f（关键）** | `feat(parity): implement U-MENU-01 cover hero and U-MODE-01 Rack Rush sub-mode flow`，23 files / +1094 / −54 | `git show --stat` |
| B3 提交 12e0b567 | 13:20:08，晚于 36 构建 12:54:28 → 36 包不含 B3 七馆精修 | `git log` |

推论（两条，缺一不可）：

1. **13:29 症状复现必须锚定 36 包。** 36 是唯一承载旧缺陷的既有包，用 HEAD 行为反推 36 会得出错误结论。
2. **G4 验收必须用 1c8afa1f 之后的新包。** 36 包构建 12:54:28 < 1c8afa1f 15:10:36，实现不在 36 内；拿 36 跑 G4 等于验收旧代码，必然判错。截至复核时工作区尚无 37 包，`UnityProject/Builds/NightSprint-iOS/Info.plist` 仍为 1.0.26 (36)。

## 2. U-MENU-01 逐行核对（12 项抽查）

| # | 真源包断言 | 实核结果 | 判定 |
|---|---|---|---|
| 1 | `MenuCoverVideoPlayer.cs:65` 建 `new RenderTexture(720,1280,0,ARGB32)` 承接 960×540 片源 | 行号与构造参数一致 | 命中 |
| 2 | 同一处未设 `player.aspectRatio` | 全文件无 `aspectRatio` 赋值 | 命中 |
| 3 | `TrainingGymHudPlaceholder.cs:390` 写死 `GUI.color = new Color(1f,1f,1f,0.72f)` | 行号与常量逐字符一致 | 命中 |
| 4 | `TrainingGymHudPlaceholder.cs:391` 绘视频 | 一致 | 命中 |
| 5 | `TrainingGymHudPlaceholder.cs:394` 调 `formalMenu.Draw` | 一致 | 命中 |
| 6 | 绘制顺序：3D 场景相机 → 视频 → formalMenu | 与 4/5 行序一致 | 命中 |
| 7 | `WebExactMainMenuDrawer.cs:53-58` 绘纯色底与 scrimTex | 一致 | 命中 |
| 8 | 卡片原猜测「遮罩画在视频之前」勘误成立 | 成立（遮罩在视频之后覆盖） | 命中 |
| 9 | RT 上下「各留 ~437px 透明空带」 | **不成立**，见 §3 | **偏差** |
| 10 | 全工程无封面静帧图片资源 | iOS 侧成立；Web 侧表述不完整，见 §4 | 部分成立 |
| 11 | `Page` 枚举缺 RackRushSubMode；难度页主按钮走 `pregame.OpenIntro(...)` | `AiBAFormalMenuController.cs` 枚举为 `{Main,Difficulty,Locker,Custom,Gear,Venues}`，主按钮确走 OpenIntro | 命中 |
| 12 | `WebExactMainMenuDrawer.cs:183-184` 金色主按钮写死 `RackRushClassic`；`:204-206` 自由练习磁贴按 D-02 保留并登记差异 | 两处行号与内容一致 | 命中 |

命中率 11/12（第 9 项为机理错误，第 10 项为表述不完整）。

## 3. 实现层实证（提交 1c8afa1f，本复核核心）

复核方法：直接读 HEAD 源码，不看 AGY 说明、不采信截图。

### 3.1 根因 1（比例/黑边）—— 已闭环，修法强于建议

| 项 | 36 包旧实现 | HEAD 新实现 | Web 对照 |
|---|---|---|---|
| RT 尺寸 | `new RenderTexture(720,1280,0,ARGB32)`，与 960×540 片源非同比例 | `MenuCoverVideoPlayer.cs:105` `new RenderTexture(SourceWidth, SourceHeight, 0, RenderTextureFormat.ARGB32)`，即 960×540 **原生同比例** | `styles.css:218` `object-fit:cover` |
| 比例策略 | 未设 `aspectRatio`，默认补黑边 | `:109` `player.aspectRatio = VideoAspectRatio.Stretch` | cover 裁切等效 |
| 结果 | RT 上下各 437px 不透明黑边 | **黑边根除**（RT 同比例 + Stretch 双保险） | — |

评价：原建议「设 aspectRatio 消除黑边」被采纳，且额外把 RT 改为原生尺寸——**这是更彻底的修法**，因为即使 aspectRatio 生效，非同比例 RT 仍会因采样而损失锐度。应记 AGY 一分。

### 3.2 根因 3（Prepare 期裸露）—— 已闭环，等效实现已具备

| Web 层 | Web 证据 | HEAD 实现 | 判定 |
|---|---|---|---|
| 静帧常驻底图 | `.coverHero{background-size:cover}` + 5 张 webp | `MenuCoverVideoPlayer.StaticCoverTexture` + `CurrentTexture`；`:83` `videoDir = StreamingAssets/AiBA/Videos` | 已补 |
| 静帧资源真实存在 | 仓库根 `assets/aiba-covers/*.webp` | `Assets/Resources/AiBA/Covers/cover-{a03,j23,k24,t01,v15}.png` **5 张齐全** | **已核验非空实现** |
| 0.35s 淡入 | `.coverVideo{transition:opacity .35s}` | `FadeInSeconds = 0.35f`，`Update()` 内 `Mathf.MoveTowards(..., 1f, unscaledDeltaTime/0.35f)` | 等值 |
| 视频就绪前置 | `.coverVideo{opacity:0}` → `.ready{opacity:1}` | `Update()`：`HasActiveVideo ? 淡入 : VideoFadeAlpha=0f` | 等效 |
| 3.5s 超时回退 | `loading.js:126` `if(video.readyState<2)fallback()` | **无显式计时器** | 见下 |
| 最差情况兜底 | fallback 后回落静帧 | `WebExactMainMenuDrawer.cs:52` 先绘 **Opaque #03040a floor**，再静帧，再视频 | 更优 |

关于「无 3.5s 超时计时器」的判定：**不登记为缺陷**。理由——Web 的超时是「一次性尝试失败即永久回落」，iOS 是「每帧检测 `HasActiveVideo`，未就绪就保持静帧、就绪即淡入」，属**持续重试型**，行为上严格优于 Web；且最底层有不透明 #03040a floor，任何情况下都不会露出 3D 场景。唯一残留风险：静帧 PNG 加载失败（`Resources.Load` 返回 null）时退到纯色底，视觉为深色空屏而非原始 3D 透出——需 G4 重放时删资源实测确认。

### 3.3 单写者收敛（原根因 2 的结构性前提）

`TrainingGymHudPlaceholder.cs:384` 注释明写：`WebExactMainMenuDrawer is the single writer for the cover backdrop, video, scrim, and menu UI.` 原先 `TrainingGymHudPlaceholder.cs:390-391` 的视频与菜单绘制职责已收敛到单一写入者，`GUI.color = new Color(1f,1f,1f,0.72f)` 在 Presentation 层已无该处残留（全目录 grep `0.72f` 命中项均属无关模块：ArenaBillboard、Theater90s、GlassUiKit、PlayerArcPowerMeter、VisionGuide、SpectatorCrowd）。

## 4. 遮罩复刻逐值核对（`BuildHeroScrimTexture`）

实现位置：`WebExactMainMenuDrawer.cs:422-460`，纹理 128×128，后用 `:68` `GUI.DrawTexture(fullScreen, scrimTex, StretchToFill)` 铺满。

| 方向 | Web 值（`styles.css`） | 实现值 | 判定 |
|---|---|---|---|
| 竖向 `:after` 移动端 | `linear-gradient(0deg, rgba(3,5,9,.79), rgba(3,5,9,.22) 46%, transparent 74%)`（:223） | ny≤0.46：0.79→0.22；0.46–0.74：0.22→0；>0.74：0 | 逐值一致 |
| 横向 `:before` 移动端 | `linear-gradient(90deg, rgba(3,5,9,.68), rgba(3,5,9,.35) 48%, rgba(3,5,9,.08))`（:222） | nx≤0.48：0.68→0.35；>0.48：0.35→0.08 | 逐值一致 |
| 两层合成 | 两个独立伪元素叠加 | `a = 1-(1-left)(1-bottom)`，即标准 alpha over 合成 | 数学等价 |
| 基色 | `#03040a` = (3,5,9)/255 | `new Color(3f/255f, 5f/255f, 9f/255f, a)` | 一致 |
| 代码标注 | 金标要求「能回答 Web 哪一行」 | 注释直接写 `styles.css:222` / `:223` 与媒体查询条件 | **合规** |

**关于「径向暗角缺失」的判断（易误判，特此明确）**：Web 桌面端 `:after` 含 `radial-gradient(ellipse 38% 30% at 100% 100%, #03040a 0%, rgba(3,4,10,.98) 58%, transparent 86%)`，实现中无此项。但查 `styles.css:519` `@media (max-width:820px)` 分支把 `:after` 的 `background` **整条属性替换**为纯 linear-gradient，径向在移动端根本不存在。iOS 为手机平台，故**不实现径向是正确行为，不登记为差距**。

## 5. U-MODE-01 子模式流程实证

| 断言 | 证据 | 判定 |
|---|---|---|
| `Page` 枚举已含 `RackRushSubMode` | `AiBAFormalMenuController.cs:16` `{ Main, Difficulty, RackRushSubMode, Locker, Custom, Gear, Venues }` | 已闭环 |
| 页面绘制已接入 | `:184` `case Page.RackRushSubMode: DrawRackRushSubMode(safe, scale); break;` | 已闭环 |
| 难度页分流 | `:328` `isRackRush = selectedMode == RackRushClassic || selectedMode == RackRushSpeed100`；`:340` `CurrentPage = Page.RackRushSubMode` | 已闭环 |
| 两子模式卡 | `:423-425` 「闯关挑战 / LEVEL RUN」→ `RackRushClassic`；`:434-436` 「百分竞速 / SPEED 100」→ `RackRushSpeed100` | 已闭环，与 `menu.js:66-73` 文案语义一致 |
| 非 RackRush 模式不受影响 | `:328` 判定仅对两个 RackRush 变体生效，其余仍走原 `OpenIntro` 路径 | 无回归风险 |
| 有自动化断言 | `Tests/Presentation/Editor/UMenu01UMode01ParityCheck.cs:99-101` 断言 `CurrentPage == Page.RackRushSubMode` | 已闭环 |

评价：这不是「只加一枚枚举」的空实现，难度页→子模式页→开局三跳全通，且有 Editor 级断言。G1-MODE-a 判定为**已闭环**。

## 6. 文档层更正项（需 AGY 改真源包，不阻塞实现）

### 6-A. 根因 1 机理表述（错误，须改）

**原表述（错误）**：RT 与片源比例不符，RT 上下各留 ~437px「透明空带」，故球场从上下透出。

**更正后（正确）**：
- RenderTexture 模式下比例不匹配，Unity 行为是**在 RT 内补 black bars（黑边）**；只有渲染到 Camera 并配 clearFlags 才呈现透明。故 RT 上下 437px 为**不透明黑边**，不可能让球场透出。
- 36 包中球场（3D 场景）能透出的**唯一通路是 `GUI.color` 的 0.72f 单层 alpha**。
- 「黑边」是**独立的第二缺陷**（画面上下各 437px 纯黑），不是透出的原因，两者不可混为一谈。

**修法三条（已由 1c8afa1f 全部落实，见 §3.1/§3.2）**：① 设 `aspectRatio`；② alpha 提到 1.0；③ 补静帧托底。三者缺一只解决一半症状。

### 6-B. 根因 3 机理表述（不完整，须补）

**原表述**：全工程无封面静帧图片资源，视频 Prepare() 期间 `HasActiveVideo==false`。

问题不在「有没有静帧」这个结论错，而在**漏掉 Web 的三层结构**，导致修法可能只补一层：

| 层 | 证据 | 行为 |
|---|---|---|
| 底层静帧 | `.coverHero{background-size:cover}` + 5 张 webp | 常驻，视频未就绪时即为用户所见画面 |
| 视频层 | `.coverVideo{opacity:0;transition:opacity .35s}`，`.ready{opacity:1}` | 默认透明，加 `ready` 后 0.35s 淡入 |
| 超时回退 | `loading.js:126` `if(video.readyState<2)fallback()`，3500ms | 未就绪即回退 |
| fallback 动作 | `loading.js:122` 移除 `ready`/`.video-active`、`pause()`、`removeAttribute("src")`、`load()` | 彻底回落静帧，不黑屏 |
| 启动时机 | `loading.js:130` 延迟 900ms 或 `requestIdleCallback(timeout:1600)` | 与 Prepare 解耦，不阻塞首帧 |

**补写要点**：真源包应写成「静帧常驻 + 视频淡入 + 就绪检测」三层，而不是「补一张静帧」。另需注明静帧与视频按 ID 成对（k24/j23/a03/v15/t01），不可交叉配。

**根因 2 的表述精度**（真源包原文「alpha 0.72 太淡」偏弱）：Web 是**多层渐变、多档 alpha**，iOS 是**单层常量**，属结构不等价而非数值不等。桌面分支 `:before` 0.86→0.59@35%→0.10@68%→0.36、`:after` 径向 `.98@58%` + 竖向 `0.72/0.25`；移动端 `:before` 0.68→0.35@48%→0.08、`:after` 0.79→0.22@46%→transparent@74%。逐值复刻结果见 §4。

## 7. U-MODE-01 逐行核对（真源包文档层）

| # | 真源包断言 | 实核结果 | 判定 |
|---|---|---|---|
| 1 | `AiBAFormalMenuController.cs` `Page` 枚举无 RackRushSubMode | 一致 | 命中 |
| 2 | 难度页主按钮走 `pregame.OpenIntro(selectedMode, spec, ...)` 而非直接开局 | 一致 | 命中 |
| 3 | `AiBAPregameCardController.cs:80-82` `Supports` 仅覆盖 `PercentBattle` 与 `ThreePointContest`，投篮机走 else 直开 | 一致 | 命中 |
| 4 | 投篮机无前置页 | 一致 | 命中 |
| 5 | Web 主按钮 `goDiff('rackrush')`、说明含「先选难度，再选子模式」及 3 分/4 分与 100 分 | `src/ui/menu.js:29`、`:66-73` 一致 | 命中 |
| 6 | `RACK_RUSH_SPEED_TARGET=100` | `src/data/game-config.js:42` 一致 | 命中 |
| 7 | 5 投篮点单选 + 双卡 | `src/modes/rack-rush.js:253-275` 一致 | 命中 |
| 8 | 百分竞速无对手（rivals 失活） | `rack-rush.js:290` 一致 | 命中 |
| 9 | 正计时 | `rack-rush.js:312-323`、`:403` `G.timer=rush.elapsed` 递增，一致 | 命中 |
| 10 | 分值逻辑 | `rack-rush.js:353-358`：speed → `val=money?4:3`，`bonus=0`；非 speed → `val=(money?3:2)+(finalTen?1:0)`。一致 | 命中 |
| 11 | 前 3 球显示投篮条 | `rack-rush.js:362-363` `rackRushBarHidden`：speed 时 `shotNo>=3` 即隐藏。一致 | 命中 |
| 12 | 停表触发位于 `shots.js:617-630` | `src/gameplay/shots.js` 共 989 行，`:615-617` 为 `G.mode==="rackrush"` 分支且 `target=isRackRushSpeed?100:rackRushTarget(level)`，停表逻辑确在 shots.js 而非 rack-rush.js。一致 | 命中 |

命中率 12/12。U-MODE-01 无机理错误。

## 8. 差距台账

### 8.1 已闭环（实现层，1c8afa1f 验证）

| 差距 ID | 类型 | 原缺陷 | 闭环证据 | 状态 |
|---|---|---|---|---|
| G1-MENU-a | 文档机理性 | 「RT 上下 437px 透明空带」 | 实现已用原生 RT + Stretch 根除黑边（§3.1）；**文档文字仍错，待 AGY 改** | 实现闭环 / 文档待改 |
| G1-MENU-b | 结构缺陷 | 单层常量 0.72f 遮罩 | `BuildHeroScrimTexture` 双层逐值复刻 + 单写者收敛（§3.3/§4） | 已闭环 |
| G1-MENU-c | 结构缺陷 | Prepare 期露 3D 场景 | 静帧 PNG 5 张齐备 + `HasActiveVideo` 门 + 0.35s 淡入 + Opaque floor（§3.2） | 已闭环 |
| G1-MENU-d | 构图差异 | 手机未做 62% center | `WebExactMainMenuDrawer.cs:52` 注释标注 `62% center` | 已闭环（待画面确认，见 R-04） |
| G1-MODE-a | 范式差异 | 无子模式前置页 | `Page.RackRushSubMode` + 难度分流 + 双卡 + Editor 断言（§5） | 已闭环 |

### 8.2 遗留风险（须 G4 重放或集成 owner 决策）

| 风险 ID | 内容 | 影响 | 处置 |
|---|---|---|---|
| R-01 | 遮罩按移动端分支（≤820px）实现，无宽屏分支 | 若 G4 目标设备含 iPad / 横屏宽度 ≥820pt，Web 会走桌面分支（含径向暗角、横向 0.86/0.59/0.10/0.36），iOS 则不一致 | **集成 owner 确认 G4 设备清单是否含 ≥820pt**；含则 AGY 补宽屏分支，不含则登记为平台差异 |
| R-02 | 静帧 PNG `Resources.Load` 失败时退到纯色 #03040a 底 | 视觉为深色空屏，不露 3D 场景但也不显示封面图 | G4 加一个「删除 Covers 资源」异常场景实测 |
| R-03 | 36 包不含 1c8afa1f | 拿 36 跑 G4 必然误判为失败 | **必须等新包（37+）**，见 §9 |
| R-04 | 未在真实设备上看过实测画面 | 以上均为源码级结论，非画面级结论 | G4 重放时逐项对截图确认 |

## 9. 放行条件与签字边界

- 本记录仅出具复核意见，**不代签 G1**。G1 签字权在集成 owner（金标 §8）。
- 建议顺序：① AGY 改 §6-A/6-B 两处文档表述（纯文字，无代码风险）；② 集成 owner 确认 R-01 设备口径；③ 出 1c8afa1f 之后的新包并锚定版本号+构建时间；④ 开 G4 重放；⑤ 集成 owner 签 G1。
- **不得用 36 包做任何 G4 验收**，36 只能用于复现修复前症状作对照。
- 本记录中所有实现结论均基于源码静态核对，**未经真实设备画面验证**，不构成 G4 通过结论。

## 10. 本轮复核限制（须随记录一并承认）

1. 模拟器与截图只能支撑 UI 与流程，**支撑不了手/球/帧耗/体感**；本次未对任何手感指标下结论。
2. §6-A 关于「RT 模式补黑边」的结论依据 Unity 文档机理与 36 包现象交叉印证，**未在工程内跑对照实验**。
3. 复核期间仓库 HEAD 发生漂移：起草时上下文基线为 42abb73e，实测 HEAD 已为 c0a76115，且发现 1c8afa1f 已在复核期间提交实现。**本记录已按实测 HEAD 重写，若后续再有提交，§3–§5 的行号需重新锚定。**
4. 未做 12 项之外的样式全覆盖扫描（如 `@media (max-width:820px) and (max-height:700px)` 矮屏分支未逐条比对），仅记录其存在。
5. `styles.css` 行号以 HEAD c0a76115 为准。

## 附录 A 本轮只读操作取证

| 操作 | 产物 |
|---|---|
| `scripts/parity/web-asset-provenance.sh` | EXIT=0；12 引用 / 2 复用（passer_qingzi.glb、spectator_sit.glb）/ 10 需转制（源文件均在仓库）/ 0 缺失 |
| `git log` / `git merge-base --is-ancestor` | 见 §1；42abb73e 为 HEAD 祖先，其后 6 个提交 |
| `Info.plist` 读取 | 见 §1；仍为 1.0.26 (36)，无 37 包 |
| `grep -rn`（loading.js / rack-rush.js / shots.js / styles.css / Presentation） | 见 §3–§5 |
| `find`（Resources/AiBA/Covers、StreamingAssets/AiBA/Videos） | 5 张 PNG + 5 支 mp4 齐全，命名成对 |
| 源码通读 | `MenuCoverVideoPlayer.cs` 128 行、`WebExactMainMenuDrawer.BuildHeroScrimTexture` 段 |
| `wc -l` | rack-rush.js 578 行、shots.js 989 行、WebExactMainMenuDrawer.cs 585 行 |
