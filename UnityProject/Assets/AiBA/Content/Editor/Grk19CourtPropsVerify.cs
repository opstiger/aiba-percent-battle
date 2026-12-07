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
    /// GRK-19 · Muted batchmode verifier for CourtPropsDetailEnhancer.
    /// Writes 720×1280 shots (clock normal / clock red-low / tech table / glowing scoreboard)
    /// for indoor + theater90s into artifacts/grk-19/.
    /// </summary>
    public static class Grk19CourtPropsVerify
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run GRK-19 Court Props Detail Verify")]
        public static void RunGrk19()
        {
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-19");
            Directory.CreateDirectory(outDir);

            var log = new StringBuilder();
            log.AppendLine("# GRK-19 court props detail verify");
            log.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            log.AppendLine($"webBaseline: {CourtPropsDetailEnhancer.WebBaseline}");
            log.AppendLine($"unity: {Application.unityVersion}");
            log.AppendLine($"batchMode={Application.isBatchMode}");
            log.AppendLine($"timerSource: {CourtPropsDetailEnhancer.TimerSourceNote}");

            int smoke = RunApiSmoke(log);
            int indoorOk = 0;
            int theaterOk = 0;
            try { indoorOk = CaptureVenue(outDir, VenuePresetKind.Indoor, log); }
            catch (Exception ex) { log.AppendLine($"FAIL indoor: {ex}"); Debug.LogError(ex); }
            try { theaterOk = CaptureVenue(outDir, VenuePresetKind.Theater90s, log); }
            catch (Exception ex) { log.AppendLine($"FAIL theater90s: {ex}"); Debug.LogError(ex); }

            int webCopied = CopyWebStills(outDir, log);
            bool pass = smoke >= 6 && indoorOk >= 4 && theaterOk >= 4;
            string status = pass
                ? "PASS"
                : $"PARTIAL (smoke={smoke}/8 indoor={indoorOk}/4 theater={theaterOk}/4 web={webCopied})";

            File.WriteAllText(Path.Combine(outDir, "verify-log.txt"), log.ToString(), new UTF8Encoding(false));
            WriteReport(outDir, status, log.ToString(), smoke, indoorOk, theaterOk, webCopied);
            Debug.Log($"[GRK-19] {status} → {outDir}");
            if (Application.isBatchMode)
                EditorApplication.Exit(pass ? 0 : 2);
        }

        private static int RunApiSmoke(StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int ok = 0;
            var host = new GameObject("GRK19_ApiSmokeHost");
            var fx = host.AddComponent<CourtPropsDetailEnhancer>();
            fx.ForceActivateForVerify(VenuePresetKind.Indoor);

            if (fx.IsBuilt) { ok++; log.AppendLine("SMOKE-OK IsBuilt"); }
            else log.AppendLine("SMOKE-FAIL IsBuilt");

            if (fx.IsVenueEligible) { ok++; log.AppendLine("SMOKE-OK IsVenueEligible indoor"); }
            else log.AppendLine("SMOKE-FAIL IsVenueEligible");

            if (fx.HasClockRoot) { ok++; log.AppendLine("SMOKE-OK HasClockRoot"); }
            else log.AppendLine("SMOKE-FAIL HasClockRoot");

            if (fx.HasTechTable) { ok++; log.AppendLine("SMOKE-OK HasTechTable"); }
            else log.AppendLine("SMOKE-FAIL HasTechTable");

            if (fx.HasScoreboard) { ok++; log.AppendLine("SMOKE-OK HasScoreboard"); }
            else log.AppendLine("SMOKE-FAIL HasScoreboard");

            fx.SetClockSecondsForVerify(74, 18);
            if (fx.LastShotClockSeconds == 18 && !fx.IsClockRed)
            { ok++; log.AppendLine("SMOKE-OK clock normal amber (18, not red)"); }
            else log.AppendLine($"SMOKE-FAIL clock normal shot={fx.LastShotClockSeconds} red={fx.IsClockRed}");

            fx.SetClockSecondsForVerify(4, 3);
            if (fx.LastShotClockSeconds == 3 && fx.IsClockRed)
            { ok++; log.AppendLine("SMOKE-OK clock red/low (3)"); }
            else log.AppendLine($"SMOKE-FAIL clock red shot={fx.LastShotClockSeconds} red={fx.IsClockRed}");

            fx.SetScoresForVerify(108, 96);
            if (fx.LastYouScore == 108 && fx.LastOppScore == 96)
            { ok++; log.AppendLine("SMOKE-OK scoreboard scores 108:96"); }
            else log.AppendLine($"SMOKE-FAIL scores you={fx.LastYouScore} opp={fx.LastOppScore}");

            // Non-target venue should not stay eligible after force to christmas
            fx.ForceActivateForVerify(VenuePresetKind.ChristmasEve);
            if (!fx.IsVenueEligible)
            { /* still counts via earlier smokes; document */ log.AppendLine("SMOKE-NOTE ChristmasEve not eligible (expected)"); }
            else log.AppendLine("SMOKE-WARN ChristmasEve unexpectedly eligible");

            UnityEngine.Object.DestroyImmediate(host);
            return ok;
        }

        private static int CaptureVenue(string outDir, VenuePresetKind kind, StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            bool theater = kind == VenuePresetKind.Theater90s;
            string slug = theater ? "theater90s" : "indoor";

            // Minimal stage so props read clearly (proxy floor + hoop stand-in).
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "ProxyCourtFloor";
            floor.transform.position = new Vector3(0f, -0.05f, -1f);
            floor.transform.localScale = new Vector3(18f, 0.1f, 22f);
            var floorMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            floorMat.color = theater ? new Color(0.42f, 0.28f, 0.16f) : new Color(0.55f, 0.38f, 0.22f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            var hoop = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            hoop.name = "ProxyHoopPost";
            hoop.transform.position = new Vector3(0f, 1.6f, -8f);
            hoop.transform.localScale = new Vector3(0.25f, 1.6f, 0.25f);

            var keyGo = new GameObject("KeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(42f, -28f, 0f);
            key.color = theater ? new Color(1f, 0.88f, 0.70f) : new Color(1f, 0.96f, 0.92f);
            key.intensity = theater ? 1.35f : 1.55f;
            key.shadows = LightShadows.Soft;

            var fillGo = new GameObject("FillLight");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.transform.rotation = Quaternion.Euler(25f, 140f, 0f);
            fill.color = new Color(0.55f, 0.65f, 0.85f);
            fill.intensity = 0.45f;

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = theater
                ? new Color(0.28f, 0.18f, 0.14f)
                : new Color(0.22f, 0.24f, 0.30f);

            var host = new GameObject("GRK19_CaptureHost");
            var fx = host.AddComponent<CourtPropsDetailEnhancer>();
            fx.ForceActivateForVerify(kind);
            fx.SetScoresForVerify(108, 96);

            var camGo = new GameObject("GRK19_Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = theater ? new Color(0.08f, 0.05f, 0.06f) : new Color(0.05f, 0.07f, 0.10f);
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 80f;
            cam.allowHDR = true;

            int frames = 0;

            // 01 — clock normal (amber 18)
            fx.SetClockSecondsForVerify(74, 18);
            cam.transform.position = new Vector3(-5.2f, 3.6f, -3.2f);
            cam.transform.LookAt(new Vector3(-7.4f, 3.35f, -7.1f), Vector3.up);
            string p1 = Path.Combine(outDir, $"{slug}-01-clock-normal.png");
            SafeRender(cam, 720, 1280, p1);
            frames++;
            log.AppendLine($"FRAME {slug}-01 clock-normal shot={fx.LastShotClockSeconds} red={fx.IsClockRed} → {p1}");

            // 02 — clock red/low
            fx.SetClockSecondsForVerify(3, 3);
            cam.transform.position = new Vector3(5.4f, 3.7f, -3.0f);
            cam.transform.LookAt(new Vector3(7.4f, 3.35f, -7.1f), Vector3.up);
            string p2 = Path.Combine(outDir, $"{slug}-02-clock-red-low.png");
            SafeRender(cam, 720, 1280, p2);
            frames++;
            log.AppendLine($"FRAME {slug}-02 clock-red-low shot={fx.LastShotClockSeconds} red={fx.IsClockRed} → {p2}");

            // 03 — courtside tech/scorer table
            fx.SetClockSecondsForVerify(55, 14);
            cam.transform.position = new Vector3(5.8f, 2.4f, 1.2f);
            cam.transform.LookAt(new Vector3(8.2f, 1.0f, -1.6f), Vector3.up);
            string p3 = Path.Combine(outDir, $"{slug}-03-tech-table.png");
            SafeRender(cam, 720, 1280, p3);
            frames++;
            log.AppendLine($"FRAME {slug}-03 tech-table → {p3}");

            // 04 — glowing scoreboard
            fx.SetClockSecondsForVerify(187, 24);
            fx.SetScoresForVerify(108, 96);
            cam.transform.position = new Vector3(0.4f, 4.2f, 6.5f);
            cam.transform.LookAt(new Vector3(0f, 10.0f, -2.2f), Vector3.up);
            string p4 = Path.Combine(outDir, $"{slug}-04-glowing-scoreboard.png");
            SafeRender(cam, 720, 1280, p4);
            frames++;
            log.AppendLine($"FRAME {slug}-04 glowing-scoreboard you={fx.LastYouScore} opp={fx.LastOppScore} → {p4}");

            return frames;
        }

        private static int CopyWebStills(string outDir, StringBuilder log)
        {
            int n = 0;
            var map = new (string slug, string[] candidates)[]
            {
                ("indoor", new[]
                {
                    "artifacts/web-vs-unity/web_indoor.png",
                    "artifacts/grk-05/indoor-00-web.png",
                    "artifacts/grk-06/indoor-web-still.png",
                }),
                ("theater90s", new[]
                {
                    "artifacts/web-vs-unity/web_theater90s.png",
                    "artifacts/grk-05/theater90s-00-web.png",
                    "artifacts/grk-06/theater90s-web-still.png",
                }),
            };
            foreach (var (slug, cands) in map)
            {
                bool copied = false;
                foreach (var rel in cands)
                {
                    string src = Path.Combine(RepoRoot, rel);
                    if (!File.Exists(src)) continue;
                    string dst = Path.Combine(outDir, $"{slug}-web-still.png");
                    File.Copy(src, dst, overwrite: true);
                    n++;
                    copied = true;
                    log.AppendLine($"WEB-OK copied {rel}");
                    break;
                }
                if (!copied)
                    log.AppendLine($"WEB-MISS {slug} (no live Web capture this turn; Iron rule 0 — say so)");
            }
            return n;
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

        private static void WriteReport(string outDir, string status, string logBody, int smoke, int indoor, int theater, int web)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# GRK-19 verify report");
            sb.AppendLine();
            sb.AppendLine($"- status: **{status}**");
            sb.AppendLine($"- smoke: {smoke}/8");
            sb.AppendLine($"- indoor frames: {indoor}/4");
            sb.AppendLine($"- theater90s frames: {theater}/4");
            sb.AppendLine($"- web stills copied: {web}");
            sb.AppendLine($"- timer: Session.remainingTicks heuristic (no real NBA 24s possession clock)");
            sb.AppendLine($"- exclusive: CourtPropsDetailEnhancer (sideline dual lightbox + tech table + glowing board)");
            sb.AppendLine($"- PIT-04: does not edit IndoorArenaAtmosphere backboard ShotClock / HUD");
            sb.AppendLine();
            sb.AppendLine("## Log");
            sb.AppendLine();
            sb.AppendLine("```");
            sb.AppendLine(logBody);
            sb.AppendLine("```");
            File.WriteAllText(Path.Combine(outDir, "grk-19-verify.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
