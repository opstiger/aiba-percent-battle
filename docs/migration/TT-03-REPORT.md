# TT-03 完成报告 · Web 音频引擎 v3 补齐

- 任务：TT-03（Wave 2，P0）· Web 音频引擎 v3 补齐
- 执行：Muse (tt) / Muse Spark，2026-12-06 23:09–23:40 CST
- 授权：虎哥 2026-12-06 23:07 明确授权——分配给 tt 且目前没人做的待办，动手写代码
- 审计对照：1:1 迁移审计 F08 / F09 / F11（`docs/migration/AIBA-1TO1-MIGRATION-AUDIT.zh-CN.md`）

## 1. 交付物

### 新文件（已落盘 Mac，复核通过）

| 文件 | 字节 | md5（取回副本实测） |
|---|---|---|
| `UnityProject/Assets/AiBA/Presentation/AiBAVenueAudioEngineV3.cs` | 44,396 | `d4757654c845ab84825dd7f3c0479c76` |
| `UnityProject/Assets/AiBA/Presentation/AiBAVenueAudioEngineV3.cs.meta` | 60 | GUID `3f732611c9e44c05853f8dcaa447a283`（VM 生成唯一，照 `PlayerArcPowerMeter.cs.meta` 格式） |

复核：取回副本与写入一致；语法自查通过——`{}` 232/232、`()` 357/357、`[]` 107/107 全部配平；命名空间 `AiBA.Presentation` 与同目录一致；引用的 Unity API 与成员均以 `TrainingGymAudioHaptics.cs` / `VenueAudioProfile.cs` / `VenuePresetManager.cs` 实测为准（`RackRushSession.SnapshotPublished / NoticePublished`、`RackRushNotice.kind / .made`、`RackRushEvent.*`、`VenuePresetManager.ActiveVenue`、`VenueAudioProfile.ForVenue().UsesChainNetSfx / .SuppressAmbientInVacuum`、`FindObjectsByType<AudioListener>` 等）。自查中发现并修复一处笔误（`S honanCoast` → `ShonanCoast`）。

**未声称编译通过**：无法在 Mac 上跑 Unity 编译，待 Codex/AGY 在 Unity 里编译验证。

### ⚠️ 音档引入：已备好清单，复制被设备审批拦下（待处理，见 §2）

新引擎引用的 182 个核心音档（约 24.2 MB）已全部核实存在于 Web 源目录，但 `files.copy` 需要 Mac/手机端逐项审批——首批 10 个并行复制全部因审批超时失败（`temporarily_unavailable`），按工具要求未自行重试。**引擎代码已写好，音档尚未拷入**，`Resources.Load` 在缺档时会逐个打一条警告并跳过，不会崩。

处理方式（二选一，请主 agent / 虎哥定）：

- （a）虎哥在 Mac/手机上放行 `files.copy` 审批后，由 tt 按 §5 清单重发复制（建议每批 5 个，避免审批堆积）；
- （b）更快：Codex 在 Mac 上一条命令拷完（源 `ios-version/assets/aiba-audio/` → `ios-version/UnityProject/Assets/Resources/AiBA/Audio/`，按 §5 清单，182 个文件；注意不要整目录拷，252 个里有 70 个不在清单内）。

## 2. 路径纠正（重要）

任务书写的目标路径 `UnityProject/Assets/AiBA/Resources/AiBA/Audio/` **不存在**，且 `Assets/AiBA/Resources/` 下只有 `Motions / Shaders / Venues`，没有 `Audio`。已在的 12 个核心音档实际位于顶层 **`UnityProject/Assets/Resources/AiBA/Audio/`**（2026-12-04 已导入，各带 Unity 生成的 485 字节 `.mp3.meta`）。`Resources.Load("AiBA/Audio/...")` 两个位置都能命中，但为避免音频散在两个 Resources 根下，**本次全部按已有的顶层位置导入**，不再新建 `Assets/AiBA/Resources/AiBA/Audio/`。引擎代码的 `ResourceRoot = "AiBA/Audio/"` 与现有 12 个文件完全一致。

附带发现：12 个核心音档早已在位（`menu-basketball-dubstep`、`crowd-basketball-game`、`swish-01/02`、`rim-miss-01`、`bounce-indoor-01`、`crowd-cheer-indoor-01`、`crowd-boo-01`、`game-horn-01`、`start-whistle-01`、`shoe-squeak-01`、`nba-board-01`），`TrainingGymAudioHaptics` 的加载路径是通的——审计 F09 说的“文件在、接线在”属实，之前真机无声只差 AudioListener（NIGHT-01 已补）。

## 3. 关键设计（3 条）

1. **铁链网 / 软网分化，不再只靠变调**：Web `hoop-audio.js` 的 `netMat` 是 `chain` 的场地（walkingCastle、flowerCourt、rainforest、christmasEve）走 `chain-swish-01/02`、`chain-rim-make`、`chain-rim-clank-01/02`；其余软网走 `swish-01/02/03`、`rim-make-01`、`rim-miss-01/02`；篮板走 `nba-board-01/02/03`。引擎按 `VenueAudioProfile.ForVenue(venue).UsesChainNetSfx` 选样（与 `TrainingGymAudioHaptics` 的 1.05 变调做法互补，不重复造轮子）。变体轮换遵循 Web `extPlayVariant`——随机挑，且两次不重复。
2. **解说事件池 1:1 搬运，带 Web 的禁播规则**：`AUDIO_EVENTS` 47 个事件中除 Web 自身已死代码的 `dna_*`（审计确认未调用）外全部入表（35 个事件池 + 赛前倒数 6 条 + 固定台词 25 组），`PlayCommentary(eventId)` 随机抽池；PA/DJ 角色只在室内球场语音空间（Indoor / Theater90s）放行，其余场地按 Web `playAudioEvent` 的 `sceneVoiceSpace()` 门禁直接返回 false。解说播出时按 Web `voiceDuckForRole` 压低环境床（PA 2300ms/0.56、DJ 2100ms/0.58、球员 1450ms/0.72），播完自动恢复。
3. **暂停 Duck 与环境床都是“压低不断”**：`SetPausedDuck(true)` 把环境床 + 欢呼床乘 0.45（Web `PAUSE_DUCK`），0.14s 平滑过渡，不停播（Web 原话：“只停玩法时钟，演出层仍有生命力”）。环境床按 `court-audio.js` 的 `beds / levels()` 逐场地淡入淡出（城堡 4 轨、花田风+鸟、雨林昼/夜、海岸浪+鸥、雨、月球服——月球按 Unity 真空配置压住，见 §7）。

## 4. Web 事件 → Unity API 对照表

| Web（audio.js / hoop-audio.js / court-audio.js） | Unity（AiBAVenueAudioEngineV3） | 备注 |
|---|---|---|
| `AIBAHoopAudio.trigger(kind, impulse)` + `sSwish / sClank / sRimMake / sBoard` | `PlayShotFeedback(kind, made, impulse01, venue)` | 链/软网分化；`made + RimMake` 叠加 `nba-rim-make`；`NotifyShotResolved(made, cleanSwish, impulse)` 供驱动传 clean-swish 标志 |
| `AIBACourtAudio.prepare + syncLoops + levels()` | `SetVenueAmbience(venue, immediate)` | 逐场地床，0.36s 淡入淡出；`SetRainforestNight(bool)` 切昼夜 |
| `AIBACourtAudio.cue(kind, amount)`（foot/ball/catch/pickup/release/effort/land/pant/exclaim） | `PlayCourtCue(kind, amount, worldPos)` | 每场地脚步/球面材质、低通截止、3-take 槽位、立体声声像，全部按 `courts{}` 表 |
| `playAudioEvent(eventId)`（47 事件） | `PlayCommentary(eventId)` | 池内随机；PA/DJ 非室内禁播 |
| `VOICE_CLIPS` 固定台词 / `paSay / djSay / rivalSay` | `PlayFixedLine(lineId)` / `PlayVoiceClip(clip, role)` | 友好 id 见代码 `FixedLines` 表（如 `money_ball`、`hot_hand`、`overtake_lead`） |
| `PREGAME_COUNTDOWN_CLIPS`（6 条） | `PlayPregameCountdown()` | 随机一条 |
| `extPlay("crowdFinalMake / crowdFinalMiss")` | `PlayFinalCrowd(made)` | 终场专用 |
| `decodeGameplaySfx("christmasBells")` | `PlayChristmasBells(strength)` | 圣诞铜铃一次性 |
| `setPauseAudioDuck(on)`（PAUSE_DUCK=.45） | `SetPausedDuck(paused)` | 0.14s 平滑 |
| `setCrowdHeat(level)` / finalRun | `SetCrowdHeat(level)` / `SetFinalRun(bool)` | 欢呼床 `.075 × (1+heat×1.5)`，终场 `.19` |
| `extPlay("crowdCheer")` | 内置欢呼床（crowd-cheer-stadium） | 仅 Indoor / Theater90s |
| `toggleMute`（PlayerPrefs `aiba_ios_audio_muted`） | `SetMuted(bool)` + 1s 轮询同步 | 与 Haptics 共用同一 key，见 §6 |
| `syncSceneAmbience` 雨/海/雨林/草甸 | 床表已含雨/海/森林；草甸雷声·牛·羊、雨林幽灵声、城堡 BGM 不在 `aiba-audio/` 内，未引入 | 见 §7 未解决 |

## 5. 引入的音档清单（Web 原名 → Resources 路径）

> 状态：**清单已核实，复制待审批**（见 §1）。目标目录均为 `UnityProject/Assets/Resources/AiBA/Audio/`。`.mp3 / .wav` 的 `.meta` 由 Unity 下次打开工程时自动生成，无需手写（12 个已有文件的 485 字节 `AudioImporter` meta 即如此产生）。

### A. 篮网分化 SFX（sfx/，15 个）（15 个）

| Web 原文件 | 大小 | Resources 目标 |
|---|---|---|
| `assets/aiba-audio/sfx/chain-swish-01.mp3` | 23030 | `Assets/Resources/AiBA/Audio/chain-swish-01.mp3` |
| `assets/aiba-audio/sfx/chain-swish-02.mp3` | 23030 | `Assets/Resources/AiBA/Audio/chain-swish-02.mp3` |
| `assets/aiba-audio/sfx/chain-rim-make.mp3` | 26792 | `Assets/Resources/AiBA/Audio/chain-rim-make.mp3` |
| `assets/aiba-audio/sfx/chain-rim-clank-01.mp3` | 20105 | `Assets/Resources/AiBA/Audio/chain-rim-clank-01.mp3` |
| `assets/aiba-audio/sfx/chain-rim-clank-02.mp3` | 20105 | `Assets/Resources/AiBA/Audio/chain-rim-clank-02.mp3` |
| `assets/aiba-audio/sfx/swish-03.mp3` | 25127 | `Assets/Resources/AiBA/Audio/swish-03.mp3` |
| `assets/aiba-audio/sfx/rim-make-01.mp3` | 20112 | `Assets/Resources/AiBA/Audio/rim-make-01.mp3` |
| `assets/aiba-audio/sfx/rim-miss-02.mp3` | 21365 | `Assets/Resources/AiBA/Audio/rim-miss-02.mp3` |
| `assets/aiba-audio/sfx/nba-rim-01.mp3` | 20105 | `Assets/Resources/AiBA/Audio/nba-rim-01.mp3` |
| `assets/aiba-audio/sfx/nba-rim-02.mp3` | 20105 | `Assets/Resources/AiBA/Audio/nba-rim-02.mp3` |
| `assets/aiba-audio/sfx/nba-rim-make.mp3` | 23030 | `Assets/Resources/AiBA/Audio/nba-rim-make.mp3` |
| `assets/aiba-audio/sfx/nba-board-02.mp3` | 17179 | `Assets/Resources/AiBA/Audio/nba-board-02.mp3` |
| `assets/aiba-audio/sfx/nba-board-03.mp3` | 17179 | `Assets/Resources/AiBA/Audio/nba-board-03.mp3` |
| `assets/aiba-audio/sfx/bounce-indoor-02.mp3` | 20739 | `Assets/Resources/AiBA/Audio/bounce-indoor-02.mp3` |
| `assets/aiba-audio/sfx/bounce-sequence-indoor-01.mp3` | 161173 | `Assets/Resources/AiBA/Audio/bounce-sequence-indoor-01.mp3` |

### B. 环境循环 / 终场人群（根目录，6 个）（6 个）

| Web 原文件 | 大小 | Resources 目标 |
|---|---|---|
| `assets/aiba-audio/rain-light-loop.mp3` | 731204 | `Assets/Resources/AiBA/Audio/rain-light-loop.mp3` |
| `assets/aiba-audio/ocean-waves-loop.mp3` | 32684 | `Assets/Resources/AiBA/Audio/ocean-waves-loop.mp3` |
| `assets/aiba-audio/crowd-cheer-stadium.mp3` | 300975 | `Assets/Resources/AiBA/Audio/crowd-cheer-stadium.mp3` |
| `assets/aiba-audio/gull-call.mp3` | 32108 | `Assets/Resources/AiBA/Audio/gull-call.mp3` |
| `assets/aiba-audio/crowd_final_make_01.mp3` | 48945 | `Assets/Resources/AiBA/Audio/crowd_final_make_01.mp3` |
| `assets/aiba-audio/crowd_final_miss_01.mp3` | 48945 | `Assets/Resources/AiBA/Audio/crowd_final_miss_01.mp3` |

### C. 场地环境床（courts/，12 个）（12 个）

| Web 原文件 | 大小 | Resources 目标 |
|---|---|---|
| `assets/aiba-audio/courts/meadow-wind.mp3` | 193140 | `Assets/Resources/AiBA/Audio/meadow-wind.mp3` |
| `assets/aiba-audio/courts/meadow-birds.mp3` | 193140 | `Assets/Resources/AiBA/Audio/meadow-birds.mp3` |
| `assets/aiba-audio/courts/castle-wind.mp3` | 193140 | `Assets/Resources/AiBA/Audio/castle-wind.mp3` |
| `assets/aiba-audio/courts/castle-walk.mp3` | 193140 | `Assets/Resources/AiBA/Audio/castle-walk.mp3` |
| `assets/aiba-audio/courts/castle-steam.mp3` | 193140 | `Assets/Resources/AiBA/Audio/castle-steam.mp3` |
| `assets/aiba-audio/courts/castle-pasture.mp3` | 193140 | `Assets/Resources/AiBA/Audio/castle-pasture.mp3` |
| `assets/aiba-audio/courts/forest-day.mp3` | 193140 | `Assets/Resources/AiBA/Audio/forest-day.mp3` |
| `assets/aiba-audio/courts/forest-night.mp3` | 193140 | `Assets/Resources/AiBA/Audio/forest-night.mp3` |
| `assets/aiba-audio/courts/coast-surf.mp3` | 313100 | `Assets/Resources/AiBA/Audio/coast-surf.mp3` |
| `assets/aiba-audio/courts/moon-suit.mp3` | 241205 | `Assets/Resources/AiBA/Audio/moon-suit.mp3` |
| `assets/aiba-audio/courts/lunar-space-static.mp3` | 193140 | `Assets/Resources/AiBA/Audio/lunar-space-static.mp3` |
| `assets/aiba-audio/courts/christmas-brass-bells.mp3` | 43302 | `Assets/Resources/AiBA/Audio/christmas-brass-bells.mp3` |

### D. 场地一次性音（courts/，18 个）（18 个）

| Web 原文件 | 大小 | Resources 目标 |
|---|---|---|
| `assets/aiba-audio/courts/foot-wood.mp3` | 12716 | `Assets/Resources/AiBA/Audio/foot-wood.mp3` |
| `assets/aiba-audio/courts/foot-grass.mp3` | 12716 | `Assets/Resources/AiBA/Audio/foot-grass.mp3` |
| `assets/aiba-audio/courts/foot-forest.mp3` | 12716 | `Assets/Resources/AiBA/Audio/foot-forest.mp3` |
| `assets/aiba-audio/courts/foot-moon.mp3` | 24702 | `Assets/Resources/AiBA/Audio/foot-moon.mp3` |
| `assets/aiba-audio/courts/foot-asphalt.mp3` | 12716 | `Assets/Resources/AiBA/Audio/foot-asphalt.mp3` |
| `assets/aiba-audio/courts/ball-hard.mp3` | 12716 | `Assets/Resources/AiBA/Audio/ball-hard.mp3` |
| `assets/aiba-audio/courts/ball-soft.mp3` | 12716 | `Assets/Resources/AiBA/Audio/ball-soft.mp3` |
| `assets/aiba-audio/courts/ball-moon-dust.mp3` | 24702 | `Assets/Resources/AiBA/Audio/ball-moon-dust.mp3` |
| `assets/aiba-audio/courts/ball-hand.mp3` | 12716 | `Assets/Resources/AiBA/Audio/ball-hand.mp3` |
| `assets/aiba-audio/courts/player-effort.mp3` | 39331 | `Assets/Resources/AiBA/Audio/player-effort.mp3` |
| `assets/aiba-audio/courts/player-land.mp3` | 24702 | `Assets/Resources/AiBA/Audio/player-land.mp3` |
| `assets/aiba-audio/courts/player-pant.mp3` | 39331 | `Assets/Resources/AiBA/Audio/player-pant.mp3` |
| `assets/aiba-audio/courts/player-exclaim-make.mp3` | 97009 | `Assets/Resources/AiBA/Audio/player-exclaim-make.mp3` |
| `assets/aiba-audio/courts/player-exclaim-miss.mp3` | 97009 | `Assets/Resources/AiBA/Audio/player-exclaim-miss.mp3` |
| `assets/aiba-audio/courts/sideline-clap.mp3` | 72908 | `Assets/Resources/AiBA/Audio/sideline-clap.mp3` |
| `assets/aiba-audio/courts/sideline-cheer.mp3` | 72908 | `Assets/Resources/AiBA/Audio/sideline-cheer.mp3` |
| `assets/aiba-audio/courts/sideline-rural-cheer.mp3` | 97009 | `Assets/Resources/AiBA/Audio/sideline-rural-cheer.mp3` |
| `assets/aiba-audio/courts/arena-fan-shout.mp3` | 99099 | `Assets/Resources/AiBA/Audio/arena-fan-shout.mp3` |

### E. 解说语音（voices/，131 个）（131 个）

| Web 原文件 | 大小 | Resources 目标 |
|---|---|---|
| `assets/aiba-audio/voices/p_contest_start_01_en.wav` | 314350 | `Assets/Resources/AiBA/Audio/p_contest_start_01_en.wav` |
| `assets/aiba-audio/voices/p_contest_start_02_en.wav` | 249704 | `Assets/Resources/AiBA/Audio/p_contest_start_02_en.wav` |
| `assets/aiba-audio/voices/p_contest_start_03_en.wav` | 153852 | `Assets/Resources/AiBA/Audio/p_contest_start_03_en.wav` |
| `assets/aiba-audio/voices/r_contest_intro_01_en.wav` | 142708 | `Assets/Resources/AiBA/Audio/r_contest_intro_01_en.wav` |
| `assets/aiba-audio/voices/r_contest_intro_02_en.wav` | 107042 | `Assets/Resources/AiBA/Audio/r_contest_intro_02_en.wav` |
| `assets/aiba-audio/voices/r_contest_intro_03_en.wav` | 153852 | `Assets/Resources/AiBA/Audio/r_contest_intro_03_en.wav` |
| `assets/aiba-audio/voices/p_contest_intro_04_en.wav` | 169456 | `Assets/Resources/AiBA/Audio/p_contest_intro_04_en.wav` |
| `assets/aiba-audio/voices/p_contest_intro_05_en.wav` | 153852 | `Assets/Resources/AiBA/Audio/p_contest_intro_05_en.wav` |
| `assets/aiba-audio/voices/dj_contest_moneyrack_01_en.wav` | 147166 | `Assets/Resources/AiBA/Audio/dj_contest_moneyrack_01_en.wav` |
| `assets/aiba-audio/voices/dj_contest_moneyrack_02_en.wav` | 138250 | `Assets/Resources/AiBA/Audio/dj_contest_moneyrack_02_en.wav` |
| `assets/aiba-audio/voices/dj_contest_moneyrack_03_en.wav` | 124874 | `Assets/Resources/AiBA/Audio/dj_contest_moneyrack_03_en.wav` |
| `assets/aiba-audio/voices/p_contest_finalrack_01_en.wav` | 147166 | `Assets/Resources/AiBA/Audio/p_contest_finalrack_01_en.wav` |
| `assets/aiba-audio/voices/p_contest_finalrack_02_en.wav` | 153852 | `Assets/Resources/AiBA/Audio/p_contest_finalrack_02_en.wav` |
| `assets/aiba-audio/voices/p_contest_finalrack_03_en.wav` | 149394 | `Assets/Resources/AiBA/Audio/p_contest_finalrack_03_en.wav` |
| `assets/aiba-audio/voices/p_contest_final10_01_en.wav` | 263080 | `Assets/Resources/AiBA/Audio/p_contest_final10_01_en.wav` |
| `assets/aiba-audio/voices/p_contest_final10_02_en.wav` | 138250 | `Assets/Resources/AiBA/Audio/p_contest_final10_02_en.wav` |
| `assets/aiba-audio/voices/p_contest_final10_03_en.wav` | 102584 | `Assets/Resources/AiBA/Audio/p_contest_final10_03_en.wav` |
| `assets/aiba-audio/voices/p_contest_final10_04_en.wav` | 98126 | `Assets/Resources/AiBA/Audio/p_contest_final10_04_en.wav` |
| `assets/aiba-audio/voices/p_contest_advance_01_en.wav` | 104812 | `Assets/Resources/AiBA/Audio/p_contest_advance_01_en.wav` |
| `assets/aiba-audio/voices/p_contest_advance_02_en.wav` | 136020 | `Assets/Resources/AiBA/Audio/p_contest_advance_02_en.wav` |
| `assets/aiba-audio/voices/p_contest_advance_03_en.wav` | 156082 | `Assets/Resources/AiBA/Audio/p_contest_advance_03_en.wav` |
| `assets/aiba-audio/voices/p_contest_advance_04_en.wav` | 107042 | `Assets/Resources/AiBA/Audio/p_contest_advance_04_en.wav` |
| `assets/aiba-audio/voices/p_contest_advance_05_en.wav` | 200664 | `Assets/Resources/AiBA/Audio/p_contest_advance_05_en.wav` |
| `assets/aiba-audio/voices/p_contest_advance_06_en.wav` | 300974 | `Assets/Resources/AiBA/Audio/p_contest_advance_06_en.wav` |
| `assets/aiba-audio/voices/dj_contest_champion_01_en.wav` | 178374 | `Assets/Resources/AiBA/Audio/dj_contest_champion_01_en.wav` |
| `assets/aiba-audio/voices/dj_contest_champion_02_en.wav` | 160540 | `Assets/Resources/AiBA/Audio/dj_contest_champion_02_en.wav` |
| `assets/aiba-audio/voices/dj_contest_champion_03_en.wav` | 251934 | `Assets/Resources/AiBA/Audio/dj_contest_champion_03_en.wav` |
| `assets/aiba-audio/voices/dj_contest_champion_04_en.wav` | 271996 | `Assets/Resources/AiBA/Audio/dj_contest_champion_04_en.wav` |
| `assets/aiba-audio/voices/dj_final_shot_01_en.wav` | 44626 | `Assets/Resources/AiBA/Audio/dj_final_shot_01_en.wav` |
| `assets/aiba-audio/voices/dj_final_shot_02_en.wav` | 58002 | `Assets/Resources/AiBA/Audio/dj_final_shot_02_en.wav` |
| `assets/aiba-audio/voices/dj_final_shot_03_en.wav` | 111500 | `Assets/Resources/AiBA/Audio/dj_final_shot_03_en.wav` |
| `assets/aiba-audio/voices/dj_final_shot_04_en.wav` | 122646 | `Assets/Resources/AiBA/Audio/dj_final_shot_04_en.wav` |
| `assets/aiba-audio/voices/dj_final_shot_05_en.wav` | 107042 | `Assets/Resources/AiBA/Audio/dj_final_shot_05_en.wav` |
| `assets/aiba-audio/voices/dj_rack_clear_01_en.wav` | 78064 | `Assets/Resources/AiBA/Audio/dj_rack_clear_01_en.wav` |
| `assets/aiba-audio/voices/dj_rack_clear_02_en.wav` | 80292 | `Assets/Resources/AiBA/Audio/dj_rack_clear_02_en.wav` |
| `assets/aiba-audio/voices/dj_rack_clear_03_en.wav` | 127104 | `Assets/Resources/AiBA/Audio/dj_rack_clear_03_en.wav` |
| `assets/aiba-audio/voices/dj_rack_clear_04_en.wav` | 93666 | `Assets/Resources/AiBA/Audio/dj_rack_clear_04_en.wav` |
| `assets/aiba-audio/voices/p_rack_fail_01_en.wav` | 93666 | `Assets/Resources/AiBA/Audio/p_rack_fail_01_en.wav` |
| `assets/aiba-audio/voices/p_rack_fail_02_en.wav` | 113728 | `Assets/Resources/AiBA/Audio/p_rack_fail_02_en.wav` |
| `assets/aiba-audio/voices/p_rack_fail_03_en.wav` | 149394 | `Assets/Resources/AiBA/Audio/p_rack_fail_03_en.wav` |
| `assets/aiba-audio/voices/p_rack_fail_04_en.wav` | 153852 | `Assets/Resources/AiBA/Audio/p_rack_fail_04_en.wav` |
| `assets/aiba-audio/voices/p_speed100_25_01_en.wav` | 111500 | `Assets/Resources/AiBA/Audio/p_speed100_25_01_en.wav` |
| `assets/aiba-audio/voices/p_speed100_25_02_en.wav` | 82522 | `Assets/Resources/AiBA/Audio/p_speed100_25_02_en.wav` |
| `assets/aiba-audio/voices/p_speed100_50_01_en.wav` | 91438 | `Assets/Resources/AiBA/Audio/p_speed100_50_01_en.wav` |
| `assets/aiba-audio/voices/p_speed100_50_02_en.wav` | 93666 | `Assets/Resources/AiBA/Audio/p_speed100_50_02_en.wav` |
| `assets/aiba-audio/voices/p_speed100_75_01_en.wav` | 102584 | `Assets/Resources/AiBA/Audio/p_speed100_75_01_en.wav` |
| `assets/aiba-audio/voices/p_speed100_75_02_en.wav` | 225184 | `Assets/Resources/AiBA/Audio/p_speed100_75_02_en.wav` |
| `assets/aiba-audio/voices/p_speed100_90_01_en.wav` | 144936 | `Assets/Resources/AiBA/Audio/p_speed100_90_01_en.wav` |
| `assets/aiba-audio/voices/p_speed100_90_02_en.wav` | 86980 | `Assets/Resources/AiBA/Audio/p_speed100_90_02_en.wav` |
| `assets/aiba-audio/voices/dj_speed100_finish_01_en.wav` | 104812 | `Assets/Resources/AiBA/Audio/dj_speed100_finish_01_en.wav` |
| `assets/aiba-audio/voices/dj_speed100_finish_02_en.wav` | 111500 | `Assets/Resources/AiBA/Audio/dj_speed100_finish_02_en.wav` |
| `assets/aiba-audio/voices/dj_speed100_finish_03_en.wav` | 84750 | `Assets/Resources/AiBA/Audio/dj_speed100_finish_03_en.wav` |
| `assets/aiba-audio/voices/dj_speed100_finish_04_en.wav` | 64688 | `Assets/Resources/AiBA/Audio/dj_speed100_finish_04_en.wav` |
| `assets/aiba-audio/voices/dj_speed100_finish_05_en.wav` | 124874 | `Assets/Resources/AiBA/Audio/dj_speed100_finish_05_en.wav` |
| `assets/aiba-audio/voices/p_pose_ready_01_en.wav` | 91438 | `Assets/Resources/AiBA/Audio/p_pose_ready_01_en.wav` |
| `assets/aiba-audio/voices/p_pose_ready_02_en.wav` | 102584 | `Assets/Resources/AiBA/Audio/p_pose_ready_02_en.wav` |
| `assets/aiba-audio/voices/p_pose_ready_03_en.wav` | 82522 | `Assets/Resources/AiBA/Audio/p_pose_ready_03_en.wav` |
| `assets/aiba-audio/voices/p_pose_lost_01_en.wav` | 153852 | `Assets/Resources/AiBA/Audio/p_pose_lost_01_en.wav` |
| `assets/aiba-audio/voices/p_pose_lost_02_en.wav` | 131562 | `Assets/Resources/AiBA/Audio/p_pose_lost_02_en.wav` |
| `assets/aiba-audio/voices/p_pose_lost_03_en.wav` | 102584 | `Assets/Resources/AiBA/Audio/p_pose_lost_03_en.wav` |
| `assets/aiba-audio/voices/dj_lastshot_make_l01_en.mp3` | 91890 | `Assets/Resources/AiBA/Audio/dj_lastshot_make_l01_en.mp3` |
| `assets/aiba-audio/voices/dj_lastshot_make_l02_en.mp3` | 69007 | `Assets/Resources/AiBA/Audio/dj_lastshot_make_l02_en.mp3` |
| `assets/aiba-audio/voices/dj_lastshot_make_s01_en.mp3` | 48318 | `Assets/Resources/AiBA/Audio/dj_lastshot_make_s01_en.mp3` |
| `assets/aiba-audio/voices/dj_lastshot_make_s02_en.mp3` | 42989 | `Assets/Resources/AiBA/Audio/dj_lastshot_make_s02_en.mp3` |
| `assets/aiba-audio/voices/dj_lastshot_make_s03_en.mp3` | 50826 | `Assets/Resources/AiBA/Audio/dj_lastshot_make_s03_en.mp3` |
| `assets/aiba-audio/voices/dj_lastshot_miss_l01_en.mp3` | 61484 | `Assets/Resources/AiBA/Audio/dj_lastshot_miss_l01_en.mp3` |
| `assets/aiba-audio/voices/dj_lastshot_miss_s01_en.mp3` | 24181 | `Assets/Resources/AiBA/Audio/dj_lastshot_miss_s01_en.mp3` |
| `assets/aiba-audio/voices/dj_lastshot_miss_s02_en.mp3` | 37973 | `Assets/Resources/AiBA/Audio/dj_lastshot_miss_s02_en.mp3` |
| `assets/aiba-audio/voices/dj_lastshot_miss_s03_en.mp3` | 28569 | `Assets/Resources/AiBA/Audio/dj_lastshot_miss_s03_en.mp3` |
| `assets/aiba-audio/voices/dj_lastshot_timeout_s01_en.mp3` | 48004 | `Assets/Resources/AiBA/Audio/dj_lastshot_timeout_s01_en.mp3` |
| `assets/aiba-audio/voices/dj_lastshot_timeout_l01_en.mp3` | 45497 | `Assets/Resources/AiBA/Audio/dj_lastshot_timeout_l01_en.mp3` |
| `assets/aiba-audio/voices/dj_lastshot_ot_l01_en.mp3` | 56155 | `Assets/Resources/AiBA/Audio/dj_lastshot_ot_l01_en.mp3` |
| `assets/aiba-audio/voices/dj_lastshot_ot_s01_en.mp3` | 37033 | `Assets/Resources/AiBA/Audio/dj_lastshot_ot_s01_en.mp3` |
| `assets/aiba-audio/voices/p_lastshot_ft_s01_en.mp3` | 44870 | `Assets/Resources/AiBA/Audio/p_lastshot_ft_s01_en.mp3` |
| `assets/aiba-audio/voices/dj_lastshot_andone_s01_en.mp3` | 23240 | `Assets/Resources/AiBA/Audio/dj_lastshot_andone_s01_en.mp3` |
| `assets/aiba-audio/voices/ref_foul_whistle_01.wav` | 48078 | `Assets/Resources/AiBA/Audio/ref_foul_whistle_01.wav` |
| `assets/aiba-audio/voices/dj_lastshot_finals_l01_en.mp3` | 61170 | `Assets/Resources/AiBA/Audio/dj_lastshot_finals_l01_en.mp3` |
| `assets/aiba-audio/voices/dj_lastshot_finals_s01_en.mp3` | 25435 | `Assets/Resources/AiBA/Audio/dj_lastshot_finals_s01_en.mp3` |
| `assets/aiba-audio/voices/dj_lastshot_finals_s02_en.mp3` | 37973 | `Assets/Resources/AiBA/Audio/dj_lastshot_finals_s02_en.mp3` |
| `assets/aiba-audio/voices/dj_lastshot_g7_l01_en.mp3` | 61484 | `Assets/Resources/AiBA/Audio/dj_lastshot_g7_l01_en.mp3` |
| `assets/aiba-audio/voices/dj_lastshot_g7_s01_en.mp3` | 30137 | `Assets/Resources/AiBA/Audio/dj_lastshot_g7_s01_en.mp3` |
| `assets/aiba-audio/voices/dj_lastshot_g7_s02_en.mp3` | 29823 | `Assets/Resources/AiBA/Audio/dj_lastshot_g7_s02_en.mp3` |
| `assets/aiba-audio/voices/dj_lastshot_corner_l01_en.mp3` | 42989 | `Assets/Resources/AiBA/Audio/dj_lastshot_corner_l01_en.mp3` |
| `assets/aiba-audio/voices/dj_lastshot_corner_s01_en.mp3` | 30137 | `Assets/Resources/AiBA/Audio/dj_lastshot_corner_s01_en.mp3` |
| `assets/aiba-audio/voices/dj_lastshot_corner_s02_en.mp3` | 33898 | `Assets/Resources/AiBA/Audio/dj_lastshot_corner_s02_en.mp3` |
| `assets/aiba-audio/voices/pre_countdown_street_03.wav` | 318266 | `Assets/Resources/AiBA/Audio/pre_countdown_street_03.wav` |
| `assets/aiba-audio/voices/pre_countdown_street_04.wav` | 273808 | `Assets/Resources/AiBA/Audio/pre_countdown_street_04.wav` |
| `assets/aiba-audio/voices/pre_countdown_street_07.wav` | 311146 | `Assets/Resources/AiBA/Audio/pre_countdown_street_07.wav` |
| `assets/aiba-audio/voices/pre_countdown_wild_05.wav` | 314172 | `Assets/Resources/AiBA/Audio/pre_countdown_wild_05.wav` |
| `assets/aiba-audio/voices/pre_countdown_wild_06.wav` | 296488 | `Assets/Resources/AiBA/Audio/pre_countdown_wild_06.wav` |
| `assets/aiba-audio/voices/pre_countdown_wild_08.wav` | 348848 | `Assets/Resources/AiBA/Audio/pre_countdown_wild_08.wav` |
| `assets/aiba-audio/voices/dj_02_en.wav` | 180524 | `Assets/Resources/AiBA/Audio/dj_02_en.wav` |
| `assets/aiba-audio/voices/dj_03_en.wav` | 170924 | `Assets/Resources/AiBA/Audio/dj_03_en.wav` |
| `assets/aiba-audio/voices/dj_04_en.wav` | 205484 | `Assets/Resources/AiBA/Audio/dj_04_en.wav` |
| `assets/aiba-audio/voices/dj_05_en.wav` | 197804 | `Assets/Resources/AiBA/Audio/dj_05_en.wav` |
| `assets/aiba-audio/voices/dj_07_en.wav` | 303404 | `Assets/Resources/AiBA/Audio/dj_07_en.wav` |
| `assets/aiba-audio/voices/dj_08_en.wav` | 316844 | `Assets/Resources/AiBA/Audio/dj_08_en.wav` |
| `assets/aiba-audio/voices/p_01_en.wav` | 163244 | `Assets/Resources/AiBA/Audio/p_01_en.wav` |
| `assets/aiba-audio/voices/p_02_en.wav` | 140204 | `Assets/Resources/AiBA/Audio/p_02_en.wav` |
| `assets/aiba-audio/voices/p_03_en.wav` | 232364 | `Assets/Resources/AiBA/Audio/p_03_en.wav` |
| `assets/aiba-audio/voices/p_04_en.wav` | 119084 | `Assets/Resources/AiBA/Audio/p_04_en.wav` |
| `assets/aiba-audio/voices/p_05_en.wav` | 228524 | `Assets/Resources/AiBA/Audio/p_05_en.wav` |
| `assets/aiba-audio/voices/p_06_en.wav` | 172844 | `Assets/Resources/AiBA/Audio/p_06_en.wav` |
| `assets/aiba-audio/voices/p_07_en.wav` | 249644 | `Assets/Resources/AiBA/Audio/p_07_en.wav` |
| `assets/aiba-audio/voices/p_08_en.wav` | 247724 | `Assets/Resources/AiBA/Audio/p_08_en.wav` |
| `assets/aiba-audio/voices/p_10_en.wav` | 243884 | `Assets/Resources/AiBA/Audio/p_10_en.wav` |
| `assets/aiba-audio/voices/p_12_en.wav` | 205484 | `Assets/Resources/AiBA/Audio/p_12_en.wav` |
| `assets/aiba-audio/voices/r_pre_01.wav` | 378284 | `Assets/Resources/AiBA/Audio/r_pre_01.wav` |
| `assets/aiba-audio/voices/r_pre_02.wav` | 201644 | `Assets/Resources/AiBA/Audio/r_pre_02.wav` |
| `assets/aiba-audio/voices/r_pre_03.wav` | 324524 | `Assets/Resources/AiBA/Audio/r_pre_03.wav` |
| `assets/aiba-audio/voices/r_pre_04.wav` | 247724 | `Assets/Resources/AiBA/Audio/r_pre_04.wav` |
| `assets/aiba-audio/voices/r_pre_05.wav` | 213164 | `Assets/Resources/AiBA/Audio/r_pre_05.wav` |
| `assets/aiba-audio/voices/r_pre_06.wav` | 259770 | `Assets/Resources/AiBA/Audio/r_pre_06.wav` |
| `assets/aiba-audio/voices/r_ot_01.wav` | 232364 | `Assets/Resources/AiBA/Audio/r_ot_01.wav` |
| `assets/aiba-audio/voices/r_ot_02.wav` | 205484 | `Assets/Resources/AiBA/Audio/r_ot_02.wav` |
| `assets/aiba-audio/voices/r_ot_03.wav` | 174764 | `Assets/Resources/AiBA/Audio/r_ot_03.wav` |
| `assets/aiba-audio/voices/r_ot_04.wav` | 197804 | `Assets/Resources/AiBA/Audio/r_ot_04.wav` |
| `assets/aiba-audio/voices/r_ot_05.wav` | 169004 | `Assets/Resources/AiBA/Audio/r_ot_05.wav` |
| `assets/aiba-audio/voices/dj_c_01.wav` | 184364 | `Assets/Resources/AiBA/Audio/dj_c_01.wav` |
| `assets/aiba-audio/voices/dj_c_02.wav` | 121004 | `Assets/Resources/AiBA/Audio/dj_c_02.wav` |
| `assets/aiba-audio/voices/dj_c_03.wav` | 176684 | `Assets/Resources/AiBA/Audio/dj_c_03.wav` |
| `assets/aiba-audio/voices/dj_c_04.wav` | 186284 | `Assets/Resources/AiBA/Audio/dj_c_04.wav` |
| `assets/aiba-audio/voices/dj_c_05.wav` | 121004 | `Assets/Resources/AiBA/Audio/dj_c_05.wav` |
| `assets/aiba-audio/voices/dj_c_06.wav` | 209324 | `Assets/Resources/AiBA/Audio/dj_c_06.wav` |
| `assets/aiba-audio/voices/dj_mk5_02_en.wav` | 298170 | `Assets/Resources/AiBA/Audio/dj_mk5_02_en.wav` |
| `assets/aiba-audio/voices/dj_ms5_05_en.wav` | 334650 | `Assets/Resources/AiBA/Audio/dj_ms5_05_en.wav` |
| `assets/aiba-audio/voices/p_mk5_04_en.wav` | 280890 | `Assets/Resources/AiBA/Audio/p_mk5_04_en.wav` |
| `assets/aiba-audio/voices/p_mk8_02_en.wav` | 325050 | `Assets/Resources/AiBA/Audio/p_mk8_02_en.wav` |
| `assets/aiba-audio/voices/r_mk8_03.wav` | 326970 | `Assets/Resources/AiBA/Audio/r_mk8_03.wav` |
| `assets/aiba-audio/voices/r_ms8_01.wav` | 376890 | `Assets/Resources/AiBA/Audio/r_ms8_01.wav` |
| `assets/aiba-audio/voices/r_t_05.wav` | 518970 | `Assets/Resources/AiBA/Audio/r_t_05.wav` |

**合计新增 182 个文件，约 24.2 MB。**（另有 12 个核心音档已在 Resources/AiBA/Audio/，见正文。）

## 6. 与 TrainingGymAudioHaptics 的分工（不重复、不冲突）

| 归属 | 内容 |
|---|---|
| TrainingGymAudioHaptics（已有，不动） | 菜单 BGM（`menu-basketball-dubstep`）、室内人群底噪循环（`crowd-basketball-game`）、投篮 SFX（`swish-01/02`、`rim-miss-01`、`bounce-indoor-01`、号角/哨/鞋声）、震动反馈、**运行时 AudioListener 兜底（NIGHT-01）**、静音开关 UI 入口 |
| AiBAVenueAudioEngineV3（新增） | 分场地环境床、链/软网分化、场地一次性音（脚步/球/手/喘息/落地/喝彩）、解说事件池 + 固定台词 + 赛前倒数、终场人群、暂停 Duck + 解说 Duck、欢呼床 |
| IndoorArenaAtmosphere | 实测无任何音频接线（grep `Audio` 零命中），无需协调 |

**双声风险与切接点（最重要）**：`PlayShotFeedback` 是规范路径，但 Haptics 目前仍会在 `ShotResolved / BallReleased / BallReady` 时自己放音。V3 的接管订阅默认关闭（`takeOverShotFeedback = false`），只做加法，不会双响。切接需要 Codex 改一行 Haptics——在 `HandleNotice` 的 `ShotResolved / BallReleased / BallReady` 三个 case 前加门禁（或抽掉这三 case），再把 V3 的 `takeOverShotFeedback` 置 true；同时让 `IndoorShotLauncher` 在结算时调 `V3.NotifyShotResolved(made, cleanSwish, impulse)`，因为 `RackRushNotice` 不带 clean-swish 标志（V3 接管后、驱动未接前，命中默认按 swish 处理，见代码注释）。静音同步暂用 1s 轮询同一 PlayerPrefs key，Codex 接线后可改为 `Haptics.ToggleMute` 直接调 `V3.SetMuted`。

## 7. 待 Codex / AGY 做的事

1. **Unity 内编译验证**（必须）：tt 无法在 Mac 上跑编译；重点看 `VenuePresetKind` / `RackRushSession` 相关引用与 `Dictionary` 初始化。
2. **放行并完成 §5 的 182 个音档复制**（§1 两种方式二选一）；复制后在 Unity 里确认 `Resources.Load("AiBA/Audio/...")` 逐个命中（V3 的 `LoadedClipCount` / `MissingClipNames` 可查）。
3. **场景挂接**：在 TrainingGym 场景加一个挂 `AiBAVenueAudioEngineV3` 的 GameObject（与 Haptics 同场景共存；`takeOverShotFeedback` 保持 false 直到第 4 步完成）；在暂停进出点调 `SetPausedDuck(true/false)`（Web 由 game-loop 在暂停那一帧显式拨动）；在模式流程点调 `PlayCommentary`（开赛 `contest_start`、终场 `contest_champion / contest_runnerup`、百分大战里程碑 `speed100_*`、Last Shot `lastshot_*`）、`PlayPregameCountdown`（赛前）、`SetCrowdHeat`（连中热度）、`SetFinalRun`（终场）。
4. **Haptics 门禁**（见 §6）：切接投篮反馈前先加门禁，否则双响。
5. **真机听感验收**：逐场地切场听环境床（花田、城堡、雨林、海岸、雨天、圣诞、月球应静音）；铁链网场地（城堡/花田/雨林/圣诞）与软网场地投篮音色应可分辨；解说在非室内场地应不出 PA/DJ 声；暂停时环境声应压低不断；逐项核对 `MissingClipNames` 为空。

## 8. 未解决的问题

1. **182 个音档尚未拷入**（§1）：`files.copy` 审批超时，待放行后重发或 Codex 直接拷。这是本任务唯一未闭环的交付项。
2. **Web 的模态合成未移植**：`hoop-audio.js` 的篮筐/篮板/篮网是按碰撞位置、冲量实时合成的（WebAudio 振荡器 + 卷积混响），V3 只移植了它的采样兜底分支。听感上采样版够用，但 Web 那种“前框清脆 vs 后框低沉、偏心入网扫频变化”的细节在 Unity 里还没有；如需 1:1，应后续用 `AudioSource` + 程序化振荡方案补（不在本次范围）。
3. **4 档命中音未移植**：`src/modes/shots.js:570-594 madeShotSound` 四档（按命中质量分层）在 V3 里只做了 swish / rim-make 两档 + `nba-rim-make` 叠加；驱动接 `NotifyShotResolved` 时可把四档映射进来。
4. **部分 Web 音源不在 `aiba-audio/` 内**：草甸雷声/牛/羊（`assets/meadow/`）、雨林幽灵声（`assets/rainforest/`）、城堡 BGM《Where the Wind Finds Home》（`assets/castle/`）不在本次引入范围；如需，先确认这些目录是否在冻结版内，再补引入并在 `SetVenueAmbience` 里接线。
5. **月球床按 Unity 配置压住**：Web 在 lunarCrater 播 `moon-suit / lunar-space-static`，但 Unity 的 `VenueAudioProfile` 对月球是 `SuppressAmbientInVacuum = true`；V3 遵从 Unity 配置（真空静音）。如需 Web 行为，改 `VenueAudioProfile` 的月球行。
6. **无 AudioMixer**：Duck 全部用音量平滑实现（Web 是总线增益）；如后续要接录制/混响母带，再抽成 mixer。
7. **fan-shouts（10 个）未引入**：`assets/aiba-audio/courts/fan-shouts/` 的观众喊话在 `audio.js` 里零引用，暂不引入；如另有系统在用，再补。
8. **dna_* 解说事件未引入**：审计确认 Web 自身未调用，属于死代码；`lastshot_commentary_*` 长解说已引入，`contest_opponent_intro / contest_host_intro` 已引入。
