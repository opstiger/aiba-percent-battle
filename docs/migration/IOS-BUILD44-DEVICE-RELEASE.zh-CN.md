# iOS 1.0.34 (44) 真机发版记录

日期：2026-12-09。工作区：`codex/ios-g5-sync-20261207`。

## 已完成

- 独立提交 Grok 的三个渲染文件，提交 `a727feb8`，Agent/Model trailers 为 Grok / Grok Bot。只登记为 Build 44 渲染基准。
- Classic Rack Rush 五关目标已与 Web `src/config.js` 对齐。Easy 为 `18/26/36/48/62`，Normal 为 `20/30/42/56/72`，Hard 为 `22/34/48/64/80`。第六个终局关继续不设目标。此前普通难度第一关显示的 `0/10` 更正为 `0/20`。
- 版本升为 `1.0.34 (44)`。iOS 导出阶段在 Info.plist 写入 `AibaGitSha`，值取 iOS worktree 的 `git rev-parse --short HEAD`，脏工作区追加 `-dirty`。首页版本标记拼接此值。
- 关闭 `MARVIS-RECHECK-iPhone17ProMax`，状态为 Shutdown。
- Unity 6000.3.29f1 ARM64 iOS Release 工程导出成功，路径 `/private/tmp/aiba-build44-device/xcode`。最终推送后重新导出，Info.plist 已核对版本 `1.0.34`、build `44`、SHA `1bfec5b6`。代码提交 `76e4619b`，构建集成基线 `1bfec5b6`。

## 真机安装与声音

TigerBro `BCA54631-E11A-5B6C-8B62-2F2A7F47C9B4` 在线且已配对。首轮失败是 Team ID 配错：Xcode 登录的 Personal Team 是 `6XK2F34XNV`，而本机现有证书所属 Team 为 `GUYTCBS83B`。使用前者和 Xcode 自动签名后，archive 成功，生成 `com.aiba.basketball.dev` 的 iOS Team Provisioning Profile。安装回报 success，`devicectl device info apps` 核实设备上的 `aiBA Basketball` 为 `1.0.34 / 44`。普通模式已启动成功，启动参数不含 `-aibaSilent` 或 `--silent`。

音频实现按普通运行默认非静音，设置 `AVAudioSessionCategoryPlayback` 并激活。已在正常启动路径启动首页音乐。当前 devicectl 不提供扬声器输出回采，无法远程确认物理听感；需用户听取 TigerBro 首页音乐确认是否出声。

Unity 与 Xcode 日志位于 `/private/tmp/aiba-build44-device/unity.log`、`xcode-archive-personal.log`；安装和启动回执在同目录的 `install.json`、`launch.json`。
