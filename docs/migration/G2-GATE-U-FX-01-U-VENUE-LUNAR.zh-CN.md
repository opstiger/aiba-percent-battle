# G2 自动门禁：`U-FX-01` & `U-VENUE-LUNAR`（2026-12-07）

- **派单依据**：总控表 §三之二 在 `c472f17f`（15:49 Asia/Shanghai）将两张卡标为 **G1 过闸**，并写明：U-FX-01「可先写 G2 自动门禁单测」；U-VENUE-LUNAR「先立 L2 转制台账与 9 关节自动射线门禁，待 P0 过 G4 合入改码」。
- **本包范围**：只新增门禁单测、L2 台账与本说明。**未改** `BallStreakTrailController` / `BallStreakTrailGymHook` / 任何 `Lunar*` / `VenuePresetManager` / 其它场馆实现。旧包 E/B3 不重做。
- **体验判定**：待复核。编译通过或 Editor 门禁结果都不能宣称 1:1。

## 跑法

```bash
bash scripts/unity-run-locked.sh --timeout 300 --wait-lock 600 -- \
  "/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -nographics \
  -projectPath "$(pwd)/UnityProject" \
  -logFile /tmp/aiba-g2-ufx01-uvenue-lunar.log \
  -executeMethod AiBA.Tests.Presentation.UFx01UVenueLunarParityCheck.Run
```

菜单：`AiBA/Verify/U-FX-01 + U-VENUE-LUNAR G2 Parity Check`。

报告（gitignore）：`artifacts/g2-ufx01-uvenue-lunar/g2-run.txt`。

## 门禁断言

### U-FX-01

| 项 | 阈值 / 依据 | 说明 |
| --- | --- | --- |
| 触发 | 首投完美即出尾迹，不看连中数（`shots.js:976`，金标准 §7） | EditMode 检查 `StreakGate` / `IsTrailActive`（streak 0）以及是否存在 perfect-flight API。不在 Editor 里强推正式局。 |
| 星形 | 五角星 SDF（`comet-trail.js` `sdStar5`） | 若仍只有 `BuildFourPointStarTexture` 且工程内无 `sdStar5` shader，判红。 |
| 颜色 | 随档位递进 | 检查 `RainbowFlameColors` 至少 3 档且颜色可分。 |
| 贴合 | 尾迹相对球心偏差 ≤ 视觉球半径（直径 0.2496 m，半径 0.1248 m） | 对 `EmitFire` 写入的 ring 做偏差检查。 |

### U-VENUE-LUNAR

| 项 | 阈值 / 依据 | 说明 |
| --- | --- | --- |
| L2 台账 | §2 L2 / §10 | 文件 [L2-LEDGER-U-VENUE-LUNAR](L2-LEDGER-U-VENUE-LUNAR.zh-CN.md) 必须存在。批准人栏为空则仍不得开工转制。 |
| 6 机位 | `GymCameraPreset` 6 值 | `Match` / `Front` / `SideClear` / `FirstPerson` / `BroadcastCorner` / `PregameOrbit`。 |
| 9 关节射线 | 相机 → 9 关节 + 球心，命中场景几何即 fail | 关节后缀默认：`Head, Spine, Hips, LeftArm, RightArm, LeftHand, RightHand, LeftFoot, RightFoot`（卡片未点名，门禁在此写死）。合成场景自检算法；**不** `ForceShow` / `SetShotProgress` 假开月球馆。 |
| 飞行可见帧 | ≥ 95% | `VisibleFlightFrameRatio`。 |
| 球路 | 不得穿过 Collider（球半径按 0.1248 m） | `BallPathClearsColliders`。 |

## 实现约束（提醒，本包未做）

按 §9.4，一条 P0 整局链路过 G4 之前，不把本卡特效/场馆改码合入。门禁在实现前允许红灯；修到绿属于过 G4 之后的实现包，由实现人签 G2，不在本文件自签通过。
