# aiBA iOS 与 Unity 迁移待办清单

日期为 2026-12-03。迁移基准为网页 `v2.49.16`，完整 SHA 和目录写入边界见[迁移项目计划](IOS_UNITY_MIGRATION_PLAN.zh-CN.md)。任务 ID 用于分支、Issue、PR、测试和交接。

## 当前进度

| 工作 | 状态 | 事实与边界 |
| --- | --- | --- |
| 现役 aiBA 工作和 Claude 角色测试保全 | 已验证 | 主线与两条归档分支已核对。T 台和旧副本尚未推送，是否属于本次依赖由 FZ-01 确认 |
| 迁移实施 | 进行中 | G0 与 G1 已验收。TrainingGym 回放与契约通过 Unity 复验，iPhone 签名安装、启动、触控和后台恢复已验证。G2 已交付真实对局组件并通过训练馆 Play Mode。下一步是场景和 HUD 绑定 |
| Codex | 进行中 | FZ-01、IOS-01 已复核。CTR-01 和 UNI-02 已交叉验收。CORE-01 的九组出手输入与网页十球回放、CORE-02 的六回合和 INT-01 的编辑器接线验证已通过 |
| Antigravity | 进行中 | FZ-03 已复跑。UNI-02 已通过交叉验收。UNI-03 的样例流程已通过交叉复跑。AVA-01 已交付两种体型的六阶段动作，实际鞋底接地复核发现 star30 穿地 |

状态使用「待领取」「进行中」「待评审」「待验收」「阻塞」「完成」。领取后写入分支和基准 SHA。通过评审后保留目标候选 SHA 和待验证项。标为完成需要合入的 SHA、评审人和验收证据。阻塞需写明依赖和解除条件。每阶段先收敛验收，再开始扩大正式范围。

## G0 封存与可复现基线

| ID | 任务 | 唯一负责人 | 前置 | 验收交付 | 状态 |
| --- | --- | --- | --- | --- | --- |
| FZ-01 | 确认代码与资产冻结边界 | Codex | 无 | 列出网页 SHA、远端保全位置、计划使用的本地依赖和未归档项。对必须使用但未保全的内容确认安全归档地址并核验。确定集成分支起点 | 完成 |
| FZ-02 | 固定投篮及 Rack Rush 参考数据 | Codex | FZ-01 | 从冻结网页生成脱敏用例，包含种子、指令时间、投篮点、期望事件和分数。固化离手、轨迹的允许误差及计时边界，列出仍需 Tiger 确认的规则 | 完成 |
| FZ-03 | 固定训练馆、两套角色与视觉参考 | Antigravity | 无，对照网页 SHA 已给定 | 只读取参考并登记素材和授权，按同一输入记录正面、侧面、比赛机位。保存滑步、穿模、手球接触的可复现片段。T 台样本须有明确来源与版本 | 完成 |

### FZ-01 核对记录

- 网页代码基准和拟定集成分支起点为 `71d350909d13859c5ad2626d4e6cedce5ad33c3c`，入口为 `index.html`，版本为 `v2.49.16`。本机游戏工作区仍有其他人的改动，当前 HEAD 为 `3653c73`，后续应在独立工作区从冻结提交开发。
- 冻结提交已包含 `src/modes/rack-rush.js`、`src/config.js`、`src/gameplay/ball-physics.js`、`src/shot-motion.js`、`src/shot-physics.js`、`src/core/rng.js`。它们是 FZ-02 和玩法移植的对照来源。
- 冻结提交已包含 `src/data/tstage-motion-pack.js`、`assets/dance/common_run.json`、`assets/dance/common_backstep.json` 和 `assets/models/` 下的现有球员资产。两套角色及姿势由 FZ-03 指定后，需核对对应素材的版本和许可，再确定是否依赖 T 台未提交内容。
- 场景及实验的补充内容位于远端分支 `codex/pre-unity-venue-workspace-2026-12-03`，Claude 动作测试位于 `codex/pre-unity-character-lab-2026-12-03`。这两条归档用于查找额外成果，集成起点先保持冻结网页提交。
- T 台是独立仓库，当前未配置远端且有未提交内容。旧 `篮球游戏-refactor-v2` 的 Git 元数据失效，`篮球游戏-v2.12-3d` 是旧副本。它们的独有文件尚未完成远端归档。具体内容选入迁移依赖后须先确认归档位置并核验。
- 本机已发现 Unity `6000.3.29f1` 和 Xcode。工程生成、设备签名和实体机运行归 IOS-01、IOS-02 验证。共享集成分支为 `codex/ios-unity-integration`，Antigravity 使用 `ios-version/` 工作区的 `fz-03` 分支。Unity 工程拟放各工作区内的 `UnityProject/`，工程已由 Antigravity 临时承接并交回，见 IOS-01 交接记录。

### FZ-02 已采集的参考

- 2026-12-03 在冻结提交的独立临时克隆中运行 `node scripts/ball-physics.test.mjs`，通过确定性、几何、零误差空心及三难度五点平衡检查。
- 同一提交运行 `node scripts/rng-determinism.test.mjs --reduced-rendering`，Chromium 已使用静音参数和项目静音脚本。通过正式入口进入 Rack Rush、新秀以上的 normal 难度，按脚本重置体力与状态，将力度依次设为理想力度加 `[0,6,-6,9,-9,12,3,-3]`。种子 2024 的两轮均为 `swish,rattleout,rattle,rattleout,bank,bank,rattle,rattle`。种子 9999 为 `swish,bank,rimout,rattleout,rimout,bank,rattle,rattle`。三轮均投出 8 球，运行期无页面异常。
- 代码核对显示，普通 Rack Rush 第五球为花球，基础分为普通球 2 分、花球 3 分，最后十秒加 1 分。计时归零时的自动出手与结算顺序见后续压哨复测。Speed 100 的普通球和花球分别为 3 分和 4 分。
- 上述测试覆盖固定力度和结果。真实操作时间、球路坐标、逐球计分、供球与压哨边界尚需采集。FZ-02 这些数据和容差见本节后续 FZ-02 验收记录。

### FZ-02 验收

- 静音 Chromium 通过正式入口完成 Classic、normal、室内弧顶的挑战并重试。固定库里和球场复跑后，逐球结果、得分、结算及重试相同。第一关观察到 10 投 10 中、22 分通过，第二关按真实比赛计时归零，0 分失败并进入结算。首球飞行中暂停时，倒计时和下一球准备时间及球架库存保持一致。重试得到新对局 ID，恢复到第一关，分数、出手数和旧记录均已清空。
- 保存了 [对局和球路数据](../UnityProject/TestData/rack-rush-web-reference-v2.49.16.json) 以及 [重跑方法](../UnityProject/TestData/README.md)。球路覆盖空心、打板、涮筐进、弹出和未命中。Unity 对照预算为球心距离 5 毫米、入网或结算时间 1 个 60Hz 逻辑步。实际浏览器帧时间用于诊断。
- 压哨的网页已知问题纳入 CORE-02 回归，Unity 要等待已开始的离手动画和最后一球判定再结算。FINAL RUSH 全通及 Speed 100 完整验证随相应模式验收。

### FZ-03 交叉核对

- 2026-12-03 核对到 Antigravity 的 `ios-version/` 工作区和 `fz-03` 分支，基准为 `71d3509`。报告位于该工作区的 `docs/migration/FZ-03-visual-reference.zh-CN.md`，选定 star30、nvidia23 与 husky，截图和脚本位于 Antigravity 本机产物目录。报告文件当前被 `docs/*` 忽略，分支尚无任务提交，集成分支尚不能取得交付。
- 报告的 `RIM_RADIUS=.30` 是篮圈管中心线半径，不是内径。物理常量中的管半径为 `.035`，按此模型推算内径约 `.53m`。CTR-01 应同时登记管中心线半径、管半径和内径，并以代码和场景的实际几何复核。
- 采集脚本在按下按键后先截图再等待 160 毫秒才松开，截图耗时也计入按住时长。标注的 420 毫秒输入不能当作精确值。核对的 `nvidia23_03_release_side.png` 球仍在双手附近，不能据文件名确定离手时刻。按动画状态或真实离手事件重新定位关键帧，并记录实际时间。
- 遥测 `handBallDist` 为 null，当前图像和数据不足以量化手球距离或滑步。请 Antigravity 在自己的 FZ-03 交付中补充可复现的脚本、具体证据路径及事件时间，核对这些数值并提交个人贡献。Codex 将基于提交和关键帧复核，再更新验收状态。
- **2026-12-03 Antigravity 修正提交**：已在 `fz-03` 分支提交 `c9ff4f7`（含 `tools/capture-fz03.mjs`、`docs/migration/FZ-03-visual-reference.zh-CN.md`、`docs/migration/fz-03-telemetry.json`），修正了 `RIM_RADIUS=0.30` / `tube=0.035` / 内径 `0.530m` 数值、改为无插拍的事件校准采样（`ready` / `set_point` / `ball_released` / `landed`）并补齐 Mixamo 骨骼手球距离与脚尖高度遥测，待 Codex 额度恢复后复跑验收。

### IOS-01 临时承接与交接记录

- **交接原因与授权**：2026-12-03 因 Codex 额度暂时耗尽，经 Tiger 确认由 Antigravity 临时承接 `IOS-01` 以解除 `UNI-01` 阻塞，交付后交回 Codex 复核并继续担任 `ProjectSettings/`、`Packages/`、`Platform/` 与 `BuildTools/` 的唯一写入负责人。
- **交付分支与提交**：`ios-01` 分支提交 `649d08d`（基于冻结基线 `71d3509`），已通过 Unity `6000.3.29f1` 创建 `UnityProject/`、配置 Force Text 序列化、`UnityProject/.gitignore`、按分工隔离的 `.asmdef`（`Contracts` 与 `Gameplay` 强制 `noEngineReferences: true`）及 `BuildTools/build-ios.sh`，并在本机无报错导出 `UnityProject/Builds/iOS/Unity-iPhone.xcodeproj`（零签名凭据入库）。待 Codex 恢复额度后复核并合入 `codex/ios-unity-integration`。
- **后续 UNI-01 与 G3 预研推进**：基于 `ios-01` 切出 `uni-01` 分支（最新提交 `95d03dc`），已在 Antigravity 独占目录（`Content/`、`Runtime/`、`Presentation/`）完成真实篮架 `modern_backstop.fbx` 与两套 Humanoid 角色（`star30` 65 骨、`nvidia23` 35 骨，含 PBR 贴图与 Prefab）导入、升级 `TrainingGym.unity` 训练馆场景、新建 `CharacterLab.unity` 双人胶囊碰撞与动作测试场，并通过 Unity Metal 实机多机位渲染核查与 `BuildTools/build-ios.sh` 零报错 Xcode 导出。待 Codex 交付 `CTR-01` 最小契约样例后立即接入 `UNI-02`。

### Codex 接手与复核

- 集成提交 `5fa95e4` 和 `fd67690` 保留 agy 的 FZ-03、IOS-01、UNI-01 与角色预研原始提交。样板使用冻结网页已有的 star30、nvidia23 和内置动作数据，G0–G2 无需 T 台工作区的未提交文件。
- 在独立克隆静音复跑 `tools/capture-fz03.mjs`，核对了 `mutedVerified`、出手事件及关键截图。骨骼点到球面的距离和包围盒仍只用作参考，G3 将在 Unity 验收实际手球接触、鞋底和人物互撞。
- 在 Unity 6000.3.29f1 复跑 iOS 导出，成功生成以 TrainingGym 为入口的 Xcode 工程。IOS-02 另行验证签名、实体机安装和生命周期。Xcode 无签名 Release 构建已生成 arm64 应用。iPhone 17 Pro Max 在设备列表中当前为 unavailable。
- CTR-01 交付 [0.1.0 契约说明和回放样例](../UnityProject/TestData/README.md)。独立 Unity 批处理检查通过了协议解析、场地几何、离手位置、计分、重复消息和重试后的旧消息拒绝。UNI-02 可消费样例，玩法层尚待接入正式对局。
- FZ-02 增加冻结网页物理内核生成的空心球轨迹样例。另从静音网页版正式入口进入 Rack Rush，种子 2024、normal 难度，以脚本设置理想力度并触发第 1 球。该次实测为涮筐命中，尝试数从 0 到 1，总分从 0 到 2。在脚本轮询中分别于约 136ms、2257ms 观察到飞行球和得分，这两个时间只描述当次运行。这是一份单球直接观测，整局流程见 FZ-02 验收记录。
- 网页压哨复现。通过正式入口进入 Rack Rush，保持空格键按下并将剩余时间设为 0.10 秒。在蜂鸣时 `pendingRelease=true`，关卡先进入 `rushbetween` 并记录 0 次尝试，随后才生成一颗值 3 分、加成 1 分的未命中球。回归要求是等待已触发的出手完成动画和球路判定，再写入关卡记录。常规收分规则仍按冻结版本比对。

## G1 构建链路与模块接口

| ID | 任务 | 唯一负责人 | 前置 | 验收交付 | 状态 |
| --- | --- | --- | --- | --- | --- |
| IOS-01 | 建立隔离 Unity 工程和构建说明 | Codex | G0 | 集成分支与独立 worktree 可复现。固定编辑器、包和版本文件，配置可审查的资源序列化与忽略规则。生成 Xcode 工程，审核安装和签名流程，无凭据入库 | 完成 |
| CTR-01 | 发布最小指令、快照、事件与样例 | Codex | IOS-01、FZ-02 | 两位主力用同一个契约评审单。记录单位、时钟、版本、错误、球的位置、事件顺序和固定样例。可用样例验证重复或过期事件 | 完成 |
| UNI-01 | 创建训练馆壳和表现验收入口 | Antigravity | IOS-01、FZ-03 | 训练馆、相机、比例、安全区和触控占位可在编辑器演示。场景和 Prefab 各自归属明确 | 完成 |
| UNI-02 | 让样例驱动 Unity 场景 | Antigravity | CTR-01、UNI-01 | 能从样例播出球轨迹、分数、关卡状态。用 Play Mode 证明同一事件不会重复驱动画面 | 完成 |
| IOS-02 | 实体 iPhone 安装和生命周期冒烟 | Codex | UNI-02 | 有设备、系统、Unity 与 Xcode 版本、构建 SHA 和签名结果。确认启动、触控、安全区和切回。登记最低支持机型候选与性能采样条件 | 完成 |

### G1 交叉验收

- agy 的 UNI-02 原始提交为 1cf25a0，合入后保留其作者与归因。打包用的样例 JSON 与契约原件逐字节一致。
- 使用 Metal 复跑 agy 的训练馆检查，覆盖离手、飞行顶点、空心加 2 分、时钟及关卡、重复和过期消息。在另一次静音 Play Mode 验证中，让场景入口自动播放，并断言同一得分事件只生效一次。
- 合入 UNI-02 后再次完成 Unity iOS 导出，Xcode 可读取 Unity-iPhone、UnityFramework 和 GameAssembly 目标。
- IOS-02。iPhone 17 Pro Max，iOS 27.3。Unity 6000.3.29f1 从集成提交 1a7a1b44c6292cf62b5408487d66447207a2fcde 导出 UNI-02 TrainingGym。Xcode 26.6 (17F113) 签名通过，开发包 0.1.0 (1) 通过 USB 安装。确认开发者信任后，Codex 复跑冷启动。Tiger 在手机上确认 Cam 触控切机位、安全区及返回手机主屏后切回，切回后仍为同一应用进程。
- 性能采样候选使用本次 iPhone 17 Pro Max 和一台 iPhone 11。构建声明最低系统为 iOS 15.0，较低档的设备验证和首发支持范围另行确认。使用同一弧顶训练馆和画质档，以 60 fps 为目标，记录完整对局及连续三局的帧时间第 95 百分位、峰值内存和发热。采样与 16.7 ms 参考预算随 G2 真实对局复验。 [iPhone 11 机型规格](https://support.apple.com/en-us/111865)
- CORE-01 任务分支 codex/core-01-indoor-ball-flight 的提交 2acd861 已验证五种室内软筐球路和三档难度共九组出手输入。球心样本最大误差 0.00000065 米，事件时间最大误差 0.00000033 秒。正式对局的随机源、离手时序和场景接入待验证。

## G2 Rack Rush 样板

| ID | 任务 | 唯一负责人 | 前置 | 验收交付 | 状态 |
| --- | --- | --- | --- | --- | --- |
| CORE-01 | 移植投篮球路与命中判定 | Codex | G1、FZ-02 | 同种子逐球命中一致，空心、打板、碰圈、弹出与未命中覆盖。轨迹和离手时间在已记录的容差内 | 完成 |
| CORE-02 | 移植 Rack Rush 计时、供球和关卡 | Codex | CORE-01 | 完整关卡、目标分、结算、最后一球、暂停和重试均有用例。连续开局没有前一局的计时和供球残留 | 完成 |
| UNI-03 | 接入触控、篮球展示、HUD 和结果页 | Antigravity | G1、UNI-02，可从样例先开工 | 接口覆盖开始、蓄力、松手、取消、暂停和重试。等待供球、中途退出和连续开局有画面反馈 | 完成 |
| INT-01 | 全链路接真实 C# 核心 | Codex | CORE-02、UNI-03 | 从实际玩法入口在实体机打一局并重试。校验计分、轨迹、关键时序和画面，留下构建号与录屏。表现问题回到 Antigravity 的任务里修复 | 阻塞 |

### 2026-12-03 iPhone 对局反馈

- 测试设备为 iPhone 17 Pro Max，安装包源自候选树 f3ac7e9。Tiger 确认投篮命中和分数显示正常。甜区手感不够准确，保留为后续对照和调校项。
- Tiger 确认需要保留网页版由助理逐球补球的表现，可在 G3 角色动作阶段接入。G2 已有库存按球逐个补充的逻辑，供球角色和取放动作归 AVA-01 的 Antigravity 实现，由 Codex 验收与玩法库存和暂停时序的同步。甜区手感另行对照调校。
- agy 的 d8b91ca 已接入训练馆正式场景，Codex 在与核心 6d87d30 合并后的候选树上复跑 RunWiredScene 通过。真实一局结果页、重试、连续供球及前后台在该候选包上仍待单独核实。

- G2 完成 3/4。CORE-01、CORE-02 和 UNI-03 以已接线的 f3ac7e9 为验收候选，Codex 复跑冻结网页、核心和正式场景，保留 Antigravity 的原提交。投篮和得分有 Tiger 的真机确认。
- INT-01 的设备仍连接且已经安装候选。XCUITest 两次安装并启动测试 runner，测试会话在进入 aiBA 前断开。编辑器合格证据与真机投篮反馈已保留，整局结算、重试和正式候选的切后台复验未计通过。需恢复设备端测试会话，或在此包上手动跑完一局、重试并切回，保留录屏。甜区列入后续手感调校。

### G2 交叉验证与正式接线

- CORE-01 网页回放在 INT-01 候选提交 99366f5 通过。使用冻结网页所录的四舍五入到 60 Hz 的输入时刻、库里原始物理出手点和种子 2024，用控制力度逐球回放。十球命中和逐球累积分一致，花球计分保留，最终 22 分。该例未验证手部动画的可见离手时刻和其他难度的完整对局。
- CORE-02 任务分支为 [codex/core-02-rack-rush-rules](https://github.com/opstiger/aiba-percent-battle/tree/codex/core-02-rack-rush-rules)，最新提交 c4b7a06。Unity 6000.3.29f1 回归通过。2024 种子的前十次随机抽取与冻结网页一致。normal 第一关 10 投 22 分通过，第二关按时钟归零后 0 分失败。另行验证暂停中的供球、第五球花球、最后十秒加分、压哨完成后结算、重试与再开局。固定力度的 easy 用例完成六回合。
- UNI-03 由 Antigravity 在 uni-03 提交 0f07a02，独立候选树保留原提交。Codex 从该树复跑 RackRushUiFlowCheck，验证样例触控指令、取消、篮球等待、暂停、后台暂停指令、退出、重试和结果页。
- INT-01 编辑器候选为 [codex/int-01-rack-rush-candidate](https://github.com/opstiger/aiba-percent-battle/tree/codex/int-01-rack-rush-candidate) 的 56eb6d9。RackRushLiveCoreWiringCheck 用训练馆本身的触控适配组件发指令，并把真实 C# 核心的快照和事件交给训练馆的篮球显示组件。理想力度命中得 2 分，过早松手未命中；暂停、超时结算及重试均通过。测试发现球路第零帧存在单精度量化，已在 CORE-02 修复为离手事件和同一步快照共用原始起点。
- Codex 在同一候选分支交付 6eeba42。Bootstrap 的 RackRushSession 统一管理 60 Hz 时钟，并发布场景所需的快照、事件、蓄力、库存、关卡与结果。编辑器用训练馆现有适配组件复跑，通过 120 Hz 累计、同时飞行和备球、暂停、超时、重试、退出及清空旧输入。CORE-02 和 UNI-03 样例回归同时通过。
- G2 正式装配候选 febbae9 提供 TrainingGymRackRushDriver。Unity 6000.3.29f1 在 Metal Play Mode 用训练馆测试实例验证真实计时、命中、投偏、后台暂停、两球同时显示、超时与重试。进阶关力度条隐藏规则已用冻结网页的计时与投篮数对照。
- G2 接线以候选提交 6d87d30 为基准。Codex 已处理从松手到实际离手的持球、花球状态、手部起点和物理起点之间的视觉衔接，以及连续投出时多颗飞行球的独立显示和回收。静音 Unity Metal Play Mode 验证两球并行、暂停冻结、命中和投失各结算一次。冻结网页十球累计 22 分和六回合回归通过。
- Antigravity 在自己的训练馆和 HUD 中绑定新组件，更新实体球架、触控、计时和结果页。首轮范围是室内弧顶 Classic。交付时运行 RunWiredScene 并手动验证开始、投篮、结算和重试，Codex 继续负责正式入口复验和既有 iPhone 的整局验收。 [接线说明](https://github.com/opstiger/aiba-percent-battle/blob/codex/int-01-rack-rush-candidate/UnityProject/TestData/README.md#int-01-训练馆正式对局接线)

## G3 角色动作与碰撞

| ID | 任务 | 唯一负责人 | 前置 | 验收交付 | 状态 |
| --- | --- | --- | --- | --- | --- |
| AVA-01 | 骨骼、握球、出手、落地和倒步 | Antigravity | G2、FZ-03 | 两种体型逐帧验证接球、蓄力、离手、后摆、落地和倒步。迁移训练馆供球助理的取球、逐颗放球和暂停恢复，动作与玩法库存时序一致。查看正面、侧面、比赛机位，记录滑步距离、持续帧和手臂交叉位置 | 进行中 |
| AVA-02 | 角色移动与多人接触 | Antigravity | AVA-01 | 双人并行、交叉、贴身、急停和场边接触均有测试场景。核对实际移动、脚步和两种角色胶囊边界 | 待领取 |
| QA-01 | 对照验收手感与动作回归 | Codex | AVA-02 | 独立复跑双人场景、核心投篮和 Rack Rush。从待验收 SHA 保存正侧与比赛机位。玩法漂移、明显滑步或穿插退回对应负责人 | 待领取 |

### AVA-01 交叉复核

- Antigravity 的 1a680c1 已交付 star30 与 nvidia23 的六阶段动作。Codex 用 Unity 6000.3.29f1、Apple M4 Metal 复跑其 60 个取样姿势，原有骨骼代理检查通过，已检查正面、侧面和比赛机位的抓球、出手、落地及倒步截图。
- 新的真实鞋底检查在 [角色复核分支](https://github.com/opstiger/aiba-percent-battle/tree/codex/ava-01-sole-review) 的 780b32c。执行 AiBA.Tests.Integration.AvatarSoleContactCheck.Run。对两名球员四个地面阶段各取 61 个姿势，将每个姿势的蒙皮顶点换算到场景坐标并与地板表面比较，使用 AvatarBodyProfile 已有的 10 mm 预算。
- star30 在接球、蓄力、落地、倒步四阶段均超差，最深分别为 71.4、73.6、73.9 和 73.5 mm。nvidia23 的最低点偏差范围为 -6.7 至 +7.1 mm，四阶段在预算内。原有脚骨固定偏移检查将 star30 报为 0 mm。由 Antigravity 修正接地后，再用此用例和原有机位复核。连续实战中的脚底滑动、手球接触及两人互撞还需按对应任务验收。

## G4 体感、录像和持久化

| ID | 任务 | 唯一负责人 | 前置 | 验收交付 | 状态 |
| --- | --- | --- | --- | --- | --- |
| NAT-01 | 验证设备摄像头和投篮体感 | Codex | G3 | 实机测权限、延迟、误触发、跟踪丢失和恢复。相同指令接入触控与体感，切换、掉线回退可复验 | 待领取 |
| UNI-04 | 体感教学和实时反馈 | Antigravity | G3、CTR-01，可用样例先开工 | 权限拒绝、初始化、标定、追踪丢失和触控回退可演示。接入 NAT-01 后再做实体机交叉验收 | 待领取 |
| UNI-05 | 回放镜头、骨架和成绩画面 | Antigravity | G3 | 固定对局可生成一致的回放展示。录制合成遵循摄像小窗的显隐选择，明确交给原生层的帧和音频接口 | 待领取 |
| NAT-02 | 原生导出和系统分享 | Codex | G3、UNI-05 | iPhone 生成可播放的文件并调用系统分享。验证失败、取消、前后台恢复，以及真人小窗开启和关闭时各自的实际输出 | 待领取 |
| NAT-03 | 存档、身份与排行验证 | Codex | G3 | 隔离环境覆盖升级、断网、失败重试和防止重复提交。客户端的测试包不得写入正式排行榜 | 待领取 |

## G5 首发、TestFlight 和发布

| ID | 任务 | 唯一负责人 | 前置 | 验收交付 | 状态 |
| --- | --- | --- | --- | --- | --- |
| REL-01 | 确认首发能力和内容清单 | Codex | G4 的已纳入能力 | Tiger 确认拟发布模式、场地、角色、控制方式、设备和地区。每个保留能力有实现与回归任务，延期项有记录 | 待领取 |
| CORE-03 | 按确认范围移植剩余玩法 | Codex | REL-01 | 每个确认模式独立建任务和用例，覆盖正常结束、失败、退出、重试和记录。每次合入都可独立验证 | 待领取 |
| UNI-06 | 按确认范围迁移场景、角色与界面 | Antigravity | REL-01 | 每个确认素材包独立建任务，登记使用许可、导入参数和画质预算。比赛机位对照和真机画面验证完成 | 待领取 |
| QA-02 | 发布矩阵及 TestFlight 候选 | Codex | CORE-03、UNI-06 | 覆盖选定的最低支持机型与主流机型，保存安装、更新、连续对局及性能报告。测试包版本、SHA 与缺陷清单可对应 | 待领取 |
| REL-02 | 提审准备与发布交接 | Codex | QA-02 | 核对产品页、素材许可、隐私、地区要求、版本记录和上一可用构建。Tiger 确认后提交，发布后记录审核状态和回滚路径 | 待领取 |

## 任务和进度同步模板

开工记录

```text
任务 ID 与唯一负责人
基准 SHA 与依赖任务
可写路径和明确的输出
预计交付时间与验收人
分支或 PR
```

验收记录

```text
任务 ID、候选 SHA、设备或执行环境
用例、预期、实测及通过或失败
日志、截图、录屏或构建号
未执行项、主要问题及归属负责人
评审人和合并 SHA
```

每日同步

```text
日期与当前阶段
Codex 已交付、在做、下一项
Antigravity 已交付、在做、下一项
当前集成 SHA 和最新通过的构建
阻塞、恢复条件和需要 Tiger 决定的事项
```

Codex 维护此清单。两位主力可在各自任务的 Issue 或 PR 留下更新，状态由清单链接指向证据。每日同步与公共接口变更要用最新集成 SHA。评审者用相同入口复验。发现冲突时先在任务下标明归属，由对应负责人修改。
