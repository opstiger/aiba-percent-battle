# GRK-04 · 飞行篮球连中彩焰拖尾（BallStreakTrailController）

- **时间 (Asia/Shanghai)**：2026-12-06（编写时；批处理结果见文末「最近一次批处理实测」）
- **冻结 Web 基准**：`71d3509` / v2.49.16
- **独占文件**：
  - `UnityProject/Assets/AiBA/Presentation/BallStreakTrailController.cs`
  - `UnityProject/Assets/AiBA/Content/Editor/Grk04BallTrailVerify.cs`
- **不改**：`ShotStreakVfxController.cs`、`IndoorArenaAtmosphere.cs`、`VenuePresetManager.cs`、ProjectSettings、Packages

## Web → Unity 映射

| Web | Unity | 备注 |
|---|---|---|
| `effects.js` `fireN=90` 环形缓冲 | `BallStreakTrailController.FireN` + `firePos[]`/`fireLife[]` | 同容量 |
| `emitFire(p)`：`p ± rnd(0.05)`，`life=0.5`，`fireIdx=(i+1)%90` | `EmitFire(Vector3)` | 公开，验证器/接线可单测 |
| `updFire(dt)`：`life-=dt`，`y+=dt*0.7`，死则 `y=-99` | `UpdFire` + ParticleSystem `velocity.y=RiseSpeed` / `startLifetime=0.5` | CPU 环与 PS 双轨；AliveFireCount 读 CPU 环 |
| `PointsMaterial color=0xff7b1c size=0.22 opacity=0.9` | `BaseFireOrange` + `PointSize`；streak≥3 改彩虹色板 | 任务要求「彩虹火焰」；基础橙仍保留为 streak&lt;3 的理论色 |
| `shots.js` 飞行中每帧 `emitFire(球心)`（perfect / cosmic / 雨林萤火虫） | `LateUpdate` 在 `streak≥3 && ball` 时每帧 `EmitFire` | **门槛差异见缺口** |
| `hot-hand.js` `levelFor`：≥8→3 / ≥5→2 / ≥3→1 | `HotLevelForStreak` | 同公式 |
| `hot-hand.js` `patchFire`：level&gt;1 额外抖动 emit | `LateUpdate` 内同倍率补点 | comet-trail 已标 `__aibaHotHand` 时 Web 侧不再 patch；Unity 仍按档加粗 |
| `comet-trail.js` 彗星飘带 shader + 四角星洒落 | 未做飘带 mesh；`starPs` 近似四角星颗粒 | **诚实缺口**：无 camera-facing ribbon / `uRainbow` shader |
| `comet-trail.js` `uRainbow` 仅 `hotLevel()≥3`（streak≥8） | streak≥3 即用彩虹色板；streak≥8 再加强脉冲 | 任务口径「streak≥3 彩焰拖尾」优先于 Web uRainbow 门槛 |
| AGY `ShotStreakVfxController` 篮筐爆发 | 不改、不重复 | 球拖尾 vs 筐爆发分工 |

## 公开 API（给 AGY 接线）

```csharp
void AttachToBall(Transform ballTransform);
void SetStreak(int streak);
void SetPaused(bool paused);
void ResetOnSwitch();
```

辅助只读：`CurrentStreak` / `IsTrailActive` / `HotLevel` / `AliveFireCount`；测试入口 `EmitFire(Vector3)`。

## AGY 接线说明（本任务不改共享文件）

请 AGY 在球飞行生命周期接线，**不要**再往 `ShotStreakVfxController` 塞第二套球尾：

1. **场景/球生成**：`var trail = host.AddComponent&lt;BallStreakTrailController&gt;();`（或挂在既有 VFX host 上）。
2. **出手 / 换球**：`trail.AttachToBall(flyingBallTransform);`
3. **命中后更新连中**：`trail.SetStreak(currentStreak);`（与 Web `G.streak` 同步；含 panoramic / rack-rush / contest）。
4. **打铁 / miss**：`trail.SetStreak(0);`（或先 `SetStreak(0)` 再让残焰自然烧完）。
5. **暂停**：与 `IsGameplayPaused` 对齐时调 `trail.SetPaused(true/false)`（MARVIS-12 A1 口径）。
6. **切场馆 / 重开局**：`trail.ResetOnSwitch();`
7. **与篮筐彩焰分工**：筐上五角星爆发继续走既有 `ShotStreakVfxController.TriggerMakeBurst`；球飞行拖尾只走本控制器。

## 诚实缺口

1. Web 真机点火主因是 `b.perfect`（或 cosmic / 雨林萤火虫），连中只负责加粗；本控制器按任务闸门 **streak≥3** 直接出拖尾（更贴近「连中彩焰拖尾」产品表述，但与 `shots.js` 条件不完全同一）。
2. 未移植 `comet-trail.js` 的 ShaderMaterial 彗星飘带（`uRainbow`/`uFirefly`）；现为加法粒子 + 四角星近似。
3. 未接画质开关 `firePts.visible` / 雨林 `fireflyTrailMix`。
4. 验证器用代理球/弧线，不是真机 `IndoorShotLauncher` 轨迹。
5. 总表 `IOS-G5-TASKS-AND-COMMITS.zh-CN.md` 若仍有他人脏行，本提交跳过回填，由 AGY/主控合入。

## 复跑命令

```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.Grk04BallTrailVerify.RunGrk04 \
  -logFile artifacts/grk-04/unity-grk04.log
```
## 最近一次批处理实测

# GRK-04 · 飞行球连中彩焰拖尾 验证报告

- **时间 (Asia/Shanghai)**：2026-12-06 23:11:48 CST
- **状态**：PASS
- **控制器**：`UnityProject/Assets/AiBA/Presentation/BallStreakTrailController.cs`
- **AliveFireCount @ streak2**：`0`（期望 0）
- **AliveFireCount @ streak3**：`28`（期望 &gt; 0）
- **截图**：
  - `artifacts/grk-04/01-streak-0-no-trail.png`
  - `artifacts/grk-04/02-streak-2-no-trail.png`
  - `artifacts/grk-04/03-streak-3-rainbow-trail.png`
  - `artifacts/grk-04/04-streak-8-on-fire-trail.png`

## 复跑命令
```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.Grk04BallTrailVerify.RunGrk04 \
  -logFile artifacts/grk-04/unity-grk04.log
```

AudioListener.volume=0 / pause=true（静音批处理）。

