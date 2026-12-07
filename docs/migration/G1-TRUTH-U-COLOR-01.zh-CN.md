# G1 六件真源包：`U-COLOR-01`（2026-12-07）

- **规则依据**：[迁移阶段金标准 v1.0](MIGRATION-GOLDEN-STANDARD.zh-CN.md) §5
- **任务卡**：`docs/migration/DEVICE-9-CARDS.zh-CN.md` · U-COLOR-01（P0，2026-12-07 18:15）
- **范围边界**：7 大主场 **曝光 / 主副光强度与色温 / 雾色背景 / `AiBAFilmicGrade`（对标 Web `grade.js` LOOKS+modernLook）**，消除过曝死白与暗部死黑。**不含**篮球/篮筐/网材质尺寸（`U-LOOK-01`）；不含体积光柱数量与节奏（`U-LIGHTSHOW-01`）；不含双层篮板/支架 Z（`U-HOOP-01`）；不含月球遮挡特效（`U-VENUE-LUNAR`）。
- **7 大主打**（公告栏 0.5）：`indoor`、`theater90s`、`lunarCrater`、`flowerCourt`、`walkingCastle`、`rainforest`、`christmasEve`。
- **冻结 Web 锚点**：本 worktree `src/rendering/grade.js`、`src/rendering/core.js`、`src/rendering/environments.js`。Unity HEAD 基线：`12f50c61`（U-LOOK-01 落地后）。
- **两级曝光（防漏乘）**：Web 同时存在 `renderer.toneMappingExposure=0.94`（`core.js:42-46`，AgX）与 grade `P.exposure`（`grade.js` LOOKS）。Unity 无独立 AgX 链时，**FilmicGrade.exposure 须吃 LOOKS.exposure × 0.94**，不得只抄 LOOKS 数字却丢 renderer 级曝光。

---

## 一、`U-COLOR-01` 7 馆曝光 / 光源 / 色温 / FilmicGrade 1:1（P0）

### 1. Web 行为（文件:行 + 函数名 + 关键常量 + 状态机）

#### 1.1 全局色调映射（所有馆共用）

| 项 | 真源 | 原样常量 |
| --- | --- | --- |
| Tone mapping | `src/rendering/core.js:26-33` | 默认 `THREE.AgXToneMapping`；`?tonemap=0` → `NoToneMapping` |
| Renderer exposure | `core.js:42-46` | **`toneMappingExposure = 0.94`**（可被 `?exposure=` 覆盖） |
| 默认雾（切馆前） | `core.js:47-54` | `Fog(0x0c0e1a, 22, 96)`；背景初值 `0x05060c` |

#### 1.2 Grade LOOKS + modernLook（`grade.js`）

`applyLook()` `:152-160`：`LOOKS[scenePreset] || LOOKS.outdoor`，若有 `modernLook[scene]` 则 **`contrast *= edit.contrast`、`saturation *= edit.saturation`**（ao 另入 AO 通道）。`christmasEve` **无独立 LOOKS 键** → 走 **`outdoor`**。

| Venue | LOOKS 源行 | exposure | contrast | saturation | lift | warmR/G/B | bloomThr / Str | vignette | dof / near / far | modernLook 乘子 → **终值 contrast / sat** |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `indoor` | `:40-54` + `:146` | 1.00 | 1.18 | 1.055 | −0.009 | 1.012 / 1.0 / 0.980 | 0.87 / 0.36 | 0.23 | 0.39 / 12 / 39 | ×1.018 / ×1.08 → **1.20124 / 1.1394**；ao=.48 |
| `theater90s` | `:92-98` + `:147` | **0.90** | 1.04 | 0.88 | **+0.018** | 1.020 / 1.003 / 0.974 | 0.84 / 0.26 | **0.30** | 0.36 / 11 / 32 | ×1.035 / ×1.07 → **1.0764 / 0.9416**；ao=.40 |
| `flowerCourt` | `:63-68` + `:149` | 1.00 | 1.075 | 1.035 | −0.004 | 1.005 / 1.0 / 0.99 | 0.88 / 0.29 | 0.12 | 0.39 / 19 / 59 | ×1.024 / ×1.105 → **1.1008 / 1.143675**；ao=.34 |
| `rainforest` | `:69-74` | **1.015** | 1.065 | 1.025 | 0 | 1.018 / 1.002 / 0.98 | 0.84 / 0.33 | 0.13 | 0.42 / 15 / 49 | 无 modernLook |
| `lunarCrater` | `:75-80` | 1.00 | 1.12 | 1.015 | −0.004 | 1.005 / 1.0 / 1.008 | 0.90 / 0.31 | 0.15 | 0.42 / 16 / 52 | 无 modernLook |
| `walkingCastle` | `:81-85` + `:148` | **0.995** | 1.09 | 0.94 | +0.004 | 1.008 / 1.002 / 0.994 | 0.88 / **0.18** | 0.12 | 0.34 / 24 / 115 | ×1.02 / ×1.06 → **1.1118 / 0.9964**；ao=.42 |
| `christmasEve` | **fallback `outdoor` `:56-61`** | 1.00 | 1.06 | 1.03 | −0.002 | 1 / 1 / 1 | 0.84 / 0.26 | 0.16 | 0.39 / 19 / 59 | 无 modernLook |

公共 toe：`P.shadowKeep=0.32`、`P.toeEnd=0.26`（`:125-126`）。shader 应用：`col*=exposure` → `(col-0.5)*contrast+0.5+lift` 与 shadowKeep toe（`:509-516`）。

**Unity 合成曝光目标（LOOKS × 0.94）**：indoor **0.940**；theater **0.846**；flower **0.940**；rain **0.9541**；lunar **0.940**；castle **0.9353**；xmas **0.940**。

#### 1.3 七馆场景光 / 雾 / 背景（`environments.js` `applyScenePreset`）

| Venue | 背景 / 雾 near·far / 雾色 | ambient hex·I | hemi sky/ground·I | sun hex·I·pos | spot / camFill | arenaLights |
| --- | --- | --- | --- | --- | --- | --- |
| `indoor` `:1197-1254` | bg `0x05070e`；fog `0x080a14` **4.5/86** | `0x7d8eb4` **.30** | `0x647ab8`/`0x4c351d` **.40** | `0xffe0b2` **.26** @ `(6.5,22,5)` | spot `0xfff0d2` **.52**；camFill **.25**；**rim=0** | `applyArenaLightMix()`：色 `0xfff6e8`，投影灯 **0.28** / 非投影 **0.20**（`core.js:243-248`） |
| `theater90s` `:1171-1195` | bg `0x141b27`；fog `0x233142` **2.5/26.5** | `0x4a5e78` **.15** | `0x3f5472`/`0x6e4a24` **.24** | `0xffe0b0` **.38** @ `(4.5,23,3.5)` | spot `0xffebc2` **.72**；camFill **.22**；rim=0 | `applyArenaLightMix()` 后 **×0.34** |
| `lunarCrater` `:1068-1085` | bg/fog `0x010103`；fog **260/520**（真空远雾） | `0x6b7c9c` **.08** | `0x6890d2`/`0x1e222a` **.14** | `0xfffef8` **2.02** @ `(-22,10,-4)` | spot=0；camFill **.08** | 全 0 |
| `flowerCourt` `:1040-1055` | bg `0x8cbacb`；fog `0xa8c4d0` **10/780** | `0xdce6ea` **.29** | `0xb8ddf5`/`0x5c7838` **.52** | `0xfff0cc` **1.42** @ `(-22,30,14)` | spot=0；camFill **.14** | 全 0 |
| `walkingCastle` `:1026-1038` | bg `0x90bed0`；fog `0xa8b5b6` **13/495** | `0xc1d4eb` **.14** | `0xa3bde3`/`0x687155` **.36** | `0xffdeb7` **1.27** @ `(-58,37,19)` | spot=0；camFill **.057** | 全 0 |
| `rainforest` `:1010-1024` | bg `0x737353`；fog `0x998c64` **4/128** | `0xc4cc9e` **.28** | `0xc6dca0`/`0x283416` **.52** | `0xffc668` **1.78**（位随 `AIBARainforest.light`） | spot=0；camFill **.12** | 全 0 |
| `christmasEve` `:1056-1061` | bg `0x354960`；fog `0x8897b4` **9.5/118** | `0xb0bed9` **.43** | `0xb6d5fa`/`0x64738c` **.86** | `0xb7cbe3` **1.35** @ `(-13,19,7)` | spot=0；camFill **.19** | 全 0 |

切馆后：`document.documentElement.dataset.scenePreset=name`（`:1258`）→ grade `applyLook()` 跟馆。

#### 1.4 色温语义（无独立 Kelvin 字段）

Web 用 **hex 光色**表达色温，不是 `Light.colorTemperature` API：

- 室内阵列 `0xfff6e8` ≈ 注释「4500K 中性偏暖白」（`core.js` 注释块）。
- 室内/剧场 sun/spot 暖琥珀（`0xffe0b2` / `0xffebc2`）；月球太阳近白 `0xfffef8`；圣诞太阳冷蓝 `0xb7cbe3`；雨林金 `0xffc668`。
- Grade `warmR/G/B` 为显示空间乘子（theater 最暖 1.020/…/0.974；lunar 略抬蓝 1.008）。

Unity 实现应对齐 **同一 hex → Color**，可选写入 `colorTemperature` 仅作旁注，**不得**用另一套 Kelvin 表覆盖 hex。

### 2. CSS / DOM（几何等价）

- 验收分辨率 **720×1280 竖屏**（卡文）。
- `dataset.scenePreset` 驱动 grade；无菜单 CSS。
- 直方图 / 过曝像素比（>0.98）为验收度量，非 DOM。

### 3. 运行时覆盖清单（谁最后写 & 实证根因）

| 对象 | Web 最后写入者 | Unity 现行写入者 | 冲突 / 风险 |
| --- | --- | --- | --- |
| Grade exposure/contrast/sat/lift/warm/bloom/vig | `grade.js` `applyLook` ← `dataset.scenePreset` | ① `AiBAFilmicGrade.ApplyVenuePreset`（VenuePresetManager / IndoorArenaAtmosphere 调用）；② **`FlagshipLightingCalibrationApplicator` LateUpdate** 再 `ApplyToGrade` 覆写；③ `Theater90sVolumetricRig` 另写 grain/vignette | **R5 多写入者**；② 表显式「biased for 虎哥 feedback」→ **R8 发明影调**风险；Unity indoor exposure **0.74**（preset）再被 GRK-05 改 **0.78**，均 ≠ Web 1.00×0.94 |
| Renderer / 全局曝光 | `core.js` `toneMappingExposure=0.94` | 无对等；只靠 FilmicGrade.exposure | 漏乘 0.94 → 整幅偏亮或需用错误 exposure 补偿 |
| Key / Fill / Ambient | `environments.js` 分馆写 sun/ambient/hemi + indoor `applyArenaLightMix` | `VenuePresetManager` Build*（如月球 sun **1.95** vs Web **2.02**）；随后 **GRK-05** 再写 Key/Fill/AmbientScale | 双写；室内还有 `IndoorArenaAtmosphere` 灯网 |
| Fog / background | 同分馆分支 | VenuePresetManager / IndoorArenaAtmosphere（theater 雾曾对齐 LIGHTSHOW 2.5/26.5） | 室内雾 Unity `5.5/38` vs Web `4.5/86` 仍偏 |

**唯一写入者约定（本卡落地后）**

1. **FilmicGrade 字段** → **仅** `AiBAFilmicGrade.ApplyVenuePreset(venueId)`，数值 = Web LOOKS(+modernLook) 且 **exposure = LOOKS.exposure × 0.94**。
2. **场景 Key/Fill/Ambient/Fog/Background（七馆）** → **仅** `VenuePresetManager` 各馆 Apply/Build（及室内 `IndoorArenaAtmosphere` 对球馆灯网的既有分工）；数值抄 `environments.js`。
3. **`FlagshipLightingCalibrationApplicator` / Profile** → 降级为 **同数字再断言**（与 ApplyVenuePreset / VPM 表一致），禁止再引入「美化偏置」；或在七馆路径上 **不再改 grade 字段**（只允许缺灯时补 Web 强度）。
4. **`Theater90sVolumetricRig`** → 不得覆盖 exposure/contrast/lift/bloom；grain/vignette 若保留须等于 Web theater 终值。
5. 体积光柱节奏仍归 **U-LIGHTSHOW-01**（`IndoorArenaAtmosphere`），本卡不改柱数。

### 4. 资源来源判定

| 资源 | Web 引用 | 判定 | 说明 |
| --- | --- | --- | --- |
| Filmic / bloom / AO / DoF shader | `grade.js` ShaderMaterial | **已有** `Resources/AiBA/Shaders/AiBAFilmicGrade` | 调参数，不换 shader 文件 |
| 场馆灯 hex / 强度表 | `environments.js` / `core.js` | **重建常量**进 `ApplyVenuePreset` + VPM | 无外部 LUT 文件；`arenaGradeLut` 等是 shader 开关 |
| AgX tone map | three.js AgX | **无独立 URP AgX** | 用 exposure×0.94 合成进 FilmicGrade |
| 贴图/GLB | 无（本卡） | — | 不转制模型 |

### 5. Unity 消费点与执行顺序

1. 正式入口 `TrainingGym.unity` → `VenuePresetManager.ApplyVenue(kind)`。
2. 分馆 `Build*Venue` / `ApplyIndoorAtmosphere` / `ApplyTheater90sAtmosphere` 写 fog/ambient/key/fill，并 `grade.ApplyVenuePreset(id)`（圣诞/雨林/城堡/花田/月球等已有调用；室内/剧场经 `IndoorArenaAtmosphere` `:330`/`:366`）。
3. **同帧或随后数帧**：`FlagshipLightingCalibrationApplicator.LateUpdate` 再 patch grade+lights（**今日冲突点**）。
4. `Theater90sVolumetricRig`（剧场）可能再 nudge grain/vignette。
5. `AiBAFilmicGrade.OnRenderImage` 每帧消费字段（非写入源）。

### 6. 验收动作与门槛（给 G2 / Marvis；实现人不得自签 G4）

**输入序列（可复跑）**

1. 竖屏 720×1280；正式入口进训练馆。
2. 逐馆切入 7 大主打；每馆固定机位拍 **静止中场/出手区** 一张（重点 indoor、theater90s、lunarCrater、walkingCastle、flowerCourt）。
3. 与冻结 Web 同机位并排；可选附亮度直方图与 >0.98 过曝像素比。

**判定**

| 项 | 门槛 |
| --- | --- |
| FilmicGrade 七馆字段 | 与上表终值（含 ×0.94 exposure）容差：exposure ±0.02；contrast/sat ±0.03；lift ±0.005；bloomThr ±0.02 |
| 唯一写入 | 切馆后 LateUpdate 若干帧，grade.exposure **不被**改成与 ApplyVenuePreset 不同的「美化」值 |
| 视觉 | 无大面积死白地板/雪地；暗部看台/地板有层次不死黑；肤色球衣不过曝 |
| 证据 | `artifacts/u-color-01/` 720×1280 原图；Editor 门禁 ≠ 真机 1:1 ≠ G4 |

---

## 附录 A · Unity 现行漂移速查（开工对照）

| Venue | Web 目标 exposure(×0.94) | `AiBAFilmicGrade.ApplyVenuePreset` 现行 | GRK-05 Profile 现行 | 主光 Web sun.I | VPM 现行 key≈ |
| --- | --- | --- | --- | --- | --- |
| indoor | 0.940 | 0.74 | 0.78 | 0.26（+阵列） | 室内灯网主导 |
| theater90s | 0.846 | 0.90 | 0.94 | 0.38 | + TheaterWarmStageSpot 4.8 |
| lunarCrater | 0.940 | 0.70 | 0.84 | **2.02** | 1.95 |
| flowerCourt | 0.940 | 0.98 | 0.94 | 1.42 | 1.05→Profile 1.28 |
| walkingCastle | 0.935 | 0.76 | 0.84 | 1.27 | 1.27 |
| rainforest | 0.954 | 0.96 | 1.06 | 1.78 | 1.62 |
| christmasEve | 0.940（outdoor） | 0.84 | 0.72 | 1.35 | 1.25 |

---

## 附录 B · 范围外（勿偷做）

- U-LOOK-01 球/圈/网；U-LIGHTSHOW-01 体积柱；U-HOOP-01 板架；U-FX-01 / U-VENUE-LUNAR；Pack E/B3。
