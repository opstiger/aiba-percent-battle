# G1 六件真源包：`U-LOOK-01`（2026-12-07）

- **规则依据**：[迁移阶段金标准 v1.0](MIGRATION-GOLDEN-STANDARD.zh-CN.md) §5
- **任务卡**：`docs/migration/DEVICE-9-CARDS.zh-CN.md` · U-LOOK-01（P0，2026-12-07 18:15）
- **范围边界**：篮球材质凹凸/粗糙度、篮筐橙漆与管径比例、绳网与户外铁链网材质尺寸。**不含**曝光/色温/`AiBAFilmicGrade`（属 `U-COLOR-01`）；不含双层篮板/支架 Z（已由 `U-HOOP-01` 落地）；不含光柱（已由 `U-LIGHTSHOW-01` 落地）。
- **冻结 Web 锚点**：本 worktree `src/`（`materials.js` tip `78f6c99a`；`hoop.js` / `hoop-dynamics.js` tip `185cd8b7`）。Unity HEAD 基线：`a23fa91c`（U-LIGHTSHOW-01 落地后）。
- **卡文数字对照（防误读）**：卡文写「内径 0.48m、管粗 0.022m」。冻结 Web **视觉**真源是 `hoop-dynamics.js:22` `RIM={R:.30,tube:.0135}`；配合 `tripo-avatar.js:76` `BALL_VIS=.78` 换算到 Unity 视觉米制：中心线直径 `2×0.30×0.78=0.468≈0.48`，管径 `2×0.0135×0.78=0.02106≈0.022`。实现以 Web 原常量 + `×0.78` 为准，不另发明比例。物理碰撞管径 `ball-physics.js:26` `tube:.035` **不属于本卡视觉改写**（可保留物理常量，但不得再驱动视觉圆环）。

---

## 一、`U-LOOK-01` 篮球 / 篮筐 / 篮网与铁链网材质及尺寸 1:1（P0）

### 1. Web 行为（文件:行 + 函数名 + 关键常量 + 状态机）

#### 1.1 篮球（皮革颗粒 + 沟槽凹凸 + Physical 参数）

| 项 | 真源 | 原样常量 |
| --- | --- | --- |
| 建模半径（游戏/物理） | `src/data/game-config.js:16` `BALL_RADIUS=.16`；`materials.js:458` `SphereGeometry(0.16,64,48)` | `0.16` |
| 画面视觉缩放 | `src/lab/tripo-avatar.js:76` `BALL_R=.16,BALL_VIS=.78` | 视觉直径 `0.16×0.78×2=0.2496` m |
| 沟槽凹陷几何 | `materials.js:458-471` `ballGeo` IIFE：`halfCore=0.0145`，`halfBevel=0.028`，凹陷深度因子 `0.016`（smoothstep） | 与 `channelDistance3D` `:90` |
| Relief / bump | `materials.js:428-445` `ballReliefTex()`；`_ballPhysOpts` `:447-452` | `bumpMap=texBallRelief`，`bumpScale:0.0042` |
| Physical 材质 | `_ballPhysOpts` / `matBall` `:447-454` | `roughness:0.68`，`metalness:0.0`，`clearcoat:0.07`，`clearcoatRoughness:0.48`，`sheen:0.14`，`sheenRoughness:0.74`，`sheenColor=#ffd2ad`，`envMapIntensity:0.22` |
| 场馆贴图切换 | `syncBallVenue` `:486-508` | 月球/花田换 map；花田/城堡 `envMapIntensity=0.048`，其余 `0.22` |
| 默认球皮色 | `realBallTex("#c95a2e","#77351c",false)` `:441` | — |

#### 1.2 篮筐（橙漆 + 纤细管径）

| 项 | 真源 | 原样常量 |
| --- | --- | --- |
| **视觉**中心线半径 / 管半径 | `src/rendering/hoop-dynamics.js:22` `RIM={R:.30,tube:.0135}` | 注释写明「纤细主圈管径（1.35cm）」 |
| 圆环网格 | `buildRimMeshes` `:122-126` `TorusGeometry(RIM.R,RIM.tube,12,44)` | 另有 tieRail `RIM.R-.003,.0042` |
| 默认橙漆（建圈时） | `hoop.js:354-357` | `color:0xe04819`，`roughness:0.28`，`metalness:0.32`，`clearcoat:0.72`，`clearcoatRoughness:0.16`，`envMapIntensity:0.72` |
| 分馆烤漆覆写 | `hoop.js:99-110` `hoopFinishes` + `setHoopRimTheme` `:111-133` | indoor `[0xb33e22,.50,.12,.22]`；theater90s `[0xa83c26,.61,.10,.13]`；lunar `[0x818c9d,.56,.56,.10]`；花田/城堡/雨林/圣诞为深锈铁色 |
| **物理**管径（勿混入视觉） | `ball-physics.js:26` `rim:{R:.30,tube:.035}` | 碰撞用；LOOK 不得用它重建视觉 torus |

#### 1.3 绳网（室内 / 复古等）

| 项 | 真源 | 原样常量 |
| --- | --- | --- |
| Verlet 网配置 | `hoop-dynamics.js:280` `NET={cols:12,rows:6,topR:.285,botR:.17,depth:.46,rope:.0065}` | 对外 `netConfig:NET` `:673` |
| 备用 diamond 网 | `model-detail.js:231-245` `net()` | `count=12,rows=5`，梁截面 `.006`，名 `diamondRopeNet`，色 `0xecece6` |
| 脉冲高度 | `hoop.js:144` `NET_HEIGHT=.45` | `prepareNet` / `deformNet` |
| 挂点 | 动力学开：`buildNear` → clothNet；否则 `CylinderGeometry(0.28,0.16,0.45,…)` 或 `AIBAModelDetail.net()` 于 `HOOP.y-0.26` | — |
| 月球网色 | `setHoopRimTheme` `:133` | lunar `0xcad2dc`，否则 `0xecece6` |

#### 1.4 铁链网（户外四馆 + 城堡专属）

| 项 | 真源 | 原样常量 |
| --- | --- | --- |
| 切链条件 | `hoop.js:113` `usesChain` | `walkingCastle` / `flowerCourt` / `rainforest` / `christmasEve` → 藏绳网 `material.visible=false` |
| 花田/雨林/圣诞 Instanced 链 | `hoop.js:6-67` `buildVenueChainBasket`；`syncVenueChainNets` `:69-95` | `TorusGeometry(1,.25,5,10)` 链环实例；粗细 scale `.0155/.0165`；花田 roughness `.46` metalness `.80`；圣诞 `.48/.79`；雨林 `.62/.72` |
| 城堡锈链 | `walking-castle.js:2094-2112` `chainBasket` → `links.name="rustedBasketChain"`；`:2274` 近远各一 | 与 `usesChain` 同时藏绳网；**不**走 `syncVenueChainNets`（该函数 `want` 不含 castle） |
| 动力学链标记 | `hoop-dynamics.js:63` `chains` Set 同上四馆 | 冲量/网拖拽系数不同 |

**卡文勘误**：验收写 `lunarCrater`/`walkingCastle` 为铁链网。冻结 Web 中 **月球不在 `usesChain`**，仍用绳网（仅改色/烤漆钛）；铁链馆以城堡/花田/雨林/圣诞为准。G2/验收以 Web 为准。

### 2. CSS / DOM（几何等价；本卡无菜单 CSS）

本卡无 HUD/菜单 CSS。几何等价项：

- 竖屏验收分辨率 **720×1280**（卡文；与机位卡一致）。
- 球视觉直径 **0.2496 m**（`BALL_R×BALL_VIS×2`）。
- 篮圈视觉中心线直径 ≈ **0.468 m**、管径 ≈ **0.021 m**（见文首换算）。
- 绳网顶半径 `.285`、底 `.17`、深 `.46`、绳径 `.0065`；链环实例局部粗细 `.0155×.0165`。

### 3. 运行时覆盖清单（谁最后写 & 实证根因）

| 对象 | Web 最后写入者 | Unity 现行写入者 | 冲突 / 风险 |
| --- | --- | --- | --- |
| 球皮材质 | `materials.js` `matBall` + `syncBallVenue` | `BasketballFactory.BuildMaterial/Apply`；`BallWetHeatLookController` 用 MPB 叠湿/热 | 湿球 MPB 可盖 smoothness/emission；LOOK 改底材后须保证湿球只叠加、不永久改 sharedMaterial |
| 球沟槽网格 | `ballGeo` 一次性 | `BasketballFactory.BuildMesh`（已对齐 halfCore/Bevel/0.016） | 尺度靠 `VisualDiameter=0.2496`；勿再被场景默认 Sphere 覆盖 → `UpgradeSceneBalls` 须在入口调用 |
| 篮圈几何 | `hoop-dynamics.buildRimMeshes`（tube **0.0135**） | `TrainingGymConfig.RimTubeRadius=0.035` + `RimTorusMesh.asset` / `TrainingGymSceneGenerator` / `HoopNetSwishDynamicsController.BuildProxyHoop`（代理甚至用扁 Cylinder） | **多写入者**；视觉误用物理 tube=0.035 → 圈管过粗（真机观感主因之一） |
| 篮圈橙漆 | 建圈 `0xe04819` → `setHoopRimTheme` 分馆覆写 | 场景 `RimOrange` `Color(0.90,0.30,0.07)`；代理 hoop 同色；**无** `hoopFinishes` 表 | 缺分馆烤漆；金属/clearcoat 未对齐 |
| 绳网 | `AIBAHoopDynamics` Verlet clothNet 或 `model-detail.net` | `HoopNet` 下 12 根竖直 Cylinder 线稿（`NetStrand_*`） | **非菱形 12×6**；线径 `0.012` 约为 Web rope×2；无 Verlet |
| 铁链网 | `syncVenueChainNets` / `walking-castle.chainBasket` | 城堡：`rustedBasketChain` 发现 + `WalkingCastleAtmosphereController` 摆动；花田/雨林/圣诞：**无** Web 级 Instanced 链 | 三馆链网缺失或仍显示绳网 |

**唯一写入者约定（本卡落地后）**

1. 球视觉材质/沟槽网格 → **仅** `BasketballFactory`（湿球只准 MPB）。
2. 篮圈**视觉**几何与烤漆 → **仅** `TrainingGymConfig` 视觉常量 + 单一 rim apply API（场景生成 / `HoopNetSwishDynamicsController` 代理共用）；物理 `tube=.035` 另名保留，不得喂给 Mesh。
3. 绳网视觉 → 单一 net builder（对齐 `NET` 12×6 / rope `.0065`）；链网馆必须隐藏绳网。
4. 铁链网 → 城堡走 `rustedBasketChain`；花田/雨林/圣诞走 venue chain builder（对齐 `buildVenueChainBasket` 参数）。

### 4. 资源来源判定

| 资源 | Web 引用 | 判定 | 说明 |
| --- | --- | --- | --- |
| 球 albedo / relief | 程序生成 `pixTex`（`realBallTex` / `ballReliefTex`） | **已有等价**（`BasketballFactory` 程序贴图） | 需校准 bump/roughness/clearcoat/sheen，非换贴图文件 |
| 篮圈 torus | 程序 `TorusGeometry` | **需重建**视觉 mesh：tube `0.0135`（或视觉米 `0.0135×0.78` 若统一缩放过；本工程坐标与 Web 米制同场，**rim 常量保持 0.30/0.0135 不乘 0.78**——0.78 仅用于球画面缩放） | 现有 `RimTorusMesh.asset` 按 0.035 烘焙 → 需重烘焙或运行时重建 |
| 绳网 | 程序 Verlet / diamondRopeNet | **需重建**几何密度 | 现 12 竖线为占位 |
| 链网 | 程序 InstancedMesh / castle `rustedBasketChain` | 城堡：**部分已有**；花田/雨林/圣诞：**需重建** | 无外部 glb |
| 音频链/网 | （非本卡） | 已有 `VenueAudioProfile.UsesChainNetSfx` | LOOK 不改音频 |

> 坐标说明：球场/篮筐在 Unity 已按 Web 米制（`HoopCenter.y=3.05`，`R=0.30`）。`BALL_VIS=0.78` 只缩小**球的画面直径**，卡文 0.48/0.022 是把 rim 也按 ×0.78 口述的近似；**实现 rim 时保持 Web `R=0.30` / `tube=0.0135` 米制**，与现网物理/场地一致，避免篮筐相对球场缩小。

### 5. Unity 消费点与执行顺序

1. **入口场景** `TrainingGym.unity`：`NearHoopAssembly` / `RimTorus` / `HoopNet`（由 `TrainingGymSceneGenerator` 或历史烘焙写入）。
2. **球**：`BasketballFactory.Apply` / `UpgradeSceneBalls`（多处 Capture/Boot/Driver 调用）→ LateUpdate 前应完成；`BallWetHeatLookController` 之后用 MPB。
3. **篮圈/网动态**：`HoopNetSwishDynamicsController` 绑定已有 `RimTorus`/`HoopNet`，或 `ForceBindForVerify` → `BuildProxyHoop`（测试代理，不得当正式视觉唯一源却参数分叉）。
4. **场馆切换**：`VenuePresetManager` 切馆；须调用 rim theme + chain/net 显隐（今日缺失）。
5. **城堡氛围**：`WalkingCastleAtmosphereController` 发现 `rustedBasketChain` 做风摆（不改材质尺寸）。

### 6. 验收动作与门槛（给 G2 / Marvis；实现人不得自签 G4）

**输入序列（可复跑）**

1. 竖屏 720×1280；馆 `indoor`：手持球特写 + 篮筐/网 正侧面 45°。
2. 同机位切 `theater90s`（绳网）。
3. 切 `walkingCastle`（锈链；绳网须隐）。
4. 切 `flowerCourt` 或 `rainforest`（镀锌/苔铁链；绳网须隐）。
5. （补充）`lunarCrater`：钛色圈 + **绳网**（非链）特写——用于核对卡文勘误。

**判定**

| 项 | 门槛 |
| --- | --- |
| 球直径 | 渲染球世界直径 `0.2496±0.002` m |
| 球材质 | roughness/Smoothness 对应 roughness≈0.68（允许 Standard 用 `Smoothness≈0.32`）；Bump 可见颗粒+沟槽；不得死白高光（COLOR 卡另论曝光） |
| 篮圈 | 视觉 `RimCenterlineRadius=0.30`，**视觉** `RimTubeRadius=0.0135`；默认橙 `≈#e04819`；indoor 可覆写至 finishes 表 |
| 绳网 | 12 列 × ≥5 行菱形或 Verlet 等价；线径 ≈0.0065；色 `#ecece6`（月球 `#cad2dc`） |
| 链网 | 四馆绳网隐藏；城堡/花田/雨林/圣诞可见金属链；链环粗细与 Web 实例 scale 同级 |
| 证据 | 720×1280 同机位 Unity vs 冻结 Web 原图；EditMode 门禁绿 ≠ 体验 1:1 ≠ G4 |

**G2 门禁建议（实现时落地）**：常量断言（tube/R/VisualDiameter/NET rope/cols）；`usesChain` 四馆绳网 Renderer 关闭；篮球 sharedMaterial bump/smoothness 范围；禁止 `RimTubeRadius` 视觉路径读 0.035。

---

## 二、状态与下一步

- **本包**：仅交 G1 六件真源；**不改**游戏/表现网格或材质代码。
- **用户指令（t153u）**：对本卡「提交 G1 六件真源后直接修改」——本包入库后的下一提交起允许改码；实现人仍不得自签体验/G4，交 Marvis。
- **明确未开工**：`U-COLOR-01` / `U-FX-01` 改码 / `U-VENUE-LUNAR` 转制；不回滚 `U-HOOP-01` / `U-LIGHTSHOW-01`。
- **脏树**：`IOS-G5-TASKS-AND-COMMITS.zh-CN.md` 等他方未提交改动 → 本包不改总控表。

