# GRK-13 · Hot Hand 全身微光与脚底火焰环

- **时间 (Asia/Shanghai)**：2026-12-07 02:11 CST
- **状态**：本地交付（验证 PASS 8/8；编译 EXIT 0）
- **分支**：`g5-full-migration`
- **独占控制器**：`UnityProject/Assets/AiBA/Presentation/PlayerHotHandAuraController.cs`
- **验证器**：`UnityProject/Assets/AiBA/Content/Editor/Grk13HotHandAuraVerify.cs`

## 做了什么（PIT-04 补缺，不抢球拖尾 / 筐上爆发）

- **阈值 1:1**：`src/hot-hand.js` `levelFor` —— streak ≥3→L1、≥5→L2、≥8→L3；`heatFor` 0 / 0.34 / 0.68 / 1.0；升温速率 2.6、熄灭速率 0.85。
- **本任务只做球员身体气场**：
  1. 脚底渐强火焰环（L1 一环 / L2 两环 / L3 三环，程序化空心环 mesh）
  2. 手腕炽热微光粒子（左右腕近似位点，随档加粗）
  3. 脚底暖色点光随 heat 抬升
- **球彩虹拖尾**仍是 GRK-04 `BallStreakTrailController` / `BallStreakTrailGymHook`
- **筐上爆发**仍是 AGY `ShotStreakVfxController`
- 运行时 `RuntimeInitializeOnLoad` 自动挂到 `TrainingGymRackRushDriver`；订阅 `NoticePublished` + 读 `HotHand.CurrentStreak` / `CurrentShooterOrigin`（PIT-03），**未改**脏共享文件。
- 暂停：`IsGameplayPaused || IsInMenu`（PIT-02），粒子 Pause。
- 失手：`ApplyMiss` 清 streak/level，heat 按 Web 下落速率平滑熄灭（非瞬间清零）。

## 实拍证据（`artifacts/grk-13/`，未入库）

| 文件 | 内容 |
| --- | --- |
| `01-streak-0-off.png` | 连中 0，气场关闭 |
| `02-streak-3-heating.png` | 连中 3 · 手感升温（1 环 + 腕光） |
| `03-streak-5-hot-hand.png` | 连中 5 · 热手（2 环） |
| `04-streak-8-on-fire.png` | 连中 8 · 全场沸腾（3 环） |
| `05-miss-fade.png` | 失手后 heat 平滑熄灭中 |
| `06-foot-rings-closeup.png` | 脚底环特写 |
| `web-ref-*.png` | 复制既有 GRK-04 球拖尾 still（对照；非本体气场） |

## 自检

- Smoke **8/8**：IsBuilt / LevelForStreak 3·5·8 / streak3 rings≥1 / streak5 rings≥2 / streak8 rings=3+heat / pause-freeze / miss-fade start / miss-fade end
- 对比实拍 **6** 帧 OK（720×1280）
- Wire **3/3**：HasLiveDriver / IsBuilt / PIT-04 未挂 BallStreakTrail 与 ShotStreakVfx
- 编译：`artifacts/grk-13/unity-grk13-compile.log` · Unity `6000.3.29f1` `-batchmode -quit -nographics` · **EXIT 0**
- 验证：`AiBA.Content.Editor.Grk13HotHandAuraVerify.RunGrk13` · **未**加 `-nographics`（PIT-07）· `artifacts/grk-13/unity-grk13.log` · **PASS**
- PIT-09：仅 batchmode 静音

## 诚实残差

1. Web `hot-hand.js` 本体是 HUD 徽章 + 观众热度 + 给球火轨迹加粗；**脚底火焰环 / 手腕微光是 Unity 侧球员气场补缺**，不是 Web 已有独立脚环 shader 的逐行移植。
2. 脚环是程序化空心环 mesh + Additive 材质 + 点光，**不是** Web 体积火 / 自定义火焰 shader；高档位 Additive 叠光可能偏「白盘」。
3. 手腕位点是相对 `CurrentShooterOrigin` 的近似偏移，**未**绑 skinned 手腕骨骼；真机 star30 姿态下可能略偏。
4. 验证器用胶囊代理射手，非正式角色蒙皮。
5. 本回合**未新抓动态 Web 浏览器帧**（仅复制 GRK-04 球拖尾 still 作对照）。若需浏览器热手 HUD 新抓，请主控另开。
6. 批处理未跑完整「蓄力→进球」真机一回合。

## 复跑

```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.Grk13HotHandAuraVerify.RunGrk13 \
  -logFile artifacts/grk-13/unity-grk13.log
```

PIT-07：拍图不加 `-nographics`。PIT-09：仅 batchmode 静音。

## Git

- 只 stage 本任务独占文件 + meta + 交接；**不** `git add -A`；**不**提交 `artifacts/` PNG；**不** push。
- Trailers: `Agent: Grok` / `Model: unreported`
