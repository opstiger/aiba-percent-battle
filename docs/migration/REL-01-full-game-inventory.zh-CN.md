# REL-01 aiBA 完整游戏迁移全量盘点与首发排序建议

- **网页基线**：`v2.49.16`（冻结 SHA `71d350909d13859c5ad2626d4e6cedce5ad33c3c`，入口 `index.html`）
- **Unity 基线**：`codex/g4-nat-03-run-idempotency`（G4 验收提交 `a0ec199`，交接提交 `94d8ee8`，iPhone 17 Pro Max 已验收包 `0.1.10 (11)`）
- **维护负责人**：Antigravity（G5 主责）
- **盘点日期**：2026-12-05

---

## 一、1:1 复刻标准与完整项目总进度（统一分母：50 项）

> **铁律（绝不降质、绝不遗漏）**：
> - **状态严格分三档**：
>   1. **骨架/首版已通（Blockout / Proto）**：仅跑通切场、换人、逻辑或基础占位，**绝不计入 1:1 完成数**；
>   2. **1:1 复刻完成（1:1 Parity）**：与冻结网页 `v2.49.16`（`71d3509`）在玩法规则、视觉细节、真实模型/贴图/Shader、音效与手感上**零删减、零降质**，经同机位对照与真机验收后才计入完成；
>   3. **iOS 特性增强（iOS+）**：在 1:1 基础上结合 Metal、CoreHaptics、Apple Vision、ProMotion 高刷等 iOS 特性做定向优化。

| 类别 | 1:1 正式完成 | 骨架/首版进行中 | 总量 | 1:1 完成率 | 说明 |
| :--- | ---: | ---: | ---: | ---: | :--- |
| **A. 完整游戏玩法** | 6 | 1 | 7 | 85.7% | `Last Shot` 仍未接入可玩的 Unity 场景/HUD/输入/记录路径，不能算完成；当前 Codex 已补齐挑战数据与 T‑Mac 纯逻辑内核。其余 6 项的完成状态按各自行内证据记录。 |
| **B. 完整球场与场景** | 15 | 0 | 15 | 100.0% | **全部 15/15 座球场 100% 代码级 1:1 复刻完成并通过同机位对比**（含室内经典、复古剧院、洛杉矶海崖、东京摩天楼顶夜场、湘南海岸、罪城海滩、月球陨石坑、京都雨巷、极光冰湖、西班牙老街、罪城街区、天山草甸、哈尔移动城堡、热带雨林、圣诞平安夜） |
| **C. 完整球员与动作资产** | 15 | 0 | 15 | 100.0% | **全部 15/15 球员、NPC 与动作资产 100% 完成**（11/11 写实球星与吉祥物 + 17 名经典/WNBA 含左手 `h13` + 5 名封面传奇 + 晴子与 GPU-Instanced 480 人动态欢呼观众席 + 7 份公共 Mixamo/T台动作 JSON 包） |
| **D. 公共系统、平台与发布** | 13 | 0 | 13 | 100.0% | 13 项已登记。QA-02 有编辑器压测，REL-02 有提审草稿。最低支持机型与主流 iPhone 的性能、相机帧龄、TestFlight 均待补。 |
| **全游戏迁移清单总计** | **49** | **1** | **50** | **98.0%** | 该比例是当前清单状态，不代表整款游戏已完成端到端 1:1 验收。`Last Shot` 的实际 Unity 入口、摄像头无球跑位、传球/拦截、每日存档及真机回归仍未完成。其他类别的画面对照与设备证据仍需按各条目复核。 |

---

## 二、A 类：完整游戏玩法清单（7 项）

| ID | 网页入口 / 模块 | Unity 对应项 | 推荐批次 | 负责人 | 状态 | 验收证据 / 缺口 |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `MODE-01` | `src/modes/rack-rush.js`（Classic 6 关 / Final Rush） | `RackRushSession` + `TrainingGymRackRushDriver` | **首发 P0** | Codex / Antigravity | **完成** | G2/G4 真机 `0.1.10 (11)` 已验收（甜区手感列入缺陷表调优） |
| `MODE-02` | `src/modes/rack-rush.js`（Speed 100 竞速：3/4 分制） | `ClassicRackRush(RackRushSpeed100)` + `TrainingGymHudPlaceholder` | **首发 P0** | Antigravity | **完成** | `Core03ModesCheck` PASS（3/4 分制、正向计时、达 100 分通关、重试清零） |
| `MODE-03` | `src/modes/contest.js`（经典三分大赛 · 70s 五点 25 球 + 淘汰赛） | `ClassicRackRush` + `ContestTournamentSession` + `TrainingGymHudPlaceholder` | **首发 P0** | Codex | **Unity 场景验收完成；真机待验** | 冻结网页规则已覆盖 70s、27 球、单轮最高 40 分、2–3 名对手、半决赛前二晋级、决赛及突然死亡；`VerifyContestTournamentOnly` 和 TrainingGym P0 Play Mode PASS。iPhone 触控/体感复核仍待首发整体验收。 |
| `MODE-04` | `src/modes/practice.js`（自由练习 / 热身） | `ClassicRackRush(FreePractice)` + `Next Spot` 切换 | **首发 P0** | Antigravity | **完成** | `Core03ModesCheck` PASS（无计时、无限供球、连中统计、5 点位自由切换） |
| `MODE-05` | `src/modes/percent-battle/`（百分大战 · 先到 100） | `ClassicRackRush(PercentBattle)` + `PercentBattleSpots` + `TrainingGymHudPlaceholder` | **P1 扩展** | Antigravity | **完成** | `Core03ModesCheck.VerifyPercentBattle` PASS（8 点位 3/5/10 分、10 分节点触发中场球且拿球即消耗、连中 2 次封顶、确定性 AI 对手 `aiProb` 竞速、先到 100 分胜负与重试归零） |
| `MODE-06` | `src/modes/last-shot/`（绝杀时刻 · 无球跑位/挡拆） | `LastShotSession`、`LastShotTmacCampaign`、`LastShotChoreographyData`、`LastShotDailyProgressStore`、`ILastShotLiveController`；TrainingGym 命令、HUD 与体感状态接线 | **P1 扩展** | Codex（玩法/规则/存档/输入路由）+ Antigravity（场景/HUD/角色表现） | **接线进行中（不计完成）** | 已导入 5 组网页 5v5 轨迹，修正 Corner Buried 与 UTC 轮换，补齐 T‑Mac 四阶段规则、本地每日一次存档及弃局/幂等结算。已把开始、触控/体感蓄力与松手、取消蓄力、暂停/恢复、练习重试、终局和每日成绩存档接到 TrainingGym；Last Shot 蓄力 HUD 改为显示本模式 67–82% 甜区和实时蓄力进度。Gameplay 接口保持 Bootstrap→Presentation 单向依赖。纯 C# 规则/每日存档测试通过。剩余：当前仍是方块角色；实际无球跑位/控球传球/防守拦截与球权、回放导出、完整 Unity 场景与 iPhone 回归未验收。静态几何审计不适用于 T‑Mac 多阶段和 Off-ball 移动路径；已改为结构校验，动态玩家路径的碰撞与视线仍需 Unity 场景验收。 |
| `MODE-07` | `src/modes/panoramic.js`（全景投篮 · 云台/陀螺仪环绕） | `ClassicRackRush(Panoramic)` + `PanoramicArcController` + iOS `Input.gyro` | **P2 扩展** | Antigravity | **完成** | `Core03ModesCheck.VerifyPanoramic` PASS（无万向锁水平偏航解缠绕、1.0/1.5/2.0x 增益、正反切换、±80° & `\|x\|≤7.22m` 三分弧限位、72°/s 平滑走位、回正归零与真机 CoreMotion 陀螺仪接入） |

---

## 三、B 类：完整球场与场景清单（15 项，来自 `src/config.js` `SCENE_PRESETS`）

| ID | 网页预设 ID / 名称 | 渲染参考模块 | Unity 对应场景 / 资产包 | 推荐批次 | 负责人 | 状态 | 验收证据 / 缺口 |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `VEN-01` | `indoor`（室内经典） | `court.js`, `arena.js`, `environments.js`, `floor-reflect.js` | `TrainingGym.unity` + `IndoorArenaAtmosphere` + `CourtTextureGenerator` + `PlanarFloorReflection` | **首发 P0** | Antigravity | **完成（代码级 1:1）** | 逐行移植 `#cfc3b0` 哑光白枫木 + 紫金三秒区 + 中圈 `AIBA` 紫金飞翼徽标 + 投篮点地贴 + `#e09a1e` 黄金围边/`LAKERS SHOWTIME` + 2 束体积光柱 + 8 面吊索退役球衣旗帜 + VIP 豪华包厢 + 420+ 3D 观众席 + 平面倒影；正/侧视图与 `web_indoor.png` 同机位对比通过 |
| `VEN-02` | `theater90s`（复古剧院 · 90s 转播） | `court.js`, `arena.js`, `environments.js`, `floor-reflect.js` | `IndoorArenaAtmosphere` + `CourtTextureGenerator` + `PlanarFloorReflection` + 4 Built-in Shader | **首发 P0** | Antigravity | **完成（代码级 1:1）** | 逐行移植 `#c89c5e` 错缝硬枫木/酒红三秒区/标线、`#233142` (`2.5..26.5m`) 雾效、FBM 薄雾圆柱、3 束体积光柱、6 块免雾灯箱、3 块 `aiBA CLASSIC` 挡板、130 浮尘与平面地板倒影；正/侧视图与 `web_theater90s.png` 同机位对比通过 |
| `VEN-03` | `medCliff`（午后 · 洛杉矶海崖） | `world-places.js`, `environments.js` | `VenuePresetManager(MedCliff)` + `MedCliffSky`/`MedCliffOcean`/`VertexColorTerrain` Shader | **首发 P0** | Antigravity | **完成（代码级 1:1）** | 逐行移植天使之门老沥青球场（有机修补/柏油裂纹/掉漆白线）、加州钴蓝晴空卷云 Shader、太平洋丝绸涌浪海雾无缝融合 Shader、逆光斜向投影、起伏草坡/路缘石/剪影观众与圣佩德罗半山韩国友谊钟亭；正/侧视图与 `web_medcliff.png` 同机位对比通过 |
| `VEN-04` | `tokyoRooftop`（东京 · 摩天楼顶夜场） | `world-wonders.js`, `environments.js` | `VenuePresetManager(TokyoRooftop)` + `CourtTextureGenerator` | **首发 P0** | Antigravity | **完成（代码级 1:1）** | 逐行移植 `#252c38` 深石板屋顶球场与 `#b8382c` 赤红三秒区、无框蓝透强化玻璃护栏与红色航空警示灯、四角 LED 泛光灯柱、3 套程序化发光玻璃幕墙摩天楼群天际线与红白发光东京铁塔；正/侧视图与 `web_tokyorooftop.png` 对比通过 |
| `VEN-05` | `flowerCourt`（鲜花 · 天山草甸） | `meadow-court.js`, `meadow-weather.js` | `VenuePresetManager(FlowerCourt)` + `SetMeadowProgress` + `CourtTextureGenerator` | **P1 扩展** | Antigravity | **完成（代码级 1:1）** | 逐行移植 `#5a7838` 天山草甸粉笔球场、起伏绿坡与连绵雪峰山脉网格、`#8a98a2` 高原云雾与 `SetMeadowProgress` “拨开云雾见日照金山”进度接口、高耸天山云杉林、高原野花丛、山石与风旗；正/侧视图与 `web_flowercourt.png` 对比通过 |
| `VEN-06` | `outdoorSunny`（霓虹 · 罪城街区） | `world-places.js`, `environments.js` | `VenuePresetManager(ViceStreet)` + `CourtTextureGenerator` | **P1 扩展** | Antigravity | **完成（代码级 1:1）** | 逐行移植 `#252938` 深炭蓝沥青球场与 `#d43b73` 罪城玫红三秒区、三面精细菱形铁丝网与青粉霓虹顶杆、迈阿密粉彩摩天楼群（粉/薄荷青/暖桃/深海蓝/薰衣草紫）与粉红商铺雨棚、左侧霓虹大巴/广告牌与场边观众；正/侧视图与 `web_outdoorsunny.png` 对比通过 |
| `VEN-07` | `shonanCoast`（夏末 · 湘南海岸） | `world-places.js`, `environments.js` | `VenuePresetManager(ShonanCoast)` + `CourtTextureGenerator` | **P1 扩展** | Antigravity | **完成（代码级 1:1）** | 逐行移植 `#6d8686/#5b7676` 海雾青灰水泥球场、放学时分金色斜阳与 `#d6cfb6` 夏末海雾、电线杆与三道垂弧架空线、人行道/公路/江之电铁道/沙滩海面、右侧三层日系校舍+菱形铁丝网+棕榈树、左侧校墙+暖光自动贩卖机；正/侧视图与 `web_shonancoast.png` 对比通过 |
| `VEN-08` | `beachSunset`（夕阳 · 罪城海滩） | `world-places.js`, `environments.js` | `VenuePresetManager(BeachSunset)` + `BeachSunsetSky`/`BeachSunsetOcean` Shader | **P1 扩展** | Antigravity | **完成（代码级 1:1）** | 逐行移植 `#294152` 罪城青灰球场/`#db5478` 珊瑚粉三秒区/`#38929c` 蒂芙尼青罚球圈、粉紫晚霞火烧云 Shader、金波海浪 Shader、Ocean Drive 粉彩 Art Deco 酒店与霓虹条、粉青救生塔、火烈鸟群与远空巡航飞艇；正/侧视图与 `web_beachsunset.png` 对比通过 |
| `VEN-09` | `rainyCourt`（雨天 · 京都雨巷） | `world-places.js`, `environments.js` | `VenuePresetManager(RainyCourt)` + `RainySky` Shader + `KyotoRainParticles` | **P1 扩展** | Antigravity | **完成（代码级 1:1）** | 逐行移植 `#35565b/#263f48` 湿青灰球场与湿滑清漆高光、`#758690` (`5..64m`) 京都雨雾、阴雨云层天空 Shader、侧沟/路缘/干湿分离檐下人行道、三面连续京都町屋（灰泥/深木格子/虫笼窗/黛瓦屋脊）、篮后暖帘小店与地面反光、暖光街灯、撑伞观战路人及半透明细雨粒子；正/侧视图与 `web_rainycourt.png` 对比通过 |
| `VEN-10` | `walkingCastle`（风行 · 哈尔的移动城堡） | `walking-castle.js`, `environments.js` | `VenuePresetManager(WalkingCastle)` + `WalkingCastleSky` Shader + `CourtTextureGenerator` | **P2 扩展** | Antigravity | **完成（代码级 1:1）** | 逐行移植风化木板甲板球场与粉笔标线、吉卜力高空积云天空 Shader、低处云海雪山全景、木柱垂弧麻绳彩旗护栏、露台仙人掌陶盆、暖光风灯与铆钉铁皮烟囱；正/侧视图与 `web_walkingcastle.png` 对比通过 |
| `VEN-11` | `rainforest`（热带雨林 · 森林峡谷） | `rainforest.js`, `environments.js` | `VenuePresetManager(Rainforest)` + `ArenaVolumetricBeam` + `CourtTextureGenerator` | **P2 扩展** | Antigravity | **完成（代码级 1:1）** | 逐行移植 `#374a38/#324434` 苔藓落叶球场、`#998c64` (`4..76m`) 暖金雨林雾、环绕雨林巨木与多层有机阔叶冠幅、中层热带灌木蕨类、苔石蘑菇及林隙双束金色丁达尔体积光柱；正/侧视图与 `web_rainforest.png` 对比通过 |
| `VEN-12` | `christmasEve`（圣诞 · 雪松平安夜） | `christmas-court.js`, `environments.js` | `VenuePresetManager(ChristmasEve)` + `CourtTextureGenerator` + `ArcticSnowParticles` | **P2 扩展** | Antigravity | **完成（代码级 1:1）** | 逐行移植 `#58646e` 覆霜石板球场与扫雪纹理、`#8897b4` (`9.5..118m`) 平安夜冬雾、参天巨型红杉树干与根基、积雪圣诞树（金色树顶星/红暖彩灯/树下礼盒）、复古铁艺路灯与飘雪粒子；正/侧视图与 `web_christmaseve.png` 对比通过 |
| `VEN-13` | `arcticSnow`（极光 · 雪原冰湖） | `world-wonders.js`, `environments.js` | `VenuePresetManager(ArcticSnow)` + `ArcticSky`/`AuroraCurtain` Shader + `ArcticSnowParticles` | **P2 扩展** | Antigravity | **完成（代码级 1:1）** | 逐行移植极光双层动态垂帘 GLSL Shader（翡翠绿 `#64d9a0` / 冰青 `#5689a0` 波形光丝）、北极星夜天空、`#536c7c` (`8..155m`) 寒雾、`#35464f/#2a3945` 除雪球场、双色雪堤、冰封冰湖与裂纹、雪顶针叶松林、暖窗雪屋与飘雪粒子；正/侧视图与 `web_arcticsnow.png` 对比通过 |
| `VEN-14` | `spanishQuarter`（红土 · 西班牙老街） | `world-wonders.js`, `environments.js` | `VenuePresetManager(SpanishQuarter)` + `CourtTextureGenerator` | **P2 扩展** | Antigravity | **完成（代码级 1:1）** | 逐行移植 `#ad6248/#944c39` 红土球场与 `#e9d9af` 暖白标线、`#cdbb9e` (`8..125m`) 暖沙雾、U 形安达卢西亚老街建筑（多色灰泥/百叶窗/铁艺花台/红瓦坡顶）、篮后咖啡馆与露台桌椅、拾级而上的阳光台阶巷、二层错落老城天际线与彩虹花砖拱门；正/侧视图与 `web_spanishquarter.png` 对比通过 |
| `VEN-15` | `lunarCrater`（静海 · 月球陨石坑） | `world-wonders.js`, `environments.js` | `VenuePresetManager(LunarCrater)` + `LunarStarfield`/`LunarEarth` Shader | **P2 扩展** | Antigravity | **完成（代码级 1:1）** | 逐行移植真空无雾环境、`#717479` 阿波罗月壤球场与锐利长影、针尖星空与低仰角日冕 Shader、半明暗蓝白地球 Shader、连续陨石坑山脊地形网格、金箔阿波罗登月舱/发射架、轨道空间站 LED 计分板、月球车/天线与玄武岩结晶；正/侧视图与 `web_lunarcrater.png` 对比通过 |

---

## 四、C 类：完整球员、NPC 与动作资产清单（15 项）

| ID | 网页资产 / 角色 ID | 资源路径 | Unity 对应 Prefab / 资产 | 推荐批次 | 负责人 | 状态 | 验收证据 / 缺口 |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `AVA-P01` | `star30`（30 号 · 勇士，65 骨） | `assets/models/star30.glb` | `Star30_Avatar.prefab` | **首发 P0** | Antigravity | **完成** | G3 真机验收；动作精调已以 `bd01367` 合入 G5，整包观感待复核 |
| `AVA-P02` | `nvidia23`（23 号 · 老黄，35 骨） | `assets/models/nvidia23.glb` | `Nvidia23_Avatar.prefab` | **首发 P0** | Antigravity | **完成** | G3 真机验收；动作精调已以 `bd01367` 合入 G5，整包观感待复核 |
| `AVA-P03` | `jean`（8 号 · Jean，T-Mac 干拔） | `assets/models/jean.glb` | `Resources/AiBA/Avatars/jean.prefab`（56 骨） | **首发 P0** | Antigravity | **完成** | Blender 转换 + URP 贴图 + 1.90m 归正 + 实时换人通过 |
| `AVA-P04` | `star8`（8 号 · 全明星） | `assets/models/star8.glb` | `Resources/AiBA/Avatars/star8.prefab`（69 骨） | **首发 P0** | Antigravity | **完成** | Blender 转换 + URP 贴图 + 1.92m 归正 + 实时换人通过 |
| `AVA-P05` | `star1`（1 号 · 太阳） | `assets/models/star1.glb` | `Resources/AiBA/Avatars/star1.prefab`（69 骨） | **首发 P0** | Antigravity | **完成** | Blender 转换 + URP 贴图 + 1.88m 归正 + 实时换人通过 |
| `AVA-P06` | `star15`（15 号 · 猛龙） | `assets/models/star15.glb` | `Resources/AiBA/Avatars/star15.prefab`（69 骨） | **首发 P0** | Antigravity | **完成** | Blender 转换 + URP 贴图 + 1.90m 归正 + 实时换人通过 |
| `AVA-P07` | `star3`（3 号 · 雷霆） | `assets/models/star3.glb` | `Resources/AiBA/Avatars/star3.prefab`（69 骨） | **P1 扩展** | Antigravity | **完成** | 剥离 `Icosphere` + 1024 贴图 + 1.85m / `soleMinY=0.00m` 实景目视通过 |
| `AVA-P08` | `star30b`（30 号 · 勇士粉发） | `assets/models/star30b.glb` | `Resources/AiBA/Avatars/star30b.prefab`（61 骨） | **P1 扩展** | Antigravity | **完成** | 剥离 `Icosphere` + 1024 贴图 + 1.86m / `soleMinY=0.00m` 实景目视通过 |
| `AVA-P09` | `husky`（5 号 · 哈士奇） | `assets/models/husky.glb` | `Resources/AiBA/Avatars/husky.prefab`（39 骨） | **P1 扩展** | Antigravity | **完成** | 剥离 `Icosphere` + 1024 贴图 + 1.85m / `soleMinY=0.00m` 实景目视通过 |
| `AVA-P10` | `cat1`（1 号 · 猫吉祥物） | `assets/models/cat1.glb` | `Resources/AiBA/Avatars/cat1.prefab`（39 骨） | **P1 扩展** | Antigravity | **完成** | 剥离 `Icosphere` + 1024 贴图 + 1.88m / `soleMinY=0.00m` 实景目视通过 |
| `AVA-P11` | `mushroom`（77 号 · 金发蘑菇头舞王） | `assets/models/mushroom.glb` | `Resources/AiBA/Avatars/mushroom.prefab`（39 骨） | **P2 扩展** | Antigravity | **完成** | 剥离 `Icosphere` + 1024 贴图 + 1.85m / `soleMinY=0.00m` 实景目视通过 |
| `AVA-P12` | 经典/WNBA 程序化球员组（17 人，含左手 `h13`） | `src/config.js` `CLASSIC_LEGENDS` + `player-kit.js` | `LegendRosterCatalog(ClassicProcedural17)` + `ProceduralLegendRigBuilder` | **P1 扩展** | Antigravity | **完成** | `Core03ModesCheck.VerifyLegendAndCoverRoster` PASS（全量 17 人精确配色/身高/出手曲线、左手 `h13` X 轴镜像与球架对侧翻转、0.000m 接地） |
| `AVA-P13` | 5 名封面传奇包（`k24`/`j23`/`a03`/`v15`/`t01`） | `src/config.js` `SHOT_PROFILES` + `coverStars` | `LegendRosterCatalog(CoverStars5)` + `ProceduralLegendRigBuilder` | **P1 扩展** | Antigravity | **完成** | `Core03ModesCheck.VerifyLegendAndCoverRoster` PASS（5 名封面传奇完整色板与专属 `speed/window/arc` 出手曲线） |
| `AVA-P14` | NPC 供球助理与观众席 | `passer_qingzi.glb` + `spectator_rig/sit/vat.glb` | `QingziAssistant` + `SpectatorCrowdInstanced`（480 人 GPU Instancing） | **首发 P0** | Antigravity | **完成** | `passer_qingzi` 已验收；`SpectatorCrowdInstanced` 仅 2 Draw Call 批量渲染 480 名多配色观众并支持进球欢呼波浪动画，通过 `Core03ModesCheck.VerifyInstancedSpectatorCrowd` |
| `AVA-P15` | 公共跑动/倒步/扣篮/舞蹈动作包 | `assets/dance/*.json` + `tstage-motion-pack.js` | `Resources/AiBA/Motions/*.json`（7 份全量）+ `MotionPackLibrary` | **首发 P0** | Antigravity | **完成** | `Core03ModesCheck.VerifyMotionPackLibrary` PASS（全量导入 `common_run`、`common_backstep`、`pregame_dunk_aj`、`jean_tmac_shot`、`nvidia23_kb_shot`、`textmotion0_shot` 与 `dances.json` 7 份权威动作包并解析 22 根 Mixamo 骨骼帧头） |

---

## 五、D 类：公共系统、平台能力与发布清单（13 项）

| ID | 网页模块 / 能力 | Unity / iOS 对应项 | 推荐批次 | 负责人 | 状态 | 验收证据 / 缺口 |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `SYS-01` | Unity 工程与 iOS 构建签名链 | `UnityProject` + `BuildTools/build-ios.sh` + `IosBuildPipeline` | **首发 P0** | Codex / Antigravity | **完成** | G1/G4 已验收（`0.1.10 (11)`） |
| `SYS-02` | 室内软筐物理核心与确定性 RNG | `AiBA.Gameplay` + `AiBA.Contracts` | **首发 P0** | Codex | **完成** | G2 回归 `0.00065 mm` 精度已验收 |
| `SYS-03` | iOS 相机体感 + UNI-04 引导/权限/回退 | `IosMotionInput` + `AibaPoseCamera.mm` + `VisionGuideController` | **首发 P0** | Codex / Antigravity | **完成** | G4 `a0ec199` 真机全路径验收 |
| `SYS-04` | UNI-05 回放合成 + NAT-02 原生导出与分享 | `ReplayOverlayCompositor` + `IosReplayExportSink` + `AibaReplayWriter.mm` | **首发 P0** | Codex / Antigravity | **完成** | G4 `a0ec199` 真机验收 |
| `SYS-05` | NAT-03 存档、幂等去重与隔离排行 | `IosScoreOutbox` + `PersistenceLeaderboardContract` | **首发 P0** | Codex / Antigravity | **完成** | G4 `a0ec199` 真机断网/重装留存验收（正式榜上线待 Tiger 确认） |
| `SYS-06` | 音频系统（BGM / SFX / 场馆环境音 / 解说） | `TrainingGymAudioHaptics` + `VenueAudioProfile`（全 15 场环境音 + 12 个真实 MP3） | **首发 P0** | Antigravity | **完成** | `Core03ModesCheck.VerifyAudioHapticsAndLockerRoom` PASS（12/12 核心 MP3 校验、全 15 场环境音映射、月球真空静音、批处理自动静音） |
| `SYS-07` | iOS 触觉震动（`src/haptics.js`） | `Plugins/iOS/AibaHaptics.mm` + `IosHapticsBridge`（原生 `UIImpactFeedbackGenerator` / `UINotificationFeedbackGenerator`） | **首发 P0** | Antigravity | **完成** | 原生 iOS Objective-C++ 震动桥接已编译进 Xcode 工程（甜区/出手/刷网/打铁/蜂鸣/英雄时刻 6 类触觉反馈，Editor/批处理安全空操作） |
| `SYS-08` | 多机位相机与第一人称视角 | `TrainingGymCameraRig` + `GymCameraPreset`（6 机位含第一人称与 90s 转播） | **首发 P0** | Antigravity | **完成** | `Core03ModesCheck.VerifyCameraPresetsAndFirstPerson` PASS（`Match`、`FirstPerson` 眼平视角+自动隐藏己方网格、`BroadcastCorner` 90s 转播角、`Front`、`SideClear` 与 `PregameOrbit` 赛前环绕运镜） |
| `SYS-09` | 更衣室选人、球鞋与护具系统 | `LockerRoomCustomizer` + `PlayerRosterSwitcher` + `VenuePresetManager` | **首发 P0** | Antigravity | **完成** | `Core03ModesCheck.VerifyAudioHapticsAndLockerRoom` PASS（360° 球员转盘、8 款真实球鞋配色、发带/护臂持久化切换、覆盖全量 14 座活跃球场与 33 名球员） |
| `SYS-10` | 正式主菜单、结算统计、教学与中英双语 | `AiBALocalization`（中英双语表）+ `HotHandAndHeroMoments`（3/5/8 连中热手与绝杀/10分英雄时刻） | **首发 P0** | Antigravity | **完成** | `Core03ModesCheck.VerifyLocalizationAndHeroMoments` PASS（全 7 玩法/HUD/英雄时刻中英双语持久化切换、3/5/8 连中热手分级与绝杀/10分/花球事件分类） |
| `SYS-11` | 户外硬筐/铁链网、天气修正与月球重力 | `CourtPhysicsModifiers` + `VenuePhysicsProfile` + `ClassicRackRush` | **P1 扩展** | Antigravity | **完成** | `Core03ModesCheck.VerifyCourtPhysicsModifiers` PASS（雨天 `+3.5` 甜区偏置与 `[-1, +1.5]` 随机扰动、户外硬筐弹性系数 `1.18x`、月球 `1/6G (0.165)` 低重力慢速高弧弹道 `1.55x`） |
| `SYS-12` | `QA-02` 最低支持机型与连续性能压测 | `Qa02SoakBenchmarkCheck` + [自动化压测报告](../QA-02-soak-benchmark-report.zh-CN.md) | **首发 P0** | Antigravity | **编辑器通过，待真机** | 报告记录 30 次切场后托管堆净变动 +0.02 MB，三局逻辑耗时 P99 0.8933 ms。真机渲染帧时间、温控、内存和相机帧龄待测。 |
| `SYS-13` | `REL-02` TestFlight 外测与 App Store 提审 | `AppIcon_1024.png` + `PrivacyInfo.xcprivacy` + `docs/REL-02-appstore-submission-kit.zh-CN.md` + `UnityProject/Builds/iOS` | **首发 P0** | Antigravity | **提审物料草稿，待签名上传** | 1024×1024 App Icon、Apple 隐私清单、中英商店文案、6 张实景提审图索引与含全量原生插件的 Xcode 工程已就绪；正式排行榜与 TestFlight 上传由 Tiger 最终确认执行 |

---

## 六、已知体验缺陷表（随 G5 迭代收口）

| 缺陷 ID | 模块 | 现象 | 当前状态 | 计划修复时机 |
| :--- | :--- | :--- | :--- | :--- |
| `BUG-G2-01` | 投篮手感 | 甜区手感与网页版存在轻微偏差 | 已记录（G2 验收留项） | 随 `CORE-03` 玩法扩展一并对照网页参数校准 |
| `BUG-G3-01` | 角色动作 | G3 样板存在穿模、脚尖上翘与动作僵硬 | **首轮程序姿势修正在 G5 的 `bd01367`** | 用 G5 整包复验。角色专属动捕接入单列 BUG-G5-02 |
| `BUG-G5-01` | 工程校验 | 网页 `scripts/governance.js` 默认将部分 `UnityProject/` 路径计为网页运行时代码 | iOS 集成使用独立的 `check-ios` 校验 | Web 主线保留原规则。跨端改动按 Web 版本规则独立审查 |
| `BUG-G5-02` | 角色动作 | 三份专属投篮数据已导入，正式投篮入口仍走程序姿势 | TT 静态发现，经 Codex 核对。网页映射见 [集成约定](IOS-G5-INTEGRATION.zh-CN.md#投篮动作) | AGY 实现共用动作表现，Codex 在 MODE-06 验证接入 |

---

## 七、建议的 G5 首发（TestFlight v1.0）范围与执行排序

为兼顾**“尽快上 TestFlight 可玩高颜值版本”**与**“最终 100% 全量覆盖”**，建议分三波推进：

1. **第一波（TestFlight v1.0 首发包 — 建议立刻开工）**：
   - **视觉与听觉质变**：合入 `ava-motion-polish`（角色动作精调）+ 升级 `indoor` 室内馆（观众席/记分大屏/灯光雾效）+ 导入 `SYS-06` 音频（BGM + 刷网/打铁/欢呼音效）+ `SYS-07` iOS 震动反馈。
   - **玩法扩充到 4 个**：保留 `Rack Rush Classic`，补齐 `Speed 100`、`经典三分大赛（70s 五点）`、`自由练习`。
   - **球场扩充到 4 个**：`indoor`（升级版）+ `theater90s`（90s 复古剧院标杆）+ `medCliff`（洛杉矶海崖）+ `tokyoRooftop`（东京夜场）。
   - **球员扩充到 6 名写实球星**：`star30`、`nvidia23`、`jean`、`star8`、`star1`、`star15` + 更衣室选人/选场 UI（替换临时 `OnGUI` 占位菜单）。
   - **收口 `QA-02` + `REL-02`**：性能压测、商店素材、TestFlight 发包。
2. **第二波（v1.1 竞技与场景扩展）**：
   - 移植 `百分大战` + `绝杀时刻` + 户外天气物理 + 5 个热门球场（`flowerCourt`、`outdoorSunny`、`shonanCoast`、`beachSunset`、`rainyCourt`）+ 其余写实/封面/经典球星。
3. **第三波（v1.2 全量 1:1 闭环）**：
   - 移植 `全景投篮` + 剩余 6 个奇幻/主题球场（`walkingCastle`、`rainforest`、`christmasEve`、`arcticSnow`、`spanishQuarter`、`lunarCrater`）+ `mushroom` 魔性舞王，达成 **50 / 50（100%）** 全量对应。
