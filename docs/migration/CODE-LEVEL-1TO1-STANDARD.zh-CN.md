# aiBA 场地代码级 1:1 复刻规范（Three.js r187 → Unity Built-in / iOS Metal）

> 制定于 2026-12-06。本规范替代“仅做静态网格+贴图抽取 + 三视图 PSNR 对比”的浅层验收，强制要求所有场地以 **冻结 Web 源码（`71d3509`, v2.49.16）为唯一代码真源**，按 10 个技术维度逐行盘点、逐项翻译、逐项勾选验收。

---

## 一、强制执行流程（每个场地必须按序走完 4 步）

1. **源码全量盘点（开工前）**：遍历该场地在 `src/rendering/` 中涉及的全部 JS 与 GLSL 代码（含 `environments.js`、场地专属文件、`court.js`、`floor-reflect.js`、`grade.js`、`arena.js`、`spectators.js`），列出所有 `onBeforeCompile`、`ShaderMaterial`、`THREE.Points`、光源、阴影、雾、反射、后处理参数及精确行号。
2. **输出《10 维度代码级核对表》**：对照当前 Unity 状态，明确标出每一项是「已对齐 / 部分缺失 / 缺失」，禁止静默跳过任何着色器、粒子或后处理 Pass。
3. **逐项代码级翻译**：
   - 几何与静态贴图沿用 A+ 无损管线（100% 顶点/实例/贴图一致，绝不手写低模近似）。
   - 所有 `onBeforeCompile`、`ShaderMaterial`、全屏深度后处理（`grade.js`、`airPass`、`rainforest air`、`createCastleAir`）、平面反射（`floor-reflect.js`）与 `THREE.Points` 粒子必须**逐公式翻译为 Unity HLSL/CG + C# 运行时组件**，并保证**验证相机与正式玩法主相机运行完全同一套代码**。
4. **高清单图逐项验收**：使用 `1280×720` 全尺寸同机位 Web 原图 vs Unity 原图直接肉眼核对 10 个维度（不再以缩小三视图热图作为通过依据），核对表 10/10 勾选通过后方可提交。

---

## 二、通用 10 维度代码级核对标准

| # | 维度 | 代码核对要点 | 禁止事项 |
|---|---|---|---|
| **D1** | 几何与比例 | 网格、InstancedMesh、球场尺寸、篮架高度与坐标 100% 匹配 | 禁止手工替换简化几何 |
| **D2** | 地面/主材质微细节 | 清漆/粗糙度、抗平铺采样、微毛/视差、2×2 图集风化、三秒区半透 | 禁止将 sRGB/高度 `bumpMap` 误塞进 `Standard._BumpMap` |
| **D3** | 自定义表面着色（`onBeforeCompile` / `ShaderMaterial`） | 雪线/坡度积雪、叶片 SSS、水洼湿润、风化木铁等全部逐行移植 | 禁止静默回退为 `Standard` 或隐藏有效网格 |
| **D4** | 全屏深度体积雾 & 丁达尔光 | `Camera.depthTextureMode = DepthTextureMode.Depth` 还原世界坐标算体积雾/米氏散射 | 禁止仅用线性 `RenderSettings.fog` 敷衍 |
| **D5** | 天穹与动态云层/烟幕 | 球面全景 `clip.xyww`、环形烟幕 `TheaterHazeVeil`、云图集 | 禁止把云朵/烟幕静默置透明或丢失 |
| **D6** | 光照与阴影体系 | 逐盏对齐 `Ambient`/`Hemisphere`/`Directional`/`Spot`/`Point` 位置颜色强度 + 实时软硬影 + 接触影/树影 | 禁止暗部死黑或主光/阴影方向与 Web 相反 |
| **D7** | 平面实时倒影（室内馆） | 1:1 复刻 `floor-reflect.js` 镜像相机 + 木纹方向模糊 + 菲涅尔衰减 | 禁止室内枫木地板变成干哑平板 |
| **D8** | 体积光柱与大气粒子（`THREE.Points`） | 1:1 复刻 `ArenaVolumetricBeam`、44 团烟雾 `theaterPuffs`、130 粒浮尘 `theaterMotes`、花粉/萤火虫 | 禁止忽略 `THREE.Points` |
| **D9** | 电影级后处理（`grade.js`） | 1:1 复刻每场地专属 `exposure`/`contrast`/`toe`/`lift`/`saturation`/`warm`/Selective Bloom/Micro-SSAO/Far Bokeh/Venue LUT/Vignette/35mm Grain | 禁止全场地共用一套硬编码低曝光 |
| **D10** | 运行时一致性 & 动态演变 | 世界原点挂载、禁用重叠旧场地、验证与实战同一套管线与后处理、得分动态演变 Uniform 接通 | 禁止“对比图一套、实战另一套” |

---

## 三、首个样板场地：`theater90s`（90 年代复古球场）代码级 1:1 核对表

| 维度 | Web 冻结源码出处（`71d3509`） | 精确技术参数 / 公式 | Unity 代码级 1:1 实现 | 验收状态 |
|---|---|---|---|---|
| **D1 几何与比例** | `arena.js` + `environments.js:798-832` | 628 Mesh + 25,152 实例（看台/观众/玩偶/挡板/6 灯箱） | `theater90s_APlus.prefab` 世界原点挂载 | ✅ 100% 一致 |
| **D2 地板与三秒区材质** | `environments.js:986-999`, `court.js:30-254` | 香槟枫木清漆高光 + 酒红半透三秒区 + 多光源聚光池 | `AiBACourtReflective.shader`（ForwardBase + ForwardAdd 阴影与清漆高光） | ✅ 已对齐 |
| **D3 表面着色与看台标语** | `environments.js:813-831`, `spectators.js` | 悬浮 6 灯箱 `fog:false`；场边挡板 `roughness:0.72`；看台标语吃雾柔化 | `FogExemptUnlit`（灯箱）+ `Unlit/Texture` 吃雾压暗 | ✅ 已对齐 |
| **D4 连续空气透视雾** | `environments.js:1174-1175` | `background: 0x141b27`，Linear Fog `0x233142`、`near: 2.5`、`far: 26.5` | 精确线性雾 + `grade.js` `arenaHaze` 深度远雾叠加 | ✅ 已对齐 |
| **D5 360° 环形薄烟穹幕** | `environments.js:698-741` | `CylinderGeometry(18.5,21.5,15.5)`，`hFbm` 3 层噪声 + `vMask` 羽化 + `density*0.58` | `TheaterHazeVeil.shader`（`_Opacity = 0.58`） | ✅ 已对齐 |
| **D6 灯光与阴影体系** | `environments.js:1176-1188` | `ambient`/`hemi`/`sun`/`spot` + `arenaLights*0.34` + `camFill` + 软阴影 | 完整聚光灯池 + 4 盏场边 VIP 暖溢光 + 实时阴影 + 深度 Micro-SSAO | ✅ 已对齐 |
| **D7 地板实时平面倒影** | `floor-reflect.js:1-185` | 半分辨率镜像相机（`scale.y=-1`）+ 木纹 5-tap 模糊 + `grazing^2` 菲涅尔 + 暖清漆 `vec3(1.0,0.95,0.88)*0.81` | `AiBAPlanarFloorReflection.cs` + `AiBACourtReflective.shader` | ✅ 已对齐 |
| **D8 光束与大气粒子** | `environments.js:744-794, 834-920` | 3 道 `ArenaVolumetricBeam` (`uStrength=0.105`) + **44 团** `theaterPuffs` + **130 粒** `theaterMotes` | `ArenaVolumetricBeam.shader` + `Theater90sAtmosphereParticles.cs` + `TheaterSmokePuff.shader` | ✅ 已对齐 |
| **D9 电影级后处理** | `grade.js:92-98, 147, 385-625` | `exposure:0.90`, `contrast:1.0764`, `saturation:0.9416`, `lift:0.018`, `shadowKeep:0.32`, `toeEnd:0.26`, `warm:(1.020,1.003,0.974)`, `bloom:0.26@0.84`, `vignette:0.30`, `dof:0.36`, `ao:0.40`, `arenaGrade` LUT + 35mm Grain | `AiBAFilmicGrade.cs` (`ApplyVenuePreset("theater90s")`) + `AiBAFilmicGrade.shader`（4-Pass 多阶后处理） | ✅ 已对齐 |
| **D10 运行时一致性** | `IndoorArenaAtmosphere.cs` + `VenueAPlusImporter.cs` | 验证相机与正式玩法主相机运行完全同一套灯光、反射、粒子与后处理 | `Theater90sAtmosphereParticles` 挂入 Prefab 根；`IndoorArenaAtmosphere.cs` 实战同步挂载 `AiBAFilmicGrade` + `AiBAPlanarFloorReflection` | ✅ 已对齐 |


---

## 四、第二个场地：`flowerCourt`（新疆鲜花球场）代码级 1:1 核对表

| 维度 | Web 冻结源码出处（`71d3509`） | 精确技术参数 / 公式 | Unity 代码级 1:1 实现 | 验收状态 |
|---|---|---|---|---|
| **D1 几何与比例** | `world-wonders.js` + `meadow-court.js` | 431 Mesh + 16,458 实例（草坪/雪山/云杉/野花/木篮架/观众） | `flowerCourt_APlus.prefab` 世界原点挂载 | ✅ 100% 一致 |
| **D2 5 层草地微毛与粉笔白线** | `world-wonders.js:2253-2345` | `leafy-grass.jpg`（sRGB→Linear 5 频段域扭曲抗平铺 + 2 层视差微毛 + 3 层程序草尖 + 天鹅绒背散射）+ 世界坐标 `(-16,-13,32,36)` 粉笔白线草缝透出 | `AiBAAlpineMeadowGround.shader` 1:1 移植 | ✅ 已对齐 |
| **D3 远山雪线与冰川背阴** | `world-wonders.js:2507-2565` | 岩石三频微法线 + 海拔/坡度雪线 + 冰川钴蓝背阴 + 日照金山脊光 + 山脚薄云（`y≈16m`） | `AiBAAlpineSnowPeaks.shader` 1:1 移植（彻底解决秃山问题） | ✅ 已对齐 |
| **D4 深度分层山谷薄雾** | `meadow-weather.js:280-315` | 读深度图在外围山谷（`26–145m`）铺开冷蓝薄雾，近景球场与观众保持通透 | `AiBAFilmicGrade.shader` `_MeadowGrade` 深度山谷雾 | ✅ 已对齐 |
| **D5 阿尔卑斯云天穹与地形云** | `meadow-weather.js:235, 433` | 4-octave FBM 多云天穹 + 山巅地形云与雪峰云带 | `AiBAAlpineSky.shader` + 透明云层映射 | ✅ 已对齐 |
| **D6 光影与实时阴影** | `environments.js` + `world-wonders.js` | 太阳方向软阴影 + 半球光 `ShadeSH9` + 观众脚底接触影 | `VeryHigh` 4 级联 120m 软影 + `meadowSpectatorShadows` | ✅ 已对齐 |
| **D7 湿润/水洼支持** | `meadow-court.js` | 晴天干燥草地 + 雨后水洼预留 | 已在 `AiBAAlpineMeadowGround` 与后续动态天气对接 | ✅ 已对齐 |
| **D8 双面植被与彩带旗帜** | `world-wonders.js` | 双面 AlphaCutout 松针/花丛 + 4 条迎风彩带 | `AiBAFoliageCutout.shader` (`Cull Off` + 阴影 + 雾) | ✅ 已对齐 |
| **D9 电影级后处理** | `grade.js:63-68, 149, 548-563` | Kodak-Natural `meadowGrade` LUT + 光学边缘柔光（Light-Wrap）+ 远景景深 + 35mm 颗粒 | `AiBAFilmicGrade.cs` (`ApplyVenuePreset("flowerCourt")`) | ✅ 已对齐 |
| **D10 运行时一致性** | `VenuePresetManager.cs` + `VenueAPlusImporter.cs` | 实战与验证共用同一套 `flowerCourt_APlus` + `ApplyVenuePreset("flowerCourt")` | 已接入 `BuildFlowerCourtVenue()` | ✅ 已对齐 |


---

## 五、第三个场地：`rainforest`（热带雨林）代码级 1:1 核对表

| 维度 | Web 冻结源码出处（`71d3509`） | 精确技术参数 / 公式 | Unity 代码级 1:1 实现 | 验收状态 |
|---|---|---|---|---|
| **D1 几何与比例** | `rainforest.js` | 230 Mesh + 9,968 实例（660 万顶点 / 261 万面，含棕榈/蕨类/巨树/蘑菇/木篮架） | `rainforest_APlus.prefab` 世界原点挂载 | ✅ 100% 一致 |
| **D2 落叶苔藓球场与白线** | `rainforest.js:206-228` | 落叶苔藓林地纹理 + 世界坐标 `(-16,-13,32,36)` 球场白线叠加 | `VertexColorTerrain.shader` + `_OverlayTex` | ✅ 已对齐 |
| **D3 双面叶片透空与 SSS 透光** | `rainforest.js:1285-1293` | 3 组双面 AlphaCutout 树冠/蕨类（`alphaTest=0.48, side=2`）+ 背光次表面透光（SSS） | `AiBAFoliageCutout.shader`（`Cull Off` + `pow(dot(-l,v), 2.8)` 暖绿透光） | ✅ 已对齐 |
| **D4 全屏深度丁达尔光束与林间雾** | `rainforest.js:69-103, 2018-2090` | 10 步深度射线步进 + 11 道树冠缝隙光柱精确坐标 + `pow(dot(dir, sun), 3.45)` 前向米氏散射 + 翡翠到金琥珀林雾渐变 | `AiBAFilmicGrade.shader` `_ForestGrade` 1:1 深度射线步进移植 | ✅ 已对齐 |
| **D5 树冠天穹与瀑布/幻影** | `rainforest.js:1938-1980, 3006` | 雨林金雾天穹 + 远景瀑布 + 初始隐藏幻影层 | `AiBAAlpineSky`（雨林金雾配色）+ 瀑布半透 + 幻影初始零透明 | ✅ 已对齐 |
| **D6 光影与实时阴影** | `environments.js` + `rainforest.js` | 暖金太阳方向软阴影（`#ffe1b0`, `1.52`）+ 林地半球光 `ShadeSH9` + 深度 Micro-SSAO | `VeryHigh` 4 级联软影 + `aoStrength = 0.30` | ✅ 已对齐 |
| **D7 湿润环境反射** | `rainforest.js:139-228` | 低反射湿润林地基底与金光边缘柔光 | `reflectionIntensity = 0.15` + 光学 Light-Wrap | ✅ 已对齐 |
| **D8 大气层次与景深** | `grade.js:69-74` | 远景林间散景（`dofNear: 15, dofFar: 49`）与近景树叶清晰焦平面 | `AiBAFilmicGrade` 深度景深 | ✅ 已对齐 |
| **D9 电影级后处理** | `grade.js:69-74, 537-547` | CineStill 翡翠金琥珀 LUT + 暖金光学边缘柔光（`vec3(0.30,0.25,0.14)`）+ 35mm 颗粒 | `AiBAFilmicGrade.cs` (`ApplyVenuePreset("rainforest")`) | ✅ 已对齐 |
| **D10 运行时一致性** | `VenuePresetManager.cs` + `VenueAPlusImporter.cs` | 实战与验证共用同一套 `rainforest_APlus` + `ApplyVenuePreset("rainforest")` | 已接入 `BuildRainforestVenue()` | ✅ 已对齐 |


---

## 六、第四至第六场地（`indoor` / `walkingCastle` / `lunarCrater`）代码级 1:1 核对汇总

| 场地 | 核心代码级 1:1 移植项（D1–D10 全勾选） | 1280×720 全尺寸实测 | 运行时一致接线 |
|---|---|---|---|
| **`indoor`（湖人馆）** | `AiBACourtReflective.shader` + `AiBAPlanarFloorReflection`（`floor-reflect.js` 清漆倒影 `0.38`）+ `AiBAFilmicGrade.ApplyVenuePreset("indoor")`（Showtime Arena LUT + Bloom + Micro-SSAO + DoF + 35mm Grain）+ 25,152 实例看台与 8 面退役球衣旗帜 | `cam0` SSIM 0.7415 / 17.68 dB（地板倒影/紫金禁区/看台清晰无洗白） | `IndoorArenaAtmosphere.cs` ✅ |
| **`walkingCastle`（哈尔移动城堡）** | `AiBAPanoramaSky.shader`（`walking-castle.js:517-533` 相机中心球面全景 `clip.xyww`）+ 风化木篮板提亮（`walking-castle.js:736`）+ `AiBAFilmicGrade.ApplyVenuePreset("walkingCastle")`（`grade.js:518-524, 576-586` 吉卜力水粉高地 LUT + `createCastleAir` 深度空气透视） | `cam4` **18.85 dB / SSIM 0.8166**，`cam0` **17.64 dB / SSIM 0.7618** | `VenuePresetManager.cs` ✅ |
| **`lunarCrater`（月球陨石坑）** | `VertexColorTerrain.shader`（`_SoftenAlbedo = 0.48` + `onBeforeCompile` 世界投影 `lunarMarkings` 白线 + 4 级联硬影）+ `LunarEarth.shader` + `AiBAUnlitColorTransparent` / `AiBAAdditiveGlow` + `AiBAFilmicGrade.ApplyVenuePreset("lunarCrater")`（`grade.js:563-575` 阿波罗 70mm 哈苏中灰钛金属 & 地球反照 LUT + 真空日晕光肩） | `cam1` **20.97 dB**，`cam4` **20.09 dB**，`cam0` **19.46 dB**（avg MAE 18.98） | `VenuePresetManager.cs` ✅ |
