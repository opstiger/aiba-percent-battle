# GRK-05 · 7 大主打球馆曝光/高光/阴影校准 验证报告

- **时间 (Asia/Shanghai)**：2026-12-07 00:29:28 CST
- **状态**：PASS
- **Web 基准**：`71d3509 / v2.49.16`
- **Profile**：7/7 · **截图对**：7/7 · **Web 静帧复制**：7/7
- **独占组件**：`FlagshipLightingCalibrationProfile.cs` + `FlagshipLightingCalibrationApplicator.cs`
- **不改**：`AiBAFilmicGrade.cs` 核心、`VenuePresetManager.cs`、脏共享 HUD/材质文件

## 截图命名

- `{venue}-00-web.png` — 冻结 Web 静帧（能复制才有）
- `{venue}-01-before.png` — AGY `ApplyVenuePreset` 基线
- `{venue}-02-after.png` — GRK-05 校准后

## 日志

```
# GRK-05 verify log
time Asia/Shanghai: 2026-12-07 00:29:19 CST
webBaseline: 71d3509 / v2.49.16
unity: 6000.3.29f1
PROFILE-OK indoor exposure=0.780 bloomThr=0.880 key=1.180 fill=0.220 shadow=0.420
PROFILE-OK theater90s exposure=0.940 bloomThr=0.840 key=0.400 fill=0.240 shadow=0.360
PROFILE-OK lunarCrater exposure=0.840 bloomThr=0.900 key=1.900 fill=0.100 shadow=0.720
PROFILE-OK flowerCourt exposure=0.940 bloomThr=0.900 key=1.280 fill=0.160 shadow=0.420
PROFILE-OK walkingCastle exposure=0.840 bloomThr=0.880 key=1.200 fill=0.120 shadow=0.440
PROFILE-OK rainforest exposure=1.060 bloomThr=0.860 key=1.520 fill=0.340 shadow=0.360
PROFILE-OK christmasEve exposure=0.720 bloomThr=0.900 key=1.020 fill=0.140 shadow=0.500
PROFILE-OK BeachSunset excluded (rule 0.5)
OK indoor load=APlus:AiBA/Venues/indoor/indoor_APlus before(L=0.310 over=0.00% crush=4.20%) after(L=0.301 over=0.00% crush=2.72%) grade(exp=0.780 bloomThr=0.880 lift=-0.006) key=1.180 fill=0.220 shadow=0.420
OK theater90s load=APlus:AiBA/Venues/theater90s/theater90s_APlus before(L=0.324 over=0.00% crush=0.00%) after(L=0.301 over=0.00% crush=0.00%) grade(exp=0.940 bloomThr=0.840 lift=0.028) key=0.400 fill=0.240 shadow=0.360
OK lunarCrater load=APlus:AiBA/Venues/lunarCrater/lunarCrater_APlus before(L=0.310 over=0.00% crush=44.16%) after(L=0.319 over=0.00% crush=43.78%) grade(exp=0.840 bloomThr=0.900 lift=0.006) key=1.900 fill=0.100 shadow=0.720
OK flowerCourt load=APlus:AiBA/Venues/flowerCourt/flowerCourt_APlus before(L=0.652 over=0.00% crush=0.00%) after(L=0.620 over=0.00% crush=0.00%) grade(exp=0.940 bloomThr=0.900 lift=-0.004) key=1.280 fill=0.160 shadow=0.420
OK walkingCastle load=APlus:AiBA/Venues/walkingCastle/walkingCastle_APlus before(L=0.575 over=0.00% crush=2.51%) after(L=0.595 over=0.00% crush=2.22%) grade(exp=0.840 bloomThr=0.880 lift=0.008) key=1.200 fill=0.120 shadow=0.440
OK rainforest load=APlus:AiBA/Venues/rainforest/rainforest_APlus before(L=0.332 over=0.00% crush=0.00%) after(L=0.375 over=0.00% crush=0.00%) grade(exp=1.060 bloomThr=0.860 lift=0.014) key=1.520 fill=0.340 shadow=0.360
OK christmasEve load=APlus:AiBA/Venues/christmasEve/christmasEve_APlus before(L=0.597 over=0.00% crush=0.00%) after(L=0.512 over=0.00% crush=0.00%) grade(exp=0.720 bloomThr=0.900 lift=-0.006) key=1.020 fill=0.140 shadow=0.500
WEB-OK indoor ← web_indoor.png
WEB-OK theater90s ← web_theater90s.png
WEB-OK lunarCrater ← web_lunarcrater.png
WEB-OK flowerCourt ← web_flowercourt.png
WEB-OK walkingCastle ← web_walkingcastle.png
WEB-OK rainforest ← web_rainforest.png
WEB-OK christmasEve ← web_christmaseve.png
```

## 复跑

```bash
"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$(pwd)/UnityProject" \
  -executeMethod AiBA.Content.Editor.Grk05FlagshipLightingVerify.RunGrk05 \
  -logFile artifacts/grk-05/unity-grk05.log
```
