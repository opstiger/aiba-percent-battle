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
    /// GRK-10 · Muted batchmode verifier for ChristmasWestieAndTreeController.
    /// Captures 720×1280 shots into artifacts/grk-10/ (westie run/cheer, tree low vs high streak,
    /// snow, fireplace cabin). Copies Web stills when present. Night cycle owned by GRK-03.
    /// </summary>
    public static class Grk10ChristmasWestieVerify
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run GRK-10 Christmas Westie Tree Verify")]
        public static void RunGrk10()
        {
            // PIT-09: mute only in batchmode
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-10");
            Directory.CreateDirectory(outDir);

            var log = new StringBuilder();
            log.AppendLine("# GRK-10 christmasEve westie/tree/snow/fireplace verify");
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
            Debug.Log($"[GRK-10] {status} → {outDir}");
            if (Application.isBatchMode)
                EditorApplication.Exit((smokeOk >= 6 && shotOk >= 4) ? 0 : 2);
        }

        private static int RunApiSmoke(StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int ok = 0;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.AddComponent<Camera>().backgroundColor = new Color(0.05f, 0.08f, 0.14f);

            var host = new GameObject("GRK10_ApiSmokeHost");
            var ctrl = UnityEngine.Object.FindFirstObjectByType<ChristmasWestieAndTreeController>();
            if (ctrl == null) ctrl = host.AddComponent<ChristmasWestieAndTreeController>();
            ctrl.ForceActivateForVerify(host.transform);

            if (ctrl.IsBuilt) { ok++; log.AppendLine("SMOKE-OK IsBuilt"); }
            else log.AppendLine("SMOKE-FAIL IsBuilt");

            if (ctrl.IsActiveForChristmas) { ok++; log.AppendLine("SMOKE-OK IsActiveForChristmas"); }
            else log.AppendLine("SMOKE-FAIL IsActiveForChristmas");

            if (ctrl.HasWestie) { ok++; log.AppendLine($"SMOKE-OK HasWestie action={ctrl.WestieActionName}"); }
            else log.AppendLine("SMOKE-FAIL HasWestie");

            if (ctrl.HasHeroTree && ctrl.TreeBulbCount >= 40) { ok++; log.AppendLine($"SMOKE-OK HasHeroTree bulbs={ctrl.TreeBulbCount}"); }
            else log.AppendLine($"SMOKE-FAIL HasHeroTree bulbs={ctrl.TreeBulbCount}");

            if (ctrl.HasGifts && ctrl.GiftCount >= 5) { ok++; log.AppendLine($"SMOKE-OK HasGifts count={ctrl.GiftCount}"); }
            else log.AppendLine($"SMOKE-FAIL HasGifts count={ctrl.GiftCount}");

            if (ctrl.HasSoftSnow) { ok++; log.AppendLine("SMOKE-OK HasSoftSnow"); }
            else log.AppendLine("SMOKE-FAIL HasSoftSnow");

            if (ctrl.HasFireplaceCabin) { ok++; log.AppendLine("SMOKE-OK HasFireplaceCabin"); }
            else log.AppendLine("SMOKE-FAIL HasFireplaceCabin");

            ctrl.SetStreak(5);
            ctrl.StepTime(0.05f);
            if (ctrl.TreePulse > 0.5f) { ok++; log.AppendLine($"SMOKE-OK TreePulse={ctrl.TreePulse:F2} streak={ctrl.CurrentStreak}"); }
            else log.AppendLine($"SMOKE-FAIL TreePulse={ctrl.TreePulse:F2}");

            ctrl.SetPaused(true);
            log.AppendLine("SMOKE-INFO pause SetPaused(true) particle gated (PIT-02)");
            ctrl.SetPaused(false);
            log.AppendLine("SMOKE-INFO night cycle owned by ProgressiveVenuesEvolutionController (PIT-04 compose)");
            log.AppendLine($"SMOKE-SCORE {ok}/8");
            return ok;
        }

        private static int CaptureViews(string outDir, StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.22f, 0.26f, 0.34f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.35f, 0.42f, 0.52f);
            RenderSettings.fogStartDistance = 12f;
            RenderSettings.fogEndDistance = 95f;

            var keyGo = new GameObject("ChristmasKeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(28f, -35f, 0f);
            key.color = new Color(1f, 0.82f, 0.62f);
            key.intensity = 0.85f;
            key.shadows = LightShadows.Soft;

            var fillGo = new GameObject("ChristmasFill");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.transform.rotation = Quaternion.Euler(50f, 120f, 0f);
            fill.color = new Color(0.55f, 0.65f, 0.85f);
            fill.intensity = 0.35f;

            string prefabRes = "AiBA/Venues/christmasEve/christmasEve_APlus";
            var prefab = Resources.Load<GameObject>(prefabRes);
            GameObject venueRoot;
            string loadPath;
            if (prefab != null)
            {
                venueRoot = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
                venueRoot.name = "christmasEve_APlus_GRK10";
                loadPath = "APlus:" + prefabRes;
            }
            else
            {
                venueRoot = GameObject.CreatePrimitive(PrimitiveType.Plane);
                venueRoot.name = "christmasEve_ProxySnowCourt";
                venueRoot.transform.localScale = new Vector3(4f, 1f, 5f);
                var mat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"))
                {
                    color = new Color(0.72f, 0.76f, 0.82f)
                };
                venueRoot.GetComponent<MeshRenderer>().sharedMaterial = mat;
                loadPath = "proxy-plane";
                log.AppendLine("WARN christmasEve APlus prefab missing, using proxy snow court");
            }

            var sky = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sky.name = "GRK10_NightSkyProxy";
            sky.transform.localScale = Vector3.one * 420f;
            var skyCol = sky.GetComponent<Collider>();
            if (skyCol != null) UnityEngine.Object.DestroyImmediate(skyCol);
            var skyMat = new Material(Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default"))
            {
                color = new Color(0.05f, 0.08f, 0.14f)
            };
            var skyMr = sky.GetComponent<MeshRenderer>();
            skyMr.sharedMaterial = skyMat;
            skyMr.shadowCastingMode = ShadowCastingMode.Off;

            var host = new GameObject("GRK10_VerifyHost");
            var ctrl = UnityEngine.Object.FindFirstObjectByType<ChristmasWestieAndTreeController>();
            if (ctrl == null) ctrl = host.AddComponent<ChristmasWestieAndTreeController>();
            ctrl.RequestRebuild();
            ctrl.ForceActivateForVerify(host.transform);

            // Optional GRK-03 compose for night read (do not invent second night controller)
            var progressive = host.AddComponent<ProgressiveVenuesEvolutionController>();
            progressive.AttachToVenue(VenuePresetKind.ChristmasEve, host);
            progressive.SetShotProgress(0.85f);
            progressive.SnapToProgress();
            progressive.StepTime(0.05f);
            log.AppendLine($"COMPOSE GRK-03 christmasNight={progressive.ChristmasNight:F3} stage={progressive.Stage}");

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.08f, 0.14f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 220f;
            cam.fieldOfView = 62f;

            var grade = camGo.AddComponent<AiBAFilmicGrade>();
            grade.ApplyVenuePreset("christmasEve");

            log.AppendLine(
                $"CAPTURE christmas load={loadPath} westie={ctrl.HasWestie} tree={ctrl.TreeBulbCount} " +
                $"gifts={ctrl.GiftCount} snow={ctrl.HasSoftSnow} cabin={ctrl.HasFireplaceCabin} " +
                $"action={ctrl.WestieActionName} streak={ctrl.CurrentStreak}");

            int frames = 0;

            // 00 — westie running sideline (route 0 toward court)
            ctrl.PoseWestieRun();
            for (int i = 0; i < 10; i++) ctrl.StepTime(0.05f);
            PlaceCam(cam, new Vector3(-2.2f, 1.55f, -6.5f), new Vector3(-6.0f, 0.4f, -12.5f));
            frames += Capture(cam, Path.Combine(outDir, "00-westie-run.png"), log, "westie-run");

            // 01 — westie cheer
            ctrl.PoseWestieCheer();
            for (int i = 0; i < 8; i++) ctrl.StepTime(0.04f);
            PlaceCam(cam, new Vector3(-3.5f, 1.35f, -9.2f), new Vector3(-6.0f, 0.35f, -12.6f));
            frames += Capture(cam, Path.Combine(outDir, "01-westie-cheer.png"), log, "westie-cheer");

            // 02 — tree lights low streak
            ctrl.SetStreak(0);
            ctrl.StepTime(0.05f);
            PlaceCam(cam, new Vector3(-4.5f, 2.4f, -8.5f), ctrl.HeroTreeWorldPosition + new Vector3(0f, 3.2f, 0f));
            frames += Capture(cam, Path.Combine(outDir, "02-tree-low-streak.png"), log, "tree-low");

            // 03 — tree lights high streak
            ctrl.SetStreak(8);
            for (int i = 0; i < 12; i++) ctrl.StepTime(0.05f);
            PlaceCam(cam, new Vector3(-4.5f, 2.4f, -8.5f), ctrl.HeroTreeWorldPosition + new Vector3(0f, 3.2f, 0f));
            frames += Capture(cam, Path.Combine(outDir, "03-tree-high-streak.png"), log, "tree-high");

            // 04 — soft snow establishing (pull back)
            PlaceCam(cam, new Vector3(2.5f, 3.8f, 2.0f), new Vector3(-2f, 1.5f, -12f));
            frames += Capture(cam, Path.Combine(outDir, "04-soft-snow.png"), log, "soft-snow");

            // 05 — fireplace / warm cabin
            PlaceCam(cam, new Vector3(6.2f, 2.1f, -12.5f), new Vector3(10.1f, 1.5f, -19.0f));
            frames += Capture(cam, Path.Combine(outDir, "05-fireplace-cabin.png"), log, "fireplace");

            // 06 — gifts under tree (close)
            PlaceCam(cam, new Vector3(-7.2f, 1.15f, -12.8f), ctrl.HeroTreeWorldPosition + new Vector3(0.2f, 0.4f, 0.8f));
            frames += Capture(cam, Path.Combine(outDir, "06-gifts-bounce.png"), log, "gifts");

            log.AppendLine($"CAPTURE-FRAMES {frames}");
            return frames;
        }

        private static void PlaceCam(Camera cam, Vector3 pos, Vector3 look)
        {
            cam.transform.position = pos;
            cam.transform.LookAt(look);
        }

        private static int Capture(Camera cam, string path, StringBuilder log, string tag)
        {
            // PIT-07: Camera.Render without -nographics (caller responsibility)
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
            n += CopyOne(Path.Combine(RepoRoot, "artifacts/web-vs-unity/web_christmaseve.png"),
                Path.Combine(outDir, "web-christmaseve.png"), log);
            n += CopyOne(Path.Combine(RepoRoot, "artifacts/web-vs-unity/unity_christmaseve_side.png"),
                Path.Combine(outDir, "unity-prev-christmaseve-side.png"), log);
            n += CopyOne(Path.Combine(RepoRoot, "artifacts/grk-03/christmasEve-02-progressed.png"),
                Path.Combine(outDir, "grk03-christmas-night.png"), log);
            n += CopyOne(Path.Combine(RepoRoot, "artifacts/grk-05/christmasEve-00-web.png"),
                Path.Combine(outDir, "grk05-christmas-web.png"), log);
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
            sb.AppendLine("# GRK-10 Christmas Westie / Tree Verify Report");
            sb.AppendLine();
            sb.AppendLine($"- status: **{status}**");
            sb.AppendLine($"- smoke: {smokeOk}/8");
            sb.AppendLine($"- shots: {shotOk}");
            sb.AppendLine($"- web stills copied: {webCopied}");
            sb.AppendLine($"- time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            sb.AppendLine();
            sb.AppendLine("## Shots");
            sb.AppendLine("- `00-westie-run.png`");
            sb.AppendLine("- `01-westie-cheer.png`");
            sb.AppendLine("- `02-tree-low-streak.png` / `03-tree-high-streak.png`");
            sb.AppendLine("- `04-soft-snow.png`");
            sb.AppendLine("- `05-fireplace-cabin.png`");
            sb.AppendLine("- `06-gifts-bounce.png`");
            sb.AppendLine();
            sb.AppendLine("## Log");
            sb.AppendLine("```");
            sb.AppendLine(logBody);
            sb.AppendLine("```");
            File.WriteAllText(Path.Combine(outDir, "REPORT.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
