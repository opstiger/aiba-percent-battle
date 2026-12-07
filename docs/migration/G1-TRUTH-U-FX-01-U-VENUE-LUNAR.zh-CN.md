# G1 六件真源包：`U-FX-01` & `U-VENUE-LUNAR`（2026-12-07）

- **规则依据**：[迁移阶段金标准 v1.0](MIGRATION-GOLDEN-STANDARD.zh-CN.md) §5
- **对应卡片**：[DEVICE-9-CARDS](DEVICE-9-CARDS.zh-CN.md)
- **实测包号基准**：`1.0.26 (36)`（`a61de62e`）
- **分工入库**：`3321b629`
- **冻结 Web 真源**：`71d3509`（路径 `ios-version/src/`）
- **实现人 / 独立复核人**：Grok / Marvis（**本文件仅盘点真源，未修改这两张卡的任何代码**）
- **优先级**：两张均为 **P1**；附录 B 写入者矩阵只要求骨/球卡，**这两张不用附矩阵**
- **开工闸门声明**：自签无效；Editor 强推截图无效；**尚未改这两张卡的代码**；等一条整局 P0 链路过 G4（金标准 §9.4）再开工实现；待集成 owner 签收 G1

---

## 一、`U-FX-01` 甜区完美尾迹（P1）

### 1. Web 行为（文件:行 + 函数名 + 关键常量 + 状态机）
- **真正触发**在 `src/gameplay/shots.js:976`：
  ```js
  b.perfect&&(b.phase==="fly"||(b.phase==="path"&&b.t<b.tf))
  ```
  为真时调 `emitFire(b.mesh.position)`，**不看连中数**。
- 同文件 `:975` 是宇宙彗星尾，`:977` 是雨林萤火虫，**都不是本卡**。
- 冻结网上的可见尾迹是 `src/rendering/comet-trail.js` 替换后的实现：
  - `:86-130` 五角星 SDF shader（`sdStar5`）；
  - `:133-145` `emitStar`；
  - `:177-178` 频率 `tr.starAcc+=(.42+.14*tr.level)`。
- 文件头 `:1-9` 写明接口仍叫 `emitFire` / `updFire`，并打上 `__aibaHotHand`。
- `src/hot-hand.js:74-92` 的 `patchFire` 会在 `emitFire` 上再叠连中额外发射，但 **第 77 行**见到 `__aibaHotHand` 就 `return`——彗星尾加载后这段补丁是**空转**。
- 被替换掉的旧函数在 `src/rendering/effects.js:13-16`：只在球心附近丢 `0xff7b1c`、尺寸 `0.22` 的方块点，`life=0.5`。
- **卡文勘误**：卡里写 `comet-trail.js:177` 是 `emitStar`；实际 `emitStar` 从 `:133` 起，`:177` 是洒星频率，已按行抄正。

### 2. CSS / DOM（几何、色值、字号、显隐条件）
- 这条尾迹是 **WebGL shader**，没有菜单 CSS。
- 热手 HUD 在 `src/hot-hand.js:95-101`（`HOT HAND` / `ON FIRE`），**不是本卡验收项**。

### 3. 运行时覆盖清单（谁最后写 & 实证根因）
- `BallStreakTrailController` 是飞行尾迹的写入者：
  - `IsTrailActive` 为 `streak >= StreakGate(3)`（`:21`、`:67`）；
  - `LateUpdate:177-195` 才 `EmitFire`，并按 `hot-hand.js` 的旧补丁加额外点；
  - `HotLevelForStreak`（`:24-28`）是连中 `3/5/8` 分档，**没有读 `perfect`**；
  - 星星纹理是 `BuildFourPointStarTexture`（`:368`），**不是** Web 的五角星 SDF。
- 接线在 `BallStreakTrailGymHook`（`:40-46` `RuntimeInitializeOnLoad` 自挂到 `TrainingGymRackRushDriver`），streak 来自 `liveDriver.HotHand.CurrentStreak`（`:194`），同样不看完美。注释写明不碰 `ShotStreakVfxController`。
- `ShotStreakVfxController:6-8,29-35` 是篮圈爆点，streak≥3 才出五角喷泉，**不能拿它顶替飞行尾迹**（红线 R8）。

### 4. 资源来源判定
- 程序化粒子和四角星贴图，**不引用 Web GLB**。
- L2 原资产门禁记在月球卡的 provenance 里，本卡无模型复用项。

### 5. Unity 消费点与执行顺序
1. 正式开局有 `TrainingGym` 驱动 → Hook 自挂 → 飞行球 `AttachToBall`；
2. `SetStreak(HotHand.CurrentStreak)`；
3. `LateUpdate` 在 `streak>=3` 时按 `effects.js` 的 ring-buffer 喷火。
4. **没有「首投完美即发光」的分支。**

### 6. 验收动作与阈值
- **验收动作**：重置连中后**首投完美**，录离手到入网。
- **阈值**：
  - 首投完美即出现星星 + 拖尾（**不看连中数**）；
  - 星星为五角星形；
  - 颜色随档位递进；
  - 尾迹逐帧贴合球心（偏差 ≤ 球半径）。

---

## 二、`U-VENUE-LUNAR` 月球场地遮挡与机位（P1）

### 1. Web 行为（文件:行 + 函数名 + 关键常量 + 状态机）
- 灯光真空预设在 `src/rendering/environments.js:1068-1085`：
  - 背景/雾 `0x010103`；
  - `ambient.intensity=.08`；
  - `sun.intensity=2.02`；
  - `sun.position.set(-22,10.0,-4)`。
- 进度源在同文件 `:1249-1267`（lunar 属 `timedVenue`）。
- 日食在 `src/rendering/world-wonders.js`：
  - `eclipse=smoothstep(p,0.42,0.74)`（`:4484`）；
  - 篮圈光 `0.25+eclipse*1.55`（`:4518`）；
  - 阶段 `redEclipse` / `landerDescent` / `baseAwakening` / `apolloDay`（`:4833`）。
- 地球 `earth.position.set(16.5,18.5,-76)`（`:666`）；
- 月尘网格名 `lunarHoopRegolithDust`（`:1328`）；
- 登月舱 `loadLunarGlb("assets/lunar/apollo-lander.glb")`（`:356`）。

### 2. CSS / DOM（视觉等级等价，无传统菜单 CSS）
- `src/rendering/grade.js:563-575` 的 Apollo 70mm / Earthshine LUT；
- `:841`：`u.lunarGrade.value=preset==="lunarCrater"&&!lookLocked?1:0`。
- 阶段写入 `world-wonders.js:4836` 的 `document.documentElement.dataset.environmentPhase`。

### 3. 运行时覆盖清单（谁最后写 & 卡文勘误）
- **卡文勘误**：卡写「15 个 Lunar*」，对不上——仓库里只有 **4 个** `*Lunar*.cs`。
- `VenuePresetManager.BuildLunarCraterVenue`（`:3766-3795`）Build 时关雾、背景 `0x010103`、sun≈1.95 Hard；
- `ApplyScoreProgression` 月球分支（`:266-269`）把 `progressionSun` 从 1.95 收到 0.95；
- `ProgressiveVenuesEvolutionController`（`:147`、`:759`、`:837`，挂载 `:4488-4490`）是 `EclipseAmount` 的最终权威，sun 1.52→0.56；
- `LunarCraterWonderController` LateUpdate **只读染色**；
- `LunarCraterShadowStardustOverlay`（`:668-693`）又把 key 光抬到 ≥2.02。
- **同一太阳强度多个写入者**，附录 B 没登记这场馆链。
- 对 `Lunar*.cs` / Progressive / Grk34 搜遮挡 / Raycast，**零命中**。

### 4. 资源来源判定（须附 provenance 脚本结果）
- 月球 Web 模型 `apollo-lander` / `jade-rabbit` / `lunar-rover` / `space-santa` / `supply-lander` 均判定「**需转制**」。
- 贴图 `assets/lunar/regolith_albedo.jpg`、`regolith_bump.jpg`（`world-wonders.js:416-419`）。
- Unity 侧是 `lunarCrater_APlus.prefab` 加程序化代理，GLB **未直用**。
- 圣诞小狗仍是程序化代理，**不是** `coy-westie.glb`。
- 未复用项须在差异台账登记转制成本与批准人才能开工（金标准 §2 L2 / §10）。

#### `scripts/parity/web-asset-provenance.sh` 结果（12 引用 / 未复用 10）

| Web 引用 | 判定 |
| --- | --- |
| `assets/castle/forged-hoop-fittings.glb` | 需转制 |
| `assets/christmas/coy-westie.glb` | 需转制 |
| `assets/christmas/lodge-and-sleigh.glb` | 需转制 |
| `assets/lunar/apollo-lander.glb` | 需转制 |
| `assets/lunar/jade-rabbit.glb` | 需转制 |
| `assets/lunar/lunar-rover.glb` | 需转制 |
| `assets/lunar/space-santa.glb` | 需转制 |
| `assets/lunar/supply-lander.glb` | 需转制 |
| `assets/models/passer_qingzi.glb` | 复用 |
| `assets/models/spectator_rig.glb` | 需转制 |
| `assets/models/spectator_sit.glb` | 复用 |
| `assets/models/spectator_vat.glb` | 需转制 |

### 5. Unity 消费点与执行顺序
1. 正式开局 → 选 `LunarCrater` → `BuildLunarCraterVenue()`；
2. `AttachToVenue` → `VenueRunProgress.Evaluate` → `SetShotProgress` → `EclipseAmount`；
3. Wonder 只读染色，Shadow 并行改光影；
4. **没有「不许遮挡镜头」的断言节点。**

### 6. 验收动作与阈值
- **验收动作**：6 机位 × 首投各录一段。
- **阈值（可自动化，不许靠肉眼）**：
  - 相机到球员 9 个关键关节和球心做射线，命中场景几何即 fail；
  - 飞行可见帧 ≥95%；
  - 球路不穿 Collider。
- **B3 无效证据声明**：B3 两张月球图 md5 同为 `48161d55b1f16fa1b9803dabb00a5270`，**不能当换机位证据**（Editor 强推截图无效）。

---

## 三、状态与下一步

- G1 六件真源已交（本文件）；**待集成 owner 签收 G1**。
- **实现待一条 P0 整局链路过 G4**（金标准 §9.4）后再开这两张场馆/特效卡的改码。
- 旧大包 E / B3 暂缓，不在本包内重做。
- 13:29 包号 `1.0.26 (36)` 未确认前的历史“已修”宣称一律作废；本包亦不宣称任何一项已修。
