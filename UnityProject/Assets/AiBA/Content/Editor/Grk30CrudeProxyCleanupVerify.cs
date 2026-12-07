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
    /// GRK-30 · Crude proxy silhouette cleanup verify.
    /// 720×1280 real Camera.Render shots for 7 flagship venues into artifacts/grk-30/.
    /// F5: does NOT hand-feed ApplyScoreProgression / Force* wonder thresholds just to photograph
    /// a state that never happens in a match. Props are built at idle / natural ForceActivate
    /// geometry only. Close-ups are labeled diagnostic. PIT-07: no -nographics on capture.
    /// </summary>
    public static class Grk30CrudeProxyCleanupVerify
    {
        private const int Width = 720;
        private const int Height = 1280;

        private static readonly VenuePresetKind[] Primaries =
        {
            VenuePresetKind.Indoor,
            VenuePresetKind.Theater90s,
            VenuePresetKind.LunarCrater,
            VenuePresetKind.FlowerCourt,
            VenuePresetKind.WalkingCastle,
            VenuePresetKind.Rainforest,
            VenuePresetKind.ChristmasEve
        };

        private static string RepoRoot
        {
            get
            {
                string data = Application.dataPath.Replace('\\', '/');
                return Directory.GetParent(data)?.Parent?.FullName?.Replace('\\', '/') ?? data;
            }
        }

        [MenuItem("AiBA/Venues/Run GRK-30 Crude Proxy Cleanup Verify")]
        public static void RunGrk30Menu() => RunGrk30();

        public static void RunGrk30()
        {
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-30");
            Directory.CreateDirectory(outDir);
            var log = new StringBuilder();
            log.AppendLine($"# GRK-30 crude proxy cleanup verify");
            log.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            log.AppendLine($"unity: {Application.unityVersion}");
            log.AppendLine($"batchMode={Application.isBatchMode}");
            log.AppendLine("F5: no ApplyScoreProgression / Force wonder threshold hand-feed for pretty frames.");

            int smoke = 0;
            int shots = 0;
            int web = 0;
            try { smoke = RunSmoke(log); }
            catch (Exception ex) { log.AppendLine($"FAIL smoke: {ex}"); Debug.LogError(ex); }
            try { web = CopyWebStills(outDir, log); }
            catch (Exception ex) { log.AppendLine($"FAIL web: {ex}"); }
            try { shots = CaptureAllVenues(outDir, log); }
            catch (Exception ex) { log.AppendLine($"FAIL shots: {ex}"); Debug.LogError(ex); }

            bool pass = smoke >= 8 && shots >= 7;
            string status = pass ? "PASS" : $"PARTIAL (smoke={smoke} shots={shots}/7 web={web})";
            log.AppendLine($"RESULT {status}");
            File.WriteAllText(Path.Combine(outDir, "verify-log.txt"), log.ToString(), new UTF8Encoding(false));
            WriteReport(outDir, status, log.ToString(), smoke, shots, web);
            Debug.Log($"[GRK-30] {status} → {outDir}");
            if (Application.isBatchMode)
                EditorApplication.Exit(pass ? 0 : 2);
        }

        private static int RunSmoke(StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int ok = 0;

            // Christmas — tree crown must stay upgraded; gifts/cabin/westie GRK-30 flags
            {
                var host = new GameObject("GRK30_SmokeChristmas");
                var fx = host.AddComponent<ChristmasWestieAndTreeController>();
                fx.ForceActivateForVerify(host.transform);
                if (fx.HasUpgradedPineCrown && fx.PineNeedleLayerCount >= 8)
                { ok++; log.AppendLine($"SMOKE-OK christmas pine crown layers={fx.PineNeedleLayerCount} (no 5-cylinder stack)"); }
                else log.AppendLine("SMOKE-FAIL christmas pine crown missing");

                if (fx.HasGrk30GiftSilhouette)
                { ok++; log.AppendLine($"SMOKE-OK christmas gifts rounded+bow gifts={fx.GiftCount}"); }
                else log.AppendLine("SMOKE-FAIL christmas gift silhouette");

                if (fx.HasGrk30CabinSilhouette)
                { ok++; log.AppendLine("SMOKE-OK christmas cabin pitched+tapered chimney"); }
                else log.AppendLine("SMOKE-FAIL christmas cabin silhouette");

                if (fx.HasGrk30WestieSilhouette)
                { ok++; log.AppendLine("SMOKE-OK christmas westie oval fluff"); }
                else log.AppendLine("SMOKE-FAIL christmas westie silhouette");

                // Ensure no leftover TreeNeedles_* cylinder children
                int cylNeedles = 0;
                if (fx.FxRoot != null)
                {
                    foreach (var t in fx.FxRoot.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name.StartsWith("TreeNeedles_", StringComparison.Ordinal) &&
                            !t.name.Contains("GRK20"))
                            cylNeedles++;
                    }
                }
                if (cylNeedles == 0)
                { ok++; log.AppendLine("SMOKE-OK no legacy TreeNeedles_* cylinder stack"); }
                else log.AppendLine($"SMOKE-FAIL legacy TreeNeedles count={cylNeedles}");
                UnityEngine.Object.DestroyImmediate(host);
            }

            // Lunar hare
            {
                var host = new GameObject("GRK30_SmokeLunar");
                var fx = host.AddComponent<LunarCraterWonderController>();
                fx.ForceActivateForVerify(host.transform);
                if (fx.HasGrk30HareSilhouette)
                { ok++; log.AppendLine("SMOKE-OK lunar hare oval+tapered ears"); }
                else log.AppendLine("SMOKE-FAIL lunar hare silhouette");
                UnityEngine.Object.DestroyImmediate(host);
            }

            // Court props (indoor)
            {
                var host = new GameObject("GRK30_SmokeProps");
                var fx = host.AddComponent<CourtPropsDetailEnhancer>();
                fx.ForceActivateForVerify(VenuePresetKind.Indoor);
                if (fx.HasGrk30PropsSilhouette)
                { ok++; log.AppendLine("SMOKE-OK indoor rounded lightbox/tech/scoreboard"); }
                else log.AppendLine("SMOKE-FAIL indoor props silhouette");
                UnityEngine.Object.DestroyImmediate(host);
            }

            // Crowd
            {
                var host = new GameObject("GRK30_SmokeCrowd");
                var fx = host.AddComponent<CourtsideCrowdBenchEnhancer>();
                fx.ForceActivateForVerify(VenuePresetKind.Indoor);
                if (fx.HasGrk30CrowdSilhouette)
                { ok++; log.AppendLine($"SMOKE-OK indoor crowd capsule actors={fx.ActorCount}"); }
                else log.AppendLine("SMOKE-FAIL crowd silhouette");
                UnityEngine.Object.DestroyImmediate(host);
            }

            // Rainforest life
            {
                var host = new GameObject("GRK30_SmokeRain");
                var fx = host.AddComponent<RainforestLifeAndMistController>();
                fx.ForceActivateForVerify(host.transform);
                if (fx.HasGrk30LifeSilhouette)
                { ok++; log.AppendLine($"SMOKE-OK rainforest oval butterflies={fx.ButterflyCount}"); }
                else log.AppendLine("SMOKE-FAIL rainforest life silhouette");
                UnityEngine.Object.DestroyImmediate(host);
            }

            // Helper mesh API
            {
                var m1 = Grk30ProceduralSilhouette.RoundedBox(1f, 1f, 1f, 0.1f);
                var m2 = Grk30ProceduralSilhouette.PitchedRoof(1f, 0.5f, 1f);
                var m3 = Grk30ProceduralSilhouette.TaperedEar(0.2f, 0.06f, 0.02f, 0.03f);
                if (m1 != null && m1.vertexCount > 8 && m2 != null && m3 != null)
                { ok++; log.AppendLine($"SMOKE-OK Grk30ProceduralSilhouette meshes v={m1.vertexCount}"); }
                else log.AppendLine("SMOKE-FAIL helper meshes");
                if (m1) UnityEngine.Object.DestroyImmediate(m1);
                if (m2) UnityEngine.Object.DestroyImmediate(m2);
                if (m3) UnityEngine.Object.DestroyImmediate(m3);
            }

            log.AppendLine($"SMOKE-TOTAL {ok}");
            return ok;
        }

        private static int CaptureAllVenues(string outDir, StringBuilder log)
        {
            int ok = 0;
            foreach (var kind in Primaries)
            {
                try
                {
                    if (CaptureVenue(outDir, kind, log))
                        ok++;
                }
                catch (Exception ex)
                {
                    log.AppendLine($"CAPTURE-FAIL {kind}: {ex.GetType().Name}: {ex.Message}");
                    Debug.LogException(ex);
                }
            }
            return ok;
        }

        private static bool CaptureVenue(string outDir, VenuePresetKind kind, StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            string slug = Slug(kind);

            // Minimal stage
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "ProxyCourtFloor";
            floor.transform.position = new Vector3(0f, -0.05f, -1f);
            floor.transform.localScale = new Vector3(18f, 0.1f, 22f);
            var floorMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            floorMat.color = FloorColor(kind);
            floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            var keyGo = new GameObject("KeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(42f, -28f, 0f);
            key.color = new Color(1f, 0.96f, 0.90f);
            key.intensity = 1.45f;
            key.shadows = LightShadows.Soft;

            var fillGo = new GameObject("FillLight");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.transform.rotation = Quaternion.Euler(20f, 140f, 0f);
            fill.color = new Color(0.55f, 0.65f, 0.85f);
            fill.intensity = 0.4f;

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.22f, 0.24f, 0.28f);
            RenderSettings.fog = false;

            // Activate exclusive Grok proxies relevant to this venue (geometry only; no wonder Force*).
            ActivateForVenue(kind, log);

            // Copy labeled before baseline from prior artifacts when available
            CopyBeforeBaseline(outDir, slug, kind, log);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Bg(kind);
            cam.fieldOfView = 55f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 120f;
            cam.allowHDR = true;

            PlaceWideCamera(cam, kind);
            AimAtLiveHeroIfAny(cam, kind, wide: true);
            string widePath = Path.Combine(outDir, $"{slug}-01-after-wide.png");
            SafeRender(cam, Width, Height, widePath);
            log.AppendLine($"FRAME {slug}-01-after-wide (official/game-ish framing) → {widePath}");

            // One diagnostic close-up per venue that owns a hero proxy
            if (TryPlaceDiagnostic(cam, kind, out string diagLabel))
            {
                AimAtLiveHeroIfAny(cam, kind, wide: false);
                string diagPath = Path.Combine(outDir, $"{slug}-02-diagnostic-{diagLabel}.png");
                SafeRender(cam, Width, Height, diagPath);
                log.AppendLine($"FRAME {slug}-02-diagnostic-{diagLabel} (DIAGNOSTIC cam) → {diagPath}");
            }

            return File.Exists(widePath) && new FileInfo(widePath).Length > 8_000;
        }

        private static void ActivateForVenue(VenuePresetKind kind, StringBuilder log)
        {
            // Always parent FX roots under an edit-mode host so EnsureBuilt skips DontDestroyOnLoad.
            var host = new GameObject("GRK30_CaptureHost_" + kind);
            switch (kind)
            {
                case VenuePresetKind.Indoor:
                case VenuePresetKind.Theater90s:
                {
                    var props = host.AddComponent<CourtPropsDetailEnhancer>();
                    props.ForceActivateForVerify(kind);
                    // Idle clock — values that can appear mid-match; not a fake wonder.
                    props.SetClockSecondsForVerify(74, 18);
                    props.SetScoresForVerify(64, 58);
                    var crowd = new GameObject("GRK30_Crowd").AddComponent<CourtsideCrowdBenchEnhancer>();
                    crowd.transform.SetParent(host.transform, false);
                    crowd.ForceActivateForVerify(kind);
                    log.AppendLine($"ACTIVATE {kind}: CourtProps+Crowd idle");
                    break;
                }
                case VenuePresetKind.LunarCrater:
                {
                    var lunar = host.AddComponent<LunarCraterWonderController>();
                    // Pass parent so BuildVisuals does not DontDestroyOnLoad in edit-mode batch.
                    lunar.ForceActivateForVerify(host.transform);
                    log.AppendLine("ACTIVATE LunarCrater: hare geometry (parented; InviteHare is match-path)");
                    break;
                }
                case VenuePresetKind.FlowerCourt:
                {
                    var puddle = host.AddComponent<TianshanPuddleAndAlpenglowFx>();
                    puddle.ForceActivateForVerify(host.transform);
                    log.AppendLine("ACTIVATE FlowerCourt: puddle/vines exclusive FX (residual APlus flora out-of-scope)");
                    break;
                }
                case VenuePresetKind.WalkingCastle:
                {
                    log.AppendLine("ACTIVATE WalkingCastle: no exclusive crude hero spawn (APlus residual noted in handoff)");
                    break;
                }
                case VenuePresetKind.Rainforest:
                {
                    var rain = host.AddComponent<RainforestLifeAndMistController>();
                    rain.ForceActivateForVerify(host.transform);
                    log.AppendLine("ACTIVATE Rainforest: life/mist butterflies+pool");
                    break;
                }
                case VenuePresetKind.ChristmasEve:
                {
                    var xmas = host.AddComponent<ChristmasWestieAndTreeController>();
                    xmas.ForceActivateForVerify(host.transform);
                    log.AppendLine("ACTIVATE ChristmasEve: tree/gifts/cabin/westie");
                    break;
                }
            }
        }

        private static void AimAtLiveHeroIfAny(Camera cam, VenuePresetKind kind, bool wide)
        {
            if (kind == VenuePresetKind.ChristmasEve)
            {
                var xmas = UnityEngine.Object.FindFirstObjectByType<ChristmasWestieAndTreeController>();
                if (xmas != null && xmas.HasHeroTree)
                {
                    Vector3 tree = xmas.HeroTreeWorldPosition + new Vector3(0f, wide ? 3.0f : 3.6f, 0f);
                    cam.transform.position = tree + (wide
                        ? new Vector3(5.5f, 2.2f, 8.5f)
                        : new Vector3(3.2f, 0.4f, 5.2f));
                    cam.transform.LookAt(tree, Vector3.up);
                }
                return;
            }
            if (kind == VenuePresetKind.LunarCrater)
            {
                var lunar = UnityEngine.Object.FindFirstObjectByType<LunarCraterWonderController>();
                if (lunar != null && lunar.HasHare)
                {
                    Vector3 hare = lunar.HareWorldPosition + new Vector3(0f, 0.35f, 0f);
                    cam.transform.position = hare + (wide
                        ? new Vector3(4.2f, 1.4f, 5.5f)
                        : new Vector3(1.8f, 0.55f, 2.4f));
                    cam.transform.LookAt(hare, Vector3.up);
                }
            }
        }

        private static void PlaceWideCamera(Camera cam, VenuePresetKind kind)
        {
            switch (kind)
            {
                case VenuePresetKind.ChristmasEve:
                    // Hero tree (-8.8,0,-15.7); cabin (10.1,0,-19.2) is far — wide prioritizes tree+gifts
                    cam.transform.position = new Vector3(-4.5f, 4.8f, -6.5f);
                    cam.transform.LookAt(new Vector3(-8.8f, 3.2f, -15.7f), Vector3.up);
                    break;
                case VenuePresetKind.LunarCrater:
                    // Hare starts near (-3.6, 0, -12.7); InviteHare may move to bank ~±3.x,-10.5
                    cam.transform.position = new Vector3(0.8f, 1.6f, -7.2f);
                    cam.transform.LookAt(new Vector3(-3.2f, 0.55f, -11.2f), Vector3.up);
                    break;
                case VenuePresetKind.Rainforest:
                    cam.transform.position = new Vector3(4.2f, 2.8f, -2.0f);
                    cam.transform.LookAt(new Vector3(0.2f, 1.4f, -10f), Vector3.up);
                    break;
                case VenuePresetKind.Indoor:
                case VenuePresetKind.Theater90s:
                    cam.transform.position = new Vector3(4.8f, 3.4f, 3.2f);
                    cam.transform.LookAt(new Vector3(7.5f, 2.2f, -2.5f), Vector3.up);
                    break;
                default:
                    cam.transform.position = new Vector3(0.4f, 4.2f, 7.5f);
                    cam.transform.LookAt(new Vector3(0f, 1.6f, -6f), Vector3.up);
                    break;
            }
        }

        private static bool TryPlaceDiagnostic(Camera cam, VenuePresetKind kind, out string label)
        {
            label = null;
            switch (kind)
            {
                case VenuePresetKind.ChristmasEve:
                    cam.transform.position = new Vector3(-6.2f, 3.2f, -10.5f);
                    cam.transform.LookAt(new Vector3(-8.8f, 3.8f, -15.7f), Vector3.up);
                    label = "tree-gifts";
                    return true;
                case VenuePresetKind.LunarCrater:
                    cam.transform.position = new Vector3(-1.2f, 1.05f, -9.0f);
                    cam.transform.LookAt(new Vector3(-3.4f, 0.5f, -11.0f), Vector3.up);
                    label = "hare";
                    return true;
                case VenuePresetKind.Indoor:
                case VenuePresetKind.Theater90s:
                    cam.transform.position = new Vector3(5.6f, 2.2f, 0.2f);
                    cam.transform.LookAt(new Vector3(8.2f, 1.1f, -1.5f), Vector3.up);
                    label = "tech-crowd";
                    return true;
                case VenuePresetKind.Rainforest:
                    cam.transform.position = new Vector3(1.2f, 1.6f, -4.5f);
                    cam.transform.LookAt(new Vector3(0.2f, 1.2f, -8.5f), Vector3.up);
                    label = "butterfly-pool";
                    return true;
                default:
                    return false;
            }
        }

        private static void CopyBeforeBaseline(string outDir, string slug, VenuePresetKind kind, StringBuilder log)
        {
            string[] candidates =
            {
                Path.Combine(RepoRoot, $"artifacts/grk-24/{slug}-01-before-wide.png"),
                Path.Combine(RepoRoot, $"artifacts/grk-24/{slug}-wide.png"),
                Path.Combine(RepoRoot, $"artifacts/grk-10/00-westie-run.png"),
                Path.Combine(RepoRoot, $"artifacts/grk-09/01-hare.png"),
            };
            string dest = Path.Combine(outDir, $"{slug}-00-before-baseline.png");
            foreach (var c in candidates)
            {
                if (!File.Exists(c)) continue;
                // Prefer venue-matching baselines; christmas/hare special-case
                if (kind == VenuePresetKind.ChristmasEve && c.Contains("grk-10"))
                {
                    File.Copy(c, dest, true);
                    log.AppendLine($"BEFORE {slug} ← {c}");
                    return;
                }
                if (kind == VenuePresetKind.LunarCrater && c.Contains("grk-09"))
                {
                    File.Copy(c, dest, true);
                    log.AppendLine($"BEFORE {slug} ← {c}");
                    return;
                }
                if (c.Contains(slug))
                {
                    File.Copy(c, dest, true);
                    log.AppendLine($"BEFORE {slug} ← {c}");
                    return;
                }
            }
            log.AppendLine($"BEFORE {slug} missing (will rely on after + web still)");
        }

        private static int CopyWebStills(string outDir, StringBuilder log)
        {
            int n = 0;
            foreach (var kind in Primaries)
            {
                string slug = Syn(kind);
                string[] candidates =
                {
                    Path.Combine(RepoRoot, $"artifacts/grk-24/{slug}-web-still.png"),
                    Path.Combine(RepoRoot, $"artifacts/grk-17/web-ref-web_{slug.ToLowerInvariant()}.png"),
                    Path.Combine(RepoRoot, $"artifacts/grk-17/web-ref-{slug}-00-web.png"),
                    Path.Combine(RepoRoot, $"artifacts/grk-18/web-{slug}.png"),
                };
                string dest = Path.Combine(outDir, $"{slug}-web-still.png");
                foreach (var c in candidates)
                {
                    if (!File.Exists(c)) continue;
                    File.Copy(c, dest, true);
                    log.AppendLine($"WEB {slug} ← {c}");
                    n++;
                    break;
                }
            }
            return n;
        }

        private static void SafeRender(Camera cam, int w, int h, string path)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = prev;
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(rt);
        }

        private static void WriteReport(string outDir, string status, string log, int smoke, int shots, int web)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# GRK-30 verify report");
            sb.AppendLine($"- status: **{status}**");
            sb.AppendLine($"- smoke: {smoke}");
            sb.AppendLine($"- shots: {shots}/7");
            sb.AppendLine($"- web stills copied: {web}");
            sb.AppendLine("- experience: 待复核");
            sb.AppendLine();
            sb.AppendLine("```");
            sb.AppendLine(log);
            sb.AppendLine("```");
            File.WriteAllText(Path.Combine(outDir, "grk-30-verify.md"), sb.ToString(), new UTF8Encoding(false));
        }

        private static string Slug(VenuePresetKind kind) => kind switch
        {
            VenuePresetKind.Indoor => "indoor",
            VenuePresetKind.Theater90s => "theater90s",
            VenuePresetKind.LunarCrater => "lunarCrater",
            VenuePresetKind.FlowerCourt => "flowerCourt",
            VenuePresetKind.WalkingCastle => "walkingCastle",
            VenuePresetKind.Rainforest => "rainforest",
            VenuePresetKind.ChristmasEve => "christmasEve",
            _ => kind.ToString()
        };

        private static string Syn(VenuePresetKind kind) => Slug(kind);

        private static Color FloorColor(VenuePresetKind kind) => kind switch
        {
            VenuePresetKind.LunarCrater => new Color(0.45f, 0.46f, 0.48f),
            VenuePresetKind.FlowerCourt => new Color(0.35f, 0.48f, 0.28f),
            VenuePresetKind.Rainforest => new Color(0.28f, 0.36f, 0.22f),
            VenuePresetKind.Theater90s => new Color(0.42f, 0.28f, 0.16f),
            VenuePresetKind.ChristmasEve => new Color(0.55f, 0.52f, 0.48f),
            _ => new Color(0.55f, 0.38f, 0.22f)
        };

        private static Color Bg(VenuePresetKind kind) => kind switch
        {
            VenuePresetKind.LunarCrater => new Color(0.02f, 0.03f, 0.08f),
            VenuePresetKind.ChristmasEve => new Color(0.05f, 0.07f, 0.12f),
            VenuePresetKind.Rainforest => new Color(0.08f, 0.12f, 0.10f),
            VenuePresetKind.Theater90s => new Color(0.08f, 0.05f, 0.06f),
            _ => new Color(0.05f, 0.07f, 0.10f)
        };
    }
}
