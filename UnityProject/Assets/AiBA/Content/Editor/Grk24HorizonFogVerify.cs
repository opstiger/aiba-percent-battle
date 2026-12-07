using System;
using System.IO;
using System.Text;
using AiBA.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace AiBA.Content.Editor
{
    /// <summary>
    /// GRK-24 · Exclusive horizon fog verifier. Real Camera.Render 720×1280 wide-angle shots
    /// for all 7 flagship venues (PIT-07: no -nographics on capture). Writes artifacts/grk-24/.
    /// </summary>
    public static class Grk24HorizonFogVerify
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
                // UnityProject/ → repo root
                string data = Application.dataPath.Replace('\\', '/');
                return Directory.GetParent(data)?.Parent?.FullName?.Replace('\\', '/') ?? data;
            }
        }

        [MenuItem("AiBA/Venues/Run GRK-24 Horizon Fog Verify")]
        public static void RunGrk24Menu() => RunGrk24();

        public static void RunGrk24()
        {
            string outDir = Path.Combine(RepoRoot, "artifacts/grk-24");
            Directory.CreateDirectory(outDir);
            var log = new StringBuilder();
            log.AppendLine($"GRK-24 Horizon Fog Verify @ {DateTime.Now:yyyy-MM-dd HH:mm:ss} Asia/Shanghai");
            log.AppendLine($"WebBaseline={FlagshipHorizonFogEnhancer.WebBaseline}");
            log.AppendLine($"OutDir={outDir}");

            int smoke = RunSmoke(log);
            int shotOk = 0;
            int webCopied = CopyWebStills(outDir, log);

            foreach (var kind in Primaries)
            {
                try
                {
                    if (CaptureVenue(outDir, kind, log))
                        shotOk++;
                }
                catch (Exception ex)
                {
                    log.AppendLine($"CAPTURE-FAIL {kind}: {ex.GetType().Name}: {ex.Message}");
                    Debug.LogException(ex);
                }
            }

            bool pass = smoke >= 10 && shotOk >= 7;
            string status = pass ? "PASS" : "FAIL";
            log.AppendLine($"RESULT {status} smoke={smoke}/12 shots={shotOk}/7 web={webCopied}");
            File.WriteAllText(Path.Combine(outDir, "verify-log.txt"), log.ToString(), new UTF8Encoding(false));
            WriteReport(outDir, status, log.ToString(), smoke, shotOk, webCopied);
            Debug.Log($"[GRK-24] {status} smoke={smoke}/12 shots={shotOk}/7 → {outDir}");
            if (Application.isBatchMode)
                EditorApplication.Exit(pass ? 0 : 1);
        }

        private static int RunSmoke(StringBuilder log)
        {
            int ok = 0;

            if (FlagshipHorizonFogEnhancer.FlagshipCount == 7)
            {
                ok++;
                log.AppendLine("SMOKE-OK FlagshipCount=7");
            }
            else log.AppendLine($"SMOKE-FAIL FlagshipCount={FlagshipHorizonFogEnhancer.FlagshipCount}");

            // All 7 kinds resolve
            int resolved = 0;
            foreach (var kind in Primaries)
            {
                if (FlagshipHorizonFogEnhancer.TryGet(kind, out _))
                    resolved++;
            }
            if (resolved == 7)
            {
                ok++;
                log.AppendLine("SMOKE-OK TryGet all 7 primaries");
            }
            else log.AppendLine($"SMOKE-FAIL TryGet resolved={resolved}/7");

            // Non-flagship excluded
            if (!FlagshipHorizonFogEnhancer.IsFlagship(VenuePresetKind.BeachSunset) &&
                !FlagshipHorizonFogEnhancer.IsFlagship(VenuePresetKind.MedCliff))
            {
                ok++;
                log.AppendLine("SMOKE-OK BeachSunset/MedCliff excluded");
            }
            else log.AppendLine("SMOKE-FAIL non-flagship unexpectedly included");

            // Lunar vacuum
            if (FlagshipHorizonFogEnhancer.TryGet(VenuePresetKind.LunarCrater, out var lunar) &&
                lunar.Compose == FlagshipHorizonFogEnhancer.ComposeMode.VacuumLeave &&
                !lunar.FogEnabled && !lunar.BandEnabled)
            {
                ok++;
                log.AppendLine("SMOKE-OK lunar VacuumLeave fog/band off");
            }
            else log.AppendLine("SMOKE-FAIL lunar must be VacuumLeave with fog/band off");

            // Rainforest soft clamp ceiling ≤16 (craft guide / no vacuum dome)
            if (FlagshipHorizonFogEnhancer.TryGet(VenuePresetKind.Rainforest, out var rain) &&
                rain.SoftStartMax <= 16.01f && rain.SoftStartPrefer <= 16.01f)
            {
                ok++;
                log.AppendLine($"SMOKE-OK rainforest SoftStartMax={rain.SoftStartMax:F1} prefer={rain.SoftStartPrefer:F1}");
            }
            else log.AppendLine("SMOKE-FAIL rainforest SoftStartMax must be ≤16");

            // FlowerCourt assert baseline start ≤16
            if (FlagshipHorizonFogEnhancer.TryGet(VenuePresetKind.FlowerCourt, out var flower) &&
                flower.FogStart <= 16.01f && flower.BandEnabled)
            {
                ok++;
                log.AppendLine($"SMOKE-OK flowerCourt FogStart={flower.FogStart:F1} band=on");
            }
            else log.AppendLine("SMOKE-FAIL flowerCourt start/band");

            // Open cylinder band mesh is NOT a sphere dome
            var mesh = FlagshipHorizonFogEnhancer.BuildOpenCylinderBand(80f, 24f, 32);
            if (FlagshipHorizonFogEnhancer.IsOpenCylinderBandMesh(mesh))
            {
                ok++;
                log.AppendLine($"SMOKE-OK open-cylinder band verts={mesh.vertexCount} (not sphere dome)");
            }
            else log.AppendLine("SMOKE-FAIL band mesh looks like a dome");
            UnityEngine.Object.DestroyImmediate(mesh);

            // Shader present
            var shader = Resources.Load<Shader>("AiBA/Shaders/AiBAFlagshipHorizonHaze")
                         ?? Shader.Find(FlagshipHorizonFogEnhancer.HazeShaderName);
            if (shader != null)
            {
                ok++;
                log.AppendLine($"SMOKE-OK haze shader '{shader.name}'");
            }
            else log.AppendLine("SMOKE-FAIL missing AiBA/FlagshipHorizonHaze");

            // Runtime activate + leave restore
            var host = new GameObject("GRK24_SmokeHost");
            var fx = host.AddComponent<FlagshipHorizonFogEnhancer>();
            fx.enabled = false;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.5f, 0.5f, 0.5f);
            RenderSettings.fogStartDistance = 28f; // vacuum-risk
            RenderSettings.fogEndDistance = 120f;

            fx.ForceActivateForVerify(VenuePresetKind.Rainforest, quiet: true);
            if (RenderSettings.fogStartDistance <= 16.5f)
            {
                ok++;
                log.AppendLine($"SMOKE-OK rainforest clamp start {28f}→{RenderSettings.fogStartDistance:F1}");
            }
            else log.AppendLine($"SMOKE-FAIL rainforest clamp still {RenderSettings.fogStartDistance:F1}");

            if (fx.BandActive && fx.BandSegmentCount >= 1)
            {
                ok++;
                log.AppendLine($"SMOKE-OK band segments={fx.BandSegmentCount}");
            }
            else log.AppendLine("SMOKE-FAIL band not active");

            // Pause freeze: scroll should not be required; ForceActivate then SetPaused via lifecycle probe
            // We just verify VacuumLeave clears band.
            fx.ForceActivateForVerify(VenuePresetKind.LunarCrater, quiet: true);
            if (!RenderSettings.fog && !fx.BandActive)
            {
                ok++;
                log.AppendLine("SMOKE-OK lunar activate → fog off, band hidden");
            }
            else log.AppendLine($"SMOKE-FAIL lunar activate fog={RenderSettings.fog} band={fx.BandActive}");

            // Non-flagship clears
            fx.ForceActivateForVerify(VenuePresetKind.BeachSunset, quiet: true);
            if (!fx.BandActive)
            {
                ok++;
                log.AppendLine("SMOKE-OK BeachSunset clears band");
            }
            else log.AppendLine("SMOKE-FAIL BeachSunset still has band");

            UnityEngine.Object.DestroyImmediate(host);
            return ok;
        }

        private static bool CaptureVenue(string outDir, VenuePresetKind kind, StringBuilder log)
        {
            if (!FlagshipHorizonFogEnhancer.TryGet(kind, out var entry))
            {
                log.AppendLine($"CAPTURE-SKIP {kind} no profile");
                return false;
            }

            string slug = entry.VenueId;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Lights
            var keyGo = new GameObject("OverheadKeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(KeyPitch(kind), -28f, 0f);
            key.color = KeyColor(kind);
            key.intensity = KeyIntensity(kind);
            key.shadows = LightShadows.Soft;
            key.shadowStrength = kind == VenuePresetKind.LunarCrater ? 0.78f : 0.5f;

            var fillGo = new GameObject("ArenaCoolFillLight");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.transform.rotation = Quaternion.Euler(18f, 140f, 0f);
            fill.color = FillColor(kind);
            fill.intensity = kind == VenuePresetKind.LunarCrater ? 0.12f : 0.28f;

            string loadPath;
            var prefab = Resources.Load<GameObject>($"AiBA/Venues/{slug}/{slug}_APlus");
            if (prefab != null)
            {
                var root = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
                root.name = slug + "_APlus_GRK24";
                loadPath = "APlus";
                ApplyAmbientFallback(kind);
            }
            else
            {
                var host = new GameObject("VenuePresetManager_GRK24");
                var mgr = host.AddComponent<VenuePresetManager>();
                DisableAutos();
                mgr.ApplyVenue(kind);
                loadPath = "VenuePresetManager";
            }

            DisableAutos();

            // Proxy court marker so wide shot has a foreground anchor
            EnsureProxyFloor(kind);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = Mathf.Max(entry.CamFarMin, 220f);
            cam.allowHDR = true;
            PlaceWideCamera(cam, kind);
            cam.backgroundColor = BackgroundFor(kind);
            if (kind == VenuePresetKind.LunarCrater)
                cam.clearFlags = CameraClearFlags.SolidColor;
            else
                cam.clearFlags = CameraClearFlags.Skybox;

            // Try skybox from venue if present; else solid/sky color matching fog
            if (RenderSettings.skybox == null && kind != VenuePresetKind.LunarCrater)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                if (RenderSettings.fog)
                    cam.backgroundColor = Color.Lerp(RenderSettings.fogColor, BackgroundFor(kind), 0.35f);
            }

            if (FlagshipLightingCalibrationProfile.TryGet(kind, out var gradeEntry))
            {
                var grade = camGo.AddComponent<AiBAFilmicGrade>();
                grade.ApplyVenuePreset(gradeEntry.VenueId);
                FlagshipLightingCalibrationProfile.ApplyToGrade(grade, gradeEntry);
            }

            // BEFORE: venue fog as-is (simulate Progressive vacuum on rainforest)
            if (kind == VenuePresetKind.Rainforest)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = entry.FogColor;
                RenderSettings.fogStartDistance = 28f;
                RenderSettings.fogEndDistance = 150f;
            }

            string beforePath = Path.Combine(outDir, $"{slug}-01-before-wide.png");
            SafeRender(cam, Width, Height, beforePath);
            float beforeStart = RenderSettings.fogStartDistance;
            bool beforeFog = RenderSettings.fog;

            // AFTER: GRK-24 enhancer
            var fxGo = new GameObject("GRK24_HorizonProbe");
            var fx = fxGo.AddComponent<FlagshipHorizonFogEnhancer>();
            fx.enabled = false;
            bool applied = fx.ForceActivateForVerify(kind, quiet: true);
            // One quiet tick for soft clamp + band sync
            fx.ForceActivateForVerify(kind, quiet: true);

            PlaceWideCamera(cam, kind); // keep framing
            string afterPath = Path.Combine(outDir, $"{slug}-02-after-wide.png");
            SafeRender(cam, Width, Height, afterPath);

            // Alias for handoff table
            string alias = Path.Combine(outDir, $"{slug}-wide.png");
            if (File.Exists(afterPath))
                File.Copy(afterPath, alias, true);

            bool imgOk = File.Exists(beforePath) && new FileInfo(beforePath).Length > 8_000
                         && File.Exists(afterPath) && new FileInfo(afterPath).Length > 8_000
                         && applied;

            log.AppendLine(
                $"{(imgOk ? "OK" : "FAIL")} {slug} load={loadPath} compose={fx.LastCompose} " +
                $"beforeFog={beforeFog}/{beforeStart:F1} afterFog={fx.LastFogEnabled}/{fx.LastFogStart:F1}-{fx.LastFogEnd:F1} " +
                $"band={fx.BandSegmentCount} applied={applied}");
            log.AppendLine($"  before={beforePath}");
            log.AppendLine($"  after={afterPath}");

            UnityEngine.Object.DestroyImmediate(fxGo);
            return imgOk;
        }

        private static void PlaceWideCamera(Camera cam, VenuePresetKind kind)
        {
            // Vertical phone framing looking past the hoop toward far horizon / bowl rim.
            switch (kind)
            {
                case VenuePresetKind.Indoor:
                    cam.fieldOfView = 58f;
                    cam.transform.position = new Vector3(0.2f, 3.4f, 7.2f);
                    cam.transform.LookAt(new Vector3(0f, 9.5f, -28f), Vector3.up);
                    break;
                case VenuePresetKind.Theater90s:
                    cam.fieldOfView = 56f;
                    cam.transform.position = new Vector3(0.3f, 3.1f, 6.6f);
                    cam.transform.LookAt(new Vector3(0f, 8.5f, -24f), Vector3.up);
                    break;
                case VenuePresetKind.LunarCrater:
                    cam.fieldOfView = 60f;
                    cam.transform.position = new Vector3(1.2f, 3.8f, 9.5f);
                    cam.transform.LookAt(new Vector3(0f, 6f, -80f), Vector3.up);
                    break;
                case VenuePresetKind.FlowerCourt:
                    cam.fieldOfView = 55f;
                    cam.transform.position = new Vector3(0.4f, 2.8f, 8.2f);
                    cam.transform.LookAt(new Vector3(0f, 18f, -120f), Vector3.up);
                    break;
                case VenuePresetKind.WalkingCastle:
                    cam.fieldOfView = 58f;
                    cam.transform.position = new Vector3(1.0f, 4.2f, 10.5f);
                    cam.transform.LookAt(new Vector3(0f, 8f, -160f), Vector3.up);
                    break;
                case VenuePresetKind.Rainforest:
                    cam.fieldOfView = 56f;
                    cam.transform.position = new Vector3(0.6f, 3.0f, 7.8f);
                    cam.transform.LookAt(new Vector3(0f, 14f, -70f), Vector3.up);
                    break;
                case VenuePresetKind.ChristmasEve:
                    cam.fieldOfView = 55f;
                    cam.transform.position = new Vector3(0.5f, 2.9f, 7.5f);
                    cam.transform.LookAt(new Vector3(0f, 12f, -90f), Vector3.up);
                    break;
                default:
                    cam.fieldOfView = 55f;
                    cam.transform.position = new Vector3(0.4f, 3.0f, 7.0f);
                    cam.transform.LookAt(new Vector3(0f, 8f, -40f), Vector3.up);
                    break;
            }
        }

        private static void EnsureProxyFloor(VenuePresetKind kind)
        {
            if (GameObject.Find("MapleCourtFloor") != null) return;
            if (GameObject.Find("ProxyCourtFloor") != null) return;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "ProxyCourtFloor";
            floor.transform.position = new Vector3(0f, -0.05f, -1f);
            floor.transform.localScale = new Vector3(18f, 0.1f, 22f);
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            mat.color = kind == VenuePresetKind.LunarCrater
                ? new Color(0.45f, 0.46f, 0.48f)
                : kind == VenuePresetKind.FlowerCourt
                    ? new Color(0.35f, 0.48f, 0.28f)
                    : new Color(0.55f, 0.38f, 0.22f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void ApplyAmbientFallback(VenuePresetKind kind)
        {
            if (!FlagshipHorizonFogEnhancer.TryGet(kind, out var e)) return;
            if (e.Compose == FlagshipHorizonFogEnhancer.ComposeMode.VacuumLeave)
            {
                RenderSettings.fog = false;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.25f, 0.35f, 0.55f) * 0.2f;
                return;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = e.FogColor;
            RenderSettings.fogStartDistance = e.FogStart;
            RenderSettings.fogEndDistance = e.FogEnd;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(e.FogColor, Color.white, 0.25f) * 0.7f;
            RenderSettings.ambientEquatorColor = e.FogColor * 0.55f;
            RenderSettings.ambientGroundColor = e.FogColor * 0.25f;
        }

        private static float KeyPitch(VenuePresetKind kind) => kind switch
        {
            VenuePresetKind.LunarCrater => 22f,
            VenuePresetKind.WalkingCastle => 35f,
            VenuePresetKind.Theater90s => 42f,
            _ => 48f
        };

        private static float KeyIntensity(VenuePresetKind kind) => kind switch
        {
            VenuePresetKind.Indoor => 1.35f,
            VenuePresetKind.Theater90s => 0.85f,
            VenuePresetKind.LunarCrater => 1.95f,
            VenuePresetKind.FlowerCourt => 1.45f,
            VenuePresetKind.Rainforest => 1.25f,
            VenuePresetKind.ChristmasEve => 1.15f,
            _ => 1.3f
        };

        private static Color KeyColor(VenuePresetKind kind) => kind switch
        {
            VenuePresetKind.Theater90s => new Color(1f, 0.88f, 0.70f),
            VenuePresetKind.ChristmasEve => new Color(0.85f, 0.90f, 1f),
            VenuePresetKind.LunarCrater => new Color(1f, 0.99f, 0.97f),
            VenuePresetKind.Rainforest => new Color(1f, 0.96f, 0.88f),
            _ => new Color(1f, 0.97f, 0.92f)
        };

        private static Color FillColor(VenuePresetKind kind) => kind switch
        {
            VenuePresetKind.LunarCrater => new Color(0.41f, 0.56f, 0.82f),
            VenuePresetKind.Theater90s => new Color(0.28f, 0.36f, 0.48f),
            VenuePresetKind.Rainforest => new Color(0.45f, 0.55f, 0.42f),
            _ => new Color(0.55f, 0.68f, 0.90f)
        };

        private static Color BackgroundFor(VenuePresetKind kind) => kind switch
        {
            VenuePresetKind.Indoor => new Color(0.05f, 0.07f, 0.10f),
            VenuePresetKind.Theater90s => new Color(0.04f, 0.05f, 0.08f),
            VenuePresetKind.LunarCrater => new Color(0.004f, 0.004f, 0.012f),
            VenuePresetKind.FlowerCourt => new Color(0.55f, 0.64f, 0.70f),
            VenuePresetKind.WalkingCastle => new Color(0.55f, 0.62f, 0.66f),
            VenuePresetKind.Rainforest => new Color(0.52f, 0.48f, 0.36f),
            VenuePresetKind.ChristmasEve => new Color(0.45f, 0.52f, 0.64f),
            _ => new Color(0.4f, 0.45f, 0.5f)
        };

        private static void DisableAutos()
        {
            foreach (var a in UnityEngine.Object.FindObjectsByType<FlagshipHorizonFogEnhancer>(FindObjectsSortMode.None))
                a.enabled = false;
            foreach (var a in UnityEngine.Object.FindObjectsByType<FlagshipFloorGlossPreset>(FindObjectsSortMode.None))
                a.enabled = false;
            foreach (var a in UnityEngine.Object.FindObjectsByType<FlagshipLightingCalibrationApplicator>(FindObjectsSortMode.None))
                a.enabled = false;
            foreach (var a in UnityEngine.Object.FindObjectsByType<HeroVenueLightingMatcher>(FindObjectsSortMode.None))
                a.enabled = false;
            foreach (var a in UnityEngine.Object.FindObjectsByType<CourtsideCrowdBenchEnhancer>(FindObjectsSortMode.None))
                a.enabled = false;
            foreach (var a in UnityEngine.Object.FindObjectsByType<CourtPropsDetailEnhancer>(FindObjectsSortMode.None))
                a.enabled = false;
        }

        private static int CopyWebStills(string outDir, StringBuilder log)
        {
            int n = 0;
            string[] pairs =
            {
                "artifacts/web-vs-unity/web_indoor.png", "indoor-web-still.png",
                "artifacts/web-vs-unity/web_theater90s.png", "theater90s-web-still.png",
                "artifacts/web-vs-unity/web_lunarcrater.png", "lunarCrater-web-still.png",
                "artifacts/web-vs-unity/web_flowercourt.png", "flowerCourt-web-still.png",
                "artifacts/web-vs-unity/web_walkingcastle.png", "walkingCastle-web-still.png",
                "artifacts/web-vs-unity/web_rainforest.png", "rainforest-web-still.png",
                "artifacts/web-vs-unity/web_christmaseve.png", "christmasEve-web-still.png"
            };
            for (int i = 0; i + 1 < pairs.Length; i += 2)
            {
                string src = Path.Combine(RepoRoot, pairs[i]);
                string dst = Path.Combine(outDir, pairs[i + 1]);
                if (File.Exists(src))
                {
                    File.Copy(src, dst, true);
                    n++;
                    log.AppendLine($"WEB-STILL copied {pairs[i]} → {pairs[i + 1]}");
                }
                else log.AppendLine($"WEB-STILL missing {pairs[i]} (browser capture not re-run)");
            }
            return n;
        }

        private static void WriteReport(string outDir, string status, string logBody, int smoke, int shots, int web)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# GRK-24 · 7 馆天空盒/地平线雾效融合自检");
            sb.AppendLine();
            sb.AppendLine($"- **状态**：{status}");
            sb.AppendLine($"- **时间 (Asia/Shanghai)**：{DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            sb.AppendLine($"- **组件**：`FlagshipHorizonFogEnhancer`（独占叠加；禁止真空罩雾）");
            sb.AppendLine($"- **Smoke**：{smoke}/12");
            sb.AppendLine($"- **广角实拍**：{shots}/7");
            sb.AppendLine($"- **web stills**：{web}");
            sb.AppendLine();
            sb.AppendLine("## Log");
            sb.AppendLine();
            sb.AppendLine("```");
            sb.AppendLine(logBody);
            sb.AppendLine("```");
            File.WriteAllText(Path.Combine(outDir, "grk-24-verify.md"), sb.ToString(), new UTF8Encoding(false));
        }

        private static void SafeRender(Camera cam, int w, int h, string path)
        {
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
    }
}
