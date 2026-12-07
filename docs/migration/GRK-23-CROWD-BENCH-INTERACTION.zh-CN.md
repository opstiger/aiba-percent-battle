# GRK-23 · NBA & 复古馆近景观众立体化与替补席互动

**状态**：本地已提交 `ee1c413b` · 未 push
**时间**：2026-12-07 Asia/Shanghai  
**Agent**: Grok · Model: unreported  
**Web 冻结**：`71d3509` / v2.49.16 · 对照观众/替补/毛巾相关渲染与美学指南

## 交付

| 项 | 路径 |
|---|---|
| 近景/替补席独占增强 | `UnityProject/Assets/AiBA/Presentation/CourtsideCrowdBenchEnhancer.cs` |
| 批处理验证器 | `UnityProject/Assets/AiBA/Content/Editor/Grk23CrowdBenchVerify.cs` |
| 实拍目录 | `artifacts/grk-23/`（gitignore，未入库） |
| 本交接 | `docs/migration/GRK-23-CROWD-BENCH-INTERACTION.zh-CN.md` |

## PIT-04 检索结论（不另起第二套观众导演）

| 已有 | 归属 | 本项策略 |
|---|---|---|
| `VenueCrowdReactionController`（AGY-S12） | AGY · 驱动既有 `_Baked*` / VIP / cheer / mascot 网格抬升与 miss 下沉 | **不改**；本项不 `AttachToVenueRoot`、不改其 Transform |
| `IndoorArenaAtmosphere` VIP/摄影师/吉祥物 | AGY · 场边网格与氛围真源 | **不改**；本项另起 `GRK23_*` 独占关节体演员 |
| `SpectatorCrowdInstanced`（AVA-P14） | GPU Instanced 碗区 | **不改**；本项不抢 DrawMeshInstanced |
| `CourtPropsDetailEnhancer`（GRK-19） | 边线技术台/24 秒灯 | 并存；替补席放在 +8.4m 边线，技术台仍在附近 |

仅 `indoor` + `theater90s` 生效；圣诞/雨林/月球/天山等不重调。

## 接线（不碰脏共享文件）

- `RuntimeInitializeOnLoadMethod(AfterSceneLoad)` 自动挂 `CourtsideCrowdBenchEnhancer`（DontDestroyOnLoad）
- 监视 `VenuePresetManager.ActiveVenue`；非目标馆 `GrkVenueFxLifecycle.HideRoot`
- 订阅既有 `RackRushSession.NoticePublished`（`ShotResolved` + made），**不**改脏 `RackRushSession` / Driver / HUD / VenuePresetManager / IndoorArenaAtmosphere
- 暂停：`GrkVenueFxLifecycle.IsGameplayFrozen` → `IsGameplayPaused || IsInMenu`（PIT-02）冻结姿态步进
- 进球：前排起立 + 错相挥臂鼓掌；持毛巾侧大幅挥动 + 次级布料滞后；替补席起立幅度更大

## 演员清单（程序化关节体）

1. **前排观众** 16 人（左 10 + 右 6）：髋/躯干/头/双臂/手 + 毛巾布条  
2. **替补席** 5 人 + 木/金属长凳代理（右线附近，与 GRK-19 技术台并存）  
3. **材质光影**：URP Lit 紫/金球衣带弱自发光描边；毛巾白底 + 队色条带弱发光；场边 Spot/Point 补光（仅本根下）

动作包络为 cubic ease + 错相正弦（非整排同步木偶跳）。

## 自检

- 状态：**PASS**（smoke 8/8 · indoor 2/2 · theater90s 2/2 · web still 2；另附 bench 特写）
- `artifacts/grk-23/verify-log.txt` / `grk-23-verify.md`
- 实拍 720×1280：
  - `indoor-01-courtside-idle.png`
  - `indoor-02-courtside-make-cheer.png`（起立/挥臂/毛巾）
  - `indoor-03-bench-make-cheer.png`（替补席特写）
  - `theater90s-01` … `theater90s-03` 同上
- Web 对照：复制既有 `artifacts/web-vs-unity/web_indoor.png` / `web_theater90s.png`；**本回合未新开浏览器抓 Web 动态帧**
- 编译：`artifacts/grk-23/unity-grk23-compile.log` · `-nographics` · EXIT 0 · 无 `error CS`
- 有图验证：`artifacts/grk-23/unity-grk23.log` · **未**加 `-nographics`（PIT-07）· EXIT 0 · PASS
- 他人未入库 WIP `PanoramicCallForBallRules.cs` 会 CS0102 打断编译：验证期间**临时挪开再原样归还**，未改其内容

## 诚实残差

1. 近景/替补是 **程序化胶囊/方块关节体**，不是 Web 蒙皮观众或精细替补席模型（capsule vs skinned）。
2. 毛巾是扁盒代理 + 次级旋转，不是布料模拟；近距特写可读，广角仍偏硬。
3. 批处理用代理地板/灯光，未挂完整 A+ 场馆网格；未跑完整「蓄力→进球」真机一回合。
4. AGY-S12 仍驱动远端 baked 人浪；本项只叠加前排/替补独占层，两套同屏并存（刻意，非双导演抢同一网格）。
5. 未改脏 HUD / menu / mats / QD / TT / TASKS / bulletin / ledger / VenuePresetManager / IndoorArenaAtmosphere / VenueCrowdReactionController。

## 复跑

```bash
# 若存在他人 Panoramic* 未入库 WIP 导致 CS0102，先临时挪开再跑
/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -quit \
  -projectPath UnityProject \
  -logFile artifacts/grk-23/unity-grk23.log \
  -executeMethod AiBA.Content.Editor.Grk23CrowdBenchVerify.RunGrk23
# 有图验证禁止 -nographics（PIT-07）
```

## SHA

`ee1c413b6f88c7d4762396eb294ddaeff7037a47`
