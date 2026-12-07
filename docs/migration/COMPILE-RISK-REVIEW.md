# 静态编译风险复核 — 大包 C 第 1 小时（TT-03 / TT-04 / TT-05 / TT-06 / TT-07 / TT-11）

- 日期：2026-12-07（Asia/Shanghai）
- 复核人：tt（子 agent，只读分析，未改任何文件，未提交）
- 复核对象：Mac 最新版 14 个文件（以 Mac 版为准），共 5,814 行
- 方法：逐文件列出全部外部引用 → 从 Mac 取回定义所在文件 → 核对成员存在、拼写、签名（参数/返回值/静态与否）、命名空间、asmdef 引用图
- 定义文件取回：26 个（`compile-review/defs/`），另加 6 个 asmdef；目标文件在 `compile-review/mac/`
- **结论先行：确定编译错 0 个。14 个文件引用的全部外部类型与成员均已取回定义文件逐项核实，无缺失、无拼写错、无签名不匹配、无 asmdef 越界、无 UnityEditor 引用、无 `#if` 指令。**
- **但这不是“编译通过”**：静态复核只能排除引用层面的错误；整程序集编译与 EditMode Check 执行仍需 Mac 上 Unity 确认（见 §2）。

## 0. 已知的已修问题（按任务要求，不重报）

- `TakeOverShotFeedback` 重名（AGY 已修）：V3 `:110` 属性 `TakeOverShotFeedback => takeOverShotFeedback` 与 `:407` 方法 `SetTakeOverShotFeedback(bool)` 各一处，无重名。另核实：`TrainingGymAudioHaptics.cs`（Mac 现版 12,825 字节，2026-12-07 10:33 改过）`:322` 起 `TriggerHaptic` 内仍有 `if (AiBAIosHapticsEngine.IsTakeOverActive) return;`（约 `:326`，附 TT-11 注释），订阅仍在 `:158–159`。
- `DefaultOpponentRating`（tt 已补 `= 95`）：`PercentBattleOpponentRules.cs:36` 存在，`public const int DefaultOpponentRating = 95`。但见 §2.3：Mac 版控制器实际用的是字面量 90。
- `PassArcHeightMeters` 重名（tt 已改名）：`PanoramicCallForBallRules.cs` 常量 `:137`（0.32）与方法 `PassArcHeightForThrow(double)`（`:199`，原 `:199` 方法已改名）无重名；规则内调用 `:256`（`PassPosition`）与 Check `:148–150` 已同步改名。
- `CatchHeightMeters` 1.30→1.48：`PanoramicCallForBallRules.cs:148` 为 1.48；Check 5 处断言（弧顶 `(0,1.48,0.20)`、左底角 `(-7.4421,1.48,-6.0878)`、中途高度 1.685m）与规则一致。
- `BracketCheck` 的 `using Random` 别名 + `Standings.Count`：Mac 版 Check `:25` 为 `using Random = System.Random;`，`:178` `bracket.Standings.Count`、`:195` `bracket.Notices.Count` 均合法（`IReadOnlyList<T>.Count`）。

## 1. 确定编译错（①档）

**无。0 个。**

逐文件核查结果见 §3；每个外部引用都已定位到 Mac 上的定义文件并核对了行号。

## 2. 存疑（②档）——无法从 VM 定论，需 Mac 上确认

### 2.1 整程序集编译未验证（最重要的一项）

- 本次只核实了 14 个目标文件自身的引用。`AiBA.Gameplay` / `AiBA.Presentation` / `AiBA.Tests.Integration.Editor` 三个程序集里**其他既有文件**若有编译错，程序集整体仍失败，目标文件也编不过。
- 怎么确认（Codex/AGY 在 Mac 上，二选一）：
  1. 打开 Unity 工程，等编译完成，看 Console 有无错误；或
  2. `Unity -batchmode -quit -projectPath <工程> -executeMethod <已有编译入口>`（若有）跑一次批处理编译，看 EXIT 码。
- 通过标准：Console 0 错误，且 14 个文件无 CS 错误。

### 2.2 四个 Check 的 `Run()` 只能在 Mac 编辑器里跑

- 四个 Check 均为静态 `Run()` + `Require`（无 NUnit `[Test]`），编译通过 ≠ 执行通过。以下运行时断言我只做了静态值核对，执行仍需 Mac 上跑：
  - `V3Check`：表计数已静态核对（pools 36、fixed lines 24、beds 8、core clips 12，见 §3.1）；但 `CreateEngine()` 在 EditMode 下 `AddComponent` + `Awake()`（`FindObjectsByType<AudioListener>`、`CreateSource`）与 `LoadClip`（`Resources.Load`）的行为需编辑器实跑。
  - `BracketCheck`：55 个本地化键的值已静态核对（`venue.indoor` = “室内经典”/`Classic indoor`，`contest.champion` = “aiBA 冠军诞生！” / `CYBER COURT CHAMPION`，均在 `AiBALocalization.cs:49/:77`）；锦标赛流程分支（淘汰/平局/马拉松）需实跑。
  - `PanoCheck`：数值断言已静态验算（`PassFlightSeconds(2.3505) ≈ 0.4058`，`PassPosition` 中点 `y = 1.365 + 0.32`，左底角 catch `(-7.4421, 1.48, -6.0878)` 均与规则代码一致）；`ClassicRackRush` 驱动门（`ServePanoramicBall` / station lock）需实跑。
  - `HapticsCheck`：节流时间窗已静态验算（rim 200→200.13s = 0.13s > 0.12s；impact 200.13→200.23s = 0.10s > 0.09s）；`IosHapticsBridge.TriggerCount` 的编辑器无操作记录需实跑。
- 怎么确认：Mac 编辑器里依次调用四个 `Run()`（或项目已有的 Check 入口），看 `Debug.Log` 的 PASS 行与有无 `InvalidOperationException`。

### 2.3 `OpponentRating` 默认值：Mac 版 90 vs 规则核 95（行为差异，非编译错）

- Mac 版 `PercentBattleOpponentVisualController.cs:70` 为 `public int OpponentRating { get; private set; } = 90;`（28,870 字节）；VM 副本为 `= PercentBattleOpponentRules.DefaultOpponentRating;`（28,916 字节）。其余 13 个文件与 VM 副本逐字节一致。
- Mac 上有人把引用改成了字面量 90（应为 CS0117 的绕过写法，现规则核已有 `DefaultOpponentRating = 95`）。两版都编译通过，但行为不同：`aiProb(90) = 0.46`，`aiProb(95) = 0.56`（`AiProbability` 公式，`OppRules.cs`）。
- 建议：Codex/AGY 定夺——统一用规则核常量 95（Durant，控制器默认 `opponentLegendId = "durant"`，`ResolveLegend` 会用 `legend.Rating` 覆盖字段初始值；初始值只在 `Awake` 前可见），或明确保留 90 并把规则核默认值同步改成 90。**不要两边各写一个数。**

### 2.4 `TrainingGymAudioHaptics.cs` 10:33 改过（12,086 → 12,825 字节）

- 本次取回的现版已核实：TT-11 接管门仍在（`:322` 起 `TriggerHaptic`，门约 `:326`），订阅仍在 `:158–159`（`SnapshotPublished` / `NoticePublished`），退订 `:137–138`。
- 14 个目标文件本身**不直接引用** `TrainingGymAudioHaptics` 的任何成员（TT-11 引擎只读共享的 PlayerPrefs key `aiba_ios_audio_muted`；V3 只在注释里提到它），所以该文件的改动不影响本次 14 个文件的编译。改动内容本身不在本次复核范围内。

### 2.5 未核实（按任务要求明示）

- `RackRushSession` 已从 `Gameplay/` 移至 `Bootstrap/`（文件位置变了，命名空间仍是 `AiBA.Bootstrap`，`Session.cs:6`）——本次 14 个文件引用它的方式（`driver.Session` 属性 + `using AiBA.Bootstrap`）不受影响，已核实。
- 以下引用只在注释/字符串里出现，不参与编译：`OppRules.cs` 注释提到的 `IndoorBallFlight`、`ThreePointSpots.FlightSecondsFor` 的 1.10 系数说明；各文件头注释的 Web 源码路径。
- `V3.cs` 的 `using AiBA.Runtime;` 未实际使用（V3 未引用任何 Runtime 类型），`WarmupController.cs` 的 `using AiBA.Contracts;` 未实际使用——多余 using 不报错，仅作记录。

## 3. 已确认无问题（③档）——抽查过的引用列表

### 3.1 TT-03 — `AiBAVenueAudioEngineV3.cs` + `AiBAVenueAudioEngineV3Check.cs`

已核实（定义文件：行号）：

- `VenuePresetKind` 枚举：`VenuePresetManager.cs:7`，15 个值；V3/V3Check 用到的 11 个（Indoor / Theater90s / FlowerCourt / WalkingCastle / Rainforest / MedCliff / ShonanCoast / BeachSunset / RainyCourt / LunarCrater / ChristmasEve）全部存在。
- `VenuePresetManager.ActiveVenue`：`VenueManager.cs:44`，`public VenuePresetKind ActiveVenue { get; private set; }`；V3 `CurrentVenue()` / `SyncVenue()` 调用合法。`VenuePresetManager` 命名空间 `AiBA.Presentation`（`:5`），V3 同命名空间，无需 using。
- `VenueAudioProfile.ForVenue(VenuePresetKind)` → `VenueAudioSpec`：`VenueProfile.cs:59`；字段 `UsesChainNetSfx`（`:24`）、`SuppressAmbientInVacuum`（`:25`）、`CoreAudioResources`（`:43`，12 项）均存在。
- `TrainingGymRackRushDriver`（`AiBA.Bootstrap`，`Driver.cs:17`）：`FindFirstObjectByType<T>()`（Unity 6000 API）、`.Session`（`:48`）存在；V3 的 `SnapshotPublished += HandleSnapshot` / `NoticePublished += HandleNotice` 与 `Session.cs:35–36` 的 `event Action<RackRushSnapshot>` / `event Action<RackRushNotice>` 签名一致（`HandleSnapshot(RackRushSnapshot)`、`:407` 起 `HandleNotice(RackRushNotice)`）。
- `RackRushEvent.BallReleased / BallReady / ShotResolved`：`Messages.cs:15–18`（`Unspecified, BallReleased, ShotResolved, BallReady, LevelEnded, RunEnded`）；`notice.made`（`:62`）存在。
- 私有静态表全在 V3 文件内自包含：`CommentaryPools`（36 项，已数过）、`FixedLines`（24 项）、`PregameCountdownClips`（6 项）、`VenueBeds`（8  venue）；`pair.Key` / `pair.Value` 为 `KeyValuePair<string, float>` / 字典枚举的标准成员。
- UnityEngine API：`AudioSource`（`.clip/.volume/.pitch/.panStereo/.time/.loop/.mute/.isPlaying/.Play()/.Stop()/.PlayOneShot()/.GetComponent<AudioLowPassFilter>()`）、`AudioClip.length`、`AudioListener`、`AudioLowPassFilter.cutoffFrequency`、`Resources.Load<AudioClip>`、`FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None)`（Unity 2023.1+）、`FindFirstObjectByType<T>`、`Camera.main`、`PlayerPrefs.GetInt/SetInt/Save`、`Application.isBatchMode`、`Time.time / .unscaledDeltaTime`、`Mathf.*`、`UnityEngine.Random.Range/value`（已用 `UnityEngine.` 限定，避免与 `System.Random` 冲突）、`StartCoroutine(IEnumerator)` + `WaitForSeconds` + `yield return`。`OnEnable() => TrySubscribe();` 直接调用 `OnDisable()` 均为合法 C#。
- `TakeOverShotFeedback` 属性（`:110`）与 `SetTakeOverShotFeedback(bool)`（`:407`）无重名（AGY 已修）。
- V3Check：反射取私有成员——`GetField(name, NonPublic|Static)` 取 `PauseDuckLevel` / `PauseDuckRampSeconds` / `BedFadeSeconds` / `ResourceRoot` / `MutePrefKey`（均为 `private const`，`GetRawConstantValue()` 拆箱 `(float)` / `(string)` 类型正确）、`CommentaryPools` / `FixedLines` / `PregameCountdownClips` / `VenueBeds`（类型转换 `Dictionary<string, string[]>` / `string[]` / `Dictionary<VenuePresetKind, KeyValuePair<string, float>[]>` 与定义一致）；`GetMethod("VoiceSpaceFor"/"RoleForClip"/"SurfaceFor", NonPublic|Static)` 均存在且为私有静态；`SurfaceField` 取 `CourtSurface` 的公开字段 `FootClip` / `BallClip`（V3 内嵌私有 struct，字段为 public）；`GetInstanceField<T>` 取 `pauseDuck` / `crowdHeat` / `finalRun` / `bedTargets` / `lastVariant` / `clipCache`（类型与定义一致）；`engine.MissingClipNames.Contains(...)` 依赖 `using System.Linq;`（`IReadOnlyCollection<string>` 本身无 `Contains`，已正确引入 LINQ）；`new GameObject` + `AddComponent<AiBAVenueAudioEngineV3>()` + `UnityEngine.Object.DestroyImmediate` 合法；`Func<bool>`  lambda 传参合法。

### 3.2 TT-04 — `ThreePointTournamentBracket.cs` + `ThreePointTournamentBracketCheck.cs`

已核实：

- 仅用 `System` + `System.Collections.Generic`，无 UnityEngine（符合 `noEngineReferences`）。`GameModeKind.ThreePointContest`（`GameModeRules.cs`，Gameplay 程序集内）存在。
- `Random`（`System.Random`）：`new Random(unchecked((int)seed))`、`.Next(int)`、`.NextDouble()` 签名正确。
- `TournamentRoundResult` 构造器内引用的 `ThreePointTournamentBracket.MaxScore / TotalBalls / DeepBallCount` 为同类常量，前向引用合法。
- `Finalist` 属性的 `default` 字面量用于 readonly struct 合法（C# 7.1+，Unity 6000 支持）。
- BracketCheck：`using Random = System.Random;`（Mac 修正版）；`bracket.Standings.Count` / `bracket.Notices.Count`（`IReadOnlyList<T>.Count`）；`config.Sequence.Length`（`TournamentShotSpec[]`）；`new TournamentEntrant("curry", true, 88)`（int→double 隐式转换）；`new TournamentRoundResult(..., null, null)`（`int[]` 参数传 null 合法）；`NoticePublished += _ => published++;`（`Action<TournamentNotice>` 丢弃参数合法）；`RequireThrows<T>(Action, string) where T : Exception` 合法。
- `AiBALocalization`（`Localization.cs`，Runtime）：`Current`（`:92`）、`SetLanguage(AiBALanguage)`（`:106`）、`ToggleLanguage()`（`:113`）、`T(string)`（`:118`）；`AiBALanguage.ZhCN / EnUS`（`:6–9`）；表内 61 个键（55 + TT-06 的 6 个 `practice.*`），Check 验证的 55 个键及断言值（`venue.indoor` / `contest.champion` 中英文）均与表一致。

### 3.3 TT-05 — `PercentBattleOpponentRules.cs` + `PercentBattleOpponentVisualController.cs`

已核实：

- Rules：仅用 `System` + `AiBA.Contracts`。`ShotDifficulty`（`IndoorShotLauncher.cs:8`，`Normal/Easy/Hard`）；`CourtPoint`（`Messages.cs:21`，公开 double 字段 x/y/z）；`PercentBattleSpots.Get(int)`（`GameModeRules.cs:56`，含取模钳制）返回 `BattleSpotSpec`（`:17`，字段 `Index/Label/Points/IsDeep/IsSuper/IdealPower/Origin` 全部存在）；`ShotRandom`（`ShotRandom.cs`，`Roll()` / `Gaussian()` / 构造器 `(uint)`）；`switch` 表达式、`new (int, double)[8]` 元组数组、`List<(int, double)>`（全限定名，无 using 冲突）、`Array.Sort` 比较器 lambda 均合法。`internal static Clamp` 仅本类内使用。
- Controller：`TrainingGymRackRushDriver`（Bootstrap）：`FindFirstObjectByType<T>`、`.Session`、`.IsInMenu`（`Driver.cs:54`）、`.IsGameplayPaused`（`:56`）、`.Difficulty`（`:53`，`ShotDifficulty`）。
- `RackRushSession`（Bootstrap，`Session.cs`）：`.Mode`（`:38`）、`.AcceptsInput`（`:64`）、`.ActiveSpotIndex`（`:40`）、`.OpponentVisualDriven` get/set（`:52`）、`.LevelScore`（`:83`）、`.OpponentScore`（`:49`）、`.SuperChanceOpen`（`:55`）、`.TryClaimOpponentSuperChance()`（`:53`）、`.ReportOpponentShotResult(int, bool)`（`:54`）。
- `TrainingGymShooterAnimator`（Runtime，`TrainingGymShooterAnimator.cs:12`，`MonoBehaviour`）：`.gameObject` / `.transform` 为继承成员；`Instantiate(gameObject)` 合法。
- `AvatarBodyProfile`（Runtime，`BodyProfile.cs:17`）：`targetHeightMeters`（`:20`，public float）、`heldBall`（`:30`，public Transform，可读写）。
- `AvatarShotMotionController`（Runtime，`ShotMotion.cs:42`）：`ResetPoseBlend()`（`:130`）；`EvaluatePhase(AvatarShotPhase, float, Vector3, Quaternion, bool = true, float = 1f)`（`:136`），控制器 6 参调用（`false, blend`）与签名一致；`AvatarShotPhase.Catch/Charge/FollowThrough/Land`（`:7–15`）全部存在。
- `LegendRosterCatalog`（Gameplay，`Roster.cs:75`）：`ClassicProcedural17`（`:77`）、`CoverStars5`（`:98`）；`LegendRosterSpec` 字段 `Id/DisplayName/Rating/HeightMeters/ShotProfile`（`:24–39`）；`LegendShotProfile.Speed/Arc`（`:8–10`）。
- `TrainingGymConfig.HoopCenter`（`GymConfig.cs:41`，`static readonly Vector3`）；`BasketballFactory.Apply(GameObject)`（`:33`）、`VisualDiameter`（`:15`，const float）；`GameModeKind.PercentBattle`；`DateTime.UtcNow.Ticks & 0xffffffff` 转 `(uint)` 显式转换合法；`Mathf.Exp/Max/Clamp01/Sin/PI/Rad2Deg`、`Vector3.Cross/Lerp/Distance`、`Quaternion.LookRotation`、`Transform.SetPositionAndRotation`、`DestroyImmediate`、`[DisallowMultipleComponent]` / `[SerializeField]` 均合法。
- Mac 版与 VM 版唯一差异：`:70` `OpponentRating = 90` 字面量（见 §2.3）。

### 3.4 TT-06 — `PracticeWarmupRules.cs` + `PracticeWarmupFlowController.cs`

已核实：

- Rules：仅用 `System`；`string.Format`、纯常量 + 静态方法，无外部引用。
- Controller：`driver.Session` / `.IsInMenu` / `.IsGameplayPaused` / `.QuitToMenu()`（`Driver.cs:182`）/ `.SelectMode(GameModeKind)`（`:64`）/ `.StartInteractiveRun()`（`:164`）/ `.RetryInteractiveRun()`（`:166`）；`session.Mode` / `.Current.runId`（`RackRushSnapshot.runId`，`Messages.cs:40`，long）/ `.Attempts`（`Session.cs:81`）/ `.Makes`（`:82`）/ `.BallInFlight`（`:75`）/ `.Charging`（`:67`）/ `.ReleasePending`（`:73`）/ `.Leave()`（`:129`）；`PracticeWarmupRules` 全部常量与方法（`TotalBalls/GoodFeelThreshold/TitleKey/TitleFormatZh/NoteGoodKey/NoteRhythmKey/StartMatchKey/StartMatchZh/RetryKey/RetryZh/GuidanceKey/GuidanceZh/TimerZh/IsComplete`）；`AiBALocalization.T(string)`；`PhoneMenu.Scale(Rect)/Gold/Fill(Rect,Color)/Panel/ButtonStyle(float)/Button(Rect,string,GUIStyle,bool)`（`HudPlaceholder.cs:9` 起 `internal static class PhoneMenu`，同程序集 Presentation 内可见；`Button` 内部调的 `AiBAGlassUiKit.DrawGlassButton(Rect, string, int, bool = false, bool = false)`（`AiBAGlassUiKit.cs:46`）签名一致）；`WarmupPanel?` 可空 struct 与 `.HasValue` / `.Value`；`GUIStyle` 嵌套对象初始化器 `normal = { textColor = ... }` 合法；`OnGUI()` / `Screen.safeArea` / `Screen.height` 合法。

### 3.5 TT-07 — `PanoramicCallForBallRules.cs` + `PanoramicCallForBallController.cs` + `PanoramicCallForBallCheck.cs`

已核实：

- Rules：仅用 `System` + `AiBA.Contracts`（`CourtPoint`）。`PassArcHeightMeters` 常量（0.32）与 `PassArcHeightForThrow(double)` 方法无重名；`CatchHeightMeters = 1.48`；`CallForBallHold`（`Update(long,bool,bool)` / `Progress01` / `Reset()`）、`SettleTimer`（`Step(double,bool)` / `IsSettled` / `StillSeconds`）、`PanoramicBodyFrame`（11 参构造器 / `Empty`）全部自包含。
- Controller：`TrainingGymShooterAnimator` / `AvatarBodyProfile.heldBall`（同 §3.3）；`VisionGuideController`（Presentation，`VisionGuide.cs:65`，`public VisionStateModel Model { get; }`）；`VisionStateModel`（Runtime，`VisionModel.cs:52`，`State`（`:54`）、`LatestSkeleton`（`:60`，`Vector2[]`））；`VisionSessionState.TrackingActive`（`VisionModel.cs:17–25`，`Off/PermissionDenied/Initializing/Calibrating/TrackingActive/TrackingLost/TouchFallback`）。
- `session.Panoramic.CurrentAngleRad`：`Session.cs:43` `Panoramic => match.Panoramic` → `PanoramicArcController`（`PanoArc.cs:12`），`CurrentAngleRad`（`:34`）、`SetSimulatedAngleDeg(double)`（`:84`）；`session.PanoramicCallForBallDriven` get/set（`Session.cs:69`）、`.PanoramicStationLocked` get/set（`:70`）、`.ServePanoramicBall()`（`:71`）、`.CurrentShooterOrigin`（`:42`）；`Func<PanoramicBodyFrame>`；`Time.realtimeSinceStartup`；`Transform.Rotate(float, float, float)`；内嵌 `VisionSkeletonIndices`（`IsComplete` / `Unmapped` / 7 个 int 字段）自包含。
- Check：`ClassicRackRush` 构造器 `(RackRushShotSettings, ShotDifficulty, uint, GameModeKind)`（`Classic.cs:242`）；`RackRushShotSettings(CourtPoint, double, double, double, double)`（`:15`）；`RackRushCommand` 对象初始化器（字段 `runId/sequence/tick/kind`，`Messages.cs:29–34`）；`RackRushInput.Start/BeginCharge/Release`（`:5–8`）；`match.TryApply`（`:314`）/ `.Tick`（`:145`）/ `.Advance()`（`:355`）/ `.HasHeldBall` / `.ReleasePending` / `.BallInFlight` / `.PanoramicCallForBallDriven` / `.PanoramicStationLocked` / `.ServePanoramicBall()`（`:589`）；`new RackRushSession(...)`（`Session.cs:19`）与 `session.TryApply`（`:101`）；`new CourtPoint { y = 2.6, z = -.96 }`（公开字段初始化器）；`2024` int→uint 隐式转换合法。

### 3.6 TT-11 — `AiBAIosHapticsRules.cs` + `AiBAIosHapticsEngine.cs` + `AiBAIosHapticsCheck.cs`

已核实：

- Rules：仅用 `System`。`ClassicRackRush.TicksPerSecond`（`Classic.cs:79`，`public const int`，同程序集）；`double.IsFinite`（.NET Standard 2.1 / Unity 6000 可用）；`HapticPulse` / `HapticPattern`（`Pulses` / `GapMilliseconds` / `PulseCount`）自包含。
- Engine：`liveDriver.Session.SnapshotPublished += HandleSnapshot`（`Action<RackRushSnapshot>`，`HandleSnapshot(RackRushSnapshot)` 签名一致）、`NoticePublished += HandleNotice`（`Action<RackRushNotice>`）；`snapshot.runId` / `snapshot.phase`（`RackRushSnapshot`，`Messages.cs:38–50`）；`RackRushPhase.Charging`（`:10–13`，`Ready/Charging/Flight/WaitingForBall/BetweenLevels/Finished`）；`RackRushEvent.BallReleased/ShotResolved/LevelEnded/RunEnded`（`:15–18`）；`notice.runId/kind/made`；`session.Charge01`（`Session.cs:76`）/ `.CurrentIdealPower`（`:77`）/ `.CurrentSweetZone`（`:78`）/ `.CurrentStreak`（`:57`）/ `.Current.remainingTicks`（`RackRushSnapshot.remainingTicks`，`:43`）；`IosHapticsBridge.Enabled` get/set（`HapticsBridge.cs:26`）/ `.Trigger(HapticCueKind)`（`:30`）；`HapticCueKind.SweetSpotTick/ReleaseSnap/SwishSuccess/RimClang/BuzzerRumble`（`:6–12`，另有未用的 `HeroCelebration`）；`Application.isBatchMode` / `.isPlaying`；`PlayerPrefs.GetInt(string, int)`；`bool? ?? bool` 空合运算符类型正确；`Start/OnEnable/OnDisable/OnDestroy/Update` 生命周期签名正确。
- Check：`AiBAIosHapticsRules` 全部常量/方法；`AiBAIosHapticsEngine.IsTakeOverActive`（静态）/ `TestNowSeconds`（`float?`，赋 `100f` 隐式转换）/ `MutedOverride/PausedOverride/InMenuOverride`（`bool?`，赋 `true` 隐式转换）/ `OnRelease()` / `OnShotResolved(bool,int,bool)` / `OnRimImpact(double)` / `OnRunEnded(bool)` / `OnHeroShot()` / `TryEnterSweetZone(double,double,double)`（int 实参隐式转 double）/ `OnSweetZoneEntered()` / `PlayDueSteps(float)` / `LastTier` / `LastBlockedReason` / `LastImpactMilliseconds`；`IosHapticsBridge.TriggerCount` / `.LastCue` / `.Enabled`；反射取私有 `Update`（`BindingFlags.NonPublic | Instance`）并 `Invoke(engine, null)` 合法。

### 3.7 asmdef 引用图（已取回 6 个 asmdef 核实）

| 程序集 | 引用 | 目标文件使用的命名空间 | 结论 |
|---|---|---|---|
| `AiBA.Gameplay` | `AiBA.Contracts`，`noEngineReferences: true` | 5 个 Rules：`System` + `AiBA.Contracts` + 同程序集类型 | 无越界，无 UnityEngine |
| `AiBA.Presentation` | Contracts / Gameplay / Runtime / Bootstrap | 4 个控制器 + V3：`System`、`AiBA.Bootstrap`、`AiBA.Contracts`、`AiBA.Gameplay`、`AiBA.Runtime`、`UnityEngine` | 全部在引用内 |
| `AiBA.Tests.Integration.Editor` | Contracts / Bootstrap / Runtime / Gameplay / Presentation，仅 Editor | 4 个 Check：上述命名空间 + `System.Reflection` / `System.Linq` | 全部在引用内 |
| `AiBA.Runtime` | Contracts | 被引用的 Runtime 类型（Factory / 动作控制器 / 桥 / 本地化 / 视野模型） | 与引用一致 |
| `AiBA.Bootstrap` | Contracts / Gameplay / Runtime | `TrainingGymRackRushDriver` | 与引用一致 |

另：14 个文件 **0 处 `UnityEditor` 引用，0 条 `#if` 指令**（`grep -c` 全 0）；`RackRushSession` 命名空间为 `AiBA.Bootstrap`（`Session.cs:6`，与其移至 `Bootstrap/` 后的位置一致）；`ClassicRackRush` 等为 `AiBA.Gameplay`；`VenuePresetKind` / `VenuePresetManager` / `PhoneMenu` / `VisionGuideController` 为 `AiBA.Presentation`；`TrainingGymConfig` 等为 `AiBA.Runtime`。

## 4. 给 Codex / AGY 的确认清单（Mac 上）

1. Unity 打开工程，Console 0 错误（§2.1）。
2. 编辑器里跑四个 `Run()`：`AiBAVenueAudioEngineV3Check`、`ThreePointTournamentBracketCheck`、`PanoramicCallForBallCheck`、`AiBAIosHapticsCheck`，四行 PASS（§2.2）。
3. 定夺 `OpponentRating` 默认值 90 vs 95（§2.3），统一一处。
4. 以上三项通过后，本次 14 个文件即具备进入 Hour 2 接线的前提；此前不要声称编译通过。

## 附录：复核工作底稿

- VM 工作目录：`~/workspace/aiba-tt-wave2/compile-review/`（`mac/` = 14 个目标文件，`defs/` = 26 个定义文件 + 6 个 asmdef）。
- 取回的定义文件（Mac 路径均为 `ios-version/UnityProject/Assets/AiBA/...`）：`Bootstrap/TrainingGymRackRushDriver.cs`、`Bootstrap/RackRushSession.cs`（已移至 Bootstrap/）、`Gameplay/ClassicRackRush.cs`、`Gameplay/GameModeRules.cs`、`Gameplay/ShotRandom.cs`、`Gameplay/IndoorShotLauncher.cs`（含 `ShotDifficulty`）、`Gameplay/IndoorBallFlight.cs`、`Gameplay/CourtPhysicsModifiers.cs`（含 `VenuePhysicsProfile`）、`Gameplay/LegendRosterCatalog.cs`、`Gameplay/PanoramicArcController.cs`、`Runtime/BasketballFactory.cs`、`Runtime/AvatarShotMotionController.cs`、`Runtime/TrainingGymShooterAnimator.cs`、`Runtime/AvatarBodyProfile.cs`、`Runtime/IosHapticsBridge.cs`、`Runtime/AiBALocalization.cs`、`Runtime/TrainingGymConfig.cs`、`Runtime/VisionStateModel.cs`、`Presentation/TrainingGymAudioHaptics.cs`（现版 12,825 字节）、`Presentation/VenueAudioProfile.cs`、`Presentation/VenuePresetManager.cs`（258,171 字节，含 `VenuePresetKind`）、`Presentation/TrainingGymHudPlaceholder.cs`（含 `PhoneMenu`）、`Presentation/VisionGuideController.cs`、`Presentation/AiBAGlassUiKit.cs`、`Contracts/RackRushMessages.cs`、`Contracts/ContractVersion.cs`。
- 14 个目标文件字节数与父 agent 记录一致，唯 `PercentBattleOpponentVisualController.cs` 为 28,870 字节（父记录 28,916），差异即 §2.3 的字面量 90。
