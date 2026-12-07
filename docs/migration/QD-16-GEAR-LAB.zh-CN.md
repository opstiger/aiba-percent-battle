# QD-16 装备工坊（球鞋 / 护臂 / 护膝 / 紧身衣 / 头带）实时穿戴 + 加成接入交付报告（2026-12-07）

- **Agent / Model**：QoderCN / Qoder
- **状态**：已交付（代码 + 编辑器 PlayMode 竖屏实拍 + Web 冻结版并排证据）
- **提交**：见随本报告提交的 `feat(qd-16): gear lab with worn visuals and live stat wiring`
- **总表回填**：`docs/migration/IOS-G5-TASKS-AND-COMMITS.zh-CN.md` QD-16 行

## 一、问题

Web 冻结版 `71d3509` 有完整的装备系统：`src/gear.js`（5 大分类共 28 件，分类为 shoes / sleeve / knee / compression / band，其中 band 含头带与头饰共 9 件），`src/rendering/equipment-visuals.js`（球员身上实时穿戴体素风装备网格），并规定**只有被「设为生效」的那 1 件装备的核心加成进入对局**（`gear.mods()` 取单一 active item）。Unity 侧此前没有任何装备入口：更衣室里无球鞋/护臂/护膝/紧身衣/头带，`ClassicRackRush` 的甜区与蓄力速率也与装备无关。

## 二、实现

### 1. `Presentation/AiBAGearEquipController.cs`（新增 939 行）

- **目录与数据**：`GearSlot { Shoes, Sleeve, Knee, Compression, Band }`，`Catalog` 严格镜像 `src/gear.js` 28 件：
  - Shoes 4 件（`shoes-blaze` 投速 +12%、`shoes-anchor` 准星 +12%、`shoes-marathon` 精力上限 +25%、`shoes-spring` 精力恢复 +35%）
  - Sleeve 7 件（含 `sleeve-ice` 关键 +25%、`sleeve-saver` 耗能 −20% 等）
  - Knee 4 件（含 `knee-hex-black` 精力上限 +20%）
  - Compression 4 件（含 `comp-hex-black` 耗能 −25%）
  - Band 9 件（4 条头带 + 5 件头饰 `head-mask/cap/shades/hoodie/weird`，后者带双修正，如 `head-weird` 投速 +14% / 准星 −8%）
  - 双修正用 `GearItem.HasDualMods` 表达；`Equip(slot,id)` 持久化到 `aiba_gear_v1`，`SetActiveSlot(slot)` 决定唯一生效件。
- **加成计算**：`Mods()` 只取 active slot 那一件，按 Web 的钳制规则汇总为 `GearModifiers { Speed, Aim, Clutch, StaminaMax, Cost, Recovery }`；`PushModifiers` 把 aim/speed/clutch 推给 `TrainingGymRackRushDriver.ApplyGearModifiers(...)`，瞄准/投速/关键三类真正进入模拟，精力三类仅展示（见边界 1）。
- **实时穿戴**：0.3 s 轮询找到场上 `ActiveShooter_*` 的 Mixamo 骨骼，`ApplySlots` 重建 5 类网格：`BuildShoes`（双脚加厚鞋壳）、护臂（`BuildSleeve`，前臂/腕部筒段）、`BuildKnee`（膝部蜂窝壳）、`BuildCompression`（领口 + 上臂/长臂袖筒；躯干层因球衣网格遮挡而略去）、`BuildHead`（12 段环形头带 + 头饰）。`Piece()` 内对 Mixamo 骨骼 `lossyScale≈163` 做了逐轴换算，保证米制尺寸不变形；`Mat()` 固定 `_Glossiness 0.08 / _Metallic 0`，近黑色装备不再泛灰。换人/换装自动重建，`WornVisualCount` 供证据脚本核对（实测 35 个部件）。

### 2. `Presentation/AiBAFormalMenuController.cs`（+155/−16 行）

- `Page` 增加 `Gear`，`Bind` 时自动挂 `AiBAGearEquipController` 并 `ApplyNow()`。
- 难度页把原 PLAYER LOCKER 独占 dock 改为 **58% LOCKER + GEAR LAB** 双 dock，右侧显示当前生效件与描述，点击进入装备页。
- `DrawGear`（第 369 行）：顶部生效件摘要 + `ModsLine` 两行数值条（投速/准星/关键、精力/节能/回复），下方 5 个分类 × 2 列可滚动 28 格；点击格子穿戴，已穿戴格出现「生效 / 生效中」按钮，金色/薄荷色描边区分；底部注明精力三类加成的迁移边界。

### 3. `Gameplay/ClassicRackRush.cs`（+26/−16 行）

- `SetGearModifiers(aim, charge, clutch)`（第 201 行）带 Web 同款钳制；`Power`（第 195 行）乘 `gearChargeMultiplier`；`CurrentSweetZone`（第 277 行）= `settings.SweetZone × gearSweetMultiplier × ClutchFactor`；`ClutchFactor` 在 `ClutchWindowActive`（PercentBattle 任一方 ≥85 分，或最后 10 s，第 208 行）内为 `1 + clutch`。
- 出手判定改用 `CurrentSweetZone` 归一化功率误差，`feedDelay` 也按 `ChargeRate × gearChargeMultiplier` 折算，与 Web 蓄力加速的节奏一致。
- `Bootstrap/RackRushSession.cs` 与 `TrainingGymRackRushDriver.cs` 各加 1 个透传方法（`ApplyGearModifiers`）。

### 4. `Tests/Presentation/Editor/Qd16GearCapture.cs`（新增 295 行）

PlayMode 证据驱动，720×1280 竖屏（GameView `SetCustomResolution` + `Screen.SetResolution`）、全程 `AudioListener.volume=0`：穿戴 `shoes-blaze / sleeve-ice / knee-hex-black / comp-hex-black / band-gold` → 拍难度页双 dock 与装备页 → 选 `jean` 开经典 Rack Rush → 正面/侧面全身 → 躯干/脚部/头部特写（临时关 CameraRig 摆机位）。结束恢复语言、boot 引导、`aiba_gear_v1` 与 GameView 尺寸。

## 三、实拍证据（Unity 实机 PlayMode vs Web 冻结版 71d3509）

Unity 6000.3.29f1 编辑器 PlayMode，720×1280 竖屏；Web 侧冻结版 `viewer.html`（`?nohud=1&bg=neutral`，URL 带 band/shoes/sleeve，knee/compression 经 `AIBAEquipmentVisuals.applyKnee/applyCompression` 注入），同角度渲染。左 Unity / 右 Web：

| 视角 | 并排图 |
| --- | --- |
| 正面全身 | [compare_front](evidence/qd-16/compare_front.jpg) |
| 侧面全身 | [compare_side](evidence/qd-16/compare_side.jpg) |
| 躯干特写（护臂 + 领口） | [compare_torso](evidence/qd-16/compare_torso.jpg) |
| 脚部特写（球鞋） | [compare_feet](evidence/qd-16/compare_feet.jpg) |
| 头部特写（头带） | [compare_head](evidence/qd-16/compare_head.jpg) |

菜单实拍（本地 `artifacts/qd-16/`，gitignore）：`01_difficulty_gear_dock.png`（LOCKER + GEAR LAB 双 dock）、`02_gear_lab.png`（28 件工坊页）。

运行日志关键行：

```
[QD-16] run started, hud hidden=True, player=jean
[QD-16] shooter=ActiveShooter_jean visuals=35 mods speed=1.12 aim=1.00 clutch=0.00 activeSlot=Shoes
[QD-16] PASS gear lab + worn five-slot capture
```

`speed=1.12` 与 `shoes-blaze`（投速 +12%）一致；`sleeve-ice`/`knee-hex-black`/`comp-hex-black`/`band-gold` 穿戴但不生效（active 仍为 Shoes），符合 Web「同时只有 1 件生效」的规则。

回归：`[AiBA][CORE-03] PASS ALL 7/7 MODES + ALL 15/15 AVA ASSETS + SYS-06/07/08/09/10/11`。

## 四、复跑

```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Tests.Presentation.Qd16GearCapture.Run \
  -logFile /tmp/qd16-capture.log
```

（GUI 模式运行，非 `-batchmode`；截图写入 `artifacts/qd-16/*.png`。）

## 五、已知边界

1. **精力引擎未移植**：Web 的精力上限/耗能/恢复由精力系统驱动；Unity 尚无该引擎，这三类加成仅持久化并在装备页展示，不影响对局。
2. **紧身衣躯干层被球衣遮挡**：Unity 球衣网格包裹躯干，Web 的领口/侧腰面片在此不可见，故 `BuildCompression` 只保留领口与臂袖；加成逻辑不受影响。
3. **头带与发型交叠**：`jean` 发型遮挡额头，头带落在发际线外沿；Web 体素头像同样有此观感，为风格一致性取舍。
4. 装备网格为体素风基础几何，与 Web `equipment-visuals.js` 的盒子建模风格一致，不追求写实布料细节。
