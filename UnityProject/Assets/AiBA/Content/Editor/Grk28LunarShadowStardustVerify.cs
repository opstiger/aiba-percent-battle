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
    /// GRK-28 · Exclusive verifier for LunarCraterShadowStardustOverlay.
    /// Writes 720×1280 lunar wide + shadow contrast + stardust + earth halo frames to
    /// artifacts/grk-28/. Capture must NOT use -nographics (PIT-07).
    /// CRITICAL F5: does NOT call ApplyScoreProgression / SetShotProgress / SnapToProgress
    /// and does NOT ForceShow hare/eclipse just to stage a wonder photograph.
    /// Photographs the default/live lunar look (hard shadows, stardust, earth halo).
    /// </summary>
    public static class Grk28LunarShadowStardustVerify
    {
        private const int Width = 720;
        private const int Height = 1280;

        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run GRK-28 Lunar Shadow Stardust Verify")]
        public static void RunGrk28Menu() => RunGrk28();

        public static void RunGrk28()
        {
            // PIT-09: mute only in batchmode
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-28");
            Directory.CreateDirectory(outDir);
            var log = new StringBuilder();
            log.AppendLine("# GRK-28 lunar crater hard shadow / stardust / Earth blue halo verify");
            log.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            log.AppendLine($"webBaseline: {LunarCraterShadowStardustOverlay.WebBaseline}");
            log.AppendLine($"unity: {Application.unityVersion}");
            log.AppendLine($"batchMode={Application.isBatchMode}");
            log.AppendLine("PIT-04: LunarCraterWonderController left untouched; overlay composes only (no second hare/Earth/eclipse).");
            log.AppendLine("F5: NO ApplyScoreProgression / SetShotProgress / SnapToProgress / ForceShow eclipse or hare for pretty frames.");
            log.AppendLine("experience: 待复核 (engineering evidence only; no 1:1 completion claim)");
            log.AppendLine("camera: 01 uses Match-ish official game cam (Top of Key → hoop); 02/03/04 labeled DIAGNOSTIC");

            int pass = 0;
            int checks = 0;
            int frames = 0;

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ApplyLunarLightingBaseline();

            GameObject venueRoot = null;
            string loadPath = "fallback-proxy";
            var prefab = Resources.Load<GameObject>("AiBA/Venues/lunarCrater/lunarCrater_APlus");
            if (prefab != null)
            {
                venueRoot = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
                venueRoot.name = "lunarCrater_APlus_GRK28";
                loadPath = "APlus";
            }
            else
            {
                venueRoot = BuildProxyRegolith();
                loadPath = "proxy";
                log.AppendLine("WARN lunarCrater APlus prefab missing, using proxy regolith");
            }
            log.AppendLine($"loadPath={loadPath}");

            // Dark vacuum backdrop
            var sky = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sky.name = "GRK28_VacuumSkyProxy";
            sky.transform.localScale = Vector3.one * 480f;
            var skyCol = sky.GetComponent<Collider>();
            if (skyCol != null) UnityEngine.Object.DestroyImmediate(skyCol);
            var skyMat = new Material(Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default"))
            {
                color = new Color(0.01f, 0.012f, 0.03f)
            };
            var skyMr = sky.GetComponent<MeshRenderer>();
            skyMr.sharedMaterial = skyMat;
            skyMr.shadowCastingMode = ShadowCastingMode.Off;

            // F5: do NOT call LunarCraterWonderController.ForceActivateForVerify — that path
            // InviteHareNow + SetStreak ForceShows wonder stills. Do NOT feed
            // ProgressiveVenuesEvolutionController.SetShotProgress / SnapToProgress / ApplyScoreProgression.
            // Exclusive overlay corona uses Web earthrise coords when GRK-09 earth is not live.
            LunarCraterWonderController wonder = UnityEngine.Object.FindFirstObjectByType<LunarCraterWonderController>();
            log.AppendLine(
                wonder == null
                    ? "OBSERVE GRK-09: not ForceActivated (F5); exclusive halo at Web earth coords"
                    : $"OBSERVE GRK-09 live instance: hare={wonder.HasHare} earth={wonder.HasEarthrise} eclipseRead={wonder.EclipseRead:F3} (no progression feed)");

            var fxHost = new GameObject("GRK28_OverlayHost");
            var existing = UnityEngine.Object.FindFirstObjectByType<LunarCraterShadowStardustOverlay>();
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing.gameObject);
            var fx = fxHost.AddComponent<LunarCraterShadowStardustOverlay>();
            fx.ForceActivateForVerify(venueRoot != null ? venueRoot.transform : fxHost.transform);
            fx.WarmParticles(3.5f);
            log.AppendLine($"BIND earthHaloWorld={fx.EarthHaloWorld} wonderEarth={fx.WonderEarthObserved}");

            checks++;
            if (fx.IsBuilt && fx.IsActiveForLunar)
            { pass++; log.AppendLine("PASS overlay built+active on lunarCrater"); }
            else log.AppendLine($"FAIL overlay built={fx.IsBuilt} active={fx.IsActiveForLunar}");

            checks++;
            if (fx.CraterRockCount >= 4)
            { pass++; log.AppendLine($"PASS craterRimCasters={fx.CraterRockCount}"); }
            else log.AppendLine($"FAIL craterRimCasters={fx.CraterRockCount}");

            checks++;
            if (fx.StardustEmitterCount >= 1)
            { pass++; log.AppendLine($"PASS stardustEmitters={fx.StardustEmitterCount}"); }
            else log.AppendLine($"FAIL stardustEmitters={fx.StardustEmitterCount}");

            checks++;
            if (fx.EarthHaloShellCount >= 2)
            { pass++; log.AppendLine($"PASS earthHaloShells={fx.EarthHaloShellCount}"); }
            else log.AppendLine($"FAIL earthHaloShells={fx.EarthHaloShellCount}");

            checks++;
            if (fx.LightingKnifeEdgeApplied)
            { pass++; log.AppendLine("PASS knife-edge lighting applied (Hard shadows + low ambient)"); }
            else log.AppendLine("FAIL knife-edge lighting not applied");

            checks++;
            if (fx.EarthHaloShellCount >= 2)
            {
                pass++;
                log.AppendLine(
                    fx.WonderEarthObserved
                        ? "PASS earth halo shells bound to GRK-09 earthrise (compose, no second planet)"
                        : "PASS earth halo shells at Web earth coords (F5: GRK-09 not ForceActivated; no second planet albedo)");
            }
            else log.AppendLine("FAIL earth halo shells missing");

            // Pause freeze
            int before = fx.ResidualParticleCount;
            fx.SetPaused(true);
            for (int i = 0; i < 10; i++) fx.EditorCapturePump(0.05f);
            int mid = fx.ResidualParticleCount;
            checks++;
            if (mid <= before + 8)
            { pass++; log.AppendLine($"PASS pause-freeze particles before={before} mid={mid}"); }
            else log.AppendLine($"FAIL pause-freeze particles before={before} mid={mid}");
            fx.SetPaused(false);
            fx.WarmParticles(2.0f);

            // Leave hide
            fx.ForceDeactivateForVerify();
            checks++;
            if (!fx.IsActiveForLunar && fx.ResidualParticleCount == 0 && !fx.LightingKnifeEdgeApplied)
            { pass++; log.AppendLine("PASS leave HideRoot + lighting restore residualParticles=0"); }
            else log.AppendLine(
                $"FAIL leave active={fx.IsActiveForLunar} residual={fx.ResidualParticleCount} lit={fx.LightingKnifeEdgeApplied}");

            // Re-show for capture (still no eclipse progression)
            fx.ForceActivateForVerify(venueRoot != null ? venueRoot.transform : fxHost.transform);
            fx.WarmParticles(6.0f);
            for (int i = 0; i < 8; i++)
            {
                if (wonder != null) wonder.StepTime(0.05f);
                fx.EditorCapturePump(0.05f);
            }

            var camGo = new GameObject("Grk28Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.01f, 0.012f, 0.03f);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 520f;
            cam.allowHDR = false;
            cam.allowMSAA = false;

            // 01 — Match-ish official game camera (Top of Key → hoop). Not ForceShow wonder.
            cam.fieldOfView = 68f;
            cam.transform.position = new Vector3(0.15f, 3.35f, 4.8f);
            cam.transform.LookAt(new Vector3(0f, 2.55f, -8.0f), Vector3.up);
            frames += Capture(cam, Path.Combine(outDir, "01-lunar-matchcam-wide.png"), log,
                "Match-ish official game cam (Top of Key → hoop); default lunar look; NOT ForceShow eclipse/hare");

            // 02 — shadow contrast close-up on crater rim caster
            cam.fieldOfView = 42f;
            Vector3 rock = fx.PrimaryRockWorld;
            cam.transform.position = rock + new Vector3(2.8f, 1.6f, 3.2f);
            cam.transform.LookAt(rock + Vector3.up * 0.2f, Vector3.up);
            frames += Capture(cam, Path.Combine(outDir, "02-shadow-contrast-closeup-DIAGNOSTIC.png"), log,
                "shadow-contrast close-up DIAGNOSTIC (rim rock Hard umbra)");

            // 03 — stardust motes looking up into vacuum
            cam.fieldOfView = 55f;
            cam.transform.position = new Vector3(-1.5f, 4.2f, 2.5f);
            cam.transform.LookAt(fx.StardustWorld + new Vector3(4f, 6f, -10f), Vector3.up);
            frames += Capture(cam, Path.Combine(outDir, "03-stardust-motes-DIAGNOSTIC.png"), log,
                "stardust motes DIAGNOSTIC (high vacuum volume; not ground regolith dust)");

            // 04 — Earth atmospheric blue halo (default earthrise, no eclipse feed)
            cam.fieldOfView = 36f;
            Vector3 earth = fx.EarthHaloWorld;
            // Pull back along view so the soft corona ring is readable around the planet limb.
            cam.transform.position = earth + new Vector3(-18f, -6f, 42f);
            cam.transform.LookAt(earth, Vector3.up);
            frames += Capture(cam, Path.Combine(outDir, "04-earth-blue-halo-DIAGNOSTIC.png"), log,
                "earth blue halo DIAGNOSTIC (bound earth or Web coords + exclusive soft corona; NO eclipse progression)");

            // 05 — alternate wide from sideline (diagnostic)
            cam.fieldOfView = 62f;
            cam.transform.position = new Vector3(-9.2f, 4.0f, 3.5f);
            cam.transform.LookAt(new Vector3(0f, 2.2f, -6f), Vector3.up);
            frames += Capture(cam, Path.Combine(outDir, "05-lunar-sideline-wide-DIAGNOSTIC.png"), log,
                "sideline wide DIAGNOSTIC");

            frames += CopyWebStill(outDir, log);

            // Final leave hygiene
            fx.ForceDeactivateForVerify();
            checks++;
            if (!fx.LightingKnifeEdgeApplied)
            { pass++; log.AppendLine("PASS final lighting restored for other venues"); }
            else log.AppendLine("FAIL lighting still applied after deactivate");

            string result = pass == checks ? "PASS" : "FAIL";
            log.AppendLine($"RESULT {result} pass={pass}/{checks} frames={frames}");
            log.AppendLine("F5_COMPLIANCE: honored — no ApplyScoreProgression / wonder ForceShow for pretty frames.");
            log.AppendLine("experience: 待复核");
            File.WriteAllText(Path.Combine(outDir, "verify-report.txt"), log.ToString(), Encoding.UTF8);
            Debug.Log(log.ToString());
            if (pass != checks)
                throw new Exception($"GRK-28 verify {result} pass={pass}/{checks}");
        }

        private static void ApplyLunarLightingBaseline()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            // Slightly higher than final knife-edge so overlay delta is visible in logs / before ApplyLighting.
            RenderSettings.ambientLight = new Color(0.16f, 0.18f, 0.24f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.02f, 0.03f, 0.06f);
            RenderSettings.fogDensity = 0.01f;

            var keyGo = new GameObject("LunarKeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(38f, -25f, 0f);
            key.color = new Color(1f, 0.97f, 0.93f);
            key.intensity = 1.45f;
            key.shadows = LightShadows.Soft; // overlay will promote to Hard
        }

        private static GameObject BuildProxyRegolith()
        {
            var root = new GameObject("lunarCrater_ProxyRegolith");
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "proxy_regolith";
            ground.transform.SetParent(root.transform, false);
            ground.transform.localScale = new Vector3(4.5f, 1f, 5.5f);
            var mat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"))
            {
                color = new Color(0.44f, 0.45f, 0.47f)
            };
            ground.GetComponent<MeshRenderer>().sharedMaterial = mat;
            ground.GetComponent<MeshRenderer>().receiveShadows = true;
            return root;
        }

        private static int Capture(Camera cam, string path, StringBuilder log, string label)
        {
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply(false, false);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            log.AppendLine($"SHOT {Path.GetFileName(path)} ({Width}x{Height}) {label}");
            cam.targetTexture = prev;
            RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(rt);
            return 1;
        }

        private static int CopyWebStill(string outDir, StringBuilder log)
        {
            string[] candidates =
            {
                Path.Combine(RepoRoot, "artifacts/grk-09/web-lunarcrater.png"),
                Path.Combine(RepoRoot, "artifacts/grk-09/lunar-00-earthrise.png"),
                Path.Combine(RepoRoot, "artifacts/grk-17/web-ref-web_lunarcrater.png"),
                Path.Combine(RepoRoot, "artifacts/web-vs-unity/web_lunarcrater.png")
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                if (!File.Exists(candidates[i])) continue;
                string dest = Path.Combine(outDir, "web-ref-lunarCrater.png");
                File.Copy(candidates[i], dest, true);
                log.AppendLine($"WEB-STILL copied from {candidates[i]} → {dest} (browser capture not re-run this pass)");
                return 1;
            }
            log.AppendLine("WEB-STILL missing (no prior still found; browser capture blocked/not attempted)");
            return 0;
        }
    }
}
