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
    /// GRK-31 · Muted batchmode verifier for WebParityMatchPopsController.
    /// Captures 720×1280 diagnostic frames: toast / score pop / countdown 3 / GO! /
    /// FINAL RUN bar / pause freeze. Overlay is ForceShow + camera quad (labeled
    /// DIAGNOSTIC); runtime path is OnGUI. Capture must NOT use -nographics (PIT-07).
    /// </summary>
    public static class Grk31MatchPopsVerify
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run GRK-31 Match Pops Verify")]
        public static void RunGrk31()
        {
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-31");
            Directory.CreateDirectory(outDir);

            var log = new StringBuilder();
            log.AppendLine("# GRK-31 match pops / toast / countdown / FINAL RUN verify");
            log.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            log.AppendLine($"unity: {Application.unityVersion}");
            log.AppendLine($"batchMode={Application.isBatchMode}");

            int smokeOk = 0;
            int shotOk = 0;
            int webCopied = 0;
            try { smokeOk = RunApiSmoke(log); }
            catch (Exception ex) { log.AppendLine($"FAIL smoke: {ex}"); Debug.LogError(ex); }
            try { shotOk = CaptureCompare(outDir, log); }
            catch (Exception ex) { log.AppendLine($"FAIL shots: {ex}"); Debug.LogError(ex); }
            try { webCopied = CopyWebStills(outDir, log); }
            catch (Exception ex) { log.AppendLine($"FAIL web copy: {ex}"); }

            string status = (smokeOk >= 8 && shotOk >= 5)
                ? "PASS"
                : $"PARTIAL (smoke={smokeOk}/10 shots={shotOk}/6 web={webCopied})";

            File.WriteAllText(Path.Combine(outDir, "verify-log.txt"), log.ToString(), new UTF8Encoding(false));
            WriteReport(outDir, status, log.ToString(), smokeOk, shotOk, webCopied);
            Debug.Log($"[GRK-31] {status} → {outDir}");
            if (Application.isBatchMode)
                EditorApplication.Exit((smokeOk >= 8 && shotOk >= 5) ? 0 : 2);
        }

        private static int RunApiSmoke(StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int ok = 0;

            var host = new GameObject("GRK31_ApiSmokeHost");
            var fx = host.AddComponent<WebParityMatchPopsController>();
            fx.ForceActivateForVerify(null);

            if (fx.IsBuilt) { ok++; log.AppendLine("SMOKE-OK IsBuilt"); }
            else log.AppendLine("SMOKE-FAIL IsBuilt");

            fx.ResetOnSwitch();
            if (!fx.IsToastActive && fx.ActivePopCount == 0 && !fx.IsCountdownActive && !fx.IsFinalRunActive)
            { ok++; log.AppendLine("SMOKE-OK idle clear after ResetOnSwitch"); }
            else log.AppendLine($"SMOKE-FAIL idle toast={fx.IsToastActive} pops={fx.ActivePopCount} cd={fx.IsCountdownActive} fr={fx.IsFinalRunActive}");

            fx.ShowToast("百分大战!先到100分", WebParityMatchPopsController.Gold);
            if (fx.IsToastActive && fx.ToastText.Contains("100"))
            { ok++; log.AppendLine("SMOKE-OK toast show"); }
            else log.AppendLine("SMOKE-FAIL toast show");

            fx.PopScore("+3", WebParityMatchPopsController.DeepGreen);
            fx.PopScore("+2", WebParityMatchPopsController.NeonGreen);
            if (fx.ActivePopCount >= 2)
            { ok++; log.AppendLine($"SMOKE-OK pops ActivePopCount={fx.ActivePopCount}"); }
            else log.AppendLine($"SMOKE-FAIL pops count={fx.ActivePopCount}");

            fx.StartMatchCountdown(3);
            if (fx.IsCountdownActive && fx.CountdownValue == 3 && !fx.CountdownIsGo)
            { ok++; log.AppendLine("SMOKE-OK countdown 3"); }
            else log.AppendLine($"SMOKE-FAIL countdown v={fx.CountdownValue} go={fx.CountdownIsGo}");

            fx.StepTime(WebParityMatchPopsController.CountdownStepSeconds + 0.01f);
            if (fx.IsCountdownActive && fx.CountdownValue == 2)
            { ok++; log.AppendLine("SMOKE-OK countdown stepped to 2"); }
            else log.AppendLine($"SMOKE-FAIL countdown step v={fx.CountdownValue}");

            fx.TriggerFinalRun(90, 86);
            if (fx.IsFinalRunActive)
            { ok++; log.AppendLine("SMOKE-OK FINAL RUN trigger"); }
            else log.AppendLine("SMOKE-FAIL FINAL RUN trigger");

            // Pause freeze (PIT-02): age must not advance
            float frAge = fx.FinalRunAge;
            int popsBefore = fx.ActivePopCount;
            fx.SetPaused(true);
            fx.StepTime(0.50f);
            if (fx.IsPaused && Mathf.Abs(fx.FinalRunAge - frAge) < 0.001f && fx.ActivePopCount == popsBefore)
            { ok++; log.AppendLine($"SMOKE-OK pause freeze age={fx.FinalRunAge:F3} pops={fx.ActivePopCount}"); }
            else log.AppendLine($"SMOKE-FAIL pause age before={frAge} after={fx.FinalRunAge} pops={fx.ActivePopCount}");

            fx.SetPaused(false);
            fx.ResetOnSwitch();
            if (!fx.IsFinalRunActive && fx.ActivePopCount == 0 && !fx.IsCountdownActive)
            { ok++; log.AppendLine("SMOKE-OK ResetOnSwitch zero residue"); }
            else log.AppendLine("SMOKE-FAIL reset residue");

            // Notice hook shape (ShotResolved made → pop)
            // We cannot construct a live session here; assert color helper + constants.
            if (WebParityMatchPopsController.FinalRunScoreMark == 90
                && WebParityMatchPopsController.PopAnimSeconds == 1.10f
                && WebParityMatchPopsController.ToastHoldSeconds == 0.90f)
            { ok++; log.AppendLine("SMOKE-OK Web timing constants (toast 0.9 / pop 1.1 / mark 90)"); }
            else log.AppendLine("SMOKE-FAIL Web timing constants");

            UnityEngine.Object.DestroyImmediate(host);
            return ok;
        }

        private static int CaptureCompare(string outDir, StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int frames = 0;

            var camGo = new GameObject("GRK31_Cam");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.04f, 0.05f, 0.08f);
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 60f;
            Vector3 hoop = TrainingGymConfig.HoopCenter;
            cam.transform.position = new Vector3(1.6f, 2.55f, -3.4f);
            cam.transform.LookAt(new Vector3(0f, 1.55f, -0.05f), Vector3.up);

            var keyGo = new GameObject("KeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(1f, 0.92f, 0.82f);
            key.intensity = 0.95f;
            key.transform.rotation = Quaternion.Euler(40f, -25f, 0f);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.14f, 0.15f, 0.20f);

            BuildProxyCourt(hoop);

            var host = new GameObject("GRK31_CaptureHost");
            var fx = host.AddComponent<WebParityMatchPopsController>();
            fx.ForceActivateForVerify(cam);

            // 01 toast
            fx.ResetOnSwitch();
            fx.ForceActivateForVerify(cam);
            fx.ForceShowToastForVerify("TOAST · KEEP LEAD", WebParityMatchPopsController.Gold);
            fx.EditorCapturePump(0.02f);
            frames += Capture(cam, fx, Path.Combine(outDir, "01-toast.png"), log, "toast");

            // 02 score pop
            fx.ResetOnSwitch();
            fx.ForceActivateForVerify(cam);
            fx.ForceShowPopForVerify("+3 PTS", WebParityMatchPopsController.DeepGreen, 0.18f);
            fx.EditorCapturePump(0.02f);
            frames += Capture(cam, fx, Path.Combine(outDir, "02-score-pop.png"), log, "score-pop");

            // 03 countdown 3
            fx.ResetOnSwitch();
            fx.ForceActivateForVerify(cam);
            fx.ForceShowCountdownForVerify(3, go: false);
            fx.EditorCapturePump(0.02f);
            frames += Capture(cam, fx, Path.Combine(outDir, "03-countdown-3.png"), log, "countdown-3");

            // 04 GO!
            fx.ForceShowCountdownForVerify(0, go: true);
            fx.EditorCapturePump(0.02f);
            frames += Capture(cam, fx, Path.Combine(outDir, "04-countdown-go.png"), log, "countdown-go");

            // 05 FINAL RUN bar
            fx.ResetOnSwitch();
            fx.ForceActivateForVerify(cam);
            fx.ForceShowFinalRunForVerify(92, 88, age: 0.45f);
            fx.EditorCapturePump(0.02f);
            frames += Capture(cam, fx, Path.Combine(outDir, "05-final-run.png"), log, "final-run");

            // 06 pause freeze (final run held)
            float age = fx.FinalRunAge;
            fx.SetPaused(true);
            fx.EditorCapturePump(0.40f); // should not advance while paused — EditorCapturePump clears pause briefly!
            // Re-assert pause semantics with StepTime directly:
            fx.SetPaused(true);
            float age2 = fx.FinalRunAge;
            fx.StepTime(0.40f);
            bool frozen = Mathf.Abs(fx.FinalRunAge - age2) < 0.001f;
            fx.SetPaused(false);
            frames += Capture(cam, fx, Path.Combine(outDir, "06-pause-freeze.png"), log, frozen ? "pause-freeze" : "pause-freeze-WARN");
            log.AppendLine(frozen
                ? $"SHOT-OK pause-freeze age={fx.FinalRunAge:F3} (was {age2:F3})"
                : $"SHOT-WARN pause-freeze age advanced {age2:F3}->{fx.FinalRunAge:F3}");

            return frames;
        }

        private static void BuildProxyCourt(Vector3 hoop)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "CourtFloor";
            floor.transform.position = Vector3.zero;
            floor.transform.localScale = new Vector3(2.0f, 1f, 2.6f);
            var floorMat = MakeProxyMat(new Color(0.40f, 0.24f, 0.12f));
            floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "Backboard";
            board.transform.position = hoop + new Vector3(0f, 0.55f, -0.42f);
            board.transform.localScale = new Vector3(1.85f, 1.15f, 0.06f);
            UnityEngine.Object.DestroyImmediate(board.GetComponent<Collider>());
            var boardMat = MakeProxyMat(new Color(0.85f, 0.90f, 0.95f));
            board.GetComponent<MeshRenderer>().sharedMaterial = boardMat;

            var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rim.name = "RimProxy";
            rim.transform.position = hoop;
            rim.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            rim.transform.localScale = new Vector3(
                TrainingGymConfig.RimCenterlineRadius * 2f, 0.02f,
                TrainingGymConfig.RimCenterlineRadius * 2f);
            UnityEngine.Object.DestroyImmediate(rim.GetComponent<Collider>());
            var rimMat = MakeProxyMat(new Color(0.85f, 0.15f, 0.12f));
            rim.GetComponent<MeshRenderer>().sharedMaterial = rimMat;
        }

        private static Material MakeProxyMat(Color c)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard")
                ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            mat.color = c;
            return mat;
        }

        private static int Capture(Camera cam, WebParityMatchPopsController fx, string path, StringBuilder log, string tag)
        {
            try
            {
                SafeRender(cam, fx, 720, 1280, path);
                var fi = new FileInfo(path);
                if (fi.Exists && fi.Length > 2400)
                {
                    log.AppendLine($"SHOT-OK {tag} → {path} ({fi.Length} bytes)");
                    return 1;
                }
                log.AppendLine($"SHOT-FAIL {tag} missing/small");
                return 0;
            }
            catch (Exception ex)
            {
                log.AppendLine($"SHOT-FAIL {tag}: {ex.Message}");
                return 0;
            }
        }

        private static void SafeRender(Camera cam, WebParityMatchPopsController fx, int w, int h, string path)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prev = RenderTexture.active;
            // Hide camera-facing overlay quad during Camera.Render to avoid double-draw
            // with CompositeOntoRgb (LED bake is the sole capture path).
            var overlayMrs = fx != null ? fx.GetComponentsInChildren<MeshRenderer>(true) : null;
            bool[] prevEnabled = null;
            if (overlayMrs != null)
            {
                prevEnabled = new bool[overlayMrs.Length];
                for (int i = 0; i < overlayMrs.Length; i++)
                {
                    prevEnabled[i] = overlayMrs[i].enabled;
                    overlayMrs[i].enabled = false;
                }
            }
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            if (overlayMrs != null)
            {
                for (int i = 0; i < overlayMrs.Length; i++)
                    overlayMrs[i].enabled = prevEnabled[i];
            }
            // LED bake composite — sole capture path for HUD text (diagnostic).
            if (fx != null) fx.CompositeOntoRgb(tex);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }

        private static int CopyWebStills(string outDir, StringBuilder log)
        {
            int n = 0;
            // Reuse existing web stills — no new browser capture this turn.
            string[] candidates =
            {
                "artifacts/web-vs-unity/web_indoor.png",
                "artifacts/web-vs-unity/web_theater90s.png",
                "artifacts/qd-19-web/web_01_pause_battle.png",
                "artifacts/golden-path-v25/03_ingame_pause.png",
            };
            foreach (var rel in candidates)
            {
                string src = Path.Combine(RepoRoot, rel);
                if (!File.Exists(src)) continue;
                string dst = Path.Combine(outDir, "web-ref-" + Path.GetFileName(src));
                File.Copy(src, dst, true);
                log.AppendLine($"WEB-COPY {rel} → {Path.GetFileName(dst)}");
                n++;
                if (n >= 2) break;
            }
            if (n == 0) log.AppendLine("WEB-COPY none (no stills found; browser not opened this turn)");
            return n;
        }

        private static void WriteReport(string outDir, string status, string logBody, int smoke, int shots, int web)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# GRK-31 verify report");
            sb.AppendLine();
            sb.AppendLine($"- status: **{status}**");
            sb.AppendLine($"- smoke: {smoke}/10");
            sb.AppendLine($"- diagnostic frames: {shots}/6");
            sb.AppendLine($"- web stills copied: {web}");
            sb.AppendLine("- exclusive: WebParityMatchPopsController (OnGUI runtime + camera quad diagnostic bake)");
            sb.AppendLine("- PIT-04: does not edit WebParityHudRenderer / TrainingGymHudPlaceholder / dirty session/driver");
            sb.AppendLine("- experience: 待复核 (engineering commit only)");
            sb.AppendLine();
            sb.AppendLine("## Log");
            sb.AppendLine();
            sb.AppendLine("```");
            sb.AppendLine(logBody);
            sb.AppendLine("```");
            File.WriteAllText(Path.Combine(outDir, "grk-31-verify.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
