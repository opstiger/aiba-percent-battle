# MARVIS-18 · 哈尔移动城堡 (`walkingCastle`) & 热带雨林 (`rainforest`) 视线净空与动态奇观审计

- **审计对象**：`WalkingCastleAtmosphereController`（GRK-08 交付）+ `RainforestLifeAndMistController`（GRK-11）
- **审计基线**：HEAD `64ef121a`；Web 冻结版 `71d3509`
- **结论**：**NEEDS FIX** — P0×1 / P1×2 / P2×2。雨林侧端口质量可接受；**城堡侧运行时零接线**。

---

## 一、P0-1 · 城堡动态奇观在正式对局中完全不发生（零接线）

**事实链**：

1. `UnityProject/Assets/AiBA/Presentation/WalkingCastleAtmosphereController.cs:14-21` 文件头明写：
   > `// Integration entry points for Codex: var ctrl = castleRoot.AddComponent<WalkingCastleAtmosphereController>(); ctrl.AttachToVenueRoot(...); ctrl.StartAtmosphere();`
   => 交付方自我定位为"待集成组件"，无 `[RuntimeInitializeOnLoadMethod]`，无自动挂载。
2. 全仓可挂载点只有两处，且都在**验证/离线**链路：
   - `HoopNetSwishDynamicsController.cs:230-232`（`ForceBindForVerify` 内 `AddComponent`）；
   - `AiBA/Content/Editor/VenueGameplayAuditCapture.cs`（编辑器截图工具）。
3. 运行时解析路径 `HoopNetSwishDynamicsController.cs:197 ResolveCastleAtmosphere()` 仅 `FindFirstObjectByType<WalkingCastleAtmosphereController>()`，**不创建**；`TryAutoBind`（:141/:148/:155/:174）走的是这条空解析。
4. 场景/预制体绑定为零：对 `UnityProject/Assets/**/*.unity|*.prefab|*.asset` 全量检索 `WalkingCastleAtmosphereController` 命中 **0**。

**后果**：`walkingCastle` 正式对局中，26 片漂移云、4 条机械腿 4 相位步态、烟囱蒸汽脉动、旗帜/破帆风摆、铁链网风摆与 `TriggerNetSwish` **全部不运行**。收件箱要求的"云层/机械腿/蒸汽/铁链网零飘移"因此**不是达标，而是静止**——静止当然零飘移，但动态奇观为 0，验收口径必须改写。

**要求**：由 Codex 或交付方在 `VenuePresetManager` 切场到 `WalkingCastle` 时挂载并 `StartAtmosphere()`，退出 `StopAndReset()`，暂停走 `PauseAtmosphere()`；或提供 `[RuntimeInitializeOnLoadMethod]` 自挂载（与 GRK-11/12/13-19 一致的做法）。

---

## 二、P1-1 · 雨林"广播机位零树枝遮挡"仅有 smoke 断言，无可用实拍

- `artifacts/grk-11/verify-log.txt` 有 `SMOKE-OK AGY-S6 IsBeamSightlineSafe gate`、`AGY-S6 waterfall far z=-56.3`，但五帧 720×1280 中：
  - `01-waterfall-mist.png` 实拍时**关闭了 APlus 场馆网格**（doc 已披露 verify-only），画面退化为抽象几何色块，**不能**用于"广播机位零遮挡"取证；
  - `04-agy-s6-broadcast-clear.png` 有完整场馆，但无 ROI 标注、无 `71d3509` 同机位对照帧。
- **要求**：补一帧"完整场馆 + 广播机位 + ROI 框出光束/瀑布/篮圈"的对照图，并与 Web `rainforest.js` 同机位裁切并置。

## 三、P1-2 · 奇观均为代理实现（须从"1:1"结论中剔除）

| 元素 | Web `71d3509` | Unity GRK-11 | 判定 |
| --- | --- | --- | --- |
| 丁达尔光束 | `beam=clamp(lightShaft(p)*2.05+forestClearing(p)*.34,0,1)` 参与材质透射 | 8 组开缝 Fresnel 圆柱 + 弱聚光（`GodRayCount=8`） | 代理 |
| 瀑布 | 自定义水流 shader，锚点 `(-12.8,7.45,-56.3)`、`rotation.y=.20` | 半透明 Quad + 锥形汽雾，锚点/yaw **同值** | 位置✅ / 表现代理 |
| 彩蝶 | `At most 2 butterflies (<=2)`，限日照边线蕨丛 | `ButterflyCount=2`，homes `(-7.6,-3.2)/(7.9,-5.1)` | ✅ 数量/位置对齐 |
| 萤火虫 | `buildForestFireflies` 900 Desktop / 360 Mobile + 篮圈密集群 | 仅树冠边缘补密，主群归 GRK-03 | 代理（已披露） |

## 四、P2 项

- **P2-1**：GRK-11 复跑日志只存在于 `/tmp/aiba-grk11-verify6.log`、`/tmp/aiba-grk11-compile3.log`，未入 `artifacts/`，跨机不可复现（本轮已复制进 `artifacts/marvis/MARVIS-18/`）。
- **P2-2**：`artifacts/grk-12` 与 `artifacts/grk-11` 同批 `web-*.png` 均为 12-05 静态 still，本轮未对 `71d3509` 动态跑帧。

---

## 五、复跑命令

```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.Grk11RainforestLifeVerify.RunGrk11 \
  -logFile artifacts/marvis/MARVIS-18/unity-grk11-rerun.log
```

## 六、证据索引

- `artifacts/grk-11/verify-log.txt`（smoke 8/8 + 5 帧）、`artifacts/grk-11/REPORT.md`
- `UnityProject/Assets/AiBA/Presentation/WalkingCastleAtmosphereController.cs:14-21, 77, 135, 159, 203`
- `UnityProject/Assets/AiBA/Presentation/HoopNetSwishDynamicsController.cs:197, 230-232`
- Web：`src/rendering/rainforest.js`、`src/rendering/walking-castle.js:654,1824,2112,2334-2345`
