# MARVIS-27 · `1.0.23 (33)` 集成真机包放行终审

- **执行**：Marvis（只读审计）
- **基线**：`g5-full-migration` @ `becf6a92`
- **裁决**：🔴 **红灯 —— 不放行装机**（无 33 包 + 待复核修复项在仓库中不存在）

## 1. 放行前置项核对

| # | 前置条件 | 实际状态 | 判定 |
| --- | --- | --- | --- |
| 1 | `1.0.23 (33)` 集成包存在且可安装 | `Builds/` 最新成品 `NightSprint-iOS` = `1.0.22 (32)`，mtime 2026-12-06 23:12；`becf6a92` 仅改 `ProjectSettings.asset` 的 `bundleVersion`，**无 33 导出**（`Data/Raw` 不存在、无 `.app`） | ❌ |
| 2 | Codex `CDX-01 / CDX-02` 已合入 | `git log --all --grep='CDX-01\|CDX-02'` **零命中** | ❌ |
| 3 | Grok `GRK-20 / GRK-21` 已合入 | `git log --all --grep='GRK-20\|GRK-21'` **零命中**（仅 GRK-18 `d3218a9c`、GRK-19 `b849ec2c` 在仓库） | ❌ |
| 4 | AGY `MARVIS-14 / 15` 修复已合入 | `7490a2e5`（`feat(MARVIS-14/15): …`）存在 ✓ | ✅ 已合入，**但未复检、未入包** |
| 5 | 上一轮 P0 未闭合项已修 | MARVIS-17 六帧实拍非视觉证据、MARVIS-18 城堡零接线、MARVIS-19 `ApplyScoreProgression` 运行时零调用 —— 三项仍为 NEEDS FIX，本轮未见对应修复提交 | ❌ |
| 6 | 尾注合规 | 60/60 双尾注（27 份 `Model: unreported`） | ⚠️ 格式过、语义瑕疵 |
| 7 | 提审元数据 | 相机文案齐备，其余权限与实际 API 面一致 | ✅ |
| 8 | 新发现 P1 | 物理球径仍 0.32（视觉 0.2496）、三分赛 25 球 vs Web 27、左手穿球 1.6 cm、右手浮空 3.5 cm、`HeroVenueLightingMatcher` 暂停期每帧 MPB 重写 | ❌ |

## 2. 判红依据（排序）

1. **P0 · 无包可放**：任务要求终审 `1.0.23 (33)`，仓库里不存在该构建。`becf6a92` 是「版本号提前 bump」的空提交性提交，若不重新出包，装机即仍是 1.0.22 (32)，Day-2 全部修复对用户不可见。
2. **P0 · 三项修复无提交可审**：`CDX-01/02`、`GRK-20/21` 在 `--all` 范围内零命中，意味着 MARVIS-17/18/19 的 P0（城堡奇观零接线、月球演化无驱动源、实拍非视觉证据）在代码层面**没有任何修复动作**。
3. **P1 · `7490a2e5` 未复检**：MARVIS-14 的运镜时长（2.20 s vs Web 4.30 s）、FOV pin/还原、自创 0.95 s 品牌幕布，MARVIS-15 的 `#courtTools` 74×36 中文 vs 38×38 纯图标、球点 5/12 px vs 7/9 px、积分卡 4 档 vs 五维七档 —— 该提交是否逐条修完本轮未复检。**合入 ≠ 达标**。
4. **P1 · 新闭环缺陷**：物理/视觉球径不同步（未见接触即反弹）、三分赛球数 25≠27、手掌姿态穿模与浮空、暂停期每帧 MPB 重写。任一条都够真机验收被驳回。

## 3. 转黄灯的最小条件

1. 全量导出并生成 `1.0.23 (33)`，`Info.plist` 实测 `CFBundleShortVersionString=1.0.23` / `CFBundleVersion=33`，且 `Data/Raw/AiBA/Videos/cover-*-lite.mp4` 存在（封面视频随包）。
2. `CDX-01/02`、`GRK-20/21` 实际合入，并附 MARVIS-17/18/19 三项 P0 的复现证据（运行时接线断言 / 非 Editor 强推的画面）。
3. 物理球半径与视觉直径对齐（`IndoorBallFlight.BallRadius` 同步为 0.1248 或改由 `VisualDiameter/2` 派生）。
4. 三分赛球数修到 27 或给出「25 为刻意设计」的书面拍板。

## 4. 转绿灯（可装机验收）的最小条件

在黄灯四项之外，追加：

5. 真机（iPhone 17 Pro Max）竖屏录屏或 Play Mode 逐帧证据，覆盖：暂停冻结、切场零残留、甜区连续 50 投、压哨结算、城堡/月球奇观运行态。
6. `MARVIS-14/15` 修复项的逐条复检报告（口径对齐 Web 冻结版 `71d3509`）。

## 5. 复现命令

```bash
cd /Users/tigeryao/CodeBuddy/强化学习版TigerBro/projects/fable5测试/篮球游戏/ios-version
git log --oneline --all --grep='CDX-01\|CDX-02\|GRK-20\|GRK-21'      # 空
git show --stat becf6a92 | head -20                                   # 仅版本号
ls -la UnityProject/Builds/NightSprint-iOS/Info.plist UnityProject/Builds/NightSprint-iOS/Data | head
/usr/libexec/PlistBuddy -c "Print :CFBundleVersion" UnityProject/Builds/NightSprint-iOS/Info.plist   # 32
```
