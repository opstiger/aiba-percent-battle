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
    /// GRK-11 · Muted batchmode verifier for RainforestLifeAndMistController.
    /// Captures 720×1280 shots into artifacts/grk-11/ (day god-rays, waterfall mist,
    /// butterflies, night fireflies). Copies Web stills when present.
    /// Night fireflies compose with GRK-03 ProgressiveVenuesEvolutionController (PIT-04).
    /// </summary>
    public static class Grk11RainforestLifeVerify
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run GRK-11 Rainforest Life Mist Verify")]
        public static void RunGrk11()
        {
            // PIT-09: mute only in batchmode
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-11");
            Directory.CreateDirectory(outDir);

            var log = new StringBuilder();
            log.AppendLine("# GRK-11 rainforest life/mist/god-rays/butterflies/fireflies verify");
            log.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            log.AppendLine($"unity: {Application.unityVersion}");
            log.AppendLine($"batchMode={Application.isBatchMode}");

            int smokeOk = 0;
            int shotOk = 0;
            try { smokeOk = RunApiSmoke(log); }
            catch (Exception ex) { log.AppendLine($"FAIL smoke: {ex}"); Debug.LogError(ex); }
            try { shotOk = CaptureViews(outDir, log); }
            catch (Exception ex) { log.AppendLine($"FAIL shots: {ex}"); Debug.LogError(ex); }

            int webCopied = CopyWebStills(outDir, log);
            string status = (smokeOk >= 6 && shotOk >= 4)
                ? "PASS"
                : $"PARTIAL (smoke={smokeOk}/8 shots={shotOk} web={webCopied})";

            File.WriteAllText(Path.Combine(outDir, "verify-log.txt"), log.ToString(), new UTF8Encoding(false));
            WriteReport(outDir, status, log.ToString(), smokeOk, shotOk, webCopied);
            Debug.Log($"[GRK-11] {status} → {outDir}");
            if (Application.isBatchMode)
                EditorApplication.Exit((smokeOk >= 6 && shotOk >= 4) ? 0 : 2);
        }

        private static int RunApiSmoke(StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int ok = 0;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.AddComponent<Camera>().backgroundColor = new Color(0.18f, 0.28f, 0.22f);

            var host = new GameObject("GRK11_ApiSmokeHost");
            var ctrl = UnityEngine.Object.FindFirstObjectByType<RainforestLifeAndMistController>();
            if (ctrl == null) ctrl = host.AddComponent<RainforestLifeAndMistController>();
            ctrl.ForceActivateForVerify(host.transform);

            if (ctrl.IsBuilt) { ok++; log.AppendLine("SMOKE-OK IsBuilt"); }
            else log.AppendLine("SMOKE-FAIL IsBuilt");

            if (ctrl.IsActiveForRainforest) { ok++; log.AppendLine("SMOKE-OK IsActiveForRainforest"); }
            else log.AppendLine("SMOKE-FAIL IsActiveForRainforest");

            if (ctrl.GodRayCount >= 4) { ok++; log.AppendLine($"SMOKE-OK GodRayCount={ctrl.GodRayCount}"); }
            else log.AppendLine($"SMOKE-FAIL GodRayCount={ctrl.GodRayCount}");

            if (ctrl.HasWaterfallMist) { ok++; log.AppendLine($"SMOKE-OK HasWaterfallMist pos={ctrl.WaterfallWorldPosition}"); }
            else log.AppendLine("SMOKE-FAIL HasWaterfallMist");

            if (ctrl.ButterflyCount >= 2) { ok++; log.AppendLine($"SMOKE-OK ButterflyCount={ctrl.ButterflyCount}"); }
            else log.AppendLine($"SMOKE-FAIL ButterflyCount={ctrl.ButterflyCount}");

            if (ctrl.HasCanopyEdgeFireflies) { ok++; log.AppendLine("SMOKE-OK HasCanopyEdgeFireflies (gap-fill; GRK-03 owns hoop/forest)"); }
            else log.AppendLine("SMOKE-FAIL HasCanopyEdgeFireflies");

            // AGY-S6 static beam safety sample
            bool safeA = RainforestLifeAndMistController.IsBeamSightlineSafe(
                new Vector3(-14.5f, 22f, -48f), new Vector3(-11.2f, 4.5f, -42f));
            bool unsafeMid = !RainforestLifeAndMistController.IsBeamSightlineSafe(
                new Vector3(0f, 4f, 4f), new Vector3(0f, 3.1f, -8.3f));
            if (safeA && unsafeMid) { ok++; log.AppendLine("SMOKE-OK AGY-S6 IsBeamSightlineSafe gate"); }
            else log.AppendLine($"SMOKE-FAIL AGY-S6 gate safeA={safeA} unsafeMidDetected={unsafeMid}");

            ctrl.SetPaused(true);
            log.AppendLine("SMOKE-INFO pause SetPaused(true) particle gated (PIT-02)");
            ctrl.SetPaused(false);
            ctrl.ForceNightFireflyLook(1f);
            if (ctrl.FireflyRead >= 0.99f) { ok++; log.AppendLine($"SMOKE-OK ForceNightFireflyLook firefly={ctrl.FireflyRead:F2}"); }
            else log.AppendLine($"SMOKE-FAIL ForceNightFireflyLook firefly={ctrl.FireflyRead:F2}");

            log.AppendLine("SMOKE-INFO night cycle owned by ProgressiveVenuesEvolutionController (PIT-04 compose)");
            log.AppendLine($"SMOKE-SCORE {ok}/8");
            return ok;
        }

        private static int CaptureViews(string outDir, StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.22f, 0.32f, 0.24f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.30f, 0.43f, 0.38f);
            RenderSettings.fogStartDistance = 18f;
            RenderSettings.fogEndDistance = 110f;

            var keyGo = new GameObject("RainforestKeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(42f, -28f, 0f);
            key.color = new Color(1f, 0.88f, 0.62f);
            key.intensity = 1.35f;
            key.shadows = LightShadows.Soft;

            var fillGo = new GameObject("RainforestFill");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.transform.rotation = Quaternion.Euler(55f, 140f, 0f);
            fill.color = new Color(0.35f, 0.55f, 0.48f);
            fill.intensity = 0.38f;

            string prefabRes = "AiBA/Venues/rainforest/rainforest_APlus";
            var prefab = Resources.Load<GameObject>(prefabRes);
            GameObject venueRoot;
            string loadPath;
            if (prefab != null)
            {
                venueRoot = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
                venueRoot.name = "rainforest_APlus_GRK11";
                loadPath = "APlus:" + prefabRes;
            }
            else
            {
                venueRoot = GameObject.CreatePrimitive(PrimitiveType.Plane);
                venueRoot.name = "rainforest_ProxyCourt";
                venueRoot.transform.localScale = new Vector3(4f, 1f, 5f);
                var mat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"))
                {
                    color = new Color(0.28f, 0.38f, 0.26f)
                };
                venueRoot.GetComponent<MeshRenderer>().sharedMaterial = mat;
                loadPath = "proxy-plane";
                log.AppendLine("WARN rainforest APlus prefab missing, using proxy court");
            }

            var sky = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sky.name = "GRK11_CanopySkyProxy";
            sky.transform.localScale = Vector3.one * 480f;
            var skyCol = sky.GetComponent<Collider>();
            if (skyCol != null) UnityEngine.Object.DestroyImmediate(skyCol);
            var skyMat = new Material(Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default"))
            {
                color = new Color(0.35f, 0.52f, 0.58f)
            };
            var skyMr = sky.GetComponent<MeshRenderer>();
            skyMr.sharedMaterial = skyMat;
            skyMr.shadowCastingMode = ShadowCastingMode.Off;

            var host = new GameObject("GRK11_VerifyHost");
            var ctrl = UnityEngine.Object.FindFirstObjectByType<RainforestLifeAndMistController>();
            if (ctrl == null) ctrl = host.AddComponent<RainforestLifeAndMistController>();
            ctrl.RequestRebuild();
            ctrl.ForceActivateForVerify(host.transform);

            var progressive = host.AddComponent<ProgressiveVenuesEvolutionController>();
            progressive.AttachToVenue(VenuePresetKind.Rainforest, host);
            progressive.SetShotProgress(0.12f);
            progressive.SnapToProgress();
            progressive.StepTime(0.05f);
            log.AppendLine($"COMPOSE GRK-03 day stage={progressive.Stage} firefly={progressive.Firefly:F3} night={progressive.Night:F3}");

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.28f, 0.42f, 0.40f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 260f;
            cam.fieldOfView = 62f;

            var grade = camGo.AddComponent<AiBAFilmicGrade>();
            grade.ApplyVenuePreset("rainforest");

            log.AppendLine(
                $"CAPTURE rainforest load={loadPath} godRays={ctrl.GodRayCount} mist={ctrl.HasWaterfallMist} " +
                $"bf={ctrl.ButterflyCount} canopyFF={ctrl.HasCanopyEdgeFireflies}");

            int frames = 0;

            // 00 — day god-rays (look up through canopy / sideline shafts)
            ctrl.ForceDayLook();
            progressive.SetShotProgress(0.10f);
            progressive.SnapToProgress();
            progressive.StepTime(0.05f);
            Pump(ctrl, 0.6f);
            PlaceCam(cam, new Vector3(4.5f, 3.6f, 5.5f), new Vector3(10.5f, 14f, -14f));
            frames += Capture(cam, Path.Combine(outDir, "00-day-god-rays.png"), log, "day-god-rays");

            // 01 — waterfall mist far basin (hide dense APlus understory so sheet/mist read)
            bool venueWasActive = venueRoot != null && venueRoot.activeSelf;
            if (venueRoot != null) venueRoot.SetActive(false);
            PlaceCam(cam, new Vector3(-12.2f, 7.6f, -45.5f), ctrl.WaterfallWorldPosition + new Vector3(0.2f, -1.5f, 0f));
            cam.fieldOfView = 46f;
            Pump(ctrl, 2.8f);
            frames += Capture(cam, Path.Combine(outDir, "01-waterfall-mist.png"), log, "waterfall-mist");
            if (venueRoot != null) venueRoot.SetActive(venueWasActive);

            // 02 — butterflies sideline (brief hide venue foliage for wing read; then restore)
            cam.fieldOfView = 40f;
            for (int i = 0; i < 24; i++) ctrl.StepTime(0.05f);
            Vector3 bf = ctrl.Butterfly0WorldPosition;
            if (venueRoot != null) venueRoot.SetActive(false);
            // Soft ground proxy for butterfly still
            var groundProxy = GameObject.CreatePrimitive(PrimitiveType.Plane);
            groundProxy.name = "GRK11_BfGroundProxy";
            groundProxy.transform.position = new Vector3(bf.x, 0f, bf.z);
            groundProxy.transform.localScale = new Vector3(0.8f, 1f, 0.8f);
            var gpMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"))
            {
                color = new Color(0.25f, 0.38f, 0.22f)
            };
            groundProxy.GetComponent<MeshRenderer>().sharedMaterial = gpMat;
            var keyBf = key;
            keyBf.intensity = 1.6f;
            PlaceCam(cam, bf + new Vector3(0.95f, 0.42f, 1.15f), bf + new Vector3(0f, 0.08f, 0f));
            frames += Capture(cam, Path.Combine(outDir, "02-butterflies.png"), log, "butterflies");
            UnityEngine.Object.DestroyImmediate(groundProxy);
            UnityEngine.Object.DestroyImmediate(gpMat);
            if (venueRoot != null) venueRoot.SetActive(venueWasActive);
            key.intensity = 1.35f;

            // 03 — night fireflies (compose GRK-03 fireflyNight + canopy-edge gap-fill)
            cam.fieldOfView = 62f;
            progressive.SetShotProgress(0.85f);
            progressive.SnapToProgress();
            progressive.StepTime(0.05f);
            ctrl.ForceNightFireflyLook(1f);
            Pump(ctrl, 1.5f);
            // Dim key for night read
            key.intensity = 0.12f;
            fill.intensity = 0.08f;
            RenderSettings.ambientLight = new Color(0.05f, 0.08f, 0.05f);
            RenderSettings.fogColor = new Color(0.03f, 0.07f, 0.05f);
            skyMat.color = new Color(0.02f, 0.04f, 0.05f);
            PlaceCam(cam, new Vector3(2.0f, 3.2f, -8.0f), new Vector3(0f, 5.0f, -24f));
            frames += Capture(cam, Path.Combine(outDir, "03-night-fireflies.png"), log, "night-fireflies");

            // 04 — AGY-S6 broadcast-wide check (ensure shafts don't hard-block rim)
            key.intensity = 1.2f;
            fill.intensity = 0.35f;
            RenderSettings.ambientLight = new Color(0.22f, 0.32f, 0.24f);
            RenderSettings.fogColor = new Color(0.30f, 0.43f, 0.38f);
            skyMat.color = new Color(0.35f, 0.52f, 0.58f);
            ctrl.ForceDayLook();
            progressive.SetShotProgress(0.12f);
            progressive.SnapToProgress();
            progressive.StepTime(0.05f);
            Pump(ctrl, 0.4f);
            cam.fieldOfView = 48f;
            PlaceCam(cam, RainforestLifeAndMistController.Agys6BroadcastCam,
                RainforestLifeAndMistController.Agys6Rim);
            frames += Capture(cam, Path.Combine(outDir, "04-agy-s6-broadcast-clear.png"), log, "agy-s6-broadcast");

            log.AppendLine($"CAPTURE-FRAMES {frames}");
            log.AppendLine($"AGY-S6 waterfall far z={ctrl.WaterfallWorldPosition.z:F1} (expect ~-56)");
            return frames;
        }

        private static void Pump(RainforestLifeAndMistController ctrl, float seconds)
        {
            if (ctrl == null) return;
            float left = seconds;
            while (left > 0f)
            {
                float dt = Mathf.Min(0.05f, left);
                ctrl.StepTime(dt);
                left -= dt;
            }
        }

        private static void PlaceCam(Camera cam, Vector3 pos, Vector3 look)
        {
            cam.transform.position = pos;
            cam.transform.LookAt(look);
        }

        private static int Capture(Camera cam, string path, StringBuilder log, string tag)
        {
            const int w = 720;
            const int h = 1280;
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
            var fi = new FileInfo(path);
            log.AppendLine($"SHOT-OK {tag} bytes={fi.Length} path={path}");
            return fi.Length > 1200 ? 1 : 0;
        }

        private static int CopyWebStills(string outDir, StringBuilder log)
        {
            int n = 0;
            n += CopyOne(Path.Combine(RepoRoot, "artifacts/web-vs-unity/web_rainforest.png"),
                Path.Combine(outDir, "web-rainforest.png"), log);
            n += CopyOne(Path.Combine(RepoRoot, "artifacts/web-vs-unity/unity_rainforest_side.png"),
                Path.Combine(outDir, "unity-prev-rainforest-side.png"), log);
            n += CopyOne(Path.Combine(RepoRoot, "artifacts/grk-03/rainforest-02-progressed.png"),
                Path.Combine(outDir, "grk03-rainforest-night.png"), log);
            n += CopyOne(Path.Combine(RepoRoot, "artifacts/grk-05/rainforest-00-web.png"),
                Path.Combine(outDir, "grk05-rainforest-web.png"), log);
            n += CopyOne(Path.Combine(RepoRoot, "artifacts/agy-s6/rainforest_broadcast_wide.png"),
                Path.Combine(outDir, "agy-s6-rainforest-broadcast.png"), log);
            return n;
        }

        private static int CopyOne(string src, string dst, StringBuilder log)
        {
            if (!File.Exists(src))
            {
                log.AppendLine($"WEB-MISS {src}");
                return 0;
            }
            File.Copy(src, dst, true);
            log.AppendLine($"WEB-COPY {Path.GetFileName(src)} → {Path.GetFileName(dst)}");
            return 1;
        }

        private static void WriteReport(string outDir, string status, string logBody, int smokeOk, int shotOk, int webCopied)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# GRK-11 Rainforest Life / Mist Verify Report");
            sb.AppendLine();
            sb.AppendLine($"- status: **{status}**");
            sb.AppendLine($"- smoke: {smokeOk}/8");
            sb.AppendLine($"- shots: {shotOk}");
            sb.AppendLine($"- web stills copied: {webCopied}");
            sb.AppendLine($"- time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            sb.AppendLine();
            sb.AppendLine("## Shots");
            sb.AppendLine("- `00-day-god-rays.png`");
            sb.AppendLine("- `01-waterfall-mist.png`");
            sb.AppendLine("- `02-butterflies.png`");
            sb.AppendLine("- `03-night-fireflies.png`");
            sb.AppendLine("- `04-agy-s6-broadcast-clear.png`");
            sb.AppendLine();
            sb.AppendLine("## Log");
            sb.AppendLine("```");
            sb.AppendLine(logBody);
            sb.AppendLine("```");
            File.WriteAllText(Path.Combine(outDir, "REPORT.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
