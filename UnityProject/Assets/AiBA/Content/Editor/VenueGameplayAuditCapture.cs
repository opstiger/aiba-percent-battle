using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using AiBA.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AiBA.Content.Editor
{
    /// <summary>
    /// Reproducible Unity batchmode audit & 2-camera capture tool for:
    /// - AGY-S5: indoor & theater90s courtside clearance, floor contact, reflection & lighting
    /// - AGY-S6: rainforest & flowerCourt broadcast silhouette, rim occlusion, exposure & mesh audit
    /// - AGY-S8: lunarCrater & all themed venues visual rim/backboard/net alignment vs physics rim (0, 3.05, -8.36)
    /// </summary>
    public static class VenueGameplayAuditCapture
    {
        private static readonly Vector3 PhysicsRimCenter = new Vector3(0f, 3.05f, -8.00f);

        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run AGY-S7 + AGY-S8")]
        public static void RunAgyS7AndS8()
        {
            RunAgyS7VerifyAndRecord();
            SanitizePrefabPasserBall("lunarCrater");
            SanitizePrefabPasserBall("walkingCastle");
            AssetDatabase.SaveAssets();
            RunAgyS8Audit();
        }

        [MenuItem("AiBA/Venues/Run AGY-S7 Castle Atmosphere Verify & Capture")]
        public static void RunAgyS7VerifyAndRecord()
        {
            string outDir = Path.Combine(RepoRoot, "artifacts/agy-s7");
            string framesDir = Path.Combine(outDir, "frames");
            Directory.CreateDirectory(framesDir);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.45f, 0.48f);

            GameObject sunGo = new GameObject("CastleSun");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(42f, 34f, 0f);
            sun.color = new Color(1.0f, 0.96f, 0.88f);
            sun.intensity = 1.45f;
            sun.shadows = LightShadows.Soft;

            GameObject prefab = Resources.Load<GameObject>("AiBA/Venues/walkingCastle/walkingCastle_APlus");
            GameObject root = UnityEngine.Object.Instantiate(prefab);
            root.transform.position = Vector3.zero;

            var ctrl = root.AddComponent<WalkingCastleAtmosphereController>();
            ctrl.AttachToVenueRoot(root);
            ctrl.StartAtmosphere();

            // Record rest pos of first cloud & first foot to verify StopAndReset()
            Transform sampleCloud = null;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.IndexOf("castleDriftingCloud", StringComparison.OrdinalIgnoreCase) >= 0) { sampleCloud = t; break; }
            Vector3 cloudRestPos = sampleCloud != null ? sampleCloud.localPosition : Vector3.zero;

            GameObject camGo = new GameObject("CastleCam");
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 1200f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.68f, 0.78f);
            cam.depthTextureMode |= DepthTextureMode.Depth;
            var grade = camGo.AddComponent<AiBAFilmicGrade>();
            grade.ApplyVenuePreset("walkingCastle");

            // Render 36 frames (3.0s at 12fps) showing clouds, legs, steam, pennants, and chain net swish at frame 16
            float maxHeave = 0f;
            for (int f = 0; f < 36; f++)
            {
                if (f == 16) ctrl.TriggerNetSwish(1.1f);
                ctrl.StepTime(1f / 12f);
                ctrl.EvaluateDeckMotionOffset(out float heave, out float pitch, out float roll);
                if (Mathf.Abs(heave) > maxHeave) maxHeave = Mathf.Abs(heave);

                Vector3 camPos = new Vector3(-8.8f, 3.9f + heave, 5.2f);
                RenderAndAnalyze(cam, camPos, new Vector3(0f, 2.5f, -8.00f), 50f, 960, 540,
                    Path.Combine(framesDir, $"frame_{f:D3}.png"));
            }

            Vector3 cloudMovedPos = sampleCloud != null ? sampleCloud.localPosition : Vector3.zero;
            float cloudDisplacement = Vector3.Distance(cloudRestPos, cloudMovedPos);

            ctrl.PauseAtmosphere();
            bool pausedOk = !ctrl.IsRunning;
            ctrl.StopAndReset();
            float resetErrorMm = sampleCloud != null ? Vector3.Distance(cloudRestPos, sampleCloud.localPosition) * 1000f : 0f;

            var sb = new StringBuilder();
            sb.AppendLine("# AGY-S7 · 哈尔城堡动态与气氛组件验证报告");
            sb.AppendLine();
            sb.AppendLine($"- **采集时间 (UTC)**：{DateTime.UtcNow:O}");
            sb.AppendLine($"- **独立组件**：`UnityProject/Assets/AiBA/Presentation/WalkingCastleAtmosphereController.cs`");
            sb.AppendLine($"- **自动绑定动态节点**：云海 `{ctrl.CloudCount}`、机脚关节 `{ctrl.LegJointCount}`、烟囱蒸汽 `{ctrl.SteamPlumeCount}`、风幡/布料 `{ctrl.WindClothCount}`、铁链网 `{ctrl.ChainNetCount}`");
            sb.AppendLine($"- **3 秒动态实测**：首朵云位移 `{cloudDisplacement:F2}m`，甲板最大落脚微颤 `{maxHeave * 1000f:F1}mm`");
            sb.AppendLine($"- **启停与归位校验**：`PauseAtmosphere()` = `{(pausedOk ? "PASS" : "FAIL")}`，`StopAndReset()` 归位误差 = `{resetErrorMm:F3}mm`");
            sb.AppendLine();
            File.WriteAllText(Path.Combine(outDir, "agy-s7-verify.md"), sb.ToString(), new UTF8Encoding(false));

            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(camGo);
            UnityEngine.Object.DestroyImmediate(sunGo);
            Debug.Log($"[AGY-S7] Complete: clouds={ctrl.CloudCount}, legs={ctrl.LegJointCount}, steam={ctrl.SteamPlumeCount}, resetErr={resetErrorMm:F3}mm");
        }

        [MenuItem("AiBA/Venues/Apply AGY-S6 Fixes + Re-Audit")]
        public static void ApplyAgyS6FixesAndAudit()
        {
            SanitizePrefabPasserBall("rainforest");
            SanitizePrefabPasserBall("flowerCourt");

            // Lift rainforest overhanging branches/leaves by +2.2m so they frame the top canopy without slashing across Broadcast cam -> rim
            string rfPath = "Assets/AiBA/Resources/AiBA/Venues/rainforest/rainforest_APlus.prefab";
            GameObject rf = PrefabUtility.LoadPrefabContents(rfPath);
            if (rf != null)
            {
                bool mod = false;
                foreach (Transform t in rf.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.IndexOf("OverhangingBranches", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        t.name.IndexOf("OverhangingLeaves", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (t.localPosition.y < 1.8f)
                        {
                            t.localPosition = new Vector3(t.localPosition.x, 2.2f, t.localPosition.z);
                            mod = true;
                            Debug.Log($"[AGY-S6] Lifted '{t.name}' to localPosition.y = 2.2m to clear Broadcast sightline");
                        }
                    }

                    // Shift any left-wing perch branch/foliage/parrot intruding into Broadcast cam (-9.5, 4.2, 4.5) -> rim lane
                    var r = t.GetComponent<Renderer>();
                    if (r != null && t.localPosition.x > -1.5f &&
                        (t.name.IndexOf("PerchWood", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         t.name.IndexOf("PerchFoliage", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         t.name.IndexOf("Parrot", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         t.name.IndexOf("Macaw", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         t.name.IndexOf("Toucan", StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        var b = r.bounds;
                        if (b.center.x < -3.5f && b.center.z > -3.5f && b.center.z < 7.0f)
                        {
                            t.localPosition += new Vector3(-3.0f, 1.4f, 0f);
                            mod = true;
                            Debug.Log($"[AGY-S6] Shifted left-wing broadcast-blocking '{t.name}' (bounds center={b.center}) by (-3.0, +1.4, 0)");
                        }
                    }
                }
                if (mod) PrefabUtility.SaveAsPrefabAsset(rf, rfPath);
                PrefabUtility.UnloadPrefabContents(rf);
            }

            AssetDatabase.SaveAssets();
            RunAgyS6Audit();
        }

        [MenuItem("AiBA/Venues/Apply AGY-S5 Fixes + Re-Audit")]
        public static void ApplyAgyS5FixesAndAudit()
        {
            SanitizePrefabPasserBall("indoor");
            SanitizePrefabPasserBall("theater90s");
            AssetDatabase.SaveAssets();
            RunAgyS5Audit();
        }

        private static void SanitizePrefabPasserBall(string venue)
        {
            string assetPath = $"Assets/AiBA/Resources/AiBA/Venues/{venue}/{venue}_APlus.prefab";
            GameObject contents = PrefabUtility.LoadPrefabContents(assetPath);
            if (contents == null) return;
            bool modified = false;
            foreach (Transform t in contents.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.IndexOf("passerBall", StringComparison.OrdinalIgnoreCase) >= 0 && t.gameObject.activeSelf)
                {
                    t.gameObject.SetActive(false);
                    modified = true;
                    Debug.Log($"[AGY-S5] Disabled static demo ball '{t.name}' in {assetPath}");
                }
            }
            if (modified) PrefabUtility.SaveAsPrefabAsset(contents, assetPath);
            PrefabUtility.UnloadPrefabContents(contents);
        }

        [MenuItem("AiBA/Venues/Run All Audits (AGY-S5 + S6 + S8)")]
        public static void RunAllVenueAudits()
        {
            RunAgyS5Audit();
            RunAgyS6Audit();
            RunAgyS8Audit();
        }

        [MenuItem("AiBA/Venues/Run AGY-S5 Audit (Indoor + Theater90s)")]
        public static void RunAgyS5Audit()
        {
            string outDir = Path.Combine(RepoRoot, "artifacts/agy-s5");
            Directory.CreateDirectory(outDir);

            var sb = new StringBuilder();
            sb.AppendLine("# AGY-S5 · NBA (`indoor`) 与复古馆 (`theater90s`) 实战光影与坐标审计");
            sb.AppendLine();
            sb.AppendLine($"- **采集时间 (UTC)**：{DateTime.UtcNow:O}");
            sb.AppendLine($"- **Unity 版本**：`{Application.unityVersion}` / GPU：`{SystemInfo.graphicsDeviceName}`");
            sb.AppendLine($"- **统一物理篮圈基准**：`({PhysicsRimCenter.x:F3}, {PhysicsRimCenter.y:F3}, {PhysicsRimCenter.z:F3})`");
            sb.AppendLine();

            foreach (string venue in new[] { "indoor", "theater90s" })
            {
                AuditIndoorOrTheater(venue, outDir, sb);
            }

            string reportPath = Path.Combine(outDir, "agy-s5-audit.md");
            File.WriteAllText(reportPath, sb.ToString(), new UTF8Encoding(false));
            Debug.Log($"[AGY-S5] Audit complete -> {reportPath}");
        }

        [MenuItem("AiBA/Venues/Run AGY-S6 Audit (Rainforest + FlowerCourt)")]
        public static void RunAgyS6Audit()
        {
            string outDir = Path.Combine(RepoRoot, "artifacts/agy-s6");
            Directory.CreateDirectory(outDir);

            var sb = new StringBuilder();
            sb.AppendLine("# AGY-S6 · 森林 (`rainforest`) 与鲜花场 (`flowerCourt`) 实战轮廓、遮挡与曝光审计");
            sb.AppendLine();
            sb.AppendLine($"- **采集时间 (UTC)**：{DateTime.UtcNow:O}");
            sb.AppendLine($"- **Unity 版本**：`{Application.unityVersion}` / GPU：`{SystemInfo.graphicsDeviceName}`");
            sb.AppendLine();

            foreach (string venue in new[] { "rainforest", "flowerCourt" })
            {
                AuditOutdoorSilhouette(venue, outDir, sb);
            }

            string reportPath = Path.Combine(outDir, "agy-s6-audit.md");
            File.WriteAllText(reportPath, sb.ToString(), new UTF8Encoding(false));
            Debug.Log($"[AGY-S6] Audit complete -> {reportPath}");
        }

        [MenuItem("AiBA/Venues/Run AGY-S8 Audit (All Venues Hoop & Rim Alignment)")]
        public static void RunAgyS8Audit()
        {
            string outDir = Path.Combine(RepoRoot, "artifacts/agy-s8");
            Directory.CreateDirectory(outDir);

            var sb = new StringBuilder();
            sb.AppendLine("# AGY-S8 · 月球与主题场公用篮架视觉坐标 vs 统一物理篮圈对齐审计");
            sb.AppendLine();
            sb.AppendLine($"- **采集时间 (UTC)**：{DateTime.UtcNow:O}");
            sb.AppendLine($"- **统一物理篮圈基准**：`({PhysicsRimCenter.x:F3}, {PhysicsRimCenter.y:F3}, {PhysicsRimCenter.z:F3})`");
            sb.AppendLine();
            sb.AppendLine("| 场地 | 视觉篮圈/篮网节点 | 视觉中心 (X, Y, Z) | 偏差 Δ (mm) | 篮板中心 (X, Y, Z) | 链网/篮网节点数 |");
            sb.AppendLine("| --- | --- | --- | ---: | --- | ---: |");

            string[] venues = { "lunarCrater", "indoor", "theater90s", "flowerCourt", "rainforest", "walkingCastle", "christmasEve" };
            foreach (string venue in venues)
            {
                AuditVenueHoop(venue, outDir, sb);
            }

            string reportPath = Path.Combine(outDir, "agy-s8-audit.md");
            File.WriteAllText(reportPath, sb.ToString(), new UTF8Encoding(false));
            Debug.Log($"[AGY-S8] Audit complete -> {reportPath}");
        }

        private static void AuditIndoorOrTheater(string venue, string outDir, StringBuilder sb)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = venue == "theater90s" ? new Color(0.18f, 0.21f, 0.27f) : new Color(0.28f, 0.28f, 0.30f);

            string prefabPath = $"AiBA/Venues/{venue}/{venue}_APlus";
            GameObject prefab = Resources.Load<GameObject>(prefabPath);
            if (prefab == null)
            {
                sb.AppendLine($"## `{venue}` — MISSING PREFAB `{prefabPath}`");
                return;
            }

            GameObject root = UnityEngine.Object.Instantiate(prefab);
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;

            var renderers = root.GetComponentsInChildren<Renderer>(true);
            var courtFloors = new List<Renderer>();
            var boardRenderers = new List<Renderer>();
            var rimRenderers = new List<Renderer>();
            var backboardRenderers = new List<Renderer>();
            var reflectiveMats = new List<string>();
            int shadowCasters = 0;

            foreach (var r in renderers)
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                string n = r.gameObject.name.ToLowerInvariant();
                if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) shadowCasters++;

                if (n.Contains("courtfloor") || n.Contains("court_floor") || n.Contains("hardwood") || n == "mesh_0")
                    courtFloors.Add(r);
                if (n.Contains("board") && !n.Contains("backboard") && !n.Contains("scoreboard") && !n.Contains("billboard"))
                    boardRenderers.Add(r);
                if (n.Contains("mesh_357") || n.Contains("mesh_358") || n.Contains("mesh_359"))
                    boardRenderers.Add(r);
                if (n.Contains("rim") || n.Contains("hoop_ring"))
                    rimRenderers.Add(r);
                if (n.Contains("backboard") || n.Contains("glass"))
                    backboardRenderers.Add(r);

                foreach (var m in r.sharedMaterials)
                {
                    if (m != null && m.shader != null && m.shader.name.Contains("CourtReflective"))
                    {
                        float mult = m.HasProperty("_ReflMultiplier") ? m.GetFloat("_ReflMultiplier") : 1f;
                        reflectiveMats.Add($"{r.gameObject.name} ({m.name}, reflMult={mult:F2})");
                    }
                }
            }

            // Add stage key directional light matching IndoorArenaAtmosphere / Web 71d3509
            GameObject keyLightGo = new GameObject("ArenaKeyLight");
            Light keyLight = keyLightGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.transform.rotation = Quaternion.Euler(52f, -18f, 0f);
            keyLight.color = venue == "theater90s" ? new Color(1.0f, 0.94f, 0.84f) : new Color(1.0f, 0.96f, 0.90f);
            keyLight.intensity = venue == "theater90s" ? 1.35f : 1.55f;
            keyLight.shadows = LightShadows.Soft;

            // Setup camera with FilmicGrade + AiBAPlanarFloorReflection
            GameObject camGo = new GameObject("AuditCamera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 300f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = venue == "theater90s" ? new Color(0.08f, 0.105f, 0.153f) : new Color(0.05f, 0.06f, 0.09f);
            cam.depthTextureMode |= DepthTextureMode.Depth;

            var grade = camGo.AddComponent<AiBAFilmicGrade>();
            grade.ApplyVenuePreset(venue);

            var planar = camGo.AddComponent<AiBAPlanarFloorReflection>();
            planar.courtY = 0.015f;
            planar.reflectionStrength = venue == "theater90s" ? 0.42f : 0.38f;
            planar.activeForCurrentVenue = true;

            // Capture 1: Portrait Shot Cam (720x1280)
            string shotPng = Path.Combine(outDir, $"{venue}_shot_portrait.png");
            var shotStats = RenderAndAnalyze(cam, new Vector3(0f, 2.35f, 4.6f), new Vector3(0f, 2.65f, -8.00f), 56f, 720, 1280, shotPng, planar);

            // Capture 2: Broadcast / Corner Wide Cam (1280x720)
            string widePng = Path.Combine(outDir, $"{venue}_wide_broadcast.png");
            var wideStats = RenderAndAnalyze(cam, new Vector3(-9.2f, 3.8f, 3.6f), new Vector3(0f, 1.8f, -8.00f), 48f, 1280, 720, widePng, planar);

            // Capture 3: Baseline Photographer & Boards Close-up (1280x720)
            string basePng = Path.Combine(outDir, $"{venue}_baseline_clearance.png");
            RenderAndAnalyze(cam, new Vector3(-5.8f, 1.95f, -5.2f), new Vector3(0.5f, 1.0f, -11.4f), 50f, 1280, 720, basePng, planar);

            sb.AppendLine($"## `{venue}`");
            sb.AppendLine();
            sb.AppendLine($"- **渲染器总数**：`{renderers.Length}`（投射阴影：`{shadowCasters}`）");
            sb.AppendLine($"- **倒影材质绑定**：`{(reflectiveMats.Count > 0 ? string.Join(", ", reflectiveMats.Distinct()) : "未检测到 AiBACourtReflective")}`");
            sb.AppendLine($"- **地板平面 Y 接触**：");
            foreach (var cf in courtFloors.Take(4))
            {
                var b = cf.bounds;
                sb.AppendLine($"  - `{cf.gameObject.name}`: `topY = {b.max.y:F4}m`, `center = ({b.center.x:F2}, {b.center.y:F3}, {b.center.z:F2})`, `size = ({b.size.x:F2}, {b.size.y:F3}, {b.size.z:F2})`");
            }
            sb.AppendLine($"- **场边广告板/边界坐标**：");
            foreach (var br in boardRenderers.Distinct().Take(8))
            {
                var b = br.bounds;
                sb.AppendLine($"  - `{br.gameObject.name}`: `center = ({b.center.x:F2}, {b.center.y:F2}, {b.center.z:F2})`, `minZ = {b.min.z:F2}`, `maxZ = {b.max.z:F2}`, `minX = {b.min.x:F2}`, `maxX = {b.max.x:F2}`");
            }
            sb.AppendLine($"- **画面曝光统计**：");
            sb.AppendLine($"  - 竖屏投篮机位 (`{Path.GetFileName(shotPng)}`): 平均亮度 `{shotStats.meanLuma:F3}`，过曝(>0.96) `{shotStats.overexposedPct:F2}%`，死黑(<0.03) `{shotStats.darkPct:F2}%`");
            sb.AppendLine($"  - 侧翼广角机位 (`{Path.GetFileName(widePng)}`): 平均亮度 `{wideStats.meanLuma:F3}`，过曝(>0.96) `{wideStats.overexposedPct:F2}%`，死黑(<0.03) `{wideStats.darkPct:F2}%`");
            sb.AppendLine($"  - 底线净空特写：`{Path.GetFileName(basePng)}`");
            sb.AppendLine();

            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(camGo);
            UnityEngine.Object.DestroyImmediate(keyLightGo);
        }

        private static void AuditOutdoorSilhouette(string venue, string outDir, StringBuilder sb)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = venue == "rainforest" ? new Color(0.24f, 0.30f, 0.24f) : new Color(0.42f, 0.45f, 0.48f);

            string prefabPath = $"AiBA/Venues/{venue}/{venue}_APlus";
            GameObject prefab = Resources.Load<GameObject>(prefabPath);
            if (prefab == null)
            {
                sb.AppendLine($"## `{venue}` — MISSING PREFAB `{prefabPath}`");
                return;
            }

            GameObject root = UnityEngine.Object.Instantiate(prefab);
            root.transform.position = Vector3.zero;

            // Add temporary MeshColliders to check exact line-of-sight from Broadcast & Shot cameras to PhysicsRimCenter
            var addedColliders = new List<Collider>();
            var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            int singleSidedCount = 0;
            int missingMeshCount = 0;
            var nearRimMeshes = new List<string>();

            foreach (var mr in renderers)
            {
                if (!mr.enabled || !mr.gameObject.activeInHierarchy) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) { missingMeshCount++; continue; }

                // Check if bounds intrude into the rim sightline box (x in [-2.2, 2.2], y in [2.3, 4.6], z in [-8.2, 4.0])
                var b = mr.bounds;
                bool overlapsSightCorridor =
                    b.max.x > -2.2f && b.min.x < 2.2f &&
                    b.max.y > 2.3f && b.min.y < 4.6f &&
                    b.max.z > -8.0f && b.min.z < 4.0f;

                if (overlapsSightCorridor && !mr.gameObject.name.ToLowerInvariant().Contains("floor") &&
                    !mr.gameObject.name.ToLowerInvariant().Contains("ground") &&
                    !mr.gameObject.name.ToLowerInvariant().Contains("court") &&
                    !mr.gameObject.name.ToLowerInvariant().Contains("meadow"))
                {
                    nearRimMeshes.Add($"{mr.gameObject.name} (center=({b.center.x:F2},{b.center.y:F2},{b.center.z:F2}), size=({b.size.x:F1},{b.size.y:F1},{b.size.z:F1}))");
                    if (mr.GetComponent<Collider>() == null && mf.sharedMesh.vertexCount < 250000)
                    {
                        var mc = mr.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = mf.sharedMesh;
                        addedColliders.Add(mc);
                    }
                }

                foreach (var m in mr.sharedMaterials)
                {
                    if (m != null && m.HasProperty("_Cull") && Mathf.Approximately(m.GetFloat("_Cull"), 2f))
                        singleSidedCount++;
                }
            }

            Physics.SyncTransforms();

            Vector3 shotCamPos = new Vector3(0f, 2.35f, 4.6f);
            Vector3 broadcastCamPos = new Vector3(-9.5f, 4.2f, 4.5f);
            Vector3 cornerCamPos = new Vector3(7.4f, 2.2f, -6.5f);

            string shotLos = CheckSightline(shotCamPos, PhysicsRimCenter);
            string broadcastLos = CheckSightline(broadcastCamPos, PhysicsRimCenter);
            string cornerLos = CheckSightline(cornerCamPos, PhysicsRimCenter);

            // Add outdoor sun directional light matching venue preset
            GameObject sunGo = new GameObject("OutdoorSunLight");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = venue == "rainforest" ? Quaternion.Euler(46f, -32f, 0f) : Quaternion.Euler(44f, 28f, 0f);
            sun.color = venue == "rainforest" ? new Color(1.0f, 0.94f, 0.78f) : new Color(1.0f, 0.98f, 0.93f);
            sun.intensity = venue == "rainforest" ? 1.45f : 1.40f;
            sun.shadows = LightShadows.Soft;

            // Render captures
            GameObject camGo = new GameObject("AuditCamera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 600f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = venue == "rainforest" ? new Color(0.18f, 0.28f, 0.22f) : new Color(0.45f, 0.65f, 0.85f);
            cam.depthTextureMode |= DepthTextureMode.Depth;

            var grade = camGo.AddComponent<AiBAFilmicGrade>();
            grade.ApplyVenuePreset(venue);

            string shotPng = Path.Combine(outDir, $"{venue}_shot_portrait.png");
            var shotStats = RenderAndAnalyze(cam, shotCamPos, PhysicsRimCenter, 56f, 720, 1280, shotPng);

            string broadcastPng = Path.Combine(outDir, $"{venue}_broadcast_wide.png");
            var broadcastStats = RenderAndAnalyze(cam, broadcastCamPos, new Vector3(0f, 2.4f, -8.36f), 48f, 1280, 720, broadcastPng);

            string rimPng = Path.Combine(outDir, $"{venue}_rim_silhouette.png");
            RenderAndAnalyze(cam, new Vector3(-2.8f, 3.2f, -3.5f), PhysicsRimCenter, 42f, 1280, 720, rimPng);

            sb.AppendLine($"## `{venue}`");
            sb.AppendLine();
            sb.AppendLine($"- **视线遮挡射线检测（目标物理篮圈 `0, 3.05, -8.36`）**：");
            sb.AppendLine($"  - 弧顶投篮机位 (`0, 2.35, 4.6`)：{shotLos}");
            sb.AppendLine($"  - 转播机位 (`-9.5, 4.2, 4.5`)：{broadcastLos}");
            sb.AppendLine($"  - 右底角机位 (`7.4, 2.2, -6.5`)：{cornerLos}");
            sb.AppendLine($"- **进入篮筐视线走廊包围盒的网格数**：`{nearRimMeshes.Count}`{(nearRimMeshes.Count > 0 ? " -> " + string.Join("; ", nearRimMeshes.Take(6)) : "（无侵入）")}");
            sb.AppendLine($"- **网格完整性**：空 MeshRenderer `{missingMeshCount}`，单面剔除材质槽 `{singleSidedCount}`");
            sb.AppendLine($"- **曝光与对比度统计**：");
            sb.AppendLine($"  - 竖屏投篮 (`{Path.GetFileName(shotPng)}`): 平均亮度 `{shotStats.meanLuma:F3}`，过曝(>0.96) `{shotStats.overexposedPct:F2}%`，死黑(<0.03) `{shotStats.darkPct:F2}%`");
            sb.AppendLine($"  - 转播广角 (`{Path.GetFileName(broadcastPng)}`): 平均亮度 `{broadcastStats.meanLuma:F3}`，过曝(>0.96) `{broadcastStats.overexposedPct:F2}%`，死黑(<0.03) `{broadcastStats.darkPct:F2}%`");
            sb.AppendLine($"  - 篮筐轮廓特写：`{Path.GetFileName(rimPng)}`");
            sb.AppendLine();

            foreach (var c in addedColliders) if (c != null) UnityEngine.Object.DestroyImmediate(c);
            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(camGo);
            UnityEngine.Object.DestroyImmediate(sunGo);
        }

        private static void AuditVenueHoop(string venue, string outDir, StringBuilder sb)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            string prefabPath = $"AiBA/Venues/{venue}/{venue}_APlus";
            GameObject prefab = Resources.Load<GameObject>(prefabPath);
            if (prefab == null)
            {
                sb.AppendLine($"| `{venue}` | MISSING | - | - | - | 0 |");
                return;
            }

            GameObject root = UnityEngine.Object.Instantiate(prefab);
            root.transform.position = Vector3.zero;

            var renderers = root.GetComponentsInChildren<Renderer>(true);
            Renderer bestRim = null;
            float bestRimDist = float.MaxValue;
            Renderer bestBoard = null;
            float bestBoardDist = float.MaxValue;
            int netCount = 0;

            foreach (var r in renderers)
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                string n = r.gameObject.name.ToLowerInvariant();
                var b = r.bounds;
                float distToPhysicsRim = Vector3.Distance(b.center, PhysicsRimCenter);

                if (n.Contains("net") || n.Contains("chain"))
                    netCount++;

                // Candidate rim: match actual torus/ring (explicitly exclude rimConnector / RimNeck!)
                bool isNeck = n.Contains("neck") || n.Contains("connector") || n.Contains("bracket") || n.Contains("plate");
                bool isRimNamed = !isNeck && (n.Contains("rim") || n.Contains("hoopring") || n.Contains("hoop_ring"));
                bool isRimShapedNearPhysics = !isNeck && distToPhysicsRim < 0.85f &&
                    b.size.x > 0.42f && b.size.x < 0.75f && b.size.y < 0.14f && b.size.z > 0.42f && b.size.z < 0.75f;
                if ((isRimNamed || isRimShapedNearPhysics) && distToPhysicsRim < bestRimDist)
                {
                    bestRim = r;
                    bestRimDist = distToPhysicsRim;
                }

                // Candidate backboard: near z=-8.6..-9.2, y=3.0..4.0
                bool isBoardNamed = n.Contains("backboard") || n.Contains("board_glass");
                bool isBoardShaped = Mathf.Abs(b.center.x) < 0.5f && b.center.y > 2.8f && b.center.y < 4.3f && b.center.z < -8.2f && b.center.z > -9.6f && b.size.x > 1.2f && b.size.x < 2.6f && b.size.y > 0.8f && b.size.y < 1.8f;
                if ((isBoardNamed || isBoardShaped) && distToPhysicsRim < bestBoardDist)
                {
                    bestBoard = r;
                    bestBoardDist = distToPhysicsRim;
                }
            }

            string rimName = bestRim != null ? bestRim.gameObject.name : "未检出独立篮圈(依赖公用篮架)";
            string rimPosStr = bestRim != null
                ? $"({bestRim.bounds.center.x:F3}, {bestRim.bounds.center.y:F3}, {bestRim.bounds.center.z:F3})"
                : "-";
            string deltaStr = bestRim != null
                ? $"{Vector3.Distance(bestRim.bounds.center, PhysicsRimCenter) * 1000f:F1} (dx={(bestRim.bounds.center.x - PhysicsRimCenter.x) * 1000f:+0.0;-0.0}, dy={(bestRim.bounds.center.y - PhysicsRimCenter.y) * 1000f:+0.0;-0.0}, dz={(bestRim.bounds.center.z - PhysicsRimCenter.z) * 1000f:+0.0;-0.0})"
                : "-";
            string boardStr = bestBoard != null
                ? $"{bestBoard.gameObject.name} ({bestBoard.bounds.center.x:F2}, {bestBoard.bounds.center.y:F2}, {bestBoard.bounds.center.z:F2})"
                : "-";

            sb.AppendLine($"| `{venue}` | `{rimName}` | `{rimPosStr}` | `{deltaStr}` | `{boardStr}` | {netCount} |");

            // Capture side profile of hoop vs physics marker for lunarCrater, walkingCastle, christmasEve
            if (venue == "lunarCrater" || venue == "walkingCastle" || venue == "christmasEve" || venue == "theater90s")
            {
                GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                marker.transform.position = PhysicsRimCenter;
                marker.transform.localScale = Vector3.one * 0.08f;
                var mMat = new Material(Shader.Find("Unlit/Color"));
                mMat.color = Color.green;
                marker.GetComponent<Renderer>().sharedMaterial = mMat;

                GameObject camGo = new GameObject("HoopCam");
                Camera cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.08f, 0.10f, 0.14f);
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 200f;

                string png = Path.Combine(outDir, $"{venue}_hoop_side.png");
                RenderAndAnalyze(cam, new Vector3(2.8f, 3.35f, -7.8f), PhysicsRimCenter, 42f, 960, 720, png);

                UnityEngine.Object.DestroyImmediate(marker);
                UnityEngine.Object.DestroyImmediate(camGo);
            }

            UnityEngine.Object.DestroyImmediate(root);
        }

        private static string CheckSightline(Vector3 from, Vector3 to)
        {
            Vector3 dir = to - from;
            float dist = dir.magnitude;
            var hits = Physics.RaycastAll(from, dir.normalized, dist - 0.35f);
            if (hits.Length == 0) return "通畅（0 遮挡）";
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            var top = hits.Take(3).Select(h => $"`{h.collider.gameObject.name}` @ {h.distance:F2}m");
            return $"命中 {hits.Length} 个网格: {string.Join(", ", top)}";
        }

        private struct ImageStats
        {
            public float meanLuma;
            public float overexposedPct;
            public float darkPct;
        }

        private static ImageStats RenderAndAnalyze(Camera cam, Vector3 pos, Vector3 lookAt, float fov, int width, int height, string pngPath, AiBAPlanarFloorReflection planar = null)
        {
            cam.transform.position = pos;
            cam.transform.LookAt(lookAt, Vector3.up);
            cam.fieldOfView = fov;
            if (planar != null) planar.RenderReflectionNow(cam, width, height);

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;

            File.WriteAllBytes(pngPath, tex.EncodeToPNG());

            Color32[] pixels = tex.GetPixels32();
            double sumLuma = 0;
            int over = 0;
            int dark = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                float l = (0.2126f * pixels[i].r + 0.7152f * pixels[i].g + 0.0722f * pixels[i].b) / 255f;
                sumLuma += l;
                if (l > 0.96f) over++;
                if (l < 0.03f) dark++;
            }

            var stats = new ImageStats
            {
                meanLuma = (float)(sumLuma / pixels.Length),
                overexposedPct = 100f * over / pixels.Length,
                darkPct = 100f * dark / pixels.Length
            };

            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            return stats;
        }
    }
}
