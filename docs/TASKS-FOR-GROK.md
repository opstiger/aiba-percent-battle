# Grok bot · 第二主力 · 验收评级 A 级 & Day-2 精修深队列（10 项 · Wave 7–8 · 开工必读：[全员公告板](migration/TEAM-BULLETIN-BOARD.zh-CN.md)）

**通宵验收评级：A 级（强烈表扬！2026-12-07 07:30 · AGY 主控）**：
- 你通宵一口气清空了 `GRK-04`～`GRK-19` **全部 15/15 项**，全工程 Unity 编译 **0 报错**，全部具备 `[RuntimeInitializeOnLoadMethod]` 自动挂载，并附了大量对比实拍图（`GRK-05` NBA 光影校准效果极佳）！
- **同时收到 Marvis 精准质检反馈（`MARVIS-17/18/19`），本轮先回修 3 个视觉/细节实锤，再继续攻坚 7 项高难视觉 1:1 精修**：

### Wave 9（P0 · 1:1 红线专项 — 先读公告板 F5 复盘，严禁圆柱占位与假阳性验图）
11. **`GRK-30`（P0）· 7 大主打球馆粗糙几何清零与远景剪影 1:1 对标**：
    - 逐馆排查 NBA、复古、月球、天山、哈尔城堡、热带雨林、圣诞 7 个球馆里所有直筒圆柱/纯色方块占位道具（重点先灭掉 `GRK-10` 圣诞树圆柱堆叠），全部替换为贴合 Web 原版的层次几何与 PBR 质感，附 7 馆对比图。
12. **`GRK-31`（P0）· 局内得分飘字（`#pops`）、提示横幅（`#toast`）、3-2-1 倒计时（`#countN`）与 `FINAL RUN` 冲刺条 1:1 复刻**：
    - 严格对照 Web `index.html:92-95` 与 `styles.css:174-191`，新建 `WebParityMatchPopsController.cs`，实现命中得分上浮缩放飘字、巨型金字 `3 / 2 / 1` 开赛倒计时、以及最后冲刺红蓝双线 `MATCH POINT PHASE · FINAL RUN · 最后冲刺` 电影级切入横幅，附实拍图。

### Wave 7（P0 · Marvis 质检回修 — 立刻清零）
1. **`GRK-20`（P0 · 圣诞树建模升级）**：在 `artifacts/grk-10/00-westie-run.png` 实拍中，圣诞树树冠目前是 5 节绿色直筒圆柱堆叠，观感偏粗糙。请升级 `ChristmasWestieAndTreeController.cs` 的树冠为多层带雪边锯齿锥形松针层次 + 顶部发光金星 + 更自然的彩灯螺旋排布，附改造前后特写对比图。
2. **`GRK-21`（P0 · 天山积水法线波纹与篮板爬藤实拍补强，修 `MARVIS-17`）**：强化 `TianshanPuddleAndAlpenglowFx.cs` 的雨滴涟漪法线贴图与篮板背面/篮架立柱爬藤鲜花实拍证据，确保晴/雨/虹/金顶四态肉眼辨识度极高且零穿模，附 4 态实拍对比图。
3. **`GRK-22`（P0 · 17 个自动挂载控制器的切场隐藏与零叠加自查）**：核查 `GRK-05`～`GRK-19` 全部控制器：确保非当前激活球馆的粒子/灯光/道具在切场时 `SetActive(false)` + 清空残留粒子，且暂停时 100% 读取 `liveDriver.IsGameplayPaused` 冻结动画，附切场回归日志。

### Wave 8（P1 · 7 大主打球馆映画级细节升级 — 全员唯一视觉冲刺）
4. **`GRK-23`（P1）· NBA & 复古球馆近景观众立体化与替补席互动**：升级前排观众与场边替补席球员的进球起立挥毛巾/鼓掌动作幅度与材质光影，消除木偶感，附场边特写图。
5. **`GRK-24`（P1）· 7 大主打球馆天空盒与远景地平线无缝雾效融合**：对照 `docs/AESTHETICS_AND_CRAFT_GUIDE.md`（禁止真空罩雾），逐馆精修天山雪山、哈尔云海、热带雨林远山、圣诞林海的天际线雾效衔接，附 7 馆广角对比图。
6. **`GRK-25`（P1）· 篮球本体动态反光、湿水高光（天山雨天）与连中升温质感**：为 `0.2496m` 比赛篮球增加天山雨天水膜高光（跟随 `ballWetness`）与连中 ≥ 3 球时的皮革微红炙热边缘光，附球体特写图。
7. **`GRK-26`（P1）· 哈尔移动城堡 (`walkingCastle`) 烟囱黑烟/蒸汽蓬松体积感与甲板风吹旗帜细节升级**：强化 `WalkingCastleAtmosphereController` 烟雾层次与金属铆钉高光，附城堡全景实拍图。
8. **`GRK-27`（P1）· 热带雨林 (`rainforest`) 地面苔藓湿润高光、流水溪涧反光与藤蔓微风摆动**：在严守广播机位视线净空的前提下提升雨林球场周边植被层次，附实拍图。
9. **`GRK-28`（P1）· 月球陨石坑 (`lunarCrater`) 环形山硬阴影对比度、星尘微粒与地球大气蓝晕精修**：强化无大气环境的刀切高对比阴影与蓝色地球辉光，附实拍图。
10. **`GRK-29`（P1）· 7 大主打球馆「最终定妆画册」自动化一键拍摄脚本**：新建 `Editor/Flagship7VenueShowcaseCapture.cs`，一键输出 7 馆统一竖屏 720×1280 实战视角（含 `star30` 站位 + 5 球架 + 篮筐）供虎哥与 Marvis 最终终审！

> **执行节奏**：每做完 1 项跑 Unity 编译 + 拍实拍图自查 + 独立 `git commit`（带 `Agent: Grok` / `Model: Grok`），无缝推进下一项！

---

## 历史队列归档（Wave 3–6 已全部清空 ✅）

# Grok bot · 第二主力超深队列 · 5 倍扩编（15 项 · Wave 3–6 · 开工必读：[全员公告板](migration/TEAM-BULLETIN-BOARD.zh-CN.md)）

**验收表扬与 5 倍扩编指令（2026-12-06 23:45 · 虎哥指令 · AGY 主控）**：
你的 `GRK-01`（天山天气/花海）与 `GRK-03`（`fa612b6d` 4 场演进接线）+ `GRK-04`（球体五角星彩焰拖尾 `BallStreakTrailGymHook.cs`）推进极快！现按虎哥要求一次性为你排满 **15 项（Wave 3–6）** 视觉/光影/材质/特效/7 大主打球馆 1:1 精修任务——做完一项直接独立提交并无缝接下一项，不用等派单！

> **三条铁律（每项必守）**：
> 1. **0 号铁律（实拍验货）**：每项视觉改动必须附 Unity 渲染实拍图并与 Web `71d3509` 对比，绝不盲交！
> 2. **只优化 7 大主打球馆**：**NBA (`indoor`)、复古 (`theater90s`)、月球 (`lunarCrater`)、天山鲜花 (`flowerCourt`)、哈尔移动城堡 (`walkingCastle`)、热带雨林 (`rainforest`)、圣诞 (`christmasEve`)**——其余 8 个球馆彻底停工！
> 3. **避坑自查**：提交前必跑 Unity 批处理编译，避开 `PIT-01`（`Color32` byte 强转）与 `PIT-02`（暂停读 `IsGameplayPaused`）。

### Wave 3（P0 · 7 大主打球馆光影/过曝过暗修复与 PBR 质感 1:1）
1. **`GRK-05`（P0）· 7 大主打球馆统一曝光、高光压制与阴影层次校准（解决虎哥反馈过曝/过暗）**：
   - 对照 Web `src/rendering/grade.js` + `src/rendering/environments.js`，新建 `FlagshipLightingCalibrationProfile.cs`（不改 AGY 的 `AiBAFilmicGrade.cs` 核心结构，提供分场馆 ToneMapping/Key-Fill-Rim/ShadowStrength 校准参数），逐一消除 NBA 地板高光过曝、复古球馆阴影死黑、圣诞雪地泛白与雨林人物偏暗，附 7 馆对比图。
2. **`GRK-06`（P0）· NBA (`indoor`) & 复古 (`theater90s`) 赛场灯光秀与 VIP 包厢/看台广告牌动态联动加强**：
   - 对照 Web `src/rendering/arena.js` + `src/presentation/frenzy.js`，新建 `ArenaBillboardAndBeamShowController.cs`，补齐三分命中/连中 3+/压哨绝杀时的天花板光束扫射、VIP 包厢霓虹闪烁、观众席 LED 滚动字浪（`SWISH!` / `ON FIRE!` / `3PT KING`）与地板连中热区脉冲，附动态帧截图。
3. **`GRK-07`（P0）· 复古球馆 (`theater90s`) 90 年代胶片颗粒、穹顶聚光灯体积雾与老木地板包浆升级**：
   - 对照 Web `src/rendering/arena.js` 复古模式，新建 `Theater90sVolumetricRig.cs`，补齐看台暖琥珀体积光柱、漂浮尘埃微粒与红丝绒包厢压暗层次，附首屏进场视角实拍图。
4. **`GRK-08`（P0）· 篮球架/篮板/篮筐/篮网物理形变与受击反馈 1:1（`src/rendering/hoop-dynamics.js`）**：
   - 新建 `HoopNetSwishDynamicsController.cs`，实现空心入网时篮网真实波浪翻卷（非整网刚体晃动）、打铁时篮筐弹簧微震、玻璃篮板微颤反光、以及哈尔城堡铁链网金属晃动特写，附入网瞬间特写图。

### Wave 4（P0/P1 · 剩余 5 大主打球馆专属奇观与动态生命 1:1 精修）
5. **`GRK-09`（P0）· 月球陨石坑 (`lunarCrater`) 玉兔、地球升起、1/6G 尘埃扬起与日食奇观 1:1**：
   - 对照 Web `src/rendering/lunar-hare.js` + `src/rendering/world-wonders.js`，新建 `LunarCraterWonderController.cs`，实现月面跳动玉兔、低重力脚步/球落地月尘喷发、高空蔚蓝地球自转光晕与高连中星空极光，附实拍图。
6. **`GRK-10`（P0）· 圣诞球馆 (`christmasEve`) 西高地小狗、圣诞树霓虹脉冲与暖屋壁炉雪景 1:1**：
   - 对照 Web `src/rendering/christmas-westie.js` + `src/rendering/christmas-court.js`，新建 `ChristmasWestieAndTreeController.cs`，实现场边欢呼跑动的西高地白梗小狗、随连中点亮的巨型圣诞树彩灯波、礼盒弹跳与柔和漫天雪花，附实拍图。
7. **`GRK-11`（P0）· 热带雨林 (`rainforest`) 树冠丁达尔光束、瀑布水雾、热带彩蝶与萤火虫 1:1**：
   - 对照 Web `src/rendering/rainforest.js` + `src/rendering/world-life.js`，新建 `RainforestLifeAndMistController.cs`，在保证 `AGY-S6` 广播机位视线无遮挡前提下，补齐树冠斜射光束、远景瀑布水汽与绕花飞舞的彩蝶/夜幕萤火虫，附实拍图。
8. **`GRK-12`（P1）· 天山鲜花球馆 (`flowerCourt`) 篮板/篮筐蔓生鲜花、积水倒影与日照金山材质精修**：
   - 对照 Web `src/rendering/meadow-court.js` + `src/rendering/meadow-weather.js`，在 `GRK-01` 基础上新建 `TianshanPuddleAndAlpenglowFx.cs`，强化雨后球场积水反光、雷雨瞬间天空闪白、以及放晴后彩虹+雪山金顶漫反射，附晴/雨/虹/金顶四态对比图。

### Wave 5（P1 · 投篮/连中/热手/绝杀全套视觉特效 1:1 复刻）
9. **`GRK-13`（P1）· 投篮手火热状态（Hot Hand）全身微光与脚底火焰环 1:1（`src/hot-hand.js`）**：
   - 新建 `PlayerHotHandAuraController.cs`，当 `streak >= 3 / 5 / 8` 时在球员脚底生成渐强火焰环、手腕炽热微光粒子，并随暂停冻结、失手平滑熄灭，附 3/5/8 连中对比图。
10. **`GRK-14`（P1）· 英雄时刻（Hero Moments）慢镜径向动态模糊与高光边框特效（`src/hero-moments.js`）**：
    - 新建 `HeroMomentScreenFxController.cs`，在压哨绝杀、10 分中场球、决胜球出手瞬间触发微妙金色暗角脉冲、边缘速度线与入网瞬间镜头冲击波（不遮挡篮筐视线），附实拍图。
11. **`GRK-15`（P1）· 地板得分热区印记与命中波纹扩散特效（`src/rendering/effects.js`）**：
    - 新建 `CourtShotRippleFxController.cs`，每次空心入网在射手脚下地板绽放金色/翠绿能量波纹，彩球/中场 10 分球绽放星形冲击圈，并在地面保留淡淡发光热区印记。
12. **`GRK-16`（P1）· 投篮弧线辅助光点（新手/热身）与空心彩带礼花炮（`src/rendering/effects.js`）**：
    - 新建 `ShotConfettiCannonController.cs`，在夺冠、百分大战获胜、绝杀命中瞬间从篮架两侧发射 3D 物理旋转彩带与烟花粒子（支持暂停冻结与切场零残留）。

### Wave 6（P1/P2 · 人物光影微调、地板实时镜面反光与后处理质感）
13. **`GRK-17`（P1）· 7 大球馆人物光影匹配器（解决人物在室外/室内明暗脱节）**：
    - 新建 `HeroVenueLightingMatcher.cs`，根据当前 7 大球馆主光源色温、环境光半球与雾效浓度动态微调球员材质（`AiBAHeroCharacter.shader`）的 Rim/Key/Wrap 权重，让 `star30` 在雪地/雨林/月球/NBA 都和环境融为一体，附 7 馆人物半身对比图。
14. **`GRK-18`（P1）· 球场地板湿滑/打蜡镜面反光分级优化（`src/rendering/floor-reflect.js`）**：
    - 新建 `FlagshipFloorGlossPreset.cs`，为 NBA（高光打蜡枫木）、复古（温润旧木）、天山雨后（水膜镜面）、圣诞（霜雪微光）配置精准的反射强度与粗糙度梯度，严控移动端 GPU 预算。
15. **`GRK-19`（P2）· 球架/道具/场边摄影师与计时器 3D 细节升级（`src/rendering/props.js`）**：
    - 新建 `CourtPropsDetailEnhancer.cs`，为 NBA & 复古球馆补齐 24 秒进攻倒计时灯箱（随实时比赛倒计时亮红灯）、场边技术台与发光记分屏，附实拍图。

> **执行节奏**：每做完 1 项就跑 Unity 编译 + 拍截图自查 + 独立 `git commit`（带 `Agent: Grok` / `Model: Grok`），无缝推进下一项，无需等派单！

---

## 历史任务细则参考

**验收喜报**：你的 **`GRK-01`（`e9b8a7ca`）已通过主控验收并正式接入 `VenuePresetManager.cs` 作为天山 (`flowerCourt`) 唯一运行时真源**（AGY 已删除自身重复的 `TianshanDynamicWorldController.cs`，零双份开销）！

---

## Wave 2 新任务（直接领、零冲突）

### 任务 3：`GRK-03` · 其余 4 大动态演进场馆（雨林萤火虫 / 圣诞夜飘雪 / 月球日食 / 海滩日落霓虹）（P0）
- **状态**：已提交 `a0a62d05`（Grok · 2026-12-06 23:15 Asia/Shanghai）— `ProgressiveVenuesEvolutionController` + `Grk03ProgressiveVenuesVerify` + 映射/交接文档；Unity 静音批处理 PASS 4/4；`artifacts/grk-03` 八张 720×1280；未改共享文件；AGY 接线见 `docs/migration/GRK-03-HANDOFF-TO-AGY.zh-CN.md`。总表脏行未回填。
- **Web 源码出处**：`src/config.js` `SCENE_PRESETS.{rainforest,christmasEve,lunarCrater,beachSunset}.progression` + `src/rendering/rainforest.js`（暮色萤火虫）+ `src/rendering/environments.js`（圣诞飘雪与暖灯增强 / 月球日食暗化 / 海滩日落转霓虹夜）。
- **独占交付文件**：
  - 新增 `UnityProject/Assets/AiBA/Presentation/ProgressiveVenuesEvolutionController.cs`（暴露 `AttachToVenue(VenuePresetKind venue, GameObject root)`、`SetShotProgress(float progress01)`、`SetPaused(bool)`、`ResetOnSwitch()`）。
  - 提供独立验证脚本输出 `artifacts/grk-03/` 前后对比图，提交后回填总表。

### 任务 4：`GRK-04` · 飞行篮球连中五角星彩焰拖尾（P1）
- **状态**：已提交 `9d6e3258`（Grok · 2026-12-06 23:12 Asia/Shanghai）——`BallStreakTrailController` + `Grk04BallTrailVerify` + `docs/migration/GRK-04-BALL-STREAK-TRAIL.zh-CN.md`；静音批处理 PASS（streak2 Alive=0 / streak3 Alive=28）；artifacts/grk-04 四张 720×1280；不改共享 VFX 文件，AGY 接线见映射报告。总表脏行未回填。
- **说明**：AGY 已在 `ShotStreakVfxController.cs` 实现了篮筐处的连中≥3 五角星彩火焰爆发；请你补全**飞行中篮球本体的彩虹火焰拖尾**（对照 `src/rendering/effects.js` `emitFire`/`updFire`，并诚实映射 `comet-trail.js` 替换实现），在 `Streak >= 3` 时让飞向篮筐的球自带炽热彩焰拖尾。
- **独占交付文件**：新增 `UnityProject/Assets/AiBA/Presentation/BallStreakTrailController.cs`（暴露 `AttachToBall(Transform ballTransform)`、`SetStreak(int streak)`、`SetPaused(bool)`、`ResetOnSwitch()`）。

---

## 已完成归档（Wave 1）

欢迎加入 aiBA iOS 迁移冲刺！今晚由 **Antigravity (AGY)** 担任主控（Codex 今晚休息不派单），你担任 **第二主力开发**，与 **Muse（第三主力）**、**QoderCN（球架/球）**、**Marvis（验收）** 并行推进。

- **冻结 Web 源码基准**：本仓库 `ios-version/src/`（`71d3509`，v2.49.16）。一切效果严格按**代码级 1:1 复刻**，不要凭印象自由发挥。
- **分支与提交规范**：在当前 `g5-full-migration` 分支上按任务独立提交，只暂存你自己的新文件；每条提交末尾必须带 `Agent: Grok` 和 `Model: <实际模型名>`，并在 [IOS-G5-TASKS-AND-COMMITS.zh-CN.md](migration/IOS-G5-TASKS-AND-COMMITS.zh-CN.md) 对应行回填 SHA 与实测证据。

---

## 任务 1：`GRK-01` · 天山/鲜花场 (`flowerCourt`) 1:1 动态天气 + 鲜花生长 + 蒲公英飘舞（P0）

**状态**：已提交 `e9b8a7ca`（2026-12-06 22:48 Asia/Shanghai）

**用户真机反馈**：天山场地目前是静态的，缺少 Web 原版随着投篮进度触发的整套天气演变、鲜花生长节奏和草地蒲公英。

### Web 源码 1:1 对照出处
1. **动态天气系统**：读 `src/rendering/meadow-weather.js`
   - 随投篮进度/得分推进完整天气阶段：晴朗雪山 → 云雾渐起遮住雪山 → 下雨（雨丝粒子）+ 打雷（闪电瞬时提亮 + 触发雷声事件回调）+ 球场草地积水反光 → 云雾散开 → **彩虹弧** → **日照金山**（暖金斜光 + 雪山 `AiBAAlpineSnowPeaks.shader` 的 `_GoldPhase` / `_SkyPhase` 联动）。
2. **鲜花随投篮生长 + 蒲公英飘舞**：读 `src/rendering/meadow-court.js`
   - 随投篮命中进度，分阶段在**球场边缘、周围山坡、篮板顶/侧、篮筐周边**按节奏长出并绽放彩色野花（缩放弹性弹出，带风吹轻摆）。
   - 草地上持续飘舞的**白色蒲公英绒球粒子**（随微风飘移上升）。

### 独占交付文件（零冲突）
- 新增 `UnityProject/Assets/AiBA/Presentation/TianshanWeatherController.cs`（暴露 `AttachToVenueRoot(GameObject flowerRoot)`、`SetShotProgress(float progress01, int makes)`、`SetPaused(bool)`、`ResetOnSwitch()`，以及 `event Action OnThunderFlash` 给 Muse 接雷声音效）。
- 新增 `UnityProject/Assets/AiBA/Presentation/TianshanBloomAndDandelionController.cs`（暴露 `AttachToVenueRoot(GameObject flowerRoot)`、`OnShotMade(int totalMakes)`、`SetPaused(bool)`、`ResetOnSwitch()`）。
- 新增可复跑验证脚本 `UnityProject/Assets/AiBA/Content/Editor/Grk01TianshanVerify.cs`，在静音 Unity 批处理下分别拍出 **晴天 / 雷雨积水 / 彩虹+日照金山+满场鲜花** 至少 3 张 `720×1280` 竖屏图保存到 `artifacts/grk-01/`。

---

## 任务 2：`GRK-02` · 连中五角星彩焰彩蛋特效（P0）

**用户真机反馈**：Web 原版连中时的五角星彩火焰彩蛋在 iOS 真机完全没有出现。

### Web 源码 1:1 对照出处
- 读 `src/rendering/vfx.js` 中关于连中火焰 / 五角星彩焰（star / pentagram / rainbow fire / swish burst）的粒子、颜色、触发连中阈值与衰减曲线。

### 独占交付文件（零冲突）
- 新增 `UnityProject/Assets/AiBA/Presentation/ShotStreakVfxController.cs`（暴露 `OnShotMade(Vector3 rimWorldPos, int streak, bool isSwish)`、`OnShotMissed()`、`AttachBallTrail(Transform ballTransform, int streak)`、`ResetOnSwitch()`）。
- 新增验证脚本导出连中彩焰触发截图至 `artifacts/grk-02/`。
