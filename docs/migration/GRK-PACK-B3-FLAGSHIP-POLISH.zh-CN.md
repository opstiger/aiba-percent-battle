# 大包 B3 · 7 大主打馆 Web 细节精修 + GRK-31 正式路径实拍 + 移动端预算表

**状态**：本地已提交（见文末 SHA）· 未 push  
**时间**：2026-12-07 Asia/Shanghai  
**Agent**: Grok · **Model**: Grok  
**Web 冻结**：`71d3509` / v2.49.16  
**体验签收**：待复核（工程可合入；不宣称 1:1 完成）

## 派单来源

公告板 2026-12-07 13:00 · `4e3cf5c1` 派给 Grok 的【大包 B3】。  
不重做已交付的【大包 B】`dd0b90b1`、【大包 B2】`39c8cca7`。

## 独占文件域

`Presentation/Grk*`、`Presentation/Moon*`、`Presentation/Tianshan*`、`Resources/AiBA/Venues/**`（仅 7 大主打馆）、`Tests/Presentation/Editor/Grk*`。

未改 `ChristmasWestieAndTreeController`、`WalkingCastle*`、`Rainforest*`、`ArenaBillboard*`、`WebParityMatchPopsController`、Session/Driver，以及他人工作区脏文件。

## 交付

| 项 | 路径 |
|---|---|
| 7 馆细节叠加（针叶/小狗、机械腿/徽章、蝴蝶/光束、灯光秀节奏） | `UnityProject/Assets/AiBA/Presentation/Grk34FlagshipDetailPolish.cs` |
| GRK-31 正式开赛 3-2-1 挂钩（对齐 Web `countdownBattle`） | `UnityProject/Assets/AiBA/Presentation/Grk34MatchCountdownHook.cs` |
| 正式路径验收 + 预算采集 | `UnityProject/Assets/AiBA/Tests/Presentation/Editor/Grk34PackB3Verify.cs` |
| 月球地球大气晕圈参数（未提交的 `_HaloGain=1.45` / `_HaloTight=11.5`） | `Resources/AiBA/Venues/lunarCrater/Materials/mat_15.mat` |
| 本交接 | `docs/migration/GRK-PACK-B3-FLAGSHIP-POLISH.zh-CN.md` |
| 实拍与预算表 | `artifacts/grk-pack-b3/`（gitignore，未入库） |

## DoD 结果（2026-12-07 13:19 CST）

1. **7 馆精修**：正式开局 `FreePractice + Match cam + Camera.main.Render`，自检旗标：圣诞松针+小狗细节、城堡液压杆+船体齿轮徽章、雨林翅脉+补丁达尔、NBA/复古 Web 规格体积光（`environments.js` 0.35/0.22 节奏，并对 GRK-06 射灯做 LateUpdate 降速）。
2. **GRK-31 收口**：Percent Battle 正式路径，**未**使用 ForceShow / SetShotProgress / ApplyScoreProgression。3-2-1 / `GO!`、真实进球飘字、比分跨 90 的 `FINAL RUN` 全部拍到（`me=92 : op=51`，30 中 / 34 出手）。HUD 由运行时 `CompositeOntoRgb` 叠到相机帧（`Camera.Render` 本身不含 OnGUI）。
3. **预算表**：`artifacts/grk-pack-b3/b3-mobile-budget-table.tsv`（Editor 正式开局顶点/粒子/SetPass/Shader 数，**≠ 真机 FPS**）。

编译：`unity-run-locked.sh` + `-nographics -quit`，`COMPILE_EXIT=0`，无 `error CS`。  
采集：同一脚本，**禁止** `-nographics`，`CAPTURE_EXIT=0`。工作时段已静音。

## 诚实残差

1. 圣诞小狗仍是程序化代理 + 叠加毛簇/围巾/高光，不是把 Web `coy-westie.glb` 直接进包。
2. 松针是更密的程序化针叶片，不是 Web fir 贴图/GLB。
3. 城堡徽章是独占叠加的齿轮纹章，冻结 Web 源里没有单独名为 badge 的 mesh（有活塞/铆接/齿轮结构）。
4. 灯光秀节奏对齐的是体积光 wisps（0.35/0.22）；GRK-06 快扫射灯被 LateUpdate 降速，但未改其源文件。
5. 预算为 Editor 正式开局统计，未在 iPhone 17 Pro Max 测 60fps。
6. 体验 = **待复核**；未推送。

## 复跑

```bash
# 编译可用 -nographics
bash scripts/unity-run-locked.sh --timeout 300 -- \
  /Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -nographics -quit -projectPath UnityProject \
  -logFile artifacts/grk-pack-b3/unity-compile.log -aibaSilent 1

# 采集：禁止 -nographics；不要 -quit（脚本自 Exit）
bash scripts/unity-run-locked.sh --timeout 720 -- \
  /Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -projectPath UnityProject \
  -executeMethod AiBA.Tests.Presentation.Grk34PackB3Verify.RunPackB3 \
  -logFile artifacts/grk-pack-b3/unity-b3-capture.log -aibaSilent 1
```
