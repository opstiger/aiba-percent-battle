# GRK-03 → AGY 交接单

虎哥要求把 Wave 2 演进场馆演进交出去给 AGY 接线。Grok 只交付独占新文件，**不**改 `VenuePresetManager.cs` / `IndoorArenaAtmosphere.cs`。

## 交付物

| 路径 | 说明 |
|---|---|
| `UnityProject/Assets/AiBA/Presentation/ProgressiveVenuesEvolutionController.cs` | 四场演进控制器 |
| `UnityProject/Assets/AiBA/Content/Editor/Grk03ProgressiveVenuesVerify.cs` | 静音批处理验证 |
| `artifacts/grk-03/*` | 每场 start / progressed 720×1280 + log |
| `docs/migration/GRK-03-PROGRESSIVE-VENUES.zh-CN.md` | 映射与缺口 |

## 建议接线（照抄 GRK-01 模式）

参考提交 `19e1bc83` 里对 `TianshanWeatherController` 的两处：

1. `ApplyVenue` / 各 `Build*Venue`：在实例化 APlus（或海滩程序化根）后

```csharp
var evo = customVenueRoot.AddComponent<ProgressiveVenuesEvolutionController>();
evo.AttachToVenue(ActiveVenue, venueInstanceOrRoot);
```

仅对 `VenuePresetKind.Rainforest | ChristmasEve | LunarCrater | BeachSunset` 调用；天山继续走 GRK-01，勿混挂。

2. 进度 tick（已有 `t` 的地方）：

```csharp
if (customVenueRoot != null
    && customVenueRoot.TryGetComponent<ProgressiveVenuesEvolutionController>(out var evo))
{
    evo.SetShotProgress(t);
}
```

3. 暂停：

```csharp
evo.SetPaused(paused);
```

4. 切场销毁旧 root 即可；若复用 root 则先 `ResetOnSwitch()`。

## 验收建议

- 复跑 `Grk03ProgressiveVenuesVerify.RunGrk03`，四场 stage 必须从起始变到演进末段。
- 真机：雨林应能看到暮色→漆黑→萤火虫；圣诞暖灯+雪量随局进行加强；月球晶发光+地球红环暗化+补给舱降落；海滩粉紫夜+路灯亮起。

## 冲突边界

- 不碰 GRK-04（`BallStreakTrailController` 归另一任务）。
- 不编辑账本脏行 `IOS-G5-TASKS-AND-COMMITS.zh-CN.md`（他方未提交改动）；SHA 由 AGY / 主控回填亦可。
