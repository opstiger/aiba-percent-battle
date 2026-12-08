# Wave 1 核心任务真源与复核

基线 `23ecbf65`。冻结 Web `71d3509`。实现 Codex / gpt-6.2-sol，独立复核 Marvis。

| 任务 | Web 行为与资源 | 正式入口、最终写入者与验证 |
| --- | --- | --- |
| P0-01/02 | `src/presentation/pregame.js:491,570-657` 引用 T 台 `dunk_air_jordan`。`src/lab/tripo-avatar.js:472-485,1060-1104` 以采样旋转乘静态蒙皮绑定位旋转，按父骨当前朝向转入局部空间。复用 `assets/dance/*.json` 在 Unity Resources 的既有导入。 | 正式赛前控制器选片。程序姿态先写，MotionPackPlaybackDriver 晚更新按父→子写骨，脚底修正后刷新同一持球对象。无法绑定时保留程序动作。花球保留程序基础跳投。复验开场起跳至落地和花球出手，逐帧观察躯干、双膝与踝。 |
| P0-03 | `src/lab/tripo-avatar.js:313-354` 只保留三个顶点的最大权重骨都在 ForeArm/Hand 子域的面，重用角色蒙皮、材质和骨架。`:1000-1024` 双手随实际手腕与持球姿态跟随。 | 复用 23 号等已入库模型及材质。骨骼与手球交接保持 `0c6fc6e1` 之后的既有顺序。相机负责切机位后的全身显隐，1650 的 1P 显示层只写裁切渲染器显隐。复验 23 号第一人称接球、蓄力、出手压腕及第三人称切回。 |
| P0-04 | `src/modes/rack-rush.js:246-257,325-346,430` 使用场地坐标和按难度的闯关表。`src/config.js:10-16` 冻结 Web 的数字与本轮派单数字存在差异。本轮采用明确指定的 10/20/36/49/62。 | 正式菜单已把五点传入 session。由场地站位同步消费 session 的 ActiveSpotIndex。计分和晋级由 ClassicRackRush 写入。验收左翼和其余点位，核对规则快照和各关结算。现有菜单中的旧晋级文案在 Marvis 的 UI 文件域。 |
| P0-05 | 冻结 Web 音频按音乐、环境、场地脚/球、命中反馈、观众与播报通道执行。Unity 使用 `Resources/AiBA/Audio` 既有音源和场馆引擎。 | iOS 音频会话使用 playback。普通启动沿用默认非静音及玩家保存的显式静音选择。显式静音参数专用于静音采样。复验普通启动、开赛、运球、进球、观众反馈和播报，记录各段电平与 Web 同段对照。 |
| P0-07 | 冻结 Web 正式对局无 `Shot #N Released` 诊断提示。 | 就地限制 `RackRushScenePresenter` 诊断写入。飞球可见与出手事件仍走原分支。用 Release 模拟器实际出手和 OCR 验证。 |

本轮不涉及 DOM/CSS 改动。正式验证入口、坐标和画面使用冻结 Web 正常按钮及同场同视角模拟器录屏。玩家体验判定由 Marvis 签署。

## Marvis 独立复核交接

代码候选 `b1ba0942`（`8c40e897` 只清理音频导入元数据空格），分支 `origin/codex/ios-g5-wave1-core`，版本 1.0.31 (41)。在正式入口选择 23 号、室内馆、经典闯关与左翼 45°。采集开场整段、第一人称连续持球和松手、球架最后一颗花球，以及结算。再跑其余四个点位。请使用无头模拟器真实输入录屏并与冻结 Web 同条件对照，在台账记录判定和仍存在的差距。

23 号 Web GLB 与 Unity FBX 检出对应腕部及指骨命名。冻结资产可见的手指几何、护腕和腕部跟随须以实拍判定。源码中 BGM、倒计时语音、哨声、喊麦、解说、刷网与打铁样本均能找到。冻结 Web 的菜单切换、开赛和选人确认样本已复用。选人确认触发点属 Marvis 的 UI 文件域。音频采集使用正常启动，保留播放器的显式静音偏好，记录与 Web 同事件区间的电平。约 -17 dB 的对齐以实录为准。

### 已采基准

- 2026-12-08 用静音 Chrome 在冻结 Web `71d3509` 通过首页和更衣室选择 23 号、全明星、左翼 45°。投篮机进入 `rackrush`，记录 `spot=1`，按住并松手出球。素材位于 `/private/tmp/aiba-wave1-qa/web/`。实测 Web 全明星晋级线为 20/30/42/56/72。
- 导出日志 `/private/tmp/aiba-wave1-qa/release-unity.log` 的打包清单含 `menu-basketball-dubstep`、`dj_c_01`、`pre_countdown_street_03`、`start-whistle-01`、`swish-01`、`rim-miss-01`、`dj_rack_clear_01_en`、`ui_mode_whoosh_01` 等代表样本。该次导出对应 `7d159374`。最终候选需重跑点按和电平。
- 使用 `IosBuildPipeline.ExportXcodeSimulatorProject -aibaRelease 1` 导出诊断横幅受正式编译条件约束的候选。

## 41 号合体包实拍 · 2026-12-08

- 构建源码 `6b3659b6`，含 Grok 粒子提交 `1adcad46`。使用全新导出和 DerivedData。安装后的 UnityFramework SHA-256 与新构建一致，首页原图和 OCR 均确认 `v1.0.31 (41)`。
- 无头 iPhone 17 Pro Max 模拟器从正式首页点按进入，选 23 号、全明星、左翼 45°、经典闯关。录到赛前、开赛、普通出手、切至第一人称及出手。比赛仍显示左侧 45°，第一关目标为 10。两次出手区间上部画面 3 fps OCR 未匹配到出手诊断横幅。较早的 v1.0.26 参考图只用于设置坐标。
- **粒子未通过现场检查。** 左翼比赛画面及第一人称出手仍有高饱和亮紫方片，篮筐上方可见。取相同输入后的待机帧和出手帧做前后对照。上半屏高饱和紫色像素分别由 1,007 至 3,247、1,019 至 4,574，单帧像素计数用于复现定位。由 Grok 定位粒子材质或 Shader 出包路径，Marvis 独立复核。
- 第一人称录到真实双手和出手。23 号护腕、手臂裁切与持球压腕仍需逐帧对照，花球动作与五点全覆盖仍待补。赛前选人页仍把 23 号显示为 `#1`，选位页还写旧的 20/30/42/56/72，已交 Marvis 的 UI 文件域。
- Unity 打包清单核到六类代表音源。录屏为静音拍摄，文件只有视频轨。正常启动的音轨与约 −17 dB 电平由 Marvis 补测。
- 本机证据目录 `/private/tmp/aiba-wave1-merged-41/`，对应 `sim/real-taps.mp4`、`sim/01_menu.png`、`web-ios-left-wing-ready.png`、`before-after-07_ready.png` 与 `sim/installed-framework.sha256`。本次是实现方实拍和问题交接。Marvis 的体验签收与 UI 交叉复核仍待交付。
