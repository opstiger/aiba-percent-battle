using System;
using System.Collections.Generic;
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
    /// GRK-18 · Muted batchmode verifier for FlagshipFloorGlossPreset.
    /// Writes 720×1280 floor close-ups for indoor waxed / theater aged / flowerCourt wet film /
    /// christmas frost (before/after) into artifacts/grk-18/.
    /// </summary>
    public static class Grk18FloorGlossVerify
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        private static readonly VenuePresetKind[] PrimaryLooks =
        {
            VenuePresetKind.Indoor,
            VenuePresetKind.Theater90s,
            VenuePresetKind.FlowerCourt,
            VenuePresetKind.ChristmasEve,
        };

        [MenuItem("AiBA/Venues/Run GRK-18 Flagship Floor Gloss Verify")]
        public static void RunGrk18()
        {
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-18");
            Directory.CreateDirectory(outDir);

            var log = new StringBuilder();
            log.AppendLine("# GRK-18 flagship floor gloss verify");
            log.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            log.AppendLine($"webBaseline: {FlagshipFloorGlossPreset.WebBaseline}");
            log.AppendLine($"unity: {Application.unityVersion}");
            log.AppendLine($"batchMode={Application.isBatchMode}");
            log.AppendLine("budget: half-res AiBAPlanarFloorReflection indoor/theater only; outdoor = MPB + single Fresnel overlay (no SSR)");

            int smoke = 0;
            foreach (var kind in PrimaryLooks)
            {
                if (FlagshipFloorGlossPreset.TryGet(kind, out var e))
                {
                    smoke++;
                    log.AppendLine(
                        $"PROFILE-OK {e.VenueId} rough={e.Roughness:F2} spec={e.SpecStrength:F2} " +
                        $"planar={(e.EnablePlanar ? e.PlanarStrength : 0f):F2} overlay={e.Overlay} — {e.Notes}");
                }
                else log.AppendLine($"PROFILE-FAIL missing {kind}");
            }

            // Extras present but not required for PASS shots
            foreach (var kind in new[] { VenuePresetKind.Rainforest, VenuePresetKind.LunarCrater, VenuePresetKind.WalkingCastle })
            {
                if (FlagshipFloorGlossPreset.TryGet(kind, out var e))
                    log.AppendLine($"PROFILE-EXTRA {e.VenueId} rough={e.Roughness:F2} — {e.Notes}");
            }

            if (!FlagshipFloorGlossPreset.TryGet(VenuePresetKind.BeachSunset, out _))
            {
                smoke++;
                log.AppendLine("PROFILE-OK BeachSunset excluded (no non-flagship retune)");
            }
            else log.AppendLine("PROFILE-FAIL BeachSunset must not be gloss-retuned");

            var overlayShader = Resources.Load<Shader>("AiBA/Shaders/AiBAFlagshipFloorGlossOverlay")
                                ?? Shader.Find("AiBA/FlagshipFloorGlossOverlay");
            if (overlayShader != null)
            {
                smoke++;
                log.AppendLine($"SMOKE-OK overlay shader '{overlayShader.name}'");
            }
            else log.AppendLine("SMOKE-FAIL missing AiBA/FlagshipFloorGlossOverlay");

            var reflective = Resources.Load<Shader>("AiBA/Shaders/AiBACourtReflective")
                             ?? Shader.Find(FlagshipFloorGlossPreset.CourtReflectiveShader);
            if (reflective != null)
            {
                smoke++;
                log.AppendLine($"SMOKE-OK court reflective '{reflective.name}'");
            }
            else log.AppendLine("SMOKE-FAIL missing AiBA/CourtReflective");

            int shotOk = 0;
            foreach (var kind in PrimaryLooks)
            {
                try
                {
                    if (CaptureVenue(outDir, kind, log))
                        shotOk++;
                }
                catch (Exception ex)
                {
                    log.AppendLine($"FAIL {kind}: {ex}");
                    Debug.LogError($"[GRK-18] {kind}: {ex}");
                }
            }

            int webCopied = CopyWebStills(outDir, log);
            string status = (smoke >= 6 && shotOk >= 4)
                ? "PASS"
                : $"PARTIAL (smoke={smoke}/7 shots={shotOk}/4 web={webCopied})";
            WriteReport(outDir, status, log.ToString(), smoke, shotOk, webCopied);
            File.WriteAllText(Path.Combine(outDir, "verify-log.txt"), log.ToString(), new UTF8Encoding(false));
            Debug.Log($"[GRK-18] {status} → {outDir}");
            if (Application.isBatchMode)
                EditorApplication.Exit((smoke >= 6 && shotOk >= 4) ? 0 : 2);
        }

        private static bool CaptureVenue(string outDir, VenuePresetKind kind, StringBuilder log)
        {
            if (!FlagshipFloorGlossPreset.TryGet(kind, out var entry))
            {
                log.AppendLine($"FAIL {kind}: no gloss entry");
                return false;
            }

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ApplyVenueAmbientDefaults(kind);

            var keyGo = new GameObject("OverheadKeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            key.color = kind == VenuePresetKind.Theater90s
                ? new Color(1f, 0.90f, 0.74f)
                : kind == VenuePresetKind.ChristmasEve
                    ? new Color(0.82f, 0.90f, 1f)
                    : new Color(1f, 0.97f, 0.92f);
            key.intensity = kind == VenuePresetKind.Indoor ? 1.65f
                : kind == VenuePresetKind.Theater90s ? 1.35f
                : kind == VenuePresetKind.FlowerCourt ? 1.45f
                : 1.20f;
            key.shadows = LightShadows.Soft;
            key.shadowStrength = 0.55f;

            var fillGo = new GameObject("ArenaCoolFillLight");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.transform.rotation = Quaternion.Euler(22f, 150f, 0f);
            fill.color = new Color(0.55f, 0.68f, 0.90f);
            fill.intensity = 0.22f;
            fill.shadows = LightShadows.None;

            string prefabRes = $"AiBA/Venues/{entry.VenueId}/{entry.VenueId}_APlus";
            var prefab = Resources.Load<GameObject>(prefabRes);
            string loadPath;
            if (prefab != null)
            {
                var root = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
                root.name = entry.VenueId + "_APlus_GRK18";
                loadPath = "APlus:" + prefabRes;
            }
            else
            {
                var host = new GameObject("VenuePresetManager_GRK18");
                var mgr = host.AddComponent<VenuePresetManager>();
                DisableAutos();
                mgr.ApplyVenue(kind);
                loadPath = "VenuePresetManager";
            }

            DisableAutos();

            // Reflection actor so planar / sheen has something to catch
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "GlossProbeHero";
            body.transform.position = new Vector3(-0.35f, 0.95f, 1.8f);
            body.transform.localScale = new Vector3(0.55f, 0.95f, 0.55f);
            var bodyMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            bodyMat.color = new Color(0.92f, 0.28f, 0.18f);
            body.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;

            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "GlossProbeBall";
            ball.transform.position = new Vector3(0.55f, 0.22f, 2.4f);
            ball.transform.localScale = Vector3.one * 0.2496f;
            var ballMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            ballMat.color = new Color(0.92f, 0.42f, 0.12f);
            if (ballMat.HasProperty("_Glossiness")) ballMat.SetFloat("_Glossiness", 0.55f);
            ball.GetComponent<MeshRenderer>().sharedMaterial = ballMat;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 220f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = BackgroundFor(kind);
            cam.fieldOfView = 48f;
            PlaceFloorCloseup(cam, kind);

            if (FlagshipLightingCalibrationProfile.TryGet(kind, out var gradeEntry))
            {
                var grade = camGo.AddComponent<AiBAFilmicGrade>();
                grade.ApplyVenuePreset(gradeEntry.VenueId);
                FlagshipLightingCalibrationProfile.ApplyToGrade(grade, gradeEntry);
            }

            // Ensure planar component exists for indoor/theater before/after
            AiBAPlanarFloorReflection planar = null;
            if (entry.EnablePlanar)
            {
                planar = camGo.GetComponent<AiBAPlanarFloorReflection>()
                         ?? camGo.AddComponent<AiBAPlanarFloorReflection>();
                planar.activeForCurrentVenue = false;
                planar.reflectionStrength = 0.28f; // muted baseline before GRK-18
            }

            DisableAutos();

            var glossGo = new GameObject("Grk18GlossProbe");
            var gloss = glossGo.AddComponent<FlagshipFloorGlossPreset>();
            gloss.enabled = false;

            // BEFORE: dry / baseline — flowerCourt forced dry; planar left at muted baseline
            if (kind == VenuePresetKind.FlowerCourt)
                gloss.ForceWetAmount(0.02f);
            else
                gloss.ForceWetAmount(-1f);

            // Clear any auto apply — capture baseline floor without GRK-18 wax/wet
            string beforePath = Path.Combine(outDir, $"{entry.VenueId}-01-before.png");
            RenderFloor(cam, planar, beforePath, forcePlanarStrength: entry.EnablePlanar ? 0.28f : -1f);

            // AFTER
            if (kind == VenuePresetKind.FlowerCourt)
                gloss.ForceWetAmount(0.88f);
            bool applied = gloss.ApplyNow(kind, quiet: true);
            if (kind == VenuePresetKind.ChristmasEve || kind == VenuePresetKind.FlowerCourt)
            {
                // One more quiet tick so overlay alpha settles
                gloss.ApplyNow(kind, quiet: true);
            }

            string afterPath = Path.Combine(outDir, $"{entry.VenueId}-02-after.png");
            RenderFloor(cam, cam.GetComponent<AiBAPlanarFloorReflection>(), afterPath, forcePlanarStrength: -1f);

            bool imgOk = File.Exists(beforePath) && new FileInfo(beforePath).Length > 1000
                         && File.Exists(afterPath) && new FileInfo(afterPath).Length > 1000
                         && applied;

            log.AppendLine(
                $"{(imgOk ? "OK" : "FAIL")} {entry.VenueId} load={loadPath} " +
                $"floors={gloss.BoundFloorCount} wet={gloss.LastWetAmount:F2} overlay={gloss.OverlayActive} " +
                $"planar={(entry.EnablePlanar ? entry.PlanarStrength : 0f):F2} applied={applied}");

            // Look-named aliases for handoff table
            string alias = kind switch
            {
                VenuePresetKind.Indoor => "indoor-waxed",
                VenuePresetKind.Theater90s => "theater-aged",
                VenuePresetKind.FlowerCourt => "flowerCourt-wet-film",
                VenuePresetKind.ChristmasEve => "christmas-frost",
                _ => entry.VenueId
            };
            TryCopy(afterPath, Path.Combine(outDir, $"{alias}-after.png"));
            TryCopy(beforePath, Path.Combine(outDir, $"{alias}-before.png"));

            return imgOk;
        }

        private static void RenderFloor(Camera cam, AiBAPlanarFloorReflection planar, string path, float forcePlanarStrength)
        {
            if (planar != null)
            {
                if (forcePlanarStrength >= 0f)
                {
                    planar.activeForCurrentVenue = forcePlanarStrength > 0.001f;
                    planar.reflectionStrength = forcePlanarStrength;
                }
                if (planar.activeForCurrentVenue && planar.reflectionStrength > 0.001f)
                    planar.RenderReflectionNow(cam, 720, 1280);
            }

            var rt = new RenderTexture(720, 1280, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = prev;

            RenderTexture.active = rt;
            var tex = new Texture2D(720, 1280, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 720, 1280), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }

        private static void DisableAutos()
        {
            foreach (var a in UnityEngine.Object.FindObjectsByType<FlagshipFloorGlossPreset>(FindObjectsSortMode.None))
                a.enabled = false;
            foreach (var a in UnityEngine.Object.FindObjectsByType<FlagshipLightingCalibrationApplicator>(FindObjectsSortMode.None))
                a.enabled = false;
            foreach (var a in UnityEngine.Object.FindObjectsByType<HeroVenueLightingMatcher>(FindObjectsSortMode.None))
                a.enabled = false;
        }

        private static void PlaceFloorCloseup(Camera cam, VenuePresetKind kind)
        {
            // Looking down-court so maple varnish / wet film / frost reads in the lower 2/3.
            Vector3 pos = kind switch
            {
                VenuePresetKind.Indoor => new Vector3(0.15f, 2.55f, 0.35f),
                VenuePresetKind.Theater90s => new Vector3(0.25f, 2.35f, 0.55f),
                // Outdoor: lower + further so Fresnel wet/frost film reads (not zenith-only).
                VenuePresetKind.FlowerCourt => new Vector3(0.55f, 1.55f, -1.15f),
                VenuePresetKind.ChristmasEve => new Vector3(0.45f, 1.45f, -0.85f),
                _ => new Vector3(0.2f, 2.6f, 0.4f)
            };
            Vector3 look = kind switch
            {
                VenuePresetKind.FlowerCourt => new Vector3(0f, 0.03f, 5.4f),
                VenuePresetKind.ChristmasEve => new Vector3(0f, 0.04f, 4.8f),
                _ => new Vector3(0f, 0.02f, 3.6f)
            };
            cam.transform.position = pos;
            cam.transform.LookAt(look, Vector3.up);
            cam.fieldOfView = kind == VenuePresetKind.Indoor ? 46f
                : (kind == VenuePresetKind.FlowerCourt || kind == VenuePresetKind.ChristmasEve) ? 54f
                : 50f;
        }

        private static Color BackgroundFor(VenuePresetKind kind) => kind switch
        {
            VenuePresetKind.Indoor => new Color(0.08f, 0.10f, 0.14f),
            VenuePresetKind.Theater90s => new Color(0.05f, 0.06f, 0.09f),
            VenuePresetKind.FlowerCourt => new Color(0.55f, 0.70f, 0.88f),
            VenuePresetKind.ChristmasEve => new Color(0.35f, 0.42f, 0.55f),
            _ => new Color(0.12f, 0.14f, 0.18f)
        };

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
                case VenuePresetKind.FlowerCourt:
                    RenderSettings.fogColor = new Color(0.62f, 0.72f, 0.82f);
                    RenderSettings.fogStartDistance = 12f;
                    RenderSettings.fogEndDistance = 160f;
                    RenderSettings.ambientSkyColor = new Color(0.55f, 0.62f, 0.78f) * 0.55f;
                    RenderSettings.ambientEquatorColor = new Color(0.45f, 0.55f, 0.40f) * 0.45f;
                    RenderSettings.ambientGroundColor = new Color(0.25f, 0.30f, 0.18f);
                    break;
                case VenuePresetKind.ChristmasEve:
                    RenderSettings.fogColor = new Color(0.53f, 0.59f, 0.70f);
                    RenderSettings.fogStartDistance = 9.5f;
                    RenderSettings.fogEndDistance = 118f;
                    RenderSettings.ambientSkyColor = new Color(0.69f, 0.74f, 0.85f) * 0.55f;
                    RenderSettings.ambientEquatorColor = new Color(0.69f, 0.74f, 0.85f) * 0.45f;
                    RenderSettings.ambientGroundColor = new Color(0.39f, 0.45f, 0.55f) * 0.5f;
                    break;
            }
        }

        private static int CopyWebStills(string outDir, StringBuilder log)
        {
            int n = 0;
            string[] candidates =
            {
                "artifacts/grk-05/indoor-00-web.png",
                "artifacts/grk-05/theater90s-00-web.png",
                "artifacts/grk-05/flowerCourt-00-web.png",
                "artifacts/grk-05/christmasEve-00-web.png",
                "artifacts/grk-12/web-flowerCourt.png",
                "artifacts/web-vs-unity/indoor.png",
                "artifacts/web-vs-unity/theater90s.png",
            };
            foreach (var rel in candidates)
            {
                string src = Path.Combine(RepoRoot, rel);
                if (!File.Exists(src)) continue;
                string name = "web-" + Path.GetFileName(rel).Replace("-00-web", "");
                if (name.StartsWith("web-web-")) name = name.Substring(4);
                string dst = Path.Combine(outDir, name.StartsWith("web-") ? name : "web-" + name);
                try
                {
                    File.Copy(src, dst, true);
                    n++;
                    log.AppendLine($"WEB-COPY {rel} -> {Path.GetFileName(dst)}");
                }
                catch (Exception ex)
                {
                    log.AppendLine($"WEB-COPY-FAIL {rel}: {ex.Message}");
                }
            }
            if (n == 0)
                log.AppendLine("WEB-COPY none found (no new browser capture this turn)");
            return n;
        }

        private static void TryCopy(string src, string dst)
        {
            try
            {
                if (File.Exists(src)) File.Copy(src, dst, true);
            }
            catch { /* ignore */ }
        }

        private static void WriteReport(string outDir, string status, string logBody, int smoke, int shots, int web)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# GRK-18 verify report");
            sb.AppendLine($"status: **{status}**");
            sb.AppendLine($"smoke: {smoke}");
            sb.AppendLine($"shots: {shots}/4");
            sb.AppendLine($"webCopied: {web}");
            sb.AppendLine();
            sb.AppendLine("## Log");
            sb.AppendLine("```");
            sb.AppendLine(logBody);
            sb.AppendLine("```");
            File.WriteAllText(Path.Combine(outDir, "grk-18-verify.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
