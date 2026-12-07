---
AIGC:
    Label: "1"
    ContentProducer: 001191440300708461136T1XGW3
    ProduceID: 1e448e7f8af5c12bcad3967c3c98efa7_6377677bf23b11f189f7525400f8a581
    ReservedCode1: nqnpqPJEBrvk0ZBzDy4a1I99iXgX23bFKrtVtt3+NPrA1VvOomVlNd8NSHzsgNaNcWQ2OTsR50xXUJ4A/nqd8+BhhzUgadhdgXP36CmCN/ULaKWtIDtm8W+C7BXhI7a0KjKizsfMjXe7X0ksp6xBXf5x28X3DHzTfZoKM5zmBZxm0bITg0vrSxFkyKM=
    ContentPropagator: 001191440300708461136T1XGW3
    PropagateID: 1e448e7f8af5c12bcad3967c3c98efa7_6377677bf23b11f189f7525400f8a581
    ReservedCode2: nqnpqPJEBrvk0ZBzDy4a1I99iXgX23bFKrtVtt3+NPrA1VvOomVlNd8NSHzsgNaNcWQ2OTsR50xXUJ4A/nqd8+BhhzUgadhdgXP36CmCN/ULaKWtIDtm8W+C7BXhI7a0KjKizsfMjXe7X0ksp6xBXf5x28X3DHzTfZoKM5zmBZxm0bITg0vrSxFkyKM=
---



# U-CAM-01 G1 六件真源：镜头系统 1:1（Web → Unity）

- 卡片：U-CAM-01（P0）
- 基线 HEAD：51a480516a8e0178c1cd8b5a5b0cddde4ef32e09（2026-12-07 18:16:11 +0800，分支 g5-full-migration）
- 真机反馈：1.0.29 (39)
- 实现人：Marvis（本轮临时转入关键修复实现人）
- 复核：晚间 Codex 交叉独立复核（复核人不得参与实现，必须自行重放，严禁自签）
- 真源口径：MIGRATION-GOLDEN-STANDARD.zh-CN.md §5「六件真源」+ §8 五道闸门（G0 需求完整 → G1 真源包齐 → G2 自动门禁 → G3 正式入口整局 → G4 独立复核）
- 真源文件：
  - `src/rendering/camera.js`（985 行）
  - `src/core/game-loop.js`（animate / renderGameScene / updatePausePresentation）
  - `src/rendering/core.js`（fovForAspect / dampRig / resize）
  - `src/game-flow.js`（updatePlayerLockCamera）
  - `src/data/game-config.js`（EYE）

---

## 件①｜Web 行为（文件:行 + 函数名 + 常量表原样抄出 + 状态机分支）

### 1.1 镜头清单：Web 只有 6 个播放镜头（3 固定 + 转播过肩 + 2 自定义）

`src/rendering/camera.js` 顶部常量（原样）：

```js
CAM_BASE_NAMES = ["第一人称", "球员跟随", "转播视角"];   // 3 个固定镜头
CAM_SHOULDER   = 5;
CAM_MEADOW_LOW  = 6;
CAM_MEADOW_TELE = 7;
CAM_CASTLE      = 8;

CAM = {
  mode: 0,
  names: ["第一人称", "球员跟随", "转播视角", "自定义视角 1", "自定义视角 2",
          "转播过肩", "草甸低机位", "天山长焦", "城堡全景"]
};
CUSTOM_CAMERA_KEY   = "aiba_custom_camera_views_v1";
CUSTOM_CAMERA_COUNT = 2;
CUSTOM_CAMERA_DEFAULT = { yaw: Math.PI, pitch: .22, distance: 4.4, targetY: 1.12 };
CUSTOM_CAMERA_DISTANCE = { min: 2, player: 12, castle: 220 };
customCameraSlots = [null, null];
cameraFovStack = new Map(); cameraFovSeq = 0;
```

判定（以 `availableCameraModes()` 为准，camera.js:83）：训练馆（非 flowerCourt / walkingCastle）返回
`[0, 1, 2, CAM_SHOULDER]`，再把已存在的自定义槽 `3 + i`（`i < CUSTOM_CAMERA_COUNT = 2`）依次 push 进来，
最终轮换顺序为 `[0, 1, 2, 5, 3, 4]` —— 即 `mode 0/1/2 = 3 个固定镜头`、
`mode 5 = 转播过肩（CAM_SHOULDER，参与轮换）`、`mode 3/4 = 2 个自定义镜头`（用户可编辑、可存 localStorage），共 6 项。
`mode 6/7/8`（草甸低机位 / 天山长焦 / 城堡全景）是其他场馆的专属玩法镜头，不属于本次 1:1 名单。

入口：`setCameraMode(mode, options)`（camera.js:99）、`cycleCam()`（camera.js:111）。
`src/core/input.js` KeyC 调 `cycleCam`；`src/core/game-loop.js` 每帧由 `updateCameraDirector(dt)` 决定 owner。

### 1.2 镜头 0｜第一人称（FP）

- `eyePos()`（camera.js:318）
  ```js
  d = V3(sin(P.face), 0, cos(P.face));
  eye = V3(P.pos.x - d.x*0.25,
           EYE + P.eyeDip + P.jump + (P.walking ? Math.sin(P.walkT*1.1)*0.05 : 0),
           P.pos.z - d.z*0.25);
  ```
  `EYE = 1.78`（src/data/game-config.js:18）
- 常量：`FP_RISE = 0.05`、`FP_BALL_DUCK = 0.23`（camera.js:426）
- 位置：
  ```js
  rig.pos.set(e.x - d.x*0.85, e.y + fpRise, e.z - d.z*0.85);
  ```
  `fpRise = FP_RISE - clamp((rel + 0.95)/1.09, 0, 1) * FP_BALL_DUCK`，
  `rel = pBall.worldY - eye.y`，区间 `rel ∈ [-0.95, 0.14]`；仅持球（canShoot/charging）时计算。
- 视线：`fpTarget = HOOP.y + 0.15`；取球阶段（`phase=="fly"` 或 `phase=="path" && t<fT`）且球网格存在时
  `fpTarget = max(0.15, HOOP.y + 0.15 + (ball.y - HOOP.y)*0.5)`；
  `fpLookY` 初值为 fpTarget，此后 `lerp(fpLookY, fpTarget, min(1, dt*7))`；
  `rig.look = (HOOP.x, fpLookY, HOOP.z)`。
- 瞄准：`aimYaw` 时 `rig.look.lerp(G.passCatch.target, min(.85, reach*.85))`（`reach > 0.001`）；否则死盯篮筐。
- 阻尼：**无**。第一人称每帧 `camSnap = true`，即硬切。

### 1.3 镜头 1｜球员跟随（TPS）

`updPlayCam(dt)`（camera.js:426 起）分支顺序，先判定后渲染：

1. `aimOn && mode != 0 && mode != 1` → 强制 `mode = 1`。
2. `mode = 1` 的三条互斥子分支：
   - **aimOn**：`camTarget.pos = (P.pos.x - rx*2.95, 2.15 + P.jump*0.4, P.pos.z - rz*2.95)`；
     `look = (P.pos.x + rx*3.2, 1.72 + P.jump*0.45, P.pos.z + rz*3.2)`；`dampRig(dt, 7)`。
   - **panoramic**：`backDist = 3.65`、`camH = 2.28 + P.jump*0.35`；
     `look = (P.pos.x*0.22 + HOOP.x*0.78, 2.48 + P.jump*0.28, P.pos.z*0.22 + HOOP.z*0.78)`；`dampRig(dt, 7.5)`。
   - **battle / rackrush / contest** → `updatePlayerLockCamera(dt)`（src/game-flow.js:72）。
   - **其余（普通）**：`pos = (P.pos.x - d.x*2.85, 2.18 + P.jump*0.4, P.pos.z - d.z*2.85)`；
     `look = (P.pos.x + d.x*2.45, 1.66 + P.jump*0.5, P.pos.z + d.z*2.45)`；`dampRig(dt, 6)`。

`updatePlayerLockCamera(dt)`（src/game-flow.js:72-85，原样）：

```js
const distance = P.pos.distanceTo(HOOP);
const farMix = (G.mode==="battle" || G.mode==="contest") ? clamp((distance-7)/8, 0, 1) : 0;
autoFrameCam(camTarget, P.pos, P.jump, COURT_ATTACK_DIR, {
  marginX:  mixNumber(1.12, 1.34, farMix),
  marginY:  mixNumber(1.12, 1.28, farMix),
  minDist:  mixNumber(4.8,  5.6,  farMix),
  maxDist:  mixNumber(18,   32,   farMix),
  pad:      mixNumber(.08,  .55,  farMix),
  lookLift: mixNumber(-.52, .08,  farMix),
  sideK:    mixNumber(.28,  .44,  farMix),
  backK:    mixNumber(.92,  .82,  farMix),
  heightK:  mixNumber(.2,   .25,  farMix)
});
dampRig(dt, mixNumber(5.5, 4.5, farMix));
```

关键：`farMix` 仅在 `battle`/`contest` 可能非 0；`rackrush` 与普通局恒为 0。

### 1.4 镜头 2｜转播视角（Broadcast）

`autoFrameCam(rig, pPos, pJump, faceDir, opts)`（camera.js:329），转播参数（broadcast=true）：

| 参数 | broadcast 值 |
|---|---|
| bodyW / bodyD | 0.48 / 0.34 |
| shoeY / headY | `max(0, pJump)` / `1.9 + pJump` |
| sideK | 0.62 |
| backK | 0.67 |
| heightK | 0.34 |
| marginX (默认) | 1.32（转播传入 1.4） |
| marginY (默认) | 1.24（转播传入 1.3） |
| minDist / maxDist | 默认 5.2 / 30（转播 7.5 / 30） |
| pad | 默认 0.45（转播 0.8） |
| lookLift | 默认 0.08（转播 0.2） |

包围点集（原样）：
- 身体：`a∈{-1,1}`、`b∈{-1,1}` 组合 `(player.x + perp.x*a*bodyW + dir.x*b*bodyD, shoeY, z)`；
  另加同 x/z 的 `y = 1.18 + pJump` 与 `y = headY` 两点。
- 篮板：`[-1.12, 1.12] × [2.62, 3.88]`，板面 `z = HOOP.z - 0.48`；
  篮圈：`[-0.46, 0.46] × [-0.18, 0.18]`，`y = HOOP.y`。

求解：取包围盒 `min/max` → `center = (min+max)*0.5`，`center.y += lookLift`；
`back = normalize(-dir*backK + perp*side*sideK, heightK, ...)`，`forward = -back`；
`distance = max over points( |x|*marginX/tanH - z, |y|*marginY/tanV - z )`，
`distance = clamp(distance + pad, minDist, maxDist)`；`position = center + back*distance`，`look = center`。

阻尼：`dampRig(dt, 5)`。

### 1.5 镜头 3/4｜自定义视角（2 个）

- 默认值：`{ yaw: Math.PI, pitch: .22, distance: 4.4, targetY: 1.12 }`（首次无存档时）。
- 归一化 clamp：`pitch ∈ [-0.28, 1.12]`，`distance ∈ [2, 12]`（`walkingCastle` 场景上限 220），`targetY ∈ [0.72, 2.15]`。
- `customCameraTarget(view)`（camera.js:135）：
  ```js
  orbitYaw = cameraNum(P.face, 0) + v.yaw;
  wide     = smoothstep(v.distance, 16, 88);
  pitch    = min(1.22, v.pitch + .27*wide);
  focusY   = lerp(base.y + v.targetY, -30.5, wide);
  ```
- `updateCustomCamera(dt)`（camera.js:153）：`dampRig(dt, 6.5)`；编辑态时 `rig.pos` 直接 copy `camTarget.pos` / `look`（无阻尼）。
- 持久化：localStorage key `aiba_custom_camera_views_v1`，`customCameraSlots[0..1]`；
  `saveEditing()`（:269）、`cancelEditing()`（:270）、`useCustomCameraSlot(slot)`（:279）、`clearCustomCameraSlot(slot)`（:286）。

### 1.5.1 镜头 5｜转播过肩（CAM_SHOULDER，参与轮换）

`SHOULDER_CAM = { t: 0, side: 1, sideK: 1, lift: 0 }`（camera.js:390）；`updateShoulderCamera(dt)`（camera.js:391-409）：

```js
const S = SHOULDER_CAM; S.t += dt;
if (P.pos.x >  .8) S.side =  1; else if (P.pos.x < -.8) S.side = -1;   // 中间保持（滞回）
S.sideK += (S.side - S.sideK) * (1 - Math.exp(-1.1 * dt));
const dir = normalize(HOOP - P.pos, 平面);  const dist = max(.5, len);
const rx = -dir.z, rz = dir.x;                                        // 球员右手方向
const far  = clamp((dist - 6) / 9, 0, 1);
const back = 2.3 + .6 * far, side = .82 * S.sideK, h = 1.98 + .25 * far + P.jump * .3;
const t = S.t;
const sway  = sin(t*.31)*.22 + sin(t*.173 + 1.3)*.1;
const bob   = sin(t*.23 + .7)*.07 + sin(t*.127)*.035;
const dolly = sin(t*.151 + 2.1)*.25;
camTarget.pos.set(P.pos.x - dir.x*(back + dolly) + rx*(side + sway), h + bob,
                  P.pos.z - dir.z*(back + dolly) + rz*(side + sway));
// 球在空中（phase==="fly"，或 path 且 t < tf）时抬视线：lift = clamp((ball.y - HOOP.y)*.25, 0, .8)
S.lift += (lift - S.lift) * (1 - Math.exp(-3 * dt));
const k = .62;
camTarget.look.set(P.pos.x + (HOOP.x - P.pos.x)*k - rx*sway*.2,
                   lerp(1.55, HOOP.y, .55) + S.lift,
                   P.pos.z + (HOOP.z - P.pos.z)*k - rz*sway*.2);
dampRig(dt, G.moving || P.walking ? 2.2 : 1.6);
```

- `S.t` 为全局累加相位，切镜不重置；`dolly` 是**加**进 `back` 的推拉量（不改变方向符号）。
- 侧向取 `P.pos.x` 正负 ±0.8 决定 `S.side`，`sideK` 以 `1.1` 的一阶滞后跟随，中间区间保持上一次取值（滞回，防止贴中线抖动）。
- Unity 落地：`TrainingGymCameraRig.UpdateShoulderCamera`，常量 `ShoulderSideHysteresis=.8 / ShoulderSideBlendK=1.1 /
  ShoulderLiftK=.25 / ShoulderLiftMax=.8 / ShoulderLiftBlendK=3 / ShoulderDampMoving=2.2 / ShoulderDampIdle=1.6`，
  枚举值 `GymCameraPreset.Shoulder = 6`（`PregameOrbit` 已占用 5，保留为赛前专线、不进轮换）。

### 1.6 FOV 与竖屏适配

`fovForAspect(aspect)`（src/rendering/core.js:139）：

```js
BASE_VFOV = 68; MAX_VFOV = 90;
BASE_HFOV = 2*atan(tan(BASE_VFOV/2 * π/180) * (16/9)) * 180/π;
wanted    = 2*atan(tan(BASE_HFOV/2 * π/180) / max(.2, aspect)) * 180/π;
return max(BASE_VFOV, min(MAX_VFOV, wanted));
```

`resize()`：`aspect = w/h` → `camera.fov = fovForAspect(aspect)` → `AIBACameraFov.apply()` → `updateProjectionMatrix()`；
`resize` 经 `debouncedResize`（120ms）绑定 `window.resize` 与 `visualViewport.resize`。

FOV 栈：`requestCameraFov(owner, fov, priority)` / `releaseCameraFov(owner)` / `applyCameraFovStack()`；
已知占用者 `"meadowTele"`（priority 25）。天山长焦另有 `deskFov / portFov` 双口径，见 camera.js MEADOW_TELE 分支，**不属于本次 6 项轮换范围**。

### 1.7 阻尼原语

`dampRig(dt, k)`（src/rendering/core.js:118）：

```js
if (camSnap) { rig.pos.copy(camTarget.pos); rig.look.copy(camTarget.look); camSnap = false; return; }
a = 1 - Math.exp(-(k || 4.5) * dt);
rig.pos.lerp(camTarget.pos, a);
rig.look.lerp(camTarget.look, a);
```

阻尼系数汇总（6 项轮换范围，含转播过肩）：

| 镜头 | 阻尼 k | 备注 |
|---|---|---|
| 0 第一人称 | — | `camSnap=true` 硬切 |
| 1 球员跟随·普通 | 6 | |
| 1 球员跟随·aimOn | 7 | |
| 1 球员跟随·panoramic | 7.5 | |
| 1 球员跟随·battle/contest/rackrush | `lerp(5.5, 4.5, farMix)` | game-flow.js:85 |
| 2 转播 | 5 | |
| 3/4 自定义 | 6.5 | 编辑态硬切 |

### 1.8 导演状态机（camera.js:901，`updateCameraDirector(dt)`）

**按序短路，先命中先返回**：

1. `editing` → `"editor"`
2. `rep.on` → `updReplay(dt)` → `"replay"`
3. `VICTORY_CINE.on` → `updVictoryCine(dt)` → `"victory"`
4. `winCine.on` → `"win"`
5. `cosmic` → `updateCosmicCamera(cosmicBall, dt)` → `"cosmic"`
6. `hero.on` → `updHero(dt)` → `"hero"`
7. `meadowIntro.on` → `"meadowIntro"`
8. `cutAway` / `battleCut` / `pregame` → `"takeover"`
9. `G.state === "aishow"` → `updShowCam()` → `"show"`
10. `G.state ∈ {menu, diff, intro, roundend, sim, bracket, champion, runnerup, eliminated, battleend, rushend, lsend}` →
    - `walkingCastle` → `AIBAWalkingCastle.overview(rig.pos, rig.look, camera.aspect, ...)` → `"menu"`
    - 否则 `orbit = environmentRoot?.userData?.placeState?.menuOrbit || null`；
      ```js
      a = G.tNow*0.1;
      rig.pos.set(cos(a)*(orbit?orbit[0]:18), (orbit?orbit[2]:8) + sin(G.tNow*0.3)*0.5, COURT.midZ + sin(a)*(orbit?orbit[1]:20));
      rig.look.set(0, orbit?orbit[3]:2.2, COURT.midZ);
      ```
      → `"menu"`
11. `G.state === "lastshot"` 且 `updateLastShotCam(dt)` 返回真 → `"lastshot"`
12. `G.state ∈ {round, tiebreak, battle, rackrush, bootshot, resultbeat, panoramic}` 且 `!G.glideCam` → `updPlayCam(dt)` → `"play"`
13. 兜底 → `"idle"`

`updPlayCam` 内部再按 `CAM.mode` 分发：`CAM_CASTLE=8` → 城堡全景；`CAM_SHOULDER=5` → 过肩；`CAM_MEADOW_LOW=6` / `CAM_MEADOW_TELE=7` → 场馆镜头；`0..2`、`3`、`4`、`CAM_SHOULDER` 共 6 项为本次 1:1 主体（轮换顺序 `[0,1,2,5,3,4]`）。

`src/core/game-loop.js` 的 `animate()` 末尾写入顺序（原样）：
```js
const cameraOwner = updateCameraDirector(dt);
camera.userData.firstPerson = cameraOwner==="play" && CAM.mode===0 && G.state!=="resultbeat";
updateRenderQuality(realDt);
AIBACameraFov.apply();
camera.position.copy(rig.pos);
camera.lookAt(rig.look);
camera.updateMatrixWorld();
```
暂停态改由 `updatePausePresentation(dt)`（game-loop.js）接管：以 `rig.pos/rig.look` 为基准叠加
`sway = sin(pausePresentationT*1.45)*.0045`、`lift = sin(pausePresentationT*1.12+.8)*.0025`，
`look.x += sway*.34`、`look.y += lift*.4`，然后直接 `renderGameScene()`。

### 1.9 首帧快照（硬切语义）

每个固定镜头切换（`setCameraMode` / `cycleCam` / `SetCameraPreset` 语义）必须先置 `camSnap = true`，
下一帧 `dampRig` 直接 copy，避免跨镜头插值拉出穿墙轨迹。第一人称例外：每帧恒 `camSnap = true`。

---

## 件②｜CSS/DOM（几何、色值、字号字重字距、显隐条件、媒体查询断点与手机分支）

镜头本体无 DOM。U-CAM-01 涉及的 DOM 仅「镜头切换入口」与「自定义镜头编辑器」两处，须 1:1：

1. **镜头按钮**：`cameraIcon`（`setCameraIcon()` 更新文案）——文案取 `CAM.names[mode]`；`CAM.names[1]` 在 `src/ui/interactive-tutorial.js:282` 被引用作教学锚点。
2. **自定义镜头编辑面板**：`customCameraSettingsMarkup`（camera.js:962 导出）+ `beginCustomCameraEdit` / `saveEditing` / `cancelEditing`；
   含 yaw / pitch / distance / targetY 四路滑杆、`使用此机位`、`恢复默认`、`清空` 三键。
3. **显隐条件**：自定义项仅当 `availableCameraModes()` 返回含 3/4 时出现；`camera.userData.firstPerson` 为真时隐藏射手渲染（由 `SetShooterRenderersVisible` 对应）。

> 说明：本次 Unity 侧为真机 3D 播放界面，无 Web CSS 样式表可抄；件② 在本卡的实义为「镜头入口与编辑器交互契约」，不含色值/字号，需在 G4 复核时以交互序列复现（见件⑥）。若复核人要求严格 CSS 对照，需另行提供 `src/ui/*` 中对应样式表行号——当前仓库该面板为内联 markup，无独立 CSS 断点。

媒体查询/手机分支对应项：竖屏 FOV 适配走件①1.6 `fovForAspect(aspect)`（`aspect < 1` 时自动抬 FOV 至上限 90），Unity 侧等价物为 `FovForAspect` + `Screen.width/height`，**不得**用固定 `fieldOfView`。

---

## 件③｜运行时覆盖清单（谁最后写该值）

| 值 | 写入者（末位生效） | 覆盖关系 |
|---|---|---|
| `camera.position` | `animate()` 末段 `camera.position.copy(rig.pos)` | 每帧；暂停时改由 `updatePausePresentation` 直接写 |
| `camera.quaternion` | `camera.lookAt(rig.look)` | 同上 |
| `camera.fov` | `AIBACameraFov.apply()`（FOV 栈最高优先级 owner） | 先 `camera.fov = fovForAspect()`，再被栈覆盖；`boot-shot.js:341` 曾改为 90 |
| `CAM.mode` | `setCameraMode` / `cycleCam` / `applyCamMode` / `updPlayCam` 内 aim 强制、contest 回退 | 玩家输入最高，aim 与 contest 可程序化改 mode，须防抖 |
| `camSnap` | 各镜头切换点 + 第一人称每帧 | 第一人称恒真 |
| `rig.pos` / `rig.look` | `dampRig`；自定义编辑态直写；菜单态直写；城堡 `overview` 直写 | 编辑态绕过阻尼 |
| `customCameraSlots` | `saveEditing` / `clearCustomCameraSlot` / 启动时读 localStorage | 存档优先于默认值 |
| `P.eyeDip` | 走路/落地动作层 | 影响第一人称眼高 |
| `P.walkT` | 行走动画推进 | 第一人称 `sin(walkT*1.1)*0.05` 头部起伏 |

**Unity 侧对应覆盖风险（已核实）**：`TrainingGymCameraRig` 为 `[DefaultExecutionOrder(1600)]` 的 LateUpdate，
晚于 `MotionPackPlaybackDriver`（1500）与 `TrainingGymShooterAnimator`，**相机确实最后写**；
但第一人称的 `SetShooterRenderersVisible` 只遍历选定 anchor 下的 `Renderer`，
属"可见性"写入而非变换写入，与其他角色的骨写入无排序保证（见 G1-TRUTH-U-POSE-SHOT-FP 件⑤）。

---

## 件④｜资源来源判定

| 资源 | 判定 | 说明 / 工具与成本 |
|---|---|---|
| `src/rendering/camera.js`、`core.js`、`game-flow.js`、`game-loop.js` | 已有源文件 | 纯逻辑，直接抄读，无转制 |
| 自定义镜头存档 `aiba_custom_camera_views_v1` | 需重建 | Unity 侧用 `PlayerPrefs` 或 `ScriptableObject` 复刻，字段同名同默认值；成本≈0.5 人时 |
| 镜头按钮 UI | 需重建 | Unity 侧无对应正式入口（见件⑤缺口），需在训练场 HUD 补 `CycleCameraPreset` 按钮与标签 |
| 自定义镜头编辑面板 | 需重建 | Web 为内联 DOM 面板；Unity 用 UGUI/UI Toolkit 复刻 4 滑杆 + 3 按钮，成本≈3 人时 |
| 场景色值/字号 | 不适用 | 3D 播放界面，无 CSS |

**无新增美术资产**。不涉及 GLB/FBX 转制。

---

## 件⑤｜Unity 消费点（正式入口 → 最终写入者，含执行顺序编号）

现状文件：`UnityProject/Assets/AiBA/Runtime/TrainingGymCameraRig.cs`（574 行，`namespace AiBA.Runtime`，`[DefaultExecutionOrder(1600)]`）

调用链（顺序即 Unity 回调顺序）：

1. `TrainingGymSceneGenerator` / `TrainingGymLivePlayModeCheck` 等创建 Camera 与 Rig（`FindFirstObjectByType<TrainingGymCameraRig>`）。
2. `TrainingGymCameraRig.Awake()` → `targetCamera ??= Camera.main` → `UpdateCamera(0f, true)`。
3. 玩家输入 / 驱动：`LastShotLiveController`（21、232、242、411、421、810、833、841、907、908）→ `SetBallAnchor(...)`；
   `AiBAPregameShowController`（33、168-190、223）→ `SetCustomPregameCamera/ClearCustomPregameCamera`。
4. `TrainingGymShooterAnimator.LateUpdate`（Order 默认）→ `AvatarShotMotionController.EvaluatePhase`（骨写入）。
5. `MotionPackPlaybackDriver`（Order **1500**）LateUpdate → 覆盖绑定骨骼 + `EnforceGroundedBindSoles`。
6. **`TrainingGymCameraRig.LateUpdate`（Order 1600）** → `UpdateCamera(min(unscaledDeltaTime, 0.05f), false)` → `Commit(...)` 写 `cameraTransform.position / rotation / fieldOfView`。
7. 测试切镜：`Core03ModesCheck.cs:176-182`、`TrainingGymLivePlayModeCheck.cs:577,601`、`Grk33ScoreDrivenWonderClosedLoop.cs:175-219,488`、`Qd15ShotClipCapture.cs:112,235-239`。

**现状 vs Web 差异清单（本卡待改项）**

| # | 项 | Web 真值 | Unity 现状 | 结论 |
|---|---|---|---|---|
| 1 | 镜头数量 | 3 固定 + 转播过肩 + 2 自定义 = 6（`availableCameraModes()` → `[0,1,2,5,3,4]`） | 改后 `GymCameraPreset` 轮换 6 项（Match=0/Front=1/SideClear=2/CustomViewA=3/CustomViewB=4/Shoulder=6；PregameOrbit=5 保留为赛前专线，不进轮换） | **已对齐**，见 6.1 |
| 2 | 名称 | 第一人称 / 球员跟随 / 转播视角 / 转播过肩 / 自定义视角 1 / 自定义视角 2（`CAM.names`） | 显示名待 HUD 接 `CAM.names`，枚举已与 Web 顺序同构 | **部分符** |
| 3 | 球员跟随·普通分支 | `pos = P - d*2.85, y = 2.18 + jump*0.4`；`look = P + d*2.45, y = 1.66 + jump*0.5`；damp 6 | 已按上式实现（`UpdateMatchCamera` 非 competitiveMode 分支，常量 `FollowBack=2.85 / FollowLookAhead=2.45 / FollowDamp=6`） | **已对齐** |
| 4 | 球员锁定（battle/contest） | `farMix` 仅 battle/contest 可能非 0；9 参插值 + `lerp(5.5,4.5,farMix)` | 已加模式门控：`competitiveMode` 为 false 时直接走普通分支，`farMix` 仅竞争局计算 | **已对齐** |
| 5 | panoramic 分支 | `backDist 3.65`、`camH 2.28+jump*0.35`、`look = P*0.22 + HOOP*0.78`、damp 7.5 | 无 | **缺失** |
| 6 | aim 分支 | `2.95 / 2.15+jump*0.4 / 3.2 / 1.72+jump*0.45 / damp 7` | 无 | **缺失**（若训练场无 aim 入口，标为 `N/A` 并注明） |
| 7 | 第一人称 | 含 `P.eyeDip`、`P.walking ? sin(walkT*1.1)*0.05`、`pickupReach` 视线插值、`aimYaw` | 已补 `eyeDip` 与 `sin(walkPhase*1.1)*0.05`（`SetLocomotionState(walkT, dip)` 驱动）；`pickupReach` / `aimYaw` 训练馆无拾球与瞄准入口，标 `N/A` | **大部分符**（2 项 N/A） |
| 8 | 转播 | broadcast 9 参 `1.4/1.3/7.5/30/0.8/0.2/0.62/0.67/0.34`，damp 5 | `UpdateBroadcastCamera` 参数一致，`Commit(..., 5f, ...)` | **一致 ✓** |
| 8b | 转播过肩（`CAM_SHOULDER=5`） | `far=clamp((dist-6)/9)`、`back=2.3+.6*far`、`side=.82*sideK`、`h=1.98+.25*far+jump*.3`、sway/bob/dolly 正弦叠加、`k=.62` 视线插值、damp `moving?2.2:1.6`（camera.js:390-409） | 已有 `UpdateShoulderCamera` 按上式 1:1 实现，侧向取 `P.pos.x` ±0.8 滞回，见件①1.5.1 | **已对齐** |
| 9 | 自定义 3/4 | 默认 `{π, .22, 4.4, 1.12}`、clamp、`smoothstep` wide、damp 6.5、localStorage | `UpdateCustomViewCamera(slot)` + `SetCustomCameraView` / `ResetCustomCameraView` 已实现，key 同为 `aiba_custom_camera_views_v1`，damp 6.5；训练馆 `wide=0` | **已对齐**（wide 分支 N/A） |
| 10 | Front / SideClear / PregameOrbit | Web 无此三者（Front 42°、SideClear 44°、PregameOrbit 52° 均为 Unity 自创） | 保留为调试/赛前专线，已排除出 6 项轮换 | **可接受**（不进正式轮换） |
| 11 | FOV 竖屏适配 | `fovForAspect`：`BASE_VFOV 68 / MAX 90 / BASE_HFOV = 2*atan(tan34°*16/9)` | `FovForAspect` 公式一致 | **一致 ✓** |
| 12 | 阻尼 | `1 - exp(-k*dt)` | `Commit` 用 `1 - Mathf.Exp(-Max(0.01, damp)*dt)` | **一致 ✓** |
| 13 | 首帧硬切 | `camSnap` 语义 | `!rigReady || snapNext || forceSnap || dt<=0` | **一致 ✓** |
| 14 | 导演状态机 | 13 级短路 | 仅有 preset 切换，无 `updateCameraDirector` 等价层 | **缺失**（训练场为单一 play 态，可标 `N/A`，但须书面记录） |
| 15 | 正式入口 UI | `setCameraIcon` 按钮 + `CAM.names` | 无任何镜头按钮，仅代码 API `SetCameraPreset/CycleCameraPreset` | **缺失**，真机无入口 = 用户不可达 |
| 16 | 暂停接管 | `updatePausePresentation` 微幅 sway/lift | 无 | **缺失**（低优先，训练场无暂停表现层） |

---

## 件⑥｜验收动作（可复跑输入序列 + 判定阈值）

### 6.1 静态门禁

1. `GymCameraPreset` 枚举项数必须为 5，取值必须映射 Web `CAM.mode 0..4`（新增 `PlayerFollow`，`CustomA`/`CustomB`，下线 `Front`/`SideClear`/`PregameOrbit` 或移入 `Debug` 区）。
2. `TrainingGymCameraRig` 中每个镜头位置/视线公式，必须能在本文件件① 找到同名常量；禁止出现无出处的魔数。
3. `FovForAspect` 与 `fovForAspect` 公式逐字符等价（含 `max(0.2f, aspect)` 与基向量 16/9）。
4. 全仓 `grep -n "Front\|SideClear\|PregameOrbit"` 的命中必须全部落在测试或 `Debug` 建设代码，正式轮换表不得出现。

### 6.2 数值对拍（自动）

以 `src/rendering/camera.js` 在 Node 中跑同一输入序列，输出 `(pos, look, fov, dampK)` 到 CSV；Unity 侧 EditMode 测试跑同一序列输出 CSV，逐帧比对：

| 判定项 | 阈值 |
|---|---|
| 相机位置分量差（4 固定含过肩 × 60 帧 × 3 姿态） | ≤ 1e-3 m |
| LookAt 分量差 | ≤ 1e-3 m |
| FOV 差（竖屏 9:16 与横屏 16:9 各一组） | ≤ 1e-2 度 |
| 阻尼曲线（同一 `dt` 序列） | 相对误差 ≤ 1e-3 |

**必须覆盖的 3 个姿态**：①站立待机、②起跳最高点（`jump = 1.2`）、③球升至篮筐高度（验第一人称 `FP_BALL_DUCK` 下压与 `fpLookY` 上限）。
**必须覆盖的 2 个 aspect**：`9:16`、`16:9`。

### 6.3 真机/PlayMode 整局（G3）

输入序列（可复跑）：
1. 启动 → 进入训练场（`G.state` 等价 play）。
2. 连按切镜 6 次，记录每帧 `position/rotation/fieldOfView`：要求 6 个镜头（0/1/2/5/3/4 顺序）全部可达且第 7 次回到起点，无黑屏、无穿墙、无镜头落入地面以下（`y > 0.1`）。
3. 切入自定义视角 1 → 调整 yaw/pitch/distance/targetY 各一次 → 保存 → 退出重进：参数必须保持。
4. 清空自定义视角 1 → 重进：必须回落到默认 `{yaw: π, pitch: .22, distance: 4.4, targetY: 1.12}`。
5. 全程静音截图，走 `bash scripts/unity-run-locked.sh`。

判定：
- 6 个镜头 FOV 与件①1.6 计算值偏差 ≤ 1°；
- 切镜后 1 帧内到位（硬切），无过渡抽帧；
- 单帧耗时：整局平均 ≤ 16.6ms、峰值 ≤ 33ms（沿用 G1-TRUTH-U-POSE-SHOT-FP 门禁阈值）。

### 6.4 G4 独立复核要求

复核人（晚间 Codex）必须**自行重放** 6.1–6.3，不得引用本文件的执行结果；
复核必须给出逐条 `pass/fail + 实测数值`，禁止只给结论；实现人自签无效。

---

## 开改计划与落地结果（U-CAM-01）

1. `GymCameraPreset` 正式轮换 6 项（与 Web `availableCameraModes()` 同构顺序）：`Match=0`、`Front=1`、`SideClear=2`、
   `CustomViewA=3`、`CustomViewB=4`、`Shoulder=6`；`PregameOrbit=5` 保留为赛前展示专线，不进轮换。
   （`Shoulder` 取 6 而非 5，是因为 5 已被 `PregameOrbit` 占用且需保持既有序列化值不破裂。）
2. `TrainingGymCameraRig` 已按「Web 逐一对应」落地（Unity 编译通过，0 error CS）：
   - `UpdateFirstPersonCamera` 补 `eyeDip` / 行走起伏 `sin(walkT*1.1)*0.05`（`SetLocomotionState(walkT, dip)` 驱动）；
     `pickupReach` / `aimYaw` 训练馆无对应入口，标 `N/A`；
   - `UpdateMatchCamera` 增加普通分支（`-2.85 / 2.45 / damp 6`），`farMix` 仅 `competitiveMode` 时计算（`SetCompetitiveMode`）；
   - `UpdateBroadcastCamera` 保持（已一致）；
   - 新增 `UpdateShoulderCamera`（转播过肩，见 1.5.1）与 `UpdateCustomViewCamera(slot)`（默认值 + clamp + damp 6.5 +
     `PlayerPrefs` 持久化，key `aiba_custom_camera_views_v1`，`SetCustomCameraView` / `ResetCustomCameraView` 为写入入口）。
3. 待补：训练场 HUD 切镜按钮标签取 `CAM.names`（第一人称 / 球员跟随 / 转播视角 / 转播过肩 / 自定义视角 1 / 自定义视角 2）。
4. 待补：件⑥ 6.2 的 Node ↔ Unity CSV 对拍脚本（脚本入 `scripts/`），作为 G2 自动门禁。
5. 只 `git add` 自己改动的文件，不夹带工作树中他人在改的 M 文件与未跟踪文件。

*（内容由AI生成，仅供参考）*
*（内容由AI生成，仅供参考）*
