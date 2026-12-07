using System;
using System.Collections.Generic;
using System.IO;
using AiBA.Presentation;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// Captures reproducible top-of-key and side views for every migrated venue preset.
    /// The output is evidence for visual review, not an automatic 1:1 acceptance result.
    /// Run with -executeMethod AiBA.Tests.Presentation.VenueMigrationAcceptanceCapture.CaptureAll.
    /// </summary>
    public static class VenueMigrationAcceptanceCapture
    {
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private const int CaptureWidth = 1280;
        private const int CaptureHeight = 720;

        private static readonly VenuePresetKind[] Venues =
        {
            VenuePresetKind.Indoor,
            VenuePresetKind.Theater90s,
            VenuePresetKind.MedCliff,
            VenuePresetKind.TokyoRooftop,
            VenuePresetKind.ShonanCoast,
            VenuePresetKind.BeachSunset,
            VenuePresetKind.LunarCrater,
            VenuePresetKind.RainyCourt,
            VenuePresetKind.ArcticSnow,
            VenuePresetKind.SpanishQuarter,
            VenuePresetKind.ViceStreet,
            VenuePresetKind.FlowerCourt,
            VenuePresetKind.WalkingCastle,
            VenuePresetKind.Rainforest,
            VenuePresetKind.ChristmasEve
        };

        [Serializable]
        private sealed class Report
        {
            public string capturedAtUtc;
            public string unityVersion;
            public string colorSpace;
            public string scene;
            public string evidenceOnly = "Screenshots require frozen-web comparison and human review; this report does not mark visual parity as passed.";
            public List<VenueResult> venues = new List<VenueResult>();
        }

        [Serializable]
        private sealed class VenueResult
        {
            public string venueId;
            public string venueLabel;
            public string status;
            public int rendererCount;
            public string topKeyImage;
            public string sideImage;
            public string error;
        }

        public static void CaptureAll()
        {
            var timestamp = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'");
            var assetsParent = Directory.GetParent(Application.dataPath);
            var projectRoot = string.Equals(assetsParent.Name, "UnityProject", StringComparison.OrdinalIgnoreCase)
                ? assetsParent.Parent.FullName
                : assetsParent.FullName;
            var outputDir = Path.Combine(projectRoot, "artifacts", "uni-06-acceptance", timestamp);
            Directory.CreateDirectory(outputDir);

            AudioListener.pause = true;
            AudioListener.volume = 0f;

            var report = new Report
            {
                capturedAtUtc = DateTime.UtcNow.ToString("O"),
                unityVersion = Application.unityVersion,
                colorSpace = QualitySettings.activeColorSpace.ToString(),
                scene = ScenePath
            };

            foreach (var venue in Venues)
            {
                var result = CaptureVenue(venue, outputDir);
                report.venues.Add(result);
                UnityEngine.Debug.Log($"[AiBA][UNI-06] {result.status} {result.venueId}: {result.error ?? $"renderers={result.rendererCount}"}");
            }

            File.WriteAllText(Path.Combine(outputDir, "capture-report.json"), JsonUtility.ToJson(report, true));
            var failures = report.venues.FindAll(x => x.status != "captured");
            UnityEngine.Debug.Log($"[AiBA][UNI-06] Captured {report.venues.Count - failures.Count}/{report.venues.Count} venues -> {outputDir}");
            if (failures.Count > 0)
                throw new InvalidOperationException($"Venue acceptance capture failed for {failures.Count} venue(s). See {Path.Combine(outputDir, "capture-report.json")}");
        }

        private static VenueResult CaptureVenue(VenuePresetKind venue, string outputDir)
        {
            var id = VenueId(venue);
            var result = new VenueResult { venueId = id, status = "failed" };
            GameObject setup = null;

            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var camera = Camera.main;
                if (camera == null)
                    throw new InvalidOperationException("TrainingGym scene has no Main Camera.");

                setup = new GameObject("TempVenueAcceptanceCapture");
                var arena = setup.AddComponent<IndoorArenaAtmosphere>();
                arena.BuildIfNeeded();
                var manager = setup.AddComponent<VenuePresetManager>();
                manager.ApplyVenue(venue);

                if (venue == VenuePresetKind.Indoor || venue == VenuePresetKind.Theater90s)
                    arena.RenderForEditModeCapture(camera);

                var renderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
                result.rendererCount = renderers.Length;
                if (result.rendererCount == 0)
                    throw new InvalidOperationException("No renderers were active after applying the venue preset.");

                camera.fieldOfView = 54f;
                camera.transform.position = new Vector3(0f, 3.05f, 3.25f);
                camera.transform.LookAt(new Vector3(0f, 2.25f, -7.25f), Vector3.up);
                result.topKeyImage = $"{id}_top_key.png";
                RenderToPng(camera, CaptureWidth, CaptureHeight, Path.Combine(outputDir, result.topKeyImage));

                if (venue == VenuePresetKind.Indoor || venue == VenuePresetKind.Theater90s)
                    arena.RenderForEditModeCapture(camera);

                camera.fieldOfView = 56f;
                camera.transform.position = new Vector3(8.6f, 3.6f, 2.4f);
                camera.transform.LookAt(new Vector3(0f, 2.1f, -5.8f), Vector3.up);
                result.sideImage = $"{id}_side.png";
                RenderToPng(camera, CaptureWidth, CaptureHeight, Path.Combine(outputDir, result.sideImage));

                result.venueLabel = manager.ActiveVenueLabel;
                result.status = "captured";
            }
            catch (Exception exception)
            {
                result.error = exception.ToString();
            }
            finally
            {
                if (setup != null)
                    UnityEngine.Object.DestroyImmediate(setup);
            }

            return result;
        }

        private static string VenueId(VenuePresetKind venue) => venue switch
        {
            VenuePresetKind.Indoor => "indoor",
            VenuePresetKind.Theater90s => "theater90s",
            VenuePresetKind.MedCliff => "medcliff",
            VenuePresetKind.TokyoRooftop => "tokyorooftop",
            VenuePresetKind.ShonanCoast => "shonancoast",
            VenuePresetKind.BeachSunset => "beachsunset",
            VenuePresetKind.LunarCrater => "lunarcrater",
            VenuePresetKind.RainyCourt => "rainycourt",
            VenuePresetKind.ArcticSnow => "arcticsnow",
            VenuePresetKind.SpanishQuarter => "spanishquarter",
            VenuePresetKind.ViceStreet => "outdoorsunny",
            VenuePresetKind.FlowerCourt => "flowercourt",
            VenuePresetKind.WalkingCastle => "walkingcastle",
            VenuePresetKind.Rainforest => "rainforest",
            VenuePresetKind.ChristmasEve => "christmaseve",
            _ => venue.ToString().ToLowerInvariant()
        };

        private static void RenderToPng(Camera camera, int width, int height, string path)
        {
            var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            try
            {
                camera.targetTexture = texture;
                camera.Render();
                RenderTexture.active = texture;
                var image = new Texture2D(width, height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(image);
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                texture.Release();
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }
    }
}
