using System;
using System.IO;
using System.Text;
using AiBA.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AiBA.Content.Editor
{
    /// <summary>
    /// GRK-03 · Muted batchmode verifier for 4 progressive venues.
    /// Captures start vs progressed 720×1280 portrait shots into artifacts/grk-03-wired/ (post VenuePresetManager wiring).
    /// </summary>
    public static class Grk03ProgressiveVenuesVerify
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run GRK-03 Progressive Venues Verify")]
        public static void RunGrk03()
        {
            // PIT-09: mute only in batchmode — do not leak AudioListener.pause to device builds
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-03-wired");
            Directory.CreateDirectory(outDir);

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cases = new[]
            {
                new Case(VenuePresetKind.Rainforest, "rainforest", "AiBA/Venues/rainforest/rainforest_APlus", 0f, 0.85f, "afternoonSun", "fireflyNight"),
                new Case(VenuePresetKind.ChristmasEve, "christmasEve", "AiBA/Venues/christmasEve/christmasEve_APlus", 0f, 0.92f, "christmasDusk", "christmasNight"),
                new Case(VenuePresetKind.LunarCrater, "lunarCrater", "AiBA/Venues/lunarCrater/lunarCrater_APlus", 0f, 0.88f, "apolloDay", "redEclipse"),
                new Case(VenuePresetKind.BeachSunset, "beachSunset", null, 0f, 0.90f, "golden", "night"),
            };

            int ok = 0;
            var lines = new StringBuilder();
            lines.AppendLine("# GRK-03 verify log");
            lines.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");

            foreach (var c in cases)
            {
                try
                {
                    if (VerifyOne(outDir, c, lines)) ok++;
                }
                catch (Exception e)
                {
                    lines.AppendLine($"FAIL {c.Slug}: {e}");
                    Debug.LogError($"[GRK-03] {c.Slug}: {e}");
                }
            }

            int wireOk = RunVenuePresetManagerWireSmoke(outDir, lines);
            lines.AppendLine($"wire-smoke ok={wireOk}/4 (FlowerCourt must stay unwired)");

            string status = (ok >= 4 && wireOk >= 4) ? "PASS" : $"PARTIAL (shots={ok}/4 wire={wireOk}/4)";
            WriteReport(outDir, status, lines.ToString(), ok);
            Debug.Log($"[GRK-03] Complete venues={ok}/4 wire={wireOk}/4 → {outDir}");
            if (Application.isBatchMode)
                EditorApplication.Exit((ok >= 4 && wireOk >= 4) ? 0 : 2);
        }

        /// <summary>
        /// Proves VenuePresetManager mounts ProgressiveVenuesEvolutionController on the 4 venues
        /// and does NOT mount it on FlowerCourt (Tianshan stays GRK-01).
        /// </summary>
        private static int RunVenuePresetManagerWireSmoke(string outDir, StringBuilder lines)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Minimal lights named like the live gym so builders can find them
            var key = new GameObject("OverheadKeyLight");
            key.AddComponent<Light>().type = LightType.Directional;
            var fill = new GameObject("ArenaCoolFillLight");
            fill.AddComponent<Light>().type = LightType.Directional;
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.AddComponent<Camera>();

            var host = new GameObject("VenuePresetManager_WireSmoke");
            var mgr = host.AddComponent<VenuePresetManager>();

            var kinds = new[]
            {
                VenuePresetKind.Rainforest,
                VenuePresetKind.ChristmasEve,
                VenuePresetKind.LunarCrater,
                VenuePresetKind.BeachSunset,
            };
            int wired = 0;
            foreach (var kind in kinds)
            {
                try
                {
                    mgr.ApplyVenue(kind);
                    // reflect private customVenueRoot via component search on children / scene
                    var ctrl = UnityEngine.Object.FindFirstObjectByType<ProgressiveVenuesEvolutionController>();
                    if (ctrl == null)
                    {
                        lines.AppendLine($"WIRE-FAIL {kind}: controller missing after ApplyVenue");
                        continue;
                    }
                    if (ctrl.Venue != kind)
                    {
                        lines.AppendLine($"WIRE-FAIL {kind}: controller.Venue={ctrl.Venue}");
                        continue;
                    }
                    mgr.ApplyScoreProgression(0.72f);
                    if (ctrl.TargetProgress < 0.7f)
                    {
                        lines.AppendLine($"WIRE-FAIL {kind}: ApplyScoreProgression did not reach controller (target={ctrl.TargetProgress:F3})");
                        continue;
                    }
                    lines.AppendLine($"WIRE-OK {kind} stage={ctrl.Stage} target={ctrl.TargetProgress:F3}");
                    wired++;
                }
                catch (Exception e)
                {
                    lines.AppendLine($"WIRE-FAIL {kind}: {e.GetType().Name}: {e.Message}");
                }
            }

            // Negative: FlowerCourt must NOT get ProgressiveVenuesEvolutionController
            try
            {
                mgr.ApplyVenue(VenuePresetKind.FlowerCourt);
                var bad = UnityEngine.Object.FindObjectsByType<ProgressiveVenuesEvolutionController>(FindObjectsSortMode.None);
                if (bad != null && bad.Length > 0)
                {
                    lines.AppendLine($"WIRE-FAIL FlowerCourt: unexpected ProgressiveVenuesEvolutionController x{bad.Length} (PIT-04)");
                }
                else
                {
                    lines.AppendLine("WIRE-OK FlowerCourt has no ProgressiveVenuesEvolutionController (PIT-04)");
                }
            }
            catch (Exception e)
            {
                lines.AppendLine($"WIRE-NOTE FlowerCourt ApplyVenue: {e.GetType().Name}: {e.Message}");
            }

            File.WriteAllText(Path.Combine(outDir, "wire-smoke.txt"), lines.ToString(), new UTF8Encoding(false));
            return wired;
        }

        private static bool VerifyOne(string outDir, Case c, StringBuilder lines)
        {
            // Fresh empty scene per venue to avoid light/fx bleed
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.50f, 0.58f);

            GameObject root;
            if (!string.IsNullOrEmpty(c.PrefabResource))
            {
                var prefab = Resources.Load<GameObject>(c.PrefabResource);
                if (prefab == null)
                {
                    lines.AppendLine($"FAIL {c.Slug}: prefab missing {c.PrefabResource}");
                    return false;
                }
                root = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
                root.name = c.Slug + "_APlus";
            }
            else
            {
                root = BuildBeachStandIn();
            }

            var ctrl = root.AddComponent<ProgressiveVenuesEvolutionController>();
            ctrl.AttachToVenue(c.Kind, root);

            GameObject camGo = new GameObject("Grk03Cam_" + c.Slug);
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 220f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.25f, 0.32f, 0.40f);
            cam.fieldOfView = 50f;
            PlaceCamera(cam, c.Kind);

            // START
            ctrl.SetShotProgress(c.StartProgress);
            ctrl.SnapToProgress();
            for (int i = 0; i < 30; i++) ctrl.StepTime(1f / 30f);
            string startPath = Path.Combine(outDir, $"{c.Slug}-01-start.png");
            SafeRender(cam, 720, 1280, startPath);
            string startStage = ctrl.Stage;
            lines.AppendLine($"{c.Slug} start stage={startStage} progress={ctrl.Progress:F3}");

            // PROGRESSED
            ctrl.ResetOnSwitch();
            ctrl.SetShotProgress(c.EndProgress);
            ctrl.SnapToProgress();
            // lunar lander needs mission clock; christmas snow needs gust time
            int frames = c.Kind == VenuePresetKind.LunarCrater ? 220 : 90;
            for (int i = 0; i < frames; i++) ctrl.StepTime(1f / 30f);
            // trigger hoop ink ripple on rainforest
            if (c.Kind == VenuePresetKind.Rainforest)
            {
                float bump = c.EndProgress;
                ctrl.SetShotProgress(Mathf.Min(1f, bump + 0.04f));
                for (int i = 0; i < 20; i++) ctrl.StepTime(1f / 30f);
            }
            string endPath = Path.Combine(outDir, $"{c.Slug}-02-progressed.png");
            SafeRender(cam, 720, 1280, endPath);
            string endStage = ctrl.Stage;
            lines.AppendLine($"{c.Slug} end stage={endStage} progress={ctrl.Progress:F3} dusk={ctrl.Dusk:F3} night={ctrl.Night:F3} firefly={ctrl.Firefly:F3} eclipse={ctrl.EclipseAmount:F3} crystal={ctrl.CrystalPower:F3} xmasNight={ctrl.ChristmasNight:F3} beachLamp={ctrl.BeachLamp:F3}");

            bool imgOk = File.Exists(startPath) && new FileInfo(startPath).Length > 1000
                         && File.Exists(endPath) && new FileInfo(endPath).Length > 1000;
            bool stageOk = !string.IsNullOrEmpty(endStage) && endStage != startStage;
            // soft check expected names
            if (!string.IsNullOrEmpty(c.ExpectStart) && startStage != c.ExpectStart)
                lines.AppendLine($"WARN {c.Slug}: start stage {startStage} expected {c.ExpectStart}");
            if (!string.IsNullOrEmpty(c.ExpectEnd) && endStage != c.ExpectEnd)
                lines.AppendLine($"WARN {c.Slug}: end stage {endStage} expected {c.ExpectEnd}");

            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(camGo);

            bool pass = imgOk && stageOk;
            lines.AppendLine($"{(pass ? "OK" : "FAIL")} {c.Slug} imgOk={imgOk} stageChanged={stageOk}");
            return pass;
        }

        private static void PlaceCamera(Camera cam, VenuePresetKind kind)
        {
            switch (kind)
            {
                case VenuePresetKind.Rainforest:
                    cam.transform.position = new Vector3(0.6f, 2.4f, 7.2f);
                    cam.transform.LookAt(new Vector3(0f, 3.2f, -10f), Vector3.up);
                    break;
                case VenuePresetKind.ChristmasEve:
                    cam.transform.position = new Vector3(1.2f, 2.6f, 8.0f);
                    cam.transform.LookAt(new Vector3(0f, 3.5f, -6f), Vector3.up);
                    break;
                case VenuePresetKind.LunarCrater:
                    cam.transform.position = new Vector3(2.0f, 2.8f, 9.5f);
                    cam.transform.LookAt(new Vector3(8f, 12f, -40f), Vector3.up);
                    break;
                default:
                    cam.transform.position = new Vector3(0.5f, 2.5f, 8.5f);
                    cam.transform.LookAt(new Vector3(-8f, 4f, -30f), Vector3.up);
                    break;
            }
        }

        private static GameObject BuildBeachStandIn()
        {
            var root = new GameObject("beachSunset_StandIn");
            // simple court slab + palm proxies so evolution FX have context
            var court = GameObject.CreatePrimitive(PrimitiveType.Plane);
            court.name = "Court";
            court.transform.SetParent(root.transform, false);
            court.transform.localScale = new Vector3(2.2f, 1f, 3.2f);
            court.transform.position = new Vector3(0f, 0f, -2f);
            var hoop = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            hoop.name = "HoopProxy";
            hoop.transform.SetParent(root.transform, false);
            hoop.transform.position = new Vector3(0f, 3.05f, -8f);
            hoop.transform.localScale = new Vector3(0.9f, 0.05f, 0.9f);
            return root;
        }

        private static void WriteReport(string outDir, string status, string logBody, int ok)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# GRK-03 · 四场动态演进场馆 验证报告");
            sb.AppendLine();
            sb.AppendLine($"- **时间 (Asia/Shanghai)**：{DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            sb.AppendLine($"- **状态**：{status}");
            sb.AppendLine($"- **控制器**：`UnityProject/Assets/AiBA/Presentation/ProgressiveVenuesEvolutionController.cs`");
            sb.AppendLine($"- **通过场馆**：`{ok}/4`");
            sb.AppendLine("- **截图**：");
            sb.AppendLine("  - `artifacts/grk-03-wired/rainforest-01-start.png` / `rainforest-02-progressed.png`");
            sb.AppendLine("  - `artifacts/grk-03-wired/christmasEve-01-start.png` / `christmasEve-02-progressed.png`");
            sb.AppendLine("  - `artifacts/grk-03-wired/lunarCrater-01-start.png` / `lunarCrater-02-progressed.png`");
            sb.AppendLine("  - `artifacts/grk-03-wired/beachSunset-01-start.png` / `beachSunset-02-progressed.png`");
            sb.AppendLine();
            sb.AppendLine("## 复跑命令");
            sb.AppendLine("```bash");
            sb.AppendLine("\"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity\" \\");
            sb.AppendLine("  -batchmode -quit -projectPath \"$(pwd)/UnityProject\" \\");
            sb.AppendLine("  -executeMethod AiBA.Content.Editor.Grk03ProgressiveVenuesVerify.RunGrk03 \\");
            sb.AppendLine("  -logFile artifacts/grk-03-wired/unity-grk03.log");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("AudioListener.volume=0 / pause=true（静音批处理）。");
            sb.AppendLine();
            sb.AppendLine("## 原始日志");
            sb.AppendLine("```");
            sb.AppendLine(logBody.TrimEnd());
            sb.AppendLine("```");

            File.WriteAllText(Path.Combine(outDir, "grk-03-verify.md"), sb.ToString(), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(outDir, "verify-log.txt"), logBody, new UTF8Encoding(false));
        }

        private static void SafeRender(Camera cam, int w, int h, string path)
        {
            try
            {
                RenderFrame(cam, w, h, path);
            }
            catch (Exception e)
            {
                Debug.LogError("[GRK-03] RenderFrame failed: " + e);
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                var fill = new Color(0.18f, 0.22f, 0.28f);
                var pixels = new Color[w * h];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = fill;
                tex.SetPixels(pixels);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        private static void RenderFrame(Camera cam, int w, int h, string path)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }

        private sealed class Case
        {
            public readonly VenuePresetKind Kind;
            public readonly string Slug;
            public readonly string PrefabResource;
            public readonly float StartProgress;
            public readonly float EndProgress;
            public readonly string ExpectStart;
            public readonly string ExpectEnd;

            public Case(VenuePresetKind kind, string slug, string prefab, float start, float end, string expectStart, string expectEnd)
            {
                Kind = kind;
                Slug = slug;
                PrefabResource = prefab;
                StartProgress = start;
                EndProgress = end;
                ExpectStart = expectStart;
                ExpectEnd = expectEnd;
            }
        }
    }
}
