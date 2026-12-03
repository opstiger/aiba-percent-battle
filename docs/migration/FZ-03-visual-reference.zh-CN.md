# FZ-03：训练馆、两套角色与视觉参考基线登记

- **任务 ID**：`FZ-03`（G0 封存与可复现基线）
- **唯一负责人**：Antigravity
- **网页对照基线**：`v2.49.16`，提交 `71d350909d13859c5ad2626d4e6cedce5ad33c3c`（正式入口 `index.html`）
- **工作分支**：`fz-03`（独立 worktree，基于 `71d350909d13859c5ad2626d4e6cedce5ad33c3c`，未改动任何网页游戏源码）
- **静音测试合规**：全流程 Chromium 启动携带 `--mute-audio` 并通过 `context.addInitScript` 预注入 `scripts/silence-browser.js`，实测 `window.__connectPatched === true`
- **一键复现命令**：
  ```bash
  node tools/capture-fz03.mjs --out artifacts/fz-03 --save-telemetry docs/migration/fz-03-telemetry.json
  ```
- **固定复现输入**：`?intro=0&seed=20261203&scene=indoor`，练习模式弧顶起始点，蓄力期间不插截图，连续按住 `Space` 目标 `360ms`（实测 `364.8~373.2ms`）后松手，按真实游戏与动画事件触发四节点采样：`ready` → `set_point(pendingRelease)` → `ball_released(in_flight)` → `landed(grounded)`。
- **日期**：2026-12-03

---

## 1. 训练馆（`indoor`）空间、尺度与 HUD 基线

迁移首阶段（`UNI-01` / `UNI-02` / `UNI-03`）以网页 `indoor`（室内经典馆）作为训练馆的尺度与机位对照，后续在 Unity 中使用轻量化训练馆几何，保持相同的米制坐标系、篮筐/篮板碰撞几何、球架位置与比赛机位视野。

### 1.1 米制场地与投篮点坐标（来源：`src/data/game-config.js`、`src/gameplay/ball-physics.js:26`）

| 项 | 数值（米 / 向量） | 备注 |
| :--- | :--- | :--- |
| 球场尺寸 (`COURT`) | 宽 `15.24m`（半宽 `7.62m`）× 长 `28.65m` | `nearBaseline: -9.58`，`farBaseline: 19.07`，`midZ: 4.745`，`playMaxZ: 4.245` |
| 进攻方向 (`COURT_ATTACK_DIR`) | `(0, 0, -1)` | Unity 侧需明确右手系（Three.js `-Z`）与左手系（Unity `+Z`）映射并在 `CTR-01` 冻结 |
| 篮筐中心 (`HOOP` / `GEOM.rim`) | `(0, 3.05, -8.0)` | 标准 10 英尺篮筐高 |
| 篮圈管中心线半径 (`RIM_RADIUS` / `rim.R`) | `0.300m` | **不是内径**；来自 `src/gameplay/ball-physics.js:26` |
| 篮圈管半径 (`rim.tube`) | `0.035m` | 物理圆环截面半径 |
| 篮圈推算内半径 / 内径 | 内半径 `0.265m` / **内径 `0.530m`** | `rim.R - rim.tube`，与 `ball-physics.js:341` 进球判定 `h < rim.R - rim.tube` 一致；外径 `0.670m` |
| 篮球半径 (`BALL_RADIUS`) | `0.160m` | 碰撞判断统一以球体半径计，不可仅用球心 |
| 眼睛参考高 (`EYE`) | `1.78m` | 对应默认写实球员身高 `1.84m` |
| 5 个三分投篮点 (`RACKS`) | 左底角 `(-7.2, 0, -6.15)`、左45° `(-5.62, 0, -2.38)`、弧顶 `(0, 0, -0.05)`、右45° `(5.62, 0, -2.38)`、右底角 `(7.2, 0, -6.15)` | 同步对应 Rack Rush 供球车与传球手位置 |
| 现代室内篮架支撑结构 | `assets/arena-backstops/modern.glb`（`83KB`，`3,204` 三角面） | 地面原点在篮板正下方，包围盒 `X[-0.51,0.51] Y[0.01,3.53] Z[-3.36,-0.07]` |

### 1.2 iPhone 竖屏 Rack Rush HUD 与渲染基线（`430×932`, DPR=2）

实测 `artifacts/fz-03/iphone_portrait_rack_rush_hud.png`（`seed=20261203`，Rack Rush L1）：
- **顶部安全区**：左上 `RACK RUSH · L1` + `本关 0 / 20`；顶部居中大号倒计时 `28.3`；右上 `得分 PTS` + 暂停按钮 `||`。
- **中景与主体**：比赛机位下篮筐位于画面上三分之一中心，球员（`star30`）与右侧供球车/传球手（`passer_qingzi.glb`）位于下半屏，篮筐背后保留清晰投篮负空间。
- **底部操控与节奏条**：底部居中显示 `连续供球 · 下一球2分` + 5 球进度点（4 橙 + 1 金花球），最下方触控提示 `按住屏幕蓄力 · 松开出手 · 停在绿色甜区`。
- **网页全看台渲染开销对照**：iPhone 竖屏实测 `332` draw calls / `2,406,918` 三角面（桌面弧顶 `882` draw calls / `2,558,714` 三角面）。Unity 训练馆（`UNI-01`）仅保留训练馆墙体、枫木地板、单侧篮架、供球车与关键灯光，目标将移动端 draw call 与三角面压缩一个数量级以上。

---

## 2. 两套主力体型角色（及极端体型对照）

| 角色定位 | 网页 ID | 模型文件 | 网格规模 | 骨骼数 | Ready 态世界包围盒 | 动画链路 | 选型原因 |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **主力体型 A（标准纤瘦后卫）** | `star30` | `assets/models/star30.glb` (`1885KB`) | `16,821` 顶点 / `14,839` 三角面 | **65 骨**（含完整五指） | 高 `1.848m` / 宽 `0.785m` / 深 `0.750m` | T 台程序化投篮姿势 (`tstage-motion-pack.js`) + `common_run.json` + `common_backstep.json` | 完整五指骨骼、纤瘦后卫肩宽，代表 T 台姿势驱动管线 |
| **主力体型 B（壮硕高大前锋）** | `nvidia23` | `assets/models/nvidia23.glb` (`1526KB`) | `20,194` 顶点 / `17,969` 三角面 | **35 骨**（手掌+中指链） | 高 `1.840m` / 宽 `0.752m` / 深 `0.759m` | 专属视频转 3D 跳投 (`nvidia23_kb_shot.json`) + `common_run.json` + `common_backstep.json` | 35 骨简手与专属跳投动作，视觉指南指定主力对照角色，覆盖非五指手球接触风险 |
| **极端体型对照（宽大吉祥物）** | `husky` | `assets/models/husky.glb` (`2728KB`) | `44,189` 顶点 / `14,998` 三角面 | **35 骨** | 高 `1.840m` / 宽 `0.842m` / 深 `1.076m` | T 台投篮姿势 + `common_run.json` + `common_backstep.json` | 大头、厚爪、宽躯干与长尾，胶囊体半径与腋下/手球穿插压力最大，用于 G3 极限验收 |

---

## 3. 素材来源、版本与授权登记

基于冻结提交 `71d350909d13859c5ad2626d4e6cedce5ad33c3c` 中的 `NOTICE`、`LICENSE` 及各子目录 `SOURCES.md` 核对结果：

| 素材路径 | 来源与生成方式 | 版本 / 提交依据 | 许可与商用约束 | 迁移使用边界 |
| :--- | :--- | :--- | :--- | :--- |
| `src/`、`scripts/`、`index.html` | aiBA 原创源码 | `v2.49.16` (`71d3509`) | MIT License（保留版权声明） | 仅作对照参考与算法移植依据 |
| `assets/arena-backstops/modern.glb` | 项目原创（Blender 5.2 + Sand3D 1.7.0，`scripts/build-arena-backstops.py`） | `71d3509` 内置 | 项目自有版权（All Rights Reserved） | 可直接导入 Unity 训练馆作为现代室内篮架支撑结构 |
| `assets/models/star30.glb` | 混元 3D 生成 → 焊接减面 1.48 万面 → Mixamo 65 骨绑骨 | `71d3509` 内置 | 项目自有媒体资产（`NOTICE` 第 2 节 All Rights Reserved；正式上架 App Store 前需由 Tiger 复核人物肖像/球衣外观商用合规） | G0–G3 开发与动作验收使用；上架前确认正式外观是否替换原创球衣/脸部 |
| `assets/models/nvidia23.glb` | 混元 3D 生成 → 减面 1.8 万面 → Mixamo 35 骨绑骨 | `71d3509` 内置 | 同上（**注意**：含真实人物特征与鞋标/队徽纹理，仅限内部测试与动作验证，App Store 正式发布前必须替换为无侵权原创角色或经 Tiger 确认） | G0–G3 动作与双人碰撞对照；正式首发包需脱敏/替换 |
| `assets/models/husky.glb` | 混元 3D 生成 → 减面 1.5 万面 → Mixamo 35 骨绑骨 | `71d3509` 内置 | 项目自有媒体资产（仍需上架前确认版权归属） | G3 极端体型边界对照 |
| `assets/models/passer_qingzi.glb` | 项目自有传球手模型 (`4.2MB`) | `71d3509` 内置 | 项目自有媒体资产（All Rights Reserved） | Rack Rush 传球手视觉参考 |
| `assets/dance/common_run.json` | Mixamo `Running (1).fbx`（归正 0° 偏航，25 帧） | `71d3509` 内置 | Mixamo 动画数据（遵循 Adobe Mixamo 商用条款，不得单独二次分发原始资产） | Unity 角色跑动步态参考基准 |
| `assets/dance/common_backstep.json` | Mixamo `Running Backward.fbx`（归正 0° 偏航，19 帧） | `71d3509` 内置 | 同上 | Unity 角色后退步参考基准 |
| `assets/dance/nvidia23_kb_shot.json` | 视频转 3D 跳投提取（43 帧，30fps） | `71d3509` 内置 | 项目自制提取数据 | `nvidia23` 跳投动作对照 |
| `assets/dance/pregame_dunk_aj.json` | T 台精调热身扣篮（20 帧，30fps） | `71d3509` 内置 | 项目原创姿势数据 | 保留作为后续热身演出权威姿势 |
| `src/data/tstage-motion-pack.js` | 由 `basketball-pose-lab` 导出（`scripts/import-tstage-animations.mjs`） | `schema: aiba-motion-pack/1`, `editorVersion: 0.1.0`, `generatedAt: 2026-08-30T07:55:50.309Z` | 项目原创姿势包 | 冻结提交已内置，见 3.1 节结论 |

### 3.1 T 台仓库（`basketball-pose-lab`）依赖核对结论（供 `FZ-01` 确认）

- 本机 `basketball-pose-lab` 当前位于提交 `69fc7b2`（`feat: 增加T台动画编排与游戏同步链路`），未配置远端仓库，且工作区存在未提交改动（`animations/shot_cycle.json`、`poses/ready_pose1.md`、`poses/shot_release.md`、以及 `poses/库里30_*.md`、`poses/dunk_air_jordan.md` 等未跟踪文件）。
- **依赖边界结论**：冻结提交 `71d3509` 已完整内置导出的 `src/data/tstage-motion-pack.js`（含 `catching`、`run`、`shot_cycle`）及 `assets/dance/pregame_dunk_aj.json`。**G0–G2 及 `FZ-03` 不依赖 `basketball-pose-lab` 的未提交文件**。若 G3（`AVA-01`）后续需要采用未提交的新姿势，须先将 `basketball-pose-lab` 推送远端并固定 SHA。

---

## 4. 事件校准遥测与多机位视觉基线

完整机器可读遥测文件已随本分支入库：`docs/migration/fz-03-telemetry.json`（对应截图由 `node tools/capture-fz03.mjs` 生成到 `artifacts/fz-03/`）。

### 4.1 事件校准实测数据（Mixamo 骨骼世界坐标 + 精确相对时间）

| 角色 | 事件节点 | 实测按住 / 相对时间 | 球源 (`ballSource`) | 右手骨→球心 / 球面 (`m`) | 左手骨→球心 / 球面 (`m`) | 左/右脚尖高度 `ToeY` (`m`) |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `star30` | `ready` | — | `pBall(held)` | `0.4505` / `0.2905` | `0.2776` / `0.1176` | `0.0391` / `0.0270` |
| `star30` | `set_point` | hold `373.2ms`, `+1.4ms` | `pBall(held)` | `0.4903` / `0.3303` | `0.3071` / `0.1471` | `0.0095` / `0.0071` |
| `star30` | `release` | keyup `+414.8ms` | `balls[0](in-flight)` | `0.9157` / `0.7557` | `1.0337` / `0.8737` | `0.0107` / `0.0083` |
| `star30` | `land` | release `+317.1ms` | `balls[0](in-flight)` | `1.9742` / `1.8142` | `2.0019` / `1.8419` | `0.0119` / `0.0096` |
| `nvidia23` | `ready` | — | `pBall(held)` | `0.4344` / `0.2744` | `0.3189` / `0.1589` | 详见 `fz-03-telemetry.json` |
| `nvidia23` | `land` | release `+317.2ms` | `balls[1](in-flight)` | `1.3010` / `1.1410` | `1.4390` / `1.2790` | `0.0379` / `0.0487` |
| `husky` | `ready` | — | `pBall(held)` | `0.3604` / `0.2004` | `0.4240` / `0.2640` | `0.0207` / `0.0208` |
| `husky` | `set_point` | hold `364.8ms`, `+1.4ms` | `pBall(held)` | `0.3973` / `0.2373` | `0.2731` / `0.1131` | `0.0086` / `0.0074` |
| `husky` | `release` | keyup `+317.4ms` | `balls[1](in-flight)` | `0.3137` / `0.1537` | `0.5255` / `0.3655` | `0.0086` / `0.0074` |
| `husky` | `land` | release `+349.0ms` | `balls[1](in-flight)` | `1.6124` / `1.4524` | `1.6734` / `1.5134` | `0.0122` / `0.0112` |

*(注：脚尖骨骼 `LeftToeBase/RightToeBase` 位于鞋内前掌关节，距鞋底约 `1~4cm`，落地阶段 `ToeY` 稳定在 `0.007~0.049m` 且无穿地。)*

### 4.2 视觉观察与 G3（`AVA-01` / `AVA-02`）定标要求

| 检查项 | 实测现象（对照 `artifacts/fz-03/*.png`） | Unity 迁移处理要求（G3） |
| :--- | :--- | :--- |
| **手球接触** | `star30` 五指贴合清晰；`nvidia23`（35 骨简手）在举球顶点左手与球左下侧略有穿插；`husky` 粗大白爪在持球与离手前明显侵入球面 | Unity 中按手掌法线 + `BALL_RADIUS(0.16m)` 做 Hand-IK 约束，35 骨/宽爪体型配置独立手掌外偏量 |
| **手臂与躯干穿模** | `star30`、`nvidia23` 腋下间隙正常；`husky` 高举出手时上臂与宽大绿色球衣腋下出现明显网格挤压折皱 | 宽体型限制肩部内收角并留出安全间隙 |
| **脚掌接地与滑步** | `star30_03_release_side_clear.png` 与 `nvidia23_03_release_side_clear.png` 全脚底无遮挡视图显示鞋底贴地清晰、落地缓冲无穿地；跑动换点步态滑步需在 `AVA-01/02` 中结合 `common_run.json` / `common_backstep.json` 逐帧核验 | Unity 侧保留蒙皮鞋底贴地约束（穿地误差 `< 1cm`），并在双人场景对写实人形（建议胶囊半径 `0.34m`）与宽体型（建议 `0.44m`）独立标定胶囊边界 |

---

## 5. 任务交付与交接记录

```text
任务 ID 与唯一负责人：FZ-03 / Antigravity
基准 SHA 与依赖任务：71d350909d13859c5ad2626d4e6cedce5ad33c3c（v2.49.16），无前置依赖
可写路径和明确的输出：
  - tools/capture-fz03.mjs（仓库内一键可复现静音采样脚本）
  - docs/migration/FZ-03-visual-reference.zh-CN.md（本登记报告，git add -f 入库，未修改 .gitignore）
  - docs/migration/fz-03-telemetry.json（事件校准遥测数据，git add -f 入库）
验收人：Codex（基于 fz-03 分支 commit 复跑验收）
分支：fz-03
```
