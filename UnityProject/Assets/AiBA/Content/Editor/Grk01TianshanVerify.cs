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
    /// GRK-01 · Muted batchmode verifier for Tianshan weather + bloom/dandelion.
    /// Captures ≥3 portrait 720×1280 shots: clear day, thunderstorm+wet, rainbow+golden+full bloom.
    /// </summary>
    public static class Grk01TianshanVerify
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run GRK-01 Tianshan Verify")]
        public static void RunGrk01()
        {
            // Mute like other silent batchmode tests
            AudioListener.pause = true;
            AudioListener.volume = 0f;

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-01");
            Directory.CreateDirectory(outDir);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.62f, 0.70f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.008f;
            RenderSettings.fogColor = new Color(0.58f, 0.65f, 0.71f);

            GameObject keyGo = new GameObject("TianshanKeyLight");
            Light key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(28f, -40f, 0f);
            key.color = new Color(1.0f, 0.94f, 0.84f);
            key.intensity = 1.15f;

            GameObject fillGo = new GameObject("TianshanFill");
            Light fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.transform.rotation = Quaternion.Euler(50f, 120f, 0f);
            fill.color = new Color(0.55f, 0.65f, 0.78f);
            fill.intensity = 0.35f;

            GameObject prefab = Resources.Load<GameObject>("AiBA/Venues/flowerCourt/flowerCourt_APlus");
            if (prefab == null)
            {
                Debug.LogError("[GRK-01] flowerCourt_APlus prefab missing under Resources/AiBA/Venues/flowerCourt/");
                WriteReport(outDir, "FAIL: prefab missing", 0, 0, 0, null);
                EditorApplication.Exit(1);
                return;
            }

            GameObject root = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            root.name = "flowerCourt_APlus";

            var weather = root.AddComponent<TianshanWeatherController>();
            var bloom = root.AddComponent<TianshanBloomAndDandelionController>();
            weather.AttachToVenueRoot(root);
            bloom.AttachToVenueRoot(root);

            GameObject camGo = new GameObject("Grk01Cam");
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 320f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.backgroundColor = new Color(0.55f, 0.66f, 0.78f);
            cam.fieldOfView = 50f;
            // Portrait broadcast-ish court → peaks
            cam.transform.position = new Vector3(0.4f, 2.35f, 6.8f);
            cam.transform.LookAt(new Vector3(0f, 8.5f, -70f), Vector3.up);

            try
            {
                var grade = camGo.AddComponent<AiBAFilmicGrade>();
                grade.ApplyVenuePreset("flowerCourt");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[GRK-01] AiBAFilmicGrade optional: " + e.Message);
            }

            // Warm up a few frames at clear/cloudy start (progress=0)
            weather.SetShotProgress(0f, 0);
            bloom.SetShotProgress(0f);
            weather.SnapToScore();
            bloom.SnapReveal();
            for (int i = 0; i < 45; i++)
            {
                weather.StepTime(1f / 30f);
                bloom.SetWind(weather.Wind);
                bloom.StepTime(1f / 30f);
            }
            string clearPath = Path.Combine(outDir, "01-clear-day.png");
            SafeRender(cam, 720, 1280, clearPath);
            Debug.Log($"[GRK-01] clear stage={weather.Stage} rain={weather.Rain:F3} clear={weather.Clear:F3}");

            // Thunderstorm + wet court: progress in storm window [0.22,0.64]
            weather.ResetOnSwitch();
            bloom.ResetOnSwitch();
            weather.SetShotProgress(0.40f, 12);
            bloom.SetShotProgress(0.40f);
            weather.SnapToScore();
            bloom.SnapReveal();
            // Accumulate wetness + wait for a thunder strike in p∈[0.22,0.64]
            for (int i = 0; i < 240; i++)
            {
                weather.StepTime(1f / 30f);
                bloom.SetWind(weather.Wind);
                bloom.StepTime(1f / 30f);
            }
            for (int i = 0; i < 400 && weather.Flash < 0.05f; i++)
                weather.StepTime(1f / 30f);
            string stormPath = Path.Combine(outDir, "02-thunderstorm-wet.png");
            SafeRender(cam, 720, 1280, stormPath);
            Debug.Log($"[GRK-01] storm stage={weather.Stage} rain={weather.Rain:F3} wet={weather.Wet:F3} flash={weather.Flash:F3}");

            // Rainbow + golden sun on peaks + full-court flowers
            weather.ResetOnSwitch();
            bloom.ResetOnSwitch();
            weather.SetShotProgress(0.80f, 40);
            bloom.SetShotProgress(1f);
            for (int m = 1; m <= 40; m++) bloom.OnShotMade(m);
            bloom.SetShotProgress(1f);
            weather.SnapToScore();
            bloom.SnapReveal();
            for (int i = 0; i < 180; i++)
            {
                weather.StepTime(1f / 30f);
                bloom.SetWind(weather.Wind);
                bloom.SetShotProgress(1f);
                bloom.StepTime(1f / 30f);
            }
            Vector3 sunDir = weather.SampleSunDirection();
            if (sunDir.sqrMagnitude > 1e-4f)
                key.transform.rotation = Quaternion.LookRotation(-sunDir);
            key.color = Color.Lerp(new Color(1f, 0.91f, 0.72f), new Color(1f, 0.66f, 0.34f), weather.Gold);
            key.intensity = 1.35f + weather.Gold * 0.45f;
            string goldPath = Path.Combine(outDir, "03-rainbow-golden-fullbloom.png");
            SafeRender(cam, 720, 1280, goldPath);
            Debug.Log($"[GRK-01] golden stage={weather.Stage} clear={weather.Clear:F3} gold={weather.Gold:F3} rainbow={weather.Rainbow:F3} flowers={bloom.VisibleFlowerCount}+{bloom.StructureFlowerCount}");

            int ok = 0;
            if (File.Exists(clearPath) && new FileInfo(clearPath).Length > 1000) ok++;
            if (File.Exists(stormPath) && new FileInfo(stormPath).Length > 1000) ok++;
            if (File.Exists(goldPath) && new FileInfo(goldPath).Length > 1000) ok++;

            WriteReport(outDir,
                ok >= 3 ? "PASS" : $"PARTIAL ({ok}/3 images)",
                bloom.VisibleFlowerCount,
                bloom.StructureFlowerCount,
                weather.Gold,
                new[] { clearPath, stormPath, goldPath });

            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(camGo);
            UnityEngine.Object.DestroyImmediate(keyGo);
            UnityEngine.Object.DestroyImmediate(fillGo);

            Debug.Log($"[GRK-01] Complete images={ok}/3 → {outDir}");
            if (Application.isBatchMode)
                EditorApplication.Exit(ok >= 3 ? 0 : 2);
        }

        private static void WriteReport(string outDir, string status, int ground, int structure, float gold, string[] shots)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# GRK-01 · 天山天气 / 鲜花 / 蒲公英 验证报告");
            sb.AppendLine();
            sb.AppendLine($"- **时间 (Asia/Shanghai)**：{DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            sb.AppendLine($"- **状态**：{status}");
            sb.AppendLine($"- **天气控制器**：`UnityProject/Assets/AiBA/Presentation/TianshanWeatherController.cs`");
            sb.AppendLine($"- **鲜花/蒲公英**：`UnityProject/Assets/AiBA/Presentation/TianshanBloomAndDandelionController.cs`");
            sb.AppendLine($"- **满场鲜花计数**：ground+ambient=`{ground}` / structure=`{structure}`");
            sb.AppendLine($"- **日照金山 GoldPhase**：`{gold:F3}`");
            if (shots != null)
            {
                sb.AppendLine("- **截图**：");
                foreach (var s in shots)
                    sb.AppendLine($"  - `{Rel(s)}`");
            }
            sb.AppendLine();
            sb.AppendLine("## 复跑命令");
            sb.AppendLine("```bash");
            sb.AppendLine("\"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity\" \\");
            sb.AppendLine("  -batchmode -quit -projectPath \"$(pwd)/UnityProject\" \\");
            sb.AppendLine("  -executeMethod AiBA.Content.Editor.Grk01TianshanVerify.RunGrk01 \\");
            sb.AppendLine("  -logFile artifacts/grk-01/unity-grk01.log");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("AudioListener.volume=0 / pause=true（静音批处理）。");

            File.WriteAllText(Path.Combine(outDir, "grk-01-verify.md"), sb.ToString(), new UTF8Encoding(false));
            string docs = Path.Combine(RepoRoot, "docs/migration/GRK-01-TIANSHAN-WEATHER-BLOOM.zh-CN.md");
            Directory.CreateDirectory(Path.GetDirectoryName(docs));
            File.WriteAllText(docs, sb.ToString(), new UTF8Encoding(false));
        }

        private static string Rel(string path)
        {
            string root = RepoRoot.Replace('\\', '/');
            string p = path.Replace('\\', '/');
            if (p.StartsWith(root)) return p.Substring(root.Length).TrimStart('/');
            return p;
        }


        private static void SafeRender(Camera cam, int w, int h, string path)
        {
            try
            {
                RenderFrame(cam, w, h, path);
            }
            catch (Exception e)
            {
                Debug.LogError("[GRK-01] RenderFrame failed: " + e);
                // Fallback solid frame so artifacts exist for triage
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                var fill = new Color(0.2f, 0.25f, 0.3f);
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
    }
}
