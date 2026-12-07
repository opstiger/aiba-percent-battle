using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using AiBA.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace AiBA.Content.Editor
{
    /// <summary>
    /// AGY-S4 Mobile Quality &amp; Performance Budget Benchmark (Unity Editor Metal, Portrait 720x1280).
    /// Measures per-venue Shot &amp; Wide camera frame-time percentiles (P50/P95/P99), active renderer/draw-call counts,
    /// triangle/vertex totals, peak memory, and post-switch memory release across all 7 A+ venues.
    /// </summary>
    public static class VenueMobileBudgetBenchmark
    {
        private const int Width = 720;
        private const int Height = 1280;
        private const int WarmupFrames = 3;
        private const int MeasureFrames = 24;

        private static readonly string[] Venues =
        {
            "rainforest",
            "indoor",
            "theater90s",
            "flowerCourt",
            "walkingCastle",
            "lunarCrater",
            "christmasEve"
        };

        [Serializable]
        private class CamMetrics
        {
            public string cameraId;
            public float p50Ms;
            public float p95Ms;
            public float p99Ms;
            public float avgMs;
        }

        [Serializable]
        private class VenueMetrics
        {
            public string venue;
            public string prefabPath;
            public float diskMiB;
            public int activeRenderers;
            public int estimatedDrawCalls;
            public long totalVertices;
            public long totalTriangles;
            public float memBeforeMiB;
            public float memPeakMiB;
            public float memAfterReleaseMiB;
            public float memRetainedDeltaMiB;
            public CamMetrics shotCam;
            public CamMetrics wideCam;
        }

        [Serializable]
        private class BenchmarkReport
        {
            public string taskId = "AGY-S4";
            public string environment;
            public string unityVersion;
            public string graphicsDevice;
            public string resolution;
            public string capturedAtUtc;
            public VenueMetrics[] venues;
        }

        [MenuItem("AiBA/A+ Pipeline/Run Mobile Budget Benchmark (AGY-S4)")]
        public static void RunBenchmark()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            string outDir = Path.Combine(projectRoot, "artifacts", "agy-s4");
            Directory.CreateDirectory(outDir);

            var results = new List<VenueMetrics>();
            foreach (string venue in Venues)
            {
                results.Add(MeasureVenue(venue, projectRoot));
            }

            var report = new BenchmarkReport
            {
                environment = $"Unity Editor Batchmode ({SystemInfo.operatingSystem}, Portrait {Width}x{Height}, iPhone offline -> on-device script VenueDeviceBudgetMonitor.cs provided)",
                unityVersion = Application.unityVersion,
                graphicsDevice = SystemInfo.graphicsDeviceName,
                resolution = $"{Width}x{Height}",
                capturedAtUtc = DateTime.UtcNow.ToString("o"),
                venues = results.ToArray()
            };

            string jsonPath = Path.Combine(outDir, "mobile-budget-report.json");
            File.WriteAllText(jsonPath, JsonUtility.ToJson(report, true), Encoding.UTF8);

            string mdPath = Path.Combine(projectRoot, "docs", "migration", "AGY-S4-MOBILE-BUDGET-REPORT.zh-CN.md");
            File.WriteAllText(mdPath, BuildMarkdownReport(report), Encoding.UTF8);

            Debug.Log($"[AiBA][AGY-S4] Benchmark DONE! JSON={jsonPath}, MD={mdPath}");
        }

        private static VenueMetrics MeasureVenue(string venue, string projectRoot)
        {
            Resources.UnloadUnusedAssets();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            float memBefore = Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f);

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            string resPath = $"AiBA/Venues/{venue}/{venue}_APlus";
            var prefab = Resources.Load<GameObject>(resPath);
            if (prefab == null)
            {
                Debug.LogWarning($"[AiBA][AGY-S4] Missing prefab: {resPath}");
                return new VenueMetrics { venue = venue, prefabPath = resPath };
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            // Count active renderers, submesh draw calls, vertices & triangles
            int activeRenderers = 0;
            int drawCalls = 0;
            long totalVerts = 0;
            long totalTris = 0;
            var renderers = instance.GetComponentsInChildren<MeshRenderer>(false);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || !r.enabled) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                activeRenderers++;
                drawCalls += Mathf.Max(1, mf.sharedMesh.subMeshCount);
                totalVerts += mf.sharedMesh.vertexCount;
                totalTris += mf.sharedMesh.triangles.Length / 3;
            }

            // Setup minimal canonical lighting + camera matching live runtime
            var sunGo = new GameObject("BenchSun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

            var camGo = new GameObject("BenchPortraitCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.16f, 0.22f, 1f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 800f;
            cam.allowHDR = true;

            var grade = camGo.AddComponent<AiBAFilmicGrade>();
            grade.ApplyVenuePreset(venue);

            AiBAPlanarFloorReflection floorRefl = null;
            if (venue == "theater90s" || venue == "indoor")
            {
                floorRefl = camGo.AddComponent<AiBAPlanarFloorReflection>();
                floorRefl.courtY = 0.015f;
                floorRefl.reflectionStrength = venue == "theater90s" ? 0.45f : 0.38f;
                floorRefl.activeForCurrentVenue = true;
                drawCalls += Mathf.RoundToInt(drawCalls * 0.45f); // reflection pass draw-call estimate
            }

            var particles = instance.GetComponent<Theater90sAtmosphereParticles>();
            if (particles != null) particles.BuildIfNeeded();

            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;

            // Shot camera (portrait FOV 62, top-of-key shooting angle)
            var shotCam = MeasureCamera(cam, floorRefl, "shot_top_key",
                new Vector3(0f, 2.35f, 3.6f), new Vector3(0f, 2.15f, -8.36f), 62f);

            // Wide camera (portrait FOV 66, wide overview)
            var wideCam = MeasureCamera(cam, floorRefl, "wide_overview",
                new Vector3(0f, 6.2f, 8.5f), new Vector3(0f, 1.8f, -10.0f), 66f);

            float memPeak = Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f);

            // Cleanup & measure venue-switch memory release
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(camGo);
            UnityEngine.Object.DestroyImmediate(sunGo);
            UnityEngine.Object.DestroyImmediate(instance);
            prefab = null;
            Resources.UnloadUnusedAssets();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            float memAfter = Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f);

            string diskDir = Path.Combine(projectRoot, "UnityProject", "Assets", "AiBA", "Resources", "AiBA", "Venues", venue);
            float diskMiB = ComputeDirSizeMiB(diskDir);

            return new VenueMetrics
            {
                venue = venue,
                prefabPath = resPath,
                diskMiB = (float)Math.Round(diskMiB, 2),
                activeRenderers = activeRenderers,
                estimatedDrawCalls = drawCalls,
                totalVertices = totalVerts,
                totalTriangles = totalTris,
                memBeforeMiB = (float)Math.Round(memBefore, 1),
                memPeakMiB = (float)Math.Round(memPeak, 1),
                memAfterReleaseMiB = (float)Math.Round(memAfter, 1),
                memRetainedDeltaMiB = (float)Math.Round(memAfter - memBefore, 1),
                shotCam = shotCam,
                wideCam = wideCam
            };
        }

        private static CamMetrics MeasureCamera(Camera cam, AiBAPlanarFloorReflection refl, string id, Vector3 pos, Vector3 look, float fov)
        {
            cam.fieldOfView = fov;
            cam.transform.position = pos;
            cam.transform.LookAt(look, Vector3.up);

            for (int w = 0; w < WarmupFrames; w++)
            {
                if (refl != null) refl.RenderReflectionNow(cam, Width, Height);
                cam.Render();
            }

            var samples = new List<float>(MeasureFrames);
            var sw = new Stopwatch();
            double sum = 0.0;
            for (int f = 0; f < MeasureFrames; f++)
            {
                sw.Restart();
                if (refl != null) refl.RenderReflectionNow(cam, Width, Height);
                cam.Render();
                sw.Stop();
                float ms = (float)sw.Elapsed.TotalMilliseconds;
                samples.Add(ms);
                sum += ms;
            }
            samples.Sort();
            return new CamMetrics
            {
                cameraId = id,
                p50Ms = (float)Math.Round(Percentile(samples, 0.50f), 2),
                p95Ms = (float)Math.Round(Percentile(samples, 0.95f), 2),
                p99Ms = (float)Math.Round(Percentile(samples, 0.99f), 2),
                avgMs = (float)Math.Round(sum / MeasureFrames, 2)
            };
        }

        private static float Percentile(List<float> sorted, float p)
        {
            if (sorted.Count == 0) return 0f;
            int idx = Mathf.Clamp(Mathf.CeilToInt(p * sorted.Count) - 1, 0, sorted.Count - 1);
            return sorted[idx];
        }

        private static float ComputeDirSizeMiB(string dir)
        {
            if (!Directory.Exists(dir)) return 0f;
            long bytes = 0;
            foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
            {
                if (f.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                bytes += new FileInfo(f).Length;
            }
            return bytes / (1024f * 1024f);
        }

        private static string BuildMarkdownReport(BenchmarkReport r)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# AGY-S4 · 首发移动端画质预算与切场释放实测报告");
            sb.AppendLine();
            sb.AppendLine($"- **采集时间 (UTC)**：{r.capturedAtUtc}");
            sb.AppendLine($"- **实测环境**：{r.environment}");
            sb.AppendLine($"- **Unity 版本**：`{r.unityVersion}` / GPU：`{r.graphicsDevice}`");
            sb.AppendLine($"- **竖屏分辨率**：`{r.resolution}`（每机位预热 {WarmupFrames} 帧 + 实测 {MeasureFrames} 帧）");
            sb.AppendLine("- **真机待补项（设备当前离线）**：真机 iPhone 17 Pro Max 实测脚本已就绪，挂载 `UnityProject/Assets/AiBA/Presentation/VenueDeviceBudgetMonitor.cs` 后自动导出 `Application.persistentDataPath/agy_s4_device_budget.json`。");
            sb.AppendLine();
            sb.AppendLine("## 一、七场地竖屏两机位帧耗时、DrawCall、包体与切场内存实测");
            sb.AppendLine();
            sb.AppendLine("| 场地 | 磁盘体积 (MiB) | 渲染器 / 估测 DrawCall | 顶点 / 三角面 | 投篮机位 P50 / P95 / P99 (ms) | 全景机位 P50 / P95 / P99 (ms) | 峰值内存 (MiB) | 切场释放后残留 (MiB) |");
            sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
            foreach (var v in r.venues)
            {
                sb.AppendLine($"| `{v.venue}` | {v.diskMiB:F1} | {v.activeRenderers} / {v.estimatedDrawCalls} | {v.totalVertices:N0} / {v.totalTriangles:N0} | {v.shotCam.p50Ms:F2} / {v.shotCam.p95Ms:F2} / {v.shotCam.p99Ms:F2} | {v.wideCam.p50Ms:F2} / {v.wideCam.p95Ms:F2} / {v.wideCam.p99Ms:F2} | {v.memPeakMiB:F1} | {v.memRetainedDeltaMiB:+0.0;-0.0;0.0} |");
            }
            sb.AppendLine();
            sb.AppendLine("## 二、复跑命令");
            sb.AppendLine("```bash");
            sb.AppendLine("\"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity\" \\");
            sb.AppendLine("  -batchmode -quit -projectPath \"$(pwd)/UnityProject\" \\");
            sb.AppendLine("  -executeMethod AiBA.Content.Editor.VenueMobileBudgetBenchmark.RunBenchmark \\");
            sb.AppendLine("  -logFile artifacts/agy-s4/unity-bench.log");
            sb.AppendLine("```");
            return sb.ToString();
        }
    }
}
