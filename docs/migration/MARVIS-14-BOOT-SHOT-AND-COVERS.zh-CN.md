# MARVIS-14 · 首屏进场第一投（Boot-Shot）与 5 支封面视频 1:1 审计

- 审计类型：只读代码审计（未修改 UnityProject 下任何产品代码、未运行 Unity 构建/播放器、未 git 提交）
- 仓库：`/Users/tigeryao/CodeBuddy/强化学习版TigerBro/projects/fable5测试/篮球游戏/ios-version`
- 分支：`g5-full-migration`
- 基准 SHA：`d542e601f5f43566efc6cb7270d07c7e633a8138`
- 被审代码基线：`450e84d9`（23:35 theater90s boot-shot + 5 支 Web 封面视频）、`819d60a5`（23:42）
- Web 对照冻结版：`71d3509`
- 证据：`artifacts/marvis/MARVIS-14/boot-shot-covers-checks.json`、`artifacts/marvis/MARVIS-14/verify-commands.txt`
- 审计时间：2026-12-06

## 0. 一句话结论

**NEEDS FIX。** 片源问题（上一轮 E1/E2）已修，5 支 `cover-*-lite.mp4` 确实随包且文件名与代码一致；但 Boot-Shot 本体**不是 1:1**：Web 是「CINE 4.30s 运镜 + 走位 + 按住蓄力 + 真实出手」四段交互且逐帧 pin FOV、退出还原，Unity 是「自创 0.95s 品牌幕布 + 2.20s 三点线性运镜 + 点击即自动投出固定弹道」，并额外强制切到 theater90s 球馆、写 FOV 后不还原。

## 1. 逐条核验

### 1.1 运镜与强制球馆

| 项 | Web（71d3509） | Unity（d542e601） | 判定 |
|---|---|---|---|
| 球馆 | 进场不改球馆，仅相机 + 球 | `BootShotIntroController.cs:53` `venueMgr.ApplyVenue(VenuePresetKind.Theater90s)`、`:55` `arena.SetTheaterMode(true)` | **NEEDS FIX（P1）**：用户已选球馆被覆盖，且 Web 无此行为 |
| 运镜总时长 | `src/ui/boot-shot.js:58` 末帧 `t:4.30`（`CINE[CINE.length-1].t`，:61） | `BootShotIntroController.cs:93` `stageElapsed / 2.20f` | **NEEDS FIX（P1）**：快 1.95 倍 |
| 关键帧密度 | 4 帧：0.00 / 1.05 / 2.90 / 4.30（`boot-shot.js:55-58`），fov 71/71/69/66 | 三点 `from(-0.25,0.60,3.45)` / `mid(0.10,0.98,3.02)` / `to(0.55,1.30,2.68)`（`:98-103`），fov 71→66（`:104`） | **NEEDS FIX（P1）**：丢掉 1.05s 帧；look 只有两点（`:105-107` `(0,2.05,-8)→(0,2.95,-8)`），Web 是 2.05/2.12/2.45/2.95 四段 |
| FOV 生命周期 | `:190` 存 `savedFov`；`:346` 每帧 `AIBACameraFov.request("boot-shot", fov, 100)` 仲裁 pin；`:505` 退出还原 `camera.fov=S.savedFov` | 仅 `:104` 写一次 `cam.fieldOfView`，无保存、无还原、无逐帧 pin | **NEEDS FIX（P1）**：退出后 66° 可能泄漏进局内（是否被 `TrainingGymCameraRig` 覆盖——**未验证**，需真机/PlayMode 实测） |

### 1.2 交互模型

Web 的完整链路（`src/ui/boot-shot.js`）：

1. CINE 运镜到 4.30s；
2. `:285 beginWalkIn` / `:295 updWalkIn` / `:311 onWalkDone` 玩家走位；
3. `:416 watchCharge` 按住蓄力（有真实力度）；
4. `:436 watchFlight` 飞行判定，`FLIGHT_TIMEOUT=4200`（`:31`）超时兜底。

Unity 的链路（`BootShotIntroController.cs`）：

1. `:82-83` BrandCurtain 0.95s 品牌黑幕（`grep -rn "BASKETBALL|brand|curtain" src/ui/boot-shot.js` → **0 命中**，Web 无此阶段）；
2. `:90-108` CameraRise 2.20s；
3. `:116-121` WaitingForTap：点击/触屏/空格/10s 超时 → `LaunchAutoSwish()`；
4. `:124-144` SwishFlight 1.15s，固定弹道 `p.y += Mathf.Sin(ft*PI)*2.15f`、`Rotate(Vector3.right, -540f*dt)`。

结论：**NEEDS FIX（P1）**。Unity 缺「走位」「按住蓄力」两个交互段，把「玩家投出」降级为「点击看动画自动进」。另 `:158-165 LaunchAutoSwish` 自建 `Sphere`（`:163 localScale=0.2496f`、`:164 Destroy(GetComponent<Collider>())`），与主球视觉/材质链路分离——无穿模风险（无碰撞体），但也无任何触筐交互，属实现捷径而非 1:1。

### 1.3 跳过按钮与兜底

| 项 | Web | Unity | 判定 |
|---|---|---|---|
| 文案 | `index.html:88` `<button id="bootShotSkip">跳过</button>` | `:229 GUI.Button(skipRect, "跳过", skipStyle)` | PASS |
| 位置/尺寸 | `styles.css:898` `right:max(12px,env(safe-area-inset-right))` `top:max(12px,env(safe-area-inset-top))` | `:220-222` `skipW=max(84, w*0.16)`、`skipH=40`、`x=w-skipW-18`、`y=54` | **NEEDS FIX（P2）**：右边距 18 vs 12，顶距 54 vs 12，且未叠加 safe-area（竖屏刘海侧多偏 42px） |
| 仅首屏可见 | `styles.css:902` `#bootShot:not(.on) #bootShotSkip{display:none}` | OnGUI 内 `stage==BrandCurtain` 才跳过绘制（`:184`） | PASS |
| 10s 兜底 | `boot-shot.js:30 IDLE_MS=10000` | `:117-118 stageElapsed>=10f || 点击 || touchCount>0 || Space` | **PASS**（上一轮 D5 已修） |
| 首访门控 | `boot-shot.js:29` `SEEN_KEY="aiba_boot_shot_seen"` + localStorage | `:16 SeenPrefKey="aiba_boot_shot_seen"`、`:45-46` 判 0 才播、`:65-66` SetInt+Save | PASS（键名同源） |

### 1.4 5 支封面视频

| 项 | Web | Unity | 判定 |
|---|---|---|---|
| 片源随包 | `assets/aiba-covers/cover-*-lite.mp4` | `UnityProject/Assets/StreamingAssets/AiBA/Videos/cover-{a03,j23,k24,t01,v15}-lite.mp4`（`git show --stat 450e84d9` 5 个 Bin 0->680827/885626/643329/795290/520500） | **PASS**（上轮 E1 已修） |
| 文件名 | 5 名 | `MenuCoverVideoPlayer.cs:14-22` 与真实素材 **5/5 一致** | **PASS**（上轮 E2 已修） |
| 播放参数 | `<video muted autoplay loop>` | `:66-72` `playOnAwake=false` / `isLooping=true` / `audioOutputMode=None`，`:65 targetRt = RenderTexture(720,1280,ARGB32)` | PASS（静音+循环语义一致） |
| 选片逻辑 | `src/assets-manifest.js` 按**所选球员**绑定 `-lite.mp4`，并有 `.webp` 兜底 | `:64 chosen = found[Random.Range(0, found.Count)]`，随机 1/5，无 webp 兜底 | **NEEDS FIX（P2）**（沿用上轮 E3） |
| 显示时机 | 主菜单背景 | `TrainingGymHudPlaceholder.cs:326` `SetMenuVisible(inMenu && !isResult && !isPaused && ShowsCover)`；`:329-333` 全屏 `ScaleAndCrop` | PASS |
| 分辨率匹配 | — | RT 固定 720×1280；片源实际分辨率未逐支探测 | **未验证** |

## 2. 集成风险（沿用并升级）

`TrainingGymHudPlaceholder.cs:85/:86` 在 `Awake()` 自动 `AddComponent` 挂载 `BootShotIntroController` 与 `MenuCoverVideoPlayer`（NIGHT-09 `67089c1f`）。因此上述 `:53` 强制切球馆、`:104` FOV 写入，在**每次首启**都会真实作用于现网，而最新构建（`UnityProject/Builds/NightSprint-iOS`，mtime 2026-12-06 23:12）早于 `450e84d9`（23:35），本审计结论对应的代码**尚未进入任何构建**。

## 3. 待修清单

| 优先级 | 项 | 修法建议 |
|---|---|---|
| P1 | B2 运镜 2.20s→4.30s，补 1.05s 帧与四段 look | 直接照抄 `boot-shot.js:55-58` 四帧采样函数 |
| P1 | B3 FOV 保存/逐帧 pin/还原 | 移植 `:190/:346/:505` 三段，或接入 `AIBACameraFov` 等价仲裁 |
| P1 | B1 强制 theater90s | 改为可配置或仅在用户未选球馆时生效，并记录还原点 |
| P1 | B8 走位+蓄力缺失 | 至少保留「按住时长→初始力度」，避免点击即自动进球 |
| P2 | B4 跳过按钮 18/54 且无 safe-area | 改 12px + `Screen.safeArea` 推导 |
| P2 | B7 自创品牌幕布 | 若要 1:1 则删除；若保留需在报告中标注「扩写」而非「1:1 port」 |
| P2 | C3 随机选片 | 按 `assets-manifest` 球员映射，并补 webp 静帧兜底 |

## 4. 未验证项

1. FOV 66° 是否真的泄漏到局内（需 PlayMode/真机，禁跑构建）。
2. 5 支片源实际分辨率/时长与 720×1280 RT + `ScaleAndCrop` 的裁切比例（未做媒体探测）。
3. 跳过按钮在 iPhone 17 Pro Max 竖屏的实际像素位置（未截图）。
4. 真机首启是否真的播放（`StreamingAssets` 在 iOS 为只读路径，`File.Exists` 对包内 StreamingAssets 成立，但尚未实机取证）。

---
Agent: Marvis
Model: Marvis
