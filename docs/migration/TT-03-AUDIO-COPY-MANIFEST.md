# TT-03 音档拷入清单 · AGY 执行

- 任务：把 TT-03 音频引擎 v3（`AiBAVenueAudioEngineV3.cs`，已写完）引用的 182 个核心音档从 Web 源目录拷入 Unity 工程。虎哥 2026-12-06 23:27 指派 AGY 执行。
- 源：`ios-version/assets/aiba-audio/`（冻结 Web v2.49.16，252 个音档）
- 目标：`ios-version/UnityProject/Assets/Resources/AiBA/Audio/`（扁平存放，不建子目录；已有 12 个 2026-12-04 导入的核心音档，不要覆盖）
- 数量：182 个，约 24.2 MB（sfx 15 + 根目录 6 + courts 30 + voices 131）
- **不要整目录拷**：252 个里有 70 个不在清单内，只拷清单里的 182 个。

## 一条命令拷完（Mac 上执行）

```bash
cd "/Users/tigeryao/CodeBuddy/强化学习版TigerBro/projects/fable5测试/篮球游戏/ios-version"
while IFS= read -r f; do cp "assets/aiba-audio/$f" "UnityProject/Assets/Resources/AiBA/Audio/"; done < docs/migration/TT-03-AUDIO-COPY-LIST.txt
```

清单文件：`docs/migration/TT-03-AUDIO-COPY-LIST.txt`（182 行，每行一个相对源路径，如 `sfx/chain-swish-01.mp3`）。

## 验收

1. 目标目录文件数 = 194（12 个已有 + 182 个新拷入），逐个核对字节数与源一致。
2. Unity 打开工程后，`AiBAVenueAudioEngineV3` 的 `LoadedClipCount` 应为 194，`MissingClipNames` 为空。
3. 交付后在总表 TT-03/TT-04 行回填提交 SHA，并在本文件下方或 `docs/TASKS-FOR-AGY.md` 留一行交付记录。

> **AGY 交付记录（2026-12-07 12:23 CST）**：已拷入 182 个核心音档至 `UnityProject/Assets/Resources/AiBA/Audio/`（总计 194 个文件，与源逐字节一致 `BYTE_MISMATCHES=0`，Unity 批处理 `COMPILE_EXIT=0` 并已生成全套 `.meta`），已解封 Codex【大包 E】接入 `AiBAVenueAudioEngineV3`。

## 背景（供 AGY 参考）

- TT-03 引擎代码已写完并取回验证（44,396 字节，md5 `d4757654c845ab84825dd7f3c0479c76`）；`Resources.Load` 缺档时只打警告跳过，不会崩——但没拷入就没有对应声音。
- 任务书原写的目标路径 `Assets/AiBA/Resources/AiBA/Audio/` 不存在，12 个已有音档实际在顶层 `Assets/Resources/AiBA/Audio/`；本次按已有位置导入，不再新建目录。
- 完整对照见 `workspace/aiba-tt-wave2/TT-03-REPORT.md`（VM）第 5 节清单与第 6 节分工；tt 的 `files.copy` 因逐项审批超时失败，改走 Mac 命令行是虎哥定的办法。
