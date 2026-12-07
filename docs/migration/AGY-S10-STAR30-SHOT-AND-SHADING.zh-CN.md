# AGY-S10 · star30 跳投动作、手部接触与材质受光交付报告

- **采集时间 (UTC)**：2026-12-06T13:14:14Z
- **唯一负责人**：Antigravity（共享动作控制器唯一编辑者）
- **参考基准**：冻结 Web `71d3509`（`docs/migration/TT-AVA-04-STAR30-ACCEPTANCE.zh-CN.md`、`src/lab/tripo-avatar.js:76`、`src/rendering/character-shading.js:174-227`）

## 一、QD-11 未提交改动接收与保留/修正清单

| 来源文件 | 决策 | 具体说明 |
| --- | --- | --- |
| `TrainingGymShooterAnimator.cs` (`relT` 从 0 起步) | **保留** | 保持 `releasePendingElapsed / 0.11f` 从 0 起步，避免蓄力切出手跳过前 25% 伸展。 |
| `AvatarShotMotionController.cs` (`TT-AVA-04` 四关键帧目标角) | **保留** | 保留 `setPoint` 膝 ~47°/脊柱 7.5°、`release` 左腿前踢与臂 45°/肘 18°、`followThrough` 离手后 0.13s 压腕节奏。 |
| `AvatarShotMotionController.cs` (`Release` 起点 `jumpY = 0.14f`) | **修正** | 原 QD-11 导致 `Charge(0m) → Release(0.14m)` 出现 14cm 瞬移跳变；改为 `Lerp(0.0f, 0.308f, Pow(ext, 0.78f))` 连续起跳。 |
| `AvatarShotMotionController.cs` (`AimHand` + `wrist + gripDir * 0.222m`) | **替换** | 原逻辑仅做 `FromToRotation` 未控掌心法线且沿指骨外推 22.2cm，导致球像端盘子顶在指尖、左手悬在球下。改为 `AimHandWithPalm`（摆动+旋腕双约束）+ 掌心法线托球（按 Web `tripo-avatar.js:76` `BALL_R * BALL_VIS = 0.1248m` 视觉球径）+ 左手移至球左侧扶球 + `PoseFingers` 五指自然握球/压腕指筐。 |
| `AvatarShotMotionController.cs` (`Land` 回收时点) | **修正** | 按 `TT-AVA-04 §3.4`，着地瞬间（`phaseProgress < 0.22`）保持随挥全展压腕，之后再顺滑回收到胸前口袋。 |
| `star30_Albedo.mat` / `star30b_Mat.mat` | **新增 1:1 着色器** | 新建 `AiBA/HeroCharacter`（1:1 移植 Web `character-shading.js` `HERO_FRAG_BODY`），替换塑胶感 `Standard` 材质，补齐地板暖反光、鞋底接触 AO、转播级轮廓边与球衣微纤丝柔光。 |

## 二、五阶段实测数据（足底穿透、手球接触与起跳连续性）

| 阶段 | phaseProgress | jumpY (m) | 足底穿透 (mm) | 右手掌-球面距 (mm) | 左手-球面距 (mm) | 持球 |
| --- | ---: | ---: | ---: | ---: | ---: | --- |
| `01_catch` | 0.50 | 0.000 | 0.00 | 0.2 | 197.8 | Yes |
| `02_setpoint` | 1.00 | 0.000 | 0.00 | **5.7** | **8.9** | Yes |
| `03_release_start` | 0.00 | **0.000** | 0.00 | **9.6** | **9.8** | Yes |
| `04_release_mid` | 0.55 | 0.200 | 0.00 | **4.4** | 90.2 | Yes |
| `05_apex_follow` | 0.15 | 0.301 | 0.00 | 0.0 | 0.0 | No |
| `06_follow_snap` | 0.65 | 0.178 | 0.00 | 0.0 | 0.0 | No |
| `07_land_touchdown` | 0.05 | 0.000 | 0.00 | 0.0 | 0.0 | No |
| `08_land_recover` | 0.75 | 0.000 | 0.00 | 0.0 | 0.0 | No |

## 三、与 1.0.20 (build 30) 差异清单与复跑证据

- **1.0.20 差异清单**：
  1. 1.0.20 仅对第一人称露出的肘部裁切边做了收圆，未包含 `AimHandWithPalm` 掌心法线约束、`PoseFingers` 五指姿态、`Release` 连续起跳修复及 `AiBA/HeroCharacter` 材质光照。
  2. 本次提交均位于 `g5-full-migration`，需 Codex 合入试玩分支后在真机 iPhone 17 Pro Max 做热态逐帧复核。
- **静音前后图与多机位实拍**：
  - 改前（QD-11 基线）：`artifacts/qd-11/shot_{charge_setpoint,release_mid,follow_snap_done}_{front34,side}.png`
  - 改后（AGY-S10，含复古馆实时光照+倒影）：`artifacts/agy-s10/{02_setpoint,04_release_mid,06_follow_snap,07_land_touchdown}_{front34,side}.png`、`02_setpoint_hands_closeup.png`、`02_setpoint_match_portrait.png`
- **复跑命令**：
```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.AgyS10Star30Capture.RunAgyS10 \
  -logFile artifacts/agy-s10/unity-s10.log
```
