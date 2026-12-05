# AiBA A+ 跨引擎资产迁移与渲染对齐规范（Three.js r187 → Unity Built-in / iOS Metal）

> **核心原则**：Web（Three.js r187）保持唯一场景资产源（Single Source of Truth）。禁止看截图用基础几何重新建模，禁止未经授权的简化。所有场馆统一走「**提取（GLB级二进制几何 + 无损 PNG 贴图 + JSON Manifest）→ Unity Editor 自动导入 Prefab → 渲染管线对齐 → 5 机位 Gate 1~3 自动化验收**」标准流水线。

---

## 一、标准命令流（一键同步任意球场）

1. **提取 Web 场景资产 + 5 机位基准真值截图**（强制静音、无钥匙串弹窗）：
   ```bash
   node scripts/aiba-venue-extractor.mjs --venue <venueId> --out artifacts/aplus-extract/<venueId>
   ```
2. **Unity Editor 自动无损导入并复拍 5 机位**：
   ```bash
   /Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity \
     -batchmode -projectPath UnityProject \
     -executeMethod AiBA.Content.Editor.VenueAPlusImporter.ImportAndCaptureLunarCrater \
     -quit -logFile -
   ```
3. **Gate 1~3 自动化验收与差异热力图**：
   ```bash
   python3 scripts/aplus-gate-verify.py --venue <venueId>
   ```

---

## 二、月球试验田实战总结：8 大跨引擎差异根因与永久避坑方案

以下 8 条全部已固化进 `scripts/aiba-venue-extractor.mjs`、`VenueAPlusImporter.cs`、`VertexColorTerrain.shader` 与 `AiBAFilmicGrade.shader`，后续迁移复古球场、湖人馆、新疆鲜花、哈尔移动城堡、热带雨林时**自动生效**：

| # | 症状（对比 Web 原图） | 根本原因（Three.js r187 vs Unity Built-in） | 永久解决方式 |
|---|---|---|---|
| 1 | **石头太黑、金属太亮太黄、暗部死黑** | Three.js r187 的 `Material.color` 与 `vertexColors` 内部存储为 **Linear 空间**；Unity Built-in Gamma 模式下直接赋值会导致中灰 `0.5` 被压暗到 `0.214`，高饱和色暗通道归零。 | `VenueAPlusImporter.ThreeLinearToUnityColor()` 自动判断 `QualitySettings.activeColorSpace == ColorSpace.Gamma`，对所有材质色与顶点色统一执行 `Mathf.LinearToGammaSpace`。 |
| 2 | **高光发冲、缺电影感/胶片柔光** | Web 原版 `renderer.toneMapping = ACESFilmicToneMapping` + `grade.js` 柔化高光并微压暗角；Unity 相机直出无色调映射。 | 新增全屏后处理 `AiBAFilmicGrade.cs` + `AiBAFilmicGrade.shader`（Three.js 同款 ACES Filmic 公式 + 曝光/饱和度/暗角控制），验证相机与主相机统一挂载。 |
| 3 | **地面划线（三分线/罚球区）消失** | Web 户外球场（月球/草甸等）通过 `material.onBeforeCompile` 注入世界坐标投影 uniform（`lunarMarkings` + `lunarMarkingBounds`），常规遍历 `m.map` 抓不到。 | 提取器自动对覆写了 `onBeforeCompile` 的材质执行捕获，将投影贴图无损存为 `overlayMap` + `overlayBounds`；`VertexColorTerrain.shader` 使用镜像世界坐标 `(-worldPos.x, worldPos.z)` 1:1 采样叠加。 |
| 4 | **地面纹理丢失（变成 16×16 纯色）** | Web 的 `regolith_albedo.jpg` / `regolith_bump.jpg` 为异步 `Image` 加载，初态为 16×16 占位图；若提前冻结 `rAF` 或不等加载即提取会抓到占位图。 | 提取器先调用 `applyScenePreset` 并保持 `rAF` 运行，在 Node 侧等待 `2.2s` 待所有异步贴图加载完毕，再冻结 `rAF` 提取与截屏。 |
| 5 | **物体在地面上没有影子** | 自定义 `ForwardBase` CG Shader（如 `VertexColorTerrain.shader`）未引入 `AutoLight.cginc` / `#pragma multi_compile_fwdbase` / `SHADOW_ATTENUATION`，不会采样 ShadowMap。 | 在地形着色器补齐 `AutoLight.cginc`、`SHADOW_COORDS`、`TRANSFER_SHADOW`、`SHADOW_ATTENUATION` 与 `Fallback "Diffuse"`，并配置 4 级联 `VeryHigh`（`120m` 距离）实时阴影。 |
| 6 | **地面颗粒纹理过深、对比度过重** | `regolith_bump.jpg` 有限差分法线扰动系数过大，叠加未柔化的高对比 Albedo 导致坑洞过黑。 | `VertexColorTerrain.shader` 复刻 `world-wonders.js:443` 柔化 Albedo 对比度，凹凸扰动系数控制在 `~1.05`。 |
| 7 | **发射塔被白布糊住 / 太阳光斑过大** | `lunarSolarShafts` 属于 Additive 叠加 `ShaderMaterial`，默认透明度过高在发射塔前叠成死白锥体；太阳日冕纹理衰减指数 `2.4` 过缓导致光斑大 4 倍。 | 区分 `corona`（陡峭核心 `pow(1-r*2.2, 3.6)` + 极柔外晕）与 `shafts`（超低透明度 `0.032`），结构细节清晰毕现。 |
| 8 | **角色隐藏连坐球场 / macOS 钥匙串弹窗** | 隐藏 `SkinnedMesh` 时若向上隐藏顶层 `Group` 会连坐球场网格；macOS `Google Chrome for Testing` 默认访问系统钥匙串弹出密码框。 | 仅直接隐藏 `SkinnedMesh` 本体；Chrome 启动参数固定加 `--use-mock-keychain --password-store=basic --no-first-run --mute-audio`，并持续排空 `stderr` 防 pipe 阻塞。 |
| 9 | **半透明无贴图 `MeshBasicMaterial` 变成不透明纯白块** | Unity Built-in 的 `Unlit/Transparent` 不支持 `_Color` 和 `opacity`，无贴图时直接渲染为 `rgba(1,1,1,1)` 实心白面（如月球发射塔上的 `mesh_133` 透明锥晕）。 | 统一改用自定义 `AiBA/UnlitColorTransparent`（支持 `_Color` 透明度与 `_MainTex`）及 `AiBA/AdditiveGlow`（`Blend SrcAlpha One`），彻底替代 `Unlit/Transparent` 与 `Legacy Shaders/Particles/Additive`。 |

---

## 三、验收四道关卡标准（Gates 1~4）

- **Gate 1（几何一致性）**：Web vs Unity 的 Mesh 数、Instanced 实例数、顶点数、三角面数必须 **100% 精确相等**。
- **Gate 2（材质与贴图一致性）**：材质数、无损 PNG 贴图数、ShaderMaterial 专项映射数必须 **100% 覆盖**，不允许静默丢失。
- **Gate 3（5 机位视觉一致性）**：同一机位/FOV/分辨率生成 `web_cam*.png`、`unity_cam*.png`、`diff_cam*.png`（差异热力图）与 `compare_cam*.png`（三联图），输出 MAE / RMSE / PSNR / SSIM 量化指标并人工复核。
- **Gate 4（iOS 真机性能）**：在视觉保真通过后，再做材质合并 / GPU Instancing / DrawCall 与 20 分钟连续游戏帧耗时验证（先保真、后优化，绝不混做）。
