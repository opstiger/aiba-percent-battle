# MARVIS-26 · Git 尾注、版本号与 App Store 提审元数据终检

- **执行**：Marvis（只读审计）
- **基线**：`g5-full-migration` @ `becf6a92`；最近 60 次提交
- **结论**：**NEEDS FIX**（P1 × 1 / P2 × 2）；尾注格式 60/60 合规，但 45% 填的是占位符，版本号与 CHANGELOG 未同步，无 `1.0.23 (33)` 构建产物

## 1. 尾注合规性（格式 ✓ / 内容 P2）

`git log -60 --format=%(trailers:key=Agent,valueonly)…` 统计：

| 维度 | 结果 |
| --- | --- |
| 同时含 `Agent:` 与 `Model:` | **60/60**，无空值、无缺失 |
| `Agent` 取值分布 | `Grok` 20、`QoderCN` 20、`Antigravity` 10、其余 10 项（多点名混填） |
| `Model` 取值分布 | `unreported` **27（45%）**、`Qoder` 23、`Gemini 4 Neon` 10 |

**P2**：27 次提交的 `Model:` 字面写 `unreported`。格式合规但语义为空 —— 违反公告板「尾注须可追溯」的实质要求，建议改成实际模型名或明确 `n/a` 并加说明。

**另**：10 份提交的 `Agent:` 尾注出现一次提交内多值（`Antigravity, Antigravity, Antigravity, Grok, …` 型），说明有 agent 把整段历史尾注重复写入单条提交，属生成脚本拼接错误，建议清理规则。

## 2. 版本号（P1）

| 位置 | 当前值 | 期望 |
| --- | --- | --- |
| `UnityProject/ProjectSettings/ProjectSettings.asset:150` | `bundleVersion: 1.0.23` | 1.0.23 ✓ |
| 构建 `Builds/NightSprint-iOS/Info.plist` | `CFBundleShortVersionString 1.0.22` / `CFBundleVersion 32` | **仍为 32** |
| 构建 `Builds/G5Merge31/UnityFramework/Info.plist` | 1.0 build 31 | 旧 |
| 构建 `Builds/iOS/Info.plist` | 1.0.0 build 12 | 旧 |

→ `becf6a92` 只是把**源码版本号**提到 1.0.23，**没有任何 33 的 Xcode 导出产物**：`Builds/` 最新目录 `NightSprint-iOS` mtime `2026-12-06 23:12`，`NightSprint-iOS-Derived` 虽在 12-07 07:38 被触碰但 `Info.plist` 中版本与构建号均为 `None`（派生工程非成品包）。**「1.0.23 (33) 集成包」目前不存在**。

## 3. CHANGELOG 同步（P2）

`CHANGELOG.md` 顶部仍为 `[Unreleased]`，**无 `1.0.22` / `1.0.23` 条目**，而构建已出到 32、源码已到 1.0.23 —— 版本台账与产出脱节。

## 4. iOS 提审元数据

`Builds/NightSprint-iOS/Info.plist`：

| Key | 状态 | 判定 |
| --- | --- | --- |
| `NSCameraUsageDescription` | `'aiBA uses the front camera to recognize your shooting motion during play.'` | ✓ 齐备 |
| `NSMicrophoneUsageDescription` | ABSENT | ✓ 需要（无麦克风 API 调用） |
| `NSPhotoLibraryAddUsageDescription` | ABSENT | ✓ 需要（全仓 `PhotoLibrary/SaveToPhoto/UIImageWriteToSavedPhotosAlbum` 零命中，回放导出写沙盒） |
| `NSPhotoLibraryUsageDescription` | ABSENT | ✓ 同上 |
| `UIRequiredDeviceCapabilities` | ABSENT | 允许部署（建议显式声明 `arm64` + `metal`） |
| `NSMotionUsageDescription` | ABSENT | 现状可接受（`Input.gyro` 与 `CMMotionManager.DeviceMotion` 不需该 key；仅 `CMMotionActivity`/气压计需要）。若后续接入活动识别须补 |

权限文案与实际 API 面一致，**未发现提审级硬缺陷**。

## 5. 复现命令

```bash
cd /Users/tigeryao/CodeBuddy/强化学习版TigerBro/projects/fable5测试/篮球游戏/ios-version
git log -60 --format='%(trailers:key=Agent,valueonly)|%(trailers:key=Model,valueonly)' | sort | uniq -c | sort -rn | head
grep -n "bundleVersion" UnityProject/ProjectSettings/ProjectSettings.asset
for p in UnityProject/Builds/*/Info.plist UnityProject/Builds/*/UnityFramework/Info.plist; do
  echo "== $p"; /usr/libexec/PlistBuddy -c "Print :CFBundleShortVersionString" "$p" 2>/dev/null; \
  /usr/libexec/PlistBuddy -c "Print :CFBundleVersion" "$p" 2>/dev/null; done
head -20 CHANGELOG.md
grep -rn "PhotoLibrary\|UIImageWriteToSavedPhotosAlbum\|CMMotionManager" --include=*.cs UnityProject/Assets | wc -l   # 0
```
