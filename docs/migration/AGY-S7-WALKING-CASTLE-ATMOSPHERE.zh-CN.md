# AGY-S7 · 哈尔城堡 (`walkingCastle`) 动态与气氛组件交付

- **采集时间 (UTC)**：2026-12-06T12:03:14Z
- **独立组件**：`UnityProject/Assets/AiBA/Presentation/WalkingCastleAtmosphereController.cs`
- **基准**：冻结 Web `71d3509` `src/rendering/walking-castle.js`（`poseLeg`、`renderWithDeckMotion`、`updateDeckCloth`、`castleDriftingCloud`、`risingChimneyExhaust`）

## 一、自动绑定动态节点与实测数据
- **自动发现并驱动节点**：云海 `26`（`castleDriftingCloud`）、机脚关节 `8`（4 `clawFoot` + 4 `kneeJoint`）、烟囱蒸汽 `1`（`risingChimneyExhaust`）、风幡/布料 `6`（`windPennant` / `castleBunting` / `castleTornCanvas` / `castleOuterPennants`）、铁链网 `3`（`rustedBasketChain` / `diamondRopeNet`）。
- **资产清理**：同步禁用 `walkingCastle_APlus.prefab` 中残留的静态演示球 `mesh_539_passerBall`。
- **3 秒动态实测**：首朵云位移 `9.59m`，甲板最大落脚微颤 `57.7mm`（支持 `reducedDeckMotion` 开关）。
- **启停与归位校验**：`PauseAtmosphere()` = **PASS**，`StopAndReset()` 归位误差 = **`0.000mm`**（切场零残留、零漂移）。

## 二、Codex 接入点与启停行为
```csharp
var ctrl = castleRoot.GetComponent<WalkingCastleAtmosphereController>()
        ?? castleRoot.AddComponent<WalkingCastleAtmosphereController>();
ctrl.AttachToVenueRoot(castleRoot); // 绑定城堡 A+ 根节点
ctrl.StartAtmosphere();             // 进场 / 开局时启动
ctrl.PauseAtmosphere();             // 暂停菜单时冻结
ctrl.TriggerNetSwish(1.0f);         // 进球穿网时触发铁链网摆动（可选）
ctrl.EvaluateDeckMotionOffset(out float heave, out float pitch, out float roll); // 相机可选叠加落脚微震
ctrl.StopAndReset();                // 切场退出时停止并 100% 归位
```

## 三、一局动态录像与复跑命令
- **动态录像**：`artifacts/agy-s7/walkingCastle_atmosphere_demo.mp4`（36 帧 / 12fps，含第 16 帧 `TriggerNetSwish` 穿网摆动）
- **复跑命令**：
```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.VenueGameplayAuditCapture.RunAgyS7VerifyAndRecord \
  -logFile artifacts/agy-s7/unity-s7.log
```
