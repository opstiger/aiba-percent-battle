# MARVIS-20 · 全 11 名传奇球星比例、脚踝平踩与手掌贴球回归巡检

- **执行**：Marvis（只读审计）
- **基线**：分支 `g5-full-migration`，HEAD `becf6a92`（`chore(ios): bump version to 1.0.23 (33)`）
- **采集时间**：2026-12-07
- **结论**：**NEEDS FIX**（P1 × 3 / P2 × 1）；无任何真机或 Play Mode 画面，实拍覆盖率 4/11

## 1. 实拍与遥测覆盖面

| 证据 | 内容 | 覆盖球星 |
| --- | --- | --- |
| `artifacts/qd-15/qd15_*.png` | 16 张（charge / release × front / side × 4 人） | jean(nvidia23 包)、nvidia23、star1、star30 |
| `artifacts/agy-s10/agy-s10-telemetry.md` | star30 跳投 8 阶段数值（jumpY / 足底穿透 / 手掌-球面距 / 持球） | star30 |

`artifacts/qd-15/capture_meta.txt`：`driving=True` 仅 jean / nvidia23 / star1，**`star30` 为 `driving=False`**（`clip=star30`、`afterRelease=0.033s`、`chargeTick=398`）。即 star30 这组实拍不是由动作包驱动的姿态，**不能用它来背书 `star30` v5 修复的踝部/手部合规性**（P2）。

11 名传奇中仅 4 名有实拍 → **覆盖率 36%**，`curry / h13 / durant / dontic / nowitzki / Irving / thompson / allen / bird / miller / lillard / korver / stojakovic / ionescu / taurasi / sue-bird` 中多数零证据。

## 2. 脚踝平踩（P1）

`UnityProject/Assets/AiBA/Runtime/AvatarShotMotionController.cs`

- `FlattenFootSole(footKey, toeKey, bindUpLocal, extraRollCorrectionDeg)`（`:433-447`）：以 `toe.position - foot.position` 的水平投影为旋转轴，`rollAngle = SignedAngle(curUp, Vector3.up, fwd) + extraRollCorrectionDeg`，再 `foot.rotation = AngleAxis(rollAngle, fwd) * foot.rotation`。
- 调用点：`if (phase != Release && phase != FollowThrough) { FlattenFootSole("RightFoot","RightToeBase",bindRightFootUpLocal,0f); FlattenFootSole("LeftFoot","LeftToeBase",bindLeftFootUpLocal,+38f); }` —— **左腿 +38°、右腿 0°**。
- 结论：`+38°` 为**左右不对称的硬编码常量补偿**，Web 侧 `src` 的角色姿态按骨骼正弦摆动、无 roll 补偿量可对标 → 属 Unity 自创，且仅对左腿补偿，无注释说明不对称来源（P1）。Release / FollowThrough 两阶段不平踩（腾空，可接受），07/08 落地阶段恢复。
- 数值侧：`agy-s10-telemetry.md` 八阶段**足底穿透 0.00 mm 全通过**。但该组数据来自 `driving=False` 的 star30 采集（见 §1），证据强度不足（P2）。

## 3. 手掌贴球（P1）

`agy-s10-telemetry.md`，球视觉直径 0.2496 m → 半径 124.8 mm：

| 阶段 | 右手掌-球面 | 左手-球面 | 判读 |
| --- | ---: | ---: | --- |
| 01_catch | 37.5 mm | 213.0 mm | 右手 3.75 cm 浮空 |
| 02_setpoint | 34.7 mm | **-16.2 mm** | 左手插进球面 1.62 cm（≈半径 13%） |
| 03_release_start | 34.9 mm | **-16.0 mm** | 同上 |
| 04_release_mid | 36.9 mm | 105.2 mm | 右手仍浮空 |

→ **一手插球、一手浮空**：右手全程未贴球（3.47–3.75 cm 间隙，远大于手指厚度），左手在举球与出手起手阶段穿入球面 1.6 cm。该组合在任何真机近景镜头下都会肉眼可见，判 P1。

## 4. 球径 0.2496 m 仍「视觉/物理不同步」（P1）

| 常量 | 位置 | 值 | 含义 |
| --- | --- | --- | --- |
| `BasketballFactory.VisualDiameter` | `Runtime/BasketballFactory.cs:15` | `0.2496f` | 视觉直径已修 |
| `IndoorBallFlight.BallRadius` | `Gameplay/IndoorBallFlight.cs:83` | `.16` | **物理直径仍 0.32** |

物理半径 0.16 m vs 视觉半径 0.1248 m → **碰撞体比看见的球大 28.2%**，`IndoorBallFlight` 的落地/入筐判据（`:159/:161/:175/:222/:260`）全部基于 0.16。用户观感仍是「还没碰到就反弹」。QD-13 只改了视觉，物理侧未同步（与 MARVIS-12 第二轮结论一致，本轮复核**仍未修**）。

另外 `AgyS10Star30Capture.cs:103` 注释引 `Web tripo-avatar.js:76 visual diameter (0.16 * 0.…)`，说明 0.2496 的来源是 `0.16 × 1.56` 一类换算；该换算系数无 Web 侧可核对原文，建议补出处。

## 5. 比例（P2）

- `Runtime/TrainingGymConfig.cs:48` `ReferencePlayerHeight = 1.84f`、`:49` `ReferenceEyeHeight = 1.78f` —— **未修改**，仍比 NBA 均值 1.99 m 低 7.54%（MARVIS-11 结论）。
- `Gameplay/LegendRosterCatalog.cs:77+` 的 17 人 `LegendRosterSpec`（`nova24(94,24) / curry(97,30) / h13(93,13) / durant(95,35) / dontic(95,77) / nowitzki(93,41) / Irving(92,2) / thompson(93,11) / allen(91,20) / bird(89,33) / miller(88,31) / lillard(90,0) / korver(86,26) / stojakovic(87,16) / ionescu(91,20) / taurasi(92,3) / sue-bird(89,10)`）+ `CoverStars5`（`k24 / j23 / a03 / v15 / t01`）只有整数身高索引与球衣号，**没有米制身高，也没有任何断言**校验索引→模型姿态高度的换算。因此「11 名球星比例」在代码层不可证伪、也没有回归护栏。

## 6. 未验证项（不可判通过的理由）

- 11 名球星仅 4 名有实拍；`Release/FollowThrough` 阶段踝部姿态无任何数值或画面。
- 物理球径与视觉球径偏差会改变入筐判定，需真机逐投对比。
- 本通道仍无 Play Mode 与真机截图/录屏能力（同 MARVIS-04/11/23 记录）。

## 7. 复现命令

```bash
cd /Users/tigeryao/CodeBuddy/强化学习版TigerBro/projects/fable5测试/篮球游戏/ios-version
git rev-parse HEAD                     # becf6a92…
cat artifacts/qd-15/capture_meta.txt   # star30 driving=False
cat artifacts/agy-s10/agy-s10-telemetry.md
grep -n "Flat-sole\|FlattenFootSole\|+38f" UnityProject/Assets/AiBA/Runtime/AvatarShotMotionController.cs
grep -n "VisualDiameter" UnityProject/Assets/AiBA/Runtime/BasketballFactory.cs
grep -n "BallRadius = " UnityProject/Assets/AiBA/Gameplay/IndoorBallFlight.cs
grep -n "ReferencePlayerHeight" UnityProject/Assets/AiBA/Runtime/TrainingGymConfig.cs
```
