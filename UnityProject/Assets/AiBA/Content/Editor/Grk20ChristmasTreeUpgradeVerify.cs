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
    /// GRK-20 · Christmas tree crown upgrade verify (Marvis visual QA).
    /// Captures 720×1280 before-labeled baseline copies + after close-ups into artifacts/grk-20/.
    /// PIT-07: caller must NOT pass -nographics for capture. PIT-09: mute only in batchmode.
    /// </summary>
    public static class Grk20ChristmasTreeUpgradeVerify
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run GRK-20 Christmas Tree Upgrade Verify")]
        public static void RunGrk20()
        {
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-20");
            Directory.CreateDirectory(outDir);

            var log = new StringBuilder();
            log.AppendLine("# GRK-20 christmasEve tree crown upgrade verify");
            log.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            log.AppendLine($"unity: {Application.unityVersion}");
            log.AppendLine($"batchMode={Application.isBatchMode}");

            int smokeOk = 0;
            int shotOk = 0;
            int baselineOk = 0;
            try { smokeOk = RunApiSmoke(log); }
            catch (Exception ex) { log.AppendLine($"FAIL smoke: {ex}"); Debug.LogError(ex); }
            try { baselineOk = EnsureBaselineLabeled(outDir, log); }
            catch (Exception ex) { log.AppendLine($"FAIL baseline: {ex}"); Debug.LogError(ex); }
            try { shotOk = CaptureViews(outDir, log); }
            catch (Exception ex) { log.AppendLine($"FAIL shots: {ex}"); Debug.LogError(ex); }

            int webCopied = CopyWebStills(outDir, log);
            bool pass = smokeOk >= 5 && shotOk >= 4 && baselineOk >= 1;
            string status = pass
                ? "PASS"
                : $"PARTIAL (smoke={smokeOk}/6 shots={shotOk} baseline={baselineOk} web={webCopied})";

            File.WriteAllText(Path.Combine(outDir, "verify-log.txt"), log.ToString(), new UTF8Encoding(false));
            WriteReport(outDir, status, log.ToString(), smokeOk, shotOk, baselineOk, webCopied);
            Debug.Log($"[GRK-20] {status} → {outDir}");
            if (Application.isBatchMode)
                EditorApplication.Exit(pass ? 0 : 2);
        }

        private static int RunApiSmoke(StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int ok = 0;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.AddComponent<Camera>().backgroundColor = new Color(0.05f, 0.08f, 0.14f);

            var host = new GameObject("GRK20_ApiSmokeHost");
            var ctrl = UnityEngine.Object.FindFirstObjectByType<ChristmasWestieAndTreeController>();
            if (ctrl == null) ctrl = host.AddComponent<ChristmasWestieAndTreeController>();
            ctrl.ForceActivateForVerify(host.transform);

            if (ctrl.IsBuilt) { ok++; log.AppendLine("SMOKE-OK IsBuilt"); }
            else log.AppendLine("SMOKE-FAIL IsBuilt");

            if (ctrl.HasHeroTree && ctrl.TreeBulbCount >= 40)
            { ok++; log.AppendLine($"SMOKE-OK HasHeroTree bulbs={ctrl.TreeBulbCount}"); }
            else log.AppendLine($"SMOKE-FAIL HasHeroTree bulbs={ctrl.TreeBulbCount}");

            if (ctrl.HasUpgradedPineCrown)
            { ok++; log.AppendLine($"SMOKE-OK HasUpgradedPineCrown layers={ctrl.PineNeedleLayerCount}"); }
            else log.AppendLine($"SMOKE-FAIL HasUpgradedPineCrown layers={ctrl.PineNeedleLayerCount}");

            if (ctrl.HasGoldStarMesh)
            { ok++; log.AppendLine("SMOKE-OK HasGoldStarMesh"); }
            else log.AppendLine("SMOKE-FAIL HasGoldStarMesh");

            // Ensure no leftover stacked-cylinder needle primitives under hero tree
            int cylNeedles = 0;
            if (ctrl.HasHeroTree)
            {
                var tree = GameObject.Find("GRK10_HeroChristmasTree");
                if (tree != null)
                {
                    foreach (Transform t in tree.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name.StartsWith("TreeNeedles_", StringComparison.Ordinal))
                            cylNeedles++;
                    }
                }
            }
            if (cylNeedles == 0)
            { ok++; log.AppendLine("SMOKE-OK no legacy TreeNeedles_* cylinders"); }
            else log.AppendLine($"SMOKE-FAIL legacy cylinder needles still present count={cylNeedles}");

            var pine = GameObject.Find("TreePineNeedles_GRK20");
            var snow = GameObject.Find("TreePineSnowEdges_GRK20");
            var star = GameObject.Find("TreeStar_GRK20");
            if (pine != null && snow != null && star != null)
            { ok++; log.AppendLine("SMOKE-OK pine+snow+star GameObjects present"); }
            else log.AppendLine($"SMOKE-FAIL pine={pine != null} snow={snow != null} star={star != null}");

            log.AppendLine($"SMOKE-SCORE {ok}/6");
            return ok;
        }

        private static int EnsureBaselineLabeled(string outDir, StringBuilder log)
        {
            int n = 0;
            n += CopyOne(
                Path.Combine(RepoRoot, "artifacts/grk-10/00-westie-run.png"),
                Path.Combine(outDir, "00-before-baseline-westie-run.png"), log);
            n += CopyOne(
                Path.Combine(RepoRoot, "artifacts/grk-10/02-tree-low-streak.png"),
                Path.Combine(outDir, "00-before-baseline-tree-wide.png"), log);
            n += CopyOne(
                Path.Combine(RepoRoot, "artifacts/grk-10/03-tree-high-streak.png"),
                Path.Combine(outDir, "00-before-baseline-tree-high.png"), log);
            log.AppendLine($"BASELINE-LABELED {n}");
            return n;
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
                venueRoot.name = "christmasEve_APlus_GRK20";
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
            sky.name = "GRK20_NightSkyProxy";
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

            var host = new GameObject("GRK20_VerifyHost");
            var ctrl = UnityEngine.Object.FindFirstObjectByType<ChristmasWestieAndTreeController>();
            if (ctrl == null) ctrl = host.AddComponent<ChristmasWestieAndTreeController>();
            ctrl.RequestRebuild();
            ctrl.ForceActivateForVerify(host.transform);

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
            cam.fieldOfView = 55f;

            var grade = camGo.AddComponent<AiBAFilmicGrade>();
            grade.ApplyVenuePreset("christmasEve");

            log.AppendLine(
                $"CAPTURE christmas load={loadPath} pine={ctrl.HasUpgradedPineCrown} " +
                $"layers={ctrl.PineNeedleLayerCount} star={ctrl.HasGoldStarMesh} " +
                $"bulbs={ctrl.TreeBulbCount} gifts={ctrl.GiftCount}");

            int frames = 0;
            Vector3 tree = ctrl.HeroTreeWorldPosition;

            // After — full tree establishing (same angle family as GRK-10 tree shots)
            ctrl.SetStreak(6);
            for (int i = 0; i < 12; i++) ctrl.StepTime(0.05f);
            PlaceCam(cam, new Vector3(-4.5f, 2.4f, -8.5f), tree + new Vector3(0f, 3.2f, 0f));
            frames += Capture(cam, Path.Combine(outDir, "01-after-tree-wide.png"), log, "after-wide");

            // After — close-up mid crown (needles + snow edges + spiral lights)
            PlaceCam(cam, new Vector3(-6.4f, 3.1f, -12.6f), tree + new Vector3(0.1f, 3.4f, 0.2f));
            frames += Capture(cam, Path.Combine(outDir, "02-after-crown-closeup.png"), log, "after-crown");

            // After — star close-up
            PlaceCam(cam, new Vector3(-7.3f, 6.2f, -13.4f), tree + new Vector3(0.12f, 6.85f, -0.02f));
            frames += Capture(cam, Path.Combine(outDir, "03-after-star-closeup.png"), log, "after-star");

            // After — base + spiral lights / gifts
            PlaceCam(cam, new Vector3(-6.8f, 1.4f, -12.2f), tree + new Vector3(0.2f, 1.2f, 0.6f));
            frames += Capture(cam, Path.Combine(outDir, "04-after-base-spiral.png"), log, "after-base");

            // After — side silhouette (proves non-cylinder taper)
            PlaceCam(cam, new Vector3(-12.2f, 3.0f, -15.5f), tree + new Vector3(0f, 3.4f, 0f));
            frames += Capture(cam, Path.Combine(outDir, "05-after-silhouette.png"), log, "after-silhouette");

            // High streak pulse for light spiral readability
            ctrl.SetStreak(9);
            for (int i = 0; i < 14; i++) ctrl.StepTime(0.05f);
            PlaceCam(cam, new Vector3(-5.2f, 2.8f, -9.8f), tree + new Vector3(0f, 3.5f, 0f));
            frames += Capture(cam, Path.Combine(outDir, "06-after-lights-high.png"), log, "after-lights");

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
            n += CopyOne(Path.Combine(RepoRoot, "artifacts/grk-10/00-westie-run.png"),
                Path.Combine(outDir, "grk10-before-reference.png"), log);
            return n;
        }

        private static int CopyOne(string src, string dst, StringBuilder log)
        {
            if (!File.Exists(src))
            {
                log.AppendLine($"COPY-MISS {src}");
                return 0;
            }
            File.Copy(src, dst, true);
            log.AppendLine($"COPY-OK {Path.GetFileName(src)} → {Path.GetFileName(dst)}");
            return 1;
        }

        private static void WriteReport(
            string outDir, string status, string logBody,
            int smokeOk, int shotOk, int baselineOk, int webCopied)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# GRK-20 Christmas Tree Upgrade Verify Report");
            sb.AppendLine();
            sb.AppendLine($"- status: **{status}**");
            sb.AppendLine($"- smoke: {smokeOk}/6");
            sb.AppendLine($"- after shots: {shotOk}");
            sb.AppendLine($"- labeled baseline stills: {baselineOk}");
            sb.AppendLine($"- web/ref copies: {webCopied}");
            sb.AppendLine($"- time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            sb.AppendLine();
            sb.AppendLine("## Before (labeled GRK-10 baseline)");
            sb.AppendLine("- `00-before-baseline-westie-run.png`");
            sb.AppendLine("- `00-before-baseline-tree-wide.png`");
            sb.AppendLine("- `00-before-baseline-tree-high.png`");
            sb.AppendLine();
            sb.AppendLine("## After (this run)");
            sb.AppendLine("- `01-after-tree-wide.png`");
            sb.AppendLine("- `02-after-crown-closeup.png`");
            sb.AppendLine("- `03-after-star-closeup.png`");
            sb.AppendLine("- `04-after-base-spiral.png`");
            sb.AppendLine("- `05-after-silhouette.png`");
            sb.AppendLine("- `06-after-lights-high.png`");
            sb.AppendLine();
            sb.AppendLine("## Log");
            sb.AppendLine("```");
            sb.AppendLine(logBody);
            sb.AppendLine("```");
            File.WriteAllText(Path.Combine(outDir, "grk-20-verify.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
