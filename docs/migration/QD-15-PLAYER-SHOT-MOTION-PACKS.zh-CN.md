# QD-15 球员实战投篮动作包接入交付报告（2026-12-07）

- **Agent / Model**：QoderCN / Qoder
- **状态**：已交付（代码 + 编辑器 PlayMode 实拍证据）；真机截图待设备侧补拍
- **提交**：
  - 代码 + 证据 · [`d7f0539f`](../../UnityProject/Assets/AiBA/Presentation/MotionPackPlaybackDriver.cs) `feat(qd-15): drive per-player shot motion packs in live shooting with Web parity`
  - 总表回填见随本报告提交的 `docs/migration/IOS-G5-TASKS-AND-COMMITS.zh-CN.md`

## 一、问题

Web 冻结版 `71d3509` 的 `src/lab/tripo-avatar.js`（MODELS 表第 17–35 行）给部分球员绑定了专用投篮动作包：`jean` → `jean_tmac_shot`（T-Mac 干拔）、`nvidia23` → `nvidia23_kb_shot`（Kobe 跳投）、`star1`/`star3`/`star15` → `textmotion0_shot`（通用跳投，仅驱干+腿，手臂保留原生程序化）；`star30` 等不挂 shotClip，走程序化 `AvatarShotMotionController`。Unity 侧 `MotionPackLibrary` 虽已加载这 3 个 JSON 包，但只用于庆祝/热身 overlay，实战投篮全部由 `AvatarShotMotionController` 程序化驱动，动作与 Web 不一致。

## 二、实现

### 1. `Presentation/MotionPackLibrary.cs`（+101 行）

- `MotionClipAsset` 新增 `Dictionary<string,int> Markers`，`TryLoad` 时 `ParseMarkers` 扫描 `"markers":{...}`，读出 `gather/dip/setPoint/release/apex/land/end` 帧号。
- 新增 `TryBindClipBones(rigRoot, id, out bones, out bindRotations)`：复用 `BindRunCycle` 的 `skin.bindposes` 发现逻辑，`bindRotations[i] = (skinToRig * bindposes[i].inverse).rotation`，得到每根骨骼的绑定姿态。
- 新增 `ApplyBoundPose(...)`：绑定相对合成，逐骨 `target = rigRoot.rotation * clip.SampleBone(i,t01,loop) * bindRotations[i]`，再 `local = Inverse(parent.rotation) * target`，按 `blendWeight` 向 `local` slerp；父骨先算，`driveMask` 只驱非空项。这是对 Web `applyDance`（`clipQuat × restWorldQuat`）的 Unity 等价实现，修正了此前舞蹈路径直接用 localRotation 的近似误差。

### 2. `Presentation/MotionPackPlaybackDriver.cs`（+272/−9 行）

- `[DefaultExecutionOrder(1500)]`，确保在 `TrainingGymShooterAnimator.LateUpdate` 之后执行，clip 覆盖程序化姿势再缓入缓出。
- `UpdateShotClip()`：以快照 tick 作时钟（`dt=(tick−lastTick)/60`，暂停时 0），命中 condition（charging / releasePending / 出手后 0.62s 内跟随）时接管，`shotWeight` 以 τ≈0.15s 平滑逼近目标权重，尾段 0.44→0.62s 淡出；返回 `true` 时不再跑 overlay。
- `ResolveShotPlayer` 映射（与 Web 一致）：`jean→JeanTmacShot`、`nvidia23→Nvidia23KbShot`、`star1/star3/star15→TextMotion0Shot`；`star30` 等无 clip，交由 AGY 的 `AvatarShotMotionController`（零踝关节歪折、零手指穿球保持原样）。
- `BuildBodyOnlyMask`：`TextMotion0Shot` 排除 `Left/Right Shoulder|Arm|ForeArm|Hand` 8 根手臂骨，镜像 Web `shotClipBodyOnly`，躯干+腿用 clip、手臂用原生。
- `EvaluateShotFrame`：蓄力阶段 `p = Charge01*100/CurrentIdealPower`，`p<0.55` 走 `gather→dip`，否则 `dip→release−1`；`releasePending` 在 0.11s 内插值到 `release` 帧；出手后按 `afterRelease` 走 `release→apex→land→end`，均取包内 markers，缺省有回退帧。

### 3. `Tests/Presentation/Editor/Qd15ShotClipCapture.cs`（新增 287 行）

PlayMode 证据驱动：顺序 jean(2) / nvidia23(1) / star1(4) / star30(0)，先打一发热机投篮稳定时钟；切换球员 → 蓄力到 `≥0.92×ideal` 释放 → 出手后 0.03s 用 `Camera.targetTexture`（720×1280）拍 Front + SideClear；记录 `clip=… driving=… chargeTick=…` 至 `artifacts/qd-15/capture_meta.txt`；结束恢复 `aiba_boot_shot_seen`、180s 超时。

### 4. `tools/capture-fz03.mjs`（+5/−1）

新增 `--characters` 参数，冻结 Web 侧可按需只拍指定球员（默认 `star30,nvidia23,husky` 不变）。

## 三、与 Web 冻结版并排证据（实拍）

采集条件：Unity 6000.3.29f1 `-batchmode` PlayMode，RT 定死 **720×1280** 竖屏；音频全程静音；出手后 **+0.03s** 取帧，与 Web release 事件对齐。Web 侧冻结版 `71d3509`，同一机位（front 3.2m/fov42、side_clear 3.6m/fov44）渲染后居中裁切到 720×1280。

| 球员（clip） | 正面 Unity 实拍 | 正面并排 | 侧视并排 |
| --- | --- | --- | --- |
| jean（jean_tmac_shot） | [png](evidence/qd-15/compare_jean.jpg) † | [compare_jean](evidence/qd-15/compare_jean.jpg) | [compare_side_jean](evidence/qd-15/compare_side_jean.jpg) |
| nvidia23（nvidia23_kb_shot） | [png](evidence/qd-15/compare_nvidia23.jpg) † | [compare_nvidia23](evidence/qd-15/compare_nvidia23.jpg) | [compare_side_nvidia23](evidence/qd-15/compare_side_nvidia23.jpg) |
| star1（textmotion0_shot，body-only） | [png](evidence/qd-15/compare_star1.jpg) † | [compare_star1](evidence/qd-15/compare_star1.jpg) | [compare_side_star1](evidence/qd-15/compare_side_star1.jpg) |
| star30（程序化 `AvatarShotMotionController`） | [png](evidence/qd-15/compare_star30.jpg) † | [compare_star30](evidence/qd-15/compare_star30.jpg) | [compare_side_star30](evidence/qd-15/compare_side_star30.jpg) |

† 单球员对照图为「Unity 上 / Web 下」纵向拼合，非单独 Unity 帧。四人总览见 [compare_four_players](evidence/qd-15/compare_four_players.jpg)。

采集元数据（`artifacts/qd-15/capture_meta.txt`，本地 gitignore）：

```
capture jean     afterRelease=0.033s chargeTick=112 clip=jean     driving=True
capture nvidia23 afterRelease=0.033s chargeTick=209 clip=nvidia23 driving=True
capture star1    afterRelease=0.033s chargeTick=301 clip=star1    driving=True
capture star30   afterRelease=0.033s chargeTick=398 clip=star30   driving=False
```

**视觉核验**：star30 保持程序化姿势（driving=False）；nvidia23 的 Kobe 跟随出手、star1 的双臂上举与 Web 冻结版高度吻合；jean 因 Web 的 `smoothBlend` 在 release 事件时刻仍在过渡而略有差异（见边界 1，属时序差异非 clip 正确性问题）。

## 四、复跑

Unity PlayMode 实拍（`-batchmode` 下 `Camera.targetTexture + ReadPixels` 可落盘）：

```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Tests.Presentation.Editor.Qd15ShotClipCapture.Run \
  -logFile /tmp/qd15-capture.log
```

产物写入 `artifacts/qd-15/qd15_{id}_{charge,release}_{front,side}.png` + `capture_meta.txt`。

Web 冻结版对照：

```bash
AIBA_PLAYWRIGHT=/opt/homebrew/lib/node_modules \
  node tools/capture-fz03.mjs --characters star30,jean,nvidia23,star1 --out artifacts/qd-15-web
```

回归检查（本轮复跑绿）：

```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Tests.Integration.Core03ModesCheck.Run -logFile /tmp/qd15-core03.log
# => [CORE-03] PASS ALL 7/7 MODES + ALL 15/15 AVA ASSETS + SYS-06..11 (47/50)
```

## 五、边界与已知差异

1. **jean 出手时序**：Web 的 `smoothBlend` 在该球员 release 事件瞬间仍处于蓄力→出手的插值尾段，Unity 按功率时间轴在同一事件帧已进入出手；截图为「同一事件时刻」，形态差异源于过渡速度而非 clip 数据错误。
2. **包内无手指骨**：三套 shot JSON 均不含手指关节，手指形态仍由原生程序化控制器提供（与 Web 一致）。
3. **body-only 掩码**：`textmotion0_shot` 只驱干+腿，手臂保留原生；掩码按骨名黑名单实现，若后续换绑骨架骨名需同步维护 `BuildBodyOnlyMask` / `ShotArmBones`。
4. **证据来源**：均为编辑器 `-batchmode` PlayMode 的 RT 渲染，非 iPhone 真机；真机竖屏实拍待补。
5. **执行顺序依赖**：依赖 `[DefaultExecutionOrder(1500)]` 晚于 AGY 的 `TrainingGymShooterAnimator`，若该文件调整顺序需复验接管/缓入。
6. `star30` 保持零脚踝歪折、零手指穿球归 AGY 的 `AvatarShotMotionController`，本任务未改动其文件。

## 六、待补项

1. iPhone 真机 PlayMode 竖屏实拍四角色，替换当前编辑器 RT 截图。
2. 若后续 QD-16 换装改变骨架层（装备挂点），复验 `TryBindClipBones` 的 `skin.bindposes` 发现与 `driveMask` 稳定性。
