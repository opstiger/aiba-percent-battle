# MARVIS-21 · 甜区命中规则与全模式计分边界审计

- **执行**：Marvis（只读审计）
- **基线**：`g5-full-migration` @ `becf6a92`
- **结论**：**NEEDS FIX**（P1 × 2）；「甜区内 100% 必进」在代码层**不成立为规则保障**，只是统计近似；70 s 压哨结算逻辑正确但未实证

## 1. 甜区必进 —— 不是硬保证（P1）

`UnityProject/Assets/AiBA/Gameplay/IndoorShotLauncher.cs`

| 行 | 内容 |
| --- | --- |
| `:37` | `private const double Assist = .12;` |
| `:40` | `private const double LuckChance = .25;` |
| `:135` | `if (magnitude > 1 && luck is double roll)` —— luck 仅对 `|error| > 1` 生效 |
| `:138` | `magnitude = .8 + .25 * (roll / (LuckChance * taper))` |
| `:141` | `shaped = magnitude <= .5 ? magnitude * Assist : .5 * Assist + (magnitude - .5)` |
| `:142` | `jitterWeight = magnitude <= .5 ? Assist : Assist + (1 - Assist) * Math.Min(1, (magnitude - .5) * 2)` |
| `:148` | `depth = calibration.Depth + slope * shaped * (magnitude > .5 ? balance : 1) + noise * Jitter * jitterWeight` |

推导：甜区（`|magnitude| <= 0.5`）内 `shaped ≤ 0.5 × 0.12 = 0.06`、`jitterWeight = 0.12` → 深度误差被压到 6% 标定单位 + 0.12×抖动，**命中率极高但不是 1.0**：

- 横向误差不受 `Assist` 压制（`:148` 只处理 depth），左右散度仍会撞圈；
- `noise` 走确定性 Halton 序列（`:250`）而非随机，但幅度非零；
- 没有任何 `if (inSweetZone) -> Made = true` 的短路分支。

**因此「甜区内 100% 必进」是标定结果（由命中率自适应平衡 `balance` 逼近），不是规则保证**。要判通过必须给出 Play Mode 采样（例如甜区连续 200 投命中率 = 200/200），本通道无 Play Mode / 真机能力，未采集，不可判通过（P1）。

## 2. 70 s 压哨结算 —— 逻辑正确（代码级 ✓）

`Gameplay/ClassicRackRush.cs`

- `:88` `private const int ContestSeconds = 70;` → `:531` `GameModeKind.ThreePointContest => ContestSeconds * TicksPerSecond`（70 s 已实现）。
- 到点分支 `:404-414`：
  ```csharp
  if (mode != GameModeKind.FreePractice && RemainingTicks == 0)
  {
      // The buzzer can arrive while the final shot is still in the release animation.
      if (pending == null && flights.Count == 0) { … FinishSingleStageRun(…) }
      return;
  }
  ```
  → **等出手动画结束 + 等待飞行中的球出结果后再结算**，压哨球不会被吞（✓）。注释也明确覆盖该场景。
- 球值结算独立在 `:355-380`：`shot.Resolved` 由 `age >= shot.ScoreEvent.Seconds` 触发，与蜂鸣器解耦 → 压哨命中能被计入 `Score`。

代码层通过，但**无任何日志/截图证明压哨球实际入账**（缺 Play Mode）。不计入「已验证通过」。

## 3. 三分赛球数 25 vs Web 27 —— 未修（P1）

- `:89` `private const int ContestTotalBalls = 25;`
- `:90` `private const int ContestMoneyRack = 3;`
- 结束条件 `:397` `if (mode == GameModeKind.ThreePointContest && Attempts >= ContestTotalBalls)` —— 尝试满 **25 球** 即结束。

Web 冻结版 `71d3509` 的三分赛为 **27 球**（F17 项）。**25 ≠ 27 仍在**，直接影响满分与 RANK 阈值（与 MARVIS-12 D2 的量纲问题叠加）。用户在真机上能数出球数差 2 颗，属规则级 1:1 偏差。

## 4. 花球与分值

- 花球判定 `NextShotIsMoneyBall`（`:258-262`）：三分赛 `ActiveSpotIndex == ContestMoneyRack || (Attempts % RackCapacity) == (RackCapacity - 1)`。
- 分值 `:264+` 按模式 switch；`RackRushSpeed100` 为 `NextShotIsMoneyBall ? 4 : 3`。
- 本轮**未逐值核对**三分赛 1/2/3 分表与 Web 的 25/27 球分值总额，因球数偏差（§3）已使总额不可比 → 该项待球数修复后复测（P2，不做结论）。

## 5. 模式枚举

`GameModeKind` 实际含 7 项（`RackRushClassic / RackRushSpeed100 / ThreePointContest / FreePractice / PercentBattle / Panoramic / LastShot`），任务描述的「6 模式」未含 `FreePractice`（练习不计分，`:404` 已排除蜂鸣器结算）。范围差异仅记录，不作为缺陷。

## 6. 复现命令

```bash
cd /Users/tigeryao/CodeBuddy/强化学习版TigerBro/projects/fable5测试/篮球游戏/ios-version
grep -n "Assist = \|LuckChance = \|magnitude <= .5\|depth = calibration.Depth" UnityProject/Assets/AiBA/Gameplay/IndoorShotLauncher.cs
grep -n "ContestSeconds\|ContestTotalBalls\|RemainingTicks == 0" UnityProject/Assets/AiBA/Gameplay/ClassicRackRush.cs
sed -n '404,414p' UnityProject/Assets/AiBA/Gameplay/ClassicRackRush.cs
```
