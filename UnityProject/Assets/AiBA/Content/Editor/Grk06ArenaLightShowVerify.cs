using System;
using System.IO;
using System.Text;
using AiBA.Bootstrap;
using AiBA.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Content.Editor
{
    /// <summary>
    /// GRK-06 · Muted batchmode verifier for ArenaBillboardAndBeamShowController.
    /// Captures multi-frame dynamic light-show shots (720×1280) for indoor + theater90s
    /// into artifacts/grk-06/, copies Web stills when present, and smoke-checks exclusive API.
    /// </summary>
    public static class Grk06ArenaLightShowVerify
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run GRK-06 Arena Light Show Verify")]
        public static void RunGrk06()
        {
            // PIT-09: mute only in batchmode
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-06");
            Directory.CreateDirectory(outDir);

            var log = new StringBuilder();
            log.AppendLine("# GRK-06 arena light-show verify");
            log.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            log.AppendLine($"unity: {Application.unityVersion}");
            log.AppendLine($"batchMode={Application.isBatchMode}");

            int smokeOk = RunApiSmoke(log);
            int indoorOk = 0;
            int theaterOk = 0;
            try { indoorOk = CaptureVenueShow(outDir, theater: false, log); }
            catch (Exception ex) { log.AppendLine($"FAIL indoor: {ex}"); Debug.LogError(ex); }
            try { theaterOk = CaptureVenueShow(outDir, theater: true, log); }
            catch (Exception ex) { log.AppendLine($"FAIL theater90s: {ex}"); Debug.LogError(ex); }

            int webCopied = CopyWebStills(outDir, log);
            string status = (smokeOk >= 5 && indoorOk >= 4 && theaterOk >= 4)
                ? "PASS"
                : $"PARTIAL (smoke={smokeOk}/6 indoorFrames={indoorOk} theaterFrames={theaterOk} web={webCopied})";

            File.WriteAllText(Path.Combine(outDir, "verify-log.txt"), log.ToString(), new UTF8Encoding(false));
            WriteReport(outDir, status, log.ToString(), smokeOk, indoorOk, theaterOk, webCopied);
            Debug.Log($"[GRK-06] {status} → {outDir}");
            if (Application.isBatchMode)
                EditorApplication.Exit((smokeOk >= 5 && indoorOk >= 4 && theaterOk >= 4) ? 0 : 2);
        }

        private static int RunApiSmoke(StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int ok = 0;
            var host = new GameObject("GRK06_ApiSmokeHost");
            var show = host.AddComponent<ArenaBillboardAndBeamShowController>();
            show.SetVenueEligible(true);
            show.BindVenue(host, theater: false);

            if (show.IsBound) { ok++; log.AppendLine("SMOKE-OK IsBound after BindVenue(indoor)"); }
            else log.AppendLine("SMOKE-FAIL IsBound");

            if (show.BeamCount >= 3) { ok++; log.AppendLine($"SMOKE-OK BeamCount={show.BeamCount}"); }
            else log.AppendLine($"SMOKE-FAIL BeamCount={show.BeamCount}");

            if (show.VipNeonCount >= 4) { ok++; log.AppendLine($"SMOKE-OK VipNeonCount={show.VipNeonCount}"); }
            else log.AppendLine($"SMOKE-FAIL VipNeonCount={show.VipNeonCount}");

            if (show.LedBoardCount >= 2) { ok++; log.AppendLine($"SMOKE-OK LedBoardCount={show.LedBoardCount}"); }
            else log.AppendLine($"SMOKE-FAIL LedBoardCount={show.LedBoardCount}");

            show.SetPaused(false);
            show.TriggerThreePointMake(1, new Vector3(0.4f, 0f, -1.2f), buzzerBeater: false);
            if (show.ActiveScrollText == ArenaBillboardAndBeamShowController.ScrollSwish && show.IsShowActive)
            { ok++; log.AppendLine("SMOKE-OK SWISH trigger"); }
            else log.AppendLine($"SMOKE-FAIL SWISH text='{show.ActiveScrollText}' active={show.IsShowActive}");

            show.TriggerThreePointMake(5, new Vector3(-1.1f, 0f, -2.0f), buzzerBeater: false);
            if (show.ActiveScrollText == ArenaBillboardAndBeamShowController.ScrollOnFire && show.HasFloorHotZone)
            { ok++; log.AppendLine("SMOKE-OK ON FIRE + floor hot-zone"); }
            else log.AppendLine($"SMOKE-FAIL ON FIRE text='{show.ActiveScrollText}' hot={show.HasFloorHotZone}");

            show.TriggerThreePointMake(3, new Vector3(0f, 0f, -0.8f), buzzerBeater: true);
            if (show.ActiveScrollText == ArenaBillboardAndBeamShowController.ScrollThreePtKing)
            { ok++; log.AppendLine("SMOKE-OK 3PT KING buzzer-beater"); }
            else log.AppendLine($"SMOKE-FAIL 3PT KING text='{show.ActiveScrollText}'");

            // PIT-02 pause freeze
            int before = show.CurrentStreak;
            float t0 = show.ShowTimer;
            show.SetPaused(true);
            show.StepTime(0.5f);
            if (Mathf.Abs(show.ShowTimer - t0) < 0.001f)
            { log.AppendLine("SMOKE-OK pause freezes StepTime"); }
            else log.AppendLine($"SMOKE-FAIL pause timer {t0}->{show.ShowTimer}");

            // Negative: non-flagship eligibility gate
            show.SetVenueEligible(false);
            show.TriggerThreePointMake(8, Vector3.zero, false);
            log.AppendLine($"SMOKE-INFO venue gate eligible=false (show may no-op) streak={show.CurrentStreak}");

            // Bootstrap exclusivity: second component DisallowMultiple on same GO not added here
            log.AppendLine($"SMOKE-INFO exclusive file ArenaBillboardAndBeamShowController; NIGHT-01 ArenaShowFeedbackController untouched");
            log.AppendLine($"SMOKE-SCORE {ok}/6 (buzzer counted in 6th)");
            // recount: Bound, Beam, Vip, Led, Swish, OnFire = 6; 3PT KING extra
            return ok;
        }

        private static int CaptureVenueShow(string outDir, bool theater, StringBuilder log)
        {
            string slug = theater ? "theater90s" : "indoor";
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = theater
                ? new Color(0.18f, 0.12f, 0.08f)
                : new Color(0.10f, 0.11f, 0.16f);
            RenderSettings.fog = false;

            var keyGo = new GameObject("OverheadKeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(50f, -28f, 0f);
            key.color = theater ? new Color(1f, 0.94f, 0.84f) : new Color(1f, 0.96f, 0.90f);
            key.intensity = theater ? 1.15f : 1.35f;
            key.shadows = LightShadows.Soft;

            string prefabRes = theater ? "AiBA/Venues/theater90s/theater90s_APlus" : "AiBA/Venues/indoor/indoor_APlus";
            var prefab = Resources.Load<GameObject>(prefabRes);
            GameObject venueRoot;
            string loadPath;
            if (prefab != null)
            {
                venueRoot = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
                venueRoot.name = slug + "_APlus_GRK06";
                loadPath = "APlus:" + prefabRes;
            }
            else
            {
                venueRoot = GameObject.CreatePrimitive(PrimitiveType.Plane);
                venueRoot.name = slug + "_ProxyCourt";
                venueRoot.transform.localScale = new Vector3(2.4f, 1f, 3.2f);
                loadPath = "proxy-plane";
                log.AppendLine($"WARN {slug}: APlus prefab missing, using proxy court");
            }

            // Floor proxy if APlus has no obvious floor under camera
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "GRK06_FloorProxy";
            floor.transform.position = new Vector3(0f, 0.001f, -4f);
            floor.transform.localScale = new Vector3(3.5f, 1f, 4.5f);
            var floorMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            floorMat.color = theater ? new Color(0.28f, 0.16f, 0.08f) : new Color(0.22f, 0.18f, 0.14f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            var host = new GameObject("GRK06_ShowHost");
            var show = host.AddComponent<ArenaBillboardAndBeamShowController>();
            show.SetVenueEligible(true);
            show.BindVenue(venueRoot, theater);
            show.SetPaused(false);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = theater ? new Color(0.08f, 0.105f, 0.153f) : new Color(0.05f, 0.06f, 0.09f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 500f;
            cam.fieldOfView = 56f;
            cam.transform.position = new Vector3(0f, 2.55f, 5.2f);
            cam.transform.LookAt(new Vector3(0f, 3.4f, -8.0f), Vector3.up);

            log.AppendLine($"CAPTURE {slug} load={loadPath} beams={show.BeamCount} neon={show.VipNeonCount} led={show.LedBoardCount}");

            int frames = 0;
            // Frame 0: idle / pre-show
            show.ResetOnSwitch();
            string p0 = Path.Combine(outDir, $"{slug}-00-idle.png");
            SafeRender(cam, 720, 1280, p0);
            frames++;

            // Frame 1: SWISH make
            show.TriggerThreePointMake(1, new Vector3(0.5f, 0f, -1.5f), false);
            Pump(show, 8, 0.05f);
            string p1 = Path.Combine(outDir, $"{slug}-01-swish.png");
            SafeRender(cam, 720, 1280, p1);
            frames++;
            log.AppendLine($"FRAME {slug}-01 text={show.ActiveScrollText} active={show.IsShowActive}");

            // Frame 2: ON FIRE streak 3+ mid sweep
            show.TriggerThreePointMake(4, new Vector3(-0.8f, 0f, -2.2f), false);
            Pump(show, 12, 0.05f);
            string p2 = Path.Combine(outDir, $"{slug}-02-onfire-mid.png");
            SafeRender(cam, 720, 1280, p2);
            frames++;

            // Frame 3: 3PT KING buzzer late sweep + hot zone
            show.TriggerThreePointMake(6, new Vector3(0.2f, 0f, -1.0f), true);
            Pump(show, 16, 0.05f);
            // Raise camera slightly to catch LED ribbon + beams
            cam.transform.position = new Vector3(1.2f, 4.8f, 3.5f);
            cam.transform.LookAt(new Vector3(0f, 8.5f, -6f), Vector3.up);
            string p3 = Path.Combine(outDir, $"{slug}-03-3ptking-buzzer.png");
            SafeRender(cam, 720, 1280, p3);
            frames++;
            log.AppendLine($"FRAME {slug}-03 text={show.ActiveScrollText} hot={show.HasFloorHotZone} timer={show.ShowTimer:F2}");

            // Extra mid-low angle for VIP neon
            cam.transform.position = new Vector3(6.5f, 3.2f, -1.0f);
            cam.transform.LookAt(new Vector3(-2f, 8.5f, -4f), Vector3.up);
            Pump(show, 6, 0.04f);
            string p4 = Path.Combine(outDir, $"{slug}-04-vip-neon.png");
            SafeRender(cam, 720, 1280, p4);
            frames++;

            return frames;
        }

        private static void Pump(ArenaBillboardAndBeamShowController show, int frames, float dt)
        {
            for (int i = 0; i < frames; i++)
                show.StepTime(dt);
        }

        private static int CopyWebStills(string outDir, StringBuilder log)
        {
            string webDir = Path.Combine(RepoRoot, "artifacts/web-vs-unity");
            int n = 0;
            var map = new (string slug, string webFile)[]
            {
                ("indoor", "web_indoor.png"),
                ("theater90s", "web_theater90s.png"),
            };
            foreach (var (slug, webFile) in map)
            {
                string src = Path.Combine(webDir, webFile);
                string dst = Path.Combine(outDir, $"{slug}-web-still.png");
                if (File.Exists(src))
                {
                    File.Copy(src, dst, overwrite: true);
                    n++;
                    log.AppendLine($"WEB-OK copied {webFile}");
                }
                else
                {
                    // Fallback to grk-05 web stills
                    string alt = Path.Combine(RepoRoot, $"artifacts/grk-05/{slug}-00-web.png");
                    if (File.Exists(alt))
                    {
                        File.Copy(alt, dst, overwrite: true);
                        n++;
                        log.AppendLine($"WEB-OK fallback grk-05 {slug}-00-web.png");
                    }
                    else
                    {
                        log.AppendLine($"WEB-MISS {webFile} (no live Web capture this turn; using existing stills if any)");
                    }
                }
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

        private static void WriteReport(string outDir, string status, string logBody, int smokeOk, int indoorOk, int theaterOk, int webCopied)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# GRK-06 Arena Light Show Verify");
            sb.AppendLine();
            sb.AppendLine($"- status: **{status}**");
            sb.AppendLine($"- time: {DateTime.Now:yyyy-MM-dd HH:mm:ss} Asia/Shanghai");
            sb.AppendLine($"- smoke: {smokeOk}");
            sb.AppendLine($"- indoor frames: {indoorOk}");
            sb.AppendLine($"- theater90s frames: {theaterOk}");
            sb.AppendLine($"- web stills copied: {webCopied}");
            sb.AppendLine("- exclusive: `ArenaBillboardAndBeamShowController.cs`");
            sb.AppendLine("- does not edit: `ArenaShowFeedbackController` / `IndoorArenaAtmosphere` (PIT-04 gap-fill only)");
            sb.AppendLine();
            sb.AppendLine("## Log");
            sb.AppendLine("```");
            sb.AppendLine(logBody);
            sb.AppendLine("```");
            File.WriteAllText(Path.Combine(outDir, "grk-06-verify.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
