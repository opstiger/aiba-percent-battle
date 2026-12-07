# G1 六件真源包：`U-HOOP-01` & `U-LIGHTSHOW-01`（2026-12-07）

- **规则依据**：[迁移阶段金标准 v1.0](MIGRATION-GOLDEN-STANDARD.zh-CN.md) §5
- **对应卡片**：[DEVICE-9-CARDS](DEVICE-9-CARDS.zh-CN.md)（2026-12-07 16:36 新增）
- **实测包号基准**：`1.0.27 (37)`（虎哥真机指出双层篮板 / 灯光秀缺失；总控入库 `5ea199d5`）
- **冻结 Web 真源**：`71d3509`（路径 `ios-version/src/`，官方入口 `index.html`；历史基线 v2.49.16）
- **实现人 / 独立复核人**：Grok / Marvis（**本文件仅盘点真源，未修改这两张卡的任何游戏/表现代码**）
- **优先级**：`U-HOOP-01` = **P0**；`U-LIGHTSHOW-01` = **P1**
- **聚焦 7 大主打球场**（公告栏 0.5）：NBA `indoor`、复古 `theater90s`、月球 `lunarCrater`、天山 `flowerCourt`、城堡 `walkingCastle`、雨林 `rainforest`、圣诞 `christmasEve`；其余 8 馆本阶段暂缓精雕，但仍列入挂载表以便核对漏隐藏
- **开工闸门声明**：自签无效；Editor ForceShow / 手喂进度截图无效；**没交 G1、集成 owner 未签收前不改码**；金标准 §9.4：一条整局 P0 链路过 G4 前，不把本卡实现合入主线体验。旧包 E/B3、`U-FX-01` / `U-VENUE-LUNAR` 改码继续搁下

---

## 一、`U-HOOP-01` 消除双层篮板与各场馆篮球架 1:1 对齐（P0）

### 1. Web 行为（文件:行 + 函数名 + 关键常量 + 状态机）

**默认室内玻璃篮板 + 支架（NBA / 复古共用板面，支架分 modern / vintage）**

- `src/rendering/hoop.js:275-297` `buildHoop()`：
  - `ARM_LEN=1.68`，`BOARD_Z=-8.62`（注释写明不可改），`BASE_Z=BOARD_Z-ARM_LEN`
  - 经典兜底：低立柱 `pole` + 斜伸大臂 `arm`（`rotation.x=-0.56`）+ 护垫 `pad` + 底座 `baseBox`
- 同文件 `:300-360`：钢化玻璃篮板 `BoxGeometry(1.9,1.1,0.06)`，`board.position.set(0,3.5,-8.62)`；银铝窄边框；`AIBAModelDetail.hoopHardware(grp,BOARD_Z,BASE_Z,1,rimM,boardParts)` 挂液压/复古支架 fallback
- `src/data/game-config.js:9-15`：`COURT.nearHoopZ=-8`，`HOOP=V3(0,3.05,COURT.nearHoopZ)`（圈心）；篮板面在 `BOARD_Z=-8.62`
- `src/rendering/model-detail.js:359-387`：
  - `showArenaBackstops(style)` 异步加载 `assets/arena-backstops/${style}.glb`（仓库内确有 `modern.glb` / `vintage.glb`）
  - `modern` → 节点名 `nbaHydraulicBackstop`；`vintage` → `vintageArenaBackstop`
  - `setArenaHoopStyle(venue)`：**仅** `indoor` → modern、`theater90s` → vintage；户外馆此函数空操作
- `src/rendering/environments.js:1229`：`applyScenePreset` 末尾调 `AIBAModelDetail?.setArenaHoopStyle(name)`

**户外唯一板：先藏默认玻璃，再由各馆模块建自己的板+架**

- `src/rendering/hoop.js:133-142` `setPlaceHoops(active,replaceBoard=false)`：对 `courtHoopRigs` 子节点，无 `userData.keepOutdoor` 的一律 `visible=false`（圈/网等 keepOutdoor 保留）；`replaceBoard` 时连 `boardPivot` 子节点也藏
- 调用链（`src/rendering/world-places.js`）：
  - `lunarCrater`：`buildLunarAerospaceHoops` 末尾 `:830` `setPlaceHoops(true,true)`
  - `flowerCourt`：`:2763-2764` `AIBAMeadowCourt.build` + `setPlaceHoops(true,true)`
  - `walkingCastle`：`:2754` + `:2760-2761`
  - `rainforest` / `christmasEve`：`:2769-2770`
  - 恢复室内：`:481` `setPlaceHoops(false)`

**七大主场 Web 唯一板/架真源**

| Web id | 篮板真源 | 支架真源 |
| --- | --- | --- |
| `indoor` | `hoop.js:300-360` 玻璃板 @ z=-8.62 | `model-detail.js:368-377` `assets/arena-backstops/modern.glb` → `nbaHydraulicBackstop`；fallback `hoopHardware` `:389-475` |
| `theater90s` | 同上玻璃板 | 同路径 `vintage.glb` → `vintageArenaBackstop` |
| `lunarCrater` | `world-places.js:788-827` `lunarBasaltBackboard`（**粗糙圆形玄武岩石板**，非八角合金）+ 夹爪 `lunarBasaltClamp` | 同段 `:656-787` 工业 X 桁架 / 液压缸 / 泛光灯锥；组名 `placeHoop:lunarCrater` |
| `flowerCourt` | `meadow-court.js:145-214` `meadowNearTimberBoard`：5 片水平风化木板 + 后侧 batten/Z-brace | `:247-327` `buildHoops`：双弯曲云杉 A 架 + 悬臂顶梁 |
| `walkingCastle` | `walking-castle.js:2174-2236` `castleNearSalvagedBoard` salvaged 木板 + `backboardPaintAndFasteners` | 城堡机架/枢轴（同文件 panel 挂 `pivot`） |
| `rainforest` | `rainforest.js:699-718` `rainforestNearTimberBoard` + `reclaimedBoardPlank` 拱顶竖向回收木板 | 同段焊板 `weldedHoopPlate` / 后拉带；由 `reclaimedHoops`（`:3747`）在 `AIBARainforest.build` 内建 |
| `christmasEve` | `christmas-court.js:698-714` `christmasTimberBackboard`（竖向多板 + 雪帽 `christmasShedSnow`） | `:693-697` `christmasSteelStanchion` 钢管曲线支架 |

**触发 / 寿命**：切场 `applyScenePreset(name)` → 户外 `AIBAWorldPlaces.build` → 馆专属 `build*` + `setPlaceHoops(true,true)`；切回室内 `setPlaceHoops(false)` 恢复玻璃可见并 `setArenaHoopStyle`。每馆运行时只应有**一套**板+架可见。

### 2. CSS / DOM（几何等价；本卡无菜单 CSS）

- 篮板/支架是 WebGL 网格，无 DOM。
- 相关色值（圈漆，非板本体，供对照）：`hoop.js:100-107` `hoopFinishes`（`indoor`/`theater90s`/`flowerCourt`/`rainforest`/`walkingCastle`/`christmasEve`/`lunarCrater`）。
- 室内环境雾与光束属 `U-LIGHTSHOW-01`，不在本卡验收。

### 3. 运行时覆盖清单（谁最后写 & 实证根因）

| # | 写入者 | 写什么 | 关键行 | 与双层/错位的关系 |
| --- | --- | --- | --- | --- |
| A | `TrainingGymSceneGenerator` / 预制体 `ModernBackstop.prefab` | 生成 `NearHoopAssembly`：`ModernBackstopMesh`（`modern_backstop.fbx`）+ `BackboardGlass` + `Frame*` + `Square*` | `TrainingGymSceneGenerator.cs:395-122` 一带；prefab 内同时存在 `ModernBackstopMesh` 与 `BackboardGlass` | **默认装配就带「FBX 支架/底板 + 程序玻璃板」两套可视面**；室内也可能看起来像双层 |
| B | `HoopNetSwishDynamicsController` | 找不到装配时 **再建一整套** `NearHoopAssembly`，含 `BackboardGlass`/`Frame*`/`Square*` | **`:868` 仍准确**：`CreateBox("BackboardGlass", …)`；入口 `:826` `new GameObject("NearHoopAssembly")`；绑定已有装配 `:186`、`:725` | 与 A 叠床架屋风险；卡文 `:868` **未漂移** |
| C | `VenuePresetManager.SetModernBackstopVisible` / `ApplyVenueBackboardStyle` | 按馆隐藏/重建板架 | **`:288` 仍准确**：`customBackstop` 仅 `LunarCrater\|\|FlowerCourt\|\|WalkingCastle\|\|Rainforest`；`:274-280` 隐藏名列表；`:337-412` `rusticWood` **含 `ChristmasEve`** 并建 `RusticBoardPlank_*` / `BackboardSnowCap` | **圣诞建了木板却未进 `customBackstop` → 现代板不关 = 实锤双层**；隐藏列表**不含** `SquareTop/Bottom/Left/Right`，四馆「已隐藏」仍可能残留投篮方框 |
| D | 各馆 `Build*Venue` + `ApplyVenueBackboardStyle` 自定义几何 | 月球八角、雨林竖板、花田/城堡/圣诞横板与支架 | `:304` `LunarOctagonBackboard`；`:337-412` rustic 分支 | 月球 Web 是 **圆玄武岩**（`lunarBasaltBackboard`），Unity 做成 **八角合金**（形状即偏差）；自定义板中心 `boardCenter=(0,3.42,-8.36)` vs Web `BOARD_Z=-8.62`（**Δz≈+0.26 m**） |

**卡文勘误**

- 卡写 `VenuePresetManager.cs:288` 漏藏 ChristmasEve：**属实**，现行行号未漂。
- 卡写 `HoopNetSwishDynamicsController.cs:868` 也建板：**属实**，现行行号未漂。
- 卡写 Web「每个场馆只建唯一一套 backboard + stanchion」：机制上靠 `setPlaceHoops` 藏默认板，不是删 mesh；验收仍要求「唯一可见套」。

### 4. 资源来源判定

| 资源 | Web 路径 | Unity 现状 | 判定 |
| --- | --- | --- | --- |
| NBA 液压支架 | `assets/arena-backstops/modern.glb`（`SOURCES.md` 齐） | `Content/Models/modern_backstop.fbx` + `Prefabs/ModernBackstop.prefab` | **已有转制件**；须核对该 FBX 是否已含板面（与程序 `BackboardGlass` 重叠） |
| 复古剧院支架 | `assets/arena-backstops/vintage.glb` | **工程内无对应 vintage FBX/GLB 消费点**（`setArenaHoopStyle("vintage")` 无 Unity 对等） | **需转制**；theater90s 现仍走 modern 装配 |
| 七大户外板/架 | 程序化（meadow/christmas/rainforest/castle/lunar） | `VenuePresetManager.ApplyVenueBackboardStyle` 程序盒体近似 | **重建**；须同机位对照；月球形状已与 Web 不符 |
| 玻璃板贴图/NBA 标/国旗 | `hoop.js` `pixTex` 程序绘制 | `BackboardGlass` 素玻璃材质 | 重建/补贴图（本卡阈值以「唯一套 + 支架比例」为主） |

### 5. Unity 消费点与执行顺序

1. 场景/`TrainingGymSceneGenerator` 或运行时确保 `NearHoopAssembly`（写入者 A；缺失时 B 在 `HoopNetSwishDynamicsController` 自建，含 `:868` 玻璃板）。
2. `VenuePresetManager` 切场 `ApplyVenue(preset)`（约 `:150-190`）：清 `customVenueRoot` → 建馆 → **最后** `ApplyVenueBackboardStyle(preset)`（`:190`）。
3. `ApplyVenueBackboardStyle`（`:286-412`）：算 `customBackstop` → `SetModernBackstopVisible(!customBackstop)` → 在 `customVenueRoot` 上堆月球/木板/支架。
4. `HoopNetSwishDynamicsController` 继续对 `BackboardGlass`/Rim/Net 做命中弹簧（`:513+`），**不负责按馆显隐**。
5. **缺口**：无「与 Web `setPlaceHoops` 对等」的统一显隐权威；`Square*` 永不进隐藏列表；`ChristmasEve` 不进 `customBackstop`。

### 6. 验收动作与阈值（给 G2 门禁用，本包不实现门禁）

- **动作**：正式入口进训练馆，逐馆切入 7 大主场；每馆**正面**与**侧面 45°**各截 1 张；包号可见。
- **阈值**：
  - 场景内生效篮板 Renderer **仅一套**（0 重叠）；统计名需覆盖 `BackboardGlass`/`ModernBackstopMesh`/`RusticBoard*`/`Lunar*`/`RainforestPlank*`/`Square*`。
  - 支架结构与宽高比与 Web 同机位对齐；板面 z 对 Web `-8.62`（允许登记引擎差异前不得私自改 Web 常量语义）。
  - **无效证据**：Editor 强推 `SetActive`、手删一半板再截图、非正式入口、无包号。

### 附录 · 各馆唯一篮板/支架挂载表（含 15 馆；★=7 大主打）

| VenuePresetKind / Web id | ★ | Web 唯一板 | Web 唯一架 | Unity 现写入者 | 现双层？ | 支架/板对齐缺口 |
| --- | --- | --- | --- | --- | --- | --- |
| Indoor / `indoor` | ★ | `hoop.js` 玻璃 @ -8.62 | `modern.glb` `nbaHydraulicBackstop` | A+B 现代装配；`customBackstop=false` 不藏 | **可能**（FBX 面 + `BackboardGlass` 同在） | 无 vintage/现代切换；板 z≈`hc.z-0.45`（SceneGen/HoopNet）≠ -8.62 |
| Theater90s / `theater90s` | ★ | 同上玻璃 | `vintage.glb` | 同上现代装配；无 vintage 消费 | **可能**（同 Indoor） | **缺 vintage 支架**；仍现代液压外形 |
| LunarCrater / `lunarCrater` | ★ | `lunarBasaltBackboard` 圆石板 `:792` | 航空航天桁架 `:656-787` | C 藏现代 + `LunarOctagonBackboard` `:304` + X 桁架 | **设计上单层**（藏现代）；若 `Square*` 残留则伪双层 | **圆石→八角**形状错；`boardCenter.z=-8.36` vs -8.62 |
| FlowerCourt / `flowerCourt` | ★ | `meadowNearTimberBoard` 5 横板 | A 架云杉 + 悬臂 | C 藏现代 + `RusticBoardPlank_*` + `AFrameLeg*` | 设计上单层；`Square*` 残留风险 | A 架比例/石基须对 Web；z -8.36 |
| WalkingCastle / `walkingCastle` | ★ | `castleNearSalvagedBoard` | 城堡枢轴架 | C 藏现代 + rustic 横板 + 城堡立柱分支 | 设计上单层；`Square*` 风险 | salvaged 细节未 1:1；z -8.36 |
| Rainforest / `rainforest` | ★ | `reclaimedBoardPlank` 拱顶竖板 | 焊板/后拉带 | C 藏现代 + `RainforestPlank_0..6` + `RainforestPost` | 设计上单层；`Square*` 风险 | 竖板高度序列近似；z -8.36 |
| ChristmasEve / `christmasEve` | ★ | `christmasTimberBackboard` + 雪帽 | `christmasSteelStanchion` | **C 不藏现代**（`:288` 漏）+ rustic 横板 + `BackboardSnowCap` `:409-412` | **是（实锤）** | 钢管曲线架未建，只堆木板/雪帽；现代玻璃+木板叠层 |
| MedCliff / `medCliff` | | `buildAngelsGateHoops` + `setPlaceHoops` | Angels Gate 支架 | `customBackstop=false` → 现代板仍开；`BuildMedCliffVenue` | **视是否另建板**；现代板相对 Web 主题架为错源 | 本阶段暂缓精雕 |
| BeachSunset / `beachSunset` 等 | | `themeHoops` / place 主题 | 主题架 | 现代板默认开 | 多数为「现代板错源」而非双层 | 暂缓 |
| TokyoRooftop / `tokyoRooftop` | | place 主题 | 主题架 | 同上 | 同上 | 暂缓 |
| RainyCourt / `rainyCourt` | | place/主题 | 主题架 | 同上 | 同上 | 暂缓 |
| ArcticSnow / `arcticSnow` | | place/主题 | 主题架 | 同上 | 同上 | 暂缓 |
| SpanishQuarter / `spanishQuarter` | | place/主题 | 主题架 | 同上 | 同上 | 暂缓 |
| ViceStreet / （vice/outdoorSunny 系） | | place/主题 | 主题架 | 同上 | 同上 | 暂缓 |
| ShonanCoast / （海岸） | | place/主题 | 主题架 | 同上 | 同上 | 暂缓 |

**表结论（给 G2）**：7 大主打里 **圣诞双层已证实**；月球/花田/城堡/雨林依赖 `:288` 四元隐藏——隐藏名漏 `Square*`；室内/复古存在 **FBX+玻璃** 双面风险且复古缺 `vintage.glb`；板面统一偏 Web **+0.26 m（z）**。

---

## 二、`U-LIGHTSHOW-01` NBA 与复古球场灯光秀 1:1 复现（P1）

### 1. Web 行为（文件:行 + 函数名 + 关键常量 + 状态机）

**体积光束（两馆共用构建器，参数分档）**

- `src/rendering/environments.js:865-925` `buildArenaVolumetricBeams(mode)`：
  - 粗指针设备直接 `return`（`:867`）
  - `isTheater=mode==="theater90s"`；`uStrength`：**theater 0.105 / indoor 0.068**
  - Shader：Fresnel 消边 + 竖向衰减 + 慢速尘絮；加色混合
  - **theater 3 柱**：`from/to/topR/botR`  
    `[0,16.5,-4.5]→[0,0.5,-8.0] (1.4/5.4)`；`±5.8,16.2,1.2]→[±1.8,0.5,-3.6] (1.3/5.2)`
  - **indoor 2 柱**：`[0,17.5,-4.2]→[0,0.6,-8.0] (1.6/6.0)`；`[4.8,17.2,2.2]→[0.6,0.6,-3.2] (1.5/5.8)`
  - 写入 `environmentRoot.userData.arenaBeams`
- 调用：`theater90s` 分支 `:863`；`indoor` 分支 `:1224`

**复古剧院氛围层**

- `:697-862` `buildTheater90sAtmosphere()`：雾场/面纱 uniforms、烟团 `theaterPuffs`、微粒 `theaterMotes`、haze 层；随后 `:863` 建 theater 光束
- `:928+` `updateTheater90s(dt)`：推进 `theaterClock`、`veil.uTime`、`arenaBeams.uTime`、烟团位移（光束呼吸与尘絮同一时钟）

**切场灯光状态机（节选）**

- `:1171+` `name==="theater90s"`：背景 `0x141b27`，雾 `near=2.5/far=26.5`，压暗 ambient/hemi，暖太阳，关锥灯可见性等，再 `buildTheater90sAtmosphere`
- indoor 段（同函数后部）：恢复球馆灯网并 `buildArenaVolumetricBeams("indoor")`（卡所述 `:1224`）

**高光联动（卡点名）**

- `src/hero-moments.js`：投篮机最后一球特写（镜头/演出），**不是**体积光束权威；灯光秀主真源仍是 `environments.js` 光束+剧院氛围。
- `src/rendering/grade.js` 有 arena spotlight wrap 注释（光学包络），属调色而非本卡「扫射灯柱」主实现。

### 2. CSS / DOM

- 无菜单 CSS。视觉等价项：雾 near/far、背景 hex、光束 `uStrength`、theater 琥珀偏色 vs indoor 冷白（shader `mix(vec3(0.76,0.84,0.96), vec3(1.0,0.92,0.76), …)`）。

### 3. 运行时覆盖清单（谁最后写）

| # | 写入者 | 职责 | 关键点 | 风险 |
| --- | --- | --- | --- | --- |
| 1 | `IndoorArenaAtmosphere` | 室内碗体 + `BuildIndoorVolumetricBeams1To1`；`SetTheaterMode` 切换 theater 组 | `VenuePresetManager` `:161-164` `SetArenaVisible`；`:194-198` `SetTheaterMode`；光束组在 theater 时 **SetActive(false)**（约 `:255`） | 静态体积柱与 GRK-06 动态柱并行 |
| 2 | `Theater90sVolumetricRig`（GRK-07） | 仅 Theater90s：琥珀柱 `BuildAmberShafts`、尘絮、丝绒 VIP、地板包浆 | `RuntimeInitializeOnLoad` 自挂；`LateUpdate` 按 `ActiveVenue==Theater90s` Show/Hide | Editor `Grk07*Verify` 可手挂；正式入口须靠 ActiveVenue |
| 3 | `ArenaBillboardAndBeamShowController`（GRK-06） | **宣称** NBA/复古灯光秀：顶棚 Spot 扫射、VIP 霓虹、看台 LED 字浪、地板热区 | `BuildCeilingBeams`：**indoor/theater 皆 3 个 Spot**（`:426-488`）；`RefreshVenueEligibility` 仅 Indoor/Theater90s | Web indoor **只有 2 根**体积柱；此处用 Spot+Quad，与 Web Fresnel 圆柱不是同一实现；扫射/字浪属增量，须对齐 Web 是否真有 |
| 4 | `FlagshipLightingCalibrationApplicator` / `HeroVenueLightingMatcher` | 曝光/键光标定、英雄机位匹配 | 注释写不与 IndoorArena 抢主灯 | 可改观感但不替代光束真源 |
| 5 | `HeroMomentScreenFxController` / `HotHandAndHeroMoments` | 绝杀屏效/热手 | 相邻效果 | **红线 R8**：不得拿屏效顶替灯光秀 |

**多头结论**：Web 权威是 `buildArenaVolumetricBeams` + `buildTheater90sAtmosphere`；Unity 同时存在 Indoor 静态柱、GRK-07 琥珀柱、GRK-06 Spot 扫射三套，**未登记唯一执行顺序**（金标准 §5.3 / §9.2）。真机「看不到 Web 那种秀」与「柱数量/强度/雾场不一致 + 多头互关」同源。

### 4. 资源来源判定

| 资源 | Web | Unity | 判定 |
| --- | --- | --- | --- |
| 体积光 shader | `environments.js` 内联 ShaderMaterial | `Resources/AiBA/Shaders/ArenaVolumetricBeam`、`Theater90sAmberBeam` | 已有近似 shader；参数未与 Web `uStrength`/specs 逐项对齐 |
| 剧院尘絮/面纱 | `buildTheater90sAtmosphere` | `Theater90sAtmosphereParticles` + GRK-07 | 部分移植；须对时钟与密度 |
| LED 字浪 / VIP 霓虹 | Web 主路径**无**同名 GRK-06 字浪（需 G2 对照有无） | GRK-06 自建 | 若 Web 无，属 **R7 增补**，须进 §10 台账或删除 |

### 5. Unity 消费点与执行顺序

1. 切到 `Indoor`/`Theater90s` → `VenuePresetManager` 开 `IndoorArenaAtmosphere`，theater 调 `SetTheaterMode(true)`（关 indoor 体积柱组、开 theater 氛围组）。
2. `Theater90sVolumetricRig.LateUpdate` 在 Theater90s 下 `EnsureBuiltAndShow`（琥珀柱+尘）。
3. `ArenaBillboardAndBeamShowController` 自挂到 `TrainingGymRackRushDriver`，`venueEligible` 时 `BuildCeilingBeams` + 动画；读 `IsGameplayPaused`（PIT-02）。
4. 标定器/FilmicGrade 可能改 bloom/grain（GRK-07 注释需反复 AssertTheaterGrain）。
5. **缺失相对 Web**：indoor **2** 柱 vs Unity GRK-06 **3** Spot；theater 雾 `near=2.5/far=26.5` 与 `uStrength=0.105` 的单一时钟未在任一控制器用同一常量表锁死。

### 6. 验收动作与阈值（描述 G2，不实现）

- **动作**：正式入口分别进 `indoor` 与 `theater90s`；录开局 / 连中 / 高光各 ≥15 s；与冻结 Web 同机位回放对比；包号可见。
- **阈值**：
  - 体积光柱数量：theater **3**、indoor **2**（对 Web `specs`）；强度档 theater > indoor。
  - 扫射/闪烁节奏与主辅色相跳变与 Web 同场景观感一致；暂停时停（`IsGameplayPaused`）。
  - **无效证据**：`Grk06/Grk07*Verify` Editor 强挂后截图；非 Indoor/Theater 馆截图；只截 LED 字浪冒充体积光秀（R8）。

---

## 三、状态与下一步

- **本文件**：G1 §5 六件真源（两卡合一，格式同 `G1-TRUTH-U-FX-01-U-VENUE-LUNAR`）。
- **未改**：任何 `VenuePresetManager` / `HoopNet*` / `IndoorArena*` / `Theater90s*` / `ArenaBillboard*` / 场馆 `Build*` 游戏代码；未跑 Unity 编译；未推送。
- **待集成 owner**：签收 G1 后，才允许写 G2 自动门禁（建议：篮板 Renderer 唯一性断言 + 隐藏名含 `Square*` + ChristmasEve 进 `customBackstop`；灯光柱数量/馆资格断言）。签收前禁止改码。
- **与既有卡关系**：不覆盖 `U-FX-01` / `U-VENUE-LUNAR` 状态；实现仍候整局 P0 过 G4（§9.4）。月球篮板形状偏差可与 `U-VENUE-LUNAR` 机位证据交叉，但本卡 owner 仍是篮板/支架唯一性。

