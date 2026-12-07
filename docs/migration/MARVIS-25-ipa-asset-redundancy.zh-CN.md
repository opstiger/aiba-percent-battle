# MARVIS-25 · iOS 包体与 StreamingAssets / Resources 资产冗余审计

- **执行**：Marvis（只读审计）
- **基线**：`g5-full-migration` @ `becf6a92`；构建产物 `UnityProject/Builds/NightSprint-iOS`（mtime 2026-12-06 23:12，`1.0.22 (32)`）
- **结论**：**NEEDS FIX**（P0 × 1 / P1 × 2 / P2 × 1）

## 1. 体积总账

| 位置 | 体积 | 说明 |
| --- | ---: | --- |
| `UnityProject/Assets/AiBA/Resources` | **1841.1 MiB** | 全部随包资源根目录 |
| ├ `…/Venues/*/Meshes` | **1774.2 MiB**（96.4%） | indoor 484.9 / theater90s 483.2 / walkingCastle 278.1 / christmasEve 222.8 / rainforest 186.8 / flowerCourt 103.4 / lunarCrater 13.0 |
| ├ `…/Venues/*/Textures` | 56.5 MiB | 262 张贴图 |
| └ `…/Audio` | 12 mp3 | 见 §3 |
| `UnityProject/Assets/StreamingAssets/AiBA/Videos` | **3.9 MiB** | 5 条 `-lite.mp4`（a03 0.6 / j23 0.8 / k24 0.6 / t01 0.8 / v15 0.5） |
| 构建 32 载荷 `Data/` | 1190 MiB | `resources.assets` 901 MiB + `resources.assets.resS` 272 MiB + sharedassets 8.7 MiB + Managed 2.5 MiB |

**P0：`Resources` 全量打包**。7 馆 Mesh 1774 MiB 无按需加载、无 Addressables/AssetBundle、无按馆分包 → 单包体积与内存峰值不可控，也无法做「只下当前馆」的资源调度。

## 2. 贴图压缩（P1）

`grep textureCompression` 统计 `Resources/AiBA/Venues` 下 262 张 `.png.meta`：**255 张为默认自动压缩（值 0）、7 张小图另有设置**；全仓**无任何平台覆盖块**（`grep -rl "textureCompression: 3"` 零命中 → 无 ASTC 显式指定）。

后果：iOS 侧压缩格式由 Unity 默认决定，同一批贴图在编辑器与设备上可能走不同格式，`56.5 MiB` 源体积在设备端可能翻倍。**建议**：对 7 馆大贴图统一 `ASTC 6x6`（法线/遮罩走 `ASTC 4x4` 或 `ETC2`），并对 UI 贴图关闭 mipmap。

## 3. 7 馆音频（P1，与 MARVIS-22 C2 同源）

- `Assets/Resources/AiBA/Audio/` 与 `Assets/AiBA/Resources/AiBA/Audio/` **各 12 个同源 mp3**：`shoe-squeak-01 / crowd-basketball-game / game-horn-01 / menu-basketball-dubstep / swish-01 / swish-02 / crowd-cheer-indoor-01 / bounce-indoor-01 / crowd-boo-01 / start-whistle-01 / rim-miss-01 / nba-board-01`。
- **仓库内不存在任何馆专属目录**（`grep -c . Audio` 无子目录）：`VenueAudioProfile.cs` 声明的 7 条 `PrimaryResource` 在磁盘上无对应文件，运行时只能退回同一个 `crowd-basketball-game` 叠加 volume 0.20–0.34 / pitch 0.96–1.05。
- 冗余：同一批 12 个 mp3 在 `Assets/Resources/` 与 `Assets/AiBA/Resources/` **双份落盘**（两处 `Resources` 合并后会双打包），属明确可删的重复资产，建议保留一处。

## 4. 封面视频（P2）

- 5 条 `cover-*-lite.mp4` 已进 `Assets/StreamingAssets/AiBA/Videos/`，总 3.9 MiB，与 `MenuCoverVideoPlayer.cs:16-20` 的候选清单**逐名匹配**（a03/j23/k24/t01/v15）→ MARVIS-12 报告的 E1/E2 在源码侧已闭合。
- **但构建 32 不含任何 StreamingAssets**：`Builds/NightSprint-iOS/Data/Raw` 与 `*.app` 均不存在，`Info.plist` 亦无相关条目 → 现包（若以 `Data` 直推）封面视频缺失。**下次必须全量导出并确认 `Data/Raw/AiBA/Videos` 出现**，否则 F05 仍判未完成。

## 5. 孤儿资产

- `Resources.Load` 独立路径共 56 条；音频侧代码期望 11 个 clip，磁盘 12 个 → **`menu-basketball-dubstep` 等 1 个未被路径引用**（是否随菜单使用待确认，暂不判孤儿）。
- 7 馆 Mesh/Textures 目录与 `VenuePresetManager` 的 prefab 名一一对应，**未发现明显无引用整目录**。
- 无 `.mp4`/`.webp` 重复留存在 `Assets`（webp 兜底图仅存在于仓库 `assets/aiba-covers/`，不入包）。

## 6. 瘦身清单（按收益排序）

| # | 动作 | 预期收益 | 风险 |
| --- | --- | --- | --- |
| 1 | 7 馆 Mesh 移出 `Resources`，改按馆 AssetBundle/Addressables 按需下载 | −1.5 GiB 首包，内存峰值可控 | 中（需加载器改造） |
| 2 | 删除 `Assets/Resources/AiBA/Audio` 与 `Assets/AiBA/Resources/AiBA/Audio` 二者之一 | 重复音频体积的一半 | 低 |
| 3 | 7 馆大贴图统一 ASTC 6x6 + UI 关 mipmap | 设备端显存/包体下降 | 低 |
| 4 | 补齐 7 馆专属环境音并复用压缩参数 | 无体积收益，修 1:1 | — |

## 7. 复现命令

```bash
cd /Users/tigeryao/CodeBuddy/强化学习版TigerBro/projects/fable5测试/篮球游戏/ios-version
du -sh UnityProject/Assets/AiBA/Resources                              # 1.8G
du -sh UnityProject/Assets/AiBA/Resources/AiBA/Venues/*/Meshes | sort -rh
grep -rc "textureCompression: 0" UnityProject/Assets/AiBA/Resources/AiBA/Venues --include=*.meta | head
ls UnityProject/Assets/StreamingAssets/AiBA/Videos
ls UnityProject/Builds/NightSprint-iOS/Data                            # 无 Raw
du -sh UnityProject/Builds/NightSprint-iOS/Data/resources.assets*
find UnityProject/Assets -name "*.mp3" | sed 's|.*/||' | sort | uniq -c | sort -rn | head -3
```
