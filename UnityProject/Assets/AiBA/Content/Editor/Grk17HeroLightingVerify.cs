using System;
using System.Collections.Generic;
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
    /// GRK-17 · Muted batchmode verifier for HeroVenueLightingMatcher.
    /// Spawns real Resources/AiBA/Avatars/star30 when available, applies HeroCharacter shade,
    /// and writes 720×1280 half-body unmatched vs matched shots for the 7 flagships into artifacts/grk-17/.
    /// </summary>
    public static class Grk17HeroLightingVerify
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        private static readonly VenuePresetKind[] Flagships =
        {
            VenuePresetKind.Indoor,
            VenuePresetKind.Theater90s,
            VenuePresetKind.LunarCrater,
            VenuePresetKind.FlowerCourt,
            VenuePresetKind.WalkingCastle,
            VenuePresetKind.Rainforest,
            VenuePresetKind.ChristmasEve,
        };

        [MenuItem("AiBA/Venues/Run GRK-17 Hero Venue Lighting Verify")]
        public static void RunGrk17()
        {
            // PIT-09: mute only in batchmode
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-17");
            Directory.CreateDirectory(outDir);

            var log = new StringBuilder();
            log.AppendLine("# GRK-17 hero venue lighting verify");
            log.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            log.AppendLine($"webBaseline: {HeroVenueLightingMatcher.WebBaseline}");
            log.AppendLine($"unity: {Application.unityVersion}");
            log.AppendLine($"batchMode={Application.isBatchMode}");

            int profileOk = 0;
            foreach (var kind in Flagships)
            {
                if (HeroVenueLightingMatcher.TryGet(kind, out var e))
                {
                    profileOk++;
                    log.AppendLine(
                        $"PROFILE-OK {e.VenueId} wrap={e.WrapStrength:F2} rim={e.RimStrength:F2} " +
                        $"fill={e.FillStrength:F2} bounce={e.GroundBounce:F2} — {e.Notes}");
                }
                else log.AppendLine($"PROFILE-FAIL missing {kind}");
            }
            if (HeroVenueLightingMatcher.TryGet(VenuePresetKind.BeachSunset, out _))
                log.AppendLine("PROFILE-FAIL BeachSunset must not be matched (rule 0.5)");
            else
            {
                profileOk++;
                log.AppendLine("PROFILE-OK BeachSunset excluded (rule 0.5)");
            }

            // Shader exists + no core rewrite required
            var heroShader = Resources.Load<Shader>("AiBA/Shaders/AiBAHeroCharacter")
                             ?? Shader.Find(HeroVenueLightingMatcher.HeroShaderName);
            if (heroShader != null)
            {
                profileOk++;
                log.AppendLine($"SMOKE-OK hero shader '{heroShader.name}'");
            }
            else log.AppendLine("SMOKE-FAIL missing AiBA/HeroCharacter shader");

            int shotOk = 0;
            bool usedRealStar30 = false;
            bool usedProxy = false;
            foreach (var kind in Flagships)
            {
                try
                {
                    if (CaptureVenue(outDir, kind, heroShader, log, out bool real, out bool proxy))
                    {
                        shotOk++;
                        usedRealStar30 |= real;
                        usedProxy |= proxy;
                    }
                }
                catch (Exception ex)
                {
                    log.AppendLine($"FAIL {kind}: {ex}");
                    Debug.LogError($"[GRK-17] {kind}: {ex}");
                }
            }

            int webCopied = CopyWebStills(outDir, log);
            log.AppendLine($"CHARACTER-SOURCE realStar30={usedRealStar30} proxyFallback={usedProxy}");

            string status = (profileOk >= 8 && shotOk >= 7)
                ? "PASS"
                : $"PARTIAL (profile={profileOk}/9 shots={shotOk}/7 web={webCopied})";
            WriteReport(outDir, status, log.ToString(), profileOk, shotOk, webCopied, usedRealStar30, usedProxy);
            File.WriteAllText(Path.Combine(outDir, "verify-log.txt"), log.ToString(), new UTF8Encoding(false));
            Debug.Log($"[GRK-17] {status} → {outDir}");
            if (Application.isBatchMode)
                EditorApplication.Exit((profileOk >= 8 && shotOk >= 7) ? 0 : 2);
        }

        private static bool CaptureVenue(
            string outDir,
            VenuePresetKind kind,
            Shader heroShader,
            StringBuilder log,
            out bool usedReal,
            out bool usedProxy)
        {
            usedReal = false;
            usedProxy = false;
            if (!HeroVenueLightingMatcher.TryGet(kind, out var entry))
            {
                log.AppendLine($"FAIL {kind}: no match entry");
                return false;
            }
            if (!FlagshipLightingCalibrationProfile.TryGet(kind, out var gradeEntry))
            {
                log.AppendLine($"FAIL {kind}: missing GRK-05 grade entry (compose required)");
                return false;
            }

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ApplyVenueAmbientDefaults(kind);

            // Scene lights named like TrainingGym so GRK-05 + matcher can sample them
            var keyGo = new GameObject("OverheadKeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(50f, -28f, 0f);
            key.color = KeyColorFor(kind);
            key.intensity = gradeEntry.KeyIntensity > 0.01f ? gradeEntry.KeyIntensity : 1.2f;
            key.shadows = LightShadows.Soft;
            key.shadowStrength = gradeEntry.ShadowStrength > 0f ? gradeEntry.ShadowStrength : 0.45f;

            var fillGo = new GameObject("ArenaCoolFillLight");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.transform.rotation = Quaternion.Euler(25f, 140f, 0f);
            fill.color = new Color(0.55f, 0.65f, 0.85f);
            fill.intensity = Mathf.Max(0.12f, gradeEntry.FillIntensity);
            fill.shadows = LightShadows.None;

            // Prefer A+ venue prefab (same as GRK-05)
            string prefabRes = $"AiBA/Venues/{entry.VenueId}/{entry.VenueId}_APlus";
            var prefab = Resources.Load<GameObject>(prefabRes);
            string loadPath;
            if (prefab != null)
            {
                var root = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
                root.name = entry.VenueId + "_APlus_GRK17";
                loadPath = "APlus:" + prefabRes;
            }
            else
            {
                var host = new GameObject("VenuePresetManager_GRK17");
                var mgr = host.AddComponent<VenuePresetManager>();
                // Disable auto GRK-05/17 bootstraps during controlled capture
                foreach (var a in UnityEngine.Object.FindObjectsByType<FlagshipLightingCalibrationApplicator>(FindObjectsSortMode.None))
                    a.enabled = false;
                foreach (var a in UnityEngine.Object.FindObjectsByType<HeroVenueLightingMatcher>(FindObjectsSortMode.None))
                    a.enabled = false;
                mgr.ApplyVenue(kind);
                loadPath = "VenuePresetManager";
            }

            // Disable auto-bootstrapped matchers — we drive explicitly
            foreach (var a in UnityEngine.Object.FindObjectsByType<FlagshipLightingCalibrationApplicator>(FindObjectsSortMode.None))
                a.enabled = false;
            foreach (var a in UnityEngine.Object.FindObjectsByType<HeroVenueLightingMatcher>(FindObjectsSortMode.None))
                a.enabled = false;

            // Spawn star30 (real) or capsule proxy
            var heroRenderers = new List<Renderer>();
            GameObject shooter = null;
            var starPrefab = Resources.Load<GameObject>("AiBA/Avatars/star30");
            if (starPrefab != null)
            {
                shooter = UnityEngine.Object.Instantiate(starPrefab);
                shooter.name = "Star30_GRK17";
                shooter.transform.SetPositionAndRotation(
                    new Vector3(0f, 0f, -0.05f),
                    Quaternion.LookRotation(Vector3.back, Vector3.up));
                EnsureHeroShader(shooter, heroShader, heroRenderers);
                usedReal = heroRenderers.Count > 0;
            }

            if (!usedReal)
            {
                shooter = BuildProxyHero(heroShader, heroRenderers);
                usedProxy = true;
            }

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 500f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = BackgroundFor(kind);
            cam.fieldOfView = 42f;
            cam.depthTextureMode |= DepthTextureMode.Depth;
            PlaceHalfBodyCamera(cam, shooter != null ? shooter.transform.position : new Vector3(0f, 0f, -0.05f));

            var grade = camGo.AddComponent<AiBAFilmicGrade>();
            grade.ApplyVenuePreset(entry.VenueId);
            FlagshipLightingCalibrationProfile.ApplyToGrade(grade, gradeEntry);
            // Soft-apply lights (compose with GRK-05, don't fight)
            FlagshipLightingCalibrationProfile.ApplyToSceneLights(gradeEntry);

            var matcherGo = new GameObject("Grk17MatcherProbe");
            var matcher = matcherGo.AddComponent<HeroVenueLightingMatcher>();
            matcher.enabled = false;

            // --- unmatched (baseline AGY-S10 defaults) ---
            foreach (var r in heroRenderers)
            {
                if (r == null) continue;
                var mats = r.sharedMaterials;
                if (mats != null)
                {
                    for (int i = 0; i < mats.Length; i++)
                        HeroVenueLightingMatcher.ApplyBaselineToMaterial(mats[i]);
                }
                r.SetPropertyBlock(null);
            }
            string beforePath = Path.Combine(outDir, $"{entry.VenueId}-01-unmatched.png");
            var beforeStats = RenderAnalyze(cam, 720, 1280, beforePath);

            // --- matched ---
            bool applied = matcher.ForceApplyForVerify(kind, heroRenderers, quiet: true);
            // Also write directly onto exclusive material copies so batch Camera.Render sees props
            var matchedShade = matcher.LastAppliedShade;
            foreach (var r in heroRenderers)
            {
                if (r == null) continue;
                var mats = r.sharedMaterials;
                if (mats == null) continue;
                for (int i = 0; i < mats.Length; i++)
                    HeroVenueLightingMatcher.ApplyDirectToMaterial(mats[i], matchedShade);
            }
            // Re-push MPB too
            matcher.ForceApplyForVerify(kind, heroRenderers, quiet: true);

            string afterPath = Path.Combine(outDir, $"{entry.VenueId}-02-matched.png");
            var afterStats = RenderAnalyze(cam, 720, 1280, afterPath);

            // Side-by-side comparison strip (unmatched | matched), still 720×1280 overall via letterbox pair stacked? 
            // Spec asks half-body comparison shots — write a third combined image (side by side → scale into 720x1280).
            string cmpPath = Path.Combine(outDir, $"{entry.VenueId}-03-compare.png");
            WriteCompare(beforePath, afterPath, cmpPath);

            bool imgOk = File.Exists(beforePath) && new FileInfo(beforePath).Length > 1000
                         && File.Exists(afterPath) && new FileInfo(afterPath).Length > 1000
                         && applied;

            log.AppendLine(
                $"{(imgOk ? "OK" : "FAIL")} {entry.VenueId} load={loadPath} char={(usedReal ? "star30" : "proxy")} " +
                $"unmatched(L={beforeStats.meanLum:F3} skin={beforeStats.centerLum:F3}) " +
                $"matched(L={afterStats.meanLum:F3} skin={afterStats.centerLum:F3}) " +
                $"shade(wrap={matchedShade.WrapStrength:F2} rim={matchedShade.RimStrength:F2} fill={matchedShade.FillStrength:F2} bounce={matchedShade.GroundBounce:F2}) " +
                $"grade(exp={grade.exposure:F2}) key={key.intensity:F2}");

            return imgOk;
        }

        private static void EnsureHeroShader(GameObject root, Shader heroShader, List<Renderer> sink)
        {
            if (root == null) return;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                // Skip ball / particle / trail proxies by name
                string n = r.gameObject.name;
                if (n.IndexOf("ball", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (n.IndexOf("trail", StringComparison.OrdinalIgnoreCase) >= 0) continue;

                var shared = r.sharedMaterials;
                if (shared == null || shared.Length == 0) continue;
                var copies = new Material[shared.Length];
                bool any = false;
                for (int m = 0; m < shared.Length; m++)
                {
                    if (shared[m] == null) continue;
                    var copy = new Material(shared[m]);
                    copy.name = shared[m].name + "_GRK17";
                    if (heroShader != null && (copy.shader == null || copy.shader.name != HeroVenueLightingMatcher.HeroShaderName))
                    {
                        Texture albedo = copy.HasProperty("_MainTex") ? copy.GetTexture("_MainTex") : null;
                        copy.shader = heroShader;
                        if (albedo != null) copy.SetTexture("_MainTex", albedo);
                    }
                    HeroVenueLightingMatcher.ApplyBaselineToMaterial(copy);
                    copies[m] = copy;
                    any = true;
                }
                if (!any) continue;
                r.sharedMaterials = copies;
                sink.Add(r);
            }
        }

        private static GameObject BuildProxyHero(Shader heroShader, List<Renderer> sink)
        {
            var root = new GameObject("HeroProxy_GRK17");
            root.transform.position = new Vector3(0f, 0f, -0.05f);

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Torso";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.95f, 0f);
            body.transform.localScale = new Vector3(0.48f, 0.55f, 0.32f);
            UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>());

            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            head.transform.SetParent(root.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.62f, 0.02f);
            head.transform.localScale = new Vector3(0.28f, 0.30f, 0.28f);
            UnityEngine.Object.DestroyImmediate(head.GetComponent<Collider>());

            Shader sh = heroShader ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh);
            if (sh != null && sh.name == HeroVenueLightingMatcher.HeroShaderName)
            {
                mat.SetColor("_Color", new Color(0.82f, 0.62f, 0.48f, 1f));
                HeroVenueLightingMatcher.ApplyBaselineToMaterial(mat);
            }
            else mat.color = new Color(0.82f, 0.62f, 0.48f, 1f);

            body.GetComponent<MeshRenderer>().sharedMaterial = mat;
            head.GetComponent<MeshRenderer>().sharedMaterial = new Material(mat);
            sink.Add(body.GetComponent<MeshRenderer>());
            sink.Add(head.GetComponent<MeshRenderer>());
            return root;
        }

        private static void PlaceHalfBodyCamera(Camera cam, Vector3 shooterPos)
        {
            // Half-body portrait: chest/head framed, court backdrop visible
            Vector3 focus = shooterPos + new Vector3(0f, 1.25f, 0f);
            cam.transform.position = focus + new Vector3(0.55f, 0.15f, 2.35f);
            cam.transform.LookAt(focus, Vector3.up);
            cam.fieldOfView = 36f;
        }

        private static Color KeyColorFor(VenuePresetKind kind)
        {
            return kind switch
            {
                VenuePresetKind.Theater90s => new Color(1f, 0.90f, 0.72f),
                VenuePresetKind.LunarCrater => new Color(0.92f, 0.95f, 1.00f),
                VenuePresetKind.Rainforest => new Color(1.00f, 0.96f, 0.82f),
                VenuePresetKind.ChristmasEve => new Color(0.90f, 0.94f, 1.00f),
                VenuePresetKind.FlowerCourt => new Color(1.00f, 0.97f, 0.90f),
                VenuePresetKind.WalkingCastle => new Color(1.00f, 0.96f, 0.88f),
                _ => new Color(1f, 0.96f, 0.90f),
            };
        }

        private static void ApplyVenueAmbientDefaults(VenuePresetKind kind)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            switch (kind)
            {
                case VenuePresetKind.Indoor:
                    RenderSettings.fogColor = new Color(0.11f, 0.14f, 0.20f);
                    RenderSettings.fogStartDistance = 5.5f;
                    RenderSettings.fogEndDistance = 48f;
                    RenderSettings.ambientSkyColor = new Color(0.32f, 0.35f, 0.42f);
                    RenderSettings.ambientEquatorColor = new Color(0.28f, 0.30f, 0.36f);
                    RenderSettings.ambientGroundColor = new Color(0.18f, 0.16f, 0.14f);
                    break;
                case VenuePresetKind.Theater90s:
                    RenderSettings.fogColor = new Color(0.08f, 0.11f, 0.16f);
                    RenderSettings.fogStartDistance = 4.2f;
                    RenderSettings.fogEndDistance = 32f;
                    RenderSettings.ambientSkyColor = new Color(0.20f, 0.22f, 0.28f);
                    RenderSettings.ambientEquatorColor = new Color(0.16f, 0.17f, 0.22f);
                    RenderSettings.ambientGroundColor = new Color(0.10f, 0.09f, 0.08f);
                    break;
                case VenuePresetKind.Rainforest:
                    RenderSettings.fogColor = new Color(0.60f, 0.55f, 0.39f);
                    RenderSettings.fogStartDistance = 4f;
                    RenderSettings.fogEndDistance = 128f;
                    RenderSettings.ambientSkyColor = new Color(0.77f, 0.80f, 0.62f) * 0.28f;
                    RenderSettings.ambientEquatorColor = new Color(0.55f, 0.60f, 0.40f) * 0.35f;
                    RenderSettings.ambientGroundColor = new Color(0.16f, 0.20f, 0.09f);
                    break;
                case VenuePresetKind.ChristmasEve:
                    RenderSettings.fogColor = new Color(0.53f, 0.59f, 0.70f);
                    RenderSettings.fogStartDistance = 9.5f;
                    RenderSettings.fogEndDistance = 118f;
                    RenderSettings.ambientSkyColor = new Color(0.69f, 0.74f, 0.85f) * 0.55f;
                    RenderSettings.ambientEquatorColor = new Color(0.69f, 0.74f, 0.85f) * 0.45f;
                    RenderSettings.ambientGroundColor = new Color(0.39f, 0.45f, 0.55f) * 0.5f;
                    break;
                case VenuePresetKind.LunarCrater:
                    RenderSettings.fog = false;
                    RenderSettings.ambientSkyColor = new Color(0.42f, 0.49f, 0.61f) * 0.12f;
                    RenderSettings.ambientEquatorColor = new Color(0.30f, 0.34f, 0.40f) * 0.10f;
                    RenderSettings.ambientGroundColor = new Color(0.12f, 0.13f, 0.16f) * 0.2f;
                    break;
                case VenuePresetKind.FlowerCourt:
                    RenderSettings.fogColor = new Color(0.66f, 0.77f, 0.82f);
                    RenderSettings.fogStartDistance = 10f;
                    RenderSettings.fogEndDistance = 280f;
                    RenderSettings.ambientSkyColor = new Color(0.86f, 0.90f, 0.92f) * 0.35f;
                    RenderSettings.ambientEquatorColor = new Color(0.72f, 0.87f, 0.96f) * 0.30f;
                    RenderSettings.ambientGroundColor = new Color(0.36f, 0.47f, 0.22f) * 0.40f;
                    break;
                case VenuePresetKind.WalkingCastle:
                    RenderSettings.fogColor = new Color(0.66f, 0.71f, 0.71f);
                    RenderSettings.fogStartDistance = 13f;
                    RenderSettings.fogEndDistance = 320f;
                    RenderSettings.ambientSkyColor = new Color(0.76f, 0.83f, 0.92f) * 0.20f;
                    RenderSettings.ambientEquatorColor = new Color(0.64f, 0.74f, 0.89f) * 0.18f;
                    RenderSettings.ambientGroundColor = new Color(0.41f, 0.44f, 0.33f) * 0.30f;
                    break;
                default:
                    RenderSettings.fog = false;
                    break;
            }
        }

        private static Color BackgroundFor(VenuePresetKind kind)
        {
            return kind switch
            {
                VenuePresetKind.Indoor => new Color(0.05f, 0.06f, 0.09f),
                VenuePresetKind.Theater90s => new Color(0.08f, 0.105f, 0.153f),
                VenuePresetKind.Rainforest => new Color(0.45f, 0.45f, 0.33f),
                VenuePresetKind.ChristmasEve => new Color(0.21f, 0.29f, 0.38f),
                VenuePresetKind.LunarCrater => new Color(0.004f, 0.004f, 0.012f),
                VenuePresetKind.FlowerCourt => new Color(0.55f, 0.73f, 0.80f),
                VenuePresetKind.WalkingCastle => new Color(0.56f, 0.75f, 0.82f),
                _ => new Color(0.12f, 0.14f, 0.18f),
            };
        }

        private struct LumStats
        {
            public float meanLum;
            public float centerLum;
            public float overexposedPct;
            public float darkPct;
        }

        private static LumStats RenderAnalyze(Camera cam, int w, int h, string path)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply(false);
            File.WriteAllBytes(path, tex.EncodeToPNG());

            var pixels = tex.GetPixels32();
            double sum = 0;
            int over = 0, dark = 0;
            int cx0 = w * 3 / 8, cx1 = w * 5 / 8, cy0 = h * 3 / 8, cy1 = h * 5 / 8;
            double csum = 0; int ccount = 0;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    var p = pixels[y * w + x];
                    float lum = (0.2126f * p.r + 0.7152f * p.g + 0.0722f * p.b) / 255f;
                    sum += lum;
                    if (lum > 0.92f) over++;
                    if (lum < 0.05f) dark++;
                    if (x >= cx0 && x < cx1 && y >= cy0 && y < cy1)
                    {
                        csum += lum;
                        ccount++;
                    }
                }
            }

            cam.targetTexture = prev;
            RenderTexture.active = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);

            return new LumStats
            {
                meanLum = (float)(sum / pixels.Length),
                centerLum = ccount > 0 ? (float)(csum / ccount) : 0f,
                overexposedPct = 100f * over / pixels.Length,
                darkPct = 100f * dark / pixels.Length,
            };
        }

        private static void WriteCompare(string leftPath, string rightPath, string outPath)
        {
            try
            {
                if (!File.Exists(leftPath) || !File.Exists(rightPath)) return;
                var leftBytes = File.ReadAllBytes(leftPath);
                var rightBytes = File.ReadAllBytes(rightPath);
                var left = new Texture2D(2, 2, TextureFormat.RGB24, false);
                var right = new Texture2D(2, 2, TextureFormat.RGB24, false);
                left.LoadImage(leftBytes);
                right.LoadImage(rightBytes);
                int w = 720, h = 1280;
                int half = w / 2;
                var dst = new Texture2D(w, h, TextureFormat.RGB24, false);
                // Scale each source into half width
                for (int y = 0; y < h; y++)
                {
                    float v = (y + 0.5f) / h;
                    for (int x = 0; x < half; x++)
                    {
                        float u = (x + 0.5f) / half;
                        dst.SetPixel(x, y, left.GetPixelBilinear(u, v));
                        dst.SetPixel(x + half, y, right.GetPixelBilinear(u, v));
                    }
                }
                // Divider
                for (int y = 0; y < h; y++)
                    dst.SetPixel(half, y, new Color(1f, 0.85f, 0.2f));
                dst.Apply(false);
                File.WriteAllBytes(outPath, dst.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(left);
                UnityEngine.Object.DestroyImmediate(right);
                UnityEngine.Object.DestroyImmediate(dst);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GRK-17] compare compose failed: {ex.Message}");
            }
        }

        private static int CopyWebStills(string outDir, StringBuilder log)
        {
            int n = 0;
            string[] candidates =
            {
                Path.Combine(RepoRoot, "artifacts/web-vs-unity"),
                Path.Combine(RepoRoot, "artifacts/agy-s10"),
                Path.Combine(RepoRoot, "artifacts/grk-05"),
            };
            string[] names =
            {
                "web_indoor.png", "web_theater90s.png", "web_lunarcrater.png",
                "web_flowercourt.png", "web_walkingcastle.png", "web_rainforest.png",
                "web_christmaseve.png",
                "indoor-00-web.png", "theater90s-00-web.png", "lunarCrater-00-web.png",
                "flowerCourt-00-web.png", "walkingCastle-00-web.png", "rainforest-00-web.png",
                "christmasEve-00-web.png",
                "02_setpoint_match_portrait.png", "02_setpoint_front34.png",
            };
            foreach (var dir in candidates)
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var name in names)
                {
                    string src = Path.Combine(dir, name);
                    if (!File.Exists(src)) continue;
                    string dst = Path.Combine(outDir, "web-ref-" + name);
                    if (File.Exists(dst)) continue;
                    File.Copy(src, dst, overwrite: false);
                    n++;
                    log.AppendLine($"WEB-COPY {name} ← {dir}");
                }
            }
            if (n == 0) log.AppendLine("WEB-COPY none (no frozen character stills found; Web live capture not opened this turn)");
            return n;
        }

        private static void WriteReport(
            string outDir, string status, string logBody,
            int profileOk, int shotOk, int webCopied, bool realStar, bool proxy)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# GRK-17 verify");
            sb.AppendLine($"status: {status}");
            sb.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            sb.AppendLine($"profileOk: {profileOk}");
            sb.AppendLine($"shotOk: {shotOk}/7");
            sb.AppendLine($"webCopied: {webCopied}");
            sb.AppendLine($"character: realStar30={realStar} proxyFallback={proxy}");
            sb.AppendLine();
            sb.AppendLine("## log");
            sb.AppendLine(logBody);
            File.WriteAllText(Path.Combine(outDir, "grk-17-verify.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
