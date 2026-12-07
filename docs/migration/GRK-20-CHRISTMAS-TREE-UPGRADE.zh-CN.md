# GRK-20 · 圣诞树建模升级（Marvis 质检回修）

- **状态**：本地完成（未 push）
- **时间**：2026-12-07 08:24 Asia/Shanghai (CST)
- **分支**：`g5-full-migration`
- **冻结 Web**：`71d3509` / v2.49.16
- **Commit**：`d9644894ef3faec0509fb3d6959c7b73af67490b`

## 目标

Marvis 在 `artifacts/grk-10/00-westie-run.png` 指出：英雄圣诞树树冠是 **5 节绿色直筒圆柱堆叠**，观感粗糙。升级为多层带雪边锯齿锥形松针 + 顶部发光金星 + 更自然彩灯螺旋。

## 改动

### 独占文件（仅这些入库）

1. `UnityProject/Assets/AiBA/Presentation/ChristmasWestieAndTreeController.cs`  
   - 删除 `TreeNeedles_*` 圆柱堆叠循环  
   - 新增 `BuildJaggedPineCrownMesh`（16 层伞裙状锯齿松针 + 侧叉）  
   - 新增雪边网格 `TreePineSnowEdges_GRK20`（只保留 tip fringe）  
   - 新增 `BuildGoldStarMesh` 五角挤出金星 + 收敛光晕 + PointLight  
   - 螺旋彩灯沿锥轮廓，并加暗色线珠 `TreeWire_*`  
   - 公开 API：`HasUpgradedPineCrown` / `HasGoldStarMesh` / `PineNeedleLayerCount`
2. `UnityProject/Assets/AiBA/Resources/AiBA/Shaders/AiBAChristmasPineNeedle.shader`(+meta)  
   - 独占双面 `Cull Off` Lambert，给薄松针四边形用
3. `UnityProject/Assets/AiBA/Content/Editor/Grk20ChristmasTreeUpgradeVerify.cs`(+meta)
4. 本交接文档

### PIT / 合成

- **PIT-04**：仍只挂 `ChristmasWestieAndTreeController`（GRK-10 独占），无第二棵圣诞树控制器；夜景继续 compose GRK-03 `ProgressiveVenuesEvolutionController`
- **PIT-07**：编译用 `-nographics`；拍图**未**加 `-nographics`
- **PIT-09**：verifier 仅 batchmode 静音
- **PIT-01/02**：未改粒子 Color32 / 暂停逻辑

## 自检

- 状态：**PASS**（smoke 6/6 · after shots 6 · labeled baseline 3）
- `artifacts/grk-20/verify-log.txt` / `grk-20-verify.md`
- Before（GRK-10 基线，已标注）：
  - `00-before-baseline-westie-run.png`
  - `00-before-baseline-tree-wide.png`
  - `00-before-baseline-tree-high.png`
- After 720×1280 实拍：
  - `01-after-tree-wide.png`
  - `02-after-crown-closeup.png`（锯齿松针 + 雪边特写）
  - `03-after-star-closeup.png`（发光金星）
  - `04-after-base-spiral.png`
  - `05-after-silhouette.png`
  - `06-after-lights-high.png`
- 编译：`artifacts/grk-20/unity-grk20-compile.log` · `-nographics` · EXIT 0 · 无 `error CS`（见下方隔离说明）
- 有图验证：`artifacts/grk-20/unity-grk20.log` · **未**加 `-nographics` · EXIT 0 · PASS

### 脏树隔离（未改别人 WIP）

拍图/编译时，工作区另有未完成的 `PercentBattleOpponentVisualController.cs`（缺 `PercentBattleOpponentRules.DefaultOpponentRating`）会拖垮 `AiBA.Presentation` 编译。按公告板「isolate or wait」：**临时移出 Assets 再移回**，**未**编辑其内容，也未 stash/reset。

## 诚实残差

1. 树冠仍是 **程序化 sprig 四边形伞裙**，不是 Web `christmas-court.js` 的 fir 贴图针叶 / GLB。
2. 雪边是 tip fringe 白片叠层，不是柔软积雪置换。
3. 金星有挤出五角网格 + emission，但近距仍可能被光晕球盖住部分尖角。
4. 彩灯是螺旋球体 + 暗色线珠，不是 Web 的 tube 导线网格。
5. 批处理挂 APlus 馆 + GRK-03 夜景 compose，未跑完整真机一回合。
6. 未改脏 mats / HUD / localization / TASKS / bulletin / ledger / VenuePresetManager / 别人未跟踪 WIP。

## 复跑

```bash
# 若 Presentation 被别人未完成 WIP 卡住，先临时移走该文件再编译（勿改其内容）

# 纯编译（可 -nographics）
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -nographics -projectPath "$(pwd)/UnityProject" \
  -logFile artifacts/grk-20/unity-grk20-compile.log

# 拍图（勿加 -nographics · PIT-07）
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.Grk20ChristmasTreeUpgradeVerify.RunGrk20 \
  -logFile artifacts/grk-20/unity-grk20.log
```

## Git

- 只 stage 本任务独占 cs/shader/meta + 本交接；**不** `git add -A`；**不**提交 `artifacts/` PNG；**不** push。
- Trailers: `Agent: Grok` / `Model: Grok`（若 hook 拒再退 `Model: unreported`）
- 完成后**不**自行开工 GRK-21。
