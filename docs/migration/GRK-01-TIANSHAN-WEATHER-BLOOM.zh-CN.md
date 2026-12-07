# GRK-01 · 天山天气 / 鲜花 / 蒲公英 验证报告

- **时间 (Asia/Shanghai)**：2026-12-06 22:47:11 CST
- **状态**：PASS
- **天气控制器**：`UnityProject/Assets/AiBA/Presentation/TianshanWeatherController.cs`
- **鲜花/蒲公英**：`UnityProject/Assets/AiBA/Presentation/TianshanBloomAndDandelionController.cs`
- **满场鲜花计数**：ground+ambient=`440` / structure=`53`
- **日照金山 GoldPhase**：`0.140`
- **截图**：
  - `artifacts/grk-01/01-clear-day.png`
  - `artifacts/grk-01/02-thunderstorm-wet.png`
  - `artifacts/grk-01/03-rainbow-golden-fullbloom.png`

## 复跑命令
```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.Grk01TianshanVerify.RunGrk01 \
  -logFile artifacts/grk-01/unity-grk01.log
```

AudioListener.volume=0 / pause=true（静音批处理）。

## 最近一次批处理实测

# GRK-01 · 天山天气 / 鲜花 / 蒲公英 验证报告

- **时间 (Asia/Shanghai)**：2026-12-06 22:47:11 CST
- **状态**：PASS
- **天气控制器**：`UnityProject/Assets/AiBA/Presentation/TianshanWeatherController.cs`
- **鲜花/蒲公英**：`UnityProject/Assets/AiBA/Presentation/TianshanBloomAndDandelionController.cs`
- **满场鲜花计数**：ground+ambient=`440` / structure=`53`
- **日照金山 GoldPhase**：`0.140`
- **截图**：
  - `artifacts/grk-01/01-clear-day.png`
  - `artifacts/grk-01/02-thunderstorm-wet.png`
  - `artifacts/grk-01/03-rainbow-golden-fullbloom.png`

## 复跑命令
```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.Grk01TianshanVerify.RunGrk01 \
  -logFile artifacts/grk-01/unity-grk01.log
```

AudioListener.volume=0 / pause=true（静音批处理）。
