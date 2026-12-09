# iOS 1.0.34 (44) 真机发版记录

日期：2026-12-09。工作区：`codex/ios-g5-sync-20261207`。

## 已完成

- 独立提交 Grok 的三个渲染文件，提交 `a727feb8`，Agent/Model trailers 为 Grok / Grok Bot。只登记为 Build 44 渲染基准。
- Classic Rack Rush 五关目标已与 Web `src/config.js` 对齐。Easy 为 `18/26/36/48/62`，Normal 为 `20/30/42/56/72`，Hard 为 `22/34/48/64/80`。第六个终局关继续不设目标。此前普通难度第一关显示的 `0/10` 更正为 `0/20`。
- 版本升为 `1.0.34 (44)`。iOS 导出阶段在 Info.plist 写入 `AibaGitSha`，值取 iOS worktree 的 `git rev-parse --short HEAD`，脏工作区追加 `-dirty`。首页版本标记拼接此值。
- 关闭 `MARVIS-RECHECK-iPhone17ProMax`，状态为 Shutdown。
- Unity 6000.3.29f1 ARM64 iOS Release 工程导出成功，路径 `/private/tmp/aiba-build44-device/xcode`。最终推送后重新导出，Info.plist 已核对版本 `1.0.34`、build `44`、SHA `1bfec5b6`。代码提交 `76e4619b`，构建集成基线 `1bfec5b6`。

## 真机安装与声音

TigerBro `BCA54631-E11A-5B6C-8B62-2F2A7F47C9B4` 在线且已配对。本机有 Apple Development 证书，但 Xcode 没有其 Team 的账号登录状态，也没有 `com.aiba.basketball.dev` 的 provisioning profile。常规 archive 和开启 Xcode 自动签名的 archive 均失败，错误为 `No Account for Team "GUYTCBS83B"` 和找不到匹配 profile。44 号包未签名、未安装，不能报告真机播放是否有声。

已有音频实现仍按普通运行默认非静音，设置 `AVAudioSessionCategoryPlayback` 并激活；静音只在批处理或启动参数 `-aibaSilent/--silent` 下启用。本次无法在指定 iPhone 实际听音，待补签名后用正常启动运行并核验声音。

Xcode 日志位于 `/private/tmp/aiba-build44-device/unity.log` 和 `xcode-archive.log`。
