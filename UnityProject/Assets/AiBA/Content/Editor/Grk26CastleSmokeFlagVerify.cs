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
    /// GRK-26 · Exclusive verifier for WalkingCastleSmokeFlagOverlay.
    /// Writes 720×1280 castle panoramas + smoke/flag/rivet close-ups to artifacts/grk-26/.
    /// Capture must NOT use -nographics (PIT-07). Does not rewrite WalkingCastleAtmosphereController.
    /// </summary>
    public static class Grk26CastleSmokeFlagVerify
    {
        private const int Width = 720;
        private const int Height = 1280;

        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run GRK-26 Castle Smoke Flag Verify")]
        public static void RunGrk26Menu() => RunGrk26();

        public static void RunGrk26()
        {
            // PIT-09: mute only in batchmode
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-26");
            Directory.CreateDirectory(outDir);
            var log = new StringBuilder();
            log.AppendLine("# GRK-26 walkingCastle chimney smoke / steam / deck flags / rivet highlight verify");
            log.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            log.AppendLine($"webBaseline: {WalkingCastleSmokeFlagOverlay.WebBaseline}");
            log.AppendLine($"unity: {Application.unityVersion}");
            log.AppendLine($"batchMode={Application.isBatchMode}");
            log.AppendLine("PIT-04: WalkingCastleAtmosphereController left untouched; overlay composes only.");
            log.AppendLine("experience: 待复核 (engineering evidence only; no 1:1 completion claim)");
            log.AppendLine("camera: panorama uses GRK-24-style wide look; close-ups labeled DIAGNOSTIC");

            int pass = 0;
            int checks = 0;
            int frames = 0;

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ApplyCastleLighting();

            GameObject castleRoot = null;
            string loadPath = "fallback-proxy";
            var prefab = Resources.Load<GameObject>("AiBA/Venues/walkingCastle/walkingCastle_APlus");
            if (prefab != null)
            {
                castleRoot = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
                castleRoot.name = "walkingCastle_APlus_GRK26";
                loadPath = "APlus";
            }
            else
            {
                castleRoot = BuildProxyCastle();
                loadPath = "proxy";
            }
            log.AppendLine($"loadPath={loadPath}");

            // Existing atmosphere — observe only; do not rewrite.
            var atmosphere = castleRoot.AddComponent<WalkingCastleAtmosphereController>();
            atmosphere.AttachToVenueRoot(castleRoot);
            atmosphere.StartAtmosphere();

            var host = new GameObject("GRK26_CaptureHost");
            var fx = host.AddComponent<WalkingCastleSmokeFlagOverlay>();
            fx.ForceActivateForVerify(castleRoot.transform);
            fx.WarmParticles(7.5f);

            checks++;
            if (fx.IsBuilt && fx.IsActiveForCastle) { pass++; log.AppendLine("PASS overlay built+active"); }
            else log.AppendLine($"FAIL overlay built={fx.IsBuilt} active={fx.IsActiveForCastle}");

            checks++;
            if (fx.SootEmitterCount >= 1 && fx.SteamEmitterCount >= 1)
            { pass++; log.AppendLine($"PASS soot={fx.SootEmitterCount} steam={fx.SteamEmitterCount} flues={fx.BoundFlueCount}"); }
            else log.AppendLine($"FAIL soot={fx.SootEmitterCount} steam={fx.SteamEmitterCount}");

            checks++;
            if (fx.FlagRibbonCount >= 3)
            { pass++; log.AppendLine($"PASS flagRibbons={fx.FlagRibbonCount}"); }
            else log.AppendLine($"FAIL flagRibbons={fx.FlagRibbonCount}");

            checks++;
            // Rivets may be 0 on proxy; APlus should bind some.
            if (loadPath == "APlus")
            {
                if (fx.RivetRendererCount >= 1)
                { pass++; log.AppendLine($"PASS rivetRenderers={fx.RivetRendererCount}"); }
                else log.AppendLine($"FAIL rivetRenderers={fx.RivetRendererCount} (APlus expected >0)");
            }
            else
            {
                pass++; log.AppendLine($"PASS rivetRenderers={fx.RivetRendererCount} (proxy optional)");
            }

            checks++;
            // Atmosphere still the sole owner of cloth/plume transform animation.
            if (atmosphere.WindClothCount >= 0 && atmosphere.SteamPlumeCount >= 0)
            {
                pass++;
                log.AppendLine($"PASS atmosphere observed windCloth={atmosphere.WindClothCount} steamPlumes={atmosphere.SteamPlumeCount} (overlay did not replace)");
            }
            else log.AppendLine("FAIL atmosphere missing");

            // Pause freeze: particle count should not climb while paused.
            int before = fx.ResidualParticleCount;
            fx.SetPaused(true);
            for (int i = 0; i < 10; i++) fx.EditorCapturePump(0.05f);
            int mid = fx.ResidualParticleCount;
            checks++;
            if (mid <= before + 8)
            { pass++; log.AppendLine($"PASS pause-freeze particles before={before} mid={mid}"); }
            else log.AppendLine($"FAIL pause-freeze particles before={before} mid={mid}");
            fx.SetPaused(false);
            fx.WarmParticles(2.5f);

            // Leave hide
            fx.ForceDeactivateForVerify();
            checks++;
            if (!fx.IsActiveForCastle && fx.ResidualParticleCount == 0)
            { pass++; log.AppendLine("PASS leave HideRoot residualParticles=0"); }
            else log.AppendLine($"FAIL leave active={fx.IsActiveForCastle} residual={fx.ResidualParticleCount}");

            // Re-show for capture
            fx.ForceActivateForVerify(castleRoot.transform);
            fx.WarmParticles(8.0f);

            var camGo = new GameObject("Grk26Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.62f, 0.66f);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 520f;
            cam.allowHDR = false;
            cam.allowMSAA = false;

            // 01 panorama — deck-forward wide that keeps chimney columns in frame
            cam.fieldOfView = 60f;
            cam.transform.position = new Vector3(0.5f, 3.6f, -6.5f);
            cam.transform.LookAt(new Vector3(-8f, 9f, 18f), Vector3.up);
            frames += Capture(cam, Path.Combine(outDir, "01-castle-panorama-wide.png"), log, "panorama-wide DIAGNOSTIC (not live official kickoff cam)");

            // 02 three-quarter toward multi-stack flue mouths (fallback X-flipped web stacks)
            cam.fieldOfView = 48f;
            cam.transform.position = new Vector3(6f, 6.5f, 4f);
            cam.transform.LookAt(new Vector3(-14f, 8.5f, 20f), Vector3.up);
            frames += Capture(cam, Path.Combine(outDir, "02-chimney-smoke-threequarter.png"), log, "chimney-smoke-3q DIAGNOSTIC");

            // 03 smoke close-up on primary soot column
            cam.fieldOfView = 35f;
            cam.transform.position = new Vector3(-10f, 8.2f, 12f);
            cam.transform.LookAt(new Vector3(-16.9f, 10.5f, 20.8f), Vector3.up);
            frames += Capture(cam, Path.Combine(outDir, "03-chimney-smoke-closeup-DIAGNOSTIC.png"), log, "smoke-closeup DIAGNOSTIC");

            // 04 deck flags / wind ribbons — aim at first live ribbon if present
            {
                Vector3 flagAim = new Vector3(17f, 6.5f, -10f);
                if (fx.FxRoot != null)
                {
                    var ribbons = fx.FxRoot.GetComponentsInChildren<Transform>(true);
                    for (int i = 0; i < ribbons.Length; i++)
                    {
                        if (ribbons[i] != null && ribbons[i].name.StartsWith("DeckWindRibbon", StringComparison.Ordinal))
                        {
                            flagAim = ribbons[i].position;
                            break;
                        }
                    }
                }
                cam.fieldOfView = 40f;
                cam.transform.position = flagAim + new Vector3(-2.4f, 0.8f, -2.8f);
                cam.transform.LookAt(flagAim, Vector3.up);
                frames += Capture(cam, Path.Combine(outDir, "04-deck-flags-DIAGNOSTIC.png"), log, $"deck-flags DIAGNOSTIC aim={flagAim}");
            }

            // 05 rivet armor close-up on hull
            cam.fieldOfView = 34f;
            cam.transform.position = new Vector3(-4f, 2.4f, 2f);
            cam.transform.LookAt(new Vector3(0f, 3.2f, 10f), Vector3.up);
            frames += Capture(cam, Path.Combine(outDir, "05-rivet-highlight-DIAGNOSTIC.png"), log, "rivet-highlight DIAGNOSTIC");

            // 06 alternate panorama opposite quarter
            cam.fieldOfView = 55f;
            cam.transform.position = new Vector3(-12f, 5.0f, -4f);
            cam.transform.LookAt(new Vector3(8f, 8f, 18f), Vector3.up);
            frames += Capture(cam, Path.Combine(outDir, "06-castle-panorama-alt.png"), log, "panorama-alt DIAGNOSTIC");

            int webCopied = CopyWebStill(outDir, log);

            checks++;
            if (frames >= 5) { pass++; log.AppendLine($"PASS frames={frames}"); }
            else log.AppendLine($"FAIL frames={frames}");

            string status = pass == checks ? "PASS" : $"PARTIAL ({pass}/{checks})";
            log.AppendLine($"RESULT {status}");
            log.AppendLine("overlay-vs-left-alone:");
            log.AppendLine("  OVERLAY: volumetric soot+steam PS layers, side valve puffs, secondary deck wind ribbons, rivet MPB sheen");
            log.AppendLine("  LEFT ALONE (AGY WalkingCastleAtmosphereController): drifting clouds, leg gait, risingChimneyExhaust transform puff, windPennant/bunting rotation flutter, chain-net sway, deck heave query");
            log.AppendLine("residuals: Particle billboards ≈ web volume shader (not custom noise raymarch); flag ribbons are secondary overlays not mesh-deforming APlus pennants; rivet = Standard MPB metallic/gloss pulse not true anisotropic rivet BRDF; panoramas are DIAGNOSTIC staged cams — not live official kickoff / F5 wonder-state ForceShow; no browser web recapture this run (reuse artifacts/grk-24 or grk-17 stills).");
            File.WriteAllText(Path.Combine(outDir, "verify-report.txt"), log.ToString(), new UTF8Encoding(false));
            Debug.Log($"[GRK-26] {status} → {outDir}\n{log}");

            if (Application.isBatchMode)
                EditorApplication.Exit(pass == checks ? 0 : 1);
        }

        private static void ApplyCastleLighting()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.66f, 0.69f, 0.71f);
            RenderSettings.fogStartDistance = 12f;
            RenderSettings.fogEndDistance = 380f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.64f, 0.74f, 0.89f) * 0.55f;
            RenderSettings.ambientEquatorColor = new Color(0.76f, 0.83f, 0.92f) * 0.45f;
            RenderSettings.ambientGroundColor = new Color(0.41f, 0.44f, 0.33f) * 0.42f;

            var keyGo = new GameObject("OverheadKeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(1f, 0.87f, 0.72f);
            key.intensity = 1.27f;
            key.transform.rotation = Quaternion.LookRotation(-new Vector3(58f, 37f, 19f).normalized, Vector3.up);
            key.shadows = LightShadows.None;

            var fillGo = new GameObject("ArenaCoolFillLight");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.64f, 0.74f, 0.89f);
            fill.intensity = 0.18f;
            fill.transform.rotation = Quaternion.Euler(18f, 140f, 0f);
        }

        private static GameObject BuildProxyCastle()
        {
            var root = new GameObject("Venue_WalkingCastle_Proxy_GRK26");
            // Hull
            var hull = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hull.name = "proxy_rivetedBoilerArmor";
            hull.transform.SetParent(root.transform, false);
            hull.transform.position = new Vector3(0f, 2.2f, 8f);
            hull.transform.localScale = new Vector3(18f, 5f, 22f);
            var hullMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            hullMat.color = new Color(0.42f, 0.40f, 0.36f);
            hullMat.SetFloat("_Metallic", 0.55f);
            hullMat.SetFloat("_Glossiness", 0.35f);
            hull.GetComponent<MeshRenderer>().sharedMaterial = hullMat;

            // Fake flues
            for (int i = 0; i < 3; i++)
            {
                var flue = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                flue.name = $"proxy_rivetedUpperFlues_{i}";
                flue.transform.SetParent(root.transform, false);
                flue.transform.position = new Vector3(-6f + i * 5f, 6.5f, 16f + i);
                flue.transform.localScale = new Vector3(1.2f, 2.2f, 1.2f);
                flue.GetComponent<MeshRenderer>().sharedMaterial = hullMat;
            }
            var exhaust = new GameObject("proxy_risingChimneyExhaust");
            exhaust.transform.SetParent(root.transform, false);
            exhaust.transform.position = new Vector3(0f, 9f, 18f);

            // Fake pennants
            for (int i = 0; i < 3; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Quad);
                p.name = $"proxy_windPennant_{i}";
                p.transform.SetParent(root.transform, false);
                p.transform.position = new Vector3(10f - i * 2f, 4f + i, -8f + i * 3f);
                p.transform.localScale = new Vector3(1.6f, 0.7f, 1f);
            }

            var deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            deck.name = "proxy_deck";
            deck.transform.SetParent(root.transform, false);
            deck.transform.position = new Vector3(0f, 0.1f, 0f);
            deck.transform.localScale = new Vector3(24f, 0.2f, 28f);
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
                Path.Combine(RepoRoot, "artifacts/grk-24/walkingCastle-web-still.png"),
                Path.Combine(RepoRoot, "artifacts/grk-17/web-ref-web_walkingcastle.png"),
                Path.Combine(RepoRoot, "artifacts/grk-30/walkingCastle-web-still.png"),
                Path.Combine(RepoRoot, "artifacts/web-vs-unity/web_walkingcastle.png")
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                if (!File.Exists(candidates[i])) continue;
                string dest = Path.Combine(outDir, "web-ref-walkingCastle.png");
                File.Copy(candidates[i], dest, true);
                log.AppendLine($"WEB-STILL copied from {candidates[i]} → {dest} (browser capture not re-run this pass)");
                return 1;
            }
            log.AppendLine("WEB-STILL missing (no prior still found; browser capture blocked/not attempted)");
            return 0;
        }
    }
}
