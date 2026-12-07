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
    /// GRK-27 · Exclusive verifier for RainforestMossStreamVineOverlay.
    /// Writes 720×1280 rainforest wide + moss/stream/vine close-ups + AGY-S6 broadcast
    /// sightline-clear frame to artifacts/grk-27/. Capture must NOT use -nographics (PIT-07).
    /// Does not rewrite RainforestLifeAndMistController (PIT-04 compose only).
    /// </summary>
    public static class Grk27RainforestMossStreamVerify
    {
        private const int Width = 720;
        private const int Height = 1280;

        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run GRK-27 Rainforest Moss Stream Vine Verify")]
        public static void RunGrk27Menu() => RunGrk27();

        public static void RunGrk27()
        {
            // PIT-09: mute only in batchmode
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-27");
            Directory.CreateDirectory(outDir);
            var log = new StringBuilder();
            log.AppendLine("# GRK-27 rainforest moss wet sheen / stream reflection / vine breeze verify");
            log.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            log.AppendLine($"webBaseline: {RainforestMossStreamVineOverlay.WebBaseline}");
            log.AppendLine($"unity: {Application.unityVersion}");
            log.AppendLine($"batchMode={Application.isBatchMode}");
            log.AppendLine("PIT-04: RainforestLifeAndMistController left untouched; overlay composes only.");
            log.AppendLine("AGY-S6 keep-out: corridor x[-2.2,2.2] y[2.3,4.6] z[-8.2,4.0]; paint keep-out x[-3.2,3.2] z[-10.5,3.5] y<=3.8; moss/stream/vine at edges / far basin / high hangers.");
            log.AppendLine("experience: 待复核 (engineering evidence only; no 1:1 completion claim)");
            log.AppendLine("camera: 04 uses AGY-S6 broadcast→rim; others labeled DIAGNOSTIC");

            int pass = 0;
            int checks = 0;
            int frames = 0;

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ApplyRainforestLighting();

            GameObject venueRoot = null;
            string loadPath = "fallback-proxy";
            var prefab = Resources.Load<GameObject>("AiBA/Venues/rainforest/rainforest_APlus");
            if (prefab != null)
            {
                venueRoot = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
                venueRoot.name = "rainforest_APlus_GRK27";
                loadPath = "APlus";
            }
            else
            {
                venueRoot = BuildProxyCourt();
                loadPath = "proxy";
                log.AppendLine("WARN rainforest APlus prefab missing, using proxy court");
            }
            log.AppendLine($"loadPath={loadPath}");

            var sky = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sky.name = "GRK27_CanopySkyProxy";
            sky.transform.localScale = Vector3.one * 480f;
            var skyCol = sky.GetComponent<Collider>();
            if (skyCol != null) UnityEngine.Object.DestroyImmediate(skyCol);
            var skyMat = new Material(Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default"))
            {
                color = new Color(0.35f, 0.52f, 0.58f)
            };
            var skyMr = sky.GetComponent<MeshRenderer>();
            skyMr.sharedMaterial = skyMat;
            skyMr.shadowCastingMode = ShadowCastingMode.Off;

            // Existing GRK-11 life/mist — observe only; do not rewrite.
            var lifeHost = new GameObject("GRK27_LifeObserveHost");
            var life = lifeHost.AddComponent<RainforestLifeAndMistController>();
            life.ForceActivateForVerify(lifeHost.transform);

            var host = new GameObject("GRK27_CaptureHost");
            var fx = host.AddComponent<RainforestMossStreamVineOverlay>();
            fx.ForceActivateForVerify(host.transform);
            fx.WarmParticles(6.5f);

            checks++;
            if (fx.IsBuilt && fx.IsActiveForRainforest) { pass++; log.AppendLine("PASS overlay built+active"); }
            else log.AppendLine($"FAIL overlay built={fx.IsBuilt} active={fx.IsActiveForRainforest}");

            checks++;
            if (fx.MossPatchCount >= 6)
            { pass++; log.AppendLine($"PASS mossPatches={fx.MossPatchCount}"); }
            else log.AppendLine($"FAIL mossPatches={fx.MossPatchCount}");

            checks++;
            if (fx.StreamSegmentCount >= 3 && fx.StreamSparkleEmitterCount >= 1)
            { pass++; log.AppendLine($"PASS streamSeg={fx.StreamSegmentCount} sparkles={fx.StreamSparkleEmitterCount}"); }
            else log.AppendLine($"FAIL streamSeg={fx.StreamSegmentCount} sparkles={fx.StreamSparkleEmitterCount}");

            checks++;
            if (fx.VineStrandCount >= 3)
            { pass++; log.AppendLine($"PASS vineStrands={fx.VineStrandCount}"); }
            else log.AppendLine($"FAIL vineStrands={fx.VineStrandCount}");

            checks++;
            // Life controller still present / composed (god rays may be 0 if shader missing — still observe).
            if (life.IsBuilt)
            {
                pass++;
                log.AppendLine($"PASS life observed built godRays={life.GodRayCount} butterflies={life.ButterflyCount} mist={life.HasWaterfallMist} (overlay did not replace)");
            }
            else log.AppendLine("FAIL life controller missing");

            // Placement keep-out smoke: primary anchors must be safe.
            checks++;
            bool mossSafe = RainforestMossStreamVineOverlay.IsPlacementSightlineSafe(fx.PrimaryMossWorld);
            bool streamSafe = RainforestMossStreamVineOverlay.IsPlacementSightlineSafe(fx.PrimaryStreamWorld);
            bool vineSafe = RainforestMossStreamVineOverlay.IsPlacementSightlineSafe(fx.PrimaryVineWorld);
            if (mossSafe && streamSafe && vineSafe)
            { pass++; log.AppendLine($"PASS keep-out moss={fx.PrimaryMossWorld} stream={fx.PrimaryStreamWorld} vine={fx.PrimaryVineWorld}"); }
            else log.AppendLine($"FAIL keep-out mossSafe={mossSafe} streamSafe={streamSafe} vineSafe={vineSafe}");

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
            if (!fx.IsActiveForRainforest && fx.ResidualParticleCount == 0)
            { pass++; log.AppendLine("PASS leave HideRoot residualParticles=0"); }
            else log.AppendLine($"FAIL leave active={fx.IsActiveForRainforest} residual={fx.ResidualParticleCount}");

            // Re-show for capture
            fx.ForceActivateForVerify(host.transform);
            fx.WarmParticles(7.0f);
            if (life != null) life.ForceActivateForVerify(lifeHost.transform);

            var camGo = new GameObject("Grk27Cam");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.28f, 0.42f, 0.40f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 260f;
            cam.allowHDR = false;
            cam.allowMSAA = false;

            var grade = camGo.AddComponent<AiBAFilmicGrade>();
            grade.ApplyVenuePreset("rainforest");

            // 01 wide rainforest court — DIAGNOSTIC sideline, shows edge moss + vines context
            cam.fieldOfView = 58f;
            PlaceCam(cam, new Vector3(5.5f, 3.4f, 6.2f), new Vector3(-2f, 1.5f, -10f));
            frames += Capture(cam, Path.Combine(outDir, "01-rainforest-wide-DIAGNOSTIC.png"), log, "wide DIAGNOSTIC (not live official kickoff)");

            // 02 moss wet sheen close-up
            {
                Vector3 moss = fx.PrimaryMossWorld;
                cam.fieldOfView = 42f;
                PlaceCam(cam, moss + new Vector3(2.4f, 1.8f, 2.2f), moss + new Vector3(0f, 0.02f, -0.4f));
                frames += Capture(cam, Path.Combine(outDir, "02-moss-wet-sheen-DIAGNOSTIC.png"), log, $"moss-wet DIAGNOSTIC aim={moss}");
            }

            // 03 stream reflection close-up (may briefly dim dense APlus understory for water read)
            bool venueWasActive = venueRoot != null && venueRoot.activeSelf;
            {
                Vector3 stream = fx.PrimaryStreamWorld;
                if (venueRoot != null && stream.z < -20f) venueRoot.SetActive(false);
                cam.fieldOfView = 40f;
                PlaceCam(cam, stream + new Vector3(2.2f, 1.6f, 3.5f), stream + new Vector3(0f, 0.05f, -1f));
                frames += Capture(cam, Path.Combine(outDir, "03-stream-reflection-DIAGNOSTIC.png"), log, $"stream DIAGNOSTIC aim={stream}");
                if (venueRoot != null) venueRoot.SetActive(venueWasActive);
            }

            // 04 vine breeze close-up
            {
                Vector3 vine = fx.PrimaryVineWorld;
                // Keep venue; side-on mid height so hanging strand silhouette reads in canopy gaps.
                cam.fieldOfView = 40f;
                PlaceCam(cam, vine + new Vector3(4.2f, 0.2f, 3.0f), vine + new Vector3(0f, -2.8f, 0f));
                // Pump sway so still shows non-rest pose.
                for (int i = 0; i < 18; i++) fx.EditorCapturePump(0.05f);
                frames += Capture(cam, Path.Combine(outDir, "04-vine-breeze-DIAGNOSTIC.png"), log, $"vine DIAGNOSTIC aim={vine}");
            }

            // 05 AGY-S6 broadcast → rim — sightline must stay clear (official-style cam)
            cam.fieldOfView = 48f;
            PlaceCam(cam, RainforestLifeAndMistController.Agys6BroadcastCam, RainforestLifeAndMistController.Agys6Rim);
            frames += Capture(cam, Path.Combine(outDir, "05-agy-s6-broadcast-clear.png"), log, "agy-s6-broadcast OFFICIAL-STYLE sightline check");

            // 06 alternate wide opposite sideline
            cam.fieldOfView = 55f;
            PlaceCam(cam, new Vector3(-6.5f, 3.2f, 5.0f), new Vector3(2f, 2.0f, -12f));
            frames += Capture(cam, Path.Combine(outDir, "06-rainforest-wide-alt-DIAGNOSTIC.png"), log, "wide-alt DIAGNOSTIC");

            int webCopied = CopyWebStill(outDir, log);

            checks++;
            if (frames >= 5) { pass++; log.AppendLine($"PASS frames={frames} webCopied={webCopied}"); }
            else log.AppendLine($"FAIL frames={frames}");

            string status = pass == checks ? "PASS" : $"PARTIAL ({pass}/{checks})";
            log.AppendLine($"RESULT {status}");
            log.AppendLine("overlay-vs-left-alone:");
            log.AppendLine("  OVERLAY: wet moss ground quads + MPB gloss/emission sheen; creek reflective segs + foam sparkles + far pool; hanging vine strands with breeze sway");
            log.AppendLine("  LEFT ALONE (GRK-11 RainforestLifeAndMistController): canopy Tyndall god-rays, waterfall mist, butterflies, canopy-edge fireflies");
            log.AppendLine("  LEFT ALONE (GRK-03 ProgressiveVenuesEvolutionController): night/firefly cycle ownership");
            log.AppendLine("residuals: moss/stream = Standard MPB wet look not web custom mossNoise shader; vine = capsule+quad sway ≈ leafSway attribute not GPU skinning; stream flow = color/gloss pulse + particles not UV-scroll water shader; close-ups DIAGNOSTIC; 05 is AGY-S6 broadcast→rim staged (not live kickoff wonder ForceShow); no browser web recapture this run (reuse artifacts/grk-11 stills).");
            File.WriteAllText(Path.Combine(outDir, "verify-report.txt"), log.ToString(), new UTF8Encoding(false));
            Debug.Log($"[GRK-27] {status} → {outDir}\n{log}");

            if (Application.isBatchMode)
                EditorApplication.Exit(pass == checks ? 0 : 1);
        }

        private static void ApplyRainforestLighting()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.30f, 0.43f, 0.38f);
            RenderSettings.fogStartDistance = 18f;
            RenderSettings.fogEndDistance = 110f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.22f, 0.32f, 0.24f);

            var keyGo = new GameObject("RainforestKeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(42f, -28f, 0f);
            key.color = new Color(1f, 0.88f, 0.62f);
            key.intensity = 1.35f;
            key.shadows = LightShadows.Soft;

            var fillGo = new GameObject("RainforestFill");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.transform.rotation = Quaternion.Euler(55f, 140f, 0f);
            fill.color = new Color(0.35f, 0.55f, 0.48f);
            fill.intensity = 0.38f;
            fill.shadows = LightShadows.None;
        }

        private static GameObject BuildProxyCourt()
        {
            var root = new GameObject("rainforest_ProxyCourt_GRK27");
            var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.name = "ProxyFloor";
            plane.transform.SetParent(root.transform, false);
            plane.transform.localScale = new Vector3(4f, 1f, 5f);
            var mat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"))
            {
                color = new Color(0.28f, 0.38f, 0.26f)
            };
            plane.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return root;
        }

        private static void PlaceCam(Camera cam, Vector3 pos, Vector3 look)
        {
            cam.transform.position = pos;
            cam.transform.LookAt(look);
        }

        private static int Capture(Camera cam, string path, StringBuilder log, string tag)
        {
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = prev;
            RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(rt);
            var fi = new FileInfo(path);
            log.AppendLine($"FRAME {tag} → {Path.GetFileName(path)} bytes={fi.Length}");
            return 1;
        }

        private static int CopyWebStill(string outDir, StringBuilder log)
        {
            string[] candidates =
            {
                Path.Combine(RepoRoot, "artifacts/grk-11/web-rainforest.png"),
                Path.Combine(RepoRoot, "artifacts/grk-11/grk05-rainforest-web.png"),
                Path.Combine(RepoRoot, "artifacts/grk-17/web-ref-rainforest-00-web.png"),
                Path.Combine(RepoRoot, "artifacts/grk-17/web-ref-web_rainforest.png"),
            };
            int copied = 0;
            for (int i = 0; i < candidates.Length; i++)
            {
                if (!File.Exists(candidates[i])) continue;
                string dest = Path.Combine(outDir, i == 0 ? "web-ref-rainforest.png" : $"web-ref-rainforest-{i}.png");
                File.Copy(candidates[i], dest, true);
                log.AppendLine($"WEB-STILL copied {Path.GetFileName(candidates[i])} → {Path.GetFileName(dest)} (reuse; no browser recapture)");
                copied++;
                if (copied >= 2) break;
            }
            if (copied == 0) log.AppendLine("WEB-STILL none found under artifacts/grk-11|grk-17");
            return copied;
        }
    }
}
