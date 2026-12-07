using System;
using System.IO;
using System.Text;
using AiBA.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Content.Editor
{
    /// <summary>
    /// GRK-05 · Muted batchmode verifier for FlagshipLightingCalibrationProfile.
    /// Captures 720×1280 before/after shots for the 7 flagship venues into artifacts/grk-05/,
    /// copies frozen-Web stills from artifacts/web-vs-unity when present, and writes luminance stats.
    /// </summary>
    public static class Grk05FlagshipLightingVerify
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        private static readonly VenuePresetKind[] Flagships =
        {
            VenuePresetKind.Indoor,
            VenuePresetKind.Theater90s,
            VenuePresetKind.LunarCrater,
            VenuePresetKind.FlowerCourt,
            VenuePresetKind.WalkingCastle,
            VenuePresetKind.Rainforest,
            VenuePresetKind.ChristmasEve,
        };

        [MenuItem("AiBA/Venues/Run GRK-05 Flagship Lighting Verify")]
        public static void RunGrk05()
        {
            // PIT-09: mute only in batchmode
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-05");
            Directory.CreateDirectory(outDir);

            var log = new StringBuilder();
            log.AppendLine("# GRK-05 verify log");
            log.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            log.AppendLine($"webBaseline: {FlagshipLightingCalibrationProfile.WebBaseline}");
            log.AppendLine($"unity: {Application.unityVersion}");

            // Profile table smoke (no Unity scene required)
            int profileOk = 0;
            foreach (var kind in Flagships)
            {
                if (FlagshipLightingCalibrationProfile.TryGet(kind, out var e))
                {
                    profileOk++;
                    log.AppendLine($"PROFILE-OK {e.VenueId} exposure={e.Exposure:F3} bloomThr={e.BloomThreshold:F3} key={e.KeyIntensity:F3} fill={e.FillIntensity:F3} shadow={e.ShadowStrength:F3}");
                }
                else
                {
                    log.AppendLine($"PROFILE-FAIL missing {kind}");
                }
            }
            // Negative: beach must NOT be in the profile
            if (FlagshipLightingCalibrationProfile.TryGet(VenuePresetKind.BeachSunset, out _))
                log.AppendLine("PROFILE-FAIL BeachSunset must not be calibrated (rule 0.5)");
            else
                log.AppendLine("PROFILE-OK BeachSunset excluded (rule 0.5)");

            int shotOk = 0;
            foreach (var kind in Flagships)
            {
                try
                {
                    if (CaptureVenue(outDir, kind, log)) shotOk++;
                }
                catch (Exception ex)
                {
                    log.AppendLine($"FAIL {kind}: {ex}");
                    Debug.LogError($"[GRK-05] {kind}: {ex}");
                }
            }

            int webCopied = CopyWebStills(outDir, log);

            string status = (profileOk >= 7 && shotOk >= 7) ? "PASS" : $"PARTIAL (profile={profileOk}/7 shots={shotOk}/7 webCopied={webCopied})";
            WriteReport(outDir, status, log.ToString(), profileOk, shotOk, webCopied);
            Debug.Log($"[GRK-05] {status} → {outDir}");
            if (Application.isBatchMode)
                EditorApplication.Exit((profileOk >= 7 && shotOk >= 7) ? 0 : 2);
        }

        private static bool CaptureVenue(string outDir, VenuePresetKind kind, StringBuilder log)
        {
            if (!FlagshipLightingCalibrationProfile.TryGet(kind, out var entry))
            {
                log.AppendLine($"FAIL {kind}: no profile entry");
                return false;
            }

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ApplyVenueAmbientDefaults(kind);

            // Scene lights named like TrainingGym so the profile can find them
            var keyGo = new GameObject("OverheadKeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(50f, -28f, 0f);
            key.color = kind == VenuePresetKind.Theater90s
                ? new Color(1f, 0.94f, 0.84f)
                : new Color(1f, 0.96f, 0.90f);
            // AGY-S5-ish baseline intensities (before GRK-05 calibration)
            key.intensity = kind == VenuePresetKind.Theater90s ? 1.35f
                : kind == VenuePresetKind.Indoor ? 1.55f
                : kind == VenuePresetKind.LunarCrater ? 2.02f
                : kind == VenuePresetKind.Rainforest ? 1.62f
                : kind == VenuePresetKind.ChristmasEve ? 1.25f
                : kind == VenuePresetKind.FlowerCourt ? 1.42f
                : 1.27f;
            key.shadows = LightShadows.Soft;
            key.shadowStrength = 0.5f;

            var fillGo = new GameObject("ArenaCoolFillLight");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.transform.rotation = Quaternion.Euler(25f, 140f, 0f);
            fill.color = new Color(0.55f, 0.65f, 0.85f);
            fill.intensity = 0.18f;
            fill.shadows = LightShadows.None;

            var rimGo = new GameObject("TheaterWarmStageSpot");
            rimGo.transform.position = new Vector3(0f, 8.6f, -3.2f);
            rimGo.transform.rotation = Quaternion.Euler(80f, 0f, 0f);
            var rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Spot;
            rim.color = new Color(1f, 0.86f, 0.64f);
            rim.intensity = kind == VenuePresetKind.Theater90s ? 5.4f : 4.8f;
            rim.range = 24f;
            rim.spotAngle = 68f;
            rim.shadows = LightShadows.None;

            // Prefer direct A+ prefab (same path as AGY-S5) so indoor/theater actually render the bowl.
            string prefabRes = $"AiBA/Venues/{entry.VenueId}/{entry.VenueId}_APlus";
            var prefab = Resources.Load<GameObject>(prefabRes);
            GameObject root;
            string loadPath;
            if (prefab != null)
            {
                root = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
                root.name = entry.VenueId + "_APlus_GRK05";
                loadPath = "APlus:" + prefabRes;
            }
            else
            {
                // Fallback: VenuePresetManager builder (may early-return / hide shell)
                var host = new GameObject("VenuePresetManager_GRK05");
                var mgr = host.AddComponent<VenuePresetManager>();
                var autos = UnityEngine.Object.FindObjectsByType<FlagshipLightingCalibrationApplicator>(FindObjectsSortMode.None);
                foreach (var a in autos) a.enabled = false;
                mgr.ApplyVenue(kind);
                root = host;
                loadPath = "VenuePresetManager";
            }

            // Character proxy for fill/shadow readability (esp. rainforest)
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "PlayerProxy";
            body.transform.position = new Vector3(-0.6f, 0.95f, -1.2f);
            body.transform.localScale = new Vector3(0.55f, 0.95f, 0.55f);
            var bodyMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            bodyMat.color = new Color(0.82f, 0.62f, 0.48f);
            body.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 500f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = BackgroundFor(kind);
            cam.fieldOfView = 56f;
            cam.depthTextureMode |= DepthTextureMode.Depth;
            PlaceCamera(cam, kind);
            var grade = camGo.AddComponent<AiBAFilmicGrade>();
            grade.ApplyVenuePreset(entry.VenueId);

            var autos2 = UnityEngine.Object.FindObjectsByType<FlagshipLightingCalibrationApplicator>(FindObjectsSortMode.None);
            foreach (var a in autos2) a.enabled = false;

            string beforePath = Path.Combine(outDir, $"{entry.VenueId}-01-before.png");
            var beforeStats = RenderAnalyze(cam, 720, 1280, beforePath);

            FlagshipLightingCalibrationProfile.ApplyFull(grade, entry);
            var appGo = new GameObject("Grk05ApplicatorProbe");
            var applicator = appGo.AddComponent<FlagshipLightingCalibrationApplicator>();
            applicator.enabled = false;
            bool applied = applicator.ApplyNow(kind, quiet: true);

            string afterPath = Path.Combine(outDir, $"{entry.VenueId}-02-after.png");
            var afterStats = RenderAnalyze(cam, 720, 1280, afterPath);

            bool imgOk = File.Exists(beforePath) && new FileInfo(beforePath).Length > 1000
                         && File.Exists(afterPath) && new FileInfo(afterPath).Length > 1000
                         && applied;

            log.AppendLine(
                $"{(imgOk ? "OK" : "FAIL")} {entry.VenueId} load={loadPath} " +
                $"before(L={beforeStats.meanLum:F3} over={beforeStats.overexposedPct:F2}% crush={beforeStats.darkPct:F2}%) " +
                $"after(L={afterStats.meanLum:F3} over={afterStats.overexposedPct:F2}% crush={afterStats.darkPct:F2}%) " +
                $"grade(exp={grade.exposure:F3} bloomThr={grade.bloomThreshold:F3} lift={grade.lift:F3}) " +
                $"key={key.intensity:F3} fill={fill.intensity:F3} shadow={key.shadowStrength:F3}");

            return imgOk;
        }

        private static void ApplyVenueAmbientDefaults(VenuePresetKind kind)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            switch (kind)
            {
                case VenuePresetKind.Indoor:
                    RenderSettings.fogColor = new Color(0.11f, 0.14f, 0.20f);
                    RenderSettings.fogStartDistance = 5.5f;
                    RenderSettings.fogEndDistance = 48f;
                    RenderSettings.ambientSkyColor = new Color(0.32f, 0.35f, 0.42f);
                    RenderSettings.ambientEquatorColor = new Color(0.28f, 0.30f, 0.36f);
                    RenderSettings.ambientGroundColor = new Color(0.18f, 0.16f, 0.14f);
                    break;
                case VenuePresetKind.Theater90s:
                    RenderSettings.fogColor = new Color(0.08f, 0.11f, 0.16f);
                    RenderSettings.fogStartDistance = 4.2f;
                    RenderSettings.fogEndDistance = 32f;
                    RenderSettings.ambientSkyColor = new Color(0.20f, 0.22f, 0.28f);
                    RenderSettings.ambientEquatorColor = new Color(0.16f, 0.17f, 0.22f);
                    RenderSettings.ambientGroundColor = new Color(0.10f, 0.09f, 0.08f);
                    break;
                case VenuePresetKind.Rainforest:
                    RenderSettings.fogColor = new Color(0.60f, 0.55f, 0.39f);
                    RenderSettings.fogStartDistance = 4f;
                    RenderSettings.fogEndDistance = 128f;
                    RenderSettings.ambientSkyColor = new Color(0.77f, 0.80f, 0.62f) * 0.28f;
                    RenderSettings.ambientEquatorColor = new Color(0.55f, 0.60f, 0.40f) * 0.35f;
                    RenderSettings.ambientGroundColor = new Color(0.16f, 0.20f, 0.09f);
                    break;
                case VenuePresetKind.ChristmasEve:
                    RenderSettings.fogColor = new Color(0.53f, 0.59f, 0.70f);
                    RenderSettings.fogStartDistance = 9.5f;
                    RenderSettings.fogEndDistance = 118f;
                    RenderSettings.ambientSkyColor = new Color(0.69f, 0.74f, 0.85f) * 0.55f;
                    RenderSettings.ambientEquatorColor = new Color(0.69f, 0.74f, 0.85f) * 0.45f;
                    RenderSettings.ambientGroundColor = new Color(0.39f, 0.45f, 0.55f) * 0.5f;
                    break;
                case VenuePresetKind.LunarCrater:
                    RenderSettings.fog = false;
                    RenderSettings.ambientSkyColor = new Color(0.42f, 0.49f, 0.61f) * 0.12f;
                    RenderSettings.ambientEquatorColor = new Color(0.30f, 0.34f, 0.40f) * 0.10f;
                    RenderSettings.ambientGroundColor = new Color(0.12f, 0.13f, 0.16f) * 0.2f;
                    break;
                case VenuePresetKind.FlowerCourt:
                    RenderSettings.fogColor = new Color(0.66f, 0.77f, 0.82f);
                    RenderSettings.fogStartDistance = 10f;
                    RenderSettings.fogEndDistance = 280f;
                    RenderSettings.ambientSkyColor = new Color(0.86f, 0.90f, 0.92f) * 0.35f;
                    RenderSettings.ambientEquatorColor = new Color(0.72f, 0.87f, 0.96f) * 0.30f;
                    RenderSettings.ambientGroundColor = new Color(0.36f, 0.47f, 0.22f) * 0.40f;
                    break;
                case VenuePresetKind.WalkingCastle:
                    RenderSettings.fogColor = new Color(0.66f, 0.71f, 0.71f);
                    RenderSettings.fogStartDistance = 13f;
                    RenderSettings.fogEndDistance = 320f;
                    RenderSettings.ambientSkyColor = new Color(0.76f, 0.83f, 0.92f) * 0.20f;
                    RenderSettings.ambientEquatorColor = new Color(0.64f, 0.74f, 0.89f) * 0.18f;
                    RenderSettings.ambientGroundColor = new Color(0.41f, 0.44f, 0.33f) * 0.30f;
                    break;
                default:
                    RenderSettings.fog = false;
                    break;
            }
        }

        private static Color BackgroundFor(VenuePresetKind kind)
        {
            return kind switch
            {
                VenuePresetKind.Indoor => new Color(0.05f, 0.06f, 0.09f),
                VenuePresetKind.Theater90s => new Color(0.08f, 0.105f, 0.153f),
                VenuePresetKind.Rainforest => new Color(0.45f, 0.45f, 0.33f),
                VenuePresetKind.ChristmasEve => new Color(0.21f, 0.29f, 0.38f),
                VenuePresetKind.LunarCrater => new Color(0.004f, 0.004f, 0.012f),
                VenuePresetKind.FlowerCourt => new Color(0.55f, 0.73f, 0.80f),
                VenuePresetKind.WalkingCastle => new Color(0.56f, 0.75f, 0.82f),
                _ => new Color(0.12f, 0.14f, 0.18f),
            };
        }

        private static void PlaceCamera(Camera cam, VenuePresetKind kind)
        {
            switch (kind)
            {
                case VenuePresetKind.Indoor:
                case VenuePresetKind.Theater90s:
                    cam.transform.position = new Vector3(0f, 2.35f, 4.6f);
                    cam.transform.LookAt(new Vector3(0f, 2.65f, -8.0f), Vector3.up);
                    cam.fieldOfView = 56f;
                    break;
                case VenuePresetKind.Rainforest:
                    cam.transform.position = new Vector3(0.6f, 2.4f, 7.2f);
                    cam.transform.LookAt(new Vector3(0f, 2.8f, -8f), Vector3.up);
                    cam.fieldOfView = 52f;
                    break;
                case VenuePresetKind.ChristmasEve:
                    cam.transform.position = new Vector3(1.2f, 2.6f, 8.0f);
                    cam.transform.LookAt(new Vector3(0f, 3.2f, -6f), Vector3.up);
                    cam.fieldOfView = 52f;
                    break;
                case VenuePresetKind.LunarCrater:
                    cam.transform.position = new Vector3(1.5f, 2.6f, 7.5f);
                    cam.transform.LookAt(new Vector3(0f, 3.0f, -8f), Vector3.up);
                    cam.fieldOfView = 54f;
                    break;
                case VenuePresetKind.FlowerCourt:
                    cam.transform.position = new Vector3(0.8f, 2.5f, 7.0f);
                    cam.transform.LookAt(new Vector3(0f, 3.0f, -8f), Vector3.up);
                    cam.fieldOfView = 54f;
                    break;
                case VenuePresetKind.WalkingCastle:
                    cam.transform.position = new Vector3(1.0f, 2.8f, 8.5f);
                    cam.transform.LookAt(new Vector3(0f, 3.5f, -10f), Vector3.up);
                    cam.fieldOfView = 50f;
                    break;
                default:
                    cam.transform.position = new Vector3(0.5f, 2.5f, 6.5f);
                    cam.transform.LookAt(new Vector3(0f, 2.8f, -8f), Vector3.up);
                    break;
            }
        }

        private struct ImageStats
        {
            public float meanLum;
            public float overexposedPct;
            public float darkPct;
        }

        private static ImageStats RenderAnalyze(Camera cam, int w, int h, string path)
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

            var pixels = tex.GetPixels32();
            double sum = 0;
            int over = 0, dark = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                // PIT-01: Color32 bytes — luminance in 0..1
                float r = pixels[i].r / 255f;
                float g = pixels[i].g / 255f;
                float b = pixels[i].b / 255f;
                float lum = 0.2126f * r + 0.7152f * g + 0.0722f * b;
                sum += lum;
                if (lum >= 0.96f) over++;
                if (lum <= 0.04f) dark++;
            }
            var stats = new ImageStats
            {
                meanLum = (float)(sum / Math.Max(1, pixels.Length)),
                overexposedPct = 100f * over / Math.Max(1, pixels.Length),
                darkPct = 100f * dark / Math.Max(1, pixels.Length),
            };

            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            return stats;
        }

        private static int CopyWebStills(string outDir, StringBuilder log)
        {
            string webDir = Path.Combine(RepoRoot, "artifacts/web-vs-unity");
            var map = new (string slug, string webFile)[]
            {
                ("indoor", "web_indoor.png"),
                ("theater90s", "web_theater90s.png"),
                ("lunarCrater", "web_lunarcrater.png"),
                ("flowerCourt", "web_flowercourt.png"),
                ("walkingCastle", "web_walkingcastle.png"),
                ("rainforest", "web_rainforest.png"),
                ("christmasEve", "web_christmaseve.png"),
            };
            int n = 0;
            foreach (var (slug, webFile) in map)
            {
                string src = Path.Combine(webDir, webFile);
                string dst = Path.Combine(outDir, $"{slug}-00-web.png");
                if (File.Exists(src))
                {
                    File.Copy(src, dst, overwrite: true);
                    n++;
                    log.AppendLine($"WEB-OK {slug} ← {webFile}");
                }
                else
                {
                    log.AppendLine($"WEB-MISS {slug} (no {webFile} under artifacts/web-vs-unity)");
                }
            }
            return n;
        }

        private static void WriteReport(string outDir, string status, string logBody, int profileOk, int shotOk, int webCopied)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# GRK-05 · 7 大主打球馆曝光/高光/阴影校准 验证报告");
            sb.AppendLine();
            sb.AppendLine($"- **时间 (Asia/Shanghai)**：{DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            sb.AppendLine($"- **状态**：{status}");
            sb.AppendLine($"- **Web 基准**：`{FlagshipLightingCalibrationProfile.WebBaseline}`");
            sb.AppendLine($"- **Profile**：{profileOk}/7 · **截图对**：{shotOk}/7 · **Web 静帧复制**：{webCopied}/7");
            sb.AppendLine("- **独占组件**：`FlagshipLightingCalibrationProfile.cs` + `FlagshipLightingCalibrationApplicator.cs`");
            sb.AppendLine("- **不改**：`AiBAFilmicGrade.cs` 核心、`VenuePresetManager.cs`、脏共享 HUD/材质文件");
            sb.AppendLine();
            sb.AppendLine("## 截图命名");
            sb.AppendLine();
            sb.AppendLine("- `{venue}-00-web.png` — 冻结 Web 静帧（能复制才有）");
            sb.AppendLine("- `{venue}-01-before.png` — AGY `ApplyVenuePreset` 基线");
            sb.AppendLine("- `{venue}-02-after.png` — GRK-05 校准后");
            sb.AppendLine();
            sb.AppendLine("## 日志");
            sb.AppendLine();
            sb.AppendLine("```");
            sb.AppendLine(logBody.TrimEnd());
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("## 复跑");
            sb.AppendLine();
            sb.AppendLine("```bash");
            sb.AppendLine("\"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity\" \\");
            sb.AppendLine("  -batchmode -quit -projectPath \"$(pwd)/UnityProject\" \\");
            sb.AppendLine("  -executeMethod AiBA.Content.Editor.Grk05FlagshipLightingVerify.RunGrk05 \\");
            sb.AppendLine("  -logFile artifacts/grk-05/unity-grk05.log");
            sb.AppendLine("```");

            File.WriteAllText(Path.Combine(outDir, "grk-05-verify.md"), sb.ToString(), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(outDir, "verify-log.txt"), logBody, new UTF8Encoding(false));
        }
    }
}
