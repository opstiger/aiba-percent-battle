# QD-17 自建球员外观编辑器与更衣室 3D 转台预览交付报告（2026-12-07）

- **Agent / Model**：QoderCN / Qoder
- **状态**：已交付（代码 + 编辑器 PlayMode 竖屏实拍 + Web 冻结版并排证据）
- **提交**：见随本报告提交的 `feat(qd-17): locker 3D turntable custom player workshop`
- **总表回填**：`docs/migration/IOS-G5-TASKS-AND-COMMITS.zh-CN.md` QD-17 行

## 一、问题

Web 冻结版 `71d3509` 有一套完整的自建球员工坊：

- `src/avatar-customizer.js`：`aiba_custom_player_v1` 本地存档，8 套球衣配色（湖人/凯尔特/公牛/勇士/热火/尼克斯/马刺/太阳）、3 种上衣（背心/连帽衫/套头卫衣）、4 种投篮模板（快射/稳定/高弧/关键）、5 种头部造型（头带/面具/帽子/太阳镜/奇葩头套）、4 种肤色、8 种发型、4 种发色，以及 4 项实时数值（投速/准星/弧线/总评）与 `rating()` 公式。
- `src/player-locker-preview.js`：工坊左侧是可拖拽 360°、可俯仰的实时 3D 预览（`mountLive`，指针拖动 `yaw += dx*0.014`、滚轮缩放、双击复位），右侧是表单。

Unity 侧更衣室只有名单网格，没有任何自建球员入口，也没有可旋转的实时 3D 预览（`LockerRoomCustomizer.cs` 仅有数据无 UI）。

## 二、实现

### 1. `Presentation/AiBALocker3DPreviewRig.cs`（新增 718 行）

- **状态与目录**：`CustomPlayerState`（昵称/号码/球衣/肤色/发型/发色/上衣/头部/模板/球鞋）以 JSON 持久化到 **`aiba_custom_player_v1`**，与 Web 同键；`ActivePrefKey` 记录「已保存外观」。目录数值逐项对齐 `avatar-customizer.js`（第 13–77 行），`ShotProfile` 与 `Rating` 采用同一公式与钳制：`speed∈[.82,1.2]`、`window∈[.86,1.14]`、`arc∈[.92,1.18]`，`rating=clamp(84+(window−1)*36+(speed−1)*22+head.r+(clutch?3:0),80,94)`。球鞋 8 种配色直接复用 `LockerRoomCustomizer.SneakerColorways`。
- **独立预览舞台**（第 398 行）：在 `(0,−4000,0)` 建 Layer 30 的舞台（地板 + 三条点光 + 专用相机），渲染到 640×760 RenderTexture，不污染正式场景光照与相机；仅在工坊页启用，进入比赛即关闭。
- **3D 转台**（第 496 行 `HandleDrag`）：在预览区域内拖动即改 `yaw`（0.8°/px）与 `pitch`（0.6°/px，限 ±70°），滚轮缩放 0.72–1.62，双击复位；`SetView` 供证据脚本使用。相机参数复刻 Web：FOV 31、`lookAt y=0.94`、半径 `4.25/zoom`。
- **体素自建球员**（第 558 行 `BuildGuy`）：按当前状态实时重建——球鞋/球袜/短裤/球衣（主色+辅色侧条与领口）/手臂（背心露肤、连帽衫与卫衣走长袖）/头脸/8 种发型/5 种头饰/帽兜与垂帽。`Pick()`（第 295 行）每次点击立即持久化并重建；`Save()` 仅置「已保存外观」标记。

### 2. `Presentation/AiBAFormalMenuController.cs`（+约 330 行）

- 新增 `Page.Custom`；更衣室页在名单纯色卡上方插入 **「自建球员工坊」dock**（显示 `#号码 昵称 · 头饰 · 模板`，点击进入）。
- `DrawCustom`（第 394 行）：顶部实时预览卡（RenderTexture + `#号码` 铭牌 + 复位按钮 + 「拖动旋转 · 双击复位」），右侧四项数值条（投速/准星/弧线/总评，含模板/上衣/头部摘要），下方可滚动画廊：昵称/号码输入（号码 ± 步进）、球衣 8、上衣 3、模板 4、头饰 5、肤色 4、发型 8、发色 4、球鞋 8；底部「保存外观 / 恢复默认 / 返回」。所有选项点击即时生效，文案注明实战加成仍归装备工坊。

### 3. `Tests/Presentation/Editor/Qd17LockerCapture.cs`（新增 270 行）

PlayMode 证据驱动，720×1280 竖屏、全程静音：更衣室 dock → 工坊正面 → 转台 90° 侧面 → 180° 背面 → 全量变体（凯尔特绿/深肤/连帽衫/面具/爆炸头/金发/紫色球鞋/号码 23）→ 恢复默认；校验 `aiba_custom_player_v1` 已落盘，结束恢复语言、boot 引导、自建状态与 GameView 尺寸。

## 三、实拍证据（Unity 实机 PlayMode vs Web 冻结版 71d3509）

Unity 6000.3.29f1 编辑器 PlayMode，720×1280 竖屏；Web 侧冻结版 `index.html` 调 `AIBACustomizerOpen()`，同视口 720×1280、静音。左 Unity / 右 Web：

| 视角 | 并排图 |
| --- | --- |
| 默认（湖人/小麦/背心/头带/短发） | [compare_workshop_front](evidence/qd-17/compare_workshop_front.jpg) |
| 全量变体（凯尔特/深肤/连帽衫/面具/爆炸头/金发/紫鞋） | [compare_workshop_variant](evidence/qd-17/compare_workshop_variant.jpg) |

本地 `artifacts/qd-17/`（gitignore）另有：`01_locker_custom_dock.png`（更衣室工坊入口）、`03/04` 侧面与背面转台帧、`06_workshop_reset.png` 恢复默认。

运行日志关键行：

```
[QD-17] rig ready state="…jersey":"laker","skin":"tan","top":"vest","head":"band"…" rating=88 tex=640x760
[QD-17] variant state="…"num":"23","jersey":"celtic","skin":"dark","hair":"afro","hairColor":"gold","top":"hoodie","head":"mask"…" rating=90 profile speed=0.96 window=1.07 arc=1.01
[QD-17] prefs persisted under aiba_custom_player_v1
[QD-17] PASS locker workshop turntable capture
```

数值对齐核验：同一变体下 Unity 显示 **投速 96 / 准星 107 / 弧线 101 / 总评 90**，Web 冻结版同组选项显示 **96 / 107 / 101 / 90**，公式一致。

## 四、复跑

```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Tests.Presentation.Qd17LockerCapture.Run \
  -logFile /tmp/qd17-capture.log
```

（GUI 模式，非 `-batchmode`；截图写入 `artifacts/qd-17/*.png`。）

## 五、已知边界

1. **自建球员目前是外观档案，尚未进入实战名单**：Unity 实战球员是 GLB 骨骼资源，Web 的体素自建球员上场需要一整套体素骨架动画接入；本轮交付编辑、转台、持久化与入口，工坊档案与装备工坊互不覆盖。
2. **号码显示在铭牌而非球衣贴图**：Web 工坊卡片同样以 `#num` 铭牌呈现号码，体素球衣无号码贴图；两侧一致。
3. **转台只有指针/滚轮交互**：iOS 真机双指捏合缩放未接入（Web 支持 pinch）；拖动旋转与双击复位已对齐。
4. 预览舞台与正式场景完全隔离（Layer 30 + 独立相机 + 远处原点），不改变比赛画面与光照。
