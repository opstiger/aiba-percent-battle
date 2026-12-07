# MARVIS-22 · 音频引擎 V3（TT-03）与真机发声链路专项审计

- **Agent**: Marvis
- **Model**: Marvis
- **基准**: HEAD `01471a85`（`docs(ios): Day-2 overnight audit & quality-weighted reassignment`），工作区含未提交修改（正式菜单 / 结算卡 / 音频引擎均未进入任何构建）
- **审计方式**: 只读静态复核（grep + 源码逐行核对）。**未启动 Unity、未构建、未安装真机包**
- **日期**: 2026-12-07

---

## 1. 结论速览

| # | 判据 | 结论 | 级别 |
|---|---|---|---|
| C1 | 运行时无非 batchmode 的 `AudioListener.volume=0` / `pause=true` 残留 | **产品运行时代码 ✓ 干净**；**编辑器验证脚本 ✗ 大面积违规** | P1 |
| C2 | 音频引擎 V3（TT-03）已接线并承担 7 馆环境音 | **✗ 全仓零外部引用，未接线** | P0 |
| C3 | 7 馆环境音切换无重叠泄漏 | **✗ 真空馆抑制被运行态反向覆盖（泄漏方向为「该静音时响」）** | P1 |
| C4 | 暂停 Duck 正常恢复 | **✗ 无任何暂停 Duck 实现**（仅 `IsMuted` 硬静音） | P1 |
| C5 | 真机发声链路（Listener 兜底 + 诊断 + 资源） | **✓ 链路自洽，资源 12/12 齐备** | — |

---

## 2. C1 · 静音残留

### 2.1 产品运行时代码：干净

全工程非 `Tests/`、非 `*Verify.cs` 的 `AudioListener` 写入点仅 2 处：

| 文件:行 | 代码 | 判定 |
|---|---|---|
| `AiBA/Presentation/TrainingGymAudioHaptics.cs:94-95` | `AudioListener.pause = false;` / `if (AudioListener.volume <= 0.01f) AudioListener.volume = 1f;` | ✓ 主动解除残留，符合 A4 拍板 |
| `AiBA/Presentation/AiBAVenueAudioEngineV3.cs:265-279` | 只 `FindObjectsByType<AudioListener>` 后 `LogWarning`，注释明确「never creates an AudioListener」 | ✓ 不持有 Listener |

`TrainingGymAudioHaptics.cs:73-89 EnsureAudioListener()` 提供兜底：场景无启用 Listener 时自建 `AiBA_AudioHost` 并挂 `AudioListener`，`:97` 输出 `[AiBA-Audio] listeners=…, sampleRate=…, muted=…`。D4（`muted` 恒 False，因 `:51 EnsureAudioListener()` 早于 `:52 IsMuted=`）**本轮复核仍未修**。

### 2.2 编辑器验证脚本：18 份违规（真实缺陷）

`AiBA/Content/Editor/` 下 18 个 `Grk*Verify.cs` 静音采集脚本中：

- **有 batchmode 守卫（`if (Application.isBatchMode)`）的仅 1 份**：`Grk03ProgressiveVenuesVerify.cs:23-27`（注释明写 `PIT-09: mute only in batchmode — do not leak AudioListener.pause to device builds`）。
- **其余 17 份无条件执行 `AudioListener.pause = true; AudioListener.volume = 0f;`**：`Grk01`、`Grk04`、`Grk05`、`Grk06`、`Grk07`、`Grk08`、`Grk09`、`Grk10`、`Grk11`、`Grk12`、`Grk13`、`Grk14`、`Grk15`、`Grk16`、`Grk17`、`Grk18`、`Grk19`。
- **恢复 `AudioListener.pause = false` 的份数：0 / 18。**
- 同批 `Tests/Presentation/Editor/` 下 16 份采集脚本（`Qd14/16/17/18/19/20/21/22`、`WebParityHudCapture`、`CurryPreviewCameraCapture`、`VenueMigrationAcceptanceCapture` 等）同样无 batchmode 守卫、无恢复。

**影响**：Unity 的 `AudioListener.pause` 是全局静态量，编辑器内一旦置 `true` 且不恢复，会持续到编辑器进程结束 —— 后续 Play Mode 试听、真机 `Build and Run` 同会话、任何人工听感验收全部静音。**这正是 A4 拍板要求「严禁非 batchmode 残留」的字面违规面**，且 17/18 未修。设备包本身不受影响（`Editor/` 目录不参与构建），故定 P1 而非 P0。

**修法**：18 份统一改为 `Grk03` 的 `if (Application.isBatchMode)` 包裹，并在 `finally` / `EditorApplication.playModeStateChanged` 复位 `pause=false, volume=1f`。

---

## 3. C2 · 音频引擎 V3 未接线（P0）

`AiBA/Presentation/AiBAVenueAudioEngineV3.cs`（861 行）**全仓零外部引用**：

```
grep -rn "AiBAVenueAudioEngineV3" --include=*.cs . | grep -v "<自身文件>"
→ 空
```

无 `AddComponent`、无 `GetComponent`、无预制体/场景 GUID 引用。比赛内真实发声链只有 `TrainingGymAudioHaptics`（约 320 行），其能力面为：

- 单条循环 `crowdLoop = LoadClip("crowd-basketball-game")`（`:59`）
- 单发 `swish1/swish2/rimMiss/bounce/crowdCheer/crowdBoo/gameHorn/startWhistle/shoeSqueak`（`:60-68`）
- 7 馆差异**仅靠 `volume`/`pitch` 标量微调**（`:162-187`，`venueAmbienceVolume` 区间 0.20~0.34、`venueSfxPitch` 0.96/1.05/0.88/1.0）

而 `VenueAudioProfile.cs` 已声明 15 馆各自的 `PrimaryResource`（`CoastalOcean`/`KyotoRain`/`ArcticWind`/`RainforestCanopy`/`LunarVacuum`/`ChristmasChimes`/`UrbanStreet` 等 7 条主环境音资源名）—— **这些 `PrimaryResource` 串在运行时没有任何加载点**，`Resources/AiBA/Audio/` 下也只有 1 条通用 `crowd-basketball-game.mp3`，无任何馆专属环境音文件。

**结论**：TT-03 交付的 V3 引擎与 7 馆环境音差异化（床音切换、cue 轮转、`bedSources` 字典、`StopSlotAfter` 淡出）**全部停留在未接线代码**，比赛内 7 馆环境音 1:1 不成立 —— 只有「同一条观众循环 + 不同音量/音高」。这与 MARVIS-13/28 已记的 F07–F10 维持 ◐ 一致，本轮再次独立确认。

---

## 4. C3 · 真空馆抑制反向泄漏（P1，可复现的代码路径）

关键三处代码：

```
// A. 切场时设置抑制并 Stop 一次
TrainingGymAudioHaptics.cs:161  suppressAmbientInVacuum = profile.SuppressAmbientInVacuum;
TrainingGymAudioHaptics.cs:186  if (suppressAmbientInVacuum && ambienceSource.isPlaying) ambienceSource.Stop();

// B. 每帧音乐状态机 —— 不检查 suppressAmbientInVacuum
TrainingGymAudioHaptics.cs:276-283
    else {
        if (bgmSource != null && bgmSource.isPlaying) bgmSource.Stop();
        if (ambienceSource != null && crowdLoop != null && !ambienceSource.isPlaying) {
            ambienceSource.clip = crowdLoop;
            ambienceSource.Play();          // ← 无条件拉起
        }
    }
```

`SyncVenueAudioProfile()` 只在 `ActiveVenue` 变化时执行一次（`:157 if (!force && ActiveVenue == lastVenueId) return;`），而 `UpdateMusicState()` 每帧执行。因此进入 `SuppressAmbientInVacuum = true` 的场馆后：第 1 帧被 `Stop()`，**第 2 帧即被 `:279-282` 重新 `Play()`**，抑制永久失效。

`SuppressAmbientInVacuum = true` 的 7 个场馆（`VenueAudioProfile.cs:66-72`）：`CoastalOcean`、`KyotoRain`、`ArcticWind`、`RainforestCanopy`、`LunarVacuum`(Ambient=Empty, 0.0f, 双向 true)、`ChristmasChimes`、`UrbanStreet`。

其中 **`LunarVacuum` 为 P0 级观感缺陷**：月球馆在 Web 端是真空静默（Ambient=Empty、音量 0.0），Unity 端会持续播室内观众循环，属明确的比例/空间悖逆。其余 6 馆为「该静音而响」的弱化问题。

**修法**：`UpdateMusicState():279` 条件补 `&& !suppressAmbientInVacuum`；`LunarVacuum` 建议独立豁免（真空馆连 `crowd-boo`/`crowd-cheer` 也应禁用）。

---

## 5. C4 · 暂停 Duck 缺失

全工程无任何「暂停时降低音频音量并恢复」的实现：`TrainingGymAudioHaptics` 只读 `liveDriver.IsInMenu`（`:145`、`:266`）与 `IsMuted`（`:259`、`:289-291`），**不读 `IsGameplayPaused`**（`grep IsGameplayPaused` 在该文件 0 命中）。

后果：比赛暂停（`SetPaused`）期间，`UpdateMusicState` 的 `inMenu == false` 分支继续维持观众循环与 BGM 静默态不变，**环境音不 Duck**；同时 `HandleSnapshot` 仍会对新快照发 `PlayOneShot`（`:194-255`），若暂停期间快照继续发布，会出现「暂停但仍有哨声/进球音」。收件箱 A4 拍板仅要求诊断日志与解冻，未要求 Duck，故此项按 **P1 建议项** 记，不判违约。

---

## 6. C5 · 真机发声链路（✓）

| 环节 | 证据 | 判定 |
|---|---|---|
| Listener 存在性 | `EnsureAudioListener()`（`:73-89`）无 Listener 时自建；`AiBAVenueAudioEngineV3:269-279` 只告警 | ✓ 兜底闭环 |
| 静音残留解除 | `:94-95` 复位 `pause=false`、`volume<=0.01 → 1f` | ✓ |
| 诊断日志 | `:97 [AiBA-Audio] listeners=…, sampleRate=…, muted=…` | ✓（`muted` 值失真，见 D4） |
| 内置 Listener | `TrainingGym.unity` 内 `AudioListener` 计数 **0**（依赖运行时兜底） | 可接受，但场景无 Listener 时 `Awake` 顺序敏感 |
| 资源完备性 | `Resources/AiBA/Audio/` 12 个 mp3 齐备：`menu-basketball-dubstep`、`crowd-basketball-game`、`crowd-cheer-indoor-01`、`crowd-boo-01`、`swish-01/02`、`rim-miss-01`、`bounce-indoor-01`、`game-horn-01`、`start-whistle-01`、`shoe-squeak-01`、`nba-board-01` | ✓ 代码期望的 11 个 clip **全部存在**，`Resources.Load<AudioClip>("AiBA/Audio/"+name)` 路径正确 |
| 真机实际发声 | 无真机录音证据（本通道无录屏/录音能力） | ⏸ **未验证，不下结论** |

**⚠ 需推翻我上一轮的一条口头推断**：早期一度怀疑环境音资源缺失，实际核查 `ls Resources/AiBA/Audio/` 确认 12 个文件齐全、代码期望的 11 个 clip 全部命中，**资源不缺**。7 馆环境音的问题在 C2（引擎未接线）与 C3（抑制失效），不在资源。

---

## 7. 未覆盖 / 阻塞

1. **真机听感与音量曲线**：无录音、无设备界面操作能力，`devicectl` 无截图/录屏子命令，`idevicescreenshot`/`idb`/`ios-deploy` 未安装。未采集，未以编辑器推理替代。
2. **iOS 音频会话（AVAudioSession）类别**：工程内无 `AVAudioSession` 桥接、无 `UnityAudioSession` 配置代码，包内 `Info.plist` 音频后台模式无法在未构建前提下确认。A4 遗留的「iOS 音频会话根因未定位」本轮**未推进**。
3. **构建包含性**：`AiBAVenueAudioEngineV3.cs` 为未跟踪文件，1.0.22 (32) 包内不含（与 MARVIS-13 记录一致）。

---

## 8. 建议优先级

| 项 | 动作 | 归属 |
|---|---|---|
| P0 | `AiBAVenueAudioEngineV3` 接线或明确废弃（861 行死代码不可留到提审） | Codex / AGY |
| P0 | `LunarVacuum` 真空静默 | Codex |
| P1 | `UpdateMusicState():279` 补 `!suppressAmbientInVacuum` | Codex |
| P1 | 18 份 `Grk*Verify` + 16 份 `Tests/*Capture` 统一 batchmode 守卫 + 复位 | Codex / 各交付方 |
| P1 | 暂停 Duck（读 `IsGameplayPaused`） | Codex |
| P2 | D4 `IsMuted` 赋值上移至 `EnsureAudioListener()` 之前 | Codex |

**本项未修改任何产品代码、未提交 commit。**
