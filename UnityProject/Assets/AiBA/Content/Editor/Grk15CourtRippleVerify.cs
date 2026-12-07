using System;
using System.IO;
using System.Text;
using AiBA.Bootstrap;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Content.Editor
{
    /// <summary>
    /// GRK-15 · Muted batchmode verifier for CourtShotRippleFxController.
    /// Captures 720×1280 idle / swish ripple / star shock / lingering imprint.
    /// Does not drive or rewrite ArenaBillboardAndBeamShowController (PIT-04).
    /// </summary>
    public static class Grk15CourtRippleVerify
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run GRK-15 Court Shot Ripple Verify")]
        public static void RunGrk15()
        {
            // PIT-09: mute only in batchmode
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-15");
            Directory.CreateDirectory(outDir);

            var log = new StringBuilder();
            log.AppendLine("# GRK-15 court shot ripple / hot-zone imprint verify");
            log.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            log.AppendLine($"unity: {Application.unityVersion}");
            log.AppendLine($"batchMode={Application.isBatchMode}");

            int smokeOk = 0;
            int shotOk = 0;
            int wireOk = 0;
            try { smokeOk = RunApiSmoke(log); }
            catch (Exception ex) { log.AppendLine($"FAIL smoke: {ex}"); Debug.LogError(ex); }
            try { shotOk = CaptureCompare(outDir, log); }
            catch (Exception ex) { log.AppendLine($"FAIL shots: {ex}"); Debug.LogError(ex); }
            try { wireOk = RunGymHookWireSmoke(log); }
            catch (Exception ex) { log.AppendLine($"FAIL wire: {ex}"); Debug.LogError(ex); }

            int webCopied = CopyWebStills(outDir, log);
            string status = (smokeOk >= 7 && shotOk >= 4)
                ? "PASS"
                : $"PARTIAL (smoke={smokeOk}/8 shots={shotOk} wire={wireOk} web={webCopied})";

            File.WriteAllText(Path.Combine(outDir, "verify-log.txt"), log.ToString(), new UTF8Encoding(false));
            WriteReport(outDir, status, log.ToString(), smokeOk, shotOk, wireOk, webCopied);
            Debug.Log($"[GRK-15] {status} → {outDir}");
            if (Application.isBatchMode)
                EditorApplication.Exit((smokeOk >= 7 && shotOk >= 4) ? 0 : 2);
        }

        private static int RunApiSmoke(StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int ok = 0;

            var host = new GameObject("GRK15_ApiSmokeHost");
            var fx = host.AddComponent<CourtShotRippleFxController>();
            fx.ForceActivateForVerify(null);

            if (fx.IsBuilt) { ok++; log.AppendLine("SMOKE-OK IsBuilt"); }
            else log.AppendLine("SMOKE-FAIL IsBuilt");

            if (fx.Phase == CourtShotRippleFxController.RipplePhase.Idle
                && fx.ImprintHeat < 0.02f && fx.ActiveRippleCount == 0 && fx.ActiveStarCount == 0)
            { ok++; log.AppendLine("SMOKE-OK idle clear"); }
            else log.AppendLine($"SMOKE-FAIL idle phase={fx.Phase} heat={fx.ImprintHeat} ripples={fx.ActiveRippleCount}");

            fx.TriggerMake(new Vector3(0f, 0f, -0.05f), CourtShotRippleFxController.RippleKind.Swish, 2);
            fx.StepTime(0.12f);
            if (fx.ActiveRippleCount >= 1 && fx.Phase == CourtShotRippleFxController.RipplePhase.Blooming)
            { ok++; log.AppendLine($"SMOKE-OK swish bloom ripples={fx.ActiveRippleCount}"); }
            else log.AppendLine($"SMOKE-FAIL swish ripples={fx.ActiveRippleCount} phase={fx.Phase}");

            fx.ResetFx();
            fx.TriggerMake(new Vector3(1.2f, 0f, -2.4f), CourtShotRippleFxController.RippleKind.Deep5, 1);
            fx.StepTime(0.08f);
            if (fx.ActiveStarCount >= 1 && fx.LastKind == CourtShotRippleFxController.RippleKind.Deep5)
            { ok++; log.AppendLine($"SMOKE-OK deep5 star shocks={fx.ActiveStarCount}"); }
            else log.AppendLine($"SMOKE-FAIL deep5 stars={fx.ActiveStarCount} kind={fx.LastKind}");

            fx.ResetFx();
            fx.TriggerMake(new Vector3(0f, 0f, 4.2f), CourtShotRippleFxController.RippleKind.Super10, 1);
            fx.StepTime(0.08f);
            if (fx.ActiveStarCount >= 1 && fx.LastKind == CourtShotRippleFxController.RippleKind.Super10)
            { ok++; log.AppendLine($"SMOKE-OK super10 star shocks={fx.ActiveStarCount}"); }
            else log.AppendLine($"SMOKE-FAIL super10 stars={fx.ActiveStarCount}");

            // Linger: advance past bloom, heat remains
            for (int i = 0; i < 40; i++) fx.StepTime(0.05f);
            if (fx.ImprintHeat > 0.05f)
            { ok++; log.AppendLine($"SMOKE-OK lingering imprint heat={fx.ImprintHeat:F3}"); }
            else log.AppendLine($"SMOKE-FAIL imprint heat={fx.ImprintHeat:F3}");

            fx.SetPaused(true);
            float heatBefore = fx.ImprintHeat;
            fx.StepTime(0.5f);
            if (Mathf.Abs(fx.ImprintHeat - heatBefore) < 0.001f)
            { ok++; log.AppendLine("SMOKE-OK pause freezes StepTime (PIT-02)"); }
            else log.AppendLine($"SMOKE-FAIL pause heat {heatBefore}→{fx.ImprintHeat}");
            fx.SetPaused(false);

            if (CourtShotRippleFxController.DoesNotOwnGrk06HotZone
                && CourtShotRippleFxController.ClassifyMake(5) == CourtShotRippleFxController.RippleKind.Deep5
                && CourtShotRippleFxController.ClassifyMake(10) == CourtShotRippleFxController.RippleKind.Super10
                && CourtShotRippleFxController.ClassifyMake(3) == CourtShotRippleFxController.RippleKind.Swish)
            { ok++; log.AppendLine("SMOKE-OK classify + PIT-04 GRK-06 gap-fill flag"); }
            else log.AppendLine("SMOKE-FAIL classify/PIT-04");

            log.AppendLine($"SMOKE total {ok}/8");
            UnityEngine.Object.DestroyImmediate(host);
            return ok;
        }

        private static int CaptureCompare(string outDir, StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildProxyCourt();

            var camGo = new GameObject("GRK15_Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = false;
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 80f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.07f, 0.10f);
            // Looking down at arc-top shooter feet
            cam.transform.position = new Vector3(0.05f, 5.4f, -2.8f);
            cam.transform.rotation = Quaternion.Euler(68f, 0f, 0f);

            var lightGo = new GameObject("GRK15_Key");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            light.transform.rotation = Quaternion.Euler(42f, -25f, 0f);

            var host = new GameObject("GRK15_CaptureHost");
            var fx = host.AddComponent<CourtShotRippleFxController>();
            fx.ForceActivateForVerify(cam);

            int ok = 0;
            ok += Shot(cam, outDir, "01-idle-floor", log, () =>
            {
                fx.ResetFx();
                fx.StepTime(0.01f);
            });

            ok += Shot(cam, outDir, "02-swish-ripple", log, () =>
            {
                fx.ResetFx();
                fx.TriggerMake(new Vector3(0f, 0f, -0.05f), CourtShotRippleFxController.RippleKind.Swish, 3);
                for (int i = 0; i < 5; i++) fx.StepTime(0.04f); // ~0.20s into bloom
            });

            ok += Shot(cam, outDir, "03-midcourt-star-ring", log, () =>
            {
                fx.ResetFx();
                fx.TriggerMake(new Vector3(0f, 0f, -0.05f), CourtShotRippleFxController.RippleKind.Super10, 1);
                for (int i = 0; i < 6; i++) fx.StepTime(0.04f);
            });

            ok += Shot(cam, outDir, "04-color-deep5-star", log, () =>
            {
                fx.ResetFx();
                fx.TriggerMake(new Vector3(0.8f, 0f, -1.2f), CourtShotRippleFxController.RippleKind.Deep5, 2);
                for (int i = 0; i < 6; i++) fx.StepTime(0.04f);
            });

            ok += Shot(cam, outDir, "05-lingering-hotzone-imprint", log, () =>
            {
                fx.ResetFx();
                fx.TriggerMake(new Vector3(0f, 0f, -0.05f), CourtShotRippleFxController.RippleKind.Swish, 5);
                for (int i = 0; i < 30; i++) fx.StepTime(0.05f); // past bloom, imprint remains
            });

            ok += Shot(cam, outDir, "06-imprint-closeup", log, () =>
            {
                cam.transform.position = new Vector3(0.05f, 2.1f, -1.1f);
                cam.transform.rotation = Quaternion.Euler(72f, 0f, 0f);
                fx.ResetFx();
                fx.TriggerMake(new Vector3(0f, 0f, -0.05f), CourtShotRippleFxController.RippleKind.Super10, 4);
                for (int i = 0; i < 28; i++) fx.StepTime(0.05f);
            });

            log.AppendLine($"SHOTS ok={ok}/6 heat={fx.ImprintHeat:F3} phase={fx.Phase}");
            return ok;
        }

        private static int Shot(Camera cam, string outDir, string slug, StringBuilder log, Action setup)
        {
            setup?.Invoke();
            // Force one render without -nographics (PIT-07)
            int w = 720, h = 1280;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            cam.targetTexture = null;
            RenderTexture.active = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);

            string path = Path.Combine(outDir, slug + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            bool ok = File.Exists(path) && new FileInfo(path).Length > 8_000;
            log.AppendLine(ok ? $"SHOT-OK {slug} → {path}" : $"SHOT-FAIL {slug}");
            return ok ? 1 : 0;
        }

        private static void BuildProxyCourt()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "CourtFloor";
            floor.transform.position = Vector3.zero;
            floor.transform.localScale = new Vector3(2.2f, 1f, 2.8f);
            var floorMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            floorMat.color = new Color(0.42f, 0.26f, 0.13f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            // Subtle court paint hash (dark, not emissive — avoid fighting additive imprint)
            var hash = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hash.name = "PaintHash";
            hash.transform.position = new Vector3(0f, 0.008f, -0.05f);
            hash.transform.localScale = new Vector3(1.2f, 0.004f, 0.04f);
            UnityEngine.Object.DestroyImmediate(hash.GetComponent<Collider>());
            var hashMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            hashMat.color = new Color(0.78f, 0.74f, 0.66f);
            hash.GetComponent<MeshRenderer>().sharedMaterial = hashMat;

            var hoop = TrainingGymConfig.HoopCenter;
            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "Backboard";
            board.transform.position = hoop + new Vector3(0f, 0.55f, -0.42f);
            board.transform.localScale = new Vector3(1.85f, 1.15f, 0.06f);
            UnityEngine.Object.DestroyImmediate(board.GetComponent<Collider>());
            var boardMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            boardMat.color = new Color(0.85f, 0.9f, 0.95f);
            board.GetComponent<MeshRenderer>().sharedMaterial = boardMat;

            var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rim.name = "RimProxy";
            rim.transform.position = hoop;
            rim.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            rim.transform.localScale = new Vector3(
                TrainingGymConfig.RimCenterlineRadius * 2f,
                0.02f,
                TrainingGymConfig.RimCenterlineRadius * 2f);
            UnityEngine.Object.DestroyImmediate(rim.GetComponent<Collider>());
            var rimMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            rimMat.color = new Color(0.85f, 0.25f, 0.12f);
            rim.GetComponent<MeshRenderer>().sharedMaterial = rimMat;

            // Shooter stand-in at arc top
            var shoes = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shoes.name = "ShooterFeetProxy";
            shoes.transform.position = new Vector3(0f, 0.06f, -0.05f);
            shoes.transform.localScale = new Vector3(0.42f, 0.12f, 0.28f);
            UnityEngine.Object.DestroyImmediate(shoes.GetComponent<Collider>());
            var shoeMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            shoeMat.color = new Color(0.12f, 0.12f, 0.14f);
            shoes.GetComponent<MeshRenderer>().sharedMaterial = shoeMat;
        }

        private static int RunGymHookWireSmoke(StringBuilder log)
        {
            int ok = 0;
            // Confirm exclusive type exists and GRK-06 type still exists (compose, not replace).
            var rippleType = typeof(CourtShotRippleFxController);
            var showType = typeof(ArenaBillboardAndBeamShowController);
            if (rippleType != null && rippleType.Name == "CourtShotRippleFxController")
            { ok++; log.AppendLine("WIRE-OK CourtShotRippleFxController type"); }
            else log.AppendLine("WIRE-FAIL ripple type");

            if (showType != null && showType.GetMethod("TriggerThreePointMake") != null)
            { ok++; log.AppendLine("WIRE-OK GRK-06 ArenaBillboard intact (compose)"); }
            else log.AppendLine("WIRE-FAIL GRK-06 missing — unexpected");

            if (rippleType.GetMethod("ForceActivateForVerify") != null
                && rippleType.GetMethod("TriggerMake") != null
                && rippleType.GetMethod("StepTime") != null)
            { ok++; log.AppendLine("WIRE-OK public verify API"); }
            else log.AppendLine("WIRE-FAIL verify API");

            log.AppendLine($"WIRE total {ok}/3");
            return ok;
        }

        private static int CopyWebStills(string outDir, StringBuilder log)
        {
            int n = 0;
            string[] candidates =
            {
                "assets/effects/pressure-wave.png",
                "assets/effects/pressure-print.png",
                "assets/readme/hero-court.jpg"
            };
            foreach (var rel in candidates)
            {
                string src = Path.Combine(RepoRoot, rel);
                if (!File.Exists(src))
                {
                    log.AppendLine($"WEB-MISS {rel}");
                    continue;
                }
                string dst = Path.Combine(outDir, "web-ref-" + Path.GetFileName(rel));
                File.Copy(src, dst, true);
                n++;
                log.AppendLine($"WEB-OK {rel} → {Path.GetFileName(dst)}");
            }
            // Honest: no dedicated browser capture of motion-show floor ripples this turn.
            log.AppendLine("WEB-NOTE motion-show.js floor ripples not re-captured in browser; copied effects.js pressure assets + hero-court still.");
            return n;
        }

        private static void WriteReport(string outDir, string status, string logBody, int smoke, int shots, int wire, int web)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# GRK-15 verify report");
            sb.AppendLine($"status: {status}");
            sb.AppendLine($"Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            sb.AppendLine($"smoke: {smoke}/8  shots: {shots}  wire: {wire}/3  webCopied: {web}");
            sb.AppendLine();
            sb.AppendLine("## log");
            sb.AppendLine(logBody);
            File.WriteAllText(Path.Combine(outDir, "grk-15-verify.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
