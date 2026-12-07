# GRK-19 · 球架/道具/场边技术台与 24 秒灯箱 3D 细节

**状态**：本地已提交 `b849ec2c` · 未 push  
**时间**：2026-12-07 Asia/Shanghai  
**Agent**: Grok · Model: unreported  
**Web 冻结**：`71d3509` / v2.49.16 · 源 `src/rendering/props.js` + `model-detail.js`（双层 24 秒灯）+ `arena.js`（中央斗屏比分）

## 交付

| 项 | 路径 |
|---|---|
| 场边道具增强（独占） | `UnityProject/Assets/AiBA/Presentation/CourtPropsDetailEnhancer.cs` |
| 批处理验证器 | `UnityProject/Assets/AiBA/Content/Editor/Grk19CourtPropsVerify.cs` |
| 实拍目录 | `artifacts/grk-19/`（gitignore，未入库） |
| 本交接 | `docs/migration/GRK-19-COURT-PROPS-DETAIL.zh-CN.md` |

## PIT-04 检索结论（不另起第二套 HUD）

| 已有 | 归属 | 本项策略 |
|---|---|---|
| `IndoorArenaAtmosphere.BuildBackboardShotClock` | AGY · 篮板上方简易红字 24 | **不改**；本项在**边线**另立双塔灯箱 |
| `ArenaShowFeedbackController` / `ArenaBillboardAndBeamShowController` | AGY / GRK-06 · LED 字浪与 VIP | 不抢；本项是实体道具，不是第二套 2D HUD |
| `WebParityHudRenderer` / `TrainingGymHudPlaceholder` | AGY · 赛中 HUD 比分 | **不改**脏 HUD/菜单 |
| 场边摄影师/吉祥物 | `IndoorArenaAtmosphere` | 并存；本项补**技术/记录台** |

仅 `indoor` + `theater90s` 生效；圣诞/雨林/月球/天山等不重调。

## 接线（不碰脏共享文件）

- `RuntimeInitializeOnLoadMethod(AfterSceneLoad)` 自动挂 `CourtPropsDetailEnhancer`（DontDestroyOnLoad）
- 监视 `VenuePresetManager.ActiveVenue`；非目标馆隐藏 props
- 订阅既有 `RackRushSession.SnapshotPublished`，**不**改脏 `RackRushSession` / `TrainingGymRackRushDriver`
- 暂停：`IsGameplayPaused \|\| IsInMenu`（PIT-02）冻结刷新

## 计时真源（诚实）

```
Session.Current.remainingTicks @ 60 TPS
→ game MM:SS = Ceil(remainingTicks/60)
→ 24s 面 = clamp(gameSeconds, 0, 24)
→ ≤5 秒：大字改红 + 底条暖红发光
```

Rack-rush / Speed100 / Percent Battle **没有** NBA 进攻 24 秒规则；本项与 AGY 篮板钟同属「用关卡剩余秒映射灯箱」启发式，**不**发明每次出手重置的假规则。

比分面：`totalScore` : `OpponentScore`（无对手时 0）。

## 道具清单

1. **边线双塔 24 秒灯箱**（左右 ±7.55m，y≈3.35，z≈-7.15）  
   上栏黄字比赛钟 + 下栏 24 秒（健康琥珀 / 低秒红）
2. **场边技术/记录台**（+8.35m 边线）：桌体、三台显示器代理、线槽、两名坐姿方块代理
3. **吊挂发光记分屏**（y≈10.4 / 复古 9.6）：`AIBA CLUTCH` 眉条 + 大比分 + 底部 Q 时钟

几何为程序化盒体代理，**不是** Web GLB 真道具。

## 自检

- 状态：**PASS**（smoke 8/8 · indoor 4/4 · theater90s 4/4 · web still 2）
- `artifacts/grk-19/verify-log.txt` / `grk-19-verify.md`
- 实拍 720×1280：
  - `indoor-01-clock-normal.png`（01:14 + 18 琥珀）
  - `indoor-02-clock-red-low.png`（00:03 + 03 红）
  - `indoor-03-tech-table.png`
  - `indoor-04-glowing-scoreboard.png`（108:96 + Q 钟）
  - `theater90s-01` … `theater90s-04` 同上四态
- Web 对照：复制既有 `artifacts/web-vs-unity/web_indoor.png` / `web_theater90s.png`；**本回合未新开浏览器抓 Web 动态帧**
- 编译：`artifacts/grk-19/unity-grk19-compile.log` · `-nographics` · EXIT 0 · 无 `error CS`
- 有图验证：`artifacts/grk-19/unity-grk19.log` · **未**加 `-nographics`（PIT-07）· EXIT 0 · PASS

## 诚实残差

1. 灯箱/记分屏/技术台是 **程序化盒体 + LED 点阵贴图**，不是 Web `props.js` / `arena.js` 的 GLB/真斗屏直播 RT。
2. 边线双塔与 AGY 篮板钟并存；低秒变红只作用在本项灯箱（AGY 篮板钟仍常年红字）。
3. 24 秒面不是真进攻钟；关卡剩余 >24 秒时显示 24。
4. 批处理用代理地板/灯光，未挂完整 A+ 场馆网格；未跑完整「蓄力→进球」真机一回合。
5. 未改脏 HUD / menu / mats / QD / TT / TASKS / bulletin / ledger / VenuePresetManager / IndoorArenaAtmosphere。

## 复跑

```bash
# 纯编译（可 -nographics）
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -nographics -projectPath "$(pwd)/UnityProject" \
  -logFile artifacts/grk-19/unity-grk19-compile.log

# 拍图（勿加 -nographics · PIT-07）
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.Grk19CourtPropsVerify.RunGrk19 \
  -logFile artifacts/grk-19/unity-grk19.log
```

## Git

- Commit：`b849ec2cbe2a98f8e323f2d01a1a1a2354f1d030`（功能提交；交接 SHA 回填另有 docs 小提交）
- 只 stage 本任务独占 cs + meta + 本交接；**不** `git add -A`；**不**提交 `artifacts/` PNG；**不** push。
- Trailers: `Agent: Grok` / `Model: unreported`
- 本项为当前 15 项扩展队列（GRK-05..19）最后一项；**不**发明 GRK-20。
