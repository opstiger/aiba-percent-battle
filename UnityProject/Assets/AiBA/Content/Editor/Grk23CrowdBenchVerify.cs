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
    /// GRK-23 · Verifier for CourtsideCrowdBenchEnhancer.
    /// Writes 720×1280 courtside close-ups: idle vs made-shot (stand/towel/clap)
    /// for indoor + theater90s into artifacts/grk-23/.
    /// Capture path must NOT use -nographics (PIT-07). Batchmode mute only (PIT-09).
    /// </summary>
    public static class Grk23CrowdBenchVerify
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run GRK-23 Crowd Bench Verify")]
        public static void RunGrk23()
        {
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-23");
            Directory.CreateDirectory(outDir);

            var log = new StringBuilder();
            log.AppendLine("# GRK-23 courtside crowd + bench verify");
            log.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            log.AppendLine($"webBaseline: {CourtsideCrowdBenchEnhancer.WebBaseline}");
            log.AppendLine($"unity: {Application.unityVersion}");
            log.AppendLine($"batchMode={Application.isBatchMode}");
            log.AppendLine("compose: exclusive GRK-23 overlay; does not rewrite AGY VenueCrowdReactionController / IndoorArenaAtmosphere meshes");

            int smoke = RunApiSmoke(log);
            int indoorOk = 0;
            int theaterOk = 0;
            try { indoorOk = CaptureVenue(outDir, VenuePresetKind.Indoor, log); }
            catch (Exception ex) { log.AppendLine($"FAIL indoor: {ex}"); Debug.LogError(ex); }
            try { theaterOk = CaptureVenue(outDir, VenuePresetKind.Theater90s, log); }
            catch (Exception ex) { log.AppendLine($"FAIL theater90s: {ex}"); Debug.LogError(ex); }

            int webCopied = CopyWebStills(outDir, log);
            bool pass = smoke >= 6 && indoorOk >= 2 && theaterOk >= 2;
            string status = pass
                ? "PASS"
                : $"PARTIAL (smoke={smoke}/8 indoor={indoorOk}/2 theater={theaterOk}/2 web={webCopied})";

            File.WriteAllText(Path.Combine(outDir, "verify-log.txt"), log.ToString(), new UTF8Encoding(false));
            WriteReport(outDir, status, log.ToString(), smoke, indoorOk, theaterOk, webCopied);
            Debug.Log($"[GRK-23] {status} → {outDir}");
            if (Application.isBatchMode)
                EditorApplication.Exit(pass ? 0 : 2);
        }

        private static int RunApiSmoke(StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int ok = 0;
            var host = new GameObject("GRK23_ApiSmokeHost");
            var fx = host.AddComponent<CourtsideCrowdBenchEnhancer>();
            fx.ForceActivateForVerify(VenuePresetKind.Indoor);

            if (fx.IsBuilt) { ok++; log.AppendLine("SMOKE-OK IsBuilt"); }
            else log.AppendLine("SMOKE-FAIL IsBuilt");

            if (fx.IsVenueEligible) { ok++; log.AppendLine("SMOKE-OK IsVenueEligible indoor"); }
            else log.AppendLine("SMOKE-FAIL IsVenueEligible");

            if (fx.FrontRowCount >= 8) { ok++; log.AppendLine($"SMOKE-OK FrontRowCount={fx.FrontRowCount}"); }
            else log.AppendLine($"SMOKE-FAIL FrontRowCount={fx.FrontRowCount}");

            if (fx.BenchCount >= 4) { ok++; log.AppendLine($"SMOKE-OK BenchCount={fx.BenchCount}"); }
            else log.AppendLine($"SMOKE-FAIL BenchCount={fx.BenchCount}");

            fx.TriggerMakeForVerify(3, true);
            fx.StepForVerify(0.45f);
            if (fx.IsReacting) { ok++; log.AppendLine($"SMOKE-OK IsReacting phase={fx.CurrentPhase}"); }
            else log.AppendLine("SMOKE-FAIL IsReacting");

            if (fx.PeakStandMeters > 0.05f) { ok++; log.AppendLine($"SMOKE-OK PeakStandMeters={fx.PeakStandMeters:F3}"); }
            else log.AppendLine($"SMOKE-FAIL PeakStandMeters={fx.PeakStandMeters:F3}");

            fx.SetPaused(true);
            float peakBefore = fx.PeakStandMeters;
            Vector3 sampleBefore = SampleFirstRoot(fx);
            fx.StepForVerify(0.5f);
            Vector3 sampleAfter = SampleFirstRoot(fx);
            float driftMm = Vector3.Distance(sampleBefore, sampleAfter) * 1000f;
            if (driftMm < 0.05f) { ok++; log.AppendLine($"SMOKE-OK pause freeze drift={driftMm:F3}mm (peak stayed {peakBefore:F3})"); }
            else log.AppendLine($"SMOKE-FAIL pause drift={driftMm:F3}mm");

            fx.ForceActivateForVerify(VenuePresetKind.ChristmasEve);
            if (!fx.IsVenueEligible) { ok++; log.AppendLine("SMOKE-OK ChristmasEve not eligible"); }
            else log.AppendLine("SMOKE-FAIL ChristmasEve unexpectedly eligible");

            UnityEngine.Object.DestroyImmediate(host);
            return ok;
        }

        private static Vector3 SampleFirstRoot(CourtsideCrowdBenchEnhancer fx)
        {
            if (fx.FxRoot == null) return Vector3.zero;
            foreach (Transform t in fx.FxRoot.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("FrontFan_", StringComparison.Ordinal) ||
                    t.name.StartsWith("BenchPlayer_", StringComparison.Ordinal))
                    return t.position;
            }
            return Vector3.zero;
        }

        private static int CaptureVenue(string outDir, VenuePresetKind kind, StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            bool theater = kind == VenuePresetKind.Theater90s;
            string slug = theater ? "theater90s" : "indoor";

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "ProxyCourtFloor";
            floor.transform.position = new Vector3(0f, -0.05f, -1f);
            floor.transform.localScale = new Vector3(18f, 0.1f, 22f);
            var floorMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            floorMat.color = theater ? new Color(0.42f, 0.28f, 0.16f) : new Color(0.55f, 0.38f, 0.22f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            // Sideline stripe for courtside depth cue
            var stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stripe.name = "ProxySideline";
            stripe.transform.position = new Vector3(-7.6f, 0.01f, -1f);
            stripe.transform.localScale = new Vector3(0.08f, 0.02f, 16f);
            var stripeMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            stripeMat.color = new Color(0.95f, 0.95f, 0.92f);
            stripe.GetComponent<MeshRenderer>().sharedMaterial = stripeMat;

            var keyGo = new GameObject("KeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(40f, -35f, 0f);
            key.color = theater ? new Color(1f, 0.86f, 0.68f) : new Color(1f, 0.96f, 0.92f);
            key.intensity = theater ? 1.30f : 1.50f;
            key.shadows = LightShadows.Soft;

            var fillGo = new GameObject("FillLight");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.transform.rotation = Quaternion.Euler(20f, 130f, 0f);
            fill.color = new Color(0.55f, 0.65f, 0.85f);
            fill.intensity = 0.48f;

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = theater
                ? new Color(0.30f, 0.18f, 0.14f)
                : new Color(0.22f, 0.24f, 0.30f);

            var host = new GameObject("GRK23_CaptureHost");
            var fx = host.AddComponent<CourtsideCrowdBenchEnhancer>();
            fx.ForceActivateForVerify(kind);
            fx.ResetOnSwitch();

            var camGo = new GameObject("GRK23_Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = theater ? new Color(0.08f, 0.05f, 0.06f) : new Color(0.05f, 0.07f, 0.10f);
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 60f;
            cam.allowHDR = true;

            // Courtside close-up on left front-row fans
            Bounds b = fx.ComputeActorsBounds();
            Vector3 look = new Vector3(-8.05f, 1.05f, -2.2f);
            if (b.size.sqrMagnitude > 0.01f)
                look = new Vector3(b.center.x, Mathf.Clamp(b.center.y + 0.15f, 0.7f, 1.6f), b.center.z);
            cam.transform.position = look + new Vector3(2.35f, 0.55f, 1.8f);
            cam.transform.LookAt(look + Vector3.up * 0.15f, Vector3.up);

            int frames = 0;

            // Idle
            for (int i = 0; i < 8; i++) fx.StepForVerify(1f / 30f);
            string pIdle = Path.Combine(outDir, $"{slug}-01-courtside-idle.png");
            SafeRender(cam, 720, 1280, pIdle);
            frames++;
            log.AppendLine($"FRAME {slug}-01 idle reacting={fx.IsReacting} actors={fx.ActorCount} → {pIdle}");

            // Made-shot peak (stand / towel / clap)
            fx.TriggerMakeForVerify(3, true);
            for (int i = 0; i < 16; i++) fx.StepForVerify(1f / 30f); // ~0.53s into cheer
            // Keep a readable courtside three-quarter; include raised arms + towels
            cam.transform.position = look + new Vector3(2.55f, 0.85f, 2.05f);
            cam.transform.LookAt(look + Vector3.up * (0.55f + Mathf.Min(0.25f, fx.PeakStandMeters)), Vector3.up);
            cam.fieldOfView = 46f;
            string pMake = Path.Combine(outDir, $"{slug}-02-courtside-make-cheer.png");
            SafeRender(cam, 720, 1280, pMake);
            frames++;
            log.AppendLine($"FRAME {slug}-02 make-cheer phase={fx.CurrentPhase} peakStand={fx.PeakStandMeters:F3}m energy={fx.ReactionEnergy:F2} → {pMake}");

            // Extra bench close-up for documentation
            cam.fieldOfView = 44f;
            cam.transform.position = new Vector3(6.55f, 1.35f, 0.85f);
            cam.transform.LookAt(new Vector3(8.45f, 1.15f + Mathf.Min(0.2f, fx.PeakStandMeters), -0.2f), Vector3.up);
            string pBench = Path.Combine(outDir, $"{slug}-03-bench-make-cheer.png");
            SafeRender(cam, 720, 1280, pBench);
            frames++;
            log.AppendLine($"FRAME {slug}-03 bench-cheer peakStand={fx.PeakStandMeters:F3}m → {pBench}");

            UnityEngine.Object.DestroyImmediate(host);
            UnityEngine.Object.DestroyImmediate(camGo);
            UnityEngine.Object.DestroyImmediate(keyGo);
            UnityEngine.Object.DestroyImmediate(fillGo);
            UnityEngine.Object.DestroyImmediate(floor);
            UnityEngine.Object.DestroyImmediate(stripe);
            UnityEngine.Object.DestroyImmediate(floorMat);
            UnityEngine.Object.DestroyImmediate(stripeMat);

            // Count required pair as 2; bench is bonus
            int required = 0;
            if (File.Exists(pIdle) && new FileInfo(pIdle).Length > 8_000) required++;
            if (File.Exists(pMake) && new FileInfo(pMake).Length > 8_000) required++;
            log.AppendLine($"CAPTURE {slug} required={required}/2 framesWritten={frames}");
            return required;
        }

        private static int CopyWebStills(string outDir, StringBuilder log)
        {
            int n = 0;
            string[] pairs =
            {
                "artifacts/web-vs-unity/web_indoor.png", "indoor-web-still.png",
                "artifacts/web-vs-unity/web_theater90s.png", "theater90s-web-still.png"
            };
            for (int i = 0; i + 1 < pairs.Length; i += 2)
            {
                string src = Path.Combine(RepoRoot, pairs[i]);
                string dst = Path.Combine(outDir, pairs[i + 1]);
                if (File.Exists(src))
                {
                    File.Copy(src, dst, true);
                    n++;
                    log.AppendLine($"WEB-STILL copied {pairs[i]} → {pairs[i + 1]}");
                }
                else log.AppendLine($"WEB-STILL missing {pairs[i]} (browser capture not re-run)");
            }
            return n;
        }

        private static void WriteReport(string outDir, string status, string logBody, int smoke, int indoorOk, int theaterOk, int webCopied)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# GRK-23 · 近景观众/替补席互动自检");
            sb.AppendLine();
            sb.AppendLine($"- **状态**：{status}");
            sb.AppendLine($"- **时间 (Asia/Shanghai)**：{DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            sb.AppendLine($"- **组件**：`CourtsideCrowdBenchEnhancer`（独占叠加，不改 AGY 观众网格）");
            sb.AppendLine($"- **Smoke**：{smoke}/8");
            sb.AppendLine($"- **indoor close-ups**：{indoorOk}/2");
            sb.AppendLine($"- **theater90s close-ups**：{theaterOk}/2");
            sb.AppendLine($"- **web stills**：{webCopied}");
            sb.AppendLine();
            sb.AppendLine("## Log");
            sb.AppendLine();
            sb.AppendLine("```");
            sb.AppendLine(logBody);
            sb.AppendLine("```");
            File.WriteAllText(Path.Combine(outDir, "grk-23-verify.md"), sb.ToString(), new UTF8Encoding(false));
        }

        private static void SafeRender(Camera cam, int w, int h, string path)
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
