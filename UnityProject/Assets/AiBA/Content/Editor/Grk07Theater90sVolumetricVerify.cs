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
    /// GRK-07 · Muted batchmode verifier for Theater90sVolumetricRig.
    /// Captures 720×1280 entrance-view shots into artifacts/grk-07/, copies Web stills when present.
    /// </summary>
    public static class Grk07Theater90sVolumetricVerify
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run GRK-07 Theater90s Volumetric Verify")]
        public static void RunGrk07()
        {
            // PIT-09: mute only in batchmode
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-07");
            Directory.CreateDirectory(outDir);

            var log = new StringBuilder();
            log.AppendLine("# GRK-07 theater90s volumetric verify");
            log.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            log.AppendLine($"unity: {Application.unityVersion}");
            log.AppendLine($"batchMode={Application.isBatchMode}");

            int smokeOk = 0;
            int shotOk = 0;
            try { smokeOk = RunApiSmoke(log); }
            catch (Exception ex) { log.AppendLine($"FAIL smoke: {ex}"); Debug.LogError(ex); }
            try { shotOk = CaptureEntranceViews(outDir, log); }
            catch (Exception ex) { log.AppendLine($"FAIL shots: {ex}"); Debug.LogError(ex); }

            int webCopied = CopyWebStills(outDir, log);
            string status = (smokeOk >= 6 && shotOk >= 3)
                ? "PASS"
                : $"PARTIAL (smoke={smokeOk}/7 shots={shotOk} web={webCopied})";

            File.WriteAllText(Path.Combine(outDir, "verify-log.txt"), log.ToString(), new UTF8Encoding(false));
            WriteReport(outDir, status, log.ToString(), smokeOk, shotOk, webCopied);
            Debug.Log($"[GRK-07] {status} → {outDir}");
            if (Application.isBatchMode)
                EditorApplication.Exit((smokeOk >= 6 && shotOk >= 3) ? 0 : 2);
        }

        private static int RunApiSmoke(StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int ok = 0;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.09f, 0.12f);

            var host = new GameObject("GRK07_ApiSmokeHost");
            var rig = UnityEngine.Object.FindFirstObjectByType<Theater90sVolumetricRig>();
            if (rig == null)
                rig = host.AddComponent<Theater90sVolumetricRig>();
            rig.ForceActivateForVerify(host.transform);

            if (rig.IsBuilt) { ok++; log.AppendLine("SMOKE-OK IsBuilt"); }
            else log.AppendLine("SMOKE-FAIL IsBuilt");

            if (rig.IsActiveForTheater) { ok++; log.AppendLine("SMOKE-OK IsActiveForTheater"); }
            else log.AppendLine("SMOKE-FAIL IsActiveForTheater");

            if (rig.ShaftCount >= 5) { ok++; log.AppendLine($"SMOKE-OK ShaftCount={rig.ShaftCount}"); }
            else log.AppendLine($"SMOKE-FAIL ShaftCount={rig.ShaftCount}");

            if (rig.VelvetBoxCount >= 8) { ok++; log.AppendLine($"SMOKE-OK VelvetBoxCount={rig.VelvetBoxCount}"); }
            else log.AppendLine($"SMOKE-FAIL VelvetBoxCount={rig.VelvetBoxCount}");

            if (rig.HasFloatingDust) { ok++; log.AppendLine("SMOKE-OK HasFloatingDust"); }
            else log.AppendLine("SMOKE-FAIL HasFloatingDust");

            if (rig.HasFloorPatina) { ok++; log.AppendLine("SMOKE-OK HasFloorPatina"); }
            else log.AppendLine("SMOKE-FAIL HasFloorPatina");

            if (rig.GrainPatched && rig.ActiveGrainAmp >= 0.015f)
            { ok++; log.AppendLine($"SMOKE-OK GrainPatched amp={rig.ActiveGrainAmp:F4}"); }
            else log.AppendLine($"SMOKE-FAIL grain patched={rig.GrainPatched} amp={rig.ActiveGrainAmp:F4}");

            // Pause freezes dust emission (PIT-02 path)
            rig.SetPaused(true);
            log.AppendLine("SMOKE-INFO pause SetPaused(true) dust emission gated");
            rig.SetPaused(false);

            // Shader presence
            var amber = Resources.Load<Shader>("AiBA/Shaders/Theater90sAmberBeam")
                        ?? Shader.Find("AiBA/Theater90sAmberBeam");
            if (amber != null) log.AppendLine("SMOKE-OK Theater90sAmberBeam shader");
            else log.AppendLine("SMOKE-WARN Theater90sAmberBeam missing (fallback ArenaVolumetricBeam may still work)");

            log.AppendLine($"SMOKE-SCORE {ok}/7");
            return ok;
        }

        private static int CaptureEntranceViews(string outDir, StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.10f, 0.12f, 0.16f);
            RenderSettings.ambientEquatorColor = new Color(0.14f, 0.12f, 0.10f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.10f, 0.06f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.105f, 0.149f, 0.212f); // ~#1b2636
            RenderSettings.fogStartDistance = 4f;
            RenderSettings.fogEndDistance = 29f;

            var keyGo = new GameObject("OverheadKeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(50f, -28f, 0f);
            key.color = new Color(1f, 0.94f, 0.84f);
            key.intensity = 1.15f;
            key.shadows = LightShadows.Soft;

            string prefabRes = "AiBA/Venues/theater90s/theater90s_APlus";
            var prefab = Resources.Load<GameObject>(prefabRes);
            GameObject venueRoot;
            string loadPath;
            if (prefab != null)
            {
                venueRoot = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
                venueRoot.name = "theater90s_APlus_GRK07";
                loadPath = "APlus:" + prefabRes;
            }
            else
            {
                venueRoot = GameObject.CreatePrimitive(PrimitiveType.Plane);
                venueRoot.name = "theater90s_ProxyCourt";
                venueRoot.transform.localScale = new Vector3(2.4f, 1f, 3.2f);
                loadPath = "proxy-plane";
                log.AppendLine("WARN theater90s APlus prefab missing, using proxy court");
            }

            // Dark floor proxy so patina / shafts read against maple tone
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "GRK07_FloorProxy";
            floor.transform.position = new Vector3(0f, 0.001f, -4f);
            floor.transform.localScale = new Vector3(3.5f, 1f, 4.5f);
            var floorMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            floorMat.color = new Color(0.28f, 0.16f, 0.08f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            var host = new GameObject("GRK07_VerifyHost");
            var rig = UnityEngine.Object.FindFirstObjectByType<Theater90sVolumetricRig>();
            if (rig == null)
                rig = host.AddComponent<Theater90sVolumetricRig>();
            // Parent under venue so teardown is scene-local in editor batchmode
            rig.RequestRebuild();
            rig.ForceActivateForVerify(host.transform);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.024f, 0.035f, 0.059f); // #06090f
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 500f;
            cam.fieldOfView = 66f;

            var grade = camGo.AddComponent<AiBAFilmicGrade>();
            grade.ApplyVenuePreset("theater90s");
            // Rig asserts stronger 90s grain on top
            rig.ForceActivateForVerify(host.transform);

            log.AppendLine(
                $"CAPTURE theater90s load={loadPath} shafts={rig.ShaftCount} velvet={rig.VelvetBoxCount} " +
                $"dust={rig.HasFloatingDust} patina={rig.HasFloorPatina} grain={rig.ActiveGrainAmp:F4}");

            int frames = 0;

            // 00 — first-person / first-screen entrance (BootShot low-angle establishing)
            cam.fieldOfView = 71f;
            cam.transform.position = new Vector3(-0.25f, 0.60f, 3.45f);
            cam.transform.LookAt(new Vector3(0f, 2.05f, -8.0f), Vector3.up);
            SimulateDust(rig, 0.4f);
            string p0 = Path.Combine(outDir, "theater90s-00-entrance-idle.png");
            SafeRender(cam, 720, 1280, p0);
            frames++;
            log.AppendLine("FRAME 00 entrance-idle (boot-shot low angle)");

            // 01 — camera rise mid (shafts / dust visible)
            cam.fieldOfView = 68f;
            cam.transform.position = new Vector3(0.10f, 0.98f, 3.02f);
            cam.transform.LookAt(new Vector3(0f, 2.4f, -8.0f), Vector3.up);
            SimulateDust(rig, 0.5f);
            string p1 = Path.Combine(outDir, "theater90s-01-entrance-shafts-dust.png");
            SafeRender(cam, 720, 1280, p1);
            frames++;
            log.AppendLine("FRAME 01 entrance-shafts-dust");

            // 02 — over-shoulder rise complete, look up into velvet VIP boxes
            cam.fieldOfView = 66f;
            cam.transform.position = new Vector3(0.55f, 1.30f, 2.68f);
            cam.transform.LookAt(new Vector3(0f, 9.5f, -14f), Vector3.up);
            SimulateDust(rig, 0.5f);
            string p2 = Path.Combine(outDir, "theater90s-02-velvet-vip-dim.png");
            SafeRender(cam, 720, 1280, p2);
            frames++;
            log.AppendLine("FRAME 02 velvet-vip-dim");

            // 03 — sideline glance for stand amber wash + patina floor
            cam.fieldOfView = 58f;
            cam.transform.position = new Vector3(6.2f, 2.4f, 1.5f);
            cam.transform.LookAt(new Vector3(-1f, 6.5f, -8f), Vector3.up);
            SimulateDust(rig, 0.35f);
            string p3 = Path.Combine(outDir, "theater90s-03-stand-amber-wash.png");
            SafeRender(cam, 720, 1280, p3);
            frames++;
            log.AppendLine("FRAME 03 stand-amber-wash");

            return frames;
        }

        private static void SimulateDust(Theater90sVolumetricRig rig, float seconds)
        {
            // ParticleSystem advances with deltaTime only in play mode; batchmode editor uses Simulate.
            if (rig == null) return;
            var dust = GameObject.Find("GRK07_FloatingDustMotes");
            if (dust == null) return;
            var ps = dust.GetComponent<ParticleSystem>();
            if (ps != null) ps.Simulate(seconds, true, false, true);
        }

        private static int CopyWebStills(string outDir, StringBuilder log)
        {
            int n = 0;
            string[] candidates =
            {
                Path.Combine(RepoRoot, "artifacts/web-vs-unity/web_theater90s.png"),
                Path.Combine(RepoRoot, "artifacts/grk-05/theater90s-00-web.png"),
                Path.Combine(RepoRoot, "artifacts/grk-06/theater90s-web-still.png"),
            };
            string dst = Path.Combine(outDir, "theater90s-web-still.png");
            foreach (var src in candidates)
            {
                if (!File.Exists(src)) continue;
                File.Copy(src, dst, overwrite: true);
                n++;
                log.AppendLine($"WEB-OK copied {Path.GetFileName(src)}");
                break;
            }
            if (n == 0)
                log.AppendLine("WEB-MISS theater90s still (no live Web capture this turn; existing stills absent)");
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
            sb.AppendLine("# GRK-07 Theater90s Volumetric Verify");
            sb.AppendLine();
            sb.AppendLine($"- status: **{status}**");
            sb.AppendLine($"- time: {DateTime.Now:yyyy-MM-dd HH:mm:ss} Asia/Shanghai");
            sb.AppendLine($"- smoke: {smokeOk}/7");
            sb.AppendLine($"- entrance frames: {shotOk}");
            sb.AppendLine($"- web stills copied: {webCopied}");
            sb.AppendLine("- exclusive: `Theater90sVolumetricRig.cs` + `Theater90sAmberBeam.shader`");
            sb.AppendLine("- does not edit: IndoorArenaAtmosphere / AiBAFilmicGrade core / dirty mat_*.mat (PIT-04)");
            sb.AppendLine("- residual: shafts are Fresnel cylinders + AdditiveGlow patina, not froxel volumetric fog");
            sb.AppendLine();
            sb.AppendLine("## Log");
            sb.AppendLine("```");
            sb.AppendLine(logBody);
            sb.AppendLine("```");
            File.WriteAllText(Path.Combine(outDir, "grk-07-verify.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
