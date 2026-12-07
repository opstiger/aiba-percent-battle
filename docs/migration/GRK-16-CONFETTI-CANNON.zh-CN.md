# GRK-16 · 空心彩带礼花炮 + 新手弧线辅助光点

**状态**：本地已提交 `b712b0f6` · 未 push
**时间**：2026-12-07 Asia/Shanghai  
**Agent**: Grok · Model: unreported  
**Web 冻结**：`71d3509` / v2.49.16
**Commit**：`b712b0f6b08d82aea738c3a5bc2a2198dbeb3dd2`（功能提交；交接 SHA 回填可能另有 docs 小提交）

## 交付

| 项 | 路径 |
|---|---|
| 礼花炮（独占） | `UnityProject/Assets/AiBA/Presentation/ShotConfettiCannonController.cs` |
| 弧线辅助光点（独占兄弟） | `UnityProject/Assets/AiBA/Presentation/ShotArcAssistDotsController.cs` |
| 批处理验证器 | `UnityProject/Assets/AiBA/Content/Editor/Grk16ConfettiCannonVerify.cs` |
| 实拍目录 | `artifacts/grk-16/`（gitignore，未入库） |

## 接线

- `RuntimeInitializeOnLoadMethod(AfterSceneLoad)` 自动挂到 `TrainingGymRackRushDriver`
- 订阅既有 `NoticePublished` / `SnapshotPublished`，**不**改脏 `RackRushSession` / `TrainingGymRackRushDriver`
- 触发：
  - `LevelEnded` → `Championship`（与 NIGHT-07 `VictoryCinematic` 同事件并存，PIT-04 只补筐侧炮）
  - `ShotResolved` 命中 + `HeroMomentScreenFxController.IsBuzzerWindow` → `BuzzerBeater`
  - `ShotResolved` 命中 + `IsWinningMake` → `PercentBattleWin`（Speed100 同门，因分类器共用）
  - `RunEnded` / `runId` 变化 → `ResetOnSwitch` 零残留
- 暂停：`IsGameplayPaused || IsInMenu`（PIT-02，不用 `timeScale`）
- **不**调用 / 改写 `VictoryCinematicController`、`HeroMomentScreenFxController`、GRK-15

## 弧线辅助光点范围

- Web 真源在 `src/vision.js`（`aimArcDots` / `aimArcLine` / `aimTargetRing`），**不**在 `effects.js`
- Unity 此前无主；本轮以兄弟独占文件落地可 ForceShow 的预览弧 + 光点 + 筐高瞄准环
- **活体面朝 yaw（`VISION.faceAim`）**仍属体感 / TT 视觉栈，本控制器默认休眠，仅 `SetWarmupEnabled(true)` 或验证器 ForceShow；**不**发明第二套抢占式瞄准辅助（PIT-04）

## 自检

- 自检：smoke 8/8 · shots 7/7 · wire 3/3（见 `verify-log.txt`）
- 见 `artifacts/grk-16/verify-log.txt` / `grk-16-verify.md`
- 实拍（720×1280）：
  - `01-idle-hoop.png`
  - `02-championship-both-sides.png`
  - `03-percent-battle-win-fire.png`
  - `04-buzzer-beater-fire.png`
  - `05-pause-freeze.png`
  - `06-reset-zero-residue.png`
  - `07-warmup-arc-assist-dots.png`
- Web 对照：本轮**未**新开浏览器抓 `startConfetti` 动态帧；若有代理复制见 `web-ref-*`

## 诚实残差

1. Web `startConfetti` 是全场高空纸屑雨；筐侧 3D 旋转彩带炮是 Unity 按任务补的缺口，与 NIGHT-07 天空纸屑雨并存而非替代。
2. 彩带是脚本化重力 + 角速度翻滚的 **Standard 长方体条带**（批处理 Camera.Render 下 Additive/单面 Quad 曾不可见），**不是**真正的 Rigidbody 布料 / 刚体条带。
3. 烟花是 ParticleSystem 锥形爆发（batch 下需 `Simulate`），观感弱于彩带条带；不是体积烟火或音效联动。
4. 弧线辅助未接摄像头 / MediaPipe face-aim；活体启用待 TT 体感栈。
5. 批处理未跑完整「蓄力→进球→夺冠」真机一回合；验证器用代理地板/筐。
6. `IsWinningMake` 同时覆盖 Percent Battle 与 Speed100（与 GRK-14 分类器一致）。

## 复跑

```bash
# 拍图（勿加 -nographics · PIT-07）
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.Grk16ConfettiCannonVerify.RunGrk16 \
  -logFile artifacts/grk-16/unity-grk16.log
```

## Git

- 只 stage 独占 cs + meta + 本交接；**不** `git add -A`；**不**提交 `artifacts/` PNG；**不** push。
- Trailers: `Agent: Grok` / `Model: unreported`
