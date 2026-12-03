# aiBA Unity iOS 构建说明（IOS-01）

## 锁定工具版本

- **Unity Editor**：`6000.3.29f1`（需安装 `iOS Build Support` 模块）
- **Xcode**：本机 Xcode（导出产物位于 `UnityProject/Builds/iOS/Unity-iPhone.xcodeproj`，不入库）
- **网页对照基线**：`v2.49.16`（`71d350909d13859c5ad2626d4e6cedce5ad33c3c`）

## 目录与程序集边界

| 目录 | 程序集 | 负责人 | 约束 |
| :--- | :--- | :--- | :--- |
| `Assets/AiBA/Contracts/` | `AiBA.Contracts` | Codex | 纯 C#（`noEngineReferences: true`） |
| `Assets/AiBA/Gameplay/` | `AiBA.Gameplay` | Codex | 纯 C#（`noEngineReferences: true`），仅引用 `AiBA.Contracts` |
| `Assets/AiBA/Bootstrap/` | `AiBA.Bootstrap` | Codex | 装配 `Contracts` 与 `Gameplay` |
| `Assets/AiBA/Platform/` | `AiBA.Platform` / `AiBA.Platform.Editor` | Codex | iOS 原生桥接与命令行构建脚本 |
| `Assets/Plugins/iOS/` | 原生插件 | Codex | Objective-C / Swift 插件 |
| `Assets/AiBA/Runtime/` | `AiBA.Runtime` | Antigravity | 触控适配、快照驱动、角色运动 |
| `Assets/AiBA/Content/` | 资源目录 | Antigravity | 场景、Prefab、材质、模型、动画 |
| `Assets/AiBA/Presentation/` | `AiBA.Presentation` | Antigravity | HUD、菜单、结果页、演出 |
| `Assets/AiBA/Tests/Gameplay/` | `AiBA.Tests.Gameplay` | Codex | EditMode 纯 C# 单元测试 |
| `Assets/AiBA/Tests/Integration/` | `AiBA.Tests.Integration` | Codex | PlayMode 集成回归 |
| `Assets/AiBA/Tests/Presentation/` | `AiBA.Tests.Presentation` | Antigravity | PlayMode 场景、角色与 UI 验证 |

## 一键导出 Xcode 工程

```bash
cd UnityProject
bash BuildTools/build-ios.sh
```

可选环境变量：
- `AIBA_UNITY_BIN`：覆盖默认 Unity `6000.3.29f1` 路径
- `AIBA_UNITY_BUILD_LOG`：覆盖日志输出路径（默认 `UnityProject/Logs/ios-export.log`）

## 用 Xcode 验证原生编译

从 Unity 工程目录运行，使用上一步生成的工程。

```sh
/Applications/Xcode.app/Contents/Developer/usr/bin/xcodebuild \
  -project Builds/iOS/Unity-iPhone.xcodeproj \
  -scheme Unity-iPhone -configuration Release \
  -destination 'generic/platform=iOS' \
  -derivedDataPath Builds/XcodeDerivedData CODE_SIGNING_ALLOWED=NO build
```

2026-12-03 已用 Xcode 26.6 验证 TrainingGym 构建，产物为 `Release-iphoneos/aiBABasketball.app`，可执行文件为 arm64。第 IOS-02 项记录签名、安装、启动和实体机上的生命周期验证。

## 签名与凭据安全红线

- **禁止任何 Apple Team ID、Provisioning Profile、证书（`.p12`/`.cer`/`.mobileprovision`）或 `ExportOptions.plist` 入库**。
- `IosBuildPipeline.cs` 每次导出均显式清空 `appleDeveloperTeamID` 与 `iOSManualProvisioningProfileID`，并关闭自动签名持久化。
- 实机安装时在本地打开 `UnityProject/Builds/iOS/Unity-iPhone.xcodeproj`，于 Xcode `Signing & Capabilities` 中选择个人/团队开发账号完成本地签名并安装至实体 iPhone（属于 `IOS-02` 验收项）。
