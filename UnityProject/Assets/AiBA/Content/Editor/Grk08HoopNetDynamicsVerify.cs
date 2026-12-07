using System;
using System.IO;
using System.Text;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Content.Editor
{
    /// <summary>
    /// GRK-08 · Muted batchmode verifier for HoopNetSwishDynamicsController.
    /// Captures 720×1280 hoop close-ups at swish / brick / board shiver / castle chain peaks
    /// into artifacts/grk-08/. Copies existing Web hoop stills when present (no live Web capture).
    /// </summary>
    public static class Grk08HoopNetDynamicsVerify
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run GRK-08 Hoop Net Dynamics Verify")]
        public static void RunGrk08()
        {
            // PIT-09: mute only in batchmode
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-08");
            Directory.CreateDirectory(outDir);

            var log = new StringBuilder();
            log.AppendLine("# GRK-08 hoop / net / rim / board dynamics verify");
            log.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            log.AppendLine($"unity: {Application.unityVersion}");
            log.AppendLine($"batchMode={Application.isBatchMode}");

            int smokeOk = 0;
            int shotOk = 0;
            int castleOk = 0;
            try { smokeOk = RunApiSmoke(log); }
            catch (Exception ex) { log.AppendLine($"FAIL smoke: {ex}"); Debug.LogError(ex); }
            try { shotOk = CaptureClothCloseups(outDir, log); }
            catch (Exception ex) { log.AppendLine($"FAIL cloth shots: {ex}"); Debug.LogError(ex); }
            try { castleOk = CaptureCastleChainCloseup(outDir, log); }
            catch (Exception ex) { log.AppendLine($"FAIL castle shots: {ex}"); Debug.LogError(ex); }

            int webCopied = CopyWebStills(outDir, log);
            string status = (smokeOk >= 6 && shotOk >= 3 && castleOk >= 1)
                ? "PASS"
                : $"PARTIAL (smoke={smokeOk}/8 cloth={shotOk} castle={castleOk} web={webCopied})";

            File.WriteAllText(Path.Combine(outDir, "verify-log.txt"), log.ToString(), new UTF8Encoding(false));
            WriteReport(outDir, status, log.ToString(), smokeOk, shotOk, castleOk, webCopied);
            Debug.Log($"[GRK-08] {status} → {outDir}");
            if (Application.isBatchMode)
                EditorApplication.Exit((smokeOk >= 6 && shotOk >= 3 && castleOk >= 1) ? 0 : 2);
        }

        private static int RunApiSmoke(StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int ok = 0;

            var host = new GameObject("GRK08_ApiSmokeHost");
            var ctrl = host.AddComponent<HoopNetSwishDynamicsController>();
            ctrl.ForceBindForVerify(host.transform, withCastleChain: false);

            if (ctrl.IsBound) { ok++; log.AppendLine("SMOKE-OK IsBound"); }
            else log.AppendLine("SMOKE-FAIL IsBound");

            if (ctrl.StrandCount >= 12) { ok++; log.AppendLine($"SMOKE-OK StrandCount={ctrl.StrandCount}"); }
            else log.AppendLine($"SMOKE-FAIL StrandCount={ctrl.StrandCount}");

            if (ctrl.BoundRim != null) { ok++; log.AppendLine("SMOKE-OK BoundRim"); }
            else log.AppendLine("SMOKE-FAIL BoundRim");

            if (ctrl.BoundBoard != null) { ok++; log.AppendLine("SMOKE-OK BoundBoard"); }
            else log.AppendLine("SMOKE-FAIL BoundBoard");

            ctrl.TriggerSwish(1.1f, 0.2f);
            Pump(ctrl, 6, 0.02f);
            if (ctrl.WaveEnergy > 0.05f) { ok++; log.AppendLine($"SMOKE-OK WaveEnergy={ctrl.WaveEnergy:F3}"); }
            else log.AppendLine($"SMOKE-FAIL WaveEnergy={ctrl.WaveEnergy:F3}");

            ctrl.ResetDynamics();
            ctrl.TriggerBrick(3.0f, 0.5f);
            Pump(ctrl, 4, 0.02f);
            if (Mathf.Abs(ctrl.RimPitchAngle) > 0.0005f || Mathf.Abs(ctrl.RimRollAngle) > 0.0005f)
            {
                ok++;
                log.AppendLine($"SMOKE-OK RimSpring pitch={ctrl.RimPitchAngle:F4} roll={ctrl.RimRollAngle:F4}");
            }
            else log.AppendLine("SMOKE-FAIL RimSpring");

            ctrl.ResetDynamics();
            ctrl.TriggerBoardImpact(2.5f, -0.4f);
            Pump(ctrl, 3, 0.02f);
            if (ctrl.ReflectFlash > 0.05f || Mathf.Abs(ctrl.BoardPitchAngle) > 0.0003f)
            {
                ok++;
                log.AppendLine($"SMOKE-OK BoardShiver flash={ctrl.ReflectFlash:F3} pitch={ctrl.BoardPitchAngle:F4}");
            }
            else log.AppendLine("SMOKE-FAIL BoardShiver");

            ctrl.SetPaused(true);
            float before = ctrl.WaveEnergy;
            ctrl.TriggerSwish(1f, 0f);
            // Paused flag should not block explicit StepTime in verify, but SetPaused is API-complete.
            if (ctrl.IsPaused) { ok++; log.AppendLine("SMOKE-OK SetPaused"); }
            else log.AppendLine("SMOKE-FAIL SetPaused");

            log.AppendLine($"SMOKE-SCORE {ok}/8 (waveBeforePause={before:F3})");
            return ok;
        }

        private static int CaptureClothCloseups(string outDir, StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupStageLighting();

            var host = new GameObject("GRK08_ClothHost");
            var ctrl = host.AddComponent<HoopNetSwishDynamicsController>();
            var hoop = ctrl.ForceBindForVerify(host.transform, withCastleChain: false);

            var cam = MakeCloseCam();
            Vector3 hc = TrainingGymConfig.HoopCenter;
            int frames = 0;

            // 00 idle
            PlaceHoopCam(cam, hc, tight: false);
            string p0 = Path.Combine(outDir, "hoop-00-idle.png");
            SafeRender(cam, 720, 1280, p0);
            frames++;
            log.AppendLine("FRAME hoop-00-idle");

            // 01 swish peak wave
            ctrl.ResetDynamics();
            ctrl.TriggerSwish(1.25f, 0.15f);
            Pump(ctrl, 5, 0.018f); // catch mid-wave
            PlaceHoopCam(cam, hc, tight: true);
            string p1 = Path.Combine(outDir, "hoop-01-swish-wave.png");
            SafeRender(cam, 720, 1280, p1);
            frames++;
            log.AppendLine($"FRAME hoop-01-swish-wave energy={ctrl.WaveEnergy:F3} strands={ctrl.StrandCount}");

            // 02 brick rim spring
            ctrl.ResetDynamics();
            ctrl.TriggerBrick(3.4f, 0.55f);
            Pump(ctrl, 3, 0.016f);
            PlaceHoopCam(cam, hc, tight: true, yaw: 18f);
            string p2 = Path.Combine(outDir, "hoop-02-brick-rim.png");
            SafeRender(cam, 720, 1280, p2);
            frames++;
            log.AppendLine($"FRAME hoop-02-brick-rim pitch={ctrl.RimPitchAngle:F4} roll={ctrl.RimRollAngle:F4}");

            // 03 glass board shiver + reflection flash
            ctrl.ResetDynamics();
            ctrl.TriggerBoardImpact(2.8f, -0.45f);
            Pump(ctrl, 2, 0.014f);
            PlaceHoopCam(cam, hc, tight: true, yaw: -12f, elev: 0.35f);
            string p3 = Path.Combine(outDir, "hoop-03-board-shiver.png");
            SafeRender(cam, 720, 1280, p3);
            frames++;
            log.AppendLine($"FRAME hoop-03-board-shiver flash={ctrl.ReflectFlash:F3} boardPitch={ctrl.BoardPitchAngle:F4}");

            // 04 late swish settle (wave traveling down)
            ctrl.ResetDynamics();
            ctrl.TriggerSwish(1.35f, -0.25f);
            Pump(ctrl, 12, 0.02f);
            PlaceHoopCam(cam, hc, tight: true, yaw: 8f);
            string p4 = Path.Combine(outDir, "hoop-04-swish-settle.png");
            SafeRender(cam, 720, 1280, p4);
            frames++;
            log.AppendLine($"FRAME hoop-04-swish-settle energy={ctrl.WaveEnergy:F3} root={hoop.name}");

            return frames;
        }

        private static int CaptureCastleChainCloseup(string outDir, StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupStageLighting(castle: true);

            var host = new GameObject("GRK08_CastleHost");
            var ctrl = host.AddComponent<HoopNetSwishDynamicsController>();
            ctrl.ForceBindForVerify(host.transform, withCastleChain: true);

            // Prefer live walkingCastle APlus if present (flagship item explicitly includes castle).
            string loadPath = "proxy-chain";
            var prefab = Resources.Load<GameObject>("AiBA/Venues/walkingCastle/walkingCastle_APlus");
            if (prefab == null)
                prefab = Resources.Load<GameObject>("AiBA/Venues/walkingCastle/walkingCastle");
            if (prefab != null)
            {
                var venue = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
                venue.name = "walkingCastle_APlus_GRK08";
                loadPath = "APlus:" + prefab.name;
                // Rebind to venue hoop / chain if discoverable
                Transform venueHoop = null;
                foreach (Transform t in venue.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.IndexOf("NearHoopAssembly", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        t.name.IndexOf("rustedBasketChain", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        t.name.IndexOf("diamondRopeNet", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        venueHoop = t.root;
                        break;
                    }
                }
                if (venueHoop != null)
                {
                    // Keep proxy for guaranteed close-up geometry; note APlus load.
                    log.AppendLine($"CASTLE-APLUS loaded ({loadPath}) — still capturing proxy chain close-up for readable deformation");
                }
            }
            else
            {
                log.AppendLine("CASTLE-WARN walkingCastle APlus prefab missing; using ForceBind castle-chain proxy");
            }

            var cam = MakeCloseCam();
            Vector3 hc = TrainingGymConfig.HoopCenter;
            int frames = 0;

            ctrl.ResetDynamics();
            ctrl.SetChainMode(true);
            ctrl.TriggerSwish(1.4f, 0.2f);
            Pump(ctrl, 6, 0.018f);
            PlaceHoopCam(cam, hc, tight: true, yaw: 22f, elev: 0.15f);
            string p0 = Path.Combine(outDir, "castle-00-chain-swish.png");
            SafeRender(cam, 720, 1280, p0);
            frames++;
            log.AppendLine(
                $"FRAME castle-00-chain-swish links={ctrl.ChainLinkCount} chainE={ctrl.ChainSwishEnergy:F3} load={loadPath}");

            ctrl.TriggerBrick(2.8f, -0.3f);
            Pump(ctrl, 4, 0.016f);
            PlaceHoopCam(cam, hc, tight: true, yaw: -16f);
            string p1 = Path.Combine(outDir, "castle-01-chain-brick.png");
            SafeRender(cam, 720, 1280, p1);
            frames++;
            log.AppendLine($"FRAME castle-01-chain-brick rimPitch={ctrl.RimPitchAngle:F4}");

            return frames;
        }

        private static void SetupStageLighting(bool castle = false)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = castle
                ? new Color(0.35f, 0.42f, 0.55f)
                : new Color(0.18f, 0.22f, 0.28f);
            RenderSettings.ambientEquatorColor = castle
                ? new Color(0.40f, 0.36f, 0.30f)
                : new Color(0.22f, 0.20f, 0.18f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.10f, 0.08f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = castle
                ? new Color(0.45f, 0.55f, 0.70f)
                : new Color(0.08f, 0.10f, 0.14f);
            RenderSettings.fogStartDistance = 6f;
            RenderSettings.fogEndDistance = castle ? 80f : 40f;

            var keyGo = new GameObject("StageKey");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = castle ? new Color(1f, 0.92f, 0.78f) : new Color(1f, 0.95f, 0.88f);
            key.intensity = castle ? 1.35f : 1.2f;
            key.transform.rotation = Quaternion.Euler(42f, -25f, 0f);
            key.shadows = LightShadows.Soft;
        }

        private static Camera MakeCloseCam()
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.07f, 0.10f);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 200f;
            cam.fieldOfView = 42f;
            return cam;
        }

        private static void PlaceHoopCam(Camera cam, Vector3 hc, bool tight, float yaw = 10f, float elev = 0.1f)
        {
            float dist = tight ? 1.55f : 2.35f;
            float rad = yaw * Mathf.Deg2Rad;
            Vector3 focus = hc + new Vector3(0f, -0.12f + elev, 0f);
            cam.fieldOfView = tight ? 36f : 48f;
            cam.transform.position = focus + new Vector3(Mathf.Sin(rad) * dist, 0.22f + elev, Mathf.Cos(rad) * dist);
            cam.transform.LookAt(focus, Vector3.up);
        }

        private static void Pump(HoopNetSwishDynamicsController ctrl, int frames, float dt)
        {
            for (int i = 0; i < frames; i++)
                ctrl.StepTime(dt);
        }

        private static int CopyWebStills(string outDir, StringBuilder log)
        {
            int n = 0;
            var copies = new (string src, string dst)[]
            {
                (Path.Combine(RepoRoot, "artifacts/aplus-extract/indoor/renders/web_cam3_hoop_closeup.png"),
                    Path.Combine(outDir, "web-indoor-hoop-closeup.png")),
                (Path.Combine(RepoRoot, "artifacts/aplus-extract/walkingCastle/renders/web_cam3_hoop_closeup.png"),
                    Path.Combine(outDir, "web-castle-hoop-closeup.png")),
                (Path.Combine(RepoRoot, "artifacts/aplus-extract/indoor/renders/unity_cam3_hoop_closeup.png"),
                    Path.Combine(outDir, "unity-prev-indoor-hoop-closeup.png")),
                (Path.Combine(RepoRoot, "artifacts/aplus-extract/walkingCastle/renders/unity_cam3_hoop_closeup.png"),
                    Path.Combine(outDir, "unity-prev-castle-hoop-closeup.png")),
            };
            foreach (var (src, dst) in copies)
            {
                if (!File.Exists(src))
                {
                    log.AppendLine($"WEB-MISS {Path.GetFileName(src)}");
                    continue;
                }
                File.Copy(src, dst, overwrite: true);
                n++;
                log.AppendLine($"WEB-OK copied {Path.GetFileName(src)} → {Path.GetFileName(dst)}");
            }
            if (n == 0)
                log.AppendLine("WEB-MISS no hoop stills (live Web capture blocked / not run this turn)");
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

        private static void WriteReport(string outDir, string status, string logBody, int smokeOk, int shotOk, int castleOk, int webCopied)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# GRK-08 Hoop / Net / Rim / Board Dynamics Verify");
            sb.AppendLine();
            sb.AppendLine($"- status: **{status}**");
            sb.AppendLine($"- time: {DateTime.Now:yyyy-MM-dd HH:mm:ss} Asia/Shanghai");
            sb.AppendLine($"- smoke: {smokeOk}/8");
            sb.AppendLine($"- cloth close-ups: {shotOk}");
            sb.AppendLine($"- castle chain frames: {castleOk}");
            sb.AppendLine($"- web/prev stills copied: {webCopied}");
            sb.AppendLine("- exclusive: `HoopNetSwishDynamicsController.cs`");
            sb.AppendLine("- PIT-04: fills gap vs AGY-S7 `WalkingCastleAtmosphereController` rigid whole-net wobble with per-strand / per-link wave");
            sb.AppendLine("- residual: cloth net is stylized NetStrand cylinders (not full Verlet diamond mesh); glass reflection is material gloss/emission flash, not SSR");
            sb.AppendLine();
            sb.AppendLine("## Log");
            sb.AppendLine("```");
            sb.AppendLine(logBody);
            sb.AppendLine("```");
            File.WriteAllText(Path.Combine(outDir, "grk-08-verify.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
