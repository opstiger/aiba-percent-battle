# GRK-30 · 7 大主打球馆粗糙几何清零与远景剪影（P0）

- **状态**：本地完成（未 push）
- **时间**：2026-12-07 Asia/Shanghai (CST)
- **分支**：`g5-full-migration`
- **冻结 Web**：`71d3509` / v2.49.16
- **Commit**：`14aba5aabbba60433081e9c62e6bf400705ac9ba`
- **体验栏**：**待复核**（工程可合入；不宣称 1:1 完成）

## 目标

对照公告板 **F5**：清掉 Grok 独占程序化英雄道具里仍显眼的直筒圆柱 / 纯色方块占位，换成层次几何 + 更可信 PBR 向材质，附 7 馆对比实拍。圣诞树 5 节圆柱堆叠已由 `GRK-20`（`d9644894`）灭掉——本项确认无回归，并清其余粗代理。

## 改动（仅独占文件）

1. `UnityProject/Assets/AiBA/Presentation/Grk30ProceduralSilhouette.cs`(+meta)  
   - 静态网格工具：圆角盒、人字屋顶、锥形烟囱、锥形耳、椭圆体、软盘、蝴蝶结环、八面体（**不是**第二套场馆控制器，PIT-04）
2. `ChristmasWestieAndTreeController.cs`  
   - 确认 `TreePineNeedles_GRK20` 仍在、无 `TreeNeedles_*` 圆柱堆  
   - 礼物：圆角盒 + 蝴蝶结环（灭扁丝带方块）  
   - 小屋：台基/门凹/人字顶/锥形烟囱（灭光秃方块屋）  
   - 西高地：椭圆躯干 + 蓬松层 + 口鼻（仍保留四肢胶囊）
3. `LunarCraterWonderController.cs`  
   - 玉兔：椭圆躯干/头/鼻 + 锥形耳叶片（灭纯胶囊耳/身堆叠）；玉质金属度略抬
4. `CourtPropsDetailEnhancer.cs`  
   - 灯箱/技术台/记分屏壳体改走圆角盒网格；housing 金属/光滑略抬
5. `CourtsideCrowdBenchEnhancer.cs`  
   - 前排/替补躯干与四肢改胶囊（广角少 Minecraft 方块感）；毛巾/板凳仍为扁盒代理
6. `RainforestLifeAndMistController.cs`  
   - 蝴蝶：椭圆腹 + 小球头（灭单胶囊）；水潭：软盘网格（灭圆柱盘）
7. `ProgressiveVenuesEvolutionController.cs`  
   - 渐进奇观水晶：八面体（灭胶囊 stub）
8. `UnityProject/Assets/AiBA/Content/Editor/Grk30CrudeProxyCleanupVerify.cs`(+meta)
9. 本交接文档

## 逐馆清单

| 场馆 | 原粗糙点（Grok 独占） | 本项改动 | 仍残留（诚实） |
|---|---|---|---|
| indoor | GRK-19 灯箱/技术台/记分屏硬方盒；GRK-23 方块观众 | 圆角壳体 + 胶囊观众肢体 | 仍是程序化代理，非 Web 精细模型；记分数字贴图逻辑未改 |
| theater90s | 同上 | 同上 | 同上 |
| lunarCrater | GRK-09 玉兔胶囊堆 | 椭圆体 + 锥形耳 | 四肢仍胶囊；非 `jade-rabbit.glb`；尘暴粒子近距仍粗 |
| flowerCourt | 独占积水/爬藤本就是 FX 代理圆盘 | 未新建第二控制器；拍图走 GRK-12 激活 | APlus 植被/地形不在范围；积水仍非真水面反射 |
| walkingCastle | 气氛控制器不刷英雄方块 | 无独占粗英雄可改 | **残差外域**：城堡 APlus 网格归 AGY/他人，未动 |
| rainforest | 蝴蝶胶囊 + 圆柱水潭 | 椭圆蝴蝶 + 软盘水潭 | 翅膀仍是 Quad；神光/雾粒子未改；APlus 树不在范围 |
| christmasEve | 树已 GRK-20；礼物方块/小屋方块/西高地胶囊 | 圆角礼物+结、人字屋、椭圆西高地 | 树干仍圆柱；仍非 fir GLB；小屋远距与树分离 |

## 自检

- 状态：**PASS**（smoke 10/10 · 7 馆 after-wide · 多馆 diagnostic）
- `artifacts/grk-30/verify-log.txt` / `grk-30-verify.md`
- **F5**：未手喂 `ApplyScoreProgression` / 假阳性奇观阈值拍美图；灯箱秒数用可出现在局内的 idle 值；月球仅走既有 `ForceActivateForVerify`（含 match-path 的 `InviteHare`）
- 实拍（720×1280，**未**加 `-nographics`）：
  - `indoor-01-after-wide.png` / `indoor-02-diagnostic-tech-crowd.png`（diagnostic）
  - `theater90s-01-after-wide.png` / `theater90s-02-diagnostic-tech-crowd.png`（diagnostic）
  - `lunarCrater-01-after-wide.png` / `lunarCrater-02-diagnostic-hare.png`（diagnostic）
  - `flowerCourt-01-after-wide.png`
  - `walkingCastle-01-after-wide.png`
  - `rainforest-01-after-wide.png` / `rainforest-02-diagnostic-butterfly-pool.png`（diagnostic）
  - `christmasEve-01-after-wide.png` / `christmasEve-02-diagnostic-tree-gifts.png`（diagnostic）
  - 各馆 `*-00-before-baseline.png`（能抄则抄 grk-24/grk-10）+ `*-web-still.png`（复用既有 Web 静帧；本机未新开浏览器抓 Web）
- 编译：`artifacts/grk-30/unity-grk30-compile.log` · `-nographics` · EXIT 0 · 无 `error CS`
- 拍图：`artifacts/grk-30/unity-grk30.log` · **未**加 `-nographics` · EXIT 0 · RESULT PASS

### 脏树隔离（未改别人 WIP）

临时移出若干未跟踪 WIP（`PercentBattle*` / `PracticeWarmup*` / `Panoramic*` / `AiBAVenueAudioEngineV3` / `ThreePointTournamentBracket` / `Editor/AudioAssetSyncTool` 等）以便编译，**内容未改**，跑完已原样移回。跟踪脏文件（`RackRushSession.cs` / `ClassicRackRush.cs` / `TrainingGymAudioHaptics.cs` / indoor·theater `mat_*.mat` / localization / TASKS）**未** stage。

## 诚实残差 / 外域

1. **不能**把本项写成 Web 1:1 或「全馆粗几何清零完毕」——大量 APlus / AGY 网格仍在，且程序化代理无法替代 GLB。
2. walkingCastle / flowerCourt 远景英雄建筑与植被不在 Grok 独占文件内 → 交接标注外域残差，未改他人文件。
3. 观众毛巾、记分屏面板、礼品/小屋仍是可读代理，广角可接受、近距仍偏硬。
4. 月球 diagnostic 近距可能更多看到尘粒子/光晕，身体剪影以 smoke 标志 + wide 为主。
5. 未改 `VenuePresetManager` / HUD / session / bulletin / `TASKS-FOR-GROK.md` / 脏 mats。

## 复跑

```bash
# 若 Presentation 被别人未完成 WIP 卡住，临时移走该文件再编译（勿改其内容）

"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -nographics -projectPath "$(pwd)/UnityProject" \
  -logFile artifacts/grk-30/unity-grk30-compile.log

"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.Grk30CrudeProxyCleanupVerify.RunGrk30 \
  -logFile artifacts/grk-30/unity-grk30.log
```
