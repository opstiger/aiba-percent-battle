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
    /// GRK-09 · Muted batchmode verifier for LunarCraterWonderController.
    /// Captures 720×1280 shots into artifacts/grk-09/ (hare / earthrise / dust / aurora),
    /// copies Web stills when present. Eclipse owned by GRK-03 — documented reuse.
    /// </summary>
    public static class Grk09LunarWonderVerify
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run GRK-09 Lunar Crater Wonder Verify")]
        public static void RunGrk09()
        {
            // PIT-09: mute only in batchmode
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-09");
            Directory.CreateDirectory(outDir);

            var log = new StringBuilder();
            log.AppendLine("# GRK-09 lunarCrater wonder verify");
            log.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            log.AppendLine($"unity: {Application.unityVersion}");
            log.AppendLine($"batchMode={Application.isBatchMode}");

            int smokeOk = 0;
            int shotOk = 0;
            try { smokeOk = RunApiSmoke(log); }
            catch (Exception ex) { log.AppendLine($"FAIL smoke: {ex}"); Debug.LogError(ex); }
            try { shotOk = CaptureWonderViews(outDir, log); }
            catch (Exception ex) { log.AppendLine($"FAIL shots: {ex}"); Debug.LogError(ex); }

            int webCopied = CopyWebStills(outDir, log);
            string status = (smokeOk >= 6 && shotOk >= 4)
                ? "PASS"
                : $"PARTIAL (smoke={smokeOk}/8 shots={shotOk} web={webCopied})";

            File.WriteAllText(Path.Combine(outDir, "verify-log.txt"), log.ToString(), new UTF8Encoding(false));
            WriteReport(outDir, status, log.ToString(), smokeOk, shotOk, webCopied);
            Debug.Log($"[GRK-09] {status} → {outDir}");
            if (Application.isBatchMode)
                EditorApplication.Exit((smokeOk >= 6 && shotOk >= 4) ? 0 : 2);
        }

        private static int RunApiSmoke(StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int ok = 0;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.AddComponent<Camera>().backgroundColor = new Color(0.02f, 0.03f, 0.06f);

            var host = new GameObject("GRK09_ApiSmokeHost");
            var ctrl = UnityEngine.Object.FindFirstObjectByType<LunarCraterWonderController>();
            if (ctrl == null) ctrl = host.AddComponent<LunarCraterWonderController>();
            ctrl.ForceActivateForVerify(host.transform);

            if (ctrl.IsBuilt) { ok++; log.AppendLine("SMOKE-OK IsBuilt"); }
            else log.AppendLine("SMOKE-FAIL IsBuilt");

            if (ctrl.IsActiveForLunar) { ok++; log.AppendLine("SMOKE-OK IsActiveForLunar"); }
            else log.AppendLine("SMOKE-FAIL IsActiveForLunar");

            if (ctrl.HasHare) { ok++; log.AppendLine($"SMOKE-OK HasHare state={ctrl.HareStateName}"); }
            else log.AppendLine("SMOKE-FAIL HasHare");

            if (ctrl.HasEarthrise) { ok++; log.AppendLine("SMOKE-OK HasEarthrise"); }
            else log.AppendLine("SMOKE-FAIL HasEarthrise");

            if (ctrl.HasAmbientDust) { ok++; log.AppendLine("SMOKE-OK HasAmbientDust"); }
            else log.AppendLine("SMOKE-FAIL HasAmbientDust");

            if (ctrl.HasBurstDust) { ok++; log.AppendLine("SMOKE-OK HasBurstDust"); }
            else log.AppendLine("SMOKE-FAIL HasBurstDust");

            if (ctrl.AuroraCurtainCount >= 2) { ok++; log.AppendLine($"SMOKE-OK AuroraCurtainCount={ctrl.AuroraCurtainCount}"); }
            else log.AppendLine($"SMOKE-FAIL AuroraCurtainCount={ctrl.AuroraCurtainCount}");

            if (ctrl.AuroraStrength > 0.2f) { ok++; log.AppendLine($"SMOKE-OK AuroraStrength={ctrl.AuroraStrength:F2} streak={ctrl.CurrentStreak}"); }
            else log.AppendLine($"SMOKE-FAIL AuroraStrength={ctrl.AuroraStrength:F2}");

            ctrl.SetPaused(true);
            log.AppendLine("SMOKE-INFO pause SetPaused(true) particle gated (PIT-02)");
            ctrl.SetPaused(false);

            var earthSh = Resources.Load<Shader>("AiBA/Shaders/LunarEarth") ?? Shader.Find("AiBA/LunarEarth");
            log.AppendLine(earthSh != null ? "SMOKE-OK LunarEarth shader" : "SMOKE-WARN LunarEarth missing");
            var auroraSh = Resources.Load<Shader>("AiBA/Shaders/LunarStreakAurora") ?? Shader.Find("AiBA/LunarStreakAurora");
            log.AppendLine(auroraSh != null ? "SMOKE-OK LunarStreakAurora shader" : "SMOKE-WARN LunarStreakAurora missing (AdditiveGlow fallback)");
            log.AppendLine("SMOKE-INFO eclipse owned by ProgressiveVenuesEvolutionController (PIT-04 compose)");

            log.AppendLine($"SMOKE-SCORE {ok}/8");
            return ok;
        }

        private static int CaptureWonderViews(string outDir, StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.18f, 0.20f, 0.28f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.02f, 0.03f, 0.06f);
            RenderSettings.fogDensity = 0.012f;

            var keyGo = new GameObject("LunarKeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(38f, -25f, 0f);
            key.color = new Color(1f, 0.97f, 0.93f);
            key.intensity = 1.45f;
            key.shadows = LightShadows.Soft;

            string prefabRes = "AiBA/Venues/lunarCrater/lunarCrater_APlus";
            var prefab = Resources.Load<GameObject>(prefabRes);
            GameObject venueRoot;
            string loadPath;
            if (prefab != null)
            {
                venueRoot = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
                venueRoot.name = "lunarCrater_APlus_GRK09";
                loadPath = "APlus:" + prefabRes;
            }
            else
            {
                venueRoot = GameObject.CreatePrimitive(PrimitiveType.Plane);
                venueRoot.name = "lunarCrater_ProxyRegolith";
                venueRoot.transform.localScale = new Vector3(4f, 1f, 5f);
                var mat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"))
                {
                    color = new Color(0.44f, 0.45f, 0.47f)
                };
                venueRoot.GetComponent<MeshRenderer>().sharedMaterial = mat;
                loadPath = "proxy-plane";
                log.AppendLine("WARN lunarCrater APlus prefab missing, using proxy regolith");
            }

            // Dark vacuum backdrop sphere
            var sky = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sky.name = "GRK09_VacuumSkyProxy";
            sky.transform.localScale = Vector3.one * 420f;
            var skyCol = sky.GetComponent<Collider>();
            if (skyCol != null) UnityEngine.Object.DestroyImmediate(skyCol);
            var skyMat = new Material(Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default"))
            {
                color = new Color(0.01f, 0.015f, 0.03f)
            };
            var skyMr = sky.GetComponent<MeshRenderer>();
            skyMr.sharedMaterial = skyMat;
            skyMr.shadowCastingMode = ShadowCastingMode.Off;

            var host = new GameObject("GRK09_VerifyHost");
            var ctrl = UnityEngine.Object.FindFirstObjectByType<LunarCraterWonderController>();
            if (ctrl == null) ctrl = host.AddComponent<LunarCraterWonderController>();
            ctrl.RequestRebuild();
            ctrl.ForceActivateForVerify(host.transform);

            // Optional GRK-03 compose for eclipse read (do not invent second controller)
            var progressive = host.AddComponent<ProgressiveVenuesEvolutionController>();
            progressive.AttachToVenue(VenuePresetKind.LunarCrater, host);
            progressive.SetShotProgress(0.70f);
            progressive.SnapToProgress();
            progressive.StepTime(0.05f);
            log.AppendLine($"COMPOSE GRK-03 eclipseAmount={progressive.EclipseAmount:F3} (reuse, not dual controller)");

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.03f, 0.06f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 250f;
            cam.fieldOfView = 66f;

            var grade = camGo.AddComponent<AiBAFilmicGrade>();
            grade.ApplyVenuePreset("lunarCrater");

            log.AppendLine(
                $"CAPTURE lunar load={loadPath} hare={ctrl.HasHare} earth={ctrl.HasEarthrise} " +
                $"ambient={ctrl.HasAmbientDust} burst={ctrl.HasBurstDust} aurora={ctrl.AuroraCurtainCount} " +
                $"state={ctrl.HareStateName} streak={ctrl.CurrentStreak}");

            int frames = 0;

            // 00 — earthrise establishing (look up sky)
            cam.fieldOfView = 58f;
            cam.transform.position = new Vector3(0.4f, 1.35f, 2.8f);
            cam.transform.LookAt(new Vector3(-12f, 16f, -70f), Vector3.up);
            Pump(ctrl, 0.6f);
            SafeRender(cam, 720, 1280, Path.Combine(outDir, "lunar-00-earthrise.png"));
            frames++;
            log.AppendLine("FRAME 00 earthrise");

            // 01 — jade hare three-quarter on surface (pull back so proxy silhouette reads)
            InviteAndSettle(ctrl, log);
            Vector3 harePos = ctrl.HareWorldPosition;
            cam.fieldOfView = 42f;
            cam.transform.position = harePos + new Vector3(-2.4f, 1.05f, 3.2f);
            cam.transform.LookAt(harePos + new Vector3(0f, 0.45f, 0f), Vector3.up);
            Pump(ctrl, 0.5f);
            SafeRender(cam, 720, 1280, Path.Combine(outDir, "lunar-01-jade-hare.png"));
            frames++;
            log.AppendLine($"FRAME 01 jade-hare state={ctrl.HareStateName} hops={ctrl.HareHops} pos={harePos}");

            // 02 — dust burst at hare feet / court (side-low so particles silhouette against sky)
            ctrl.TriggerDustBurst(harePos + Vector3.up * 0.02f, 1.0f);
            Pump(ctrl, 0.45f);
            cam.fieldOfView = 50f;
            cam.transform.position = harePos + new Vector3(-2.8f, 0.55f, 2.2f);
            cam.transform.LookAt(harePos + new Vector3(0.2f, 0.35f, 0f), Vector3.up);
            SafeRender(cam, 720, 1280, Path.Combine(outDir, "lunar-02-dust-burst.png"));
            frames++;
            log.AppendLine("FRAME 02 dust-burst (1/6G)");

            // 03 — high streak aurora curtains
            ctrl.SetStreak(8);
            Pump(ctrl, 1.2f);
            cam.fieldOfView = 62f;
            cam.transform.position = new Vector3(1.2f, 2.2f, 3.5f);
            cam.transform.LookAt(new Vector3(4f, 24f, -65f), Vector3.up);
            SafeRender(cam, 720, 1280, Path.Combine(outDir, "lunar-03-streak-aurora.png"));
            frames++;
            log.AppendLine($"FRAME 03 streak-aurora strength={ctrl.AuroraStrength:F2}");

            // 04 — eclipse compose wide (GRK-03 deepening + our earth/hare)
            progressive.SetShotProgress(0.85f);
            progressive.SnapToProgress();
            progressive.StepTime(0.05f);
            Pump(ctrl, 0.4f);
            cam.fieldOfView = 68f;
            cam.transform.position = new Vector3(0f, 1.1f, 4.2f);
            cam.transform.LookAt(new Vector3(0f, 8f, -40f), Vector3.up);
            SafeRender(cam, 720, 1280, Path.Combine(outDir, "lunar-04-eclipse-compose.png"));
            frames++;
            log.AppendLine($"FRAME 04 eclipse-compose eclipseRead={ctrl.EclipseRead:F3} grk03={progressive.EclipseAmount:F3}");

            // 05 — hare mid-hop if possible
            ForceHopFrame(ctrl);
            Pump(ctrl, 0.25f);
            harePos = ctrl.HareWorldPosition;
            cam.fieldOfView = 44f;
            cam.transform.position = harePos + new Vector3(2.6f, 1.1f, 2.8f);
            cam.transform.LookAt(harePos + new Vector3(0f, 0.5f, 0f), Vector3.up);
            SafeRender(cam, 720, 1280, Path.Combine(outDir, "lunar-05-hare-hop.png"));
            frames++;
            log.AppendLine($"FRAME 05 hare-hop state={ctrl.HareStateName} hops={ctrl.HareHops}");

            return frames;
        }

        private static void InviteAndSettle(LunarCraterWonderController ctrl, StringBuilder log)
        {
            ctrl.InviteHareNow();
            for (int i = 0; i < 50; i++) ctrl.StepTime(0.04f);
            log.AppendLine($"HARE settle state={ctrl.HareStateName} hops={ctrl.HareHops}");
        }

        private static void ForceHopFrame(LunarCraterWonderController ctrl)
        {
            // Drive listen→bound by stepping until Bound or timeout
            ctrl.InviteHareNow();
            for (int i = 0; i < 120; i++)
            {
                ctrl.StepTime(0.05f);
                if (ctrl.HareStateName == "Bound") break;
            }
            // Advance mid-hop
            for (int i = 0; i < 8; i++) ctrl.StepTime(0.04f);
        }

        private static void Pump(LunarCraterWonderController ctrl, float seconds)
        {
            if (ctrl == null) return;
            float left = seconds;
            while (left > 0f)
            {
                float dt = Mathf.Min(0.05f, left);
                ctrl.StepTime(dt);
                left -= dt;
            }
            var ambient = GameObject.Find("GRK09_LunarElectrostaticDust");
            if (ambient != null)
            {
                var ps = ambient.GetComponent<ParticleSystem>();
                if (ps != null) ps.Simulate(seconds, true, false, true);
            }
            var burst = GameObject.Find("GRK09_LunarDustBurst");
            if (burst != null)
            {
                var ps = burst.GetComponent<ParticleSystem>();
                if (ps != null) ps.Simulate(Mathf.Max(0.2f, seconds * 0.5f), true, false, true);
            }
        }

        private static int CopyWebStills(string outDir, StringBuilder log)
        {
            int n = 0;
            var pairs = new (string src, string dst)[]
            {
                (Path.Combine(RepoRoot, "artifacts/web-vs-unity/web_lunarcrater.png"), "web-lunarcrater.png"),
                (Path.Combine(RepoRoot, "artifacts/web-vs-unity/unity_lunarcrater_side.png"), "unity-prev-lunarcrater-side.png"),
                (Path.Combine(RepoRoot, "artifacts/grk-03/lunarCrater-01-start.png"), "grk03-lunar-start.png"),
                (Path.Combine(RepoRoot, "artifacts/grk-03/lunarCrater-02-progressed.png"), "grk03-lunar-eclipse.png"),
            };
            foreach (var (src, dstName) in pairs)
            {
                if (!File.Exists(src))
                {
                    log.AppendLine($"WEB-MISS {dstName} (src absent; no live Web capture this turn)");
                    continue;
                }
                File.Copy(src, Path.Combine(outDir, dstName), overwrite: true);
                n++;
                log.AppendLine($"WEB-OK copied {Path.GetFileName(src)} → {dstName}");
            }
            return n;
        }

        private static void SafeRender(Camera cam, int w, int h, string path)
        {
            // PIT-07: Camera.Render must NOT run under -nographics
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

        private static void WriteReport(string outDir, string status, string logBody, int smokeOk, int shotOk, int webCopied)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# GRK-09 Lunar Crater Wonder Verify");
            sb.AppendLine();
            sb.AppendLine($"- status: **{status}**");
            sb.AppendLine($"- time: {DateTime.Now:yyyy-MM-dd HH:mm:ss} Asia/Shanghai");
            sb.AppendLine($"- smoke: {smokeOk}/8");
            sb.AppendLine($"- wonder frames: {shotOk}");
            sb.AppendLine($"- web/prev stills copied: {webCopied}");
            sb.AppendLine("- exclusive: `LunarCraterWonderController.cs` + `LunarStreakAurora.shader`");
            sb.AppendLine("- eclipse: reused `ProgressiveVenuesEvolutionController` (PIT-04, no second eclipse controller)");
            sb.AppendLine("- residual: hare is procedural capsule proxy (~0.68 m), not Web jade-rabbit.glb loft mesh");
            sb.AppendLine();
            sb.AppendLine("## Log");
            sb.AppendLine("```");
            sb.AppendLine(logBody);
            sb.AppendLine("```");
            File.WriteAllText(Path.Combine(outDir, "grk-09-verify.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
