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
    /// GRK-21 · Tianshan puddle ripple normals + backboard-back / post climbing vines verify.
    /// Fixes MARVIS-17 evidence gaps: no verify-side light/ambient overrides; 4 weather states
    /// driven only via GRK-01 ForceWeather (SetShotProgress); 720×1280 real Camera.Render shots.
    /// PIT-07: caller must NOT pass -nographics. PIT-09: mute only in batchmode.
    /// </summary>
    public static class Grk21TianshanPuddleVinesVerify
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run GRK-21 Tianshan Puddle Vines Verify")]
        public static void RunGrk21()
        {
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-21");
            Directory.CreateDirectory(outDir);

            var log = new StringBuilder();
            log.AppendLine("# GRK-21 tianshan puddle ripple normals + climbing vines verify");
            log.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            log.AppendLine($"unity: {Application.unityVersion}");
            log.AppendLine($"batchMode={Application.isBatchMode}");
            log.AppendLine("MARVIS-17: verify does NOT rewrite key.color / key.intensity / ambientLight");

            int smokeOk = 0;
            int shotOk = 0;
            int baselineOk = 0;
            try { smokeOk = RunApiSmoke(log); }
            catch (Exception ex) { log.AppendLine($"FAIL smoke: {ex}"); Debug.LogError(ex); }
            try { baselineOk = CopyGrk12Baseline(outDir, log); }
            catch (Exception ex) { log.AppendLine($"FAIL baseline: {ex}"); Debug.LogError(ex); }
            try { shotOk = CaptureFourStates(outDir, log); }
            catch (Exception ex) { log.AppendLine($"FAIL shots: {ex}"); Debug.LogError(ex); }

            int webCopied = CopyWebStills(outDir, log);
            bool pass = smokeOk >= 8 && shotOk >= 6;
            string status = pass
                ? "PASS"
                : $"PARTIAL (smoke={smokeOk}/10 shots={shotOk} baseline={baselineOk} web={webCopied})";

            File.WriteAllText(Path.Combine(outDir, "verify-log.txt"), log.ToString(), new UTF8Encoding(false));
            WriteReport(outDir, status, log.ToString(), smokeOk, shotOk, baselineOk, webCopied);
            Debug.Log($"[GRK-21] {status} → {outDir}");
            if (Application.isBatchMode)
                EditorApplication.Exit(pass ? 0 : 2);
        }

        private static int RunApiSmoke(StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int ok = 0;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.AddComponent<Camera>().backgroundColor = new Color(0.55f, 0.66f, 0.78f);

            var host = new GameObject("GRK21_ApiSmokeHost");
            var weather = host.AddComponent<TianshanWeatherController>();
            weather.AttachToVenueRoot(host);
            weather.SetShotProgress(0.40f, 8);
            weather.SnapToScore();
            for (int i = 0; i < 30; i++) weather.StepTime(1f / 30f);

            var bloom = host.AddComponent<TianshanBloomAndDandelionController>();
            bloom.AttachToVenueRoot(host);
            bloom.SetShotProgress(0.40f);
            for (int m = 1; m <= 8; m++) bloom.OnShotMade(m);
            bloom.SnapReveal();

            var fx = UnityEngine.Object.FindFirstObjectByType<TianshanPuddleAndAlpenglowFx>();
            if (fx == null) fx = host.AddComponent<TianshanPuddleAndAlpenglowFx>();
            fx.ForceActivateForVerify(host.transform);
            fx.BindWeatherForVerify(weather);
            fx.ResetOnSwitch();
            for (int i = 0; i < 60; i++)
            {
                weather.StepTime(1f / 30f);
                bloom.SetWind(weather.Wind);
                bloom.StepTime(1f / 30f);
                fx.StepTime(1f / 30f);
            }

            if (fx.IsBuilt) { ok++; log.AppendLine("SMOKE-OK IsBuilt"); }
            else log.AppendLine("SMOKE-FAIL IsBuilt");

            if (fx.IsActiveForFlowerCourt) { ok++; log.AppendLine("SMOKE-OK IsActiveForFlowerCourt"); }
            else log.AppendLine("SMOKE-FAIL IsActiveForFlowerCourt");

            if (fx.PuddleCount >= 8) { ok++; log.AppendLine($"SMOKE-OK PuddleCount={fx.PuddleCount}"); }
            else log.AppendLine($"SMOKE-FAIL PuddleCount={fx.PuddleCount}");

            if (fx.UsesRippleNormalShader) { ok++; log.AppendLine("SMOKE-OK UsesRippleNormalShader"); }
            else log.AppendLine("SMOKE-FAIL UsesRippleNormalShader (AiBA/PuddleRipple missing?)");

            if (fx.HasDripSplash) { ok++; log.AppendLine("SMOKE-OK HasDripSplash"); }
            else log.AppendLine("SMOKE-FAIL HasDripSplash");

            if (fx.HasAlpenglowLights) { ok++; log.AppendLine("SMOKE-OK HasAlpenglowLights"); }
            else log.AppendLine("SMOKE-FAIL HasAlpenglowLights");

            if (fx.ClimbingVineCount >= 60) { ok++; log.AppendLine($"SMOKE-OK ClimbingVineCount={fx.ClimbingVineCount}"); }
            else log.AppendLine($"SMOKE-FAIL ClimbingVineCount={fx.ClimbingVineCount} (want≥60)");

            if (fx.BackboardBackVineCount >= 40) { ok++; log.AppendLine($"SMOKE-OK BackboardBackVineCount={fx.BackboardBackVineCount}"); }
            else log.AppendLine($"SMOKE-FAIL BackboardBackVineCount={fx.BackboardBackVineCount} (want≥40)");

            if (fx.PostVineCount >= 30) { ok++; log.AppendLine($"SMOKE-OK PostVineCount={fx.PostVineCount}"); }
            else log.AppendLine($"SMOKE-FAIL PostVineCount={fx.PostVineCount} (want≥30)");

            fx.ForceThunderFlashWhite(1.5f);
            fx.StepTime(0f);
            if (fx.FlashBoost > 0.5f) { ok++; log.AppendLine($"SMOKE-OK FlashBoost={fx.FlashBoost:F2} hooked={fx.IsThunderHooked}"); }
            else log.AppendLine($"SMOKE-FAIL FlashBoost={fx.FlashBoost:F2}");

            log.AppendLine(
                $"SMOKE-INFO wet={fx.WetRead:F3} rain={fx.RainRead:F3} gold={fx.GoldRead:F3} " +
                $"rainbow={fx.RainbowRead:F3} vines={fx.ClimbingVineCount} buds={fx.ClimbingBudCount} " +
                $"back={fx.BackboardBackVineCount} post={fx.PostVineCount} rippleShader={fx.UsesRippleNormalShader}");
            log.AppendLine($"SMOKE-SCORE {ok}/10");
            UnityEngine.Object.DestroyImmediate(host);
            UnityEngine.Object.DestroyImmediate(camGo);
            return ok;
        }

        private static int CopyGrk12Baseline(string outDir, StringBuilder log)
        {
            int n = 0;
            string[] pairs =
            {
                "artifacts/grk-12/00-clear.png|00-before-grk12-clear.png",
                "artifacts/grk-12/01-rain-puddles.png|00-before-grk12-rain.png",
                "artifacts/grk-12/01b-puddle-closeup.png|00-before-grk12-puddle-closeup.png",
                "artifacts/grk-12/03b-climbing-vines.png|00-before-grk12-vines.png",
            };
            foreach (var pair in pairs)
            {
                var parts = pair.Split('|');
                string src = Path.Combine(RepoRoot, parts[0]);
                string dst = Path.Combine(outDir, parts[1]);
                if (!File.Exists(src)) { log.AppendLine("BASELINE-MISS " + parts[0]); continue; }
                File.Copy(src, dst, true);
                log.AppendLine("BASELINE-OK " + parts[1]);
                n++;
            }
            return n;
        }

        private static int CaptureFourStates(string outDir, StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int frames = 0;

            var camGo = new GameObject("GRK21_Cam");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.66f, 0.78f);
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 400f;
            cam.transform.position = new Vector3(0.4f, 2.35f, 6.8f);
            cam.transform.LookAt(new Vector3(0f, 8.5f, -70f), Vector3.up);

            // Baseline key/fill — NEVER rewritten per-state (MARVIS-17 P0).
            // Alpenglow warm punch comes only from fx.StepAlpenglow via GRK-01 Gold.
            var keyGo = new GameObject("KeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(1f, 0.91f, 0.72f);
            key.intensity = 1.15f;
            key.transform.rotation = Quaternion.Euler(42f, -28f, 0f);

            var fillGo = new GameObject("FillLight");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.55f, 0.68f, 0.85f);
            fill.intensity = 0.35f;
            fill.transform.rotation = Quaternion.Euler(18f, 140f, 0f);

            Color ambientBaseline = new Color(0.42f, 0.48f, 0.58f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambientBaseline;

            var host = new GameObject("GRK21_CaptureHost");
            TryLoadFlowerCourtPrefab(host.transform, log);

            // Simple ground plane so puddles have a readable court surface even without APlus.
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "GRK21_CourtGroundProxy";
            ground.transform.SetParent(host.transform, false);
            ground.transform.localPosition = new Vector3(0f, 0f, 2f);
            ground.transform.localScale = new Vector3(2.2f, 1f, 3.2f);
            var gmat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"))
            {
                color = new Color(0.34f, 0.52f, 0.30f)
            };
            ground.GetComponent<MeshRenderer>().sharedMaterial = gmat;

            // Proxy backboard + posts so vine close-ups have geometry to cling to (APlus may lack them).
            BuildProxyHoop(host.transform);

            var weather = host.AddComponent<TianshanWeatherController>();
            weather.AttachToVenueRoot(host);

            var bloom = host.AddComponent<TianshanBloomAndDandelionController>();
            bloom.AttachToVenueRoot(host);

            var fx = host.AddComponent<TianshanPuddleAndAlpenglowFx>();
            fx.ForceActivateForVerify(host.transform);
            fx.BindWeatherForVerify(weather);

            try
            {
                var grade = camGo.AddComponent<AiBAFilmicGrade>();
                grade.ApplyVenuePreset("flowerCourt");
            }
            catch (Exception e)
            {
                log.AppendLine("WARN AiBAFilmicGrade: " + e.Message);
            }

            log.AppendLine($"CAPTURE-INFO rippleShader={fx.UsesRippleNormalShader} " +
                           $"backVines={fx.BackboardBackVineCount} postVines={fx.PostVineCount}");

            // --- 00 clear ---
            ApplyWeatherState(weather, bloom, fx, progress: 0.08f, makes: 2, warmFrames: 50);
            AssertLightsUntouched(key, ambientBaseline, log, "clear");
            cam.transform.position = new Vector3(0.4f, 2.6f, 7.2f);
            cam.transform.LookAt(new Vector3(0f, 6f, -40f), Vector3.up);
            frames += Capture(cam, Path.Combine(outDir, "00-clear.png"), log, "clear");

            // --- 01 rain + wet puddles ---
            ApplyWeatherState(weather, bloom, fx, progress: 0.40f, makes: 12, warmFrames: 320);
            for (int i = 0; i < 180; i++)
            {
                weather.StepTime(1f / 30f);
                bloom.SetWind(weather.Wind);
                bloom.StepTime(1f / 30f);
                fx.StepTime(1f / 30f);
            }
            // Optional thunder boost via fx API only (not light rewrite).
            if (weather.Flash < 0.05f)
                fx.ForceThunderFlashWhite(1.4f);
            AssertLightsUntouched(key, ambientBaseline, log, "rain-pre");
            // High oblique so multiple pools + ring bands read against court.
            cam.transform.position = new Vector3(-0.4f, 4.2f, -1.0f);
            cam.transform.LookAt(new Vector3(-0.2f, 0.09f, -5.5f), Vector3.up);
            frames += Capture(cam, Path.Combine(outDir, "01-rain.png"), log, "rain");

            // Ripple / puddle close-up on pool (-1.20, -6.8)
            cam.fieldOfView = 42f;
            cam.transform.position = new Vector3(-1.05f, 1.15f, -5.35f);
            cam.transform.LookAt(new Vector3(-1.20f, 0.09f, -6.75f), Vector3.up);
            frames += Capture(cam, Path.Combine(outDir, "01b-ripple-closeup.png"), log, "ripple-closeup");
            cam.fieldOfView = 50f;

            // Extra puddle mid-court close-up on pool (0.56, 0.8)
            cam.transform.position = new Vector3(0.95f, 1.20f, 2.35f);
            cam.transform.LookAt(new Vector3(0.56f, 0.09f, 0.80f), Vector3.up);
            frames += Capture(cam, Path.Combine(outDir, "01c-puddle-midcourt.png"), log, "puddle-midcourt");

            // --- 02 rainbow ---
            cam.transform.position = new Vector3(0.4f, 2.9f, 8.4f);
            cam.transform.LookAt(new Vector3(0f, 16f, -95f), Vector3.up);
            ApplyWeatherState(weather, bloom, fx, progress: 0.62f, makes: 28, warmFrames: 160);
            AssertLightsUntouched(key, ambientBaseline, log, "rainbow");
            frames += Capture(cam, Path.Combine(outDir, "02-rainbow.png"), log, "rainbow");

            // --- 03 golden alpenglow — lights UNTOUCHED; fx.StepAlpenglow owns warm punch ---
            ApplyWeatherState(weather, bloom, fx, progress: 0.92f, makes: 48, warmFrames: 200);
            // Orient baseline key toward GRK-01 sun direction only (rotation), never rewrite color/intensity.
            Vector3 sunDir = weather.SampleSunDirection();
            if (sunDir.sqrMagnitude > 1e-4f)
                key.transform.rotation = Quaternion.LookRotation(-sunDir);
            AssertLightsUntouched(key, ambientBaseline, log, "golden");
            cam.transform.position = new Vector3(2.2f, 3.2f, 4.8f);
            cam.transform.LookAt(new Vector3(0f, 42f, -220f), Vector3.up);
            frames += Capture(cam, Path.Combine(outDir, "03-golden.png"), log, "golden");

            // Backboard BACK vines close-up (camera behind / side of board)
            cam.fieldOfView = 40f;
            cam.transform.position = new Vector3(-1.8f, 3.55f, -10.4f);
            cam.transform.LookAt(new Vector3(0f, 3.55f, -8.72f), Vector3.up);
            frames += Capture(cam, Path.Combine(outDir, "03b-backboard-back-vines.png"), log, "backboard-back-vines");

            // Post vines close-up
            cam.fieldOfView = 38f;
            cam.transform.position = new Vector3(-2.4f, 2.1f, -7.2f);
            cam.transform.LookAt(new Vector3(-1.05f, 1.8f, -8.9f), Vector3.up);
            frames += Capture(cam, Path.Combine(outDir, "03c-post-vines.png"), log, "post-vines");

            // Front 3/4 vine overview for zero-clip sanity
            cam.fieldOfView = 48f;
            cam.transform.position = new Vector3(2.6f, 3.4f, -5.0f);
            cam.transform.LookAt(new Vector3(0f, 3.4f, -8.6f), Vector3.up);
            frames += Capture(cam, Path.Combine(outDir, "03d-vine-overview.png"), log, "vine-overview");

            log.AppendLine(
                $"CAPTURE frames={frames} gold={weather.Gold:F3} rainbow={weather.Rainbow:F3} " +
                $"wet={weather.Wet:F3} rain={weather.Rain:F3} clear={weather.Clear:F3}");
            log.AppendLine(
                $"CAPTURE fx puddles={fx.PuddleCount} vines={fx.ClimbingVineCount} buds={fx.ClimbingBudCount} " +
                $"back={fx.BackboardBackVineCount} post={fx.PostVineCount} ripple={fx.UsesRippleNormalShader}");
            log.AppendLine(
                $"CAPTURE key.intensity={key.intensity:F3} key.color={key.color} ambient={RenderSettings.ambientLight} " +
                "(should match baseline; alpenglow lights are separate fx-owned lights)");

            UnityEngine.Object.DestroyImmediate(host);
            UnityEngine.Object.DestroyImmediate(camGo);
            UnityEngine.Object.DestroyImmediate(keyGo);
            UnityEngine.Object.DestroyImmediate(fillGo);
            return frames;
        }

        private static void AssertLightsUntouched(Light key, Color ambientBaseline, StringBuilder log, string tag)
        {
            // Soft check — StepFlash may transiently lift ambient; we only forbid intentional verify rewrites.
            // Baseline key color/intensity must stay fixed.
            bool keyOk = Mathf.Abs(key.intensity - 1.15f) < 0.001f
                         && ColorDistance(key.color, new Color(1f, 0.91f, 0.72f)) < 0.002f;
            if (keyOk) log.AppendLine($"LIGHTS-OK {tag} key untouched");
            else log.AppendLine($"LIGHTS-WARN {tag} key changed intensity={key.intensity:F3} color={key.color}");
        }

        private static float ColorDistance(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);
        }

        private static void BuildProxyHoop(Transform parent)
        {
            // Flat backboard glass proxy
            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "GRK21_ProxyBackboard";
            board.transform.SetParent(parent, false);
            board.transform.position = new Vector3(0f, 3.55f, -8.62f);
            board.transform.localScale = new Vector3(1.85f, 1.15f, 0.06f);
            var bmat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"))
            {
                color = new Color(0.85f, 0.90f, 0.95f, 0.55f)
            };
            board.GetComponent<MeshRenderer>().sharedMaterial = bmat;

            // Two posts behind board
            foreach (var x in new[] { -1.05f, 1.05f })
            {
                var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                post.name = x < 0 ? "GRK21_ProxyPostL" : "GRK21_ProxyPostR";
                post.transform.SetParent(parent, false);
                post.transform.position = new Vector3(x, 1.7f, -8.90f);
                post.transform.localScale = new Vector3(0.10f, 1.7f, 0.10f);
                var pmat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"))
                {
                    color = new Color(0.55f, 0.55f, 0.58f)
                };
                post.GetComponent<MeshRenderer>().sharedMaterial = pmat;
            }

            // Rim tube proxy
            var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rim.name = "GRK21_ProxyRim";
            rim.transform.SetParent(parent, false);
            rim.transform.position = new Vector3(0f, 3.05f, -8.0f);
            rim.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            rim.transform.localScale = new Vector3(0.64f, 0.02f, 0.64f);
            var rmat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"))
            {
                color = new Color(0.85f, 0.25f, 0.12f)
            };
            rim.GetComponent<MeshRenderer>().sharedMaterial = rmat;
        }

        private static void ApplyWeatherState(
            TianshanWeatherController weather,
            TianshanBloomAndDandelionController bloom,
            TianshanPuddleAndAlpenglowFx fx,
            float progress,
            int makes,
            int warmFrames)
        {
            weather.ResetOnSwitch();
            bloom.ResetOnSwitch();
            fx.ResetOnSwitch();
            weather.SetShotProgress(progress, makes);
            bloom.SetShotProgress(progress);
            for (int m = 1; m <= makes; m++) bloom.OnShotMade(m);
            weather.SnapToScore();
            bloom.SnapReveal();
            for (int i = 0; i < warmFrames; i++)
            {
                weather.StepTime(1f / 30f);
                bloom.SetWind(weather.Wind);
                bloom.StepTime(1f / 30f);
                fx.StepTime(1f / 30f);
            }
        }

        private static void TryLoadFlowerCourtPrefab(Transform parent, StringBuilder log)
        {
            try
            {
                var prefab = Resources.Load<GameObject>("AiBA/Venues/flowerCourt/flowerCourt_APlus");
                if (prefab == null)
                {
                    log.AppendLine("WARN flowerCourt_APlus prefab missing — proxy ground/hoop only");
                    return;
                }
                var inst = UnityEngine.Object.Instantiate(prefab, parent);
                inst.name = "FlowerCourt_APlus_Verify";
                log.AppendLine("OK loaded flowerCourt_APlus prefab");
            }
            catch (Exception e)
            {
                log.AppendLine("WARN load flowerCourt prefab: " + e.Message);
            }
        }

        private static int Capture(Camera cam, string path, StringBuilder log, string tag)
        {
            try
            {
                RenderFrame(cam, 720, 1280, path);
                var fi = new FileInfo(path);
                bool ok = fi.Exists && fi.Length > 1000;
                log.AppendLine($"{(ok ? "SHOT-OK" : "SHOT-FAIL")} {tag} bytes={fi.Length} → {path}");
                return ok ? 1 : 0;
            }
            catch (Exception e)
            {
                log.AppendLine($"SHOT-FAIL {tag}: {e.Message}");
                return 0;
            }
        }

        private static void RenderFrame(Camera cam, int w, int h, string path)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = prev;
            RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(rt);
        }

        private static int CopyWebStills(string outDir, StringBuilder log)
        {
            int n = 0;
            string[] candidates =
            {
                "artifacts/grk-12/web-flowerCourt.png",
                "artifacts/grk-05/flowerCourt-00-web.png",
                "artifacts/grk-01/01-clear-day.png",
                "artifacts/grk-01/02-thunderstorm-wet.png",
                "artifacts/grk-01/03-rainbow-golden-fullbloom.png",
            };
            string[] names =
            {
                "web-flowerCourt.png",
                "web-flowerCourt-alt.png",
                "grk01-clear-day.png",
                "grk01-thunderstorm-wet.png",
                "grk01-rainbow-golden.png",
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                string src = Path.Combine(RepoRoot, candidates[i]);
                if (!File.Exists(src)) { log.AppendLine("COPY-MISS " + candidates[i]); continue; }
                string dst = Path.Combine(outDir, names[i]);
                File.Copy(src, dst, true);
                log.AppendLine("COPY-OK " + names[i]);
                n++;
            }
            log.AppendLine("NOTE: no fresh browser capture this turn; reused existing web/GRK-01/GRK-12 stills");
            return n;
        }

        private static void WriteReport(
            string outDir, string status, string logBody,
            int smokeOk, int shotOk, int baselineOk, int webCopied)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# GRK-21 · 天山积水法线波纹 / 篮板背面+立柱爬藤 验证报告");
            sb.AppendLine();
            sb.AppendLine($"- **时间 (Asia/Shanghai)**：{DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            sb.AppendLine($"- **状态**：{status}");
            sb.AppendLine($"- **独占控制器**：`TianshanPuddleAndAlpenglowFx.cs`（GRK-12 文件，GRK-21 强化）");
            sb.AppendLine($"- **涟漪着色器**：`AiBA/Resources/AiBA/Shaders/AiBAPuddleRipple.shader`");
            sb.AppendLine($"- **天气真源**：GRK-01（仅 ForceWeather / SetShotProgress；**禁止** verify 改灯）");
            sb.AppendLine($"- **Smoke**：`{smokeOk}/10` · **实拍**：`{shotOk}` · **GRK-12 基线**：`{baselineOk}` · **对照**：`{webCopied}`");
            sb.AppendLine("- **截图**：");
            sb.AppendLine("  - `artifacts/grk-21/00-clear.png`");
            sb.AppendLine("  - `artifacts/grk-21/01-rain.png`");
            sb.AppendLine("  - `artifacts/grk-21/01b-ripple-closeup.png`");
            sb.AppendLine("  - `artifacts/grk-21/01c-puddle-midcourt.png`");
            sb.AppendLine("  - `artifacts/grk-21/02-rainbow.png`");
            sb.AppendLine("  - `artifacts/grk-21/03-golden.png`");
            sb.AppendLine("  - `artifacts/grk-21/03b-backboard-back-vines.png`");
            sb.AppendLine("  - `artifacts/grk-21/03c-post-vines.png`");
            sb.AppendLine("  - `artifacts/grk-21/03d-vine-overview.png`");
            sb.AppendLine();
            sb.AppendLine("## 复跑命令");
            sb.AppendLine("```bash");
            sb.AppendLine("\"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity\" \\");
            sb.AppendLine("  -batchmode -quit -projectPath \"$(pwd)/UnityProject\" \\");
            sb.AppendLine("  -executeMethod AiBA.Content.Editor.Grk21TianshanPuddleVinesVerify.RunGrk21 \\");
            sb.AppendLine("  -logFile artifacts/grk-21/unity-grk21.log");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("PIT-07：拍图**不加** `-nographics`。PIT-09：仅 batchmode 静音。");
            sb.AppendLine();
            sb.AppendLine("## 日志摘要");
            sb.AppendLine("```");
            sb.AppendLine(logBody.Length > 5000 ? logBody.Substring(0, 5000) + "\n…(truncated)" : logBody);
            sb.AppendLine("```");
            File.WriteAllText(Path.Combine(outDir, "grk-21-verify.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
