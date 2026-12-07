# TT-09 完成报告 · 7 大主打球馆精选音频包导入工具

- 任务：TT-09（Day-2 队列第 2 项）· 7 大主打球馆精选音频包导入工具
- 执行：Muse (tt) 子 agent，2026-12-07 07:46 CST
- 授权：虎哥 2026-12-07 07:35 确认 Wave 3–6 都做，从 TT-05 开始；TT-09 为 Day-2 队列第 2 项
- 状态：**工具已写好并自查通过，但未落盘 Mac——`Assets/AiBA/Editor/` 目录新建需 Mac 端审批，审批超时未通过，目录未建，`files.write` 失败。见 §5。**

## 1. 交付物（VM 已备好，待 Mac 审批后写盘）

| 文件 | 字节 | md5 | 说明 |
|---|---|---|---|
| `workspace/aiba-tt-wave2/AudioAssetSyncTool.cs` | 17,561 | `2d6433cfb420d0a3c864c41c9e050dc2` | 工具本体，目标 `UnityProject/Assets/AiBA/Editor/AudioAssetSyncTool.cs` |
| `workspace/aiba-tt-wave2/AudioAssetSyncTool.cs.meta` | 60 | `18d4e488c362e418267ec4cf5960e9ce` | 新 GUID `18bf4702a9f74942b884d14d7050d673`（同 TT-03 的 60 字节极简格式） |

## 2. 核实依据

- V3 引擎：从 Mac 取回 `AiBAVenueAudioEngineV3.cs`，44,399 字节，md5 `c7d6f322380bf9b86d0f3539287a66cc`（AGY 修复后版本）。已读其 `VenueBeds` 表（8 场）、`SurfaceFor` 表（脚步/球面）、`CommentaryPools` 表（36 个事件池）、`FixedLines` 表（25 组固定台词）、`PlayCourtCrowd`（场地人群）。
- 清单：TT-03 报告 §5 逐项核对，182 个文件共 25,387,836 字节（24.21 MB）；分组：sfx 15（459,176）、根目录 6（1,194,861）、courts 30（3,113,589）、voices 131（20,620,210）。
- Editor 布局：`Assets/AiBA/` 下无 `Editor/`（Bootstrap/Content/Contracts/Gameplay/Platform/Presentation/Resources/Runtime/Tests）；`Assets/` 下也无 `Editor/`（只有 AiBA/Plugins/Resources/StreamingAssets）。按 AiBA 模块布局新建 `Assets/AiBA/Editor/`。

## 3. 精选集（136 文件，14,750,348 字节 = 14.07 MiB，< 18,000,000 预算，余量 3,249,652 字节）

7 馆 = Indoor/NBA、Theater90s/复古、LunarCrater/月球、FlowerCourt/天山、WalkingCastle/城堡、Rainforest/雨林、ChristmasEve/圣诞。原则：保留 V3 引擎在 7 馆流程里今天能播的一切；其余省掉。

| 组 | 文件 | 字节 | 内容 |
|---|---|---|---|
| A. 投篮 SFX | 15 | 459,176 | 链网/软网分化全套 + 篮板/弹跳 |
| B. 人群 + 终场 | 3 | 398,865 | crowd-cheer-stadium、crowd_final_make/miss_01 |
| C. 环境床 | 11 | 2,022,767 | 天山风+鸟、城堡风/脚步/蒸汽/牧场、雨林昼/夜、月球服/静电、圣诞铜铃 |
| D. 场地一次性音 | 16 | 692,098 | 脚步（木/草/林/月）+ 球面（硬/软/月尘）+ 手/喘息/落地/喝彩/场边 |
| E. 解说事件池（36 池） | 85 | 9,314,714 | contest 28、rack clear/fail 8、speed100 13、final_shot 5、pose 6、lastshot 25 |
| F. 赛前倒数 | 6 | 1,862,728 | pre_countdown street 3 + wild 3 |
| **合计** | **136** | **14,750,348** | |

注：月球床（moon-suit 241,205 + lunar-space-static 193,140）虽被 Unity 真空配置（`SuppressAmbientInVacuum`）当前压住仍列入——V3 床表有该场记录，配置翻转后无需再导；再省可剔，省 434,345 字节。

## 4. 筛掉清单（46 文件，10,637,488 字节 = 10.14 MiB）

### (a) 非主打场馆专用（6 文件，1,194,720 字节）

| 文件 | 字节 | 原因 |
|---|---|---|
| `rain-light-loop.mp3` | 731,204 | RainyCourt（雨场）专用床，非 7 馆 |
| `courts/coast-surf.mp3` | 313,100 | MedCliff/ShonanCoast/Beach 海岸床 |
| `gull-call.mp3` | 32,108 | MedCliff/ShonanCoast/Beach 海鸥 |
| `ocean-waves-loop.mp3` | 32,684 | BeachSunset 专属 |
| `courts/foot-asphalt.mp3` | 12,716 | MedCliff 沥青脚步 |
| `courts/sideline-cheer.mp3` | 72,908 | MedCliff 人群欢呼（7 馆无人用：花田用 rural-cheer，室内/剧院用 arena-fan-shout） |

### (b) 固定台词解说（40 文件，9,442,768 字节）

`PlayFixedLine` 在当前集成里没有任何引擎内调用方（仅为暴露给驱动的公开 API），而 36 个事件池已覆盖每个玩法时刻（开赛、花球架、终场 10 秒、晋级、夺冠、百分里程碑、姿势、Last Shot 全事件、赛前倒数）。以后要加时，把文件加进工具清单重跑同步即可。

- 通用：dj_02_en、dj_03_en、dj_04_en、dj_05_en、dj_07_en、dj_08_en；p_01_en、p_02_en、p_03_en、p_04_en、p_05_en、p_06_en、p_07_en、p_08_en、p_10_en、p_12_en（16 个，3,377,984 字节）
- 对手赛前/反应：r_pre_01–06（1,625,110）、r_ot_01–05（979,420）
- 嘲讽：dj_c_01–06（998,664）
- 连中/命中喊话：dj_mk5_02_en、dj_ms5_05_en、p_mk5_04_en、p_mk8_02_en、r_mk8_03、r_ms8_01、r_t_05（2,461,590）

## 5.  blocker：Mac 端建目录审批超时（待处理）

- `Assets/AiBA/` 下无 `Editor/`，`files.write` 要求目录先存在，报错 `invalid_params`，两次写入均未执行。
- 按提示调 `files.mkdir`（`Assets/AiBA/Editor`，`create_intermediates: true`），返回 `temporarily_unavailable`：Mac/手机端审批未在时限内作答，可能仍挂在用户设备上；按工具要求未自行重试。
- 随后 `files.list` 复核：`Assets/AiBA/` 仍为原 18 项，无 `Editor/` 目录，审批未通过。
- 恢复办法：虎哥在 Mac/手机上放行待批的 `files.mkdir` 审批（或在 Mac 上手动新建 `UnityProject/Assets/AiBA/Editor/`），然后重发两次 `files.write`（VM 路径见 §1），再取回副本核对 md5。

## 6. 工具设计

- 菜单：`AiBA/Audio/Sync Curated Venue Audio Pack (TT-09)`；核心方法 `SyncAndReport()`（公开，可供 EditMode 测试调用），返回自检报告文本并写日志。
- 源：`Application.dataPath + "/../../assets/aiba-audio"`（即 `ios-version/assets/aiba-audio/`）；目标：`Assets/Resources/AiBA/Audio/`（扁平存放）。已存在文件跳过不覆盖；大小不一致的已存在文件只报警告、不覆盖；源缺失逐项列出；源大小与清单不符报 drift 警告。
- 同步后 `AssetDatabase.Refresh()`，Unity 自动生成 `.meta`。
- 自检报告逐项输出：已在/新拷入/缺失/大小不一致/源漂移 + 现有字节数 + 是否 < 18 MB + 目标目录文件数（12 个旧核心文件 + 本次拷入 + AGY 全量拷入的如已在均计入）。
- **AudioListener.volume 只读不写**：工具内无任何 `AudioListener.volume =` 赋值（grep 已核实，仅字符串里的报错文案含 `volume == 0`）；自检枚举场景内全部 AudioListener 并记录各自 volume，任一为 0 即报红字 ERROR；场景内无 AudioListener 则报 WARNING（NIGHT-01 兜底应补）。真机发声自检由 Codex/AGY 在真机上做。
- 自查：`{}`/`()`/`[]` 全部配平（差值 0），引号成对，136 条清单与 TT-03 报告 §5 逐项对过字节数；`FindObjectsByType<AudioListener>` 用法与 V3 引擎自身一致。

## 7. 未声称事项

- **未声称编译通过**：VM 无 Unity，无法编译；待 Codex/AGY 在 Unity 里编译验证。
- **未声称真机验证通过**：无真机测试；音量自检仅限编辑器场景内读数。
- **未 git 提交**：Mac 上跑不了命令，不提交。

## 8. Codex/AGY 接下来要做的事

1. 放行 Mac 端 `files.mkdir` 审批（或手动建 `Assets/AiBA/Editor/`），通知 tt 重发 §1 两个文件；tt 取回核对 md5。
2. Unity 内编译验证（重点：`(string RelPath, long ExpectedBytes)[]` 元组数组、`FindObjectsByType`、`AssetDatabase.Refresh`）。
3. 在编辑器跑菜单 `AiBA/Audio/Sync Curated Venue Audio Pack (TT-09)`，核对自检报告：136 项、缺失 0、现有字节 < 18 MB、AudioListener volume 全 > 0。
4. 真机跑自检确认无 `AudioListener.volume = 0` 泄漏（TT-03 引擎 + Haptics 分工不变）。
5. git commit（工具 + .meta；注意 AGY 的 182 文件全量拷入如已完成，同步工具会报 136 项全部“已在”，属正常——工具价值在可重复与可核查）。
